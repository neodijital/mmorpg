// Şehrin şenlikli havası (0.179.0; Yavuz, 23.12.2026: çiçekli ve canlı meydan): çiçek açmış ağaçlar ve dibine dökülen taç
// yaprakları, pazar meydanının (Agora) çevresinde direkler arasına asılmış kumaş fener ve flamalar, girişlerde güllü kemer,
// taş çiçek saksıları. Havadaki taç yaprakları ve ışık "1_sehir" paletinden (Stil/bolge_paletleri.json).
// Yerleri Harita/<ad>_sus.json'da. Yalnız görüntü: çarpışma yok, sunucu ve oyun kuralı değişmez.
//
// Çizim yükü: her çeşit tek MultiMesh (direk ve ipler tek örgü). Yalnız ağaç, kemer ve direkler gölge atar. Gerçek ışık
// (OmniLight3D) YOK: Mobile çizicide şehir döşemesini karartıyor; fenerler kendi rengiyle ışır (Doga/Sehir/fener_ipi.gdshader).

using System.Collections.Generic;
using Godot;
using GArray = Godot.Collections.Array;

public static class SehirSusleri
{
    const string Klasor = "res://Doga/Sehir/";
    const float DirekBoy = 5.4f, IpUcu = 5.15f, FenerArasi = 1.55f;

    static int _harita;
    static Vector3 _sinir;   // x, z, yarıçap

    /// Şehrin surlarının içi mi (palet seçimi, StilOrtam.Anahtar).
    public static bool Icinde(int harita, float x, float z) =>
        _harita == harita && new Vector2(x - _sinir.X, z - _sinir.Y).LengthSquared() < _sinir.Z * _sinir.Z;

    public static void Kur(Node3D parent, string ad)
    {
        string yol = "res://Harita/" + ad + "_sus.json", agaclar = "res://Harita/" + ad + "_agac.json";
        _harita = 0;
        if (!FileAccess.FileExists(yol)) { SehirAgaclari.Kur(parent, agaclar); return; }
        var d = Json.ParseString(FileAccess.GetFileAsString(yol)).AsGodotDictionary();
        GArray L(string k) => d.TryGetValue(k, out var v) ? v.AsGodotArray() : new GArray();
        var s = L("sinir");
        if (s.Count == 3)
        {
            _sinir = new Vector3(F(s[0]), F(s[1]), F(s[2]));
            _harita = GameDB.MapAt(_sinir.X, _sinir.Y)?.Id ?? 0;
        }

        var ek = new GArray();
        var yapraklar = new List<Transform3D>();
        foreach (var v in L("agac"))
        {
            var e = v.AsGodotArray();
            float x = F(e[0]), z = F(e[1]), o = F(e[3]), y = Terrain.Height(x, z);
            ek.Add(new GArray { x, y - 0.06f, z, e[2], o, e[4] });
            float r = (e[2].AsString() == "kiraz_a" ? 11f : 8f) * o;
            yapraklar.Add(new Transform3D(new Basis(Vector3.Up, x * 1.7f).Scaled(new Vector3(r, 1, r)), new Vector3(x, y + 0.07f, z)));
        }
        SehirAgaclari.Kur(parent, agaclar, ek, L("cicekli"));

        var kok = new Node3D { Name = "SehirSusleri" };
        parent.AddChild(kok);
        YerYapraklari(kok, yapraklar);
        var yerler = new List<Transform3D>();
        foreach (var v in L("saksi")) { var e = v.AsGodotArray(); yerler.Add(Yer(F(e[0]), F(e[1]), F(e[3]), F(e[2]))); }
        Model(kok, "cicek_saksi", yerler, 130f, golge: false);
        SaksiCicekleri(kok, yerler);
        // Kemerler ayrı ayrı: uzaktaki kendi sade hâline (LOD) düşebilsin, görünmeyen çizilmesin.
        foreach (var v in L("kemer")) { var e = v.AsGodotArray(); Model(kok, "cicek_kemer", new() { Yer(F(e[0]), F(e[1]), F(e[2]), 1f) }, 300f, golge: true); }
        FenerIpleri(kok, L("direk"), L("ip"));
    }

    static float F(Variant v) => (float)v.AsDouble();

    static Transform3D Yer(float x, float z, float yon, float olcek) =>
        new(new Basis(Vector3.Up, Mathf.DegToRad(yon)).Scaled(Vector3.One * olcek), new Vector3(x, Terrain.Height(x, z) - 0.03f, z));

    /// Ağaçların dibine dökülmüş yapraklar: yere serili tek dörtgenler.
    static void YerYapraklari(Node3D kok, List<Transform3D> yerler)
    {
        if (yerler.Count == 0) return;
        var mat = new ShaderMaterial { Shader = GD.Load<Shader>("res://Doga/Agac/tac_yaprak.gdshader") };
        mat.SetShaderParameter("albedo_tex", GD.Load<Texture2D>("res://Doga/Agac/tac_yaprak.png"));
        Coklu(kok, "YerYapraklari", new PlaneMesh { Size = Vector2.One, Material = mat }, yerler, null, 90f, false);
    }

    /// Saksıların üstündeki çiçek öbeği (tools/meshy/kiraz_uret.py): yüzey 0 yaprak, 1 çiçek. Örneğin rengi pembe, mor ya da mercan.
    static void SaksiCicekleri(Node3D kok, List<Transform3D> yerler)
    {
        const string yol = "res://Doga/Agac/saksi_cicek.glb";
        if (yerler.Count == 0 || !ResourceLoader.Exists(yol)) return;
        var tmp = GD.Load<PackedScene>(yol).Instantiate<Node3D>();
        var mi = tmp as MeshInstance3D ?? tmp.FindChildren("*", "MeshInstance3D", true, false)[0] as MeshInstance3D;
        var mesh = (Mesh)mi!.Mesh.Duplicate();
        tmp.Free();
        for (int s = 0; s < 2; s++)
        {
            var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://Doga/Agac/agac_yaprak.gdshader") };
            m.SetShaderParameter("albedo_tex", GD.Load<Texture2D>("res://Doga/Agac/" + (s == 0 ? "yaprak.png" : "cicek.png")));
            m.SetShaderParameter("boy", 1.6f);
            m.SetShaderParameter("ruzgar", 0.3f);
            mesh.SurfaceSetMaterial(s, m);
        }
        var renkler = new List<Color>();
        Color[] r = { new(1f, 0.90f, 0.93f), new(0.86f, 0.80f, 1f), new(1f, 0.86f, 0.74f) };
        for (int i = 0; i < yerler.Count; i++) renkler.Add(r[i % r.Length]);
        Coklu(kok, "SaksiCicekleri", mesh, yerler, renkler, 130f, false);
    }

    static void Model(Node3D kok, string ad, List<Transform3D> yerler, float gorus, bool golge)
    {
        if (yerler.Count == 0) return;
        if (!ResourceLoader.Exists(Klasor + ad + ".glb")) { GD.PushError($"[Şehir] süs modeli yok: {ad}"); return; }
        var tmp = GD.Load<PackedScene>(Klasor + ad + ".glb").Instantiate<Node3D>();
        var mi = tmp as MeshInstance3D ?? tmp.FindChildren("*", "MeshInstance3D", true, false)[0] as MeshInstance3D;
        var mesh = (Mesh)mi!.Mesh.Duplicate();
        tmp.Free();
        Stil.UygulaMesh(mesh, Stil.Tur.Bina);
        Coklu(kok, ad, mesh, yerler, null, gorus, golge);
    }

    static void Coklu(Node3D kok, string ad, Mesh mesh, List<Transform3D> yerler, List<Color> renkler, float gorus, bool golge)
    {
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = renkler != null, Mesh = mesh, InstanceCount = yerler.Count };
        for (int i = 0; i < yerler.Count; i++)
        {
            mm.SetInstanceTransform(i, yerler[i]);
            if (renkler != null) mm.SetInstanceColor(i, renkler[i].SrgbToLinear());
        }
        kok.AddChild(new MultiMeshInstance3D
        {
            Name = ad, Multimesh = mm, VisibilityRangeEnd = gorus,
            CastShadow = golge ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    // ------------------------------------------------------------ fener ipleri

    static readonly Color[] FenerRenk = { new(0.86f, 0.22f, 0.16f), new(0.93f, 0.60f, 0.20f), new(0.88f, 0.38f, 0.42f), new(0.90f, 0.77f, 0.55f) };
    static readonly Color[] FlamaRenk = { new(0.70f, 0.13f, 0.14f), new(0.90f, 0.84f, 0.70f), new(0.16f, 0.33f, 0.56f), new(0.88f, 0.60f, 0.18f) };

    static void FenerIpleri(Node3D kok, GArray direkler, GArray ipler)
    {
        if (direkler.Count == 0) return;
        var uclar = new List<Vector3>();
        var ahsap = new SurfaceTool();
        ahsap.Begin(Mesh.PrimitiveType.Triangles);
        foreach (var v in direkler)
        {
            var e = v.AsGodotArray();
            float x = F(e[0]), z = F(e[1]), y = Terrain.Height(x, z);
            var dip = new Vector3(x, y - 0.1f, z);
            Boru(ahsap, dip, dip + Vector3.Up * 0.7f, 0.17f, 0.14f, 8);                       // kalın ayak
            Boru(ahsap, dip + Vector3.Up * 0.7f, dip + Vector3.Up * DirekBoy, 0.10f, 0.075f, 8);
            Boru(ahsap, dip + Vector3.Up * DirekBoy, dip + Vector3.Up * (DirekBoy + 0.22f), 0.13f, 0.0f, 8);   // tepe
            uclar.Add(new Vector3(x, y + IpUcu, z));
        }
        var ip = new SurfaceTool();
        ip.Begin(Mesh.PrimitiveType.Triangles);
        var fener = new List<Transform3D>(); var fenerRenk = new List<Color>();
        var flama = new List<Transform3D>(); var flamaRenk = new List<Color>();
        for (int n = 0; n < ipler.Count; n++)
        {
            var e = ipler[n].AsGodotArray();
            Vector3 a = uclar[e[0].AsInt32()], b = uclar[e[1].AsInt32()];
            float sark = F(e[2]), boy = a.DistanceTo(b);
            Vector3 Nokta(float t) => a.Lerp(b, t) + Vector3.Down * sark * 4f * t * (1f - t);
            const int Parca = 10;
            for (int i = 0; i < Parca; i++) Boru(ip, Nokta(i / (float)Parca), Nokta((i + 1f) / Parca), 0.014f, 0.014f, 3);
            float yon = Mathf.Atan2(-(b.Z - a.Z), b.X - a.X);
            int adet = Mathf.FloorToInt((boy - 1f) / (FenerArasi / 2f));
            for (int i = 0; i <= adet; i++)
            {
                float t = (0.5f + i * (boy - 1f) / adet) / boy;
                // Bir fener, bir flama.
                if (i % 2 == 0)
                {
                    float o = 0.9f + 0.25f * Mathf.PosMod(i * 0.37f + n * 0.21f, 1f);
                    fener.Add(new Transform3D(new Basis(Vector3.Up, i * 1.3f).Scaled(Vector3.One * o), Nokta(t)));
                    fenerRenk.Add(FenerRenk[(i / 2 + n) % FenerRenk.Length]);
                }
                else
                {
                    flama.Add(new Transform3D(new Basis(Vector3.Up, yon), Nokta(t)));
                    flamaRenk.Add(FlamaRenk[(i / 2 + n) % FlamaRenk.Length]);
                }
            }
        }
        var agac = Stil.Cevir(new StandardMaterial3D { AlbedoTexture = GD.Load<Texture2D>("res://Doga/Agac/kabuk.jpg"), AlbedoColor = new Color(0.62f, 0.47f, 0.36f), Roughness = 0.9f }, Stil.Tur.Bina);
        var koyu = Stil.Cevir(new StandardMaterial3D { AlbedoColor = new Color(0.16f, 0.12f, 0.09f), Roughness = 1f }, Stil.Tur.Bina);
        kok.AddChild(new MeshInstance3D { Name = "FenerDirekleri", Mesh = ahsap.Commit(), MaterialOverride = agac, VisibilityRangeEnd = 260f });
        kok.AddChild(new MeshInstance3D { Name = "FenerIpleri", Mesh = ip.Commit(), MaterialOverride = koyu, VisibilityRangeEnd = 110f, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        Coklu(kok, "KumasFenerler", FenerOrgusu(), fener, fenerRenk, 220f, false);
        Coklu(kok, "Flamalar", FlamaOrgusu(), flama, flamaRenk, 140f, false);
        GD.Print($"[Şehir] {fener.Count} fener, {flama.Count} flama, {direkler.Count} direk");
    }

    static void Boru(SurfaceTool st, Vector3 a, Vector3 b, float ra, float rb, int kenar)
    {
        var t = (b - a).Normalized();
        var u = t.Cross(Mathf.Abs(t.Y) < 0.8f ? Vector3.Up : Vector3.Right).Normalized();
        var w = t.Cross(u);
        float boy = a.DistanceTo(b);
        void Kose(int j, bool ust)
        {
            float f = Mathf.Tau * j / kenar;
            var n = u * Mathf.Cos(f) + w * Mathf.Sin(f);
            st.SetNormal(n);
            st.SetUV(new Vector2((float)j / kenar, ust ? boy * 0.7f : 0f));
            st.AddVertex(ust ? b + n * rb : a + n * ra);
        }
        for (int j = 0; j < kenar; j++)
        {
            Kose(j, false); Kose(j, true); Kose(j + 1, false);
            Kose(j + 1, false); Kose(j, true); Kose(j + 1, true);
        }
    }

    static ShaderMaterial Kumas(float isik)
    {
        var m = new ShaderMaterial { Shader = GD.Load<Shader>(Klasor + "fener_ipi.gdshader") };
        m.SetShaderParameter("isik", isik);
        return m;
    }

    /// Kumaş fener: ipe asılı kısa bağ, demir başlık, basık yuvarlak gövde, altında püskül. ~130 üçgen.
    static ArrayMesh FenerOrgusu()
    {
        // (yarıçap, yükseklik, kumaş mı); aynı yükseklikte iki satır: renk keskin değişsin.
        (float r, float y, float k)[] p =
        {
            (0.012f, 0f, 0), (0.10f, -0.13f, 0), (0.10f, -0.17f, 0), (0.10f, -0.17f, 1), (0.21f, -0.26f, 1),
            (0.24f, -0.38f, 1), (0.19f, -0.47f, 1), (0.10f, -0.53f, 1), (0.10f, -0.53f, 0), (0.09f, -0.57f, 0), (0.02f, -0.575f, 1), (0.035f, -0.80f, 1),
        };
        const int Kenar = 8;
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        void Kose(int i, int j)
        {
            float f = Mathf.Tau * j / Kenar;
            var (r, y, k) = p[i];
            int o = Mathf.Max(i - 1, 0), s = Mathf.Min(i + 1, p.Length - 1);
            var egim = new Vector2(p[o].y - p[s].y, p[s].r - p[o].r).Normalized();
            st.SetColor(Colors.White);
            st.SetUV2(new Vector2(k, 0));
            st.SetUV(new Vector2((float)j / Kenar, Mathf.Clamp((-y - 0.17f) / 0.36f, 0f, 1f)));
            st.SetNormal(new Vector3(Mathf.Cos(f) * egim.X, egim.Y, Mathf.Sin(f) * egim.X).Normalized());
            st.AddVertex(new Vector3(Mathf.Cos(f) * r, y, Mathf.Sin(f) * r));
        }
        for (int i = 0; i < p.Length - 1; i++)
        {
            if (Mathf.IsEqualApprox(p[i].y, p[i + 1].y)) continue;
            for (int j = 0; j < Kenar; j++)
            {
                Kose(i, j); Kose(i, j + 1); Kose(i + 1, j);
                Kose(i + 1, j); Kose(i, j + 1); Kose(i + 1, j + 1);
            }
        }
        var m = st.Commit();
        m.SurfaceSetMaterial(0, Kumas(0.55f));
        return m;
    }

    /// Üçgen kumaş flama (iki yüzlü).
    static ArrayMesh FlamaOrgusu()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        foreach (var v in new[] { new Vector3(-0.2f, 0, 0), new Vector3(0.2f, 0, 0), new Vector3(0, -0.5f, 0) })
        {
            st.SetColor(Colors.White);
            st.SetUV2(Vector2.Right);
            st.SetUV(new Vector2(0.5f, 0));
            st.SetNormal(new Vector3(0, 0.35f, 1).Normalized());
            st.AddVertex(v);
        }
        var m = st.Commit();
        m.SurfaceSetMaterial(0, Kumas(0f));
        return m;
    }
}
