// Ağaç arası sahte ışık huzmeleri (atmosfer, 0.67.0). Paletinde "huzme" gücü olan bölgelerde (Orman, Bataklık;
// Stil/bolge_paletleri.json) iki yakın ağacın arasına saydam, yumuşak kenarlı, dokusuz bir kart konur; kartın üst
// ucu güneşe doğrudur ve kendi ekseni çevresinde kameraya döner (Stil/isik_huzmesi.gdshader). Yön, renk ve güç
// StilOrtam'dan global uniform olarak gelir, bölge geçişinde 2 sn'de yumuşakça değişir.
//
// Telefon için: az sayıda (harita başına Huzme × 160, koruların içinde), 256 m'lik parçalar halinde MultiMesh (parça başına tek
// çizim), 85 m'den uzak parça hiç çizilmez. Pil Tasarrufu'nda kapalı, Dengeli'de her parçanın yarısı, Yüksek'te
// hepsi (GraphicsQuality.Apply → KaliteUygula). Gölge düşürmez, derinliğe yazmaz.

using System.Collections.Generic;
using Godot;

public static class IsikHuzmesi
{
    public const string ShaderPath = "res://Stil/isik_huzmesi.gdshader";
    const float Parca = 256f;
    const int HaritaBasina = 160;

    static ShaderMaterial _mat;
    static QuadMesh _mesh;
    static readonly List<MultiMeshInstance3D> Hepsi = new();

    static ShaderMaterial Mat()
    {
        if (_mat != null) return _mat;
        if (!ResourceLoader.Exists(ShaderPath)) return null;
        _mat = new ShaderMaterial { Shader = GD.Load<Shader>(ShaderPath) };
        return _mat;
    }

    /// trees: haritaya konan ağaçların dünya konumları (Nature.Scatter).
    public static void Build(Node3D parent, int mapId, List<Vector3> trees, ulong seed)
    {
        float guc = StilOrtam.Palet(mapId.ToString()).Huzme;
        if (guc <= 0f || trees == null || trees.Count < 2 || Mat() == null) return;
        _mesh ??= new QuadMesh { Size = Vector2.One, Material = _mat };

        var rnd = new RandomNumberGenerator { Seed = seed ^ 0x5bd1e995UL };
        int want = Mathf.Clamp((int)(HaritaBasina * Mathf.Min(guc, 1.5f)), 1, 240);
        var spots = new List<Vector3>();
        for (int tries = 0; tries < want * 30 && spots.Count < want; tries++)
        {
            var a = trees[rnd.RandiRange(0, trees.Count - 1)];
            // Yakındaki bir ağaç (5-14 m): aralarındaki boşluk.
            Vector3? b = null;
            for (int k = 0; k < 24; k++)
            {
                var c = trees[rnd.RandiRange(0, trees.Count - 1)];
                float d = new Vector2(c.X - a.X, c.Z - a.Z).Length();
                if (d >= 5f && d <= 14f) { b = c; break; }
            }
            if (b == null) continue;
            var m = (a + b.Value) * 0.5f;
            bool yakin = false;
            foreach (var s in spots) if (new Vector2(s.X - m.X, s.Z - m.Z).LengthSquared() < 12f * 12f) { yakin = true; break; }
            if (yakin) continue;
            m.Y = Mathf.Min(a.Y, b.Value.Y);
            spots.Add(m);
        }
        if (spots.Count == 0) return;

        var cells = new Dictionary<(int, int), List<Vector3>>();
        foreach (var s in spots)
        {
            var key = (Mathf.FloorToInt(s.X / Parca), Mathf.FloorToInt(s.Z / Parca));
            if (!cells.TryGetValue(key, out var l)) cells[key] = l = new List<Vector3>();
            l.Add(s);
        }
        foreach (var kv in cells)
        {
            var list = kv.Value;
            var mm = new MultiMesh
            {
                TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
                UseColors = true,
                Mesh = _mesh,
                InstanceCount = list.Count,
            };
            float minY = float.MaxValue, maxY = float.MinValue;
            for (int i = 0; i < list.Count; i++)
            {
                float gen = rnd.RandfRange(2.5f, 4.5f), boy = rnd.RandfRange(14f, 20f);
                mm.SetInstanceTransform(i, new Transform3D(Basis.Identity.Scaled(new Vector3(gen, boy, 1f)), list[i]));
                mm.SetInstanceColor(i, new Color(rnd.Randf(), 0f, 0f, rnd.RandfRange(0.7f, 1f)));
                minY = Mathf.Min(minY, list[i].Y);
                maxY = Mathf.Max(maxY, list[i].Y);
            }
            var org = new Vector3((kv.Key.Item1 + 0.5f) * Parca, 0, (kv.Key.Item2 + 0.5f) * Parca);
            var mi = new MultiMeshInstance3D
            {
                Name = $"Huzme_{kv.Key.Item1}_{kv.Key.Item2}",
                Multimesh = mm,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                VisibilityRangeEnd = 85f + Parca * 0.71f,  // parçanın ortasına göre; gölgelendirici her kartı 55-80 m'de söndürür
                VisibilityRangeEndMargin = 10f,
                // Kartlar gölgelendiricide güneşe doğru uzar: kırpılmasın diye geniş kutu.
                CustomAabb = new Aabb(new Vector3(-Parca * 0.5f - 25, minY - 2, -Parca * 0.5f - 25), new Vector3(Parca + 50, maxY - minY + 30, Parca + 50)),
                Position = org,
            };
            // Örnekler dünya konumunda yazıldı; düğüm parçanın ortasında: örnekleri ona göre kaydır.
            for (int i = 0; i < list.Count; i++)
            {
                var t = mm.GetInstanceTransform(i);
                t.Origin -= org;
                mm.SetInstanceTransform(i, t);
            }
            mi.SetMeta("huzme_sayi", list.Count);
            parent.AddChild(mi);
            Hepsi.Add(mi);
        }
        float offX = Terrain.ForMap(mapId)?.OffX ?? 0f;
        GD.Print($"[Huzme] harita {mapId}: {spots.Count} ışık huzmesi, {cells.Count} parça; ilki haritada {spots[0].X - offX:0},{spots[0].Z:0}");
        KaliteUygula(GraphicsQuality.Current);
    }

    /// Pil Tasarrufu: kapalı; Dengeli: her parçanın yarısı; Yüksek: hepsi.
    public static void KaliteUygula(GraphicsQuality.Level q)
    {
        for (int i = Hepsi.Count - 1; i >= 0; i--)
        {
            var mi = Hepsi[i];
            if (!GodotObject.IsInstanceValid(mi)) { Hepsi.RemoveAt(i); continue; }
            int n = mi.GetMeta("huzme_sayi").AsInt32();
            mi.Visible = q != GraphicsQuality.Level.PilTasarrufu;
            mi.Multimesh.VisibleInstanceCount = q == GraphicsQuality.Level.Yuksek ? -1 : Mathf.Max(1, (n + 1) / 2);
        }
    }
}
