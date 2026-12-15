// Hazır modelli harita: Meshy'de yapılmış uçan ada (Aurelia'nın haritası, res://Harita/aurelia.glb).
//
// Sunucu haritanın arazisini bir yükseklik haritası dosyasıyla tarif eder (haritalar.yaml → arazi.yukseklik_haritasi);
// aynı dosya res://Harita/ altında durur ve karakterlerin ayağı, yürünemez yerler ve mini harita ondan gelir
// (Terrain.cs). Burada yalnız görüntü kurulur:
//   - adanın modeli (tools/meshy/ada_kur.py: 128 m'lik parçalar, uzaktakiler çizilmez, gölge atmaz),
//   - şehrin surlarının içine bölgenin zemin dokusu (taş meydan ve yollar; sur dibi ek yeri örter),
//   - adanın altında bulut denizi (boşluğa bakınca gri gökyüzü değil bulutlar görünsün).
using Godot;

public static class Island
{
    public static void Build(Node3D parent, TerrainMap terrain, Material groundMat, Vector2? city, float castleHalf)
    {
        var baseName = System.IO.Path.GetFileNameWithoutExtension(terrain.HeightmapName);
        var path = "res://Harita/" + baseName + ".glb";
        if (ResourceLoader.Exists(path))
        {
            var model = ResourceLoader.Load<PackedScene>(path).Instantiate<Node3D>();
            model.Name = "Ada";
            model.Position = new Vector3(terrain.OffX, 0, 0);
            parent.AddChild(model);
            Setup(model);
        }
        else GD.PrintErr($"[Ada] {path} yok");

        // Şehrin içi: sur hizasına kadar düz döşeme (ada model zaten bu dairede düzleştirildi, yükseklik 0).
        if (city.HasValue)
        {
            float half = castleHalf > 0 ? castleHalf + 1f : 70f;
            parent.AddChild(new MeshInstance3D
            {
                Name = "SehirZemini",
                Mesh = new PlaneMesh { Size = new Vector2(half * 2, half * 2) },
                MaterialOverride = groundMat,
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
                Colors = new[] { new Color(0.55f, 0.66f, 0.80f), new Color(0.93f, 0.95f, 0.98f) },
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

    static void Setup(Node n)
    {
        if (n is MeshInstance3D mi)
        {
            mi.CastShadow = GeometryInstance3D.ShadowCastingSetting.Off;
            mi.VisibilityRangeEnd = 620f;
            mi.VisibilityRangeEndMargin = 30f;
        }
        foreach (var c in n.GetChildren()) Setup(c);
    }
}
