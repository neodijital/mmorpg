// Dünya: gökyüzü, güneş, sis, bölgelerin arazisi (tepeler, dağlar, uçurumlar: Terrain.cs), zemin dokuları,
// ağaç/bitki/kayaları (Nature.cs, Doga/ klasörü) ve şehrin kalesi (Castle.cs, Kale/ klasörü). Gökyüzü, ışık ve sis Stil.cs'te.
// Hazır yükseklik haritası olan bir haritanın (Aurelia'nın adası) zemini formülden değil modelden gelir (Island.cs).
// Gerçek harita (glTF/tscn sahnesi) gelince res://Harita/harita.tscn olarak kaydet; bu sınıf onu yükler.
// Şehrin haritası (Çayırlar) 0..1024 (X ve Z); doğma noktası genel.yaml → sehir (adanın ortasında, dağın eteği).
// Diğer haritalar (bölgeler) sunucudan GameData ile gelir; dünyada X ekseninde yan yana dizilir
// ve her biri kendi temasıyla (Nature.Themes: dokular ve bitki çeşitleri) çizilir. Karakterin bulunduğu haritanın
// paleti (gökyüzü, sis, güneş, model renkleri) StilOrtam'da yumuşakça uygulanır.
// Bellekte yalnız bulunulan harita durur; yükleme, boşaltma ve yükleme ekranı HaritaYukleyici.cs'te.

using Godot;

public partial class WorldBuilder : Node3D
{
    /// Hazır bir harita sahnesi varsa (örn. "res://Harita/harita.tscn" veya .glb) buraya yaz.
    [Export] public string MapScenePath = "res://Harita/harita.tscn";

    public const float MapSize = 1024f;

    double _mapCheck;
    readonly System.Collections.Generic.HashSet<int> _built = new System.Collections.Generic.HashSet<int>();
    static WorldBuilder _instance;

    /// Gereken harita (testlerde: bütün haritalar) kuruldu mu? (Otomatik grafik ölçümü kurulum takılmaları bitince başlar; GrafikIzleyici.cs.)
    public static bool TumuKuruldu
    {
        get
        {
            if (_instance == null || !GameDB.Ready) return false;
            if (!Hepsi) return !_instance._yukleniyor && _instance._aktif != 0 && _instance._aktif == _instance.Hedef();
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
        Nature.NoiseHazirla();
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
        HaritalariSil();
        _built.Clear();
        _aktif = 0;
        _nesil++;
    }

    /// Gökyüzü, güneş, sis ve ortam ışığı tek yerden (Stil.cs → StilOrtam): her bölgenin paleti
    /// Stil/bolge_paletleri.json'da, karakter başka haritaya geçince 2 sn'de yumuşakça değişir.
    void BuildEnvironment()
    {
        AddChild(new StilOrtam { Name = "Stil" });
        AddChild(new HavaDurumu { Name = "HavaDurumu" });     // yağmur, fırtına, kum ve kül (HavaDurumu.cs)
        AddChild(new YapayIsik { Name = "YapayIsik" });       // gece fenerleri ve büyülerin ışığı (YapayIsik.cs)
        AddChild(new HavaParcacik { Name = "HavaParcacik" }); // bölgenin havada süzülen parçacıkları (HavaParcacik.cs)
        AddChild(new HavaiFisek { Name = "HavaiFisek" });     // mevsimde şehrin üstünde havai fişek (HavaiFisek.cs)
        AddChild(new Cimen { Name = "Cimen" });               // karakterin çevresindeki 3B çimen (Cimen.cs)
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
                    if (m.Terrain == null)
                    {
                        if (Hepsi && _built.Add(m.Id)) BuildMap(m, null);      // eski sunucu: düz zemin
                    }
                    // Arka planda hesaplanır, bitince kurulur. Oyunda gereken haritanınkini HaritaYukleyici başlatır; kalanlar o
                    // açıldıktan sonra teker teker gelir. Hepsi birden başlayınca on haritanın hesabı bütün çekirdekleri
                    // kaplıyor, ilk yüklemeyi yavaşlatıyordu.
                    else if (Hepsi) Terrain.Start(m);
                    else if (_aktif != 0 && !_yukleniyor && !Terrain.Mesgul && Terrain.Start(m)) break;
                }
            }
        }
        // Arazisi hesaplanan haritayı devreye al; testlerde hemen kur (karede bir tane), oyunda gereken harita yüklenir.
        if (GameDB.Ready)
        {
            var t = Terrain.Poll();
            if (t != null) WorldView.Instance?.Uyandir(); // duran varlıklar yeni arazinin yüksekliğine otursun
            if (t != null && Hepsi)
                foreach (var m in GameDB.Maps)
                    if (m.Id == t.MapId && _built.Add(m.Id)) BuildMap(m, t);
            if (!Hepsi) HaritaDenetle();
        }
    }

    readonly System.Collections.Generic.List<(Vector2 c, float half)> _camps = new();
    readonly System.Collections.Generic.List<Vector2> _shops = new();

    /// Bir bölge haritasının zemini (bölgeye özel dokular, yol) ve ağaç/bitki/kayaları (Nature.cs).
    void BuildMap(Mmo.Net.Proto.MapDef m, TerrainMap terrain)
    {
        if (ZindanSahnesi.Mi(m.Id)) { ZindanSahnesi.Kur(this, m); return; }   // kapalı zindan: kendi zemini ve duvarları
        if (KuleSahnesi.Mi(m.Id)) { KuleSahnesi.Kur(this, m); return; }       // Nöbet Kulesi: bulutların üstünde yuvarlak tepe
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
        var node = BuildZone("Harita" + m.Id, m.Id, th, area, m.Density, (ulong)(1000 + m.Id), rock, city, m.CityRadius, gates, terrain, castleHalf,
            m.Castle != null && m.Castle.Gate > 0 ? m.Castle.Gate : 12f);
        if (m.Castle != null && m.Castle.Half > 0)
        {
            Castle.Build(node, m.Castle);
            CityBuildings.Build(node, m.Castle);   // evler, çeşmeler, heykeller (Meshy)
        }
        // PvP haritasında ırk kamplarının surları: şehrin eski kalesiyle aynı modeller (Kenney Castle Kit), dört kapı.
        foreach (var c in m.Camps)
            if (c.Half > 0 && m.Id != KaleSahnesi.MapId) Castle.Build(node, c);
        // Sunucunun yaylalarına Meshy platosu (Plateaus.cs).
        Plateaus.Build(node, m.Id, terrain);
        // Haritaya konan hazır model (Düello Arenası; MapModels.cs).
        if (m.Id == KaleSahnesi.MapId) node.AddChild(new KaleSahnesi { Name = "KaleSahnesi", Harita = m, Arazi = terrain });
        else if (m.Model != null) MapModels.Build(node, m.Model, terrain);
        // Şehirde fener direkleri (CityDecor.cs). Hazır kalede fenerler kale_kur.py'nin yerlerinde (Island.cs).
        if (city.HasValue && !(terrain != null && terrain.HasHeightmap && Island.HasCitadel))
            CityDecor.Build(node, city.Value, Mathf.Max(12f, m.CityRadius * 0.4f), th.PathWidth,
                GameDB.City, m.Castle, gates);
        // Pazar meydanı (şehrin bulunduğu haritada).
        var cityDef = GameDB.City;
        if (cityDef?.BazaarCenter != null && cityDef.BazaarCenter.X >= m.Min.X && cityDef.BazaarCenter.X <= m.Max.X
            && cityDef.BazaarCenter.Z >= m.Min.Z && cityDef.BazaarCenter.Z <= m.Max.Z)
            Bazaar.Build(node, cityDef);
        if (city.HasValue && Island.HasCitadel) node.AddChild(new KaleBayragi { Name = "KaleBayragi" });   // kaleyi tutan klanın sancağı
    }

    Node3D BuildZone(string name, int mapId, Nature.Theme th, Rect2 area, float density, ulong seed, Color? rock,
        Vector2? city, float cityRadius, System.Collections.Generic.List<Vector2> gates, TerrainMap terrain, float castleHalf, float gateW = 12f)
    {
        var node = new Node3D { Name = name };
        AddChild(node);
        float plazaR = city.HasValue ? Mathf.Max(12f, cityRadius * 0.4f) : 0f;
        var groundMat = Nature.GroundMaterial(th, area, city, plazaR, city.HasValue);
        // War Camp'in kızıl ışığında su mercimeği fosforlu sarı duruyordu.
        if (mapId == 8 && groundMat is ShaderMaterial gsm) gsm.SetShaderParameter("water_algae", new Color(0.17f, 0.18f, 0.08f));
        bool kale = mapId == KaleSahnesi.MapId;   // Taht Vadisi: kendi yolları ve meydanı (KaleSahnesi.cs)
        if (kale) KaleSahnesi.Zemin((ShaderMaterial)groundMat, area);
        bool yontu = terrain is { Yontu: true };   // Kızıl Kanyon, Kül Dağları (Yontu.cs)
        if (yontu) Yontu.Zemin((ShaderMaterial)groundMat, mapId);
        // Hazır modelli harita (Meshy adası, Island.cs): zemin modelin kendisi, şehrin içi kendi döşemesiyle.
        bool jungle = mapId == JungleDekor.MapId && terrain != null && !terrain.HasHeightmap;   // zemini ve süsleri aşama aşama: JungleDekor.cs
        if (jungle) { }
        else if (terrain != null && terrain.HasHeightmap) Island.Build(node, terrain, groundMat, city, castleHalf, plazaR, gateW);
        else if (terrain != null)
        {
            terrain.BuildMeshes(node, groundMat);
            if (mapId == Yanardag.MapId) Yanardag.Kur(node, terrain);
        }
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
        if (yontu) isaretAlan.AddRange(Yontu.Alanlar(terrain));
        // Kopya: Cimen.cs bu işlevi harita kurulduktan sonra da, arka planda çağırır.
        var kamplar = _camps.ToArray();
        bool hazirKale = Island.HasCitadel;
        bool Blocked(Vector2 p, Nature.Decor d)
        {
            foreach (var (fc, fr) in bigFlats) if (p.DistanceSquaredTo(fc) < fr * fr) return true;
            if (kale)
            {
                if (KaleSahnesi.Dolu(p - area.Position, d)) return true;
                return terrain != null && !terrain.WalkableLocal(p.X - area.Position.X, p.Y) && !d.Rock;
            }
            foreach (var (ic, ir) in isaretAlan) if (p.DistanceSquaredTo(ic) < ir * ir) return true;
            // Yollar (şehirde dört yöne, bölgelerde güneyden kuzeye) ve geçitler açık kalsın. Yol kenarı süsleri
            // (küçük taş, çimen tutamı) bu şeride girer: Nature.Scatter onları yolun boyalı kenarına dizer.
            if (yontu)
            {
                if (!d.Edge && terrain.YolUzakligi(p.X - area.Position.X, p.Y) < pathClear) return true;
            }
            else if (!d.Edge && Mathf.Abs(p.X - center.X) < pathClear) return true;
            if (!d.Edge && city.HasValue && Mathf.Abs(p.Y - center.Y) < pathClear) return true;
            foreach (var g in gates) if (p.DistanceSquaredTo(g) < 12f * 12f) return true;
            foreach (var (cc, cr) in kamplar) if (Mathf.Max(Mathf.Abs(p.X - cc.X), Mathf.Abs(p.Y - cc.Y)) < cr) return true;
            if (!city.HasValue && !d.Cimen && p.DistanceSquaredTo(entry) < 18f * 18f) return true;
            if (city.HasValue)
            {
                float dc = p.DistanceTo(city.Value);
                if (dc < plazaR + 3f) return true;                 // meydan
                // Surların içi taş döşeli (Doga/sehir.gdshader): orada ot/çiçek bitmez.
                if (castleHalf > 0 && Mathf.Max(Mathf.Abs(p.X - city.Value.X), Mathf.Abs(p.Y - city.Value.Y)) < castleHalf + 3f) return true;
                if (dc < cityRadius + 4f && !d.Small) return true; // şehirde sadece çiçek/ot
                if (hazirKale && dc < cityRadius + 4f) return true; // hazır kalenin damlarına ot bitmesin
            }
            // Dik yamaçta ve uçurumda ağaç/çalı olmaz (kayalar olabilir).
            if (terrain != null && !terrain.WalkableLocal(p.X - area.Position.X, p.Y) && !d.Rock && !d.Dag) return true;
            return false;
        }
        // Yol kenarı süsleri yalnız zemin.gdshader'ın boyalı yolu olan haritalarda (hazır modelli adada yol boyası yok).
        Nature.PathInfo? pathInfo = kale || (terrain != null && terrain.HasHeightmap) ? null : new Nature.PathInfo
        {
            Center = center, Width = th.PathWidth, EastWest = city.HasValue,
            ZRange = new Vector2(area.Position.Y - 50, area.End.Y + 50), Arazi = yontu ? terrain : null,
        };
        var cimenDecor = new Nature.Decor(1f, 1f, 1f) { Small = true, Edge = true, Cimen = true };
        if (terrain != null)
            Cimen.Kaydet(new Cimen.Alan
            {
                MapId = mapId, Sinir = area, Arazi = terrain, Tema = jungle ? p => JungleDekor.TemaBul(p.Y - area.Position.Y) : _ => th, Yasak = p => Blocked(p, cimenDecor),
                Yol = kale ? new Nature.PathInfo() : pathInfo, Ustten = terrain.HasHeightmap ? UsttenGoruntu(terrain) : null,
            });
        var trees = new System.Collections.Generic.List<Vector3>();
        if (jungle) JungleDekor.Build(node, terrain, area, seed, Blocked, trees);
        else Nature.Scatter(node, th, area, density, seed, rock, Blocked, rings, terrain, trees, pathInfo);
        // Orman ve Bataklık gibi huzme gücü olan bölgelerde ağaç aralarına sahte ışık huzmeleri (IsikHuzmesi.cs).
        IsikHuzmesi.Build(node, mapId, trees, seed);
        // Kızıl Kanyon: yaylaların ve kanyon duvarlarının dibine Meshy kumtaşı sütunları ve kayaları (RockFormations.cs).
        var rockDecor = new Nature.Decor(1f, 1f, 1f) { Rock = true };
        RockFormations.Build(node, mapId, th, area, seed, terrain, p => Blocked(p, rockDecor));
        // Ortam kümeleri (çiftlik köşesi, kamp ateşi, oduncu yeri, maden girişi...; Kumeler.cs, Doga/kumeler.json).
        var kumeDecor = new Nature.Decor(1f, 1f, 1f);
        if (!yontu) Kumeler.Build(node, new Kumeler.Ortam   // yontulan haritanın kampları elle konur (Yontu.cs)
        {
            MapId = mapId, Theme = th, Area = area, Seed = seed, Terrain = terrain, KeepOut = p => Blocked(p, kumeDecor),
            Gates = gates, Shops = new System.Collections.Generic.List<Vector2>(_shops),
            PathCenter = center, EastWest = city.HasValue, PathClear = pathClear, City = city, CastleHalf = castleHalf, CityRadius = cityRadius,
        });
        // Uzaktan görünen işaret yapıları (yıkık katedral, çökmüş kule, taş kemer...; Isaretler.cs).
        Isaretler.Build(node, mapId, th, terrain);
        if (yontu) Yontu.Kur(node, mapId, th, terrain);
        return node;
    }

    /// Hazır haritanın üstten görüntüsü, ham piksel olarak (Cimen.cs yeşil yerleri buradan bulur).
    static Image UsttenGoruntu(TerrainMap t)
    {
        var img = t.Relief(Colors.White)?.GetImage();
        if (img != null && img.IsCompressed()) img.Decompress();
        return img;
    }

    /// Zemin yüksekliği (Terrain.cs: arazinin görünen yüzeyi; hazır değilse 0).
    public static float GroundHeight(float x, float z) => Terrain.Height(x, z);
}
