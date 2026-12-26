// Elle yontulan araziler: Kızıl Kanyon (4) ve Kül Dağları (6). Yükseklik, yürünmez yer, yol uzaklığı ve zemin tonu
// Harita/<ad>.ada'da (ADA2, Terrain.cs okur); nehir / lav örgüsü ve elle konan yapılar Harita/<ad>_yontu.json'da. İkisini de
// tools/meshy/arazi_yontu.py, tools/meshy/arazi_tarif.py'deki tariften üretir. Burada:
//   - Tema: bu iki haritanın zemini ve süsleri (Nature.ThemeFor bunu verir),
//   - Zemin: yolları köşe renginden okuyan zeminin ayarları (Doga/zemin.gdshader),
//   - Kur: nehir ya da lav (tek örgü, tek çizim) ve yapılar (kamp, maden, harabe, kapı...).
// Yapıların yürünmez daireleri arazi dosyasındadır; burada çarpışma yok.

using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Godot;

public static class Yontu
{
    public const int Kanyon = 4, Kul = 6;

    static Color C(string hex) => new(hex);

    /// Kendi rengi zaten kara olan modeller Kül Dağları'nın karartmasını (DecorTint) almasın.
    static readonly Color BazaltTonu = new(2.2f, 2.3f, 2.4f);

    static readonly Color CaliTonu = new(1.0f, 1.0f, 0.95f);

    static readonly Nature.Theme KanyonTema = new()
    {
        Key = "kanyon", RefGround = C("#8a4a2a"),
        TexA = "red_sand.jpg", TexB = "cracked_red_ground.jpg", TexPath = "rocky_trail.jpg", Saturation = 0.98f, PathBright = 0.95f,
        TexRock = "cliff_side.jpg", TileRock = 12f, RockTint = new Color(0.98f, 0.80f, 0.68f), RockHeight = 200f,
        TileA = 6f, TileB = 7f, BAmount = 0.34f, Tint = new Color(0.92f, 0.78f, 0.68f), PathWidth = 6f,
        Ortu = C("#cf9a68"), OrtuGuc = 0.7f,
        Hucre = 132f, Count = 900, Groves = 34, GroveRadius = 18f, GroveShare = 0.6f,
        EdgeDecors = new[] { new Nature.Decor(1f, 0.4f, 0.9f, "Kit_Kumtasi") { Small = true, Edge = true, Rock = true } },
        EdgeEvery = 7f,
        Decors = new[]
        {
            new Nature.Decor(2.4f, 1.2f, 4.2f, "Kit_Kumtasi") { Rock = true },
            new Nature.Decor(0.7f, 5.5f, 8.5f, "Kit_KuruAgac") { Tree = true },
            new Nature.Decor(2.6f, 0.9f, 2.0f, "Kit_ColCali") { Small = true, Ton = CaliTonu },
        },
    };

    /// Kara volkan toprağı, üstünü yosun tutmuş bazalt, kor rengi lav: çölden (kanyondan) ilk bakışta ayrılsın.
    static readonly Nature.Theme KulTema = new()
    {
        Key = "kul", RefGround = C("#3a3a34"),
        TexA = "brown_mud_02.jpg", TexB = "aerial_rocks_02.jpg", TexPath = "rocky_trail.jpg", Saturation = 0.85f, PathBright = 0.80f,
        YolTonu = new Color(0.62f, 0.70f, 0.84f),
        TexRock = "mossy_rock.jpg", TileRock = 10f, RockTint = new Color(0.50f, 0.50f, 0.56f), RockHeight = 200f,
        TileA = 7f, TileB = 6f, BAmount = 0.42f, Tint = new Color(0.62f, 0.65f, 0.72f), PathWidth = 6f, Ortu = C("#66752f"), OrtuGuc = 0.62f,
        Water = 0f, WaterColor = new Color(1.0f, 0.36f, 0.06f), WaterGlow = 1.8f,
        DecorTint = new Color(0.72f, 0.70f, 0.72f),
        Hucre = 132f, Count = 760, Groves = 26, GroveRadius = 22f, GroveShare = 0.75f,
        EdgeDecors = new[] { new Nature.Decor(1f, 0.4f, 0.9f, "Kit_Bazalt") { Small = true, Edge = true, Rock = true, Ton = BazaltTonu } },
        EdgeEvery = 7f,
        Decors = new[]
        {
            new Nature.Decor(1.4f, 1.4f, 5.0f, "Kit_Bazalt") { Rock = true, Ton = BazaltTonu },
            new Nature.Decor(1.4f, 1.2f, 3.6f, "Kit_TasYosun") { Rock = true },
            new Nature.Decor(1.6f, 7.0f, 12.0f, "Kit_YanikAgac") { Tree = true, Ton = BazaltTonu },
        },
    };

    public static Nature.Theme Tema(int mapId) => mapId == Kul ? KulTema : KanyonTema;

    /// Zemin malzemesinin bu haritalara özgü ayarları.
    public static void Zemin(ShaderMaterial m, int mapId)
    {
        m.SetShaderParameter("yol_kose", 1f);
        m.SetShaderParameter("ton_guc", mapId == Kul ? 0.8f : 0.85f);
        m.SetShaderParameter("ton_renk", mapId == Kul ? C("#232327") : C("#6f7a36"));
        if (mapId == Kanyon) m.SetShaderParameter("katman_guc", 1f);
    }

    // ---------------------------------------------------------------- dosya

    sealed class Yapi
    {
        public string Model;
        public float X, Z, Yon, Boy, Gom, Kat, Egim, Alev, Gor;
        public string Grup;
        public bool Golge, Tonsuz;
        public Vector3 Olcu = Vector3.One;
    }

    static string Yol(TerrainMap t) => "res://Harita/" + Path.GetFileNameWithoutExtension(t.Def.Heightmap) + "_yontu.json";

    static float F(JsonElement e, string ad, float yoksa) => e.TryGetProperty(ad, out var v) ? v.GetSingle() : yoksa;

    static JsonDocument Oku(string yol)
    {
        var b = Godot.FileAccess.GetFileAsBytes(yol);
        return b == null || b.Length == 0 ? null : JsonDocument.Parse(b);
    }

    static List<Yapi> Yapilar(JsonElement kok)
    {
        var l = new List<Yapi>();
        foreach (var e in kok.GetProperty("yapilar").EnumerateArray())
        {
            var y = new Yapi
            {
                Model = e.GetProperty("model").GetString(), X = F(e, "x", 0), Z = F(e, "z", 0), Yon = F(e, "yon", 0), Boy = F(e, "boy", 1),
                Gom = F(e, "gom", 0.04f), Kat = F(e, "kat", 0), Egim = F(e, "egim", 0), Alev = F(e, "alev", 0), Gor = F(e, "gor", 0),
                Grup = e.TryGetProperty("grup", out var g) ? g.GetString() : "",
                Tonsuz = e.TryGetProperty("tonsuz", out var ts) && ts.GetBoolean(),
            };
            if (e.TryGetProperty("olcu", out var o)) y.Olcu = new Vector3(o[0].GetSingle(), o[1].GetSingle(), o[2].GetSingle());
            y.Golge = y.Boy * y.Olcu.Y >= 2.5f;
            l.Add(y);
        }
        return l;
    }

    /// Yükleme ekranı bunları arka planda okur (HaritaYukleyici.cs).
    public static IEnumerable<string> Dosyalar(string yukseklikHaritasi)
    {
        using var d = Oku("res://Harita/" + Path.GetFileNameWithoutExtension(yukseklikHaritasi) + "_yontu.json");
        if (d == null) yield break;
        var gorulen = new HashSet<string>();
        foreach (var y in Yapilar(d.RootElement))
            if (y.Model != "" && gorulen.Add(y.Model)) yield return Nature.ModelDir + y.Model + ".obj";
    }

    // ---------------------------------------------------------------- kurulum

    /// Yapıların süs tutulmayacak çevresi (dünya x, z).
    public static List<(Vector2 c, float r)> Alanlar(TerrainMap t)
    {
        var l = new List<(Vector2, float)>();
        using var d = Oku(Yol(t));
        if (d == null) return l;
        foreach (var y in Yapilar(d.RootElement)) l.Add((new Vector2(t.OffX + y.X, y.Z), y.Boy * 0.5f + 1.5f));
        return l;
    }

    public static void Kur(Node3D parent, int mapId, Nature.Theme th, TerrainMap t)
    {
        using var d = Oku(Yol(t));
        if (d == null) { GD.PrintErr($"[Yontu] {Yol(t)} yok"); return; }
        Sivi(parent, d.RootElement.GetProperty("sivi"), t);
        var kok = new Node3D { Name = "Yapilar" };
        parent.AddChild(kok);
        var gruplar = new Dictionary<(string model, string grup, bool golge, float gor), List<(Transform3D x, Color c)>>();
        var alevler = new List<(Transform3D x, float gor)>();
        int nesne = 0;
        foreach (var y in Yapilar(d.RootElement))
        {
            // Tabanın en alçak noktasına otur: yamaçta havada kalmasın.
            float yy = t.SurfaceLocal(y.X, y.Z), r = Mathf.Min(y.Boy * 0.3f, 4f);
            for (int k = 0; k < 6; k++)
                yy = Mathf.Min(yy, t.SurfaceLocal(y.X + Mathf.Cos(k * Mathf.Tau / 6f) * r, y.Z + Mathf.Sin(k * Mathf.Tau / 6f) * r));
            var taban = new Vector3(t.OffX + y.X, yy + y.Kat, y.Z);
            float gor = y.Gor > 0f ? y.Gor : Mathf.Clamp(y.Boy * 28f, 90f, 420f);
            if (y.Alev > 0f) alevler.Add((new Transform3D(Basis.Identity.Scaled(Vector3.One * y.Alev), taban + Vector3.Up * y.Boy * (y.Model == "" ? 0f : 0.35f)), Mathf.Max(gor, 140f)));
            if (y.Model == "") continue;
            var b = new Basis(Vector3.Up, Mathf.DegToRad(y.Yon));
            if (y.Egim != 0f) b *= new Basis(Vector3.Right, Mathf.DegToRad(y.Egim));
            b *= Basis.FromScale(y.Olcu * y.Boy);
            var key = (y.Model, y.Grup, y.Golge, gor);
            if (!gruplar.TryGetValue(key, out var l)) gruplar[key] = l = new();
            float v = 0.92f + 0.16f * Mathf.PosMod(y.X * 7.31f + y.Z * 3.17f, 1f);
            l.Add((new Transform3D(b, taban - Vector3.Up * y.Boy * y.Olcu.Y * y.Gom), (y.Tonsuz ? Colors.White : th.DecorTint) * new Color(v, v, v)));
            nesne++;
        }
        foreach (var ((model, grup, golge, gor), l) in gruplar)
        {
            var mesh = Nature.Model(model, th, null);
            if (mesh == null) { GD.PrintErr($"[Yontu] model yok: {model}"); continue; }
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, UseColors = true, Mesh = mesh, InstanceCount = l.Count };
            for (int i = 0; i < l.Count; i++) { mm.SetInstanceTransform(i, l[i].x); mm.SetInstanceColor(i, l[i].c); }
            var mmi = new MultiMeshInstance3D { Name = $"{model}_{grup}", Multimesh = mm, VisibilityRangeEndMargin = 10f };
            GraphicsQuality.KumeKaydet(mmi, gor, golge);
            if (golge) KameraEngel.Izle(mmi);
            kok.AddChild(mmi);
        }
        foreach (var (x, gor) in alevler)
        {
            var mi = new MeshInstance3D { Name = "Alev", Mesh = JungleDekor.Alev(), Transform = x, VisibilityRangeEndMargin = 10f };
            GraphicsQuality.KumeKaydet(mi, gor, true);
            mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            kok.AddChild(mi);
        }
        // Gece ateşler çevresini aydınlatır (YapayIsik.cs).
        foreach (var (x, _) in alevler) YapayIsik.Fener(parent, x.Origin + Vector3.Up * 0.7f, 1.6f);
        YapayIsik.Haleler(parent, "AtesHale", alevler.ConvertAll(a => a.x.Origin + Vector3.Up * 0.5f), 1.5f);
        GD.Print($"[Yontu] {parent.Name}: {nesne} yapı parçası, {gruplar.Count} MultiMesh, {alevler.Count} alev");
    }

    /// Nehir ya da lav: tek örgü. Köşe rengi: r derinlik / 3 m; uv: ırmak boyunca yol, ortasından uzaklık (m).
    static void Sivi(Node3D parent, JsonElement s, TerrainMap t)
    {
        var kose = s.GetProperty("kose");
        int n = kose.GetArrayLength() / 6;
        if (n == 0) return;
        var v = new Vector3[n];
        var uv = new Vector2[n];
        var renk = new Color[n];
        var nor = new Vector3[n];
        int i = 0;
        var a = new float[6];
        foreach (var e in kose.EnumerateArray())
        {
            a[i % 6] = e.GetSingle();
            if (++i % 6 != 0) continue;
            int k = i / 6 - 1;
            v[k] = new Vector3(t.OffX + a[0], a[1], a[2]);
            // Derinlik görünen (4 m'lik) zeminden: köpük ve sığlık çizilen kıyıya otursun.
            renk[k] = new Color(Mathf.Clamp((a[1] - t.SurfaceLocal(a[0], a[2])) / 3f, 0f, 1f), 0f, 0f);
            uv[k] = new Vector2(a[4], a[5]);
            nor[k] = Vector3.Up;
        }
        var iz = s.GetProperty("idx");
        var idx = new int[iz.GetArrayLength()];
        i = 0;
        foreach (var e in iz.EnumerateArray()) idx[i++] = e.GetInt32();
        var arr = new Godot.Collections.Array();
        arr.Resize((int)Mesh.ArrayType.Max);
        arr[(int)Mesh.ArrayType.Vertex] = v;
        arr[(int)Mesh.ArrayType.Normal] = nor;
        arr[(int)Mesh.ArrayType.Color] = renk;
        arr[(int)Mesh.ArrayType.TexUV] = uv;
        arr[(int)Mesh.ArrayType.Index] = idx;
        var mesh = new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr);
        bool lav = s.GetProperty("tur").GetString() == "lav";
        var m = new ShaderMaterial { Shader = lav ? ZeminSade.Yukle("res://Doga/lav.gdshader") : GD.Load<Shader>("res://Doga/su.gdshader") };
        if (!lav) m.SetShaderParameter("noise_tex", Nature.Noise());
        mesh.SurfaceSetMaterial(0, m);
        parent.AddChild(new MeshInstance3D { Name = lav ? "Lav" : "Nehir", Mesh = mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off });
        GD.Print($"[Yontu] {parent.Name}: {(lav ? "lav" : "nehir")} {idx.Length / 3} üçgen");
    }
}
