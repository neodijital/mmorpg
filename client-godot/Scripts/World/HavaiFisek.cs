// Şehrin üstünde havai fişek (mevsim.yaml): mevsimde her saat başı kısa, büyük_gosteri gününde 00.00'da uzun gösteri.
// Yalnız görüntü: her oyuncu fişeği kendi baktığı yönde görür. En çok beş patlama aynı anda; her biri tek CPUParticles3D
// (bir çizim çağrısı, gölgesiz, ışıksız) ve bir parlama dörtgeni. Düğümler gösteri yokken durmaz, ilk gösteride kurulur.

using Godot;
using Mmo.Net;

public partial class HavaiFisek : Node3D
{
    const int EnCok = 5;
    const float Menzil = 220f;       // şehrin ortasından bu kadar uzaktan görünür
    const float Cikis = 1.1f;        // roketin yükselmesi (sn)

    static readonly Color[] Renkler =
    {
        new(1f, 0.78f, 0.32f), new(1f, 0.32f, 0.28f), new(0.38f, 0.75f, 1f), new(0.5f, 1f, 0.5f), new(0.95f, 0.5f, 1f), new(1f, 1f, 0.92f),
    };

    sealed class Fisek
    {
        public CpuParticles3D Patlama;
        public MeshInstance3D Roket, Parlama;
        public Vector3 Bas, Son;
        public Color Renk;
        public float T = -1f;        // -1: boşta
        public bool Patladi;
    }

    readonly Fisek[] _fisekler = new Fisek[EnCok];
    readonly RandomNumberGenerator _rnd = new();
    double _sonraki, _bak;
    bool _acik, _duyuruldu;

    /// Denemeler: gösteri hemen başlasın.
    public static bool Dev;
    public int Atilan { get; private set; }
    /// Gösteri sürüyor: hava kararsın (StilOrtam).
    public static bool Gece { get; private set; }

    /// Şu an gösteri var mı: (var, büyük).
    public static (bool var, bool buyuk) Gosteri(long ms)
    {
        if (Dev) return (true, true);
        if (!Hava.MevsimAcik || StilOrtam.SabitBolge != null) return (false, false);
        var m = Hava.Mevsim;
        if (m.GrandMs > 0 && ms >= m.GrandMs && ms < m.GrandMs + m.GrandSeconds * 1000L) return (true, true);
        return (ms % 3600000L < m.FireworksSeconds * 1000L, false);
    }

    public override void _ExitTree() => Gece = false;

    static Vector3? Meydan()
    {
        foreach (var h in GameDB.Maps)
            if (h.Id == (Hava.Mevsim?.FireworksMap ?? 0) && h.City != null) return new Vector3(h.City.X, WorldBuilder.GroundHeight(h.City.X, h.City.Z), h.City.Z);
        return null;
    }

    public override void _Process(double delta)
    {
        float dt = Mathf.Min((float)delta, 0.1f);
        _bak -= delta;
        if (_bak <= 0)
        {
            _bak = 0.5;
            bool once = _acik;
            var (var, buyuk) = Gosteri(SunucuSaati.SimdiMs);
            _acik = var && !WorldBuilder.YuklemeEkraniAcik && LocalPlayer.Instance is { Active: true } lp && Meydan() is { } yer
                && new Vector2(lp.GlobalPosition.X - yer.X, lp.GlobalPosition.Z - yer.Z).Length() < Menzil;
            Gece = _acik;
            if (_acik && !once) _sonraki = 2.5;   // önce hava kararsın
            if (!var) _duyuruldu = false;
            if (_acik && !once && !_duyuruldu)
            {
                _duyuruldu = true;
                if (buyuk) GameUI.Instance?.Hud?.Kutlama?.Duyur("Mutlu Yıllar!", "Meydanın üstünde büyük havai fişek gösterisi başladı", HudArt.Gold);
                else GameUI.Instance?.Hud?.Kutlama?.Duyur("Havai fişek!", "Meydanın üstüne bak: gösteri başladı", HudArt.Gold);
            }
        }
        if (_acik)
        {
            _sonraki -= delta;
            if (_sonraki <= 0)
            {
                _sonraki = _rnd.RandfRange(0.35f, 0.9f);
                At();
            }
        }
        foreach (var f in _fisekler) if (f is { T: >= 0f }) Isle(f, dt);
    }

    void At()
    {
        var cam = GetViewport()?.GetCamera3D();
        if (cam == null || Meydan() is not { } yer) return;
        int no = System.Array.FindIndex(_fisekler, x => x == null || x.T < 0f);
        if (no < 0) return;
        var f = _fisekler[no] ??= Kur();
        // Üç fişekten ikisi kameranın baktığı yönde: oyuncu başını kaldırmadan da görür.
        // Yüksekliği de ekrana göre: patlama ekranın üst yarısında kalır (alışılmış kamera açısında gökyüzü dar bir şerittir).
        Vector3 hedef;
        float yuksek = _rnd.RandfRange(24f, 40f);
        if (_rnd.Randf() < 0.67f)
        {
            var on = -cam.GlobalTransform.Basis.Z;
            float yon = Mathf.Atan2(on.X, on.Z) + _rnd.RandfRange(-0.55f, 0.55f), uzak = _rnd.RandfRange(55f, 85f);
            hedef = cam.GlobalPosition + new Vector3(Mathf.Sin(yon) * uzak, 0, Mathf.Cos(yon) * uzak);
            float ust = Mathf.Asin(Mathf.Clamp(on.Y, -1f, 1f)) + Mathf.DegToRad(cam.Fov) * 0.5f;   // ekranın üst kenarının açısı
            float aci = Mathf.Clamp(ust * _rnd.RandfRange(0.45f, 0.8f), 0.16f, 0.6f);
            yuksek = cam.GlobalPosition.Y + Mathf.Tan(aci) * uzak - yer.Y - 4f;
        }
        else
        {
            float yon = _rnd.Randf() * Mathf.Tau, uzak = _rnd.RandfRange(10f, 45f);
            hedef = yer + new Vector3(Mathf.Sin(yon) * uzak, 0, Mathf.Cos(yon) * uzak);
        }
        f.Bas = new Vector3(hedef.X, yer.Y + 4f, hedef.Z);
        f.Son = f.Bas + new Vector3(_rnd.RandfRange(-4f, 4f), yuksek, _rnd.RandfRange(-4f, 4f));
        f.Renk = Renkler[_rnd.RandiRange(0, Renkler.Length - 1)];
        f.T = 0f;
        f.Patladi = false;
        Boya(f.Roket, new Color(1f, 0.85f, 0.55f));
        f.Roket.Visible = true;
        Atilan++;
        Ses.Cal("fisek_cik", -16);
    }

    static void Boya(MeshInstance3D m, Color c) => ((StandardMaterial3D)m.MaterialOverride).AlbedoColor = c;

    void Isle(Fisek f, float dt)
    {
        f.T += dt;
        if (!f.Patladi)
        {
            float k = Mathf.Min(1f, f.T / Cikis);
            f.Roket.GlobalPosition = f.Bas.Lerp(f.Son, 1f - (1f - k) * (1f - k));
            if (k < 1f) return;
            f.Patladi = true;
            f.Roket.Visible = false;
            f.Patlama.GlobalPosition = f.Parlama.GlobalPosition = f.Son;
            f.Patlama.Color = new Color(f.Renk.R * 1.35f, f.Renk.G * 1.35f, f.Renk.B * 1.35f);
            f.Patlama.InitialVelocityMin = _rnd.RandfRange(8f, 12f);
            f.Patlama.InitialVelocityMax = f.Patlama.InitialVelocityMin + _rnd.RandfRange(0.5f, 6f);
            f.Patlama.Visible = f.Parlama.Visible = true;
            f.Patlama.Restart();
            var lp = LocalPlayer.Instance;
            float uzak = lp != null ? lp.GlobalPosition.DistanceTo(f.Son) : 60f;
            Ses.Cal("fisek", -6f - uzak * 0.09f);
            // Patlama meydanı ve karı kendi rengine boyar: ışık patlamanın yönünde, oyuncunun 18 m yakınına konur (gerçek yerinden yere ulaşmaz).
            if (lp != null)
            {
                var yon = ((f.Son - lp.GlobalPosition) with { Y = 0 }).Normalized();
                YapayIsik.Parla(lp.GlobalPosition + yon * 12f + Vector3.Up * 13f, f.Renk, 48f, 1.1f, 9f);
            }
        }
        float s = f.T - Cikis;
        float p = Mathf.Max(0f, 1f - s / 0.35f);
        f.Parlama.Visible = p > 0f;
        Boya(f.Parlama, new Color(f.Renk.R, f.Renk.G, f.Renk.B, p * p * 0.8f));
        if (s < f.Patlama.Lifetime + 0.2f) return;
        f.Patlama.Visible = false;
        f.T = -1f;
    }

    static StandardMaterial3D Malzeme(Texture2D doku, bool parcacik) => new()
    {
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        BlendMode = BaseMaterial3D.BlendModeEnum.Add,
        VertexColorUseAsAlbedo = parcacik,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        AlbedoTexture = doku,
        BillboardMode = parcacik ? BaseMaterial3D.BillboardModeEnum.Disabled : BaseMaterial3D.BillboardModeEnum.Enabled,
        BillboardKeepScale = true,
        DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
        DisableReceiveShadows = true,
        DisableFog = true,
    };

    static Texture2D _isik;
    static StandardMaterial3D _parcacikMat;

    static ArrayMesh _iz;

    /// Kıvılcım: gidiş yönüne (Y) uzanan iki çapraz ışık çizgisi; her yönden ince bir iz görünür.
    static ArrayMesh Iz()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        const float en = 0.55f, boy = 2.1f;
        foreach (var yan in new[] { Vector3.Right * en, Vector3.Back * en })
        {
            var (a, b, c, d) = (-yan - Vector3.Up * boy, yan - Vector3.Up * boy, yan + Vector3.Up * boy, -yan + Vector3.Up * boy);
            foreach (var (n, uv) in new[] { (a, new Vector2(0, 1)), (b, new Vector2(1, 1)), (c, new Vector2(1, 0)), (a, new Vector2(0, 1)), (c, new Vector2(1, 0)), (d, new Vector2(0, 0)) })
            {
                st.SetColor(Colors.White);
                st.SetUV(uv);
                st.AddVertex(n);
            }
        }
        st.SetMaterial(_parcacikMat);
        return st.Commit();
    }

    Fisek Kur()
    {
        _isik ??= new GradientTexture2D
        {
            Gradient = new Gradient { Offsets = new[] { 0f, 0.25f, 1f }, Colors = new[] { Colors.White, new Color(1, 1, 1, 0.55f), new Color(1, 1, 1, 0) } },
            Width = 32, Height = 32, Fill = GradientTexture2D.FillEnum.Radial, FillFrom = new Vector2(0.5f, 0.5f), FillTo = new Vector2(0.5f, 0f),
        };
        _parcacikMat ??= Malzeme(_isik, true);
        MeshInstance3D Dortgen(float boy) => new()
        {
            Mesh = new QuadMesh { Size = new Vector2(boy, boy) }, MaterialOverride = Malzeme(_isik, false),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, Visible = false,
        };
        var solma = new Gradient { Offsets = new[] { 0f, 0.55f, 1f }, Colors = new[] { Colors.White, new Color(1f, 0.9f, 0.75f, 0.9f), new Color(1f, 0.6f, 0.4f, 0f) } };
        var kuculme = new Curve();
        kuculme.AddPoint(new Vector2(0, 1f));
        kuculme.AddPoint(new Vector2(1, 0.65f));
        var f = new Fisek
        {
            Roket = Dortgen(0.9f),
            Parlama = Dortgen(20f),
            Patlama = new CpuParticles3D
            {
                Amount = Mathf.Clamp(GraphicsQuality.P.HavaParcacik * 3 / 2, 36, 110), Lifetime = 1.9f, OneShot = true, Explosiveness = 1f, Emitting = false, Visible = false,
                LocalCoords = true, Mesh = _iz ??= Iz(), ParticleFlagAlignY = true,
                EmissionShape = CpuParticles3D.EmissionShapeEnum.Sphere, EmissionSphereRadius = 0.4f,
                Direction = Vector3.Up, Spread = 180f, Gravity = new Vector3(0, -3.4f, 0), DampingMin = 3f, DampingMax = 4.5f,
                ScaleAmountMin = 0.6f, ScaleAmountMax = 1.2f, ScaleAmountCurve = kuculme, ColorRamp = solma,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityAabb = new Aabb(new Vector3(-22, -26, -22), new Vector3(44, 48, 44)),
            },
        };
        AddChild(f.Roket);
        AddChild(f.Parlama);
        AddChild(f.Patlama);
        return f;
    }
}
