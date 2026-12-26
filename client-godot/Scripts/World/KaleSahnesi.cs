// Taht Vadisi (harita 11): Klan Kale Savaşı'nın yeri. Surlar, kuleler ve taht hazır modelden (Harita/savas_kalesi.glb,
// tools/meshy/kale_savas.py); kapı kanatları, sancaklar, dairelerin halkaları, kamplar ve ışık perdeleri burada kurulur
// ve savaşın durumuna (Kale.Durum, saniyede bir) göre değişir:
//   - yer el değiştirince bütün sancakları yukarıdan aşağı yeni klanın rengine ve armasına döner (Stil/klan_sancak),
//   - taht ve kule dairesinin yerdeki halkası sahibin renginde, alınırken alanın rengiyle dolar (Stil/kale_halka),
//   - kapı vuruldukça sarsılır, kırılınca bir kanadı devrilir; tahtı tutan klandan biri yaklaşınca kapalı kapı açılır,
//   - girilemeyen yerlerin (kamplar, iç avlu) sınırında sahibinin renginde ışık perdesi vardır (Stil/kale_perde).
// Zeminin yolları ve altıgen avlusu zemin gölgelendiricisinde (zemin_ortak: kale). Buradaki süslerde çarpışma yok.
// Yerleşim sunucuyla aynıdır (etkinlikler.yaml → kale); açılar derece, x'ten z'ye.

using System.Collections.Generic;
using Godot;
using Mmo.Net.Proto;

public partial class KaleSahnesi : Node3D
{
    public const int MapId = 11;
    const float Orta = 512f, Apotem = 52f, Uzak = 200f;
    static readonly float[] KapiAci = { 90f, 210f, 330f }, KuleAci = { 30f, 150f, 270f };
    const float DaireR = 12f, KampR = 22f;

    public MapDef Harita;
    public TerrainMap Arazi;

    // ---------------------------------------------------------------- zemin ve bitki örtüsü

    static Color C(string hex) => new(hex);

    /// Kurumuş çayır, çiğnenmiş toprak; kesilmiş ağaçların kütükleri ve kayalar.
    public static readonly Nature.Theme Tema = new()
    {
        Key = "taht_vadisi", RefGround = C("#4c5030"),
        TexA = "grass004.jpg", TexB = "forrest_ground_03.jpg", TexPath = "rocky_trail.jpg", TexPlaza = "cobblestone_square.jpg",
        TexRock = "aerial_rocks_02.jpg", RockTint = new Color(0.76f, 0.73f, 0.66f), RockHeight = 20f,
        TileA = 5f, TileB = 6f, BAmount = 0.42f, Tint = new Color(0.60f, 0.62f, 0.48f), PathWidth = 6.5f,
        Saturation = 0.92f, PathBright = 0.66f, PuruzAlt = 0.75f,
        CimenSerpme = 11f, Count = 3600, Groves = 74, GroveRadius = 27f, GroveShare = 0.72f, Hucre = 64f, KucukOran = 0.7f,
        Decors = new[]
        {
            new Nature.Decor(2.6f, 9f, 13f, "Meshy_Koru_a", "Meshy_Koru_b", "Meshy_Koru_c") { Tree = true },
            new Nature.Decor(1.2f, 9f, 13f, "Meshy_Hus_a", "Meshy_Hus_b", "Meshy_Hus_c") { Tree = true },
            new Nature.Decor(0.22f, 12f, 16f, "Kit_KadimAgac") { Tree = true },
            new Nature.Decor(0.30f, 7f, 10f, "Kit_KuruAgac") { Tree = true },
            new Nature.Decor(1.1f, 1.2f, 4.2f, "Kit_Granit") { Rock = true },
            new Nature.Decor(0.9f, 1.0f, 1.8f, "Kit_Kutuk"),
            new Nature.Decor(0.25f, 4.5f, 7.5f, "Kit_Devrik"),
            new Nature.Decor(0.12f, 3.5f, 5.5f, "Kit_YikikDuvar"),
            new Nature.Decor(0.5f, 1.0f, 2.0f, "Kit_TasYosun") { Rock = true },
            new Nature.Decor(5.0f, 0.85f, 1.3f, "Meshy_Cimen_Kuru_a", "Meshy_Cimen_Kuru_b", "Meshy_Cimen_Basak_a", "Meshy_Cimen_Basak_b", "Meshy_Cimen_Yesil_a") { Small = true },
            new Nature.Decor(0.7f, 0.6f, 1.0f, "Kit_CicekBeyaz", "Kit_CicekMor") { Small = true },
        },
    };

    /// Zemin gölgelendiricisinin kale ayarı: kapı yolları, halka yol, kamp ve kule meydanları, altıgen avlu.
    public static void Zemin(ShaderMaterial m, Rect2 area)
    {
        var o = area.Position + new Vector2(Orta, Orta);
        m.SetShaderParameter("kale", new Vector4(o.X, o.Y, Uzak, Mathf.DegToRad(KapiAci[0])));
        m.SetShaderParameter("path_ns", 0f);
        m.SetShaderParameter("path_ew", 0f);
        m.SetShaderParameter("plaza_center", o);
        m.SetShaderParameter("plaza_radius", Apotem - 1f);
        m.SetShaderParameter("tile_plaza", 5f);
        m.SetShaderParameter("plaza_bright", 0.5f);
        m.SetShaderParameter("path_shoulder", 2.4f);
    }

    /// Kale diliminde (x kapı yönü, y yana) yer; zemin_ortak kale_dilim ile aynı.
    static Vector2 Dilim(Vector2 q)
    {
        float t = Mathf.Tau / 3f;
        float a = Mathf.PosMod(Mathf.Atan2(q.Y, q.X) - Mathf.DegToRad(KapiAci[0]) + t / 2f, t) - t / 2f;
        return q.Length() * new Vector2(Mathf.Cos(a), Mathf.Abs(Mathf.Sin(a)));
    }

    /// Buraya süs konmaz mı: kale, yollar, kamplar, kuleler; ağaç kalenin çevresindeki açık savaş alanına da konmaz.
    /// p: haritanın kendi koordinatı.
    public static bool Dolu(Vector2 p, Nature.Decor d)
    {
        var q = p - new Vector2(Orta, Orta);
        float r = q.Length();
        if (r < 50f || (d.Tree && r < 122f)) return true;
        var k = Dilim(q);
        // Surların dışına kadar altıgen, köşelerde burçlar.
        if (Mathf.Max(k.X, k.X * 0.5f + k.Y * 0.8660254f) < (d.Small ? 56.5f : 61f)) return true;
        if (Mathf.Min(k.DistanceTo(new Vector2(52f, 30f)), k.DistanceTo(new Vector2(0, 60f))) < (d.Small ? 7f : 11f)) return true;
        var kamp = k - new Vector2(Uzak, 0);
        var kule = k - new Vector2(Uzak * 0.5f, Uzak * 0.8660254f);
        if (kamp.Length() < (d.Small ? 17f : d.Tree ? 34f : 27f) || kule.Length() < (d.Small ? 11.5f : d.Tree ? 24f : 15f)) return true;
        float pay = Tema.PathWidth * 0.5f + (d.Small ? 1.2f : d.Tree ? 6f : 3.5f);
        float yol = k.X < Uzak ? k.Y : kamp.Length();
        var yon = new Vector2(-0.5f, 0.8660254f);
        yol = Mathf.Min(yol, kamp.DistanceTo(yon * Mathf.Clamp(kamp.Dot(yon), 0, Uzak)));
        return yol < pay + 2f;   // yolun kıvrımı
    }

    /// Harita bellekten çıkınca paylaşılan örgü ve malzemeler (HaritaYukleyici).
    public static void Bosalt()
    {
        _bez.Clear();
        _ahsap = _demir = null;
        _mangal = null;
        System.Array.Clear(_kazik);
        _kabuk = null;
    }

    // ---------------------------------------------------------------- kurulum

    sealed class Yer3
    {
        public int Sahip = -1;
        public readonly List<ShaderMaterial> Sancak = new();
        public ShaderMaterial Halka, Perde;
        public float Gecis = 1f;
    }

    sealed class Kapi
    {
        public Node3D Kok, Sol, Sag;
        public Vector3 Yer;
        public float Aci, Sarsinti, Devrilme;
        public int Can = -1;
        public bool Kirik, Yakin;
    }

    readonly Yer3 _taht = new();
    readonly Yer3[] _kule = { new(), new(), new() }, _kamp = { new(), new(), new() };
    readonly Kapi[] _kapi = new Kapi[3];
    readonly RandomNumberGenerator _r = new() { Seed = 1111 };
    double _bak;
    CastleState _son;

    static Vector3 Yon(float derece) { float a = Mathf.DegToRad(derece); return new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); }

    float Yukseklik(Vector3 yerel) =>
        (Arazi != null ? Arazi.SurfaceLocal(Orta + yerel.X, Orta + yerel.Z) : 0f) - Position.Y;

    public override void _Ready()
    {
        float y = Arazi?.SurfaceLocal(Orta, Orta) ?? 0f;
        Position = new Vector3(Harita.Min.X + Orta, y, Harita.Min.Z + Orta);
        Surlar();
        Kapilar();
        Sancaklar();
        Halkalar();
        Kamplar();
        Uygula(Kale.Durum);
    }

    static List<MeshInstance3D> Orguler(Node n)
    {
        var l = new List<MeshInstance3D>();
        void Gez(Node x)
        {
            if (x is MeshInstance3D mi && mi.Mesh != null) l.Add(mi);
            foreach (var c in x.GetChildren()) Gez(c);
        }
        Gez(n);
        return l;
    }

    void Surlar()
    {
        const string yol = "res://Harita/savas_kalesi.glb";
        if (!ResourceLoader.Exists(yol)) { GD.PushError($"[Kale] {yol} yok"); return; }
        var model = ResourceLoader.Load<PackedScene>(yol).Instantiate<Node3D>();
        model.Name = "Surlar";
        AddChild(model);
        foreach (var mi in Orguler(model))
        {
            string ad = mi.Name.ToString();
            // Dışarıdaki kuleler kendi zemininin yüksekliğine oturur.
            if (ad.StartsWith("SavasKulesi")) mi.Position += Vector3.Up * (Yukseklik(mi.Position) - 0.1f);
            bool kucuk = ad.StartsWith("Heykel");
            mi.VisibilityRangeEnd = kucuk ? 170f : 900f;
            mi.VisibilityRangeEndMargin = 15f;
            KameraEngel.Izle(mi, Position.Y + 0.6f);
            GolgeVekili.Kur(mi, kucuk ? 0.1f : 0.25f);
        }
    }

    void Kapilar()
    {
        const string yol = "res://Harita/savas_kapisi.glb";
        var sahne = ResourceLoader.Exists(yol) ? ResourceLoader.Load<PackedScene>(yol) : null;
        for (int i = 0; i < 3; i++)
        {
            var n = Yon(KapiAci[i]);
            var kok = new Node3D { Name = "Kapi" + i };
            AddChild(kok);
            // X kanatların açıldığı yan, Z dışarı.
            kok.Transform = new Transform3D(new Basis(Vector3.Up.Cross(n), Vector3.Up, n), n * (Apotem - 1.6f));
            var k = _kapi[i] = new Kapi { Kok = kok, Yer = Position + n * Apotem };
            if (sahne == null) continue;
            var m = sahne.Instantiate<Node3D>();
            foreach (var mi in Orguler(m))
            {
                bool sol = mi.Name.ToString().Contains("Sol");
                var mentese = new Node3D { Name = sol ? "Sol" : "Sag", Position = new Vector3(sol ? -3.3f : 3.3f, 0, 0) };
                kok.AddChild(mentese);
                mi.GetParent().RemoveChild(mi);
                mi.Owner = null;
                mi.Transform = Transform3D.Identity;
                mentese.AddChild(mi);
                mi.VisibilityRangeEnd = 320f;
                if (sol) k.Sol = mentese; else k.Sag = mentese;
            }
            m.QueueFree();
        }
    }

    // ---------------------------------------------------------------- sancaklar

    static readonly Dictionary<Vector2, PlaneMesh> _bez = new();

    internal static Mesh Bez(Vector2 boy)
    {
        if (!_bez.TryGetValue(boy, out var m) || !IsInstanceValid(m))
            _bez[boy] = m = new PlaneMesh { Size = boy, SubdivideWidth = 5, SubdivideDepth = 13, Orientation = PlaneMesh.OrientationEnum.Z, CenterOffset = new Vector3(0, -boy.Y / 2, 0) };
        return m;
    }

    static Material _ahsap, _demir;
    static StandardMaterial3D _kabuk;
    static Material Ahsap => IsInstanceValid(_ahsap) ? _ahsap : _ahsap = new StandardMaterial3D
    {
        AlbedoTexture = GD.Load<Texture2D>("res://Doga/Agac/kabuk.jpg"), AlbedoColor = new Color(0.42f, 0.33f, 0.25f), Roughness = 0.9f, MetallicSpecular = 0.2f,
    };
    static Material Demir => IsInstanceValid(_demir) ? _demir : _demir = new StandardMaterial3D
    {
        AlbedoTexture = Nature.Tex("granite_tile_04.jpg"), AlbedoColor = new Color(0.20f, 0.18f, 0.17f), Metallic = 0.5f, Roughness = 0.55f,
    };

    /// Sancağın kolu: yatay ağaç, iki ucunda sivri demir. En 1 m; örnek X'te uzatılır.
    internal static ArrayMesh Kol()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        var yat = new Basis(Vector3.Back, Mathf.Pi / 2);
        st.AppendFrom(new CylinderMesh { TopRadius = 0.055f, BottomRadius = 0.055f, Height = 1.12f, RadialSegments = 8, Rings = 1 }, 0, new Transform3D(yat, Vector3.Zero));
        st.SetMaterial(Ahsap);
        var m = st.Commit();
        var d = new SurfaceTool();
        d.Begin(Mesh.PrimitiveType.Triangles);
        foreach (int s in new[] { -1, 1 })
            d.AppendFrom(new CylinderMesh { TopRadius = 0f, BottomRadius = 0.10f, Height = 0.12f, RadialSegments = 8, Rings = 1 }, 0,
                new Transform3D(new Basis(Vector3.Back, -s * Mathf.Pi / 2), new Vector3(s * 0.62f, 0, 0)));
        d.SetMaterial(Demir);
        return d.Commit(m);
    }

    /// Yere ya da burca dikilen direk (1 m; örnek Y'de uzatılır) ve tepesindeki demir uç.
    internal static ArrayMesh Direk()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        st.AppendFrom(new CylinderMesh { TopRadius = 0.07f, BottomRadius = 0.12f, Height = 1f, RadialSegments = 10, Rings = 1 }, 0, new Transform3D(Basis.Identity, new Vector3(0, 0.5f, 0)));
        st.SetMaterial(Ahsap);
        var m = st.Commit();
        var d = new SurfaceTool();
        d.Begin(Mesh.PrimitiveType.Triangles);
        d.AppendFrom(new CylinderMesh { TopRadius = 0f, BottomRadius = 0.13f, Height = 0.09f, RadialSegments = 8, Rings = 1 }, 0, new Transform3D(Basis.Identity, new Vector3(0, 1.045f, 0)));
        foreach (float y in new[] { 0.32f, 0.66f, 0.985f })
            d.AppendFrom(new CylinderMesh { TopRadius = 0.125f, BottomRadius = 0.125f, Height = 0.016f, RadialSegments = 10, Rings = 1 }, 0, new Transform3D(Basis.Identity, new Vector3(0, y, 0)));
        d.SetMaterial(Demir);
        return d.Commit(m);
    }

    readonly List<Transform3D> _kollar = new(), _direkler = new();

    /// Aynı yere ait, aynı boydaki sancaklar tek çizim. yerler: bezin üst ortası ve baktığı yön.
    void Sancak(string ad, Yer3 yer, Vector2 boy, List<(Vector3 ust, Vector3 yon)> yerler, float salinim = 1f)
    {
        var mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://Stil/klan_sancak.gdshader") };
        mat.SetShaderParameter("boy", boy);
        mat.SetShaderParameter("salinim", salinim);
        yer.Sancak.Add(mat);
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = Bez(boy), InstanceCount = yerler.Count };
        for (int i = 0; i < yerler.Count; i++)
        {
            var (ust, yon) = yerler[i];
            var b = new Basis(Vector3.Up.Cross(yon).Normalized(), Vector3.Up, yon);
            mm.SetInstanceTransform(i, new Transform3D(b, ust + yon * 0.07f));
            _kollar.Add(new Transform3D(b * Basis.FromScale(new Vector3(boy.X * 1.02f, 1.2f, 1.2f)), ust));
        }
        AddChild(new MultiMeshInstance3D
        {
            Name = ad, Multimesh = mm, MaterialOverride = mat, ExtraCullMargin = 1f, VisibilityRangeEnd = 420f,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        });
    }

    void DirekDik(Vector3 dip, float boy, float en = 1f) =>
        _direkler.Add(new Transform3D(Basis.FromScale(new Vector3(en, boy, en)), dip));

    void Sancaklar()
    {
        // Surların dışı ve içi. Kenar ekseni: n dışarı, s yana.
        var sur = new List<(Vector3, Vector3)>();
        foreach (float a in KapiAci)
        {
            Vector3 n = Yon(a), s = Vector3.Up.Cross(n);
            foreach (int i in new[] { -1, 1 })
            {
                sur.Add((n * (Apotem + 2.75f) + s * (i * 16.6f) + Vector3.Up * 9.2f, n));
                sur.Add((n * (Apotem - 2.75f) + s * (i * 16.2f) + Vector3.Up * 8.8f, -n));
            }
        }
        foreach (float a in KuleAci)
        {
            Vector3 n = Yon(a), s = Vector3.Up.Cross(n);
            foreach (int i in new[] { -1, 1 })
                sur.Add((n * (Apotem + 2.75f) + s * (i * 12f) + Vector3.Up * 9.2f, n));
        }
        foreach (float a in new[] { 30f, 150f })
        {
            Vector3 n = Yon(a), s = Vector3.Up.Cross(n);
            foreach (int i in new[] { -1, 1 }) sur.Add((n * (Apotem - (i > 0 ? 2.75f : 2.75f)) + s * (i * 17.5f) + Vector3.Up * 8.8f, -n));
        }
        Sancak("SurSancak", _taht, new Vector2(2.3f, 5.6f), sur);

        // Baş kulenin tahta bakan yüzünde büyük sancak, tepesinde direkte bir tane daha.
        var kuzey = Yon(270f);
        Sancak("BasSancak", _taht, new Vector2(4.4f, 9.5f), new() { (kuzey * (Apotem + 6.5f - 9.9f) + Vector3.Up * 21.5f, -kuzey) });
        var tepe = kuzey * (Apotem + 6.5f) + Vector3.Up * 26f;
        DirekDik(tepe, 8.5f, 1.6f);
        Sancak("TepeSancak", _taht, new Vector2(3f, 6f), new() { (tepe + Vector3.Up * 8.1f + Vector3.Back * 0.25f, Vector3.Back) }, 1.5f);
        // Tahtın iki yanı.
        var taht = new List<(Vector3, Vector3)>();
        foreach (int i in new[] { -1, 1 })
        {
            var dip = new Vector3(i * 4.35f, 0.3f, -2.0f);
            DirekDik(dip, 6.2f);
            taht.Add((dip + new Vector3(0, 5.9f, 0.14f), Vector3.Back));
        }
        Sancak("TahtSancak", _taht, new Vector2(1.7f, 4.4f), taht, 0.7f);

        // Savaş kuleleri: gövdede üç sancak, burçta direk.
        for (int k = 0; k < 3; k++)
        {
            var o = Yon(KuleAci[k]) * Uzak;
            o.Y = Yukseklik(o) - 0.1f;
            var l = new List<(Vector3, Vector3)>();
            for (int i = 0; i < 3; i++)
            {
                var n = Yon(KuleAci[k] + 180f + i * 120f);
                l.Add((o + n * 5.0f + Vector3.Up * 8.3f, n));
            }
            Sancak("KuleSancak" + k, _kule[k], new Vector2(2.2f, 5f), l);
            var dip = o + Vector3.Up * 13f;
            DirekDik(dip, 7f, 1.3f);
            var yon = -Yon(KuleAci[k]);
            Sancak("KuleTepe" + k, _kule[k], new Vector2(2.6f, 5f), new() { (dip + Vector3.Up * 6.7f + yon * 0.2f, yon) }, 1.5f);
        }

        // Kamplar: kaleye bakan ağızda iki direk, arkada komuta çadırının yanında bir büyük.
        for (int k = 0; k < 3; k++)
        {
            var d = Yon(KapiAci[k]);
            var s = Vector3.Up.Cross(d);
            var l = new List<(Vector3, Vector3)>();
            foreach (int i in new[] { -1, 1 })
            {
                var dip = d * (Uzak - 19.5f) + s * (i * 6.2f);
                dip.Y = Yukseklik(dip) - 0.2f;
                DirekDik(dip, 7f);
                l.Add((dip + Vector3.Up * 6.7f - d * 0.16f, -d));
            }
            Sancak("KampSancak" + k, _kamp[k], new Vector2(1.9f, 4.6f), l);
            var arka = d * (Uzak + 12.5f) + s * 5.6f;
            arka.Y = Yukseklik(arka) - 0.2f;
            DirekDik(arka, 10f, 1.2f);
            Sancak("KampBuyuk" + k, _kamp[k], new Vector2(2.8f, 6.4f), new() { (arka + Vector3.Up * 9.6f - d * 0.2f, -d) }, 1.3f);
        }

        Coklu("Kollar", Kol(), _kollar, 320f, false);
        Coklu("Direkler", Direk(), _direkler, 420f, true);
    }

    void Coklu(string ad, Mesh mesh, List<Transform3D> x, float mesafe, bool golge)
    {
        if (mesh == null || x.Count == 0) return;
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = x.Count };
        for (int i = 0; i < x.Count; i++) mm.SetInstanceTransform(i, x[i]);
        AddChild(new MultiMeshInstance3D
        {
            Name = ad, Multimesh = mm, VisibilityRangeEnd = mesafe,
            CastShadow = golge ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    // ---------------------------------------------------------------- halkalar ve perdeler

    void Halkalar()
    {
        _taht.Halka = Halka("TahtHalka", Vector3.Zero);
        for (int k = 0; k < 3; k++) _kule[k].Halka = Halka("KuleHalka" + k, Yon(KuleAci[k]) * Uzak);
        // İç avlunun ağzı (tahta bakan kemer) ve kampların çevresi.
        _taht.Perde = Perde("AvluPerde", new[] { new Vector3(-2.95f, 0, -32f), new Vector3(2.95f, 0, -32f) }, 5.2f, 0f);
        for (int k = 0; k < 3; k++)
        {
            var o = Yon(KapiAci[k]) * Uzak;
            var p = new Vector3[65];
            for (int i = 0; i <= 64; i++)
            {
                p[i] = o + Yon(i * 360f / 64f) * KampR;
                p[i].Y = Yukseklik(p[i]);
            }
            _kamp[k].Perde = Perde("KampPerde" + k, p, 2.4f, 34f);
        }
    }

    ShaderMaterial Halka(string ad, Vector3 o)
    {
        const int N = 96;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.TriangleStrip);
        for (int i = 0; i <= N; i++)
            for (int k = 0; k < 2; k++)
            {
                var p = o + Yon(-90f + i * 360f / N) * (DaireR - 1.05f + k * 1.1f);
                p.Y = Yukseklik(p) + 0.07f;
                st.SetUV(new Vector2(k, i / (float)N));
                st.SetNormal(Vector3.Up);
                st.AddVertex(p);
            }
        var mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://Stil/kale_halka.gdshader") };
        mat.SetShaderParameter("yaricap", DaireR);
        AddChild(new MeshInstance3D
        {
            Name = ad, Mesh = st.Commit(), MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = 130f,
        });
        return mat;
    }

    ShaderMaterial Perde(string ad, Vector3[] yol, float boy, float yakin)
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.TriangleStrip);
        float u = 0;
        for (int i = 0; i < yol.Length; i++)
        {
            if (i > 0) u += yol[i].DistanceTo(yol[i - 1]);
            for (int k = 0; k < 2; k++)
            {
                st.SetUV(new Vector2(u, k));
                st.SetNormal(Vector3.Up);
                st.AddVertex(yol[i] + Vector3.Up * (k * boy + 0.05f));
            }
        }
        var mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://Stil/kale_perde.gdshader") };
        mat.SetShaderParameter("yakin", yakin);
        AddChild(new MeshInstance3D
        {
            Name = ad, Mesh = st.Commit(), MaterialOverride = mat, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = 160f,
        });
        return mat;
    }

    // ---------------------------------------------------------------- kamplar ve savaş alanının süsleri

    /// Bir öbeğin (kamp, kapı yolu, avlu) süsleri: aynı model tek MultiMesh.
    sealed class Obek
    {
        public readonly Dictionary<Mesh, (List<Transform3D> x, bool golge)> G = new();
        public readonly List<Transform3D> Alev = new();
    }

    static Mesh Kit(string ad) => Nature.Model(ad, Tema, null);

    /// Kit modelini koyar: boy en büyük kenarı (m), yaw derece (modelin önü +Z), gomulme toprağa giren pay.
    void Koy(Obek o, string kit, Vector3 yer, float boy, float yaw, bool golge = true, float gomulme = 0.03f, float egik = 0f, float yukari = 0f)
    {
        var mesh = Kit(kit);
        if (mesh == null) return;
        var kutu = mesh.GetAabb();
        float s = boy / Mathf.Max(kutu.Size.X, Mathf.Max(kutu.Size.Y, kutu.Size.Z));
        var b = new Basis(Vector3.Up, Mathf.DegToRad(yaw));
        if (egik != 0) b *= new Basis(Vector3.Right, Mathf.DegToRad(egik));
        yer.Y = Yukseklik(yer) - kutu.Position.Y * s - kutu.Size.Y * s * gomulme + yukari;
        Ekle(o, mesh, new Transform3D(b.Scaled(Vector3.One * s), yer), golge);
    }

    static void Ekle(Obek o, Mesh mesh, Transform3D x, bool golge)
    {
        if (!o.G.TryGetValue(mesh, out var l)) o.G[mesh] = l = (new(), golge);
        l.x.Add(x);
    }

    void AlevKoy(Obek o, Vector3 yer, float boy, float yukari)
    {
        yer.Y = Yukseklik(yer) + yukari;
        o.Alev.Add(new Transform3D(Basis.FromScale(Vector3.One * boy), yer));
    }

    void Bitir(string ad, Obek o, float mesafe)
    {
        var kok = new Node3D { Name = ad };
        AddChild(kok);
        int n = 0;
        foreach (var (mesh, (x, golge)) in o.G)
        {
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = mesh, InstanceCount = x.Count };
            for (int i = 0; i < x.Count; i++)
            {
                mm.SetInstanceTransform(i, x[i]);
                float v = _r.RandfRange(0.84f, 1.06f);
                mm.SetInstanceColor(i, new Color(v, v, v));
            }
            var mmi = new MultiMeshInstance3D { Name = $"{ad}_{n++}", Multimesh = mm, VisibilityRangeEndMargin = 10f };
            GraphicsQuality.KumeKaydet(mmi, mesafe, golge);
            kok.AddChild(mmi);
        }
        if (o.Alev.Count == 0) return;
        var am = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = JungleDekor.Alev(), InstanceCount = o.Alev.Count };
        for (int i = 0; i < o.Alev.Count; i++) am.SetInstanceTransform(i, o.Alev[i]);
        kok.AddChild(new MultiMeshInstance3D
        {
            Name = ad + "_alev", Multimesh = am, VisibilityRangeEnd = mesafe * 1.5f, ExtraCullMargin = 2f, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    /// Bu sahnenin Tripo modelleri (metre ölçüsünde; yükleme ekranında okunur). Yoksa kodla çizilen kullanılır.
    public static readonly string[] Modeller = { "Kit_KaleMangal", "Kit_SivriKazik" };

    static Mesh _mangal;

    /// Ayaklı demir mangal (kapı ve taht yanlarında).
    static Mesh Mangal()
    {
        if (IsInstanceValid(_mangal)) return _mangal;
        if ((_mangal = Kit("Kit_KaleMangal")) != null) return _mangal;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        void S(float ust, float alt, float h, float y, int n = 14) => st.AppendFrom(
            new CylinderMesh { TopRadius = ust, BottomRadius = alt, Height = h, RadialSegments = n, Rings = 1 }, 0, new Transform3D(Basis.Identity, new Vector3(0, y, 0)));
        S(0.05f, 0.07f, 1.05f, 0.62f, 8);
        S(0.52f, 0.20f, 0.34f, 1.30f);
        S(0.56f, 0.56f, 0.06f, 1.48f);
        S(0.12f, 0.12f, 0.07f, 0.72f, 10);
        for (int i = 0; i < 3; i++)
        {
            var b = new Basis(Vector3.Up, i * Mathf.Tau / 3) * new Basis(Vector3.Right, 0.95f);
            st.AppendFrom(new CylinderMesh { TopRadius = 0.035f, BottomRadius = 0.05f, Height = 0.75f, RadialSegments = 6, Rings = 1 }, 0,
                new Transform3D(b, b.Y * -0.32f + new Vector3(0, 0.22f + 0.19f, 0)));
        }
        st.SetMaterial(Demir);
        return _mangal = st.Commit();
    }

    static readonly Mesh[] _kazik = new Mesh[4];

    static StandardMaterial3D KabukMalzeme => IsInstanceValid(_kabuk) ? _kabuk : _kabuk = new StandardMaterial3D
    {
        AlbedoTexture = GD.Load<Texture2D>("res://Doga/Agac/kabuk.jpg"), VertexColorUseAsAlbedo = true, Roughness = 0.95f, MetallicSpecular = 0.15f,
    };

    /// Kabuklu ağaç gövdesinden kazık (k: 0-2): hafif eğri, boğumlu, ucu baltayla dört yüzlü yontulmuş, dibi çamurlu.
    /// k = 3: kazıkların yaslandığı yatay kütük (iki ucu kesik).
    static Mesh Kazik(int k)
    {
        if (IsInstanceValid(_kazik[k])) return _kazik[k];
        if (k < 3 && (_kazik[k] = Kit("Kit_SivriKazik")) != null) return _kazik[k];
        const int Yuz = 9;
        var r = new RandomNumberGenerator { Seed = (ulong)(71 + k) };
        bool kutuk = k == 3;
        float[] y = kutuk ? new[] { 0f, 0.02f, 0.7f, 1.5f, 2.3f, 3.1f, 3.78f, 3.8f } : new[] { 0f, 0.35f, 0.8f, 1.3f, 1.8f, 2.25f, 2.42f, 2.75f, 3.05f };
        float faz = r.RandfRange(0, 6), egri = kutuk ? 0.03f : r.RandfRange(0.05f, 0.10f);
        var budak = new float[Yuz];
        for (int i = 0; i < Yuz; i++) budak[i] = r.RandfRange(0.86f, 1.12f);
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        for (int h = 0; h < y.Length; h++)
        {
            bool uc = !kutuk && h >= 6, kesik = kutuk && (h == 0 || h == y.Length - 1);
            float cap = kesik ? 0.02f : kutuk ? 0.13f : uc ? 0.125f * (3.05f - y[h]) / 0.63f + 0.008f : Mathf.Lerp(0.18f, 0.135f, y[h] / 2.42f);
            cap *= uc || kesik ? 1f : r.RandfRange(0.92f, 1.08f);
            var orta = new Vector3(Mathf.Cos(faz), 0, Mathf.Sin(faz)) * egri * Mathf.Sin(y[h] / 3.05f * Mathf.Pi);
            var renk = uc ? new Color(0.98f, 0.90f, 0.78f) : kesik ? new Color(0.9f, 0.82f, 0.7f)
                : !kutuk && h < 3 ? new Color(0.40f, 0.33f, 0.27f).Lerp(new Color(0.70f, 0.62f, 0.54f), h / 2f) : new Color(0.72f, 0.64f, 0.56f);
            for (int i = 0; i <= Yuz; i++)
            {
                float a = i * Mathf.Tau / Yuz;
                // Yontulmuş uç dört düz yüz: açı en yakın yüze göre daralır.
                float duz = uc && h > 6 ? 0.80f / Mathf.Max(Mathf.Abs(Mathf.Cos(a + faz)), Mathf.Abs(Mathf.Sin(a + faz))) : budak[i % Yuz];
                st.SetColor(renk);
                st.SetUV(new Vector2(i / (float)Yuz, (uc ? y[h] * 0.35f : y[h]) * 0.9f + k * 0.23f));
                st.AddVertex(orta + new Vector3(Mathf.Cos(a) * cap * duz, y[h], Mathf.Sin(a) * cap * duz));
            }
        }
        for (int h = 0; h < y.Length - 1; h++)
            for (int i = 0; i < Yuz; i++)
            {
                int a = h * (Yuz + 1) + i, b = a + Yuz + 1;
                foreach (int n in new[] { a, a + 1, b, a + 1, b + 1, b }) st.AddIndex(n);
            }
        st.GenerateNormals();
        st.SetMaterial(KabukMalzeme);
        return _kazik[k] = st.Commit();
    }

    void MangalKoy(Obek o, Vector3 yer)
    {
        yer.Y = Yukseklik(yer);
        Ekle(o, Mangal(), new Transform3D(new Basis(Vector3.Up, _r.RandfRange(0, 6)), yer), true);
        AlevKoy(o, yer, 1.7f, 1.38f);
    }

    /// Sivri kazık sırası: ucu yon'a eğik.
    void KazikSirasi(Obek o, Vector3 a, Vector3 b, Vector3 yon)
    {
        float uz = a.DistanceTo(b);
        var dogrultu = (b - a) / uz;
        float yaw = Mathf.Atan2(yon.X, yon.Z);
        for (float t = 0; t < uz; t += _r.RandfRange(0.65f, 0.95f))
        {
            var p = a + dogrultu * t;
            p.Y = Yukseklik(p) - 0.35f;
            var bz = new Basis(Vector3.Up, yaw + _r.RandfRange(-0.12f, 0.12f)) * new Basis(Vector3.Right, _r.RandfRange(0.62f, 0.85f));
            Ekle(o, Kazik(_r.RandiRange(0, 2)), new Transform3D(bz.Scaled(Vector3.One * _r.RandfRange(0.7f, 0.95f)), p), true);
        }
        // Kazıkların altından geçen, uçları yere gömülü kısa ayaklara oturan kütük.
        for (float t = 0; t < uz; t += 3.4f)
        {
            float boy = Mathf.Min(1f, (uz - t + 0.4f) / 3.8f);
            var p = a + dogrultu * (t - 0.2f) + yon * 0.80f;
            var q = p + dogrultu * 3.8f * boy;
            p.Y = Yukseklik(p) + 0.42f;
            q.Y = Yukseklik(q) + 0.42f;
            var ek = (q - p).Normalized();
            var yan = ek.Cross(Vector3.Up).Normalized();
            Ekle(o, Kazik(3), new Transform3D(new Basis(yan, ek * boy, yan.Cross(ek)), p), true);
            var ayak = p + dogrultu * 0.35f;
            ayak.Y = Yukseklik(ayak) + 0.62f;   // ters dikilir: sivri uç toprağın içinde, küt dip kütüğe dayanır
            Ekle(o, Kazik(1), new Transform3D(new Basis(Vector3.Up, t) * new Basis(Vector3.Right, Mathf.Pi), ayak + yon * 0.2f), true);
        }
    }

    void AtesYeri(Obek o, Vector3 yer)
    {
        Koy(o, "Kit_Ates", yer, 1.7f, _r.RandfRange(0, 360), false);
        AlevKoy(o, yer, 2.0f, 0.12f);
        for (int i = 0; i < 8; i++) Koy(o, "Kit_TasYosun", yer + Yon(i * 45f) * 1.25f, _r.RandfRange(0.5f, 0.7f), i * 77f, false);
        for (int i = 0; i < 3; i++) Koy(o, "Kit_KutukBos", yer + Yon(i * 120f + 40f) * 3.1f, 1.7f, 90f - (i * 120f + 40f) + 90f, false);
    }

    void Kamplar()
    {
        for (int k = 0; k < 3; k++)
        {
            var o = new Obek();
            var d = Yon(KapiAci[k]);                       // kaleden dışarı
            var s = Vector3.Up.Cross(d);
            var orta = d * Uzak;
            // y: kaleye doğru (+), x: yana.
            Vector3 P(float x, float y) => orta + s * x - d * y;
            float Bak(Vector3 p, Vector3 nereye) { var v = nereye - p; return Mathf.RadToDeg(Mathf.Atan2(v.X, v.Z)); }
            // Komuta çadırı ortada, arkasında yarım daire çadırlar.
            var ck = P(0, -14.5f);
            Koy(o, "Kit_BezCadir", ck, 7.6f, Bak(ck, orta));
            foreach (float a in new[] { -74f, -47f, 47f, 74f, -101f, 101f })
            {
                var p = P(Mathf.Sin(Mathf.DegToRad(a)) * 16.5f, -Mathf.Cos(Mathf.DegToRad(a)) * 16.5f);
                Koy(o, "Kit_BezCadir", p, _r.RandfRange(4.9f, 5.5f), Bak(p, orta) + _r.RandfRange(-12, 12));
            }
            AtesYeri(o, P(-9.5f, -5.5f));
            AtesYeri(o, P(9.5f, -5.5f));
            Koy(o, "Kit_AtArabasi", P(14.5f, 6.5f), 4.6f, Bak(P(14.5f, 6.5f), orta) + 70);
            Koy(o, "Kit_ElArabasi", P(-14f, 7.5f), 2.2f, _r.RandfRange(0, 360));
            Koy(o, "Kit_OdunYigini", P(-5.2f, -12.5f), 2.6f, Bak(P(-5.2f, -12.5f), orta));
            Koy(o, "Kit_BaltaliKutuk", P(-7.6f, -10.6f), 1.4f, 40);
            Koy(o, "Kit_Saman", P(16.8f, 3.2f), 1.5f, 20);
            Koy(o, "Kit_Saman", P(17.4f, 1.6f), 1.4f, 75);
            foreach (var (x, y) in new[] { (4.6f, -11.4f), (5.5f, -10.8f), (4.9f, -10.3f), (-15.2f, 4.6f), (-16f, 5.4f), (13f, -9.2f) })
                Koy(o, "Kit_Fici", P(x, y), _r.RandfRange(0.95f, 1.15f), _r.RandfRange(0, 360));
            foreach (var (x, y, b) in new[] { (6.8f, -11.9f, 1.3f), (-13.2f, -9.4f, 1.2f), (-14.8f, 6.6f, 1.1f) })
                Koy(o, "Kit_SandikEski", P(x, y), b, _r.RandfRange(0, 360));
            foreach (int i in new[] { -1, 1 })
            {
                Koy(o, "Kit_Fener", P(i * 4.6f, 18.2f), 3.1f, Bak(P(i * 4.6f, 18.2f), P(0, 18f)), false);
                Koy(o, "Kit_Fener", P(i * 7.5f, -11f), 2.8f, Bak(P(i * 7.5f, -11f), orta), false);
                // Ağzın iki yanında kaleye eğik kazıklar.
                KazikSirasi(o, P(i * 8.2f, 20.5f), P(i * 14.8f, 17.2f), -d);
            }
            // Arkayı ve yanları çeviren çit.
            for (float a = -118f; a <= 118.1f; a += 7.9f)
            {
                if (_r.Randf() < 0.08f) continue;
                float r = Mathf.DegToRad(a);
                var p = P(Mathf.Sin(r) * 21.3f, -Mathf.Cos(r) * 21.3f);
                Koy(o, "Kit_TahtaCit", p, 3.05f, Bak(p, orta) + _r.RandfRange(-3, 3), false);
            }
            Bitir("Kamp" + k, o, 230f);

            // Kapıya giden yol: devrilmiş arabalar, dağılmış yük, kazık sıraları, yıkık siper duvarları.
            var y2 = new Obek();
            Vector3 Q(float x, float r) => d * r + s * x;
            foreach (var (x, r, i) in new[] { (9.5f, 78f, 1), (-9.5f, 78f, -1), (11f, 108f, 1), (-12f, 116f, -1) })
                KazikSirasi(y2, Q(x, r), Q(x + i * 7.5f, r + 3f), d);
            Koy(y2, "Kit_AtArabasi", Q(11f, 134f), 4.4f, _r.RandfRange(0, 360), egik: 24, gomulme: 0.12f);
            Koy(y2, "Kit_Tekerlek", Q(8.4f, 131f), 1.3f, 30, egik: 78, gomulme: 0.1f);
            Koy(y2, "Kit_Tekerlek", Q(-10.5f, 96f), 1.3f, 130, egik: 80, gomulme: 0.1f);
            Koy(y2, "Kit_YikikDuvar", Q(-15f, 98f), 6f, Bak(Q(-15f, 98f), Vector3.Zero));
            Koy(y2, "Kit_YikikDuvar", Q(16f, 92f), 5.4f, Bak(Q(16f, 92f), Vector3.Zero) + 14);
            Koy(y2, "Kit_YikikDuvar", Q(-14f, 150f), 5f, Bak(Q(-14f, 150f), Vector3.Zero) - 20);
            foreach (var (x, r) in new[] { (9.4f, 136.6f), (-9f, 98f), (12.6f, 95f), (-8.6f, 148f), (13f, 131f) })
                Koy(y2, _r.Randf() < 0.5f ? "Kit_Fici" : "Kit_SandikEski", Q(x, r), _r.RandfRange(0.9f, 1.2f), _r.RandfRange(0, 360), egik: _r.RandfRange(0, 1) < 0.4f ? 85 : 0);
            foreach (var (x, r) in new[] { (-22f, 82f), (24f, 104f), (-26f, 124f), (21f, 148f), (-20f, 140f), (28f, 84f) })
                Koy(y2, "Kit_Kutuk", Q(x + _r.RandfRange(-3, 3), r + _r.RandfRange(-3, 3)), _r.RandfRange(1.1f, 1.7f), _r.RandfRange(0, 360));
            // Surların önünde kayalar ve yanmış ağaçlar: açık alanda göz derinliği tutsun.
            foreach (int i in new[] { -1, 1 })
            {
                foreach (var (x, r, b) in new[] { (17f, 69f, 2.6f), (20.5f, 71f, 1.7f), (34f, 72f, 3.4f), (31f, 96f, 2.2f), (44f, 92f, 4.2f), (47f, 95f, 2.0f), (38f, 118f, 2.8f) })
                    Koy(y2, "Kit_Granit", Q(i * x + _r.RandfRange(-3, 3), r + _r.RandfRange(-3, 3)), b * _r.RandfRange(0.85f, 1.15f), _r.RandfRange(0, 360), gomulme: 0.18f);
                foreach (var (x, r) in new[] { (27f, 90f), (41f, 106f), (23f, 128f) })
                    Koy(y2, "Kit_KuruAgac", Q(i * x + _r.RandfRange(-4, 4), r + _r.RandfRange(-4, 4)), _r.RandfRange(6.5f, 9f), _r.RandfRange(0, 360));
                for (int k2 = 0; k2 < 7; k2++)
                    Koy(y2, "Kit_TasYosun", Q(i * _r.RandfRange(12, 46), _r.RandfRange(64, 120)), _r.RandfRange(0.7f, 1.5f), _r.RandfRange(0, 360), false);
            }
            foreach (int i in new[] { -1, 1 }) MangalKoy(y2, Q(i * 4.9f, 60.6f));
            Bitir("Yol" + k, y2, 190f);
        }

        // Avlu: kapıların iç yanında, iç avlunun ağzında ve tahtın çevresinde mangallar; köşelerde yük ve silah sandıkları.
        var av = new Obek();
        foreach (float a in KapiAci)
        {
            Vector3 n = Yon(a), s = Vector3.Up.Cross(n);
            foreach (int i in new[] { -1, 1 }) MangalKoy(av, n * 46.8f + s * (i * 6.2f));
        }
        foreach (int i in new[] { -1, 1 }) MangalKoy(av, new Vector3(i * 5.6f, 0, -28.6f));
        foreach (float a in new[] { 45f, 135f, 225f, 315f }) MangalKoy(av, Yon(a) * 14.6f);
        foreach (float a in new[] { 0f, 60f, 120f, 180f })
        {
            Vector3 n = Yon(a), s = Vector3.Up.Cross(n);
            var p = n * 48f;
            for (int i = 0; i < 4; i++) Koy(av, "Kit_Fici", p + s * (i * 1.15f - 2f) + n * _r.RandfRange(-0.4f, 0.4f), _r.RandfRange(0.95f, 1.15f), _r.RandfRange(0, 360));
            Koy(av, "Kit_SandikEski", p - n * 1.8f + s * 1.6f, 1.25f, 30 + a);
            if (a is 0f or 180f) Koy(av, "Kit_AtArabasi", n * 42.5f + s * 5.5f, 4.4f, a + 40);
            else Koy(av, "Kit_Saman", p - n * 1.7f - s * 2.2f, 1.4f, a);
        }
        Bitir("Avlu", av, 170f);
    }

    // ---------------------------------------------------------------- savaşın durumu

    static Vector3 Renk3(Color c) { return new Vector3(c.R, c.G, c.B); }

    void SahipYap(Yer3 y, int sahip)
    {
        if (y.Sahip == sahip) return;
        bool ilk = y.Sahip < 0;
        foreach (var m in y.Sancak)
        {
            m.SetShaderParameter("eski", Kale.BezRengi(Mathf.Max(y.Sahip, 0)));
            m.SetShaderParameter("eski_arma", Mathf.Max(y.Sahip, 0));
            m.SetShaderParameter("renk", Kale.BezRengi(sahip));
            m.SetShaderParameter("arma", sahip);
            m.SetShaderParameter("gecis", ilk ? 1f : 0f);
        }
        y.Halka?.SetShaderParameter("sahip", Kale.Renk(sahip));
        y.Perde?.SetShaderParameter("renk", Kale.Renk(sahip));
        y.Gecis = ilk ? 1f : 0f;
        y.Sahip = sahip;
    }

    static void HalkaYap(ShaderMaterial m, CastlePoint p)
    {
        m.SetShaderParameter("pay", p.CapBy == 0 ? 0f : p.CapPct / 100f);
        m.SetShaderParameter("alan", Kale.Renk(p.CapBy));
        m.SetShaderParameter("cekisme", p.Contested ? 1f : 0f);
    }

    static readonly CastlePoint Bos = new();

    void Uygula(CastleState d)
    {
        _son = d;
        SahipYap(_taht, d?.Throne?.Owner ?? 0);
        HalkaYap(_taht.Halka, d?.Throne ?? Bos);
        for (int i = 0; i < 3; i++)
        {
            var p = d != null && i < d.Towers.Count ? d.Towers[i] : Bos;
            SahipYap(_kule[i], p.Owner);
            HalkaYap(_kule[i].Halka, p);
            int kimin = 0;
            if (d != null) foreach (var t in d.Teams) if (t.Base == i + 1) kimin = t.Id;
            SahipYap(_kamp[i], kimin);
            // Kendi yerinde perde soluk; savaş başlamadan ve başkasınınkinde belirgin. Boş kampta yok.
            _kamp[i].Perde.SetShaderParameter("guc", kimin == 0 ? 0f : kimin == d.MyTeam && d.Phase == 1 ? 0.35f : 1f);
            KapiDurumu(i, d != null && i < d.Gates.Count ? d.Gates[i] : null);
        }
        int taht = d?.Throne?.Owner ?? 0;
        _taht.Perde.SetShaderParameter("guc", taht == 0 ? 0f : taht == d.MyTeam && d.Phase == 1 ? 0.35f : 1f);
    }

    void KapiDurumu(int i, CastleGateState g)
    {
        var k = _kapi[i];
        int can = g?.Hp ?? 1;
        bool kirik = g?.Open ?? false;
        if (k.Can >= 0 && can < k.Can && !kirik) k.Sarsinti = 1f;
        if (kirik && !k.Kirik && k.Can > 0)
        {
            Ses.Cal("kirildi", k.Yer);
            Ses.Cal("darbe", k.Yer);
            KirikParcalari(k);
        }
        else if (kirik && k.Can < 0) k.Devrilme = 1f;   // geldiğimizde zaten kırıktı
        if (k.Kirik && !kirik && k.Sag != null)
        {
            // Savaş bitti ya da yenisi başladı: devrilen kanat menteşesine döner.
            k.Devrilme = 0f;
            k.Sag.Position = new Vector3(3.3f, 0, 0);
            k.Sag.RemoveMeta("oturdu");
        }
        k.Kirik = kirik;
        k.Can = can;
    }

    /// Kapı kırılınca savrulan tahta parçaları ve toz: bir kez, 4 sn'de silinir.
    void KirikParcalari(Kapi k)
    {
        var tahta = new CpuParticles3D
        {
            Emitting = true, OneShot = true, Explosiveness = 0.95f, Amount = 26, Lifetime = 2.2f,
            Mesh = new BoxMesh { Size = new Vector3(0.9f, 0.09f, 0.2f), Material = Ahsap },
            EmissionShape = CpuParticles3D.EmissionShapeEnum.Box, EmissionBoxExtents = new Vector3(2.6f, 2.4f, 0.3f),
            Direction = new Vector3(0, 0.4f, -1f), Spread = 40f, InitialVelocityMin = 3f, InitialVelocityMax = 8f, Gravity = new Vector3(0, -12f, 0),
            AngularVelocityMin = -300, AngularVelocityMax = 300, AngleMin = -180, AngleMax = 180, ScaleAmountMin = 0.5f, ScaleAmountMax = 1.3f,
            Position = new Vector3(0, 2.8f, 0), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        k.Kok.AddChild(tahta);
        GetTree().CreateTimer(4).Timeout += () => { if (IsInstanceValid(tahta)) tahta.QueueFree(); };
        ElementFx.Toz(this, k.Yer + Vector3.Up * 0.2f, 2.6f);
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        var d = Kale.Durum;
        if (!ReferenceEquals(d, _son)) Uygula(d);
        foreach (var y in Yerler())
        {
            if (y.Gecis >= 1f) continue;
            y.Gecis = Mathf.Min(1f, y.Gecis + dt / 1.6f);
            foreach (var m in y.Sancak) m.SetShaderParameter("gecis", y.Gecis);
        }
        _bak -= delta;
        bool bak = _bak <= 0;
        if (bak) _bak = 0.2;
        foreach (var k in _kapi)
        {
            if (k?.Sol == null || k.Sag == null) continue;
            if (bak) k.Yakin = !k.Kirik && SahipYakin(k.Yer);
            float hedef = k.Kirik ? 1.85f : k.Yakin ? 1.5f : 0f;
            if (k.Aci == hedef && k.Sarsinti <= 0 && k.Devrilme is 0f or 1f && (!k.Kirik || k.Devrilme == 1f)) { if (!k.Kirik || k.Sag.HasMeta("oturdu")) continue; }
            k.Aci = Mathf.MoveToward(k.Aci, hedef, dt * (k.Kirik ? 7f : 3.2f));
            k.Sarsinti = Mathf.Max(0, k.Sarsinti - dt * 3f);
            if (k.Kirik) k.Devrilme = Mathf.Min(1f, k.Devrilme + dt * 1.4f);
            float t = Mathf.Sin(k.Sarsinti * 26f) * 0.035f * k.Sarsinti;
            // İçeri (−Z) açılır.
            k.Sol.Rotation = new Vector3(0, k.Aci + t, 0);
            if (!k.Kirik) k.Sag.Rotation = new Vector3(0, -k.Aci - t, 0);
            else
            {
                // Sağ kanat menteşesinden kopar, içeri devrilir.
                float e = k.Devrilme * k.Devrilme;
                k.Sag.Rotation = new Vector3(-e * 1.52f, -0.35f * k.Devrilme, 0);
                k.Sag.Position = new Vector3(3.3f + 0.4f * k.Devrilme, 0.22f * e, -0.5f * k.Devrilme);
                if (k.Devrilme >= 1f && k.Aci == hedef) k.Sag.SetMeta("oturdu", true);
            }
        }
    }

    IEnumerable<Yer3> Yerler()
    {
        yield return _taht;
        foreach (var y in _kule) yield return y;
        foreach (var y in _kamp) yield return y;
    }

    /// Tahtı tutan klandan biri kapının dibinde mi: kapalı kapı onlara açılır.
    bool SahipYakin(Vector3 kapi)
    {
        int s = _taht.Sahip;
        if (s <= 0) return false;
        const float r2 = 6.5f * 6.5f;
        float Uz(Vector3 p) { p -= kapi; return p.X * p.X + p.Z * p.Z; }
        if (Kale.Takimim == s && LocalPlayer.Instance is { } ben && Uz(ben.GlobalPosition) < r2) return true;
        if (WorldView.Instance != null)
            foreach (var e in WorldView.Instance.Entities)
                if (IsInstanceValid(e) && e.Team == s && !e.Dead && Uz(e.GlobalPosition) < r2) return true;
        return false;
    }
}
