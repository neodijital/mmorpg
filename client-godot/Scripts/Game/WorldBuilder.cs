// Dünya: gökyüzü, güneş, sis, bölgelerin arazisi (tepeler, dağlar, uçurumlar: Terrain.cs), zemin dokuları,
// ağaç/bitki/kayaları (Nature.cs, Doga/ klasörü) ve şehrin kalesi (Castle.cs, Kale/ klasörü). Gökyüzü, ışık ve sis Stil.cs'te.
// Hazır yükseklik haritası olan bir haritanın (Aurelia'nın adası) zemini formülden değil modelden gelir (Island.cs).
// Gerçek harita (glTF/tscn sahnesi) gelince res://Harita/harita.tscn olarak kaydet; bu sınıf onu yükler.
// Şehrin haritası (Çayırlar) 0..1024 (X ve Z); doğma noktası genel.yaml → sehir (adanın ortasında, dağın eteği).
// Diğer haritalar (bölgeler) sunucudan GameData ile gelir; dünyada X ekseninde yan yana dizilir
// ve her biri kendi temasıyla (Nature.Themes: dokular ve bitki çeşitleri) çizilir. Karakterin bulunduğu haritanın
// paleti (gökyüzü, sis, güneş, model renkleri) StilOrtam'da yumuşakça uygulanır.

using Godot;

public partial class WorldBuilder : Node3D
{
    /// Hazır bir harita sahnesi varsa (örn. "res://Harita/harita.tscn" veya .glb) buraya yaz.
    [Export] public string MapScenePath = "res://Harita/harita.tscn";

    public const float MapSize = 1024f;

    double _mapCheck;
    readonly System.Collections.Generic.HashSet<int> _built = new System.Collections.Generic.HashSet<int>();
    static WorldBuilder _instance;

    /// Bütün haritalar kuruldu mu? (Otomatik grafik ölçümü kurulum takılmaları bitince başlar; GrafikIzleyici.cs.)
    public static bool TumuKuruldu
    {
        get
        {
            if (_instance == null || !GameDB.Ready) return false;
            int n = 0;
            foreach (var _ in GameDB.Maps) n++;
            return n > 0 && _instance._built.Count >= n;
        }
    }

    public override void _EnterTree() => _instance = this;
    bool _prebuilt;

    /// Kurulan dünyanın verisinin parmak izi (DunyaOnbellek.Anahtar): sunucudan gelen veri farklıysa baştan kurulur.
    string _anahtar;

    public override void _Ready()
    {
        BuildEnvironment();
        var client = NetworkManager.Instance?.Client;
        if (client != null) client.OnGameData += YeniVeri;

        if (ResourceLoader.Exists(MapScenePath))
        {
            var map = ResourceLoader.Load<PackedScene>(MapScenePath);
            AddChild(map.Instantiate());
            return;
        }
    }

    public override void _ExitTree()
    {
        var client = NetworkManager.Instance?.Client;
        if (client != null) client.OnGameData -= YeniVeri;
    }

    /// Bu harita kuruldu mu? (Giriş kamerası rotasının haritası hazır olunca başlar.)
    public static bool Kuruldu(int mapId) => _instance != null && _instance._built.Contains(mapId);

    /// Sunucudan oyun verisi geldi (oyuna giriş): giriş ekranı için önbelleğe yaz. Dünya önbellekteki eski veriyle
    /// kurulduysa (uygulama güncellenmeden sunucunun haritaları değiştiyse) baştan kur.
    void YeniVeri(Mmo.Net.Proto.GameData d)
    {
        DunyaOnbellek.Kaydet(d);
        var k = DunyaOnbellek.Anahtar(d);
        if (_anahtar != null && _anahtar != k)
        {
            GD.Print("[Giriş] sunucunun haritaları önbellektekinden farklı: dünya baştan kuruluyor");
            Yenile();
        }
        _anahtar = k;
    }

    void Yenile()
    {
        Terrain.Sifirla();
        foreach (var c in GetChildren())
            if (c.Name.ToString().StartsWith("Harita")) c.QueueFree();
        _built.Clear();
        YakinCimen.Instance?.BolgeleriTemizle();
    }

    /// Gökyüzü, güneş, sis ve ortam ışığı tek yerden (Stil.cs → StilOrtam): her bölgenin paleti
    /// Stil/bolge_paletleri.json'da, karakter başka haritaya geçince 2 sn'de yumuşakça değişir.
    void BuildEnvironment()
    {
        AddChild(new StilOrtam { Name = "Stil" });
        AddChild(new YakinCimen { Name = "YakinCimen" });   // oyuncunun çevresindeki sık çimen (YakinCimen.cs)
        AddChild(new HavaParcacik { Name = "HavaParcacik" }); // bölgenin havada süzülen parçacıkları (HavaParcacik.cs)
    }

    public override void _Process(double delta)
    {
        _mapCheck -= delta;
        if (_mapCheck <= 0)
        {
            _mapCheck = 0.5;
            if (GameDB.Ready)
            {
                _anahtar ??= DunyaOnbellek.Anahtar(NetworkManager.Instance?.Client?.Data ?? GameDB.Onizleme);
                foreach (var m in GameDB.Maps)
                {
                    if (m.Terrain != null) Terrain.Start(m);          // arka planda hesaplanır, bitince kurulur
                    else if (_built.Add(m.Id)) BuildMap(m, null);      // eski sunucu: düz zemin
                }
            }
        }
        // Arazisi hesaplanan haritayı kur (karede bir tane: takılma olmasın).
        if (GameDB.Ready)
        {
            var t = Terrain.Poll();
            if (t != null)
                foreach (var m in GameDB.Maps)
                    if (m.Id == t.MapId && _built.Add(m.Id)) BuildMap(m, t);
        }
    }

    readonly System.Collections.Generic.List<(Vector2 c, float half)> _camps = new();
    readonly System.Collections.Generic.List<Vector2> _shops = new();
    bool _cimenli = true;

    /// Bir bölge haritasının zemini (bölgeye özel dokular, yol) ve ağaç/bitki/kayaları (Nature.cs).
    void BuildMap(Mmo.Net.Proto.MapDef m, TerrainMap terrain)
    {
        var area = new Rect2(m.Min.X, m.Min.Z, m.Max.X - m.Min.X, m.Max.Z - m.Min.Z);
        var ground = GameDB.ParseColor(m.GroundColor, new Color(0.27f, 0.42f, 0.21f));
        var th = Nature.ThemeFor(m.Id, ground);
        Vector2? city = m.City != null && m.CityRadius > 0 ? new Vector2(m.City.X, m.City.Z) : (Vector2?)null;
        var gates = new System.Collections.Generic.List<Vector2>();
        foreach (var g in m.Gates) gates.Add(new Vector2(g.Pos.X, g.Pos.Z));
        Color? rock = string.IsNullOrEmpty(m.RockColor) ? null : GameDB.ParseColor(m.RockColor, new Color(0.5f, 0.5f, 0.52f));
        float castleHalf = m.Castle != null ? m.Castle.Half : 0f;
        // PvP kampları (sunucu 0.44.0+): surların içine ve çevresine ağaç/kaya konmaz.
        _camps.Clear();
        foreach (var c in m.Camps) _camps.Add((new Vector2(c.Center.X, c.Center.Z), c.Half + 6f));
        // Şehir dışındaki (gezgin) tüccarlar: ortam kümeleri yanlarına konur ama durdukları yere değil (Kumeler.cs).
        _shops.Clear();
        foreach (var sh in m.Shops)
        {
            var sp = new Vector2(sh.Pos.X, sh.Pos.Z);
            if (city.HasValue && sp.DistanceTo(city.Value) < m.CityRadius + 10f) continue;
            _shops.Add(sp);
        }
        // Hazır modelli arena haritasında (Düello Arenası) yakın çimen yok: arenanın döşemesinden çimen çıkmasın.
        _cimenli = m.Model == null;
        var node = BuildZone("Harita" + m.Id, m.Id, th, area, m.Density, (ulong)(1000 + m.Id), rock, city, m.CityRadius, gates, terrain, castleHalf,
            m.Castle != null && m.Castle.Gate > 0 ? m.Castle.Gate : 12f);
        if (m.Castle != null && m.Castle.Half > 0)
        {
            Castle.Build(node, m.Castle);
            CityBuildings.Build(node, m.Castle);   // evler, çeşmeler, heykeller (Meshy)
        }
        // PvP haritasında ırk kamplarının surları: şehrin eski kalesiyle aynı modeller (Kenney Castle Kit), dört kapı.
        foreach (var c in m.Camps)
            if (c.Half > 0) Castle.Build(node, c);
        // Sunucunun yaylalarına Meshy platosu (Plateaus.cs).
        Plateaus.Build(node, m.Id, terrain);
        // Haritaya konan hazır model (Düello Arenası; MapModels.cs).
        if (m.Model != null) MapModels.Build(node, m.Model, terrain);
        // Şehirde fener direkleri (CityDecor.cs). Hazır kalede fenerler kale_kur.py'nin yerlerinde (Island.cs).
        if (city.HasValue && !(terrain != null && terrain.HasHeightmap && Island.HasCitadel))
            CityDecor.Build(node, city.Value, Mathf.Max(12f, m.CityRadius * 0.4f), th.PathWidth,
                GameDB.City, m.Castle, gates);
        // Pazar meydanı (şehrin bulunduğu haritada).
        var cityDef = GameDB.City;
        if (cityDef?.BazaarCenter != null && cityDef.BazaarCenter.X >= m.Min.X && cityDef.BazaarCenter.X <= m.Max.X
            && cityDef.BazaarCenter.Z >= m.Min.Z && cityDef.BazaarCenter.Z <= m.Max.Z)
            Bazaar.Build(node, cityDef);
    }

    Node3D BuildZone(string name, int mapId, Nature.Theme th, Rect2 area, float density, ulong seed, Color? rock,
        Vector2? city, float cityRadius, System.Collections.Generic.List<Vector2> gates, TerrainMap terrain, float castleHalf, float gateW = 12f)
    {
        var node = new Node3D { Name = name };
        AddChild(node);
        float plazaR = city.HasValue ? Mathf.Max(12f, cityRadius * 0.4f) : 0f;
        var groundMat = Nature.GroundMaterial(th, area, city, plazaR, city.HasValue);
        // Hazır modelli harita (Meshy adası, Island.cs): zemin modelin kendisi, şehrin içi kendi döşemesiyle.
        if (terrain != null && terrain.HasHeightmap) Island.Build(node, terrain, groundMat, city, castleHalf, plazaR, gateW);
        else if (terrain != null) terrain.BuildMeshes(node, groundMat);
        else
            node.AddChild(new MeshInstance3D
            {
                Name = "Zemin",
                Mesh = new PlaneMesh { Size = area.Size + new Vector2(40, 40) },
                MaterialOverride = groundMat,
                Position = new Vector3(area.GetCenter().X, 0, area.GetCenter().Y),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });

        var center = city ?? area.GetCenter();
        float pathClear = th.PathWidth * 0.5f + 5f;
        var entry = new Vector2(area.GetCenter().X, area.Position.Y + 70);
        // Şehrin çevresinde, yolların arasında korular.
        System.Collections.Generic.List<Vector2> rings = null;
        if (city.HasValue)
        {
            rings = new System.Collections.Generic.List<Vector2>();
            for (int i = 0; i < 12; i++)
            {
                float ang = Mathf.Pi / 4 + i * Mathf.Tau / 12, rad = 75f + (i % 3) * 25f;
                rings.Add(city.Value + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * rad);
            }
        }
        // Elle düzlenen büyük alanlar (haritalar.yaml → ozel: duz; ör. Jungle arenası): içine hiçbir şey konmaz.
        var bigFlats = new System.Collections.Generic.List<(Vector2 c, float r)>();
        if (!city.HasValue && terrain?.Def != null && !terrain.HasHeightmap)
            foreach (var f in terrain.Def.Flats)
                if (f.R >= 40f) bigFlats.Add((new Vector2(area.Position.X + f.X, f.Z), f.R + f.Blend));
        // İşaret yapılarının (Isaretler.cs) çevresi: ağaç, süs ve küme konmaz (modelin içinden ağaç çıkmasın).
        var isaretAlan = new System.Collections.Generic.List<(Vector2 c, float r)>(Isaretler.Alanlar(terrain));
        bool Blocked(Vector2 p, Nature.Decor d)
        {
            foreach (var (fc, fr) in bigFlats) if (p.DistanceSquaredTo(fc) < fr * fr) return true;
            foreach (var (ic, ir) in isaretAlan) if (p.DistanceSquaredTo(ic) < ir * ir) return true;
            // Yollar (şehirde dört yöne, bölgelerde güneyden kuzeye) ve geçitler açık kalsın. Yol kenarı süsleri
            // (küçük taş, çimen tutamı) bu şeride girer: Nature.Scatter onları yolun boyalı kenarına dizer.
            if (!d.Edge && Mathf.Abs(p.X - center.X) < pathClear) return true;
            if (!d.Edge && city.HasValue && Mathf.Abs(p.Y - center.Y) < pathClear) return true;
            foreach (var g in gates) if (p.DistanceSquaredTo(g) < 12f * 12f) return true;
            foreach (var (cc, cr) in _camps) if (Mathf.Max(Mathf.Abs(p.X - cc.X), Mathf.Abs(p.Y - cc.Y)) < cr) return true;
            if (!city.HasValue && p.DistanceSquaredTo(entry) < 18f * 18f) return true;
            if (city.HasValue)
            {
                float dc = p.DistanceTo(city.Value);
                if (dc < plazaR + 3f) return true;                 // meydan
                // Surların içi taş döşeli (Doga/sehir.gdshader): orada ot/çiçek bitmez.
                if (castleHalf > 0 && Mathf.Max(Mathf.Abs(p.X - city.Value.X), Mathf.Abs(p.Y - city.Value.Y)) < castleHalf + 3f) return true;
                if (dc < cityRadius + 4f && !d.Small) return true; // şehirde sadece çiçek/ot
                if (Island.HasCitadel && dc < cityRadius + 4f) return true; // hazır kalenin damlarına ot bitmesin
            }
            // Dik yamaçta ve uçurumda ağaç/çalı olmaz (kayalar olabilir).
            if (terrain != null && !terrain.WalkableLocal(p.X - area.Position.X, p.Y) && !d.Rock) return true;
            return false;
        }
        // Yol kenarı süsleri yalnız zemin.gdshader'ın boyalı yolu olan haritalarda (hazır modelli adada yol boyası yok).
        Nature.PathInfo? pathInfo = terrain != null && terrain.HasHeightmap ? null : new Nature.PathInfo
        {
            Center = center, Width = th.PathWidth, EastWest = city.HasValue,
            ZRange = new Vector2(area.Position.Y - 50, area.End.Y + 50),
        };
                var trees = new System.Collections.Generic.List<Vector3>();
        Nature.Scatter(node, th, area, density, seed, rock, Blocked, rings, terrain, trees, pathInfo);
        // Orman ve Bataklık gibi huzme gücü olan bölgelerde ağaç aralarına sahte ışık huzmeleri (IsikHuzmesi.cs).
        IsikHuzmesi.Build(node, mapId, trees, seed);
        // Yakın çimen: yol, meydan, su ve kaya gölgelendiricide (zeminle aynı maske); burada yalnız yapıların yerleri.
        bool CimenYok(Vector2 p)
        {
            foreach (var (fc, fr) in bigFlats) if (p.DistanceSquaredTo(fc) < fr * fr) return true;
            foreach (var (ic, ir) in isaretAlan) if (p.DistanceSquaredTo(ic) < ir * ir) return true;
            foreach (var g in gates) if (p.DistanceSquaredTo(g) < 8f * 8f) return true;
            foreach (var (cc, cr) in _camps) if (Mathf.Max(Mathf.Abs(p.X - cc.X), Mathf.Abs(p.Y - cc.Y)) < cr) return true;
            if (city.HasValue)
            {
                if (p.DistanceTo(city.Value) < plazaR + 2f) return true;
                if (castleHalf > 0 && Mathf.Max(Mathf.Abs(p.X - city.Value.X), Mathf.Abs(p.Y - city.Value.Y)) < castleHalf + 2f) return true;
                if (Island.HasCitadel && p.DistanceTo(city.Value) < cityRadius + 4f) return true;
            }
            return false;
        }
        if (terrain != null && _cimenli)
        {
            var zeminMat = terrain.HasHeightmap ? Island.ZeminMalzemesi : groundMat as ShaderMaterial;
            YakinCimen.Instance?.BolgeEkle(area, terrain, th, zeminMat, terrain.HasHeightmap ? terrain.Relief(Colors.White) : null, CimenYok);
        }
        // Kızıl Kanyon: yaylaların ve kanyon duvarlarının dibine Meshy kumtaşı sütunları ve kayaları (RockFormations.cs).
        var rockDecor = new Nature.Decor(1f, 1f, 1f) { Rock = true };
        RockFormations.Build(node, mapId, th, area, seed, terrain, p => Blocked(p, rockDecor));
        // Ortam kümeleri (çiftlik köşesi, kamp ateşi, oduncu yeri, maden girişi...; Kumeler.cs, Doga/kumeler.json).
        var kumeDecor = new Nature.Decor(1f, 1f, 1f);
        Kumeler.Build(node, new Kumeler.Ortam
        {
            MapId = mapId, Theme = th, Area = area, Seed = seed, Terrain = terrain, KeepOut = p => Blocked(p, kumeDecor),
            Gates = gates, Shops = new System.Collections.Generic.List<Vector2>(_shops),
            PathCenter = center, EastWest = city.HasValue, PathClear = pathClear, City = city, CastleHalf = castleHalf, CityRadius = cityRadius,
        });
        // Uzaktan görünen işaret yapıları (yıkık katedral, çökmüş kule, taş kemer...; Isaretler.cs).
        Isaretler.Build(node, mapId, th, terrain);
        return node;
    }

    /// Zemin yüksekliği (Terrain.cs: arazinin görünen yüzeyi; hazır değilse 0).
    public static float GroundHeight(float x, float z) => Terrain.Height(x, z);
}
