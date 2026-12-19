using Godot;
using Mmo.Net.Proto;

/// Yerdeki sandık. Kendi sandığın parlar; nadir eşyalı sandık altın rengidir.
public partial class ChestView : Node3D
{
    MeshInstance3D _glow;
    double _t;

    public void Setup(bool mine, bool rare)
    {
        foreach (var c in GetChildren()) c.QueueFree();
        _glow = null;
        // Meshy'de üretilmiş runik sandık (0,7 m, 4 bin üçgen). Nadir eşyalısı altın renge boyanır.
        if (MonsterView.LoadModel("sandik") is PackedScene ps)
        {
            var m = ps.Instantiate<Node3D>();
            m.Name = "Model";
            AddChild(m);
            Stil.Uygula(m, Stil.Tur.Bina, rare ? new Color(1.35f, 1.1f, 0.55f) : null);
            if (mine) AddGlow(rare);
            return;
        }
        var wood = Mat.Solid(rare ? new Color(0.85f, 0.65f, 0.2f) : new Color(0.45f, 0.28f, 0.14f));
        var band = Mat.Solid(new Color(0.75f, 0.72f, 0.65f), 0.4f);
        Mat.Part(this, new BoxMesh { Size = new Vector3(0.9f, 0.5f, 0.6f) }, wood, new Vector3(0, 0.25f, 0));
        Mat.Part(this, new CylinderMesh { TopRadius = 0.3f, BottomRadius = 0.3f, Height = 0.9f, RadialSegments = 12 }, wood,
            new Vector3(0, 0.5f, 0), new Vector3(0, 0, 90));
        Mat.Part(this, new BoxMesh { Size = new Vector3(0.12f, 0.12f, 0.05f) }, band, new Vector3(0, 0.45f, 0.31f));
        if (mine) AddGlow(rare);
    }

    void AddGlow(bool rare)
    {
        var c = rare ? new Color(1f, 0.8f, 0.2f, 0.35f) : new Color(0.5f, 1f, 0.5f, 0.3f);
        var m = new StandardMaterial3D { AlbedoColor = c, ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha };
        _glow = Mat.Part(this, new CylinderMesh { TopRadius = 0.05f, BottomRadius = 0.7f, Height = 2.5f }, m, new Vector3(0, 1.25f, 0));
    }

    public override void _Process(double delta)
    {
        if (_glow == null) return;
        _t += delta;
        _glow.Scale = new Vector3(1, 0.85f + 0.15f * Mathf.Sin((float)_t * 3), 1);
    }
}
