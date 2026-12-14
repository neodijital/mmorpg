// Canavar, sandık, can çubuğu, hasar yazısı ve hedef halkası görünümleri.
// Gerçek 3D modeller gelene kadar basit şekillerle çizilir. Canavar modeli eklemek için:
//   res://Canavarlar/<kod>.glb  (kod: server/data/canavarlar.yaml'daki "kod", örn. boz_kurt.glb)

using Godot;
using Mmo.Net.Proto;

static class Mat
{
    public static StandardMaterial3D Solid(Color c, float rough = 0.8f) =>
        new StandardMaterial3D { AlbedoColor = c, Roughness = rough };

    public static StandardMaterial3D Unshaded(Color c, bool noDepth = true) => new StandardMaterial3D
    {
        AlbedoColor = c,
        ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
        Transparency = c.A < 1 ? BaseMaterial3D.TransparencyEnum.Alpha : BaseMaterial3D.TransparencyEnum.Disabled,
        NoDepthTest = noDepth,
        BillboardMode = BaseMaterial3D.BillboardModeEnum.Enabled,
        BillboardKeepScale = true,
        RenderPriority = 10,
    };

    public static MeshInstance3D Part(Node3D parent, Mesh mesh, Material m, Vector3 pos, Vector3? rotDeg = null)
    {
        mesh.SurfaceSetMaterial(0, m);
        var mi = new MeshInstance3D { Mesh = mesh, Position = pos };
        if (rotDeg.HasValue) mi.RotationDegrees = rotDeg.Value;
        parent.AddChild(mi);
        return mi;
    }
}

/// Canavarın geçici görünüşü (veya res://Canavarlar/<kod>.glb).
public partial class MonsterView : Node3D
{
    public float Height { get; private set; } = 1.5f;
    Node3D _body;

    public void Setup(MonsterDef def)
    {
        foreach (var c in GetChildren()) c.QueueFree();
        float s = def?.Scale > 0 ? def.Scale : 1f;
        var color = GameDB.ParseColor(def?.Color, new Color(0.5f, 0.4f, 0.3f));
        _body = new Node3D { Name = "Govde" };
        AddChild(_body);

        string path = "res://Canavarlar/" + (def?.Id ?? "") + ".glb";
        if (def != null && ResourceLoader.Exists(path))
        {
            var m = ResourceLoader.Load<PackedScene>(path).Instantiate<Node3D>();
            _body.AddChild(m);
            Height = 2f * s;
            return;
        }
        var mat = Mat.Solid(color);
        var dark = Mat.Solid(color.Darkened(0.35f));
        var eye = Mat.Solid(new Color(1f, 0.85f, 0.2f), 0.3f);
        switch (def?.Shape)
        {
            case "domuz":
                Mat.Part(_body, new BoxMesh { Size = new Vector3(0.8f, 0.7f, 1.3f) }, mat, new Vector3(0, 0.6f, 0));
                Mat.Part(_body, new BoxMesh { Size = new Vector3(0.6f, 0.55f, 0.5f) }, dark, new Vector3(0, 0.7f, 0.8f));
                Mat.Part(_body, new BoxMesh { Size = new Vector3(0.08f, 0.08f, 0.25f) }, Mat.Solid(Colors.White), new Vector3(0.2f, 0.55f, 1.1f));
                Mat.Part(_body, new BoxMesh { Size = new Vector3(0.08f, 0.08f, 0.25f) }, Mat.Solid(Colors.White), new Vector3(-0.2f, 0.55f, 1.1f));
                Legs(dark, 0.3f, 0.45f, 0.35f);
                Height = 1.3f;
                break;
            case "kurt":
                Mat.Part(_body, new BoxMesh { Size = new Vector3(0.55f, 0.6f, 1.4f) }, mat, new Vector3(0, 0.85f, 0));
                Mat.Part(_body, new BoxMesh { Size = new Vector3(0.45f, 0.45f, 0.6f) }, mat, new Vector3(0, 1.15f, 0.9f));
                Mat.Part(_body, new PrismMesh { Size = new Vector3(0.15f, 0.25f, 0.1f) }, dark, new Vector3(0.14f, 1.48f, 0.8f));
                Mat.Part(_body, new PrismMesh { Size = new Vector3(0.15f, 0.25f, 0.1f) }, dark, new Vector3(-0.14f, 1.48f, 0.8f));
                Mat.Part(_body, new BoxMesh { Size = new Vector3(0.12f, 0.12f, 0.7f) }, dark, new Vector3(0, 1f, -0.95f), new Vector3(-25, 0, 0));
                Legs(dark, 0.22f, 0.55f, 0.55f);
                Height = 1.7f;
                break;
            case "orumcek":
                Mat.Part(_body, new SphereMesh { Radius = 0.55f, Height = 0.8f }, mat, new Vector3(0, 0.6f, -0.3f));
                Mat.Part(_body, new SphereMesh { Radius = 0.32f, Height = 0.5f }, dark, new Vector3(0, 0.55f, 0.4f));
                Mat.Part(_body, new SphereMesh { Radius = 0.06f, Height = 0.12f }, eye, new Vector3(0.12f, 0.65f, 0.68f));
                Mat.Part(_body, new SphereMesh { Radius = 0.06f, Height = 0.12f }, eye, new Vector3(-0.12f, 0.65f, 0.68f));
                for (int i = 0; i < 4; i++)
                {
                    float z = 0.35f - i * 0.25f;
                    foreach (int side in new[] { -1, 1 })
                        Mat.Part(_body, new CylinderMesh { TopRadius = 0.04f, BottomRadius = 0.04f, Height = 1.1f }, dark,
                            new Vector3(side * 0.6f, 0.45f, z), new Vector3(0, 0, side * 65));
                }
                Height = 1.3f;
                break;
            case "dev":
                Mat.Part(_body, new CapsuleMesh { Radius = 0.6f, Height = 2.2f }, mat, new Vector3(0, 1.1f, 0));
                Mat.Part(_body, new BoxMesh { Size = new Vector3(1.6f, 0.5f, 0.6f) }, dark, new Vector3(0, 1.75f, 0));
                Mat.Part(_body, new SphereMesh { Radius = 0.12f, Height = 0.24f }, eye, new Vector3(0, 2.0f, 0.5f));
                Height = 2.6f;
                break;
            default: // insansi
                Mat.Part(_body, new CapsuleMesh { Radius = 0.4f, Height = 1.8f }, mat, new Vector3(0, 0.9f, 0));
                Mat.Part(_body, new SphereMesh { Radius = 0.07f, Height = 0.14f }, eye, new Vector3(0.14f, 1.5f, 0.35f));
                Mat.Part(_body, new SphereMesh { Radius = 0.07f, Height = 0.14f }, eye, new Vector3(-0.14f, 1.5f, 0.35f));
                Mat.Part(_body, new BoxMesh { Size = new Vector3(0.15f, 0.9f, 0.15f) }, dark, new Vector3(0.55f, 1.0f, 0.1f), new Vector3(20, 0, 10));
                Mat.Part(_body, new BoxMesh { Size = new Vector3(0.15f, 0.9f, 0.15f) }, dark, new Vector3(-0.55f, 1.0f, 0.1f), new Vector3(20, 0, -10));
                Height = 2.0f;
                break;
        }
        _body.Scale = new Vector3(s, s, s);
        Height *= s;
    }

    void Legs(Material m, float halfW, float halfL, float h)
    {
        foreach (var x in new[] { -halfW, halfW })
            foreach (var z in new[] { -halfL, halfL })
                Mat.Part(_body, new BoxMesh { Size = new Vector3(0.15f, h, 0.15f) }, m, new Vector3(x, h / 2, z));
    }

    /// Ölünce yan yatar.
    public void SetDead(bool dead)
    {
        if (_body == null) return;
        _body.RotationDegrees = dead ? new Vector3(0, 0, 90) : Vector3.Zero;
        _body.Position = dead ? new Vector3(0, 0.4f * _body.Scale.X, 0) : Vector3.Zero;
    }
}

/// Yerdeki sandık. Kendi sandığın parlar; nadir eşyalı sandık altın rengidir.
public partial class ChestView : Node3D
{
    MeshInstance3D _glow;
    double _t;

    public void Setup(bool mine, bool rare)
    {
        foreach (var c in GetChildren()) c.QueueFree();
        var wood = Mat.Solid(rare ? new Color(0.85f, 0.65f, 0.2f) : new Color(0.45f, 0.28f, 0.14f));
        var band = Mat.Solid(new Color(0.75f, 0.72f, 0.65f), 0.4f);
        Mat.Part(this, new BoxMesh { Size = new Vector3(0.9f, 0.5f, 0.6f) }, wood, new Vector3(0, 0.25f, 0));
        Mat.Part(this, new CylinderMesh { TopRadius = 0.3f, BottomRadius = 0.3f, Height = 0.9f, RadialSegments = 12 }, wood,
            new Vector3(0, 0.5f, 0), new Vector3(0, 0, 90));
        Mat.Part(this, new BoxMesh { Size = new Vector3(0.12f, 0.12f, 0.05f) }, band, new Vector3(0, 0.45f, 0.31f));
        if (mine)
        {
            var c = rare ? new Color(1f, 0.8f, 0.2f, 0.35f) : new Color(0.5f, 1f, 0.5f, 0.3f);
            var m = new StandardMaterial3D { AlbedoColor = c, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
            _glow = Mat.Part(this, new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.7f, Height = 2.5f }, m, new Vector3(0, 1.25f, 0));
        }
    }

    public override void _Process(double delta)
    {
        if (_glow == null) return;
        _t += delta;
        _glow.Scale = new Vector3(1, 0.85f + 0.15f * Mathf.Sin((float)_t * 3), 1);
    }
}

/// Başın üstündeki can çubuğu (her zaman kameraya döner).
public partial class HpBar : Node3D
{
    MeshInstance3D _fill;
    StandardMaterial3D _fillMat;
    const float W = 1.1f, H = 0.11f;

    public override void _Ready()
    {
        Mat.Part(this, new QuadMesh { Size = new Vector2(W + 0.06f, H + 0.06f) }, Mat.Unshaded(new Color(0, 0, 0, 0.75f)), Vector3.Zero);
        _fillMat = Mat.Unshaded(new Color(0.85f, 0.2f, 0.2f));
        _fillMat.RenderPriority = 11;
        _fill = Mat.Part(this, new QuadMesh { Size = new Vector2(W, H) }, _fillMat, Vector3.Zero);
    }

    public void Set(int hp, int max, Color color)
    {
        if (_fill == null) return;
        float f = max > 0 ? Mathf.Clamp((float)hp / max, 0, 1) : 0;
        _fill.Scale = new Vector3(Mathf.Max(f, 0.001f), 1, 1);
        _fillMat.AlbedoColor = color;
    }
}

/// Hedefin ayağının altındaki halka.
public partial class SelectionRing : MeshInstance3D
{
    public override void _Ready()
    {
        Mesh = new TorusMesh { InnerRadius = 0.75f, OuterRadius = 0.9f, Rings = 24, RingSegments = 6 };
        MaterialOverride = new StandardMaterial3D
        {
            AlbedoColor = new Color(1f, 0.25f, 0.2f, 0.85f),
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
        };
        Scale = new Vector3(1, 0.1f, 1);
        Position = new Vector3(0, 0.05f, 0);
    }

    public void SetColor(Color c) => ((StandardMaterial3D)MaterialOverride).AlbedoColor = c;
}

/// Yükselip kaybolan hasar/iyileştirme yazısı.
public partial class FloatingText : Label3D
{
    double _life;
    const double Duration = 1.1;
    Vector3 _start;

    public static void Spawn(Node parent, Vector3 pos, string text, Color color, float size = 1f)
    {
        var t = new FloatingText
        {
            Text = text,
            Modulate = color,
            Billboard = BaseMaterial3D.BillboardModeEnum.Enabled,
            FixedSize = true,
            PixelSize = 0.0009f * size,
            FontSize = 56,
            OutlineSize = 14,
            OutlineModulate = new Color(0, 0, 0, 0.9f),
            NoDepthTest = true,
            RenderPriority = 20,
        };
        parent.AddChild(t);
        t._start = pos + new Vector3((float)GD.RandRange(-0.3, 0.3), 0, (float)GD.RandRange(-0.3, 0.3));
        t.GlobalPosition = t._start;
    }

    public override void _Process(double delta)
    {
        _life += delta;
        float k = (float)(_life / Duration);
        GlobalPosition = _start + new Vector3(0, k * 1.2f, 0);
        var m = Modulate;
        m.A = 1 - k * k;
        Modulate = m;
        if (_life >= Duration) QueueFree();
    }
}
