// Zindanda odaların arasındaki kapı (sunucu: zindan.go → zindanGateTypeID). Koridorun kemerini doldurur; odanın yaratıkları
// ölünce sunucu kapıyı kaldırır, kapı sarsılıp yere gömülerek açılır. Eni (m) EntityInfo.hp'de gelir.

using System.Collections.Generic;
using Godot;

public partial class ZindanKapiView : Node3D
{
    public const string TypeId = "zindan_kapi", Model = "Kit_Zindan_Kapi";
    public const float Boy = 5.6f;
    float _en = 8f;
    public float En => _en;
    static ShaderMaterial _muhur;
    readonly List<MeshInstance3D> _isik = new();

    public void Setup(int en) => _en = en > 2 ? en : 8f;

    public override void _Ready()
    {
        if (Nature.Model(Model, new Nature.Theme { Key = "zindan" }, null) is { } mesh)
        {
            var k = mesh.GetAabb();
            var s = new Vector3(_en / k.Size.X, Boy / k.Size.Y, 0);
            s.Z = Mathf.Min(s.X, s.Y);
            var o = k.GetCenter();
            AddChild(new MeshInstance3D { Mesh = mesh, Scale = s, Position = new Vector3(-o.X * s.X, -k.Position.Y * s.Y, -o.Z * s.Z) });
        }
        else Parmaklik();
        // Kapının iki yüzünde soğuk mühür ışığı: kapalı olduğu uzaktan okunur.
        if (_muhur == null)
        {
            _muhur = new ShaderMaterial { Shader = GD.Load<Shader>("res://Stil/sarmasik_perde.gdshader") };
            _muhur.SetShaderParameter("boy", Boy);
            _muhur.SetShaderParameter("koyu", new Color(0.10f, 0.34f, 0.85f));
            _muhur.SetShaderParameter("acik", new Color(0.75f, 1.1f, 1.6f));
        }
        foreach (float z in new[] { -0.7f, 0.7f })
        {
            var st = new SurfaceTool();
            st.Begin(Mesh.PrimitiveType.Triangles);
            foreach (var (x, y) in new[] { (-1, 0), (-1, 1), (1, 1), (-1, 0), (1, 1), (1, 0) })
            {
                st.SetUV(new Vector2(x * _en / 2, y * Boy));
                st.AddVertex(new Vector3(x * _en / 2, y * Boy, z));
            }
            var m = new MeshInstance3D { Mesh = st.Commit(), MaterialOverride = _muhur, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off };
            AddChild(m);
            _isik.Add(m);
        }
    }

    /// Model yoksa: dökme demir parmaklık.
    void Parmaklik()
    {
        var m = Stil.Cevir(new StandardMaterial3D { AlbedoTexture = Nature.Tex("cliff_side.jpg"), AlbedoColor = new Color(0.42f, 0.42f, 0.47f), Uv1Scale = new Vector3(3, 3, 3), Roughness = 0.6f }, Stil.Tur.Doga);
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        int n = Mathf.RoundToInt(_en / 0.75f);
        for (int i = 0; i <= n; i++)
            st.AppendFrom(new BoxMesh { Size = new Vector3(0.2f, Boy, 0.2f) }, 0, new Transform3D(Basis.Identity, new Vector3(-_en / 2 + _en * i / n, Boy / 2, 0)));
        foreach (float y in new[] { 0.35f, 1.7f, 3.1f, 4.5f })
            st.AppendFrom(new BoxMesh { Size = new Vector3(_en, 0.28f, 0.3f) }, 0, new Transform3D(Basis.Identity, new Vector3(0, y, 0)));
        st.SetMaterial(m);
        AddChild(new MeshInstance3D { Mesh = st.Commit() });
    }

    const float Bekleme = 5f, Sarsilma = 0.35f, Batma = 2.4f;   // sn; tools/ses/kapi_sesi.py aynı süreleri kullanır
    bool _aciliyor;
    float _bekle;

    /// Varlık silinirken: kapı yerinde kalır; oyuncu ona bakınca (bakmazsa Bekleme sonunda) sarsılıp yere gömülür.
    /// Sunucuda geçiş hemen açıktır, bu yalnız görüntü.
    public void Ac(Node dunya)
    {
        var yer = GlobalTransform;
        GetParent()?.RemoveChild(this);
        dunya.AddChild(this);
        GlobalTransform = yer;
        // Kapı ekran dışındayken RemoteEntity işlemesini durdurmuştur: açılmazsa hareket hiç oynamaz, kapı yerinde kalırdı.
        ProcessMode = ProcessModeEnum.Inherit;
        _aciliyor = true;
        _bekle = Bekleme;
        SetProcess(true);
    }

    public override void _Process(double delta)
    {
        if (!_aciliyor) { SetProcess(false); return; }
        _bekle -= (float)delta;
        if (_bekle > 0 && !Gorunuyor()) return;
        SetProcess(false);
        Bat();
    }

    bool Gorunuyor()
    {
        if (GetViewport()?.GetCamera3D() is not { } kam) return false;
        foreach (float x in new[] { 0f, -0.35f, 0.35f })
            if (kam.IsPositionInFrustum(GlobalTransform * new Vector3(x * _en, Boy * 0.4f, 0))) return true;
        return false;
    }

    void Bat()
    {
        var yer = Position;
        Ses.Cal("tas_kapi", GlobalPosition);
        WorldView.Instance?.Sars(GlobalPosition, 0.8f);
        Toz();
        foreach (var m in _isik) CreateTween().TweenProperty(m, "scale:y", 0.01f, Sarsilma + 0.3f);   // mühür söner
        var t = CreateTween();
        t.TweenMethod(Callable.From<float>(k => Position = yer + Vector3.Right * (Mathf.Sin(k * 70f) * 0.05f)), 0f, Sarsilma, Sarsilma);
        t.TweenProperty(this, "position", yer + Vector3.Down * (Boy + 0.4f), Batma).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        t.Parallel().TweenCallback(Callable.From(Toz)).SetDelay(Batma * 0.6f);
        t.TweenCallback(Callable.From(QueueFree));
    }

    /// Kapının dibinde, eni boyunca toz.
    void Toz()
    {
        var dip = new Vector3(GlobalPosition.X, 0.06f, GlobalPosition.Z);
        if (!ElementFx.Cizilsin(false, dip)) return;
        foreach (float x in new[] { -0.33f, 0f, 0.33f })
            ElementFx.Toz(GetParent(), dip + GlobalBasis.X * (x * _en), 0.8f);
    }
}
