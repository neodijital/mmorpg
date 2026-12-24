// İnce siyah eldiven (Yavuz isteği, 21.12.2026): Meshy karakterlerinin ve eldiveni modellenmemiş tam zırhların
// (çoğu Büyücü/Sağlıkçı seti) çıplak elleri oyunda ince, koyu bir eldivenle kaplı görünür; parmak çıplak durmaz.
//
// Model yüklenirken bir kez: el ve parmak kemiklerine bağlı üçgenlerden dokusu ten renginde olanlar ayrı bir yüzeye
// alınır ve o yüzey koyu eldiven malzemesiyle çizilir (eldiveni zaten modellenmiş eller ten rengi olmadığından
// değişmez). Sonuç kaynak örgü başına önbellekte tutulur: aynı modeli giyen her karakter aynı örgüyü kullanır.
// Ten ölçüsü ikon aracındakiyle aynı (DevAutomation.ArmorIcons): ton 2-30°, doygunluk 0,16-0,85, parlaklık 0,28+.

using System.Collections.Concurrent;
using System.Collections.Generic;
using Godot;

public static class IncEldiven
{
    static readonly ConcurrentDictionary<Mesh, Mesh> Cache = new();
    [System.ThreadStatic] static Dictionary<Texture2D, Image> _images;
    static Dictionary<Texture2D, Image> Images => _images ??= new();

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

    /// Dokunun çözülmüş hâli; giydirme bitince bırakılır (her biri 4-5 MB, tutulursa görülen her zırhla bellek dolar).
    internal static Image ImageOf(Texture2D tex)
    {
        if (Images.TryGetValue(tex, out var img)) return img;
        img = tex.GetImage();
        if (img != null && img.IsCompressed() && img.Decompress() != Error.Ok) img = null;
        if (MeshVeri.Acik) Images[tex] = img;
        return img;
    }

    internal static void DokulariBirak()
    {
        foreach (var img in Images.Values) img?.Dispose();
        Images.Clear();
    }

    internal static bool Ten(Image img, Vector2 u)
    {
        int px = Mathf.Clamp((int)(Mathf.PosMod(u.X, 1f) * img.GetWidth()), 0, img.GetWidth() - 1);
        int py = Mathf.Clamp((int)(Mathf.PosMod(u.Y, 1f) * img.GetHeight()), 0, img.GetHeight() - 1);
        var c = img.GetPixel(px, py);
        float hue = c.H * 360f;
        return hue >= 2f && hue <= 30f && c.S >= 0.16f && c.S <= 0.85f && c.V >= 0.28f;
    }

    static (Vector3, Vector3) Kenar(Vector3 a, Vector3 b) => a < b ? (a, b) : (b, a);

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
            var arr = arrays[s] = MeshVeri.Al(am, s);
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
            var hand = new bool[verts.Length];    // en ağır kemiği el ya da parmak
            var kol = new bool[verts.Length];     // en ağır kemiği el, parmak ya da önkol
            var side = new int[verts.Length];     // 0 sağ, 1 sol
            // Bilek: el kemiğine bağlı olup önkoldan da ağırlık alan köşelerin ortası; elin yönü: bilekten elin ortasına.
            var bilek = new Vector3[2]; var orta = new Vector3[2];
            var bilekN = new int[2]; var ortaN = new int[2];
            for (int v = 0; v < verts.Length; v++)
            {
                int best = 0;
                float fw = 0;
                for (int k = 0; k < per; k++)
                {
                    if (w[v * per + k] > w[v * per + best]) best = k;
                    int bb = bo[v * per + k];
                    if (bb >= 0 && bb < foreBind.Length && foreBind[bb]) fw += w[v * per + k];
                }
                int bind = bo[v * per + best];
                if (bind < 0 || bind >= handBind.Length) continue;
                hand[v] = handBind[bind];
                kol[v] = hand[v] || foreBind[bind];
                side[v] = leftBind[bind] ? 1 : 0;
                if (!hand[v]) continue;
                orta[side[v]] += verts[v]; ortaN[side[v]]++;
                if (fw >= 0.15f) { bilek[side[v]] += verts[v]; bilekN[side[v]]++; }
            }
            // Ele bağlı ama el olmayan ten renkli parçalar (modelin elindeki ahşap asa/sopa) eldiven sayılmaz: yalnız
            // bilekten karakter boyunun %11'i uzaklığa kadarki üçgenler (parmak uçları) kaplanır.
            float boy = am.GetAabb().Size.Y, limit = boy * 0.11f;
            var yon = new Vector3[2];
            for (int e = 0; e < 2; e++)
            {
                if (bilekN[e] == 0) continue;
                bilek[e] /= bilekN[e];
                yon[e] = (orta[e] / ortaN[e] - bilek[e]).Normalized();
            }
            int ucgen = idx.Length / 3;
            Vector3 Orta(int t) => (verts[idx[t * 3]] + verts[idx[t * 3 + 1]] + verts[idx[t * 3 + 2]]) / 3f;
            var ten = new bool[ucgen];
            var elde = new bool[ucgen];           // üç köşesi de elde ve uzaklık sınırının içinde
            var ciplak = new bool[2];
            for (int t = 0; t < ucgen; t++)
            {
                int a = idx[t * 3], b = idx[t * 3 + 1], c = idx[t * 3 + 2], e = side[a];
                if (!kol[a] || !kol[b] || !kol[c] || bilekN[e] == 0 || Orta(t).DistanceTo(bilek[e]) >= limit) continue;
                elde[t] = hand[a] && hand[b] && hand[c];
                ten[t] = Ten(img, (uv[a] + uv[b] + uv[c]) / 3f);
                if (elde[t] && ten[t]) ciplak[e] = true;
            }
            if (!ciplak[0] && !ciplak[1]) continue;
            // Çıplak elin içinde tek tük kalan koyu ya da fazla kızıl üçgenler (avuç, parmak arası) de eldivene katılır:
            // komşularının en az ikisi eldivense o da eldivendir.
            var komsu = new Dictionary<(Vector3, Vector3), List<int>>();
            for (int t = 0; t < ucgen; t++)
            {
                if (!elde[t]) continue;
                for (int k = 0; k < 3; k++)
                {
                    var kn = Kenar(verts[idx[t * 3 + k]], verts[idx[t * 3 + (k + 1) % 3]]);
                    if (!komsu.TryGetValue(kn, out var l)) komsu[kn] = l = new List<int>(2);
                    l.Add(t);
                }
            }
            for (int tur = 0; tur < 4; tur++)
                for (int t = 0; t < ucgen; t++)
                {
                    if (!elde[t] || ten[t]) continue;
                    int say = 0;
                    for (int k = 0; k < 3; k++)
                        foreach (int o in komsu[Kenar(verts[idx[t * 3 + k]], verts[idx[t * 3 + (k + 1) % 3]])])
                            if (o != t && ten[o]) { say++; break; }
                    ten[t] = say >= 2;
                }
            // Eldivenin ağzı bileğin biraz gerisinden geçen düz bir halkadır: ağza denk gelen üçgen ortasından bölünür.
            var keep = new List<int>(idx.Length);
            var bare = new List<int>();
            var yeni = new List<(int a, int b, float t)>();
            var kesim = new Dictionary<(int, int), int>();
            float F(int v) { float f = (verts[v] - bilek[side[v]]).Dot(yon[side[v]]) + boy * 0.014f; return f == 0 ? 1e-6f : f; }
            int Bol(int a, int b)
            {
                if (a > b) (a, b) = (b, a);
                if (kesim.TryGetValue((a, b), out int k)) return k;
                yeni.Add((a, b, F(a) / (F(a) - F(b))));
                return kesim[(a, b)] = verts.Length + yeni.Count - 1;
            }
            for (int t = 0; t < ucgen; t++)
            {
                int a = idx[t * 3], b = idx[t * 3 + 1], c = idx[t * 3 + 2];
                int ic = !ten[t] || !ciplak[side[a]] ? 0 : (F(a) > 0 ? 1 : 0) + (F(b) > 0 ? 1 : 0) + (F(c) > 0 ? 1 : 0);
                if (ic == 0 || ic == 3)
                {
                    var list = ic == 3 ? bare : keep;
                    list.Add(a); list.Add(b); list.Add(c);
                    continue;
                }
                while ((F(a) > 0) != (ic == 1) || (F(b) > 0) == (ic == 1) || (F(c) > 0) == (ic == 1)) (a, b, c) = (b, c, a);
                int ab = Bol(a, b), ca = Bol(c, a);
                var tek = ic == 1 ? bare : keep;
                var cift = ic == 1 ? keep : bare;
                tek.Add(a); tek.Add(ab); tek.Add(ca);
                cift.Add(ab); cift.Add(b); cift.Add(c); cift.Add(ab); cift.Add(c); cift.Add(ca);
            }
            if (bare.Count == 0) continue;
            CharacterView.KoseEkle(arr, verts.Length, yeni);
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
            MeshVeri.Koy(res, res.GetSurfaceCount() - 1, arr);
            res.SurfaceSetMaterial(res.GetSurfaceCount() - 1, m);
        }
        for (int s = 0; s < n; s++) Add(arrays[s], keepIdx[s], am.SurfaceGetMaterial(s), s);
        for (int s = 0; s < n; s++) if (bareIdx[s] != null) Add(arrays[s], bareIdx[s], Malzeme, s);
        return res;
    }
}
