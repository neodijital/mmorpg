// Ağaç arası sahte ışık huzmeleri (atmosfer, 0.67.0). Paletinde "huzme" gücü olan bölgelerde (Orman, Bataklık;
// Stil/bolge_paletleri.json) iki yakın ağacın arasına saydam, yumuşak kenarlı, dokusuz bir kart konur; kartın üst
// ucu güneşe doğrudur ve kendi ekseni çevresinde kameraya döner (Stil/isik_huzmesi.gdshader). Yön, renk ve güç
// StilOrtam'dan global uniform olarak gelir, bölge geçişinde 2 sn'de yumuşakça değişir.
//
// Telefon için: az sayıda (harita başına Huzme × 160, koruların içinde), haritanın hepsi tek MultiMesh (tek çizim);
// 82 m'den uzak ve kameranın dibindeki kartlar gölgelendiricide büzülür, piksel çizilmez. Pil Tasarrufu'nda kapalı,
// Dengeli'de yarısı, Yüksek'te hepsi (GraphicsQuality.Profiller → Huzme; Apply → KaliteUygula). Gölge düşürmez, derinliğe yazmaz.

using System.Collections.Generic;
using Godot;

public static class IsikHuzmesi
{
    public const string ShaderPath = "res://Stil/isik_huzmesi.gdshader";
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

        // Haritanın bütün huzmeleri tek MultiMesh (tek çizim). Uzaktaki kartlar gölgelendiricide tek noktaya büzülür,
        // piksel çizilmez; köşe hesabı 4 × kart sayısı kadar (önemsiz).
        var mm = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            Mesh = _mesh,
            InstanceCount = spots.Count,
        };
        var lo = spots[0]; var hi = spots[0];
        for (int i = 0; i < spots.Count; i++)
        {
            var p = spots[i];
            float gen = rnd.RandfRange(2.5f, 4.5f), boy = rnd.RandfRange(14f, 20f);
            mm.SetInstanceTransform(i, new Transform3D(Basis.Identity.Scaled(new Vector3(gen, boy, 1f)), p));
            mm.SetInstanceColor(i, new Color(rnd.Randf(), 0f, 0f, rnd.RandfRange(0.7f, 1f)));
            lo = new Vector3(Mathf.Min(lo.X, p.X), Mathf.Min(lo.Y, p.Y), Mathf.Min(lo.Z, p.Z));
            hi = new Vector3(Mathf.Max(hi.X, p.X), Mathf.Max(hi.Y, p.Y), Mathf.Max(hi.Z, p.Z));
        }
        var mi = new MultiMeshInstance3D
        {
            Name = "IsikHuzmeleri",
            Multimesh = mm,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            // Kartlar gölgelendiricide güneşe doğru uzar: kırpılmasın diye geniş kutu.
            CustomAabb = new Aabb(lo - new Vector3(25, 2, 25), hi - lo + new Vector3(50, 32, 50)),
        };
        mi.SetMeta("huzme_sayi", spots.Count);
        parent.AddChild(mi);
        Hepsi.Add(mi);
        float offX = Terrain.ForMap(mapId)?.OffX ?? 0f;
        GD.Print($"[Huzme] harita {mapId}: {spots.Count} ışık huzmesi (tek çizim); ilki haritada {spots[0].X - offX:0},{spots[0].Z:0}");
        KaliteUygula(GraphicsQuality.P);
    }

    /// Kademenin huzme oranı (GraphicsQuality): Pil 0 (kapalı), Dengeli yarısı (karışık sırada yerleştiği için her
    /// yerde seyrekleşir), Yüksek hepsi.
    public static void KaliteUygula(GraphicsQuality.Profil p)
    {
        for (int i = Hepsi.Count - 1; i >= 0; i--)
        {
            var mi = Hepsi[i];
            if (!GodotObject.IsInstanceValid(mi)) { Hepsi.RemoveAt(i); continue; }
            int n = mi.GetMeta("huzme_sayi").AsInt32();
            mi.Visible = p.Huzme > 0f;
            mi.Multimesh.VisibleInstanceCount = p.Huzme >= 1f ? -1 : Mathf.Max(1, Mathf.CeilToInt(n * p.Huzme));
        }
    }
}
