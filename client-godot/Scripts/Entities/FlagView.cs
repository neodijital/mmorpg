using Godot;
using Mmo.Net.Proto;

/// Sınır Savaşı bayrağı: direk ve bez. Bezin rengi bayrağı tutan ırkın (EntityInfo.faction), kimse tutmuyorsa beyaz.
public partial class FlagView : Node3D
{
    public const string TypeId = "bayrak";
    public const float Height = 6.5f;
    MeshInstance3D _cloth;
    StandardMaterial3D _mat;
    Faction _owner;
    double _t;

    public override void _Ready()
    {
        var wood = Mat.Solid(new Color(0.4f, 0.3f, 0.2f));
        Mat.Part(this, new CylinderMesh { TopRadius = 1.4f, BottomRadius = 1.6f, Height = 0.25f }, Mat.Solid(new Color(0.45f, 0.42f, 0.4f)),
            new Vector3(0, 0.12f, 0));
        Mat.Part(this, new CylinderMesh { TopRadius = 0.08f, BottomRadius = 0.1f, Height = 6f }, wood, new Vector3(0, 3f, 0));
        _mat = new StandardMaterial3D { AlbedoColor = Colors.White, CullMode = BaseMaterial3D.CullModeEnum.Disabled };
        _cloth = Mat.Part(this, new BoxMesh { Size = new Vector3(1.8f, 1.1f, 0.04f) }, _mat, new Vector3(0.95f, 5.3f, 0));
        SetOwner(_owner);
    }

    public void SetOwner(Faction f)
    {
        _owner = f;
        if (_mat == null) return;
        _mat.AlbedoColor = f switch
        {
            Faction.First => new Color(0.25f, 0.45f, 0.95f),
            Faction.Second => new Color(0.3f, 0.8f, 0.35f),
            _ => new Color(0.92f, 0.92f, 0.9f),
        };
    }

    public override void _Process(double delta)
    {
        _t += delta;
        if (_cloth != null) _cloth.RotationDegrees = new Vector3(0, Mathf.Sin((float)_t * 2f) * 12f, 0);
    }
}
