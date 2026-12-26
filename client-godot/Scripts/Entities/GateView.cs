using Godot;
using Mmo.Net.Proto;

/// Geçit taşı: yanına gelen oyuncu başka bir haritaya (bölgeye) ışınlanır. Kapının önü ve arkası aynıdır
/// (tools/meshy/gecit_cift_yuz.py); iki yüzünde girdap döner, çevresini yerde ışık halkası sarar.
public partial class GateView : Node3D
{
    public const string TypeId = "gecit";
    /// Meshy.ai'de üretilmiş taş geçit (5 m, 12 bin üçgen). Dosya yoksa eski basit geçit çizilir.
    public const string ModelPath = "res://Gecit/gecit.glb";
    static PackedScene _model;
    static bool _modelChecked;
    MeshInstance3D _ring;
    double _t;

    public float Height => Model() != null ? 5.0f : 3.2f;

    static PackedScene Model()
    {
        if (!_modelChecked)
        {
            _modelChecked = true;
            if (ResourceLoader.Exists(ModelPath)) _model = ResourceLoader.Load<PackedScene>(ModelPath);
        }
        return _model;
    }

    public override void _Ready()
    {
        if (Model() is PackedScene ps)
        {
            var m = ps.Instantiate<Node3D>();
            m.Name = "Model";
            AddChild(m);
            Stil.Uygula(m, Stil.Tur.Bina);
            foreach (int yuz in new[] { 1, -1 })
                Isik(new Vector2(1.7f, 2.9f), new Transform3D(new Basis(Vector3.Up, yuz > 0 ? 0 : Mathf.Pi), new Vector3(0, 2.25f, yuz * GirdapZ)), false);
            Isik(new Vector2(HalkaCap, HalkaCap), new Transform3D(new Basis(Vector3.Right, -Mathf.Pi / 2), new Vector3(0, 0.09f, 0)), true);
            return;
        }

        var stone = Mat.Solid(new Color(0.45f, 0.45f, 0.5f));
        var glow = new StandardMaterial3D
        {
            AlbedoColor = new Color(0.4f, 0.7f, 1f, 0.55f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        };
        Mat.Part(this, new CylinderMesh { TopRadius = 1.6f, BottomRadius = 1.8f, Height = 0.2f }, stone, new Vector3(0, 0.1f, 0));
        Mat.Part(this, new BoxMesh { Size = new Vector3(0.35f, 2.6f, 0.35f) }, stone, new Vector3(1.3f, 1.3f, 0));
        Mat.Part(this, new BoxMesh { Size = new Vector3(0.35f, 2.6f, 0.35f) }, stone, new Vector3(-1.3f, 1.3f, 0));
        Mat.Part(this, new BoxMesh { Size = new Vector3(3.0f, 0.35f, 0.4f) }, stone, new Vector3(0, 2.7f, 0));
        _ring = Mat.Part(this, new TorusMesh { InnerRadius = 1.0f, OuterRadius = 1.25f, Rings = 24, RingSegments = 8 }, glow,
            new Vector3(0, 0.25f, 0));
        Mat.Part(this, new BoxMesh { Size = new Vector3(2.25f, 2.3f, 0.05f) }, glow, new Vector3(0, 1.3f, 0));
    }

    const float GirdapZ = 0.2f, HalkaCap = 8.2f;
    static readonly ShaderMaterial[] _isik = new ShaderMaterial[2];

    void Isik(Vector2 boy, Transform3D yer, bool halka)
    {
        ref var mat = ref _isik[halka ? 1 : 0];
        if (mat == null)
        {
            mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://Stil/gecit_girdap.gdshader") };
            mat.SetShaderParameter("halka", halka);
        }
        AddChild(new MeshInstance3D
        {
            Name = halka ? "Halka" : "Girdap", Mesh = new QuadMesh { Size = boy }, MaterialOverride = mat, Transform = yer,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off, VisibilityRangeEnd = 90f,
        });
    }

    public override void _Process(double delta)
    {
        _t += delta;
        if (_ring != null) _ring.RotationDegrees = new Vector3(0, (float)_t * 40f, 0);
    }
}
