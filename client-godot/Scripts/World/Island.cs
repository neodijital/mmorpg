// Hazır modelli harita: Meshy'de yapılmış harita (Aurelia'nın vadisi, res://Harita/vadi.glb) ve hazır kalesi (vadi_kale.glb).
//
// Sunucu haritanın arazisini bir yükseklik haritası dosyasıyla tarif eder (haritalar.yaml → arazi.yukseklik_haritasi);
// aynı dosya res://Harita/ altında durur ve karakterlerin ayağı, yürünemez yerler ve mini harita ondan gelir
// (Terrain.cs). Burada yalnız görüntü kurulur:
//   - adanın modeli (tools/meshy/ada_kur.py: 128 m'lik parçalar, uzaktakiler çizilmez, gölge atmaz).
//     Meshy'nin dokusu tek parça ve yakından bulanık; o yalnız "harita" olur, yakındaki ayrıntı gerçek çimen, toprak,
//     kaya, kar dokularından gelir (Doga/ada.gdshader). Modelin köşe normalleri yumuşatılır (üçgen üçgen köşeli görünmesin).
//   - şehrin surlarının içi taş döşeme: halka halka meydan, caddeler, sur dibinde çimen (Doga/sehir.gdshader),
//   - adanın altında bulut denizi (boşluğa bakınca gri gökyüzü değil bulutlar görünsün).
using System.Collections.Generic;
using System.Linq;
using Godot;

public static class Island
{
    public static void Build(Node3D parent, TerrainMap terrain, Material groundMat, Vector2? city, float castleHalf, float plazaR, float avenueW)
    {
        var baseName = System.IO.Path.GetFileNameWithoutExtension(terrain.HeightmapName);
        var path = "res://Harita/" + baseName + ".glb";
        if (ResourceLoader.Exists(path))
        {
            var model = ResourceLoader.Load<PackedScene>(path).Instantiate<Node3D>();
            model.Name = "Ada";
            model.Position = new Vector3(terrain.OffX, 0, 0);
            parent.AddChild(model);
            var meshes = new List<MeshInstance3D>();
            Collect(model, meshes);
            SmoothNormals(meshes);
            Material mat = null;
            foreach (var mi in meshes)
            {
                mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
                mi.VisibilityRangeEnd = 620f;
                mi.VisibilityRangeEndMargin = 30f;
                mat ??= IslandMaterial(mi, baseName);
                if (mat != null) mi.MaterialOverride = mat;
            }
        }
        else GD.PrintErr($"[Ada] {path} yok");

        // Hazır kale (tools/meshy/kale_kur.py → <ad>_kale.glb): surlar, şehrin kendi döşemesi, anıt ve şehir yapıları
        // modelde. Yürünemez yerleri yükseklik haritası zaten taşır; burada yalnız görüntü ve fenerler.
        HasCitadel = BuildCitadel(parent, baseName);
        // Nehrin üstündeki köprüler (tools/meshy/vadi_yurunur.py → <ad>_kopru.json).
        Bridges.Build(parent, "res://Harita/" + baseName + "_kopru.json", terrain.OffX);

        // Şehrin içi: sur hizasına kadar düz taş döşeme (ada model zaten bu dairede düzleştirildi, yükseklik 0).
        if (city.HasValue && !HasCitadel)
        {
            float half = castleHalf > 0 ? castleHalf + 1f : 70f;
            parent.AddChild(new MeshInstance3D
            {
                Name = "SehirZemini",
                Mesh = new PlaneMesh { Size = new Vector2(half * 2, half * 2), SubdivideWidth = 15, SubdivideDepth = 15 },   // bulut gölgesi köşe başına
                MaterialOverride = CityMaterial(city.Value, castleHalf > 0 ? castleHalf : 64f, plazaR, avenueW) ?? groundMat,
                Position = new Vector3(city.Value.X, 0.06f, city.Value.Y),
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            });
        }

        // Bulut denizi: adanın çok altında, sisle kaynaşan yumuşak bulutlar.
        var noise = new NoiseTexture2D
        {
            Width = 256, Height = 256, Seamless = true,
            Noise = new FastNoiseLite { Frequency = 0.02f, FractalOctaves = 3 },
            ColorRamp = new Gradient
            {
                Offsets = new[] { 0.3f, 0.75f },
                Colors = new[] { new Color(0.66f, 0.74f, 0.84f), new Color(0.96f, 0.96f, 0.97f) },
            },
        };
        float cx = terrain.OffX + terrain.Size / 2, cz = terrain.Size / 2;
        parent.AddChild(new MeshInstance3D
        {
            Name = "BulutDenizi",
            Mesh = new PlaneMesh { Size = new Vector2(30000, 30000) },
            MaterialOverride = new StandardMaterial3D
            {
                AlbedoTexture = noise,
                ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
                Uv1Scale = new Vector3(45, 45, 1),
                TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps,
            },
            Position = new Vector3(cx, -140f, cz),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
    }

    /// Haritada hazır kale var mı (Island.Build kurduysa). Varsa eski kare surlar, evler ve fener dizisi kurulmaz.
    public static bool HasCitadel;

    const float AnitUzakBas = 55f;   // m, anıtın ortasına (yarıçapı 27 m)

    /// Anıt (80 bin üçgen) uzaktan sade kopyasıyla çizilir (tools/meshy/anit_sade.py). Sade model yakında merdiveni ve
    /// heykelleri bozuyor, o yüzden özgünün yerine geçmez; gölge ve kamera engeli özgün modelde kalır. Dosya yoksa bir şey değişmez.
    static void AnitUzak(MeshInstance3D anit, string path)
    {
        if (!ResourceLoader.Exists(path)) return;
        var kok = ResourceLoader.Load<PackedScene>(path).Instantiate<Node3D>();
        var l = new List<MeshInstance3D>();
        Collect(kok, l);
        if (l.Count == 1)
        {
            // İki eşik aynı: biri kaybolurken öbürü görünür, pay sınırda gidip gelmeyi önler.
            var uzak = new MeshInstance3D
            {
                Name = "AnitUzak", Mesh = l[0].Mesh, CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                VisibilityRangeBegin = AnitUzakBas, VisibilityRangeBeginMargin = 3f,
                VisibilityRangeEnd = anit.VisibilityRangeEnd, VisibilityRangeEndMargin = anit.VisibilityRangeEndMargin,
            };
            for (int s = 0; s < uzak.Mesh.GetSurfaceCount(); s++)
                if (uzak.Mesh.SurfaceGetMaterial(s) is { } m) uzak.SetSurfaceOverrideMaterial(s, DetailMaterial(m));
            anit.AddChild(uzak);
            anit.VisibilityRangeEnd = AnitUzakBas;
            anit.VisibilityRangeEndMargin = 3f;
        }
        kok.Free();
    }

    /// Kale parçalarının sade gölge örgüleri (tools/meshy/kale_golge.py): parça adı → örgü. Dosya yoksa boş.
    static Dictionary<string, Mesh> GolgeModelleri(string path)
    {
        var d = new Dictionary<string, Mesh>();
        if (!ResourceLoader.Exists(path)) return d;
        var kok = ResourceLoader.Load<PackedScene>(path).Instantiate<Node3D>();
        var l = new List<MeshInstance3D>();
        Collect(kok, l);
        foreach (var mi in l) d[mi.Name.ToString()] = mi.Mesh;
        kok.Free();
        return d;
    }

    static bool BuildCitadel(Node3D parent, string baseName)
    {
        var path = "res://Harita/" + baseName + "_kale.glb";
        if (!ResourceLoader.Exists(path)) return false;
        var model = ResourceLoader.Load<PackedScene>(path).Instantiate<Node3D>();
        model.Name = "Kale";
        parent.AddChild(model);
        var meshes = new List<MeshInstance3D>();
        Collect(model, meshes);
        var golgeler = GolgeModelleri("res://Harita/" + baseName + "_kale_golge.glb");
        var mats = new Dictionary<Material, Material>();
        ulong engelUs = 0;
        foreach (var mi in meshes)
        {
            // Kalenin ortasındaki meydan (tools/meshy/kale_meydan.py): ortadaki yapıların yerine düz zemin, taş döşeme
            // gölgelendiricisiyle (her yer arnavut kaldırımı; pazar meydanının döşemesi üstünde, Bazaar.cs).
            if (mi.Name.ToString().StartsWith("Meydan"))
            {
                var aabb = mi.GetAabb();
                var c = new Vector2(aabb.GetCenter().X, aabb.GetCenter().Z);
                mi.MaterialOverride = CityMaterial(c, 4000f, 0f, -10f);   // halka meydan ve cadde yok: düz kaldırım
                mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
                mi.VisibilityRangeEnd = 420f;
                continue;
            }
            bool small = mi.Name.ToString().StartsWith("Yapi_");
            ulong t1 = Time.GetTicksUsec();
            KameraEngel.Izle(mi, 0.6f);   // şehir zemini 0: sokak ve çim üçgenleri dışarıda
            engelUs += Time.GetTicksUsec() - t1;
            // Kale parçaları 64 m, anıt ve yapılar tek parça: uzaktakiler çizilmez, gölgeyi yalnız yakındakiler atar.
            mi.VisibilityRangeEnd = small ? 420f : 760f;
            mi.VisibilityRangeEndMargin = 30f;
            if (small) mi.LodBias = 0.4f;   // evler 6-9 bin üçgen; kutusu küçük olduğu için yakında tam ayrıntı kalır
            mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.On;
            for (int s = 0; s < mi.Mesh.GetSurfaceCount(); s++)
            {
                var src = mi.Mesh.SurfaceGetMaterial(s);
                if (src == null) continue;
                if (!mats.TryGetValue(src, out var dst)) mats[src] = dst = DetailMaterial(src);
                mi.SetSurfaceOverrideMaterial(s, dst);
            }
            GolgeVekili.Kur(mi, golge: golgeler.GetValueOrDefault(mi.Name.ToString()));
            if (mi.Name == "Anit") AnitUzak(mi, "res://Harita/" + baseName + "_anit_uzak.glb");
        }
        BuildCurb(parent, "res://Harita/" + baseName + "_bordur.glb");
        BuildLanterns(parent, "res://Harita/" + baseName + "_fener.json");
        SehirSusleri.Kur(parent, baseName);   // ağaçlar, çiçekler, fener ipleri
        GD.Print($"[Kale] {path}: {meshes.Count} parça, kamera engeli {engelUs / 1000} ms");
        return true;
    }

    /// Meshy dokusu + yakında gerçek taş/çimen ayrıntısı (Kale/meshy_detay.gdshader). Gölgelendirici yoksa düz malzeme.
    static Material DetailMaterial(Material src)
    {
        var bm = src as BaseMaterial3D;
        var sh = ZeminSade.Yukle("res://Kale/meshy_detay.gdshader");
        if (bm?.AlbedoTexture == null || sh == null)
        {
            if (bm != null) { bm.Metallic = 0f; bm.MetallicSpecular = 0.3f; bm.Roughness = 0.88f; }
            return src;
        }
        var m = new ShaderMaterial { Shader = sh };
        m.SetShaderParameter("albedo_tex", bm.AlbedoTexture);
        m.SetShaderParameter("cobble", Nature.Tex("cobblestone_square.jpg"));
        m.SetShaderParameter("cobble_n", Nature.Tex("cobblestone_square_nor.jpg"));
        m.SetShaderParameter("wall", Nature.Tex("castle_wall_varriation.jpg"));
        m.SetShaderParameter("wall_n", Nature.Tex("castle_wall_varriation_nor.jpg"));
        m.SetShaderParameter("rock", Nature.Tex("mossy_rock.jpg"));
        m.SetShaderParameter("rock_n", Nature.Tex("mossy_rock_nor.jpg"));
        m.SetShaderParameter("grass", Nature.Tex("leafy_grass.jpg"));
        m.SetShaderParameter("grass_n", Nature.Tex("leafy_grass_nor.jpg"));
        return m;
    }

    /// Meydanın kenarındaki taş bordür (tools/meshy/kale_kenar.py): tek örgü, taş dokulu.
    static void BuildCurb(Node3D parent, string path)
    {
        if (!ResourceLoader.Exists(path)) return;
        var model = ResourceLoader.Load<PackedScene>(path).Instantiate<Node3D>();
        model.Name = "Bordur";
        parent.AddChild(model);
        var mat = Stil.Cevir(new StandardMaterial3D
        {
            AlbedoTexture = Nature.Tex("large_grey_tiles.jpg"),
            AlbedoColor = new Color(1f, 0.95f, 0.86f),
            NormalEnabled = true,
            NormalTexture = Nature.Tex("large_grey_tiles_nor.jpg"),
            Roughness = 0.9f,
            MetallicSpecular = 0.3f,
        }, Stil.Tur.Bina);
        var meshes = new List<MeshInstance3D>();
        Collect(model, meshes);
        foreach (var mi in meshes)
        {
            mi.MaterialOverride = mat;
            mi.VisibilityRangeEnd = 260f;
        }
    }

    /// Fener direkleri: [[x, z, yön derece], ...] (kale_kur.py). Tek MultiMesh.
    static void BuildLanterns(Node3D parent, string jsonPath)
    {
        if (!FileAccess.FileExists(jsonPath)) return;
        var data = Json.ParseString(FileAccess.GetFileAsString(jsonPath)).AsGodotArray();
        var spots = new List<Vector3>();
        for (int i = 0; i < data.Count; i++)
        {
            var e = data[i].AsGodotArray();
            spots.Add(new Vector3((float)e[0].AsDouble(), (float)e[1].AsDouble(), (float)e[2].AsDouble()));
        }
        Lanterns(parent, "KaleFenerleri", spots);
    }

    /// Meshy fener direkleri (Doga/Sehir/fener.glb) tek MultiMesh olarak: her biri (x, z, yön derece; kolun baktığı yön).
    /// 90 m'lik kümeler: sade kademe kümenin kutusuna uzaklıkla seçilir, tek kümede kamera hep kutunun içinde kalıyor ve
    /// şehrin öbür ucundaki direkler de tam ayrıntıyla çiziliyordu.
    public static void Lanterns(Node3D parent, string name, List<Vector3> spots)
    {
        if (spots.Count == 0 || !ResourceLoader.Exists(CityDecor.LanternPath)) return;
        var tmp = ResourceLoader.Load<PackedScene>(CityDecor.LanternPath).Instantiate<Node3D>();
        var list = new List<MeshInstance3D>();
        Collect(tmp, list);
        var mi = list.Count > 0 ? list[0] : null;
        var mesh = mi?.Mesh;
        var local = Transform3D.Identity;
        for (Node c = mi; c != null && c != tmp; c = c.GetParent())
            if (c is Node3D c3) local = c3.Transform * local;
        tmp.Free();
        if (mesh == null) return;
        mesh = (Mesh)mesh.Duplicate();
        Stil.UygulaMesh(mesh, Stil.Tur.Bina);
        foreach (var kume in spots.GroupBy(p => (Mathf.FloorToInt(p.X / 90f), Mathf.FloorToInt(p.Y / 90f))))
        {
            var yerler = kume.ToList();
            var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = yerler.Count };
            for (int i = 0; i < yerler.Count; i++)
            {
                float x = yerler[i].X, z = yerler[i].Y, yaw = Mathf.DegToRad(yerler[i].Z);
                mm.SetInstanceTransform(i, new Transform3D(new Basis(Vector3.Up, yaw), new Vector3(x, Terrain.Height(x, z) - 0.05f, z)) * local);
            }
            parent.AddChild(new MultiMeshInstance3D
            {
                Name = $"{name}_{kume.Key.Item1}_{kume.Key.Item2}",
                Multimesh = mm,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                VisibilityRangeEnd = 260f,
                LodBias = 0.5f,
            });
        }
    }

    static void Collect(Node n, List<MeshInstance3D> list)
    {
        if (n is MeshInstance3D mi && mi.Mesh != null) list.Add(mi);
        foreach (var c in n.GetChildren()) Collect(c, list);
    }

    /// Meshy modeli düz (yüz başına) normallerle geliyor; aynı yerdeki köşelerin normallerini bütün parçalar boyunca ortalar.
    /// 40 bin üçgen: açılışta birkaç milisaniye.
    static void SmoothNormals(List<MeshInstance3D> meshes)
    {
        var acc = new Dictionary<(int, int, int), Vector3>();
        var arrays = new List<Godot.Collections.Array>();
        (int, int, int) Key(Vector3 v) => (Mathf.RoundToInt(v.X * 20), Mathf.RoundToInt(v.Y * 20), Mathf.RoundToInt(v.Z * 20));
        foreach (var mi in meshes)
        {
            var arr = mi.Mesh.GetSurfaceCount() > 0 ? mi.Mesh.SurfaceGetArrays(0) : null;
            arrays.Add(arr);
            if (arr == null) continue;
            var v = (Vector3[])arr[(int)Mesh.ArrayType.Vertex];
            var idx = (int[])arr[(int)Mesh.ArrayType.Index];
            var old = arr[(int)Mesh.ArrayType.Normal].VariantType != Variant.Type.Nil ? (Vector3[])arr[(int)Mesh.ArrayType.Normal] : null;
            var xf = mi.GlobalTransform;
            for (int i = 0; i + 2 < idx.Length; i += 3)
            {
                Vector3 a = xf * v[idx[i]], b = xf * v[idx[i + 1]], c = xf * v[idx[i + 2]];
                var fn = (b - a).Cross(c - a);      // alanla ağırlıklı
                // Yüzün yönü modelin kendi normaline göre (sarım yönünden bağımsız).
                if (old != null && fn.Dot(xf.Basis * old[idx[i]]) < 0) fn = -fn;
                foreach (var k in new[] { idx[i], idx[i + 1], idx[i + 2] })
                {
                    var key = Key(xf * v[k]);
                    acc[key] = acc.TryGetValue(key, out var s) ? s + fn : fn;
                }
            }
        }
        for (int m = 0; m < meshes.Count; m++)
        {
            var arr = arrays[m];
            if (arr == null) continue;
            var mi = meshes[m];
            var v = (Vector3[])arr[(int)Mesh.ArrayType.Vertex];
            var old = arr[(int)Mesh.ArrayType.Normal].VariantType != Variant.Type.Nil ? (Vector3[])arr[(int)Mesh.ArrayType.Normal] : null;
            var xf = mi.GlobalTransform;
            var inv = xf.Basis.Inverse();
            var nn = new Vector3[v.Length];
            for (int i = 0; i < v.Length; i++)
            {
                var s = acc[Key(xf * v[i])];
                var n = s.LengthSquared() > 1e-12f ? (inv * s).Normalized() : Vector3.Up;
                // Yönü modelin kendi normaliyle aynı tarafta tut (sarım yönü ters olsa da doğru çıksın).
                if (old != null && old[i].Dot(n) < 0) n = -n;
                nn[i] = n;
            }
            arr[(int)Mesh.ArrayType.Normal] = nn;
            arr[(int)Mesh.ArrayType.Tangent] = default(Variant);
            var oldMat = mi.Mesh.SurfaceGetMaterial(0);
            var mesh = new ArrayMesh();
            mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles, arr);
            mesh.SurfaceSetMaterial(0, oldMat);
            mi.Mesh = mesh;
        }
    }

    /// Haritanın zemin ayarları: res://Harita/<ad>_zemin.json, ör. {"kar": 0} (Meshy'nin açık gri kayaları kar sanılmasın).
    static ShaderMaterial IslandMaterial(MeshInstance3D mi, string baseName)
    {
        var src = mi.Mesh.SurfaceGetMaterial(0) as BaseMaterial3D;
        var macro = src?.AlbedoTexture;
        if (macro == null) return null;
        var m = new ShaderMaterial { Shader = ZeminSade.Yukle("res://Doga/ada.gdshader") };
        m.SetShaderParameter("macro_tex", macro);
        m.SetShaderParameter("noise_tex", Nature.Noise());
        m.SetShaderParameter("grass_a", Nature.Tex("leafy_grass.jpg"));
        m.SetShaderParameter("grass_a_n", Nature.Tex("leafy_grass_nor.jpg"));
        m.SetShaderParameter("grass_b", Nature.Tex("grass004.jpg"));
        m.SetShaderParameter("dirt", Nature.Tex("forrest_ground_03.jpg"));
        m.SetShaderParameter("dirt_n", Nature.Tex("forrest_ground_03_nor.jpg"));
        m.SetShaderParameter("rock", Nature.Tex("aerial_rocks_02.jpg"));
        m.SetShaderParameter("rock_n", Nature.Tex("aerial_rocks_02_nor.jpg"));
        m.SetShaderParameter("snow", Nature.Tex("snow_02.jpg"));
        m.SetShaderParameter("snow_n", Nature.Tex("snow_02_nor.jpg"));
        var cfgPath = "res://Harita/" + baseName + "_zemin.json";
        if (FileAccess.FileExists(cfgPath))
        {
            var cfg = Json.ParseString(FileAccess.GetFileAsString(cfgPath)).AsGodotDictionary();
            if (cfg.TryGetValue("kar", out var kar)) m.SetShaderParameter("snow_amount", (float)kar.AsDouble());
        }
        return m;
    }

    static ShaderMaterial CityMaterial(Vector2 center, float half, float plazaR, float avenueW)
    {
        var sh = ZeminSade.Yukle("res://Doga/sehir.gdshader");
        if (sh == null) return null;
        var m = new ShaderMaterial { Shader = sh };
        m.SetShaderParameter("noise_tex", Nature.Noise());
        m.SetShaderParameter("cobble", Nature.Tex("cobblestone_square.jpg"));
        m.SetShaderParameter("cobble_n", Nature.Tex("cobblestone_square_nor.jpg"));
        m.SetShaderParameter("slab", Nature.Tex("large_grey_tiles.jpg"));
        m.SetShaderParameter("slab_n", Nature.Tex("large_grey_tiles_nor.jpg"));
        m.SetShaderParameter("granite", Nature.Tex("granite_tile_04.jpg"));
        m.SetShaderParameter("granite_n", Nature.Tex("granite_tile_04_nor.jpg"));
        m.SetShaderParameter("grass", Nature.Tex("leafy_grass.jpg"));
        m.SetShaderParameter("grass_n", Nature.Tex("leafy_grass_nor.jpg"));
        m.SetShaderParameter("center", center);
        m.SetShaderParameter("half_size", half);
        m.SetShaderParameter("plaza_r", plazaR);
        m.SetShaderParameter("avenue_w", avenueW);
        return m;
    }
}
