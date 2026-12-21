// Element efektleri: ateş (#FF7A1A), buz (#5FE3FF), yıldırım (#B48CFF, beyaz çekirdek). Element, skill'in
// yetenekler.yaml'daki "element" alanından gelir (Element.OfSkill).
//   - Vuruş: menzilli tek hedef büyüde mermi (ateş topu, buz mızrağı) ya da anlık şimşek; varınca çarpma patlaması.
//   - Alan: yere atılan büyülerde (sunucu: WorldUpdate.areas) Alev Yağmuru, Meteor, Buz Kafesi; diğerlerinde halka + patlama.
//   - Durum: vurulan hedefte kısa yanma, kırağı, elektrik çarpması; "don" etkisi sürerken buz kabuğu.
//   - Direnç: hedefin direnci yüksekse (CombatEvent.resisted) çarpma sönük ve küçük çizilir.
// Hepsi GL Compatibility'de çalışır: CPUParticles3D, unshaded katkılı malzeme, prosedürel doku (dosya yok).
// Her efekt 100 parçacığın altında; "Pil tasarrufu" grafik ayarında parçacık sayıları yarıya iner.

using System;
using System.Collections.Generic;
using Godot;

public static partial class ElementFx
{
    /// Düşük grafik ayarında parçacıklar yarıya iner.
    static float Carpan => GraphicsQuality.P.Efekt;
    static int N(float n) => Mathf.Max(2, Mathf.RoundToInt(n * Carpan));

    // ------------------------------------------------------------ telefon bütçesi
    //
    // Kendi efektimiz ve bize gelen vuruşun efekti her zaman çizilir. Başkalarının efekti: kendimizden UzakSinir
    // metreden uzaksa hiç, ekranda AzamiEfekt kadar efekt oynuyorsa yenisi çizilmez (yalnız hasar yazısı kalır).
    // Yol haritası: "Animasyon eksikleri ve skill efektleri" belgesi, Telefon bütçesi.

    public const int AzamiEfekt = 24;
    public const float UzakSinir = 25f;

    /// Bu efekt çizilsin mi. benim: kendi skill'imiz ya da bize gelen vuruş; yer: efektin dünyadaki yeri.
    public static bool Cizilsin(bool benim, Vector3 yer)
    {
        if (benim) return true;
        if (FxOmur.Aktif >= AzamiEfekt) return false;
        var me = LocalPlayer.Instance;
        return me == null || me.GlobalPosition.DistanceSquaredTo(yer) <= UzakSinir * UzakSinir;
    }

    /// Mermi hızı (m/sn).
    const float MermiHizi = 24f;

    // ------------------------------------------------------------ ortak kaynaklar

    static Texture2D _nokta;
    static readonly Dictionary<(Color, bool), StandardMaterial3D> MatCache = new();
    static readonly Dictionary<(bool, BaseMaterial3D.BillboardModeEnum), StandardMaterial3D> ParcaCache = new();

    /// Ortası beyaz, kenarı saydam yumuşak nokta (bütün parçacıklar).
    static Texture2D Nokta()
    {
        if (_nokta != null) return _nokta;
        var g = new Gradient
        {
            Offsets = new[] { 0f, 0.35f, 1f },
            Colors = new[] { new Color(1, 1, 1, 1), new Color(1, 1, 1, 0.55f), new Color(1, 1, 1, 0) },
        };
        _nokta = new GradientTexture2D
        {
            Gradient = g, Width = 64, Height = 64, Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(0.5f, 0f),
        };
        return _nokta;
    }

    /// Parçacık malzemesi; renk parçacığın kendi renginden gelir. Katkılı (add) parlar ama açık zeminde beyaza
    /// kaçar: renkli parçacıklar karışımlı (mix), yalnız çekirdek ve kıvılcımlar katkılı.
    static StandardMaterial3D ParcaMat(bool add = false,
        BaseMaterial3D.BillboardModeEnum bb = BaseMaterial3D.BillboardModeEnum.Particles)
    {
        if (ParcaCache.TryGetValue((add, bb), out var m)) return m;
        m = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            BlendMode = add ? BaseMaterial3D.BlendModeEnum.Add : BaseMaterial3D.BlendModeEnum.Mix,
            VertexColorUseAsAlbedo = true,
            AlbedoTexture = Nokta(),
            BillboardMode = bb,
            BillboardKeepScale = true,
            DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
            DisableReceiveShadows = true,
        };
        ParcaCache[(add, bb)] = m;
        return m;
    }

    /// Düz renk, parlayan katı parça (şimşek çizgisi, buz dikeni, kabuk).
    static StandardMaterial3D Parlak(Color c, bool add = true)
    {
        var key = (c, add);
        if (MatCache.TryGetValue(key, out var m)) return m;
        m = new StandardMaterial3D
        {
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            AlbedoColor = c,
            Transparency = c.A < 1f || add ? BaseMaterial3D.TransparencyEnum.Alpha : BaseMaterial3D.TransparencyEnum.Disabled,
            BlendMode = add ? BaseMaterial3D.BlendModeEnum.Add : BaseMaterial3D.BlendModeEnum.Mix,
            DisableReceiveShadows = true,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
        MatCache[key] = m;
        return m;
    }

    static Gradient Solma(Color bas, Color son) => new()
    {
        Offsets = new[] { 0f, 0.6f, 1f },
        Colors = new[] { bas, son, new Color(son.R, son.G, son.B, 0f) },
    };

    /// Parçacık yayıcı. Bir kerelik (patlama) ya da süre boyunca akan.
    static CpuParticles3D Parcacik(Node3D parent, int amount, float life, float size, Color bas, Color son,
        bool tekSefer = true, bool yerel = false, bool add = false, Vector2? boyut = null,
        BaseMaterial3D.BillboardModeEnum bb = BaseMaterial3D.BillboardModeEnum.Particles)
    {
        var p = new CpuParticles3D
        {
            Amount = amount,
            Lifetime = life,
            OneShot = tekSefer,
            Explosiveness = tekSefer ? 0.9f : 0f,
            LocalCoords = yerel,
            Mesh = new QuadMesh { Size = boyut ?? new Vector2(size, size), Material = ParcaMat(add, bb) },
            ColorRamp = Solma(bas, son),
            ScaleAmountMin = 0.6f,
            ScaleAmountMax = 1.2f,
            ScaleAmountCurve = KuculmeEgrisi(),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Emitting = true,
        };
        parent.AddChild(p);
        return p;
    }

    static Curve _kucul;
    static Curve KuculmeEgrisi()
    {
        if (_kucul != null) return _kucul;
        _kucul = new Curve();
        _kucul.AddPoint(new Vector2(0, 1));
        _kucul.AddPoint(new Vector2(1, 0.2f));
        return _kucul;
    }

    static FxOmur Kok(Node parent, Vector3 pos, float sure, string ad, bool topLevel = true)
    {
        var o = new FxOmur { Name = ad, Sure = sure, TopLevel = topLevel };
        parent.AddChild(o);
        if (topLevel) o.GlobalPosition = pos;
        else o.Position = pos;
        return o;
    }

    static Color Sonuk(Color c, bool sonuk) => sonuk ? c.Lerp(new Color(0.6f, 0.6f, 0.62f), 0.55f) with { A = 0.5f } : c;

    // ------------------------------------------------------------ vuruş

    /// Element büyüsü bir hedefe vurdu. kaynak: vuranın gövdesi (menzilli büyüde mermi oradan çıkar), hedef: vurulanın
    /// gövdesi (canlı izlenir), menzilli: mermi/şimşek çizilsin mi, sonuk: hedefin direnci yüksek.
    public static void Vurus(Node parent, Func<Vector3> kaynak, Node3D hedef, float hedefBoy, Elem e, bool menzilli,
        bool sonuk, bool kritik)
    {
        if (e == Elem.Yok || hedef == null) return;
        Vector3 Hedef() => GodotObject.IsInstanceValid(hedef) ? hedef.GlobalPosition + Vector3.Up * hedefBoy * 0.55f : Vector3.Zero;
        void Var()
        {
            if (!GodotObject.IsInstanceValid(hedef)) return;
            Carpma(parent, Hedef(), e, sonuk, kritik);
            Durum(hedef, hedefBoy, e, sonuk);
        }
        if (!menzilli || kaynak == null) { Var(); return; }
        if (e == Elem.Yildirim)
        {
            Simsek(parent, kaynak(), Hedef(), sonuk);
            Var();
            return;
        }
        Mermi(parent, kaynak(), Hedef, e, Var);
    }

    /// Ateş topu ya da buz mızrağı: kaynaktan hedefe uçar (hedef kaçarsa izler), varınca bitti() çağrılır.
    static void Mermi(Node parent, Vector3 from, Func<Vector3> to, Elem e, Action bitti)
    {
        var c = Element.Renk(e);
        float sure = Mathf.Clamp(from.DistanceTo(to()) / MermiHizi, 0.12f, 0.8f);
        var o = Kok(parent, from, sure + 0.5f, "Mermi");
        var govde = new Node3D();
        o.AddChild(govde);
        if (e == Elem.Buz)
        {
            // Buz mızrağı: uzun sivri kristal.
            var m = new MeshInstance3D
            {
                Mesh = new CylinderMesh { TopRadius = 0f, BottomRadius = 0.13f, Height = 0.9f, RadialSegments = 5, Rings = 1 },
                MaterialOverride = Parlak(new Color(0.75f, 0.97f, 1f, 0.9f), add: false),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                RotationDegrees = new Vector3(-90, 0, 0),   // ucu ileri (-Z)
            };
            govde.AddChild(m);
        }
        var cekirdek = new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = Vector2.One * (e == Elem.Alev ? 1.0f : 0.6f) },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        // QuadMesh + Particles billboard malzemesi tek ağda da kameraya döner.
        var cm = (StandardMaterial3D)ParcaMat(true).Duplicate();
        cm.BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled;
        cm.VertexColorUseAsAlbedo = false;
        cm.AlbedoColor = e == Elem.Alev ? new Color(1f, 0.75f, 0.35f) : new Color(0.75f, 0.97f, 1f);
        cekirdek.MaterialOverride = cm;
        govde.AddChild(cekirdek);
        // İz: dünyada kalan parçacıklar.
        var iz = e == Elem.Alev
            ? Parcacik(govde, N(26), 0.4f, 0.55f, new Color(1f, 0.62f, 0.12f), new Color(0.75f, 0.15f, 0.02f, 0.8f), tekSefer: false)
            : Parcacik(govde, N(26), 0.4f, 0.32f, new Color(0.7f, 0.95f, 1f), new Color(0.2f, 0.7f, 0.95f, 0.8f), tekSefer: false);
        iz.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
        iz.EmissionSphereRadius = 0.12f;
        iz.Gravity = e == Elem.Alev ? new Vector3(0, 1.5f, 0) : new Vector3(0, -1.5f, 0);
        iz.InitialVelocityMin = 0.2f;
        iz.InitialVelocityMax = 0.8f;
        iz.Spread = 180f;

        bool vardi = false;
        o.Tik = (k, t) =>
        {
            if (vardi) return;
            float a = Mathf.Clamp(t / sure, 0f, 1f);
            var hedef = to();
            var p = from.Lerp(hedef, a) + Vector3.Up * Mathf.Sin(a * Mathf.Pi) * 0.4f;
            var yon = hedef - from;
            govde.GlobalPosition = p;
            if (yon.LengthSquared() > 0.01f) govde.LookAt(p + yon, Vector3.Up);
            if (a >= 1f)
            {
                vardi = true;
                cekirdek.Visible = false;
                foreach (var ch in govde.GetChildren()) if (ch is MeshInstance3D mi) mi.Visible = false;
                iz.Emitting = false;
                bitti?.Invoke();
            }
        };
    }

    // ------------------------------------------------------------ ok (Okçu yolu)

    /// Ok hızı (m/sn).
    const float OkHizi = 38f;

    /// Okun uçuş süresi (sn): hasar yazısı ve isabet ışıltısı ok değince çıksın diye (WorldView.ShowCombat).
    public static float OkUcus(float mesafe) => Mathf.Clamp(mesafe / OkHizi, 0.06f, 0.5f);

    /// Okun boyu (m). Yavuz'un modeli (Silahlar/ok.glb, 21.12.2026: "zarif ve küçük").
    const float OkBoyu = 0.6f;
    static PackedScene _okModel;
    static bool _okModelArandi;

    /// Okun görünüşü govde'ye eklenir (-Z ileri, ortası düğümde): Silahlar/ok.glb (sap y=0, uç y=1); yoksa basit
    /// silindir sap, koni uç ve çapraz tüyler.
    static void OkGovdesi(Node3D govde)
    {
        if (!_okModelArandi)
        {
            _okModelArandi = true;
            if (ResourceLoader.Exists("res://Silahlar/ok.glb")) _okModel = ResourceLoader.Load<PackedScene>("res://Silahlar/ok.glb");
        }
        var off = GeometryInstance3D.ShadowCastingSetting.Off;
        if (_okModel != null)
        {
            var m = _okModel.Instantiate<Node3D>();
            // Model +Y (uç) → -Z (ileri); kuyruk +Z'de, ortası düğümde.
            m.Transform = new Transform3D(new Basis(Vector3.Right, -Mathf.Pi / 2) * Basis.FromScale(Vector3.One * OkBoyu),
                new Vector3(0, 0, OkBoyu * 0.5f));
            foreach (var n in m.FindChildren("*", "GeometryInstance3D", true, false)) ((GeometryInstance3D)n).CastShadow = off;
            govde.AddChild(m);
            return;
        }
        // -Z ileri: silindirler Y ekseninde, -90° X dönüşüyle ileri bakar.
        float y = OkBoyu / 0.75f;
        govde.AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 0.012f, BottomRadius = 0.012f, Height = 0.75f * y, RadialSegments = 5, Rings = 1 },
            MaterialOverride = Parlak(new Color(0.55f, 0.38f, 0.2f), add: false),
            CastShadow = off, RotationDegrees = new Vector3(-90, 0, 0),
        });
        govde.AddChild(new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 0f, BottomRadius = 0.035f, Height = 0.12f, RadialSegments = 4, Rings = 1 },
            MaterialOverride = Parlak(new Color(0.82f, 0.85f, 0.9f), add: false),
            CastShadow = off, RotationDegrees = new Vector3(-90, 0, 0), Position = new Vector3(0, 0, -0.43f * y),
        });
        var tuy = new MeshInstance3D
        {
            Mesh = new BoxMesh { Size = new Vector3(0.07f, 0.005f, 0.14f) },
            MaterialOverride = Parlak(new Color(0.95f, 0.95f, 0.92f), add: false),
            CastShadow = off, Position = new Vector3(0, 0, 0.31f * y),
        };
        var tuy2 = (MeshInstance3D)tuy.Duplicate();
        tuy2.RotationDegrees = new Vector3(0, 0, 90);
        govde.AddChild(tuy);
        govde.AddChild(tuy2);
    }

    /// Değen ok hedefte bu kadar saplı kalır (sn), son SapliSonum saniyede küçülüp kaybolur.
    const float Sapli = 0.8f, SapliSonum = 0.15f;

    /// Yaydan çıkan ok (sunucu: WorldUpdate.arrows): from'dan to()'ya hafif kavisle uçar; boşa gittiyse varınca kaybolur.
    /// Gövde ahşap, uç çelik, arkada beyaz tüyler; arkasında kısa, soluk bir iz.
    /// saplan: oku yiyen varlık (boşa giden okta null). Verilirse ok değdiği anda ucunda silah renginde (isilti)
    /// küçük ışıltı çıkar, ok 0,8 sn hedefe saplı kalıp onunla birlikte yürür (animasyon yol haritası 3. aşama).
    public static void Ok(Node parent, Vector3 from, Func<Vector3> to, Node3D saplan = null, Color? isilti = null)
    {
        float sure = OkUcus(from.DistanceTo(to()));
        var o = Kok(parent, from, sure + (saplan != null ? Sapli + 0.05f : 0.05f), "Ok");
        var govde = new Node3D();
        o.AddChild(govde);
        OkGovdesi(govde);
        var iz = Parcacik(govde, N(10), 0.18f, 0.08f, new Color(1f, 1f, 0.95f, 0.5f), new Color(0.8f, 0.8f, 0.8f, 0f), tekSefer: false);
        iz.Spread = 0f;
        iz.InitialVelocityMin = 0f;
        iz.InitialVelocityMax = 0f;
        iz.Gravity = Vector3.Zero;

        bool vardi = false;
        Transform3D yerel = default;
        o.Tik = (k, t) =>
        {
            if (vardi)
            {
                // Saplı ok: hedefle birlikte yürür, sonunda küçülüp kaybolur.
                if (!GodotObject.IsInstanceValid(saplan) || !govde.Visible) { govde.Visible = false; return; }
                float kalan = sure + Sapli - t;
                govde.GlobalTransform = saplan.GlobalTransform * yerel;
                if (kalan < SapliSonum) govde.Scale = Vector3.One * Mathf.Max(kalan / SapliSonum, 0.01f);
                if (kalan <= 0f) govde.Visible = false;
                return;
            }
            float a = Mathf.Clamp(t / sure, 0f, 1f);
            var hedef = to();
            float kavis = Mathf.Min(0.6f, from.DistanceTo(hedef) * 0.03f);
            var p = from.Lerp(hedef, a) + Vector3.Up * Mathf.Sin(a * Mathf.Pi) * kavis;
            // Kavisin teğeti yönünde baksın.
            var ileri = (hedef - from) + Vector3.Up * Mathf.Cos(a * Mathf.Pi) * Mathf.Pi * kavis;
            govde.GlobalPosition = p;
            if (ileri.LengthSquared() > 0.0001f && Mathf.Abs(ileri.Normalized().Dot(Vector3.Up)) < 0.99f)
                govde.LookAt(p + ileri, Vector3.Up);
            if (a >= 1f)
            {
                vardi = true;
                iz.Emitting = false;
                if (saplan == null || !GodotObject.IsInstanceValid(saplan)) { govde.Visible = false; return; }
                // Okun ortası hedefin göğüs merkezine vardı: geri çekilir, ucu merkezin 0,1 m önünde kalır (gövdeye
                // girmiş görünür, öbür yandan çıkmaz). Işıltı ucun girdiği yüzeyde.
                var ileriYon = -govde.GlobalTransform.Basis.Z.Normalized();
                govde.GlobalPosition = p - ileriYon * (OkBoyu * 0.5f + 0.1f);
                yerel = saplan.GlobalTransform.AffineInverse() * govde.GlobalTransform;
                if (isilti is Color renk) Isilti(parent, p - ileriYon * 0.18f, renk, false);
            }
        };
    }

    /// Yıldırım: iki nokta arasında zikzak çizgi (mor kalın dış, beyaz ince çekirdek), 0,22 sn titreyip söner.
    static void Simsek(Node parent, Vector3 from, Vector3 to, bool sonuk, float kalinlik = 1f)
    {
        var o = Kok(parent, Vector3.Zero, 0.34f, "Simsek");
        var dis = Sonuk(Element.Yildirim, sonuk);
        var parcalar = new List<(MeshInstance3D dis, MeshInstance3D ic)>();
        const int Parca = 7;
        for (int i = 0; i < Parca; i++)
        {
            var a = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.11f, 0.11f, 1f) * kalinlik },
                MaterialOverride = Parlak(dis, add: false), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            var b = new MeshInstance3D { Mesh = new BoxMesh { Size = new Vector3(0.035f, 0.035f, 1f) * kalinlik },
                MaterialOverride = Parlak(Element.Cekirdek), CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            o.AddChild(a);
            o.AddChild(b);
            parcalar.Add((a, b));
        }
        var rng = new RandomNumberGenerator();
        float sonraki = 0f;
        void Kir()
        {
            var noktalar = new Vector3[Parca + 1];
            float uz = from.DistanceTo(to);
            for (int i = 0; i <= Parca; i++)
            {
                float t = (float)i / Parca;
                var p = from.Lerp(to, t);
                if (i > 0 && i < Parca)
                    p += new Vector3(rng.RandfRange(-1, 1), rng.RandfRange(-1, 1), rng.RandfRange(-1, 1)) * Mathf.Min(0.5f, uz * 0.06f);
                noktalar[i] = p;
            }
            for (int i = 0; i < Parca; i++)
            {
                var a = noktalar[i];
                var b = noktalar[i + 1];
                float l = a.DistanceTo(b);
                foreach (var mi in new[] { parcalar[i].dis, parcalar[i].ic })
                {
                    mi.GlobalPosition = (a + b) / 2;
                    if (l > 0.01f) mi.LookAt(b, Mathf.Abs((b - a).Normalized().Y) > 0.95f ? Vector3.Right : Vector3.Up);
                    mi.Scale = new Vector3(1, 1, l);
                }
            }
        }
        o.Tik = (k, t) =>
        {
            if (t >= sonraki) { Kir(); sonraki = t + 0.06f; }
            bool gorunur = t < 0.2f || Mathf.PosMod(t * 30f, 2f) < 1f;
            foreach (var (a, b) in parcalar) { a.Visible = gorunur; b.Visible = gorunur; }
        };
        Kir();
    }

    /// Çarpma: parçacık patlaması ve kısa parlama. Sönükte (dirençli hedef) yarı sayıda, gri ve küçük.
    public static void Carpma(Node parent, Vector3 pos, Elem e, bool sonuk, bool kritik = false)
    {
        if (e == Elem.Yok) return;
        var c = Sonuk(Element.Renk(e), sonuk);
        float k = (sonuk ? 0.6f : 1f) * (kritik ? 1.35f : 1f);
        var o = Kok(parent, pos, 0.9f, "Carpma");
        // Parlama: büyüyüp sönen yumuşak top.
        var parla = new MeshInstance3D
        {
            Mesh = new QuadMesh { Size = Vector2.One },
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        var pm = (StandardMaterial3D)ParcaMat(true).Duplicate();
        pm.BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled;
        pm.VertexColorUseAsAlbedo = false;
        pm.AlbedoColor = e == Elem.Yildirim ? Element.Cekirdek : c.Lightened(0.3f);
        parla.MaterialOverride = pm;
        o.AddChild(parla);

        int n = N((sonuk ? 14 : 30) * (kritik ? 1.3f : 1f));
        var p = Parcacik(o, n, 0.55f, 0.36f * k, e == Elem.Alev ? new Color(1f, 0.8f, 0.3f) : c.Lightened(0.25f),
            c.Darkened(0.25f) with { A = c.A }, add: e == Elem.Yildirim);
        p.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
        p.EmissionSphereRadius = 0.2f;
        p.Spread = 180f;
        p.InitialVelocityMin = 2.5f * k;
        p.InitialVelocityMax = 5.5f * k;
        p.DampingMin = p.DampingMax = 6f;
        p.Gravity = e switch
        {
            Elem.Alev => new Vector3(0, 2.5f, 0),     // kıvılcımlar yükselir
            Elem.Buz => new Vector3(0, -6f, 0),       // buz kırıntıları düşer
            _ => Vector3.Zero,
        };
        if (e == Elem.Yildirim)
        {
            p.Lifetime = 0.3f;
            p.InitialVelocityMin = 5f * k;
            p.InitialVelocityMax = 9f * k;
            p.ColorRamp = Solma(Element.Cekirdek, c);
        }
        o.Tik = (r, t) =>
        {
            float a = Mathf.Clamp(t / 0.22f, 0f, 1f);
            parla.Scale = Vector3.One * Mathf.Lerp(0.5f, 2.2f, a) * k;
            parla.Visible = a < 1f;
            pm.AlbedoColor = pm.AlbedoColor with { A = (1f - a) * (sonuk ? 0.45f : 0.9f) };
        };
    }

    // ------------------------------------------------------------ durum (hedefin üstünde)

    /// Vurulan hedefte kısa durum efekti: yanma (alev), kırağı (buz), elektrik çarpması (yıldırım).
    public static void Durum(Node3D hedef, float boy, Elem e, bool sonuk)
    {
        if (e == Elem.Yok || !GodotObject.IsInstanceValid(hedef)) return;
        // Aynı hedefte aynı durum zaten yanıyorsa yenisini açma (seri vuruşlarda parçacık yığılmasın).
        string ad = "Durum_" + e;
        if (hedef.GetNodeOrNull(ad) is FxOmur) return;
        var c = Sonuk(Element.Renk(e), sonuk);
        float r = Mathf.Clamp(boy * 0.22f, 0.3f, 1.2f);
        switch (e)
        {
            case Elem.Alev:
            {
                var o = Kok(hedef, Vector3.Up * boy * 0.3f, 1.6f, ad, topLevel: false);
                var p = Parcacik(o, N(sonuk ? 10 : 20), 0.6f, 0.38f, new Color(1f, 0.7f, 0.2f), new Color(0.85f, 0.2f, 0.02f, c.A), tekSefer: false);
                p.EmissionShape = CpuParticles3D.EmissionShapeEnum.Box;
                p.EmissionBoxExtents = new Vector3(r, boy * 0.3f, r);
                p.Direction = Vector3.Up;
                p.Spread = 15f;
                p.InitialVelocityMin = 0.8f;
                p.InitialVelocityMax = 1.8f;
                p.Gravity = new Vector3(0, 1.5f, 0);
                o.Tik = (k, t) => { if (t > 1.1f) p.Emitting = false; };
                break;
            }
            case Elem.Buz:
            {
                var o = Kok(hedef, Vector3.Up * boy * 0.5f, 1.4f, ad, topLevel: false);
                var p = Parcacik(o, N(sonuk ? 8 : 16), 0.9f, 0.16f, new Color(0.9f, 1f, 1f), c, tekSefer: false);
                p.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
                p.EmissionSphereRadius = r * 1.2f;
                p.Gravity = new Vector3(0, -1.2f, 0);
                p.InitialVelocityMin = 0f;
                p.InitialVelocityMax = 0.3f;
                o.Tik = (k, t) => { if (t > 0.8f) p.Emitting = false; };
                break;
            }
            case Elem.Yildirim:
            {
                var o = Kok(hedef, Vector3.Up * boy * 0.5f, 0.9f, ad, topLevel: false);
                var p = Parcacik(o, N(sonuk ? 6 : 14), 0.18f, 0.14f, Element.Cekirdek, c, tekSefer: false, add: true);
                p.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
                p.EmissionSphereRadius = r * 1.3f;
                p.Spread = 180f;
                p.InitialVelocityMin = 1.5f;
                p.InitialVelocityMax = 3f;
                var rng = new RandomNumberGenerator();
                float sonraki = 0f;
                o.Tik = (k, t) =>
                {
                    if (t > 0.65f) p.Emitting = false;
                    // gövdenin üstünde kısa kıvrımlı arklar
                    if (t >= sonraki && t < 0.6f && GodotObject.IsInstanceValid(hedef))
                    {
                        sonraki = t + 0.2f;
                        var mer = hedef.GlobalPosition + Vector3.Up * boy * 0.5f;
                        var a = mer + new Vector3(rng.RandfRange(-1, 1), rng.RandfRange(-0.8f, 0.8f) * boy / r, rng.RandfRange(-1, 1)) * r;
                        var b = mer + new Vector3(rng.RandfRange(-1, 1), rng.RandfRange(-0.8f, 0.8f) * boy / r, rng.RandfRange(-1, 1)) * r;
                        Simsek(k, a, b, sonuk, 0.45f);
                    }
                };
                break;
            }
        }
    }

    /// "don" etkisi sürerken hedefin çevresinde yarı saydam buz kabuğu (RemoteEntity/LocalPlayer çağırır).
    public static void DonKabugu(Node3D hedef, bool acik, float boy)
    {
        if (!GodotObject.IsInstanceValid(hedef)) return;
        var eski = hedef.GetNodeOrNull<Node3D>("DonKabugu");
        if (!acik) { eski?.QueueFree(); return; }
        if (eski != null) return;
        var o = new Node3D { Name = "DonKabugu" };
        hedef.AddChild(o);
        float r = Mathf.Clamp(boy * 0.32f, 0.45f, 1.6f);
        var kabuk = new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = r * 0.8f, BottomRadius = r, Height = boy * 1.05f, RadialSegments = 6, Rings = 1 },
            MaterialOverride = Parlak(new Color(0.45f, 0.85f, 1f, 0.32f), add: false),
            Position = Vector3.Up * boy * 0.52f,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        o.AddChild(kabuk);
        // Kenarlarda parlayan kristal çizgiler: kabuğun katkılı ince kopyası.
        var kenar = new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = r * 0.82f, BottomRadius = r * 1.02f, Height = boy * 1.07f, RadialSegments = 6, Rings = 1 },
            MaterialOverride = Parlak(new Color(Element.Buz.R, Element.Buz.G, Element.Buz.B, 0.25f)),
            Position = kabuk.Position,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        o.AddChild(kenar);
        // Ayak dibinde birkaç diken.
        for (int i = 0; i < 5; i++)
        {
            float a = i * Mathf.Tau / 5 + 0.3f;
            o.AddChild(Diken(new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r), 0.5f + (i % 2) * 0.25f, a));
        }
    }

    static MeshInstance3D Diken(Vector3 pos, float boy, float aci)
    {
        return new MeshInstance3D
        {
            Mesh = new CylinderMesh { TopRadius = 0f, BottomRadius = boy * 0.22f, Height = boy, RadialSegments = 5, Rings = 1 },
            MaterialOverride = Parlak(new Color(0.7f, 0.95f, 1f, 0.85f), add: false),
            Position = pos + Vector3.Up * boy * 0.4f,
            Rotation = new Vector3(Mathf.Cos(aci) * 0.35f, aci, -Mathf.Sin(aci) * 0.35f),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
    }

    // ------------------------------------------------------------ alan (yere atılan büyüler)

    /// Yere atılan alan büyüsü (sunucu: WorldUpdate.areas). merkez: dairenin ortası (yerde), kaynak: büyücünün yeri.
    public static void Alan(Node parent, string skillId, Vector3 merkez, Vector3? kaynak)
    {
        var sk = GameDB.Skill(skillId);
        var e = Element.Parse(sk?.Element);
        float r = sk?.Radius > 0 ? sk.Radius : 4f;
        switch (skillId)
        {
            case "alev_yagmuru": AlevYagmuru(parent, merkez, r); return;
            case "meteor": Meteor(parent, merkez, r, kaynak); return;
            case "buz_kafesi": BuzKafesi(parent, merkez, r); return;
        }
        if (e == Elem.Yok && skillId.Contains("buz")) e = Elem.Buz;
        if (e == Elem.Yok) return;
        Halka(parent, merkez, r, Element.Renk(e), 1.2f);
        Carpma(parent, merkez + Vector3.Up * 0.5f, e, false, true);
    }

    /// Yere yapışık, sönerek kaybolan halka (araziyi izler).
    static void Halka(Node parent, Vector3 merkez, float r, Color c, float sure, float buyume = 0f)
    {
        var o = Kok(parent, merkez, sure, "AlanHalka");
        var d = new GroundDisc { Marker = false, Fill = 0.16f, Edge = 0.05f };
        o.AddChild(d);
        d.Set(merkez, r, c with { A = 0.9f });
        o.Tik = (k, t) =>
        {
            float a = Mathf.Clamp(t / sure, 0f, 1f);
            d.SetAlpha(a < 0.15f ? a / 0.15f : 1f - Mathf.SmoothStep(0.6f, 1f, a));
            if (buyume <= 0f) return;   // büyüyen halka her kare yeniden kurulur: yalnız kısa patlamada
            d.SetScale(1f + buyume * a);
            d.Set(merkez, r, c with { A = 0.9f });
        };
    }

    static float Yer(float x, float z) => WorldBuilder.GroundHeight(x, z);

    /// Alev Yağmuru: dairenin üstünden 1,3 sn yağan ateş çizgileri, yerde köz.
    static void AlevYagmuru(Node parent, Vector3 m, float r)
    {
        Halka(parent, m, r, Element.Alev, 2.2f);
        var o = Kok(parent, m + Vector3.Up * 9f, 2.0f, "AlevYagmuru");
        var p = Parcacik(o, N(56), 0.55f, 0f, new Color(1f, 0.85f, 0.35f), new Color(0.95f, 0.3f, 0.02f), tekSefer: false,
            boyut: new Vector2(0.28f, 1.6f), bb: BaseMaterial3D.BillboardModeEnum.FixedY);   // dikey ateş çizgileri
        p.EmissionShape = CpuParticles3D.EmissionShapeEnum.Box;
        p.EmissionBoxExtents = new Vector3(r * 0.75f, 0.5f, r * 0.75f);
        p.Direction = Vector3.Down;
        p.Spread = 6f;
        p.InitialVelocityMin = 15f;
        p.InitialVelocityMax = 18f;
        p.Gravity = new Vector3(0, -9f, 0);
        p.ScaleAmountMin = 0.8f;
        p.ScaleAmountMax = 1.2f;
        var koz = Parcacik(o, N(28), 0.8f, 0.35f, new Color(1f, 0.7f, 0.2f), new Color(0.6f, 0.12f, 0.02f, 0.8f), tekSefer: false);
        koz.Position = Vector3.Down * 9f;
        koz.EmissionShape = CpuParticles3D.EmissionShapeEnum.Box;
        koz.EmissionBoxExtents = new Vector3(r * 0.75f, 0.1f, r * 0.75f);
        koz.Direction = Vector3.Up;
        koz.Spread = 40f;
        koz.InitialVelocityMin = 1.5f;
        koz.InitialVelocityMax = 3.5f;
        koz.Gravity = new Vector3(0, -2f, 0);
        o.Tik = (k, t) =>
        {
            if (t > 1.3f) p.Emitting = false;
            if (t > 1.5f) koz.Emitting = false;
        };
    }

    /// Meteor: büyücünün arkasından gökten eğik düşen ateş topu, yere değince patlama ve şok halkası.
    static void Meteor(Node parent, Vector3 m, float r, Vector3? kaynak)
    {
        var yon = kaynak.HasValue ? (m - kaynak.Value) with { Y = 0 } : new Vector3(1, 0, 0.4f);
        yon = yon.LengthSquared() > 0.01f ? yon.Normalized() : Vector3.Forward;
        var bas = m - yon * 7f + Vector3.Up * 14f;
        const float Dusme = 0.6f;
        var o = Kok(parent, bas, Dusme + 1.4f, "Meteor");
        var top = new MeshInstance3D
        {
            Mesh = new SphereMesh { Radius = 0.7f, Height = 1.4f, RadialSegments = 10, Rings = 6 },
            MaterialOverride = Parlak(new Color(1f, 0.45f, 0.1f), add: false),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        o.AddChild(top);
        var iz = Parcacik(top, N(30), 0.45f, 1.1f, new Color(1f, 0.6f, 0.15f), new Color(0.35f, 0.08f, 0.02f, 0.7f), tekSefer: false);
        iz.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
        iz.EmissionSphereRadius = 0.5f;
        iz.Gravity = new Vector3(0, 2f, 0);
        var golge = new GroundDisc { Marker = true, Fill = 0.3f, Edge = 0.05f };
        o.AddChild(golge);
        golge.Set(m, r, Element.Alev with { A = 0.9f });
        bool patladi = false;
        o.Tik = (k, t) =>
        {
            float a = Mathf.Clamp(t / Dusme, 0f, 1f);
            top.GlobalPosition = bas.Lerp(m + Vector3.Up * 0.5f, a * (0.4f + 0.6f * a));   // hızlanarak düşer
            if (a < 1f || patladi) return;
            patladi = true;
            top.Visible = false;
            iz.Emitting = false;
            golge.Visible = false;
            Patlama(parent, m, r);
        };
    }

    static void Patlama(Node parent, Vector3 m, float r)
    {
        Halka(parent, m, r, Element.Alev, 1.2f, 0.25f);
        var o = Kok(parent, m + Vector3.Up * 0.4f, 1.3f, "MeteorPatlama");
        var ates = Parcacik(o, N(36), 0.8f, 1.7f, new Color(1f, 0.72f, 0.2f), new Color(0.45f, 0.1f, 0.02f, 0.75f));
        ates.EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere;
        ates.EmissionSphereRadius = 0.8f;
        ates.Direction = Vector3.Up;
        ates.Spread = 75f;
        ates.InitialVelocityMin = 6f;
        ates.InitialVelocityMax = 12f;
        ates.DampingMin = ates.DampingMax = 4f;
        ates.Gravity = new Vector3(0, 2f, 0);
        var tas = Parcacik(o, N(16), 1.0f, 0.22f, new Color(1f, 0.7f, 0.3f), new Color(0.35f, 0.15f, 0.05f));
        tas.Direction = Vector3.Up;
        tas.Spread = 60f;
        tas.InitialVelocityMin = 6f;
        tas.InitialVelocityMax = 10f;
        tas.Gravity = new Vector3(0, -18f, 0);
        // Toplam: iz 30 + ateş 36 + taş 16 = 82 parçacık (sınır 100).
    }

    /// Buz Kafesi: dairenin kenarında yerden fırlayan buz dikenleri ve yerde sis; kök süresi (3 sn) kadar kalır.
    static void BuzKafesi(Node parent, Vector3 m, float r)
    {
        const float Sure = 3.2f;
        Halka(parent, m, r, Element.Buz, Sure);
        var o = Kok(parent, m, Sure, "BuzKafesi");
        int n = Carpan < 1f ? 8 : 14;
        var dikenler = new List<(MeshInstance3D mi, float y)>();
        for (int i = 0; i < n; i++)
        {
            float a = i * Mathf.Tau / n;
            float x = m.X + Mathf.Cos(a) * r * 0.92f, z = m.Z + Mathf.Sin(a) * r * 0.92f;
            float boy = 1.3f + (i % 3) * 0.35f;
            var d = Diken(Vector3.Zero, boy, a);
            o.AddChild(d);
            float y = Yer(x, z) - m.Y;
            d.Position = new Vector3(x - m.X, y + boy * 0.4f, z - m.Z);
            dikenler.Add((d, y + boy * 0.4f));
        }
        var sis = Parcacik(o, N(36), 1.4f, 0.9f, new Color(0.85f, 0.97f, 1f, 0.5f), Element.Buz with { A = 0.3f }, tekSefer: false);
        sis.EmissionShape = CpuParticles3D.EmissionShapeEnum.Ring;
        sis.EmissionRingAxis = Vector3.Up;
        sis.EmissionRingRadius = r * 0.95f;
        sis.EmissionRingInnerRadius = r * 0.2f;
        sis.EmissionRingHeight = 0.2f;
        sis.Position = Vector3.Up * 0.3f;
        sis.Gravity = new Vector3(0, 0.3f, 0);
        sis.InitialVelocityMin = 0f;
        sis.InitialVelocityMax = 0.4f;
        o.Tik = (k, t) =>
        {
            // 0,2 sn'de yükselir, sonda 0,35 sn'de batar.
            float cik = Mathf.SmoothStep(0f, 0.2f, t);
            float bat = 1f - Mathf.SmoothStep(Sure - 0.35f, Sure, t);
            float s = Mathf.Min(cik, bat);
            foreach (var (mi, y) in dikenler)
            {
                mi.Scale = new Vector3(1, Mathf.Max(s, 0.01f), 1);
                mi.Position = mi.Position with { Y = y - (1f - s) * 0.6f };
            }
            if (t > Sure - 0.8f) sis.Emitting = false;
        };
        Carpma(parent, m + Vector3.Up * 0.4f, Elem.Buz, false, true);
    }
}

/// Ömürlü efekt kökü: her kare Tik(kök, geçen süre) çağrılır, ömrü bitince silinir.
public partial class FxOmur : Node3D
{
    public float Sure = 1f;
    public Action<FxOmur, float> Tik;
    float _t;

    /// Ekranda o an oynayan efekt sayısı (ElementFx.Cizilsin bütçesi).
    public static int Aktif { get; private set; }
    public override void _EnterTree() => Aktif++;
    public override void _ExitTree() => Aktif--;

    public override void _Process(double delta)
    {
        _t += (float)delta;
        Tik?.Invoke(this, _t);
        if (_t >= Sure) QueueFree();
    }
}
