// Haritaya konan hazır modeller (sunucu: haritalar.yaml → model; MapDef.model). Şimdilik Düello Arenası:
// Yavuz'un verdiği Tripo modeli (Harita/duello_arena.glb; tools/meshy/arena_hazirla.py). Modelin (0, 0, 0)'ı dövüş
// zemininin ortası ve üst yüzeyidir; sunucunun yürünen dairesi (duello.yaml → arena) bu zeminin içindedir.

using Godot;

public static class MapModels
{
    public static void Build(Node3D parent, Mmo.Net.Proto.MapModel m, TerrainMap terrain)
    {
        if (m == null || string.IsNullOrEmpty(m.Name) || m.Pos == null) return;
        string path = "res://Harita/" + m.Name + ".glb";
        if (!ResourceLoader.Exists(path)) return;
        var scene = ResourceLoader.Load<PackedScene>(path);
        var node = scene.Instantiate<Node3D>();
        node.Name = "Model_" + m.Name;
        float y = (terrain != null ? terrain.SurfaceLocal(m.Pos.X - terrain.OffX, m.Pos.Z) : WorldBuilder.GroundHeight(m.Pos.X, m.Pos.Z)) + m.Y;
        node.Position = new Vector3(m.Pos.X, y, m.Pos.Z);
        parent.AddChild(node);
        foreach (var c in node.FindChildren("*", "MeshInstance3D", true, false))
            if (c is MeshInstance3D mi && mi.Mesh != null) KameraEngel.Izle(mi, y + 0.6f);
    }
}
