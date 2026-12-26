// Şehir süsleri: Meshy fener direği (Doga/Sehir/fener.glb, 3 bin üçgen). Meydanın kenarına ve dört yola, surların
// içinde ve kapıların dışında, iki yanlı dizilir; fenerin kolu yola bakar. Pazar alanına ve geçitlere konmaz
// (NPC'ler meydanın ortasında, fenerler meydanın kenarında). Hepsi tek MultiMesh (tek çizim). Oyun kuralını değiştirmez (yalnız görüntü).

using System.Collections.Generic;
using Godot;
using Mmo.Net.Proto;

public static class CityDecor
{
    /// Fener modelinde asılı lambanın ortası (modelin kendi birimiyle).
    public static readonly Vector3 FenerAlevi = new(0f, 2.05f, 0.85f);
    public const string LanternPath = "res://Doga/Sehir/fener.glb";

    public static void Build(Node3D parent, Vector2 city, float plazaR, float pathWidth, CityDef def, CastleDef castle,
        List<Vector2> gates)
    {
        if (!ResourceLoader.Exists(LanternPath)) return;
        var scene = ResourceLoader.Load<PackedScene>(LanternPath);
        var tmp = scene.Instantiate<Node3D>();
        var mi = Find(tmp);
        var mesh = mi?.Mesh;
        var local = mi != null ? RelativeTo(tmp, mi) : Transform3D.Identity;
        tmp.Free();
        if (mesh == null) return;
        mesh = (Mesh)mesh.Duplicate();
        Stil.UygulaMesh(mesh, Stil.Tur.Bina);

        var keep = new List<Vector2>(gates);
        Rect2? bazaar = null;
        if (def?.BazaarCenter != null && def.BazaarWidth > 0)
            bazaar = new Rect2(def.BazaarCenter.X - def.BazaarWidth / 2 - 3, def.BazaarCenter.Z - def.BazaarDepth / 2 - 3,
                def.BazaarWidth + 6, def.BazaarDepth + 6);
        float wall = castle != null && castle.Half > 0 ? castle.Half : 64f;

        var spots = new List<(Vector2 p, Vector2 face)>();
        float side = pathWidth * 0.5f + 1.6f;
        // Dört yol: meydanın kenarından surlara kadar, sonra kapının dışında iki çift daha.
        var dirs = new[] { new Vector2(1, 0), new Vector2(-1, 0), new Vector2(0, 1), new Vector2(0, -1) };
        foreach (var d in dirs)
        {
            var nrm = new Vector2(-d.Y, d.X);
            var dists = new List<float>();
            for (float t = plazaR + 4f; t < wall - 4f; t += 11f) dists.Add(t);
            dists.Add(wall + 10f);
            dists.Add(wall + 26f);
            foreach (float t in dists)
                foreach (int sgn in new[] { -1, 1 })
                    spots.Add((city + d * t + nrm * side * sgn, -nrm * sgn));
        }
        // Meydanın çevresi (yolların arasında).
        for (int i = 0; i < 12; i++)
        {
            float a = Mathf.Pi / 12f + i * Mathf.Tau / 12f;
            var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
            spots.Add((city + dir * (plazaR + 1.5f), -dir));
        }

        var xfs = new List<Transform3D>();
        foreach (var (p, face) in spots)
        {
            if (bazaar.HasValue && bazaar.Value.HasPoint(p)) continue;
            bool near = false;
            foreach (var k in keep) if (p.DistanceSquaredTo(k) < 7f * 7f) { near = true; break; }
            if (near) continue;
            // Surların üstüne denk gelmesin.
            float ex = Mathf.Max(Mathf.Abs(p.X - city.X), Mathf.Abs(p.Y - city.Y));
            if (ex > wall - 3f && ex < wall + 5f) continue;
            float y = Terrain.Height(p.X, p.Y) - 0.05f;
            // Modelin kolu -X yönünde: yola baksın.
            float yaw = Mathf.Atan2(face.Y, -face.X);
            xfs.Add(new Transform3D(new Basis(Vector3.Up, yaw), new Vector3(p.X, y, p.Y)) * local);
        }
        if (xfs.Count == 0) return;
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = xfs.Count };
        for (int i = 0; i < xfs.Count; i++) mm.SetInstanceTransform(i, xfs[i]);
        parent.AddChild(new MultiMeshInstance3D
        {
            Name = "Fenerler",
            Multimesh = mm,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            VisibilityRangeEnd = 260f,
        });
        var alevler = new List<Vector3>();
        foreach (var xf in xfs) alevler.Add(xf * FenerAlevi);
        foreach (var a in alevler) YapayIsik.Fener(parent, a);
        YapayIsik.Haleler(parent, "FenerHale", alevler);
        GD.Print($"[Şehir] fener: {xfs.Count}");
    }

    static MeshInstance3D Find(Node n)
    {
        if (n is MeshInstance3D m && m.Mesh != null) return m;
        foreach (var c in n.GetChildren()) { var r = Find(c); if (r != null) return r; }
        return null;
    }

    static Transform3D RelativeTo(Node3D root, Node3D n)
    {
        var xf = Transform3D.Identity;
        for (Node c = n; c != null && c != root; c = c.GetParent())
            if (c is Node3D c3) xf = c3.Transform * xf;
        return xf;
    }
}
