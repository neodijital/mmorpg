// İnce siyah eldiven (Yavuz isteği, 21.12.2026): Meshy karakterlerinin ve eldiveni modellenmemiş tam zırhların
// (çoğu Büyücü/Sağlıkçı seti) çıplak elleri oyunda ince, koyu bir eldivenle kaplı görünür; parmak çıplak durmaz.
//
// Model yüklenirken bir kez: el ve parmak kemiklerine bağlı üçgenlerden dokusu ten renginde olanlar ayrı bir yüzeye
// alınır ve o yüzey koyu eldiven malzemesiyle çizilir (eldiveni zaten modellenmiş eller ten rengi olmadığından
// değişmez). Sonuç kaynak örgü başına önbellekte tutulur: aynı modeli giyen her karakter aynı örgüyü kullanır.
// Ten ölçüsü ikon aracındakiyle aynı (DevAutomation.ArmorIcons): ton 2-30°, doygunluk 0,16-0,85, parlaklık 0,28+.

using System.Collections.Generic;
using Godot;

public static class IncEldiven
{
    static readonly Dictionary<Mesh, Mesh> Cache = new();
    static readonly Dictionary<Texture2D, Image> Images = new();

    /// Eldivenin rengi: neredeyse siyah, az parlak (ince deri).
    public static readonly StandardMaterial3D Malzeme = new()
    {
        AlbedoColor = new Color(0.075f, 0.07f, 0.08f), Roughness = 0.5f,
    };

    /// n ve altındaki deriye bağlı örgülerin çıplak ellerini kaplar. Stil.Uygula'dan önce çağrılmalı.
    public static void Uygula(Node n)
    {
        if (n is MeshInstance3D mi && mi.Skin != null && mi.Mesh is ArrayMesh am)
        {
            if (!Cache.TryGetValue(am, out var res))
            {
                res = Kur(mi, am);
                Cache[am] = res;
            }
            if (res != am) mi.Mesh = res;
        }
        foreach (var c in n.GetChildren()) Uygula(c);
    }

    static Image ImageOf(Texture2D tex)
    {
        if (Images.TryGetValue(tex, out var img)) return img;
        img = tex.GetImage();
        if (img != null && img.IsCompressed() && img.Decompress() != Error.Ok) img = null;
        Images[tex] = img;
        return img;
    }

    static bool Ten(Image img, Vector2 u)
    {
        int px = Mathf.Clamp((int)(Mathf.PosMod(u.X, 1f) * img.GetWidth()), 0, img.GetWidth() - 1);
        int py = Mathf.Clamp((int)(Mathf.PosMod(u.Y, 1f) * img.GetHeight()), 0, img.GetHeight() - 1);
        var c = img.GetPixel(px, py);
        float hue = c.H * 360f;
        return hue >= 2f && hue <= 30f && c.S >= 0.16f && c.S <= 0.85f && c.V >= 0.28f;
    }

    static Mesh Kur(MeshInstance3D mi, ArrayMesh am)
    {
        if (am.GetBlendShapeCount() > 0) return am;
        var skin = mi.Skin;
        var handBind = new bool[skin.GetBindCount()];
        var foreBind = new bool[handBind.Length];
        var leftBind = new bool[handBind.Length];
        bool any = false;
        for (int b = 0; b < handBind.Length; b++)
        {
            string name = skin.GetBindName(b).ToString().ToLowerInvariant();
            handBind[b] = name.Contains("hand");
            foreBind[b] = name.Contains("forearm");
            leftBind[b] = name.StartsWith("left");
            any |= handBind[b];
        }
        if (!any) return am;

        int n = am.GetSurfaceCount();
        var keepIdx = new int[n][];
        var bareIdx = new int[n][];
        var arrays = new Godot.Collections.Array[n];
        int bareTotal = 0;
        for (int s = 0; s < n; s++)
        {
            var arr = arrays[s] = am.SurfaceGetArrays(s);
            var verts = arr[(int)Mesh.ArrayType.Vertex].AsVector3Array();
            var idxV = arr[(int)Mesh.ArrayType.Index];
            int[] idx = idxV.VariantType == Variant.Type.PackedInt32Array ? idxV.AsInt32Array() : null;
            if (idx == null || idx.Length == 0) { idx = new int[verts.Length]; for (int i = 0; i < idx.Length; i++) idx[i] = i; }
            keepIdx[s] = idx;
            var mat = am.SurfaceGetMaterial(s) as BaseMaterial3D;
            var bv = arr[(int)Mesh.ArrayType.Bones];
            var wv = arr[(int)Mesh.ArrayType.Weights];
            var uvV = arr[(int)Mesh.ArrayType.TexUV];
            if (mat?.AlbedoTexture == null || bv.VariantType != Variant.Type.PackedInt32Array ||
                wv.VariantType != Variant.Type.PackedFloat32Array || uvV.VariantType != Variant.Type.PackedVector2Array)
                continue;
            var img = ImageOf(mat.AlbedoTexture);
            if (img == null) continue;
            var bo = bv.AsInt32Array();
            var w = wv.AsFloat32Array();
            var uv = uvV.AsVector2Array();
            int per = bo.Length / System.Math.Max(verts.Length, 1);
            var hand = new bool[verts.Length];
            var handOf = new int[verts.Length];   // hangi el: sol ya da sağ (parmak kemikleri de adından)
            for (int v = 0; v < verts.Length; v++)
            {
                int best = 0;
                for (int k = 1; k < per; k++) if (w[v * per + k] > w[v * per + best]) best = k;
                int bind = bo[v * per + best];
                hand[v] = bind >= 0 && bind < handBind.Length && handBind[bind];
                handOf[v] = hand[v] && leftBind[bind] ? 1 : 0;
            }
            var keep = new List<int>(idx.Length);
            var bare = new List<int>();
            for (int t = 0; t + 2 < idx.Length; t += 3)
            {
                int a = idx[t], b = idx[t + 1], c = idx[t + 2];
                bool isBare = hand[a] && hand[b] && hand[c] && Ten(img, (uv[a] + uv[b] + uv[c]) / 3f);
                var list = isBare ? bare : keep;
                list.Add(a); list.Add(b); list.Add(c);
            }
            if (bare.Count == 0) continue;
            // Ele bağlı ama el olmayan ten renkli parçalar (modelin elindeki ahşap asa/sopa) eldiven sayılmaz: yalnız
            // bilekten karakter boyunun %11'i uzaklığa kadarki üçgenler (parmak uçları) kaplanır. Bilek: el kemiğine bağlı
            // olup önkoldan da ağırlık alan köşelerin ortası (her el için ayrı).
            float limit = am.GetAabb().Size.Y * 0.11f;
            var wristSum = new Dictionary<int, Vector3>();
            var wristN = new Dictionary<int, int>();
            for (int v = 0; v < verts.Length; v++)
            {
                if (!hand[v]) continue;
                float fw = 0;
                for (int k = 0; k < per; k++)
                {
                    int bb = bo[v * per + k];
                    if (bb >= 0 && bb < foreBind.Length && foreBind[bb]) fw += w[v * per + k];
                }
                if (fw < 0.15f) continue;
                wristSum[handOf[v]] = (wristSum.TryGetValue(handOf[v], out var ws) ? ws : Vector3.Zero) + verts[v];
                wristN[handOf[v]] = (wristN.TryGetValue(handOf[v], out var wn) ? wn : 0) + 1;
            }
            var bare2 = new List<int>(bare.Count);
            for (int i = 0; i + 2 < bare.Count; i += 3)
            {
                int side = handOf[bare[i]];
                bool near = wristN.TryGetValue(side, out int cnt) &&
                            ((verts[bare[i]] + verts[bare[i + 1]] + verts[bare[i + 2]]) / 3f).DistanceTo(wristSum[side] / cnt) < limit;
                var list = near ? bare2 : keep;
                list.Add(bare[i]); list.Add(bare[i + 1]); list.Add(bare[i + 2]);
            }
            bare = bare2;
            if (bare.Count == 0) continue;
            keepIdx[s] = keep.ToArray();
            bareIdx[s] = bare.ToArray();
            bareTotal += bare.Count / 3;
        }
        if (bareTotal == 0) return am;

        var res = new ArrayMesh();
        res.ResourceName = am.ResourceName;
        void Add(Godot.Collections.Array arr, int[] idx, Material m, int s)
        {
            if (idx.Length == 0) return;
            arr[(int)Mesh.ArrayType.Index] = idx;
            var flags = (Mesh.ArrayFormat)am.SurfaceGetFormat(s) & Mesh.ArrayFormat.FlagUse8BoneWeights;
            res.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr, null, null, flags);
            res.SurfaceSetMaterial(res.GetSurfaceCount() - 1, m);
        }
        for (int s = 0; s < n; s++) Add(arrays[s], keepIdx[s], am.SurfaceGetMaterial(s), s);
        for (int s = 0; s < n; s++) if (bareIdx[s] != null) Add(arrays[s], bareIdx[s], Malzeme, s);
        return res;
    }
}
