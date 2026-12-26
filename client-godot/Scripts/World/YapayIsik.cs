// Yapay ışıklar: gece şehirde yanan fenerler, kamp ateşleri ve büyülerin çevreye vurduğu ışık. Gerçek ışık kaynağı yok
// (nedeni Stil/yapay_isik.gdshaderinc'te): karaktere en yakın dört fener ile en yeni iki büyü ışığı bütün gölgelendiricilere
// genel değişken olarak gider. Uzaktaki fenerlerin parıltısı ve yerdeki ışık lekesi tek MultiMesh'lik kartlardır.
//   YapayIsik.Fener(sahibi, yer, guc)          haritaya kurulan ışık; sahibi (haritanın düğümü) silinince kendiliğinden gider
//   YapayIsik.VurusParla(vuran, hedef, boy, renk, guc) vurulan gövde bir an parlar
//   YapayIsik.Parla(yer, renk, menzil, sure)   büyü ışığı: birden yanar, süresi boyunca söner

using System.Collections.Generic;
using Godot;

public partial class YapayIsik : Node3D
{
    public static YapayIsik Instance { get; private set; }

    /// Fenerin aydınlattığı yarıçap (m) ve rengi (doğrusal).
    const float Menzil = 11f;
    static readonly Color Renk = new(2.6f, 1.22f, 0.42f);
    const int Yuva = 4;
    static readonly string[] FenerAd = { "stil_fener1", "stil_fener2", "stil_fener3", "stil_fener4" };

    sealed class Kaynak
    {
        public Node Sahip;
        public Vector3 Yer;
        public float Guc, Faz;
    }

    /// Büyü ışığı. Yer değiştirilebilir: uçan ateş topunun ışığı onunla gider.
    public sealed class Parilti
    {
        public Vector3 Yer;
        internal Color Renk;
        internal float Menzil, Sure, Gecen = 1e9f, Guc;
        /// Süresi boyunca sönmeden yanar (uçan mermi); Bitir ile söner.
        internal bool Sabit;
        public void Bitir() => Gecen = 1e9f;
    }

    static readonly List<Kaynak> _fenerler = new();
    static readonly Parilti[] _parla = { new(), new() };
    static bool _parlaVar;
    static ShaderMaterial _haleMat;

    readonly List<(float d, Kaynak k)> _yakin = new();
    double _bak;
    float _zaman;
    bool _sonuk = true;

    public override void _EnterTree() => Instance = this;
    public override void _ExitTree() { if (Instance == this) Instance = null; }

    /// Gölgelendiriciler yapay ışığı hesaplasın mı: gece ya da büyü ışığı varken.
    public static bool Acik(float gece) => _parlaVar || gece > 0.02f && _fenerler.Count > 0;

    public static void Fener(Node sahip, Vector3 yer, float guc = 1f)
    {
        if (_fenerler.Count % 32 == 31) SahipsizleriSil();
        _fenerler.Add(new Kaynak { Sahip = sahip, Yer = yer, Guc = guc, Faz = GD.Randf() * 20f });
    }

    /// Haritası boşaltılmış fenerler.
    static void SahipsizleriSil() => _fenerler.RemoveAll(k => !IsInstanceValid(k.Sahip));

    /// Fenerlerin gece parıltısı (alevin çevresinde hale, yerde sıcak leke): parent'ın altında tek MultiMesh.
    public static void Haleler(Node3D parent, string ad, List<Vector3> yerler, float boy = 1f)
    {
        if (yerler.Count == 0) return;
        _haleMat ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://Stil/fener_hale.gdshader") };
        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true,
            Mesh = new QuadMesh { Size = Vector2.One, Material = _haleMat }, InstanceCount = yerler.Count * 2,
        };
        for (int i = 0; i < yerler.Count; i++)
        {
            var y = yerler[i];
            mm.SetInstanceTransform(i * 2, new Transform3D(Basis.FromScale(Vector3.One * 2.6f * boy), y));
            mm.SetInstanceColor(i * 2, new Color(0, 0, 0, 0));
            var yer = new Vector3(y.X, Terrain.Height(y.X, y.Z) + 0.06f, y.Z);
            mm.SetInstanceTransform(i * 2 + 1, new Transform3D(Basis.FromScale(Vector3.One * 9f * boy), yer));
            mm.SetInstanceColor(i * 2 + 1, new Color(1, 0, 0, 0));
        }
        parent.AddChild(new MultiMeshInstance3D
        {
            Name = ad, Multimesh = mm, VisibilityRangeEnd = 260f, ExtraCullMargin = 4f,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    /// Işıldayan bitkilerin yere vuran renkli ışığı (yalnız gece). parent'ın altında tek MultiMesh.
    public static void Isiltilar(Node3D parent, string ad, List<(Vector3 yer, Vector3 normal, Color renk, float boy)> liste)
    {
        if (liste.Count == 0) return;
        _haleMat ??= new ShaderMaterial { Shader = GD.Load<Shader>("res://Stil/fener_hale.gdshader") };
        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true,
            Mesh = new QuadMesh { Size = Vector2.One, Material = _haleMat }, InstanceCount = liste.Count,
        };
        for (int i = 0; i < liste.Count; i++)
        {
            var (y, normal, renk, boy) = liste[i];
            mm.SetInstanceTransform(i, new Transform3D(new Basis(new Quaternion(Vector3.Up, normal)).Scaled(Vector3.One * boy), y));
            var c = renk.SrgbToLinear();
            mm.SetInstanceColor(i, new Color(1, c.R, c.G, c.B));
        }
        parent.AddChild(new MultiMeshInstance3D { Name = ad, Multimesh = mm, ExtraCullMargin = 4f, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
    }

    /// Bir büyünün ya da patlamanın çevresini aydınlatması. İki yuva var; en az ışığı kalan yuva yenilenir.
    public static Parilti Parla(Vector3 yer, Color renk, float menzil, float sure, float guc = 1f, bool sabit = false)
    {
        if (Instance == null || Uzak(yer)) return null;
        var p = new Parilti { Yer = yer, Renk = renk.SrgbToLinear(), Menzil = menzil, Sure = sure, Guc = guc, Gecen = 0, Sabit = sabit };
        _parla[Kalan(_parla[0]) <= Kalan(_parla[1]) ? 0 : 1] = p;
        _parlaVar = true;
        return p;
    }

    static float Kalan(Parilti p) => p.Gecen >= p.Sure ? 0f : p.Guc * (1f - p.Gecen / p.Sure);

    /// Uzaktaki patlama ışığı görünmez, yuvayı meşgul etmesin.
    static bool Uzak(Vector3 yer) => LocalPlayer.Instance is { } ben && ben.IsInsideTree() && ben.Active && ben.GlobalPosition.DistanceSquaredTo(yer) > 40f * 40f;

    public override void _Process(double delta)
    {
        float dt = (float)delta;
        _zaman += dt;
        float gece = StilOrtam.Instance?.Gece ?? 0f;
        ParlaYaz(dt);
        VurusYaz(dt);
        AdimYaz(dt);
        if (gece <= 0.02f)
        {
            if (!_sonuk) foreach (var ad in FenerAd) RenderingServer.GlobalShaderParameterSet(ad, Vector4.Zero);
            _sonuk = true;
            return;
        }
        _sonuk = false;
        if (GetViewport()?.GetCamera3D() is not { } cam) return;
        // Oyuncunun (yoksa kameranın baktığı yerin) çevresi.
        var orta = LocalPlayer.Instance is { Active: true } ben && StilOrtam.SabitBolge == null ? ben.GlobalPosition : cam.GlobalPosition - cam.GlobalBasis.Z * 9f;
        _bak -= delta;
        if (_bak <= 0)
        {
            _bak = 0.3;
            SahipsizleriSil();
            _yakin.Clear();
            foreach (var k in _fenerler)
            {
                float d = k.Yer.DistanceTo(orta);
                if (d < 60f) _yakin.Add((d, k));
            }
            _yakin.Sort((a, b) => a.d.CompareTo(b.d));
            if (_yakin.Count > Yuva + 2) _yakin.RemoveRange(Yuva + 2, _yakin.Count - Yuva - 2);
        }
        // Beşinci fenere yaklaşan yavaşça söner: ışık yer değiştirirken göz kırpmaz.
        for (int i = 0; i < _yakin.Count; i++) _yakin[i] = (_yakin[i].k.Yer.DistanceTo(orta), _yakin[i].k);
        _yakin.Sort((a, b) => a.d.CompareTo(b.d));
        float sinir = _yakin.Count > Yuva ? _yakin[Yuva].d : 60f;
        RenderingServer.GlobalShaderParameterSet("stil_hava_isik", new Vector4(Renk.R, Renk.G, Renk.B, Menzil));
        for (int i = 0; i < Yuva; i++)
        {
            var v = Vector4.Zero;
            if (i < _yakin.Count)
            {
                var (d, k) = _yakin[i];
                float titre = 0.93f + 0.07f * Mathf.Sin(_zaman * 7.3f + k.Faz) * Mathf.Sin(_zaman * 3.1f + k.Faz * 2f);
                v = new Vector4(k.Yer.X, k.Yer.Y, k.Yer.Z, k.Guc * gece * titre * Mathf.Clamp((sinir - d) / 5f, 0f, 1f));
            }
            RenderingServer.GlobalShaderParameterSet(FenerAd[i], v);
        }
    }

    Vector3 _adimYeri;
    float _halka, _halkaEvre;

    /// Bataklık suyunda yürüyünce karakterin çevresinde halkalar açılır, durunca söner (Doga/zemin.gdshader → stil_adim).
    void AdimYaz(float dt)
    {
        var yer = LocalPlayer.Instance is { Active: true } ben && ben.IsInsideTree() ? ben.GlobalPosition : CameraRig.Instance?.Target is { } h && IsInstanceValid(h) && h.IsInsideTree() ? h.GlobalPosition : _adimYeri;
        float hiz = new Vector2(yer.X - _adimYeri.X, yer.Z - _adimYeri.Z).Length() / Mathf.Max(dt, 0.001f);
        _adimYeri = yer;
        bool suda = hiz is > 0.5f and < 30f && GameDB.Ready && Nature.Suda(GameDB.MapAt(yer.X, yer.Z)?.Id ?? 0, yer.X, yer.Z);
        float once = _halka;
        _halka = Mathf.MoveToward(_halka, suda ? 1f : 0f, dt * (suda ? 5f : 0.9f));
        if (_halka <= 0f && once <= 0f) return;
        _halkaEvre = (_halkaEvre + dt * 11f) % (Mathf.Tau * 100f);
        RenderingServer.GlobalShaderParameterSet("stil_adim", new Vector4(yer.X, yer.Z, _halka, _halkaEvre));
    }

    static Node3D _vurulan;
    static float _vurusBoy, _vurusT = 1f, _vurusGuc;
    static Color _vurusRenk;
    const float VurusSuresi = 0.16f;

    /// Senin vuruşun değdi: vurulan gövde bir an kenarlarından parlar (Stil/toon_ortak.gdshaderinc → stil_vurus).
    public static void VurusParla(Vector3 vuran, Node3D hedef, float boy, Color renk, float guc)
    {
        if (Instance == null) return;
        (_vurulan, _vurusBoy, _vurusRenk, _vurusGuc, _vurusT) = (hedef, boy, renk.SrgbToLinear(), guc, 0f);
        var yon = hedef.GlobalPosition - vuran;
        yon.Y = 0;
        float d = yon.Length();
        yon = d > 0.01f ? yon / d : Vector3.Right;
        float sinir = yon.Dot(vuran) + Mathf.Min(0.6f, d * 0.4f);
        RenderingServer.GlobalShaderParameterSet("stil_vurus_yon", new Vector4(yon.X, yon.Y, yon.Z, sinir));
    }

    void VurusYaz(float dt)
    {
        if (_vurusT >= VurusSuresi) return;
        float g = _vurusGuc * (1f - _vurusT / VurusSuresi);
        _vurusT += dt;
        if (_vurusT >= VurusSuresi || !IsInstanceValid(_vurulan) || !_vurulan.IsInsideTree()) { g = 0f; _vurusT = VurusSuresi; _vurulan = null; }
        else
        {
            var o = _vurulan.GlobalPosition + Vector3.Up * _vurusBoy * 0.5f;
            RenderingServer.GlobalShaderParameterSet("stil_vurus", new Vector4(o.X, o.Y, o.Z, Mathf.Max(0.7f, _vurusBoy * 1.1f)));
        }
        RenderingServer.GlobalShaderParameterSet("stil_vurus_renk", new Vector4(_vurusRenk.R, _vurusRenk.G, _vurusRenk.B, g));
    }

    void ParlaYaz(float dt)
    {
        if (!_parlaVar) return;
        _parlaVar = false;
        for (int i = 0; i < 2; i++)
        {
            var p = _parla[i];
            float t = p.Sure > 0 ? p.Gecen / p.Sure : 1f;
            float g = t >= 1f ? 0f : p.Sabit ? p.Guc * Mathf.Min(1f, 0.3f + t * 8f) : p.Guc * (1f - t) * (1f - t) * Mathf.Min(1f, 0.55f + t * 6f);
            _parlaVar |= t < 1f;
            p.Gecen += dt;
            RenderingServer.GlobalShaderParameterSet(i == 0 ? "stil_parla1" : "stil_parla2", new Vector4(p.Yer.X, p.Yer.Y, p.Yer.Z, g));
            if (g > 0) RenderingServer.GlobalShaderParameterSet(i == 0 ? "stil_parla1_renk" : "stil_parla2_renk", new Vector4(p.Renk.R, p.Renk.G, p.Renk.B, p.Menzil));
        }
        StilOrtam.Instance?.HavaYaz();
    }
}
