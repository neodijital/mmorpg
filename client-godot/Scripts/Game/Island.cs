// Hazır modelli harita: Meshy'de yapılmış uçan ada (Aurelia'nın haritası, res://Harita/aurelia.glb).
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
                mat ??= IslandMaterial(mi);
                if (mat != null) mi.MaterialOverride = mat;
            }
        }
        else GD.PrintErr($"[Ada] {path} yok");

        // Şehrin içi: sur hizasına kadar düz taş döşeme (ada model zaten bu dairede düzleştirildi, yükseklik 0).
        if (city.HasValue)
        {
            float half = castleHalf > 0 ? castleHalf + 1f : 70f;
            parent.AddChild(new MeshInstance3D
            {
                Name = "SehirZemini",
                Mesh = new PlaneMesh { Size = new Vector2(half * 2, half * 2) },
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

    static ShaderMaterial IslandMaterial(MeshInstance3D mi)
    {
        var src = mi.Mesh.SurfaceGetMaterial(0) as BaseMaterial3D;
        var macro = src?.AlbedoTexture;
        if (macro == null) return null;
        var m = new ShaderMaterial { Shader = GD.Load<Shader>("res://Doga/ada.gdshader") };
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
        return m;
    }

    static ShaderMaterial CityMaterial(Vector2 center, float half, float plazaR, float avenueW)
    {
        var sh = GD.Load<Shader>("res://Doga/sehir.gdshader");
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
