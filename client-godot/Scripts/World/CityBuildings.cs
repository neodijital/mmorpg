// Şehrin içindeki yapılar: Meshy'de yapılmış evler, dükkân, han, çeşme ve heykel (Doga/Sehir/Yapi/*.glb, 1024 px doku).
// Yerleri sunucudakiyle AYNI formül (server/internal/gamedata/arazi.go → CityBuildings): sunucu bu yapıların
// yerini yürünemez yapar ve kutuları istemciye zaten gönderir (TerrainDef.blocks); burada yalnız görüntü kurulur.
//   - evler: dört surun dibinde, kapının iki yanında üçer tane (11×9 m), önü şehre bakar, komşular farklı çeşit,
//   - iki çeşme meydanın kuzeyinde, iki heykel kuzey kapısının içinde.
// Telefon için: her model çeşidi tek MultiMesh (7 çizim), modeller 6-9 bin üçgen.
using System.Collections.Generic;
using Godot;
using Mmo.Net.Proto;

public static class CityBuildings
{
    const string Dir = "res://Doga/Sehir/Yapi/";
    static readonly string[] Houses = { "ev_a", "ev_b", "ev_c", "dukkan", "han" };

    struct Spot { public string Model; public Vector2 P; public float W, D, Yaw; }

    static List<Spot> Layout(Vector2 c, float yari)
    {
        var o = new List<Spot>();
        if (yari < 40) return o;
        float depth = yari - 6.5f;
        var sides = new (float ox, float oz, float ax, float az, float yaw)[]
            { (0, 1, 1, 0, 180), (0, -1, 1, 0, 0), (1, 0, 0, 1, 270), (-1, 0, 0, 1, 90) };
        int i = 0;
        foreach (var sd in sides)
            foreach (float sgn in new[] { -1f, 1f })
                foreach (float t in new[] { 20f, 33.5f, 47f })
                {
                    o.Add(new Spot
                    {
                        Model = Houses[(i * 2) % 5],
                        P = new Vector2(c.X + sd.ox * depth + sd.ax * sgn * t, c.Y + sd.oz * depth + sd.az * sgn * t),
                        W = 11, D = 9, Yaw = sd.yaw,
                    });
                    i++;
                }
        foreach (float sx in new[] { -1f, 1f })
        {
            o.Add(new Spot { Model = "cesme", P = new Vector2(c.X + sx * 22, c.Y + 22), W = 6, D = 6 });
            o.Add(new Spot { Model = "heykel", P = new Vector2(c.X + sx * 11, c.Y + yari - 20), W = 3, D = 3, Yaw = 180 });
        }
        return o;
    }

    public static void Build(Node3D parent, CastleDef castle)
    {
        if (castle == null || castle.Half <= 0) return;
        var c = new Vector2(castle.Center.X, castle.Center.Z);
        var groups = new Dictionary<string, List<Transform3D>>();
        var meshes = new Dictionary<string, (Mesh mesh, Aabb box)>();
        foreach (var s in Layout(c, castle.Half))
        {
            if (!meshes.TryGetValue(s.Model, out var m)) meshes[s.Model] = m = Load(s.Model);
            if (m.mesh == null) continue;
            var size = m.box.Size;
            // Ön yüz +Z: genişlik X, derinlik Z. Oranı bozmadan kutuya sığdır; heykel boyuna göre (4,6 m).
            float k = s.Model == "heykel" ? 4.6f / size.Y : Mathf.Min(s.W / size.X, s.D / size.Z);
            var center = m.box.GetCenter();
            var basis = new Basis(Vector3.Up, Mathf.DegToRad(s.Yaw)).Scaled(Vector3.One * k);
            var origin = new Vector3(s.P.X, WorldBuilder.GroundHeight(s.P.X, s.P.Y) - 0.05f, s.P.Y)
                - basis * new Vector3(center.X, m.box.Position.Y, center.Z);
            if (!groups.TryGetValue(s.Model, out var list)) groups[s.Model] = list = new List<Transform3D>();
            list.Add(new Transform3D(basis, origin));
        }
        var root = new Node3D { Name = "SehirYapilari" };
        parent.AddChild(root);
        foreach (var kv in groups)
        {
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = meshes[kv.Key].mesh, InstanceCount = kv.Value.Count };
            for (int i = 0; i < kv.Value.Count; i++) mm.SetInstanceTransform(i, kv.Value[i]);
            root.AddChild(new MultiMeshInstance3D
            {
                Name = kv.Key,
                Multimesh = mm,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
                VisibilityRangeEnd = 420f,
            });
        }
        GD.Print($"[Şehir] yapı çeşidi: {groups.Count}");
    }

    /// Yapının kendi örgüsü (sade kademeleri durur) ve düğümünün yeri; SehirSusleri kullanır.
    public static (Mesh, Transform3D) Ham(string name)
    {
        var path = Dir + name + ".glb";
        if (!ResourceLoader.Exists(path)) { GD.PushError($"[Şehir] model yok: {path}"); return (null, default); }
        var scene = GD.Load<PackedScene>(path).Instantiate<Node3D>();
        var mi = Find(scene);
        var mesh = (Mesh)mi?.Mesh.Duplicate();
        var yer = mi != null ? Rel(scene, mi) : default;
        scene.Free();
        Stil.UygulaMesh(mesh, Stil.Tur.Bina);
        return (mesh, yer);
    }

    static (Mesh, Aabb) Load(string name)
    {
        var path = Dir + name + ".glb";
        if (!ResourceLoader.Exists(path)) { GD.PrintErr($"[Şehir] model yok: {path}"); return (null, default); }
        var scene = GD.Load<PackedScene>(path).Instantiate<Node3D>();
        var mi = Find(scene);
        Mesh mesh = null;
        var box = new Aabb();
        if (mi != null)
        {
            // Düğümün kendi dönüşü/ölçeği mesh'e işlenir (Meshy glb'sinde kök düğüm ölçekli olabilir).
            var xf = Rel(scene, mi);
            var src = mi.Mesh;
            var am = new ArrayMesh();
            for (int s = 0; s < src.GetSurfaceCount(); s++)
            {
                var arr = src.SurfaceGetArrays(s);
                var v = (Vector3[])arr[(int)Mesh.ArrayType.Vertex];
                var nr = arr[(int)Mesh.ArrayType.Normal].VariantType != Variant.Type.Nil ? (Vector3[])arr[(int)Mesh.ArrayType.Normal] : null;
                for (int i = 0; i < v.Length; i++) v[i] = xf * v[i];
                if (nr != null) for (int i = 0; i < nr.Length; i++) nr[i] = (xf.Basis * nr[i]).Normalized();
                arr[(int)Mesh.ArrayType.Vertex] = v;
                if (nr != null) arr[(int)Mesh.ArrayType.Normal] = nr;
                arr[(int)Mesh.ArrayType.Tangent] = default(Variant);
                am.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr);
                var mat = mi.GetActiveMaterial(s) as BaseMaterial3D;
                if (mat != null)
                {
                    mat = (BaseMaterial3D)mat.Duplicate();
                    mat.MetallicSpecular = 0.3f;
                    mat.Roughness = 0.85f;
                    mat.Metallic = 0f;
                }
                am.SurfaceSetMaterial(s, mat != null ? Stil.Cevir(mat, Stil.Tur.Bina) : null);
            }
            mesh = am;
            box = am.GetAabb();
        }
        scene.Free();
        return (mesh, box);
    }

    static MeshInstance3D Find(Node n)
    {
        if (n is MeshInstance3D m && m.Mesh != null) return m;
        foreach (var c in n.GetChildren()) { var r = Find(c); if (r != null) return r; }
        return null;
    }

    static Transform3D Rel(Node root, Node3D n)
    {
        var t = Transform3D.Identity;
        for (Node c = n; c != null && c != root; c = c.GetParent())
            if (c is Node3D n3) t = n3.Transform * t;
        return t;
    }
}
