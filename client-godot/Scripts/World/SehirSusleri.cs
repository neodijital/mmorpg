// Şehrin seyrek çiçekleri (0.181.0; Yavuz, 23.12.2026: "ara ara serpiştir yeter", renkler sakin, Japon havası olmasın): yeşil
// ağaçların arasında birbirinden uzak dört pembe ağaç, Agora'nın kuzey girişinin iki yanında kısa flama ipi, birkaç
// taş çiçek saksısı. Havadaki tek tük yaprak ve ışık "1_sehir" paletinden (Stil/bolge_paletleri.json).
// Güney kapısının (ana giriş) önünde karşılıklı şaha kalkmış iki dev at heykeli durur (0.182.0).
// Yerleri Harita/<ad>_sus.json'da. Yalnız görüntü (heykellerin kaidesi dışında çarpışma yok).
//
// Çizim yükü: her çeşit tek MultiMesh (direk ve ipler tek örgü); ağaç, saksı ve direkler gölge atar.

using System.Collections.Generic;
using Godot;
using GArray = Godot.Collections.Array;

public static class SehirSusleri
{
    const string Klasor = "res://Doga/Sehir/";
    const float DirekBoy = 5.4f, IpUcu = 5.15f, FlamaArasi = 0.9f;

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

        SehirAgaclari.Kur(parent, agaclar, L("cicekli"), L("agac"));

        var kok = new Node3D { Name = "SehirSusleri" };
        parent.AddChild(kok);
        var yerler = new List<Transform3D>();
        foreach (var v in L("saksi")) { var e = v.AsGodotArray(); yerler.Add(Yer(F(e[0]), F(e[1]), F(e[3]), F(e[2]))); }
        Model(kok, "cicek_saksi", yerler, 130f, golge: true);
        SaksiCicekleri(kok, yerler);
        FlamaIpleri(kok, L("direk"), L("ip"));
        Yapilar(kok, L("yapi"));
        Esyalar(kok, L("esya"));
        Kuslar.Kur(kok, L("guvercin"));
        foreach (var v in L("heykel")) { var e = v.AsGodotArray(); DevAt(kok, F(e[0]), F(e[1]), F(e[2]) > 0); }
    }

    /// Güney mahallesinin yapıları (Doga/Sehir/Yapi): [model, x, z, yön, en]. Yürünmez yerleri haritalar.yaml → engeller.
    static void Yapilar(Node3D kok, GArray liste)
    {
        foreach (var v in liste)
        {
            var e = v.AsGodotArray();
            var (mesh, duz) = CityBuildings.Ham(e[0].AsString());
            if (mesh == null) continue;
            var kutu = duz * mesh.GetAabb();
            float x = F(e[1]), z = F(e[2]), k = F(e[4]) / kutu.Size.X;
            var orta = kutu.GetCenter();
            var b = new Basis(Vector3.Up, Mathf.DegToRad(F(e[3]))).Scaled(Vector3.One * k);
            var mi = Coklu(kok, e[0].AsString(), mesh, new() { new Transform3D(b, new Vector3(x, Terrain.Height(x, z) - 0.05f, z) - b * new Vector3(orta.X, kutu.Position.Y, orta.Z)) * duz }, null, 230f, true);
            mi.LodBias = 0.5f;
            GolgeVekili.Kur(mi);
        }
    }

    /// Hizmet yerlerinin eşyaları (Doga/Bitki/Kit_*): [model, x, z, yön, en büyük boyu]. Aynı model tek MultiMesh.
    /// Doğuş yerinin çizim yükü artmasın diye küçükler yalnız yakından çizilir, gölgeyi yalnız büyükler düşürür.
    static void Esyalar(Node3D kok, GArray liste)
    {
        var turler = new Dictionary<string, (float boy, List<Transform3D> yerler)>();
        var tema = new Nature.Theme { Key = "sehir" };
        foreach (var v in liste)
        {
            var e = v.AsGodotArray();
            string ad = e[0].AsString();
            if (!turler.TryGetValue(ad, out var t)) turler[ad] = t = (F(e[4]), new());
            t.yerler.Add(Yer(F(e[1]), F(e[2]), F(e[3]), F(e[4])));
        }
        foreach (var (ad, (boy, yerler)) in turler)
            if (Nature.Model(ad, tema, null) is { } mesh)
            {
                var mi = Coklu(kok, ad, mesh, yerler, null, boy > 8 ? 230f : boy > 3 ? 60f : 40f, false);
                mi.LodBias = 0.5f;
                if (boy > 5) GolgeVekili.Kur(mi);
            }
            else GD.PushError($"[Şehir] eşya modeli yok: {ad}");
    }

    /// Kale girişindeki 30 m'lik zırhlı at heykeli (tools/meshy/dev_at.py): dev_at doğuya, dev_at_ayna batıya bakar.
    /// Kaidesi yürünmez: server/data/haritalar.yaml → engeller. Uzaktan görünsün diye görüş sınırı yok.
    static void DevAt(Node3D kok, float x, float z, bool ayna)
    {
        string ad = ayna ? "dev_at_ayna" : "dev_at";
        if (!ResourceLoader.Exists(Klasor + ad + ".glb")) { GD.PushError($"[Şehir] heykel modeli yok: {ad}"); return; }
        // Aynadaki eşin dosyasında doku yok: malzemeler ilk modelin aynı adlı parçasından.
        var dokulu = GD.Load<PackedScene>(Klasor + "dev_at.glb").Instantiate<Node3D>();
        var at = GD.Load<PackedScene>(Klasor + ad + ".glb").Instantiate<Node3D>();
        at.Name = ayna ? "DevAtDogu" : "DevAtBati";
        at.Position = new Vector3(x, Terrain.Height(x, z), z);
        foreach (var n in at.FindChildren("*", "MeshInstance3D", true, false))
        {
            var mi = (MeshInstance3D)n;
            var malzeme = (dokulu.FindChild(mi.Name, true, false) as MeshInstance3D)?.Mesh.SurfaceGetMaterial(0);
            mi.Mesh = (Mesh)mi.Mesh.Duplicate();
            mi.Mesh.SurfaceSetMaterial(0, malzeme);
            Stil.UygulaMesh(mi.Mesh, Stil.Tur.Bina);
        }
        dokulu.Free();
        kok.AddChild(at);
    }

    static float F(Variant v) => (float)v.AsDouble();

    static Transform3D Yer(float x, float z, float yon, float olcek) =>
        new(new Basis(Vector3.Up, Mathf.DegToRad(yon)).Scaled(Vector3.One * olcek), new Vector3(x, Terrain.Height(x, z) - 0.03f, z));

    /// Saksıların üstündeki çiçek öbeği (tools/meshy/cicekli_uret.py): yüzey 0 yaprak, 1 çiçek. Renk örnekten.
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
        Color[] r = { new(0.92f, 0.92f, 0.92f), new(0.78f, 0.76f, 0.95f) };   // kırık beyaz, soluk eflatun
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

    static MultiMeshInstance3D Coklu(Node3D kok, string ad, Mesh mesh, List<Transform3D> yerler, List<Color> renkler, float gorus, bool golge)
    {
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = renkler != null, Mesh = mesh, InstanceCount = yerler.Count };
        for (int i = 0; i < yerler.Count; i++)
        {
            mm.SetInstanceTransform(i, yerler[i]);
            if (renkler != null) mm.SetInstanceColor(i, renkler[i].SrgbToLinear());
        }
        var mi = new MultiMeshInstance3D
        {
            Name = ad, Multimesh = mm, VisibilityRangeEnd = gorus,
            CastShadow = golge ? GeometryInstance3D.ShadowCastingSetting.On : GeometryInstance3D.ShadowCastingSetting.Off,
        };
        kok.AddChild(mi);
        return mi;
    }

    // ------------------------------------------------------------ flama ipleri

    static readonly Color[] FlamaRenk = { new(0.62f, 0.58f, 0.49f), new(0.20f, 0.28f, 0.40f), new(0.42f, 0.17f, 0.16f) };   // kalenin renkleri: keten, soluk mavi, bordo

    static void FlamaIpleri(Node3D kok, GArray direkler, GArray ipler)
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
            int adet = Mathf.FloorToInt((boy - 1f) / FlamaArasi);
            for (int i = 0; i <= adet; i++)
            {
                flama.Add(new Transform3D(new Basis(Vector3.Up, yon), Nokta((0.5f + i * (boy - 1f) / adet) / boy)));
                flamaRenk.Add(FlamaRenk[(i + n) % FlamaRenk.Length]);
            }
        }
        var agac = Stil.Cevir(new StandardMaterial3D { AlbedoTexture = GD.Load<Texture2D>("res://Doga/Agac/kabuk.jpg"), AlbedoColor = new Color(0.62f, 0.47f, 0.36f), Roughness = 0.9f }, Stil.Tur.Bina);
        var koyu = Stil.Cevir(new StandardMaterial3D { AlbedoColor = new Color(0.16f, 0.12f, 0.09f), Roughness = 1f }, Stil.Tur.Bina);
        kok.AddChild(new MeshInstance3D { Name = "FlamaDirekleri", Mesh = ahsap.Commit(), MaterialOverride = agac, VisibilityRangeEnd = 120f });
        kok.AddChild(new MeshInstance3D { Name = "FlamaIpleri", Mesh = ip.Commit(), MaterialOverride = koyu, VisibilityRangeEnd = 110f, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        Coklu(kok, "Flamalar", FlamaOrgusu(), flama, flamaRenk, 140f, false);
        GD.Print($"[Şehir] {flama.Count} flama, {direkler.Count} direk");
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

    /// Üçgen kumaş flama (iki yüzlü).
    static ArrayMesh FlamaOrgusu()
    {
        var st = new SurfaceTool();
        st.Begin(Mesh.PrimitiveType.Triangles);
        foreach (var v in new[] { new Vector3(-0.2f, 0, 0), new Vector3(0.2f, 0, 0), new Vector3(0, -0.5f, 0) })
        {
            st.SetColor(Colors.White);
            st.SetNormal(new Vector3(0, 0.35f, 1).Normalized());
            st.AddVertex(v);
        }
        var m = st.Commit();
        m.SurfaceSetMaterial(0, new ShaderMaterial { Shader = GD.Load<Shader>(Klasor + "flama_ipi.gdshader") });
        return m;
    }
}
