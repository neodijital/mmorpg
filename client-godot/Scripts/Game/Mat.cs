using Godot;
using Mmo.Net.Proto;

static class Mat
{
    /// Modeli ortak toon stiline çevirir (Stil.Uygula'nın kısayolu): canavar, karakter, NPC, bina, doğa hep buradan.
    public static void Toon(Node model, Stil.Tur tur, Color? tint = null) => Stil.Uygula(model, tur, tint);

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
