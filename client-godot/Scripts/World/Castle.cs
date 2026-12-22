// Şehrin kalesi: kare surlar, köşelerde kare kuleler, dört yönde kapı ve kapıyı iki yandan tutan altıgen kuleler.
// Modeller Kenney "Castle Kit" (CC0; Kale/ klasörü, kaynak Kale/KAYNAKLAR.md). Ölçüler sunucudan gelir
// (genel.yaml → sehir.sur); surlar ve kuleler sunucuda da yürünemez (server/internal/gamedata/arazi.go CastleBlocks).
//
// Telefon için: aynı modelin bütün kopyaları tek MultiMesh (tek çizim).

using System.Collections.Generic;
using Godot;
using Mmo.Net.Proto;

public static class Castle
{
    const string Dir = "res://Kale/";
    const float Module = 6f;   // bir sur parçasının boyu (m)

    static readonly Dictionary<string, Mesh> _meshes = new Dictionary<string, Mesh>();

    /// Harita boşaltılınca (HaritaYukleyici.cs).
    public static void Bosalt()
    {
        _meshes.Clear();
        _stone = null;
    }

    /// .glb sahnesindeki ilk mesh (Kenney modellerinde tek mesh var).
    static Mesh Load(string name)
    {
        if (_meshes.TryGetValue(name, out var m)) return m;
        m = null;
        string path = Dir + name + ".glb";
        if (ResourceLoader.Exists(path))
        {
            var scene = GD.Load<PackedScene>(path)?.Instantiate();
            if (scene != null)
            {
                m = FindMesh(scene);
                scene.Free();
            }
        }
        _meshes[name] = m;
        return m;
    }

    static Mesh FindMesh(Node n)
    {
        if (n is MeshInstance3D mi && mi.Mesh != null) return mi.Mesh;
        foreach (var c in n.GetChildren())
        {
            var r = FindMesh(c);
            if (r != null) return r;
        }
        return null;
    }

    sealed class Batch
    {
        public readonly List<Transform3D> Items = new List<Transform3D>();
        public bool Shadow = true;
    }

    static ShaderMaterial _stone;
    /// Taş duvar dokusu (Kale/sur.gdshader): modellerin gri/beyaz yüzleri gerçek taş, mavi çatılar koyu arduvaz.
    static ShaderMaterial StoneMaterial()
    {
        if (_stone != null) return _stone;
        var sh = GD.Load<Shader>(Dir + "sur.gdshader");
        var pal = GD.Load<Texture2D>(Dir + "Textures/colormap.png");
        if (sh == null || pal == null) return null;
        _stone = new ShaderMaterial { Shader = sh };
        _stone.SetShaderParameter("palette", pal);
        _stone.SetShaderParameter("stone", Nature.Tex("castle_wall_varriation.jpg"));
        _stone.SetShaderParameter("stone_n", Nature.Tex("castle_wall_varriation_nor.jpg"));
        return _stone;
    }

    public static void Build(Node3D parent, CastleDef c)
    {
        var root = new Node3D { Name = "Kale" };
        parent.AddChild(root);
        var batches = new Dictionary<string, Batch>();
        void Put(string model, Vector3 pos, float yawDeg, Vector3 scale, bool shadow = true)
        {
            if (!batches.TryGetValue(model, out var b)) batches[model] = b = new Batch { Shadow = shadow };
            // Önce modelin kendi eksenlerinde ölçekle, sonra döndür (Basis.Scaled dünya eksenlerinde ölçekler).
            var basis = new Basis(Vector3.Up, Mathf.DegToRad(yawDeg)) * Basis.FromScale(scale);
            // Arazi: kale düzlükte ama yine de zemine otur.
            pos.Y += WorldBuilder.GroundHeight(pos.X, pos.Z) - 0.1f;
            b.Items.Add(new Transform3D(basis, pos));
        }

        float cx = c.Center.X, cz = c.Center.Z, y = c.Half, g = c.Gate * 0.5f;
        float h = c.Height > 0 ? c.Height : 9f;
        float wallYS = h / 1.31f;                       // wall.glb 1.31 birim yüksek
        float thick = Mathf.Max(c.Thickness, 2f) + 0.5f;

        // Dört yön: her biri merkezden "out" yönünde y kadar uzakta, "along" boyunca uzanır.
        var sides = new (Vector2 outDir, Vector2 along, float yaw)[]
        {
            (new Vector2(0, 1), new Vector2(1, 0), 0f),     // kuzey (+Z)
            (new Vector2(0, -1), new Vector2(1, 0), 180f),  // güney
            (new Vector2(1, 0), new Vector2(0, 1), 90f),    // doğu (+X)
            (new Vector2(-1, 0), new Vector2(0, 1), 270f),  // batı
        };
        foreach (var (outDir, along, yaw) in sides)
        {
            var mid = new Vector2(cx, cz) + outDir * y;
            // Sur parçaları: kapı kulesinin dışından (g + 6) köşe kulesine (y - 4) kadar, iki yanda.
            float from = g + 6f, to = y - 4f;
            int n = Mathf.Max(1, Mathf.RoundToInt((to - from) / Module));
            float seg = (to - from) / n;
            foreach (float sgn in new[] { -1f, 1f })
                for (int i = 0; i < n; i++)
                {
                    float t = from + seg * (i + 0.5f);
                    var p = mid + along * (sgn * t);
                    // wall.glb X boyunca uzanır; yaw ile surun yönüne çevrilir.
                    Put("wall", new Vector3(p.X, 0, p.Y), yaw, new Vector3(seg + 0.05f, wallYS, thick));
                }
            // Kapı kuleleri (altıgen) ve kapının üstündeki kemer.
            foreach (float sgn in new[] { -1f, 1f })
            {
                var p = mid + along * (sgn * (g + 3f));
                var pos = new Vector3(p.X, 0, p.Y);
                const float ts = 7.2f;
                Put("tower-hexagon-base", pos, yaw, new Vector3(ts, 7.5f, ts));
                Put("tower-hexagon-mid", pos + new Vector3(0, 1.31f * 7.5f, 0), yaw, new Vector3(ts, 7.5f, ts));
                Put("tower-hexagon-roof", pos + new Vector3(0, (1.31f + 0.46f) * 7.5f, 0), yaw, new Vector3(ts * 1.05f, 7.5f, ts * 1.05f));
            }
            {
                // Kemer: tower-square-arch kapı açıklığını kaplayacak kadar genişletilir (ayakları kulelerin içinde kalır).
                var pos = new Vector3(mid.X, 0, mid.Y);
                Put("tower-square-arch", pos, yaw, new Vector3((c.Gate + 1.5f) / 0.94f, h * 1.05f, thick / 0.94f));
                // Kapının dışına iki sancak.
                var fo = mid + outDir * (thick * 0.5f + 0.15f);
                foreach (float sgn in new[] { -1f, 1f })
                {
                    var fp = fo + along * (sgn * (g + 3f));
                    Put("flag-banner-long", new Vector3(fp.X, h * 0.25f, fp.Y), yaw - 90f, new Vector3(4f, 3.4f, 4f), false);
                }
            }
        }
        // Köşe kuleleri (kare, sivri çatılı) ve tepelerinde flama.
        foreach (var k in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) })
        {
            var p = new Vector2(cx, cz) + k * y;
            var pos = new Vector3(p.X, 0, p.Y);
            const float ts = 9f, ys = 5.2f;
            Put("tower-square-base", pos, 0, new Vector3(ts, ys, ts));
            Put("tower-square-mid-windows", pos + new Vector3(0, 1.01f * ys, 0), 0, new Vector3(ts, ys, ts));
            Put("tower-square-mid", pos + new Vector3(0, 2.02f * ys, 0), 0, new Vector3(ts, ys, ts));
            Put("tower-square-top-roof-high", pos + new Vector3(0, 3.03f * ys, 0), 0, new Vector3(ts, ys, ts));
            Put("flag-pennant", pos + new Vector3(0, 3.03f * ys + 1.3f * ys, 0), 45f * (k.X + 2 * k.Y), new Vector3(5f, 5f, 5f), false);
        }

        foreach (var kv in batches)
        {
            var mesh = Load(kv.Key);
            if (mesh == null) { GD.PrintErr($"[Kale] model yok: {kv.Key}"); continue; }
            var mm = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                Mesh = mesh,
                InstanceCount = kv.Value.Items.Count,
            };
            for (int i = 0; i < kv.Value.Items.Count; i++) mm.SetInstanceTransform(i, kv.Value.Items[i]);
            root.AddChild(new MultiMeshInstance3D
            {
                Name = kv.Key,
                Multimesh = mm,
                CastShadow = kv.Value.Shadow ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
                VisibilityRangeEnd = 600f,
                MaterialOverride = StoneMaterial(),
            });
        }
        GD.Print($"[Kale] {batches.Count} model çeşidi kuruldu");
    }
}
