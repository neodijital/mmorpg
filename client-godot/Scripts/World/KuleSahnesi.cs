// Nöbet Kulesi'nin tepesi (harita 13, tek kişilik kule; sunucu: internal/game/kule.go): bulut denizinin üstünde yuvarlak taş
// meydan, mazgallı korkuluk, sütunlar ve mangallar. Her kuşağın kendi göğü vardır (bolge_paletleri.json → "13_<gok>");
// oyuncu yükseldikçe şafaktan geceye, oradan Ejder'in kızıl göğüne geçilir. Bütün katlar aynı sahnede oynanır.
//
// Telefon için: gerçek ışık yok, zeminin deseni ve bulutlar gölgelendiricide hesaplanır (Stil/kule_zemin, kule_bulut),
// taş işi iki örgüdür, sütun ve mangallar MultiMesh.

using System.Collections.Generic;
using Godot;
using Mmo.Net.Proto;

public partial class KuleSahnesi : Node3D
{
    const float Kenar = 20.9f, KorkulukBoy = 1.05f, Govde = 46f, KorYeri = 0.80f;
    const string TasDoku = "large_grey_tiles.jpg", LevhaDoku = "pavingstones009.jpg", DuvarDoku = "castle_wall_varriation.jpg";
    const string SutunModel = "Kit_Zindan_Sutun", MangalModel = "Kit_Zindan_Mangal", HeykelModel = "Kit_Zindan_Heykel";

    static readonly Nature.Theme Tema = new() { Key = "zindan" };

    public static KuleSahnesi Instance { get; private set; }
    public static TowerDef Tarif => (NetworkManager.Instance?.Client?.Data ?? GameDB.Onizleme)?.Tower;
    public static bool Mi(int harita) => Tarif is { MapId: > 0 } d && d.MapId == harita;

    /// Şimdiki kuşağın göğü; palet anahtarı ve ışık bundan gelir. Denemede de elle verilebilir.
    public static string Gok { get; private set; } = "safak";
    public static string PaletAnahtari() => (Tarif?.MapId ?? 13) + "_" + Gok;

    /// Kakmanın ve mangalların ışığı kuşağın renginde.
    static Color GokRengi(string gok) => gok switch
    {
        "orman" => new Color(0.55f, 0.95f, 0.40f),
        "sis" => new Color(0.45f, 0.90f, 0.80f),
        "kizil" => new Color(1.0f, 0.48f, 0.20f),
        "alaca" => new Color(1.0f, 0.55f, 0.45f),
        "gece" => new Color(0.45f, 0.62f, 1.0f),
        "kor" => new Color(1.0f, 0.34f, 0.10f),
        "yildiz" => new Color(0.72f, 0.70f, 1.0f),
        "golge" => new Color(0.45f, 0.95f, 0.85f),
        "ejder" => new Color(1.0f, 0.22f, 0.10f),
        _ => new Color(1.0f, 0.72f, 0.28f),
    };

    public static IEnumerable<string> Dosyalar()
    {
        foreach (var d in new[] { TasDoku, LevhaDoku, DuvarDoku })
        {
            yield return "res://Doga/Zemin/" + d;
            yield return "res://Doga/Zemin/" + d.Replace(".jpg", "_nor.jpg");
        }
        foreach (var ad in new[] { SutunModel, MangalModel, HeykelModel, "Kit_Granit", "Kit_CokmusKule" }) yield return $"res://Doga/Bitki/{ad}.obj";
        // İlk kuşağın yaratıkları yükleme ekranında gelir; sonrakiler kat arasında okunur (Hazirla).
        if (Tarif is { Belts.Count: > 0 } d2) foreach (var y in KusakDosyalari(d2.Belts[0])) yield return y;
    }

    static IEnumerable<string> KusakDosyalari(TowerBelt b)
    {
        foreach (var m in b.Monsters) yield return MonsterView.Dosya(m);
        yield return MonsterView.Dosya(b.BossId);
    }

    ShaderMaterial _zemin;
    readonly List<ShaderMaterial> _bulut = new();
    float _guc = 0.7f, _gucHedef = 0.7f, _dalga = -1f;
    Color _isik = GokRengi("safak");
    readonly HashSet<string> _hazir = new();
    readonly List<Resource> _tut = new();
    double _renkSaati;

    public override void _EnterTree() => Instance = this;
    public override void _ExitTree() { if (Instance == this) Instance = null; }

    // ---------------------------------------------------------------- kule durumu

    /// Sunucudan gelen durum: gök, bekçi katında güçlenen ışık, sıradaki kuşağın modelleri.
    public void Durum(TowerState st)
    {
        if (!string.IsNullOrEmpty(st.Sky)) GokSec(st.Sky);
        _gucHedef = st.Boss && st.Phase == 1 ? 1.1f : 0.7f;
        if (Tarif is not { Belts.Count: > 0 } d) return;
        int kusak = Mathf.Max(0, st.Floor - 1) / 5;
        Hazirla(d.Belts[kusak % d.Belts.Count]);
        if (st.Floor % 5 >= 3 || st.Floor % 5 == 0 && st.Floor > 0) Hazirla(d.Belts[(kusak + 1) % d.Belts.Count]);
    }

    public static void GokSec(string gok) => Gok = gok;

    /// Kat temizlendi: ışık ortadan dışa yayılır.
    public void Dalga() => _dalga = 0f;

    /// Kuşağın modelleri dövüş sırasında takılmasın diye önceden, arka planda okunur.
    async void Hazirla(TowerBelt b)
    {
        if (!_hazir.Add(b.Name)) return;
        foreach (var yol in KusakDosyalari(b))
        {
            if (string.IsNullOrEmpty(yol) || !ResourceLoader.Exists(yol) || ResourceLoader.HasCached(yol)) continue;
            if (await WorldBuilder.ArkadaOku(yol) is { } r && IsInstanceValid(this)) _tut.Add(r);
            if (!IsInstanceValid(this)) return;
        }
    }

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _guc = Mathf.MoveToward(_guc, _gucHedef, dt * 1.2f);
        _isik = _isik.Lerp(GokRengi(Gok), Mathf.Min(1f, dt * 1.5f));
        if (_dalga >= 0f && (_dalga += dt / 1.1f) > 1f) _dalga = -1f;
        _zemin.SetShaderParameter("guc", _guc);
        _zemin.SetShaderParameter("isik", _isik);
        _zemin.SetShaderParameter("dalga", _dalga);
        YildizGuncelle(dt);
        // Bulutların rengi göğün paletinden (2 sn'lik geçişi izler).
        if ((_renkSaati -= delta) > 0 || StilOrtam.Instance is not { } so) return;
        _renkSaati = 0.1;
        var p = so.Simdi;
        Color ufuk = p.Ufuk.LinearToSrgb(), sis = p.Sis.LinearToSrgb(), gunes = p.Gunes.LinearToSrgb();
        foreach (var m in _bulut)
        {
            m.SetShaderParameter("ufuk", ufuk);
            m.SetShaderParameter("koyu", sis.Darkened(0.35f));
            m.SetShaderParameter("acik", ufuk.Lerp(gunes, 0.45f).Lightened(0.12f));
        }
    }

    // ---------------------------------------------------------------- kurulum

    public static Node3D Kur(Node3D dunya, MapDef m)
    {
        Gok = Tarif?.Belts.Count > 0 ? Tarif.Belts[0].Sky : "safak";
        var k = new KuleSahnesi { Name = "Harita" + m.Id, Position = new Vector3((m.Min.X + m.Max.X) / 2, 0, (m.Min.Z + m.Max.Z) / 2) };
        k.Insa();
        dunya.AddChild(k);
        return k;
    }

    void Insa()
    {
        _zemin = new ShaderMaterial { Shader = GD.Load<Shader>("res://Stil/kule_zemin.gdshader") };
        _zemin.SetShaderParameter("tas", Nature.Tex(TasDoku));
        _zemin.SetShaderParameter("tas_n", Nature.Tex(TasDoku.Replace(".jpg", "_nor.jpg")));
        _zemin.SetShaderParameter("levha", Nature.Tex(LevhaDoku));
        AddChild(new MeshInstance3D { Name = "Zemin", Mesh = Tepsi(Kenar, 72), MaterialOverride = _zemin, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });

        var duvar = new ShaderMaterial { Shader = GD.Load<Shader>("res://Stil/zindan.gdshader") };
        duvar.SetShaderParameter("doku", Nature.Tex(DuvarDoku));
        duvar.SetShaderParameter("doku_n", Nature.Tex(DuvarDoku.Replace(".jpg", "_nor.jpg")));
        duvar.SetShaderParameter("ton", new Color(0.90f, 0.87f, 0.84f));
        duvar.SetShaderParameter("canlilik", 0.5f);
        duvar.SetShaderParameter("gun", 1f);
        AddChild(new MeshInstance3D { Name = "Duvar", Mesh = Duvarlar(duvar), CastShadow = GeometryInstance3D.ShadowCastingSetting.On });

        // Sekiz yönde sütun ve heykel sırayla, aralarında mangallar; hepsi korkuluğun üstünde, yürünen yerin dışında.
        var sutun = new List<Transform3D>();
        var heykel = new List<Transform3D>();
        var mangal = new List<Transform3D>();
        var alev = new List<Transform3D>();
        Mesh ms = Nature.Model(SutunModel, Tema, null), mh = Nature.Model(HeykelModel, Tema, null), mm = Nature.Model(MangalModel, Tema, null);
        for (int i = 0; i < 8; i++)
        {
            float a = Mathf.Tau * i / 8, b = a + Mathf.Tau / 16;
            if (i % 2 == 0) Dik(ms, sutun, a, 22.5f, 0.5f, 7.6f);
            else Dik(mh, heykel, a, 22.5f, KorkulukBoy, 4.4f);
            Dik(mm, mangal, b, 21.7f, KorkulukBoy, 1.5f);
            var y = Yer(b, 21.7f, KorkulukBoy + 1.5f * KorYeri);
            alev.Add(new Transform3D(Basis.FromScale(new Vector3(1.5f, 1.9f, 1f)), y));
        }
        Coklu("Sutunlar", ms, sutun, true);
        Coklu("Heykeller", mh, heykel, true);
        Coklu("Mangallar", mm, mangal, false);
        Coklu("Alevler", JungleDekor.Alev(), alev, false);

        // Bulutların arasından çıkan uzak kayalar ve eski kule yıkıntıları: yükseklik ve uzaklık duygusu.
        var kaya = new List<Transform3D>();
        var yikik = new List<Transform3D>();
        Mesh mk = Nature.Model("Kit_Granit", Tema, null), my = Nature.Model("Kit_CokmusKule", Tema, null);
        var rng = new RandomNumberGenerator { Seed = 41 };
        for (int i = 0; i < 9; i++)
        {
            float a = Mathf.Tau * (i + rng.RandfRange(-0.3f, 0.3f)) / 9, r = rng.RandfRange(85, 210), boy = rng.RandfRange(26, 58) * (0.6f + r / 260f);
            bool kule = i % 3 == 1;
            Dik(kule ? my : mk, kule ? yikik : kaya, a, r, kule ? -17f : -16f - boy * 0.35f, kule ? 34f : boy, rng.RandfRange(0, 6.28f));
        }
        Coklu("UzakKayalar", mk, kaya, false);
        Coklu("UzakKuleler", my, yikik, false);

        Bulut(-13f, 0.020f, 0.45f, 0.44f, 760);
        Bulut(-20f, 0.011f, 0.25f, 0.20f, 800);
        Yildizlar();
    }

    MultiMeshInstance3D _yildiz;
    MeshInstance3D _ay;
    StandardMaterial3D _yildizMat, _ayMat;
    float _yildizPay;

    /// Gece kuşaklarında yıldızlar ve ay: gökyüzünün önünde iki çizim, gündüz kuşaklarında kapalı.
    void Yildizlar()
    {
        static StandardMaterial3D Parlak(Texture2D t) => new()
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded, Transparency = BaseMaterial3D.TransparencyEnum.Alpha, BlendMode = BaseMaterial3D.BlendModeEnum.Add,
            AlbedoTexture = t, DisableFog = true, CullMode = BaseMaterial3D.CullModeEnum.Disabled, VertexColorUseAsAlbedo = true, RenderPriority = -3,
        };
        static GradientTexture2D Leke(params (float yer, float a)[] d)
        {
            var g = new Gradient { Offsets = System.Array.ConvertAll(d, x => x.yer), Colors = System.Array.ConvertAll(d, x => new Color(1, 1, 1, x.a)) };
            return new GradientTexture2D { Gradient = g, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(1f, 0.5f), Width = 128, Height = 128 };
        }
        const int Adet = 420;
        const float Uzak = 620f;
        var rng = new RandomNumberGenerator { Seed = 7 };
        _yildizMat = Parlak(Leke((0f, 1f), (0.25f, 0.7f), (1f, 0f)));
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = new QuadMesh { Size = Vector2.One, Material = _yildizMat }, InstanceCount = Adet };
        for (int i = 0; i < Adet; i++)
        {
            float a = rng.RandfRange(0, Mathf.Tau), y = Mathf.Pow(rng.Randf(), 1.3f) * 0.92f + 0.05f, b = Mathf.Sqrt(1 - y * y);
            var yon = new Vector3(Mathf.Sin(a) * b, y, Mathf.Cos(a) * b);
            float boy = rng.RandfRange(1.4f, 2.6f) * (rng.Randf() < 0.06f ? 2.1f : 1f);
            mm.SetInstanceTransform(i, new Transform3D(Basis.LookingAt(yon, Vector3.Up).Scaled(Vector3.One * boy), yon * Uzak));
            mm.SetInstanceColor(i, new Color(1f, 1f, 1f).Lerp(rng.Randf() < 0.5f ? new Color(0.7f, 0.8f, 1f) : new Color(1f, 0.85f, 0.7f), 0.6f) * rng.RandfRange(0.5f, 1.5f));
        }
        _yildiz = new MultiMeshInstance3D { Name = "Yildizlar", Multimesh = mm, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false };
        AddChild(_yildiz);
        _ayMat = Parlak(Leke((0f, 1f), (0.42f, 0.95f), (0.46f, 0.22f), (1f, 0f)));
        var ay = new Vector3(0.34f, 0.40f, 0.85f).Normalized();
        _ay = new MeshInstance3D
        {
            Name = "Ay", Mesh = new QuadMesh { Size = Vector2.One * 120, Material = _ayMat }, Transform = new Transform3D(Basis.LookingAt(ay, Vector3.Up), ay * (Uzak - 20)),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false,
        };
        AddChild(_ay);
    }

    void YildizGuncelle(float dt)
    {
        float hedef = Gok switch { "yildiz" => 1f, "gece" => 0.75f, "golge" => 0.4f, _ => 0f };
        if (_yildizPay == hedef && _yildiz.Visible == hedef > 0) return;
        _yildizPay = Mathf.MoveToward(_yildizPay, hedef, dt * 0.5f);
        _yildiz.Visible = _ay.Visible = _yildizPay > 0;
        _yildizMat.AlbedoColor = new Color(1, 1, 1, _yildizPay);
        var renk = GokRengi(Gok).Lerp(Colors.White, 0.6f);
        _ayMat.AlbedoColor = new Color(renk, _yildizPay);
    }

    static Vector3 Yer(float aci, float r, float y) => new(Mathf.Sin(aci) * r, y, Mathf.Cos(aci) * r);

    /// Modeli boyu verilen yüksekliğe getirip, ortaya bakacak biçimde diker.
    static void Dik(Mesh m, List<Transform3D> l, float aci, float r, float y, float boy, float don = 0)
    {
        if (m == null) return;
        var k = m.GetAabb();
        float s = boy / Mathf.Max(k.Size.Y, 0.01f);
        l.Add(new Transform3D(new Basis(Vector3.Up, aci + Mathf.Pi + don).Scaled(Vector3.One * s), Yer(aci, r, y - k.Position.Y * s)));
    }

    void Coklu(string ad, Mesh mesh, List<Transform3D> x, bool engel)
    {
        if (mesh == null || x.Count == 0) return;
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = x.Count };
        for (int i = 0; i < x.Count; i++) mm.SetInstanceTransform(i, x[i]);
        var mmi = new MultiMeshInstance3D { Name = ad, Multimesh = mm, CastShadow = engel ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off };
        AddChild(mmi);
        if (engel) KameraEngel.Izle(mmi);
    }

    void Bulut(float y, float olcek, float hiz, float kapali, float r)
    {
        var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://Stil/kule_bulut.gdshader"), RenderPriority = _bulut.Count == 0 ? -1 : -2 };
        m.SetShaderParameter("olcek", olcek);
        m.SetShaderParameter("hiz", hiz);
        m.SetShaderParameter("kapali", kapali);
        m.SetShaderParameter("yaricap", r);
        _bulut.Add(m);
        AddChild(new MeshInstance3D
        {
            Name = "Bulut" + _bulut.Count, Mesh = Tepsi(r, 48), MaterialOverride = m, Position = new Vector3(0, y, 0),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    /// Düz daire.
    static ArrayMesh Tepsi(float r, int n)
    {
        var p = new Vector3[n + 1];
        var nor = new Vector3[n + 1];
        var idx = new int[n * 3];
        nor[n] = Vector3.Up;
        for (int i = 0; i < n; i++)
        {
            p[i] = Yer(Mathf.Tau * i / n, r, 0);
            nor[i] = Vector3.Up;
            (idx[i * 3], idx[i * 3 + 1], idx[i * 3 + 2]) = (n, (i + 1) % n, i);
        }
        return Orgu(p, nor, null, null, null, idx);
    }

    static ArrayMesh Orgu(Vector3[] p, Vector3[] n, Vector2[] uv, Color[] c, float[] t, int[] idx)
    {
        var d = new Godot.Collections.Array();
        d.Resize((int)Mesh.ArrayType.Max);
        d[(int)Mesh.ArrayType.Vertex] = p;
        d[(int)Mesh.ArrayType.Normal] = n;
        if (uv != null) d[(int)Mesh.ArrayType.TexUV] = uv;
        if (c != null) d[(int)Mesh.ArrayType.Color] = c;
        if (t != null) d[(int)Mesh.ArrayType.Tangent] = t;
        d[(int)Mesh.ArrayType.Index] = idx;
        var m = new ArrayMesh();
        m.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, d);
        return m;
    }

    /// Korkuluk (iç yüz, üst, dış yüz), mazgal dişleri ve bulutlara inen gövde: tek örgü.
    static ArrayMesh Duvarlar(Material m)
    {
        var p = new List<Vector3>();
        var n = new List<Vector3>();
        var uv = new List<Vector2>();
        var c = new List<Color>();
        var t = new List<float>();
        var idx = new List<int>();
        const int Dilim = 72;

        // Dönel yüzey parçası: a0-a1 açıları arasında, (r0,y0)'dan (r1,y1)'e. Yüzün yönü kesitin solu.
        void Parca(float a0, float a1, float r0, float y0, float r1, float y1)
        {
            int b = p.Count;
            float orta = (a0 + a1) / 2;
            var kes = new Vector2(r1 - r0, y1 - y0);
            var nk = new Vector2(kes.Y, -kes.X).Normalized();   // (r, y)
            float boy = kes.Length();
            foreach (var (a, u) in new[] { (a0, 0f), (a1, 1f) })
                foreach (var (r, y, v) in new[] { (r0, y0, 0f), (r1, y1, 1f) })
                {
                    p.Add(Yer(a, r, y));
                    n.Add((Yer(a, nk.X, 0) + new Vector3(0, nk.Y, 0)).Normalized());
                    float yatay = a * 21.5f;
                    uv.Add(new Vector2(yatay / 4.5f, -(Mathf.Abs(kes.Y) > 0.01f ? y : r) / 4.5f));
                    var tg = new Vector3(Mathf.Cos(a), 0, -Mathf.Sin(a));
                    t.Add(tg.X); t.Add(tg.Y); t.Add(tg.Z); t.Add(1f);
                    c.Add(new Color(0.02f, 0.015f, 0.01f));
                }
            _ = orta; _ = boy;
            idx.Add(b); idx.Add(b + 1); idx.Add(b + 2); idx.Add(b + 2); idx.Add(b + 1); idx.Add(b + 3);
        }

        void Yan(float a, float r0, float r1, float y0, float y1, int yon)
        {
            int b = p.Count;
            var nn = new Vector3(Mathf.Cos(a), 0, -Mathf.Sin(a)) * yon;
            foreach (var (r, y) in new[] { (r0, y0), (r1, y0), (r0, y1), (r1, y1) })
            {
                p.Add(Yer(a, r, y));
                n.Add(nn);
                uv.Add(new Vector2(r / 4.5f, -y / 4.5f));
                var tg = Yer(a, 1, 0);
                t.Add(tg.X); t.Add(tg.Y); t.Add(tg.Z); t.Add(1f);
                c.Add(new Color(0.02f, 0.015f, 0.01f));
            }
            if (yon > 0) idx.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 });
            else idx.AddRange(new[] { b, b + 1, b + 2, b + 1, b + 3, b + 2 });
        }

        // Kesit: iç yüz aşağıdan yukarı, üst içten dışa, dış yüz yukarıdan aşağı. Yönler aşağıda düzeltilir.
        var kesit = new[]
        {
            new Vector2(20.75f, 0f), new Vector2(20.75f, 0.22f), new Vector2(20.95f, 0.32f), new Vector2(20.95f, KorkulukBoy), new Vector2(22.6f, KorkulukBoy),
            new Vector2(22.6f, 0.45f), new Vector2(23.6f, 0.40f), new Vector2(23.6f, -0.5f), new Vector2(22.9f, -1.6f), new Vector2(22.9f, -9f), new Vector2(23.4f, -9.6f), new Vector2(23.4f, -10.6f), new Vector2(22.9f, -11.2f), new Vector2(24.5f, -Govde),
        };
        for (int i = 0; i < Dilim; i++)
        {
            float a0 = Mathf.Tau * i / Dilim, a1 = Mathf.Tau * (i + 1) / Dilim;
            for (int k = 0; k + 1 < kesit.Length; k++) Parca(a0, a1, kesit[k + 1].X, kesit[k + 1].Y, kesit[k].X, kesit[k].Y);
        }
        // Mazgal dişleri: korkuluğun dış yarısında.
        const int Dis = 40;
        const float U = KorkulukBoy + 0.75f;
        for (int i = 0; i < Dis; i++)
        {
            float a = Mathf.Tau * (i + 0.5f) / Dis, y = Mathf.Tau / Dis * 0.28f;
            float yakin = Mathf.PosMod(a + Mathf.Tau / 32, Mathf.Tau / 16) - Mathf.Tau / 32;
            if (Mathf.Abs(yakin) < Mathf.Tau / 80) continue;   // sütun, heykel ve mangalın yeri
            Parca(a - y, a + y, 21.75f, U, 21.75f, KorkulukBoy);
            Parca(a - y, a + y, 22.6f, U, 21.75f, U);
            Parca(a - y, a + y, 22.6f, KorkulukBoy, 22.6f, U);
            Yan(a + y, 21.75f, 22.6f, KorkulukBoy, U, 1);
            Yan(a - y, 21.75f, 22.6f, KorkulukBoy, U, -1);
        }
        var mesh = Orgu(p.ToArray(), n.ToArray(), uv.ToArray(), c.ToArray(), t.ToArray(), idx.ToArray());
        mesh.SurfaceSetMaterial(0, m);
        return mesh;
    }
}
