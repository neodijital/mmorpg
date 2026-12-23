using Godot;
using Mmo.Net.Proto;

/// Sınır Savaşı bayrağı: direk ve bez. Bezin rengi bayrağı tutan ırkın (EntityInfo.faction), kimse tutmuyorsa beyaz.
public partial class FlagView : Node3D
{
    public const string TypeId = "bayrak";
    public const float Height = 6.5f;
    ShaderMaterial _mat;
    Faction _owner;

    public override void _Ready()
    {
        var tahta = Mat.Solid(new Color(0.24f, 0.16f, 0.10f));
        var demir = Mat.Solid(new Color(0.32f, 0.31f, 0.30f), 0.45f);
        // Direk dibinde taş yığını (kırlardaki kaya modeli), üstünde demir çemberli direk.
        if (ResourceLoader.Exists("res://Doga/Bitki/Kit_Kaya.obj") && Nature.Model("Kit_Kaya", new Nature.Theme { Key = "bayrak" }, null) is Mesh kaya)
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.Tau / 6 + 0.3f * (i % 2), b = 1.0f + 0.35f * (i % 3);
                AddChild(new MeshInstance3D
                {
                    Name = "Tas" + i, Mesh = kaya, Position = new Vector3(Mathf.Cos(a) * 0.62f, -0.08f, Mathf.Sin(a) * 0.62f),
                    Rotation = new Vector3(0, a * 2.3f, 0), Scale = Vector3.One * b,
                });
            }
        Mat.Part(this, new CylinderMesh { TopRadius = 0.06f, BottomRadius = 0.1f, Height = 6.3f, RadialSegments = 10, Rings = 1 }, tahta, new Vector3(0, 3.15f, 0));
        foreach (float y in new[] { 1.1f, 4.35f, 6.0f })
            Mat.Part(this, new CylinderMesh { TopRadius = 0.1f, BottomRadius = 0.1f, Height = 0.09f, RadialSegments = 10, Rings = 1 }, demir, new Vector3(0, y, 0));
        Mat.Part(this, new CylinderMesh { TopRadius = 0f, BottomRadius = 0.07f, Height = 0.38f, RadialSegments = 8, Rings = 1 }, demir, new Vector3(0, 6.48f, 0));
        _mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://Stil/bayrak.gdshader") };
        AddChild(new MeshInstance3D
        {
            Name = "Bez", MaterialOverride = _mat, Position = new Vector3(0.06f + 1.35f, 5.17f, 0),
            Mesh = new PlaneMesh { Size = new Vector2(2.7f, 1.6f), SubdivideWidth = 18, SubdivideDepth = 5, Orientation = PlaneMesh.OrientationEnum.Z },
        });
        SetOwner(_owner);
    }

    public void SetOwner(Faction f)
    {
        _owner = f;
        if (_mat == null) return;
        _mat.SetShaderParameter("renk", f switch
        {
            Faction.First => new Color(0.13f, 0.27f, 0.68f),
            Faction.Second => new Color(0.14f, 0.45f, 0.19f),
            _ => new Color(0.78f, 0.75f, 0.68f),
        });
    }
}
