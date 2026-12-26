// Nehrin üstündeki taş köprüler (Aurelia'nın vadisi: nehrin batısındaki topraklara geçit).
//
// Yerleri ve yükseklikleri tools/meshy/vadi_yurunur.py'den gelir (res://Harita/<ad>_kopru.json):
//   [{ "ad": "...", "a": [x, y, z], "b": [x, y, z], "genislik": 6, "kemer": 1.2 }, ...]
// Köprünün üstü yükseklik haritasında zaten yürünür ve iki yanı kapalı (sunucu ile aynı .ada dosyası); burada yalnız
// görüntü kurulur. Döşemenin yüksekliği yükseklik haritasından okunur ki karakterin ayağı tam taşın üstüne bassın.
// Köprünün gövdesi Tripo'dan gelen 12 m'lik kemerli parçadır (Kit_Kopru; tools/tripo/kit_kes.py), uç uca dizilir ve her
// parça iki ucundaki yüksekliğe göre eğilir; altına ayak dilimleri (Kit_Kopru_Ayak) nehrin dibine kadar eklenir. Model
// yoksa eski kodla çizilen köprü kurulur: taş döşemeli tabliye, iki yanda korkuluk duvarı, aralıklarla sudan yükselen ayaklar (hepsi dünya
// koordinatında üç düzlemli doku: UV gerekmez).
using System.Collections.Generic;
using Godot;

public static class Bridges
{
    const float Seg = 2f;          // tabliye parçası (m)
    const float DeckThick = 0.9f;  // tabliye kalınlığı
    const float WallH = 1.05f;     // korkuluk yüksekliği (döşemeden)
    const float WallT = 0.45f;     // korkuluk kalınlığı
    const float PierEvery = 13f;   // ayak aralığı
    const float PierDepth = 22f;   // ayak döşemeden bu kadar aşağı iner (nehrin dibi 10-15 m aşağıda)

    const float Parca = 12f, Dilim = 2f, ParcaDip = 6.144f;   // model ölçüleri (m): parça boyu, ayak diliminin boyu, döşemeden parçanın dibine
    public static readonly string[] Modeller = { "Kit_Kopru", "Kit_Kopru_Ayak" };

    public static void Build(Node3D parent, string jsonPath, float offX)
    {
        if (!FileAccess.FileExists(jsonPath)) return;
        var data = Json.ParseString(FileAccess.GetFileAsString(jsonPath)).AsGodotArray();
        if (data.Count == 0) return;
        var stone = Material("castle_wall_varriation.jpg", "castle_wall_varriation_nor.jpg", 0.25f);
        var paving = Material("cobblestone_square.jpg", "cobblestone_square_nor.jpg", 0.4f);
        foreach (var v in data)
        {
            var e = v.AsGodotDictionary();
            var a = Vec(e["a"].AsGodotArray(), offX);
            var b = Vec(e["b"].AsGodotArray(), offX);
            float w = e.ContainsKey("genislik") ? (float)e["genislik"].AsDouble() : 6f;
            var node = Hazir(a, b, w, stone) ?? BuildOne(a, b, w, stone, paving);
            node.Name = "Kopru_" + (e.ContainsKey("ad") ? e["ad"].AsString() : "");
            parent.AddChild(node);
        }
        GD.Print($"[Köprü] {data.Count} köprü");
    }

    static Vector3 Vec(Godot.Collections.Array a, float offX) =>
        new((float)a[0].AsDouble() + offX, (float)a[1].AsDouble(), (float)a[2].AsDouble());

    static Material Material(string albedo, string normal, float scale)
    {
        var m = new StandardMaterial3D
        {
            AlbedoTexture = Nature.Tex(albedo),
            AlbedoColor = new Color(0.92f, 0.9f, 0.86f),
            Roughness = 0.9f,
            Uv1Triplanar = true,
            Uv1WorldTriplanar = true,
            Uv1Scale = new Vector3(scale, scale, scale),
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled, // iki yüz de çizilsin (dörtgenlerin yönü önemsiz)
        };
        var n = Nature.Tex(normal);
        if (n != null) { m.NormalEnabled = true; m.NormalTexture = n; }
        return m;
    }

    /// Tripo parçalarından köprü; model yoksa null.
    static Node3D Hazir(Vector3 a, Vector3 b, float w, Material stone)
    {
        var tema = new Nature.Theme { Key = "kopru" };
        if (Nature.Model(Modeller[0], tema, null) is not { } govde || Nature.Model(Modeller[1], tema, null) is not { } ayak) return null;
        var root = new Node3D();
        var flat = new Vector3(b.X - a.X, 0, b.Z - a.Z);
        float len = flat.Length();
        var dir = flat / len;
        var side = new Vector3(-dir.Z, 0, dir.X);
        int n = Mathf.Max(1, Mathf.RoundToInt(len / Parca));
        Vector3 Nokta(float t) { var p = a + flat * t; return new Vector3(p.X, Terrain.Height(p.X, p.Z) + 0.03f, p.Z); }
        var g = new List<Transform3D>();
        var d = new List<Transform3D>();
        for (int i = 0; i < n; i++)
        {
            Vector3 p0 = Nokta(i / (float)n), p1 = Nokta((i + 1f) / n);
            // Parça yatmaz, kayar (ayaklar dik kalır): x ekseni bir uçtan öbürüne gider. Komşusuna 7 cm biner, arası açılmaz.
            var x = new Transform3D(new Basis((p1 - p0) * (1.012f / Parca), Vector3.Up, side * (w / 6f)), (p0 + p1) / 2);
            g.Add(x);
            for (float y = ParcaDip; y < PierDepth; y += Dilim) d.Add(x.TranslatedLocal(Vector3.Down * y));
        }
        foreach (var (ad, mesh, l) in new[] { ("Govde", govde, g), ("Ayak", ayak, d) })
        {
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = mesh, InstanceCount = l.Count };
            for (int i = 0; i < l.Count; i++) { mm.SetInstanceTransform(i, l[i]); mm.SetInstanceColor(i, new Color(1.45f, 1.42f, 1.36f)); }   // koyu taş gölgede kararmasın
            root.AddChild(new MultiMeshInstance3D { Name = ad, Multimesh = mm, CastShadow = GeometryInstance3D.ShadowCastingSetting.On, VisibilityRangeEnd = 520f });
        }
        // Dört köşede baba taşı: korkulukların kesik ucunu kapatır.
        var kutu = new BoxMesh { Size = new Vector3(1.05f, 4.4f, 1.05f), Material = stone };
        foreach (float t in new[] { 0f, 1f })
            foreach (float s in new[] { -1f, 1f })
                root.AddChild(new MeshInstance3D
                {
                    Mesh = kutu, VisibilityRangeEnd = 260f,
                    Transform = new Transform3D(new Basis(dir, Vector3.Up, side), Nokta(t) + side * (s * (w / 6f) * 2.95f) + Vector3.Up * -0.65f),
                });
        return root;
    }

    static Node3D BuildOne(Vector3 a, Vector3 b, float w, Material stone, Material paving)
    {
        var root = new Node3D();
        var flat = new Vector3(b.X - a.X, 0, b.Z - a.Z);
        float len = flat.Length();
        var dir = flat / len;
        var side = new Vector3(-dir.Z, 0, dir.X); // sola dik
        int n = Mathf.Max(2, Mathf.CeilToInt(len / Seg));
        float hw = w / 2f;

        // Döşeme yüksekliği: köprünün ortasında yükseklik haritası (karakter de buna basar).
        var pts = new Vector3[n + 1];
        for (int i = 0; i <= n; i++)
        {
            var p = a + flat * (i / (float)n);
            pts[i] = new Vector3(p.X, Terrain.Height(p.X, p.Z) + 0.04f, p.Z);
        }

        var deck = new SurfaceTool(); deck.Begin(Mesh.PrimitiveType.Triangles);
        var body = new SurfaceTool(); body.Begin(Mesh.PrimitiveType.Triangles);
        for (int i = 0; i < n; i++)
        {
            Vector3 p0 = pts[i], p1 = pts[i + 1];
            // Tabliyenin üstü (taş döşeme) ve gövdesi (yanlar + alt).
            var tl0 = p0 + side * hw; var tr0 = p0 - side * hw;
            var tl1 = p1 + side * hw; var tr1 = p1 - side * hw;
            Quad(deck, tl0, tl1, tr1, tr0);
            var dn = Vector3.Down * DeckThick;
            Quad(body, tl0 + dn, tl1 + dn, tl1, tl0);      // sol yan
            Quad(body, tr0, tr1, tr1 + dn, tr0 + dn);      // sağ yan
            Quad(body, tr0 + dn, tr1 + dn, tl1 + dn, tl0 + dn); // alt
            // Korkuluklar (iki yanda, tabliyenin kenarında).
            foreach (float s in new[] { 1f, -1f })
            {
                var o0 = p0 + side * s * hw; var o1 = p1 + side * s * hw;
                var i0 = p0 + side * s * (hw - WallT); var i1 = p1 + side * s * (hw - WallT);
                var up = Vector3.Up * WallH;
                if (s > 0)
                {
                    Quad(body, o0, o1, o1 + up, o0 + up);
                    Quad(body, i1, i0, i0 + up, i1 + up);
                    Quad(body, o0 + up, o1 + up, i1 + up, i0 + up);
                }
                else
                {
                    Quad(body, o1, o0, o0 + up, o1 + up);
                    Quad(body, i0, i1, i1 + up, i0 + up);
                    Quad(body, i0 + up, i1 + up, o1 + up, o0 + up);
                }
            }
        }
        // Uçlarda korkuluk ve tabliyenin başı kapalı dursun.
        foreach (var (p, d) in new[] { (pts[0], -dir), (pts[n], dir) })
        {
            var l = p + side * hw; var r = p - side * hw; var dn = Vector3.Down * DeckThick;
            if (d == dir) Quad(body, r, r + dn, l + dn, l); else Quad(body, l, l + dn, r + dn, r);
            foreach (float s in new[] { 1f, -1f })
            {
                var o = p + side * s * hw; var ii = p + side * s * (hw - WallT); var up = Vector3.Up * WallH;
                bool flip = (d == dir) ^ (s < 0);
                if (flip) Quad(body, ii, o, o + up, ii + up); else Quad(body, o, ii, ii + up, o + up);
            }
        }

        // Ayaklar: kıyıdan kıyıya eşit aralıklı, döşemeden aşağı, dibe doğru genişleyen taş ayak.
        int piers = Mathf.Max(1, Mathf.RoundToInt(len / PierEvery) - 1);
        for (int k = 1; k <= piers; k++)
        {
            float t = k / (float)(piers + 1);
            var p = a + flat * t;
            float top = Terrain.Height(p.X, p.Z) - DeckThick + 0.05f;
            Pier(body, new Vector3(p.X, top, p.Z), dir, side, hw + 0.3f, 1.3f, PierDepth);
        }

        body.GenerateNormals();
        deck.GenerateNormals();
        root.AddChild(new MeshInstance3D { Mesh = Commit(deck, paving), CastShadow = GeometryInstance3D.ShadowCastingSetting.On, VisibilityRangeEnd = 520f });
        root.AddChild(new MeshInstance3D { Mesh = Commit(body, stone), CastShadow = GeometryInstance3D.ShadowCastingSetting.On, VisibilityRangeEnd = 520f });
        return root;
    }

    static ArrayMesh Commit(SurfaceTool st, Material m)
    {
        st.SetMaterial(m);
        return st.Commit();
    }

    /// Dörtgen (iki üçgen).
    static void Quad(SurfaceTool st, Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3)
    {
        st.AddVertex(p0); st.AddVertex(p1); st.AddVertex(p2);
        st.AddVertex(p0); st.AddVertex(p2); st.AddVertex(p3);
    }

    /// Ayak: üstte (halfW × halfL), dipte %35 geniş kesik piramit.
    static void Pier(SurfaceTool st, Vector3 top, Vector3 dir, Vector3 side, float halfW, float halfL, float depth)
    {
        var bot = top + Vector3.Down * depth;
        Vector3 C(Vector3 c, float sw, float sl, float k) => c + side * (sw * halfW * k) + dir * (sl * halfL * k);
        const float g = 1.35f;
        // Köşeler: (sol/sağ) × (ön/arka)
        var t = new[] { C(top, 1, 1, 1), C(top, -1, 1, 1), C(top, -1, -1, 1), C(top, 1, -1, 1) };
        var b = new[] { C(bot, 1, 1, g), C(bot, -1, 1, g), C(bot, -1, -1, g), C(bot, 1, -1, g) };
        for (int i = 0; i < 4; i++)
        {
            int j = (i + 1) % 4;
            Quad(st, b[i], b[j], t[j], t[i]);
        }
    }
}
