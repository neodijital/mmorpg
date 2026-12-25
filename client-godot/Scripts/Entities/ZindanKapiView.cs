// Zindanda odaların arasındaki kapı (sunucu: zindan.go → zindanGateTypeID). Koridorun kemerini doldurur; odanın yaratıkları
// ölünce sunucu kapıyı kaldırır, kapı yere gömülerek açılır. Eni (m) EntityInfo.hp'de gelir.

using Godot;

public partial class ZindanKapiView : Node3D
{
    public const string TypeId = "zindan_kapi", Model = "Kit_Zindan_Kapi";
    public const float Boy = 5.6f;
    float _en = 8f;
    static ShaderMaterial _muhur;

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
            AddChild(new MeshInstance3D { Mesh = st.Commit(), MaterialOverride = _muhur, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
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

    /// Varlık silinirken: kapı yerinde kalıp 1,4 saniyede yere gömülür.
    public void Ac(Node dunya)
    {
        var yer = GlobalTransform;
        GetParent()?.RemoveChild(this);
        dunya.AddChild(this);
        GlobalTransform = yer;
        var t = CreateTween();
        t.TweenProperty(this, "position:y", yer.Origin.Y - Boy - 0.4f, 1.4f).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.In);
        t.TweenCallback(Callable.From(QueueFree));
    }
}
