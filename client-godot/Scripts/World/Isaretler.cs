// İşaret yapıları: her bölgede uzaktan görünen 2-3 büyük model (yıkık katedral, çökmüş kule, taş kemer, devasa ağaç,
// kül kaplı tapınak). Yerleri sunucudan gelir (haritalar.yaml → isaret_yapilari ve her haritanın isaretler listesi;
// sunucu tarafı server/internal/gamedata/isaret.go). Sunucu yalnız kurala uyan (yürünebilir, düz, yoldan/geçitten/
// canavar bölgesinden uzak) ve modeli yazılmış yapıları yollar; yapının dairesi (ya da kemerin ayakları) TerrainDef.blocks
// ile yürünmezdir, burada ayrıca çarpışma yok.
//
// Çizim: yapı başına bir MultiMesh (1 örnek, Nature.cs ve Kumeler.cs ile aynı ortak toon malzemesi; bölgenin DecorTint'i
// örnek rengi). Model Doga/Bitki/<model>.obj (dokulu, Kit_ ile başlar; tools/meshy/kizil_kaya.py → en büyük boyu 1).
// Modeli istemcide olmayan (dosyası yok ya da dokusuz) yapı çizilmez, Eksik listesine yazılır.

using System.Collections.Generic;
using Godot;

public static class Isaretler
{
    /// Görünürlük mesafesi (m); oradan sonrası zaten sisle kapanır (kameranın çizim sınırı 1200 m, CameraRig.Far).
    public const float Gorunurluk = 600f;

    /// Çizilen yapılar: (harita id, yapı kodu, dünyadaki tabanı, boyu). Vitrin (--oto-test --isaretler) için.
    public static readonly List<(int harita, string yapi, Vector3 taban, float boy)> Konanlar = new();
    /// Modeli istemcide olmadığı için atlanan yapılar: "harita: yapı (model)".
    public static readonly List<string> Eksik = new();

    /// Yapıların merkezleri ve süs tutulmayacak yarıçapları (dünya x, z): WorldBuilder ağaç/küme/çimen koymaz.
    public static IEnumerable<(Vector2 c, float r)> Alanlar(TerrainMap terrain)
    {
        if (terrain?.Def == null) yield break;
        foreach (var l in terrain.Def.Landmarks)
            yield return (new Vector2(terrain.OffX + l.X, l.Z), Mathf.Max(l.R, l.Scale * 0.42f));
    }

    public static void Build(Node3D parent, int mapId, Nature.Theme th, TerrainMap terrain)
    {
        if (terrain?.Def == null || terrain.Def.Landmarks.Count == 0) return;
        Node3D root = null;
        foreach (var l in terrain.Def.Landmarks)
        {
            var mesh = Nature.Model(l.Model, th, null);
            if (mesh == null)
            {
                string e = $"{mapId}: {l.Kind} ({l.Model})";
                if (!Eksik.Contains(e)) Eksik.Add(e);
                GD.Print($"[İşaret] modeli yok, atlandı: harita {mapId} {l.Kind} ({l.Model})");
                continue;
            }
            // Yamaçta tabanı havada kalmasın: yürünmez dairenin çevresindeki en alçak noktaya otur, sonra gom kadar göm.
            float y = terrain.SurfaceLocal(l.X, l.Z);
            for (int k = 0; k < 12; k++)
            {
                float a = k * Mathf.Tau / 12f;
                y = Mathf.Min(y, terrain.SurfaceLocal(l.X + Mathf.Cos(a) * l.R, l.Z + Mathf.Sin(a) * l.R));
            }
            y -= l.Sink;
            float s = l.Scale;
            var xf = new Transform3D(new Basis(Vector3.Up, Mathf.DegToRad(l.Yaw)).Scaled(new Vector3(s, s, s)),
                new Vector3(terrain.OffX + l.X, y, l.Z));
            var mm = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseColors = true,
                Mesh = mesh,
                InstanceCount = 1,
            };
            mm.SetInstanceTransform(0, xf);
            mm.SetInstanceColor(0, mapId == JungleDekor.MapId && l.Model == "Kit_YikikKatedral" ? JungleDekor.KatedralTonu : th.DecorTint);
            if (root == null)
            {
                root = new Node3D { Name = "Isaretler" };
                parent.AddChild(root);
            }
            var mmi = new MultiMeshInstance3D
            {
                Name = l.Kind,
                Multimesh = mm,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
                VisibilityRangeEnd = Gorunurluk,
                VisibilityRangeEndMargin = 20f,
            };
            KameraEngel.Izle(mmi);
            root.AddChild(mmi);
            Konanlar.Add((mapId, l.Kind, xf.Origin, s));
            GD.Print($"[İşaret] harita {mapId}: {l.Kind} ({l.X:0}, {l.Z:0}) taban {y:0.0} m, boy {s:0} m");
        }
    }
}
