// Yakın çimen: oyuncunun (kamera hedefinin) çevresinde sık, rüzgârda sallanan çimen demetleri. Uzak görünüş Nature.cs'teki
// kart çimenlerdir; kartlar yakın çimenin içinde küçülüp söner (Stil/toon_iki_yuz.gdshader → yakin_sonme).
//
// Yapı: dünya sabit bir parça ızgarasına bölünür (kademeye göre 16 ya da 24 m). Oyuncunun yarıçapına değen parçalar
// birer MultiMesh'tir; oyuncu yürüdükçe uzaklaşan parçalar havuza döner, yaklaşanlar kurulur (karede en çok bir parça,
// en yakını önce). Bir parçadaki demetler titreşimli ızgaradan gelir (dünya koordinatından hash: aynı yer hep aynı
// çimen). Yükseklik ve eğim Terrain.cs'ten: yürünemeyen, dik (normal.y < 0.8) ve keepOut'un (şehir, kale, geçit,
// kamp) yerlerine demet konmaz. Yol, meydan, su, kaya ve kar maskeleri ve dibin rengi gölgelendiricide, zeminle aynı
// hesaptan gelir (Doga/yakin_cimen*.gdshader).
//
// Seyrelme: yarıçapın %60'ına kadar tam sıklık, sonra kenara doğru demetler sırayla söner (gölgelendirici). Söneceği
// kesin olan demetler parçaya hiç konmaz; oyuncu yaklaşınca parça yeniden kurulur.
//
// Kademeler (GraphicsQuality.Profiller): Pil Tasarrufu 15 m, seyrek, 2 düzlem, rüzgâr yok. Dengeli 35 m. Yüksek 55 m.
// Telefon için: gölge düşürmez, alpha scissor (harmanlama yok), görünen 5-15 çizim.

using System.Collections.Generic;
using Godot;

public partial class YakinCimen : Node3D
{
    public static YakinCimen Instance { get; private set; }

    /// Kademe ayarları.
    public sealed class Ayar
    {
        public float Yaricap, Aralik, Parca;
        public int Duzlem, Kat;
        public bool Ruzgar;
    }

    /// Değerler GraphicsQuality.Profiller'de (tek tablo).
    public static Ayar AyarFor(GraphicsQuality.Level q)
    {
        var p = GraphicsQuality.Profiller[(int)q];
        return new Ayar
        {
            Yaricap = p.CimenYaricap, Aralik = p.CimenAralik, Parca = p.CimenParca,
            Duzlem = p.CimenDuzlem, Kat = p.CimenKat, Ruzgar = p.CimenRuzgar,
        };
    }

    /// Tam sıklığın bittiği oran (gölgelendiricideki tam_oran ile aynı).
    const float TamOran = 0.6f;
    const float EnAzEgim = 0.8f;      // normal.y bundan küçükse (yaklaşık 37°'den dik) çimen yok
    const float BoyMin = 0.45f, BoyMax = 0.8f;

    sealed class Bolge
    {
        public Rect2 Area;
        public TerrainMap Terrain;
        public Nature.Theme Theme;
        public ShaderMaterial Mat;
        public System.Func<Vector2, bool> KeepOut;
    }

    readonly List<Bolge> _bolgeler = new();
    readonly Dictionary<(int, int), Parca> _parcalar = new();
    readonly Stack<MultiMeshInstance3D> _havuz = new();
    readonly Dictionary<int, Mesh> _meshes = new();

    sealed class Parca
    {
        public MultiMeshInstance3D Node;
        public float Keep;       // kurulduğundaki en büyük sıklık (0..1)
        public bool Kurulu;
    }

    GraphicsQuality.Level _kademe = (GraphicsQuality.Level)(-1);
    Ayar _ayar;
    Bolge _aktif;
    double _tazele;

    public override void _EnterTree() => Instance = this;

    public override void _ExitTree()
    {
        if (Instance == this) Instance = null;
        RenderingServer.GlobalShaderParameterSet("cimen_yaricap", 0f);
    }

    /// Bir haritanın yakın çimenini kaydeder (WorldBuilder.BuildZone). zemin: haritanın zemin malzemesi (zemin.gdshader
    /// ya da ada.gdshader); uniform'ları çimen malzemesine kopyalanır. haritaGoruntusu: ada için üstten görünüş.
    public void BolgeEkle(Rect2 area, TerrainMap terrain, Nature.Theme th, ShaderMaterial zemin, Texture2D haritaGoruntusu,
        System.Func<Vector2, bool> keepOut)
    {
        if (terrain == null || zemin == null || string.IsNullOrEmpty(th.CimenDoku)) return;
        var atlas = ResourceLoader.Exists(Nature.ModelDir + th.CimenDoku + ".png") ? GD.Load<Texture2D>(Nature.ModelDir + th.CimenDoku + ".png") : null;
        if (atlas == null) { GD.PrintErr($"[YakınÇimen] atlas yok: {th.CimenDoku}"); return; }
        bool ada = haritaGoruntusu != null;
        var sh = GD.Load<Shader>(ada ? "res://Doga/yakin_cimen_ada.gdshader" : "res://Doga/yakin_cimen.gdshader");
        var m = new ShaderMaterial { Shader = sh };
        // Zeminin bütün ayarları (dokular, döşeme, yol, meydan, su...) aynen: dip rengi ve maskeler zeminle aynı çıksın.
        int kopya = 0;
        foreach (var u in zemin.Shader.GetShaderUniformList())
        {
            var name = u.AsGodotDictionary()["name"].AsStringName();
            var v = zemin.GetShaderParameter(name);
            if (v.VariantType != Variant.Type.Nil) { m.SetShaderParameter(name, v); kopya++; }
        }
        if (ada)
        {
            m.SetShaderParameter("harita_tex", haritaGoruntusu);
            m.SetShaderParameter("harita_kose", new Vector2(terrain.OffX, 0f));
            m.SetShaderParameter("harita_boy", terrain.Size);
        }
        m.SetShaderParameter("cimen_tex", atlas);
        m.SetShaderParameter("hucre_h", th.CimenDoku switch
        {
            "Meshy_Cimen_Kuru" => 0.286f,
            "Meshy_Cimen_Basak" => 0.3077f,
            _ => 0.2539f,
        });
        m.SetShaderParameter("uc_renk", new Vector3(th.CimenUc.R, th.CimenUc.G, th.CimenUc.B));
        m.SetShaderParameter("tam_oran", TamOran);
        _bolgeler.Add(new Bolge { Area = area, Terrain = terrain, Theme = th, Mat = m, KeepOut = keepOut });
        GD.Print($"[YakınÇimen] {th.Key}: {(ada ? "ada" : "zemin")}, {th.CimenDoku}, {kopya} ayar");
    }

    /// Demet: n çapraz düzlem, her biri kat kadar yatay şerit (rüzgârda bükülsün). Boy 1, en 1.4 (örnek ölçeğiyle büyür).
    Mesh DemetMesh(int duzlem, int kat)
    {
        int key = duzlem * 10 + kat;
        if (_meshes.TryGetValue(key, out var cached)) return cached;
        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var uvs = new List<Vector2>();
        var idx = new List<int>();
        const float yariEn = 0.7f;
        for (int p = 0; p < duzlem; p++)
        {
            float a = Mathf.Pi * p / duzlem;
            var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
            var nrm = new Vector3(-dir.Z, 0, dir.X);
            int b = verts.Count;
            for (int r = 0; r <= kat; r++)
            {
                float h = (float)r / kat;
                // Üst köşeler biraz içeri: demet yukarı doğru daralsın.
                float w = yariEn * (1f - 0.12f * h);
                verts.Add(-dir * w + new Vector3(0, h - 0.03f, 0));
                verts.Add(dir * w + new Vector3(0, h - 0.03f, 0));
                norms.Add(nrm); norms.Add(nrm);
                uvs.Add(new Vector2(0, 1f - h)); uvs.Add(new Vector2(1, 1f - h));
            }
            for (int r = 0; r < kat; r++)
            {
                int i0 = b + r * 2, i1 = i0 + 1, i2 = i0 + 2, i3 = i0 + 3;
                idx.Add(i0); idx.Add(i2); idx.Add(i1);
                idx.Add(i1); idx.Add(i2); idx.Add(i3);
            }
        }
        var arr = new Godot.Collections.Array();
        arr.Resize((int)Mesh.ArrayType.Max);
        arr[(int)Mesh.ArrayType.Vertex] = verts.ToArray();
        arr[(int)Mesh.ArrayType.Normal] = norms.ToArray();
        arr[(int)Mesh.ArrayType.TexUV] = uvs.ToArray();
        arr[(int)Mesh.ArrayType.Index] = idx.ToArray();
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr);
        _meshes[key] = mesh;
        return mesh;
    }

    Vector3? Merkez()
    {
        // Giriş ekranının dolaşan kamerası ve fotoğraf modunun serbest kamerası: çimen kameranın önünde.
        if (GirisKamerasi.Instance?.CimenMerkezi is { } giris) return giris;
        if (FotoModu.Instance?.CimenMerkezi is { } foto) return foto;
        var cam = CameraRig.Instance;
        if (cam == null) return null;
        if (cam.Target != null && IsInstanceValid(cam.Target)) return cam.Target.GlobalPosition;
        return null;
    }

    Bolge BolgeAt(Vector3 p)
    {
        foreach (var b in _bolgeler)
            if (b.Area.HasPoint(new Vector2(p.X, p.Z))) return b;
        return null;
    }

    /// Bütün haritaları unut (WorldBuilder.Yenile: dünya baştan kuruluyor).
    public void BolgeleriTemizle()
    {
        HepsiniBirak();
        _bolgeler.Clear();
        _aktif = null;
    }

    void HepsiniBirak()
    {
        foreach (var kv in _parcalar) Birak(kv.Value);
        _parcalar.Clear();
    }

    void Birak(Parca p)
    {
        if (p.Node == null) return;
        p.Node.Visible = false;
        p.Node.Multimesh = null;
        _havuz.Push(p.Node);
        p.Node = null;
    }

    /// Parçanın merkeze en yakın noktasının uzaklığından en büyük sıklık.
    float KeepFor(int i, int j, Vector3 c)
    {
        float s = _ayar.Parca;
        float dx = Mathf.Max(0, Mathf.Max(i * s - c.X, c.X - (i + 1) * s));
        float dz = Mathf.Max(0, Mathf.Max(j * s - c.Z, c.Z - (j + 1) * s));
        float d = Mathf.Sqrt(dx * dx + dz * dz);
        float t = Mathf.Clamp((d - _ayar.Yaricap * TamOran) / (_ayar.Yaricap * (1f - TamOran)), 0f, 1f);
        return 1f - t * t * (3f - 2f * t);
    }

    public override void _Process(double delta)
    {
        var q = GraphicsQuality.Etkin;
        if (q != _kademe)
        {
            _kademe = q;
            _ayar = AyarFor(q);
            HepsiniBirak();
            foreach (var b in _bolgeler) b.Mat.SetShaderParameter("ruzgar", _ayar.Ruzgar ? 1f : 0f);
        }
        var mc = Merkez();
        var bolge = mc.HasValue ? BolgeAt(mc.Value) : null;
        if (bolge != _aktif)
        {
            HepsiniBirak();
            _aktif = bolge;
        }
        if (bolge == null || !bolge.Terrain.Ready)
        {
            RenderingServer.GlobalShaderParameterSet("cimen_yaricap", 0f);
            return;
        }
        var c = mc.Value;
        RenderingServer.GlobalShaderParameterSet("cimen_merkez", c);
        RenderingServer.GlobalShaderParameterSet("cimen_yaricap", _ayar.Yaricap);

        _tazele -= delta;
        if (_tazele > 0) return;
        _tazele = 0.1;

        // İstenen parçalar: yarıçapın değdiği, sıklığı sıfır olmayanlar.
        float S = _ayar.Parca, R = _ayar.Yaricap;
        int i0 = Mathf.FloorToInt((c.X - R) / S), i1 = Mathf.FloorToInt((c.X + R) / S);
        int j0 = Mathf.FloorToInt((c.Z - R) / S), j1 = Mathf.FloorToInt((c.Z + R) / S);
        var istek = new HashSet<(int, int)>();
        (int, int)? kurulacak = null;
        float enIyi = float.MaxValue;
        for (int j = j0; j <= j1; j++)
            for (int i = i0; i <= i1; i++)
            {
                float k = KeepFor(i, j, c);
                if (k <= 0.001f) continue;
                istek.Add((i, j));
                bool gerek = !_parcalar.TryGetValue((i, j), out var p) || !p.Kurulu || k > p.Keep + 0.12f;
                if (!gerek) continue;
                float d = new Vector2((i + 0.5f) * S - c.X, (j + 0.5f) * S - c.Z).LengthSquared();
                if (d < enIyi) { enIyi = d; kurulacak = (i, j); }
            }
        var sil = new List<(int, int)>();
        foreach (var kv in _parcalar) if (!istek.Contains(kv.Key)) sil.Add(kv.Key);
        foreach (var key in sil) { Birak(_parcalar[key]); _parcalar.Remove(key); }
        if (kurulacak.HasValue)
        {
            Kur(bolge, kurulacak.Value.Item1, kurulacak.Value.Item2, KeepFor(kurulacak.Value.Item1, kurulacak.Value.Item2, c));
            _tazele = 0;   // sonraki karede bir sonraki parça
        }
    }

    static uint Hash(int x, int z, uint seed)
    {
        unchecked
        {
            uint h = (uint)x * 374761393u + (uint)z * 668265263u + seed * 2246822519u;
            h = (h ^ (h >> 13)) * 1274126177u;
            return h ^ (h >> 16);
        }
    }

    static float H01(int x, int z, uint seed) => (Hash(x, z, seed) & 0xFFFFFF) / 16777216f;

    void Kur(Bolge b, int ci, int cj, float keep)
    {
        if (!_parcalar.TryGetValue((ci, cj), out var p)) _parcalar[(ci, cj)] = p = new Parca();
        var th = b.Theme;
        var t = b.Terrain;
        float aralik = _ayar.Aralik / Mathf.Sqrt(Mathf.Max(0.05f, th.CimenSik));
        float S = _ayar.Parca;
        int g0x = Mathf.FloorToInt(ci * S / aralik), g1x = Mathf.FloorToInt((ci + 1) * S / aralik);
        int g0z = Mathf.FloorToInt(cj * S / aralik), g1z = Mathf.FloorToInt((cj + 1) * S / aralik);
        var xf = new List<Transform3D>();
        var cd = new List<Color>();
        float esik = keep * 0.88f + 0.001f;    // seyrelme sırası bundan büyük olan demet zaten görünmez
        for (int gz = g0z; gz < g1z; gz++)
            for (int gx = g0x; gx < g1x; gx++)
            {
                float sira = H01(gx, gz, 11);
                if (sira * 0.88f > esik) continue;
                float x = (gx + 0.1f + 0.8f * H01(gx, gz, 1)) * aralik;
                float z = (gz + 0.1f + 0.8f * H01(gx, gz, 2)) * aralik;
                if (x < ci * S || x >= (ci + 1) * S || z < cj * S || z >= (cj + 1) * S) continue;
                var p2 = new Vector2(x, z);
                if (!b.Area.HasPoint(p2)) continue;
                float lx = x - t.OffX;
                if (!t.WalkableLocal(lx, z)) continue;
                var n = t.NormalLocal(lx, z);
                if (n.Y < EnAzEgim) continue;
                if (b.KeepOut != null && b.KeepOut(p2)) continue;
                float y = t.SurfaceLocal(lx, z);
                float boy = Mathf.Lerp(BoyMin, BoyMax, H01(gx, gz, 3)) * th.CimenBoy;
                var basis = new Basis(Vector3.Up, H01(gx, gz, 4) * Mathf.Tau).Scaled(new Vector3(boy, boy, boy));
                xf.Add(new Transform3D(basis, new Vector3(x, y, z)));
                cd.Add(new Color(n.X, n.Z, sira, H01(gx, gz, 5)));
            }
        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseCustomData = true,
            Mesh = DemetMesh(_ayar.Duzlem, _ayar.Kat),
            InstanceCount = xf.Count,
        };
        for (int i = 0; i < xf.Count; i++)
        {
            mm.SetInstanceTransform(i, xf[i]);
            mm.SetInstanceCustomData(i, cd[i]);
        }
        if (p.Node == null)
        {
            p.Node = _havuz.Count > 0 ? _havuz.Pop() : null;
            if (p.Node == null)
            {
                p.Node = new MultiMeshInstance3D
                {
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                    ExtraCullMargin = 0.5f,   // rüzgârda salınan uçlar
                };
                AddChild(p.Node);
            }
        }
        p.Node.Name = $"Cimen_{ci}_{cj}";
        p.Node.MaterialOverride = b.Mat;
        p.Node.Multimesh = mm;
        p.Node.Visible = xf.Count > 0;
        p.Keep = keep;
        p.Kurulu = true;
    }
}
