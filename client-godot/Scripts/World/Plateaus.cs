// Yaylalar: sunucunun arazisindeki her "yayla"nın (kenarları uçurum, üstü düz tepe; haritalar.yaml → arazi.yayla)
// yerine Meshy'nin çimenli kayalık platosu çizilir (Doga/Yayla/yayla.glb, 8 bin üçgen). Kızıl Kanyon'da aynı model
// kızıl kaya dokusuyla (yayla_kanyon.glb), Kül Dağları'nda aynı kızıl model karartılıp kara bazalta döner. Oyun kuralı değişmez: yürünebilirlik hâlâ sunucunun arazisinden gelir;
// model, uçurumun tabanıyla üst düzlüğün arasını kaplayacak boyda konur, üstü yaylanın üst yüzeyiyle aynı hizadadır.

using System.Collections.Generic;
using Godot;

public static class Plateaus
{
    public const string ModelPath = "res://Doga/Yayla/yayla.glb";
    public const string CanyonModelPath = "res://Doga/Yayla/yayla_kanyon.glb";
    const int KindPlateau = 2; // TerrainFeature.kind: 0 tepe, 1 dağ, 2 yayla, 3 çukur
    const int AshMapId = 6;    // Kül Dağları
    static readonly Color AshTint = new Color(0.36f, 0.32f, 0.31f);
    static readonly Dictionary<Material, Material> AshMats = new Dictionary<Material, Material>();

    /// Kızıl kanyon malzemesinin karartılmış kopyası (doku aynı, renk çarpanı koyu).
    static Material Ash(Material src)
    {
        if (src is not BaseMaterial3D bm) return src;
        if (AshMats.TryGetValue(src, out var m)) return m;
        var d = (BaseMaterial3D)bm.Duplicate();
        d.AlbedoColor = bm.AlbedoColor * AshTint;
        AshMats[src] = d;
        return d;
    }

    static readonly Dictionary<string, (PackedScene scene, Aabb box)> Cache = new Dictionary<string, (PackedScene, Aabb)>();

    /// Harita boşaltılınca (HaritaYukleyici.cs).
    public static void Bosalt()
    {
        Cache.Clear();
        AshMats.Clear();
    }

    static (PackedScene scene, Aabb box) Load(string path)
    {
        if (Cache.TryGetValue(path, out var c)) return c;
        c = (null, new Aabb());
        if (ResourceLoader.Exists(path))
        {
            var s = ResourceLoader.Load<PackedScene>(path);
            var tmp = s.Instantiate<Node3D>();
            c = (s, MeshAabb(tmp, Transform3D.Identity));
            tmp.Free();
        }
        Cache[path] = c;
        return c;
    }

    public static void Build(Node3D parent, int mapId, TerrainMap terrain)
    {
        if (terrain == null || !terrain.Ready) return;
        var (scene, box) = Load(mapId == 4 || mapId == AshMapId ? CanyonModelPath : ModelPath);
        if (scene == null || box.Size.X <= 0) return;

        // Modelin ayak izinin merkezden en uzak noktası (dönük dikdörtgenin köşesi).
        float modelR = 0.5f * new Vector2(box.Size.X, box.Size.Z).Length();
        Node3D root = null;
        int n = 0;
        var fs = terrain.Def.Features;
        for (int i = 0; i < fs.Count; i++)
        {
            var f = fs[i];
            if (f.Kind != KindPlateau || f.R < 8f) continue;
            float k = f.R * 0.95f / modelR;
            // Üst: yaylanın ortasındaki yüzey. Taban: uçurumun dışındaki en alçak yer.
            float top = terrain.SurfaceLocal(f.X, f.Z);
            float lo = top;
            for (int s = 0; s < 16; s++)
            {
                float ang = s * Mathf.Tau / 16f;
                var q = new Vector2(f.X, f.Z) + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * (f.R * 1.2f + 2f);
                lo = Mathf.Min(lo, terrain.SurfaceLocal(q.X, q.Y));
            }
            float baseY = lo - 1.5f;
            float height = top + 0.15f - baseY;
            if (height < 2f) continue;
            float ky = height / box.Size.Y;

            if (root == null)
            {
                root = new Node3D { Name = "Yaylalar" };
                parent.AddChild(root);
            }
            var m = scene.Instantiate<Node3D>();
            m.Name = "Yayla" + n++;
            root.AddChild(m);
            // Aynı yayla her açılışta aynı yöne baksın.
            float yaw = (float)((f.X * 12.9898 + f.Z * 78.233) % Mathf.Tau);
            m.Basis = new Basis(Vector3.Up, yaw).Scaled(new Vector3(k, ky, k));
            m.Position = new Vector3(terrain.OffX + f.X, baseY - box.Position.Y * ky, f.Z);
            foreach (var mi in FindMeshes(m))
            {
                mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
                mi.VisibilityRangeEnd = 450f;
                if (mapId == AshMapId && mi.Mesh != null)
                    for (int si = 0; si < mi.Mesh.GetSurfaceCount(); si++)
                        mi.SetSurfaceOverrideMaterial(si, Ash(mi.GetActiveMaterial(si)));
                Stil.Uygula(mi, Stil.Tur.Bina);
            }
        }
        if (n > 0) GD.Print($"[Yayla] harita {mapId}: {n}");
    }

    static IEnumerable<MeshInstance3D> FindMeshes(Node n)
    {
        if (n is MeshInstance3D mi) yield return mi;
        foreach (var c in n.GetChildren())
            foreach (var x in FindMeshes(c)) yield return x;
    }

    static Aabb MeshAabb(Node n, Transform3D xf)
    {
        var box = new Aabb();
        bool has = false;
        if (n is Node3D n3) xf *= n3.Transform;
        if (n is MeshInstance3D mi && mi.Mesh != null) { box = xf * mi.Mesh.GetAabb(); has = true; }
        foreach (var c in n.GetChildren())
        {
            var b = MeshAabb(c, xf);
            if (b.Size == Vector3.Zero) continue;
            box = has ? box.Merge(b) : b;
            has = true;
        }
        return box;
    }
}
