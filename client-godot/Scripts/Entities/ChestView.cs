using Godot;
using Mmo.Net.Proto;

/// Yerdeki sandık. Kendi sandığının üstünde ince bir ışık durur; nadir eşyalı sandık altın rengidir.
public partial class ChestView : Node3D
{
    public void Setup(bool mine, bool rare)
    {
        foreach (var c in GetChildren()) c.QueueFree();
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

    static Shader _isik;
    static Mesh _kart;

    void AddGlow(bool rare)
    {
        _isik ??= GD.Load<Shader>("res://Stil/ganimet_isigi.gdshader");
        _kart ??= new QuadMesh { Size = new Vector2(0.9f, 2.6f), CenterOffset = new Vector3(0, 1.3f, 0) };
        var m = new ShaderMaterial { Shader = _isik };
        m.SetShaderParameter("renk", rare ? new Color(1f, 0.72f, 0.25f) : new Color(0.62f, 0.95f, 0.72f));
        m.SetShaderParameter("guc", rare ? 1f : 0.75f);
        AddChild(new MeshInstance3D
        {
            Name = "Isik", Mesh = _kart, MaterialOverride = m, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }
}
