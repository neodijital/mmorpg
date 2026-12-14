// Geçici dünya: gökyüzü, güneş, sis, 1024x1024 m zemin ve yer tutucu ağaç/kayalar.
// Gerçek harita (glTF/tscn sahnesi) gelince res://Harita/harita.tscn olarak kaydet; bu sınıf onu yükler.
// Sunucu haritası 0..1024 (X ve Z); doğma noktası yaklaşık (500, 500).

using Godot;

public partial class WorldBuilder : Node3D
{
    /// Hazır bir harita sahnesi varsa (örn. "res://Harita/harita.tscn" veya .glb) buraya yaz.
    [Export] public string MapScenePath = "res://Harita/harita.tscn";

    public const float MapSize = 1024f;

    public override void _Ready()
    {
        BuildEnvironment();

        if (ResourceLoader.Exists(MapScenePath))
        {
            var map = ResourceLoader.Load<PackedScene>(MapScenePath);
            AddChild(map.Instantiate());
            return;
        }
        BuildGround();
        BuildDecor();
    }

    void BuildEnvironment()
    {
        var sky = new ProceduralSkyMaterial
        {
            SkyTopColor = new Color(0.35f, 0.55f, 0.85f),
            SkyHorizonColor = new Color(0.70f, 0.78f, 0.85f),
            GroundBottomColor = new Color(0.25f, 0.30f, 0.25f),
            GroundHorizonColor = new Color(0.62f, 0.70f, 0.72f),
        };
        var env = new Godot.Environment
        {
            BackgroundMode = Godot.Environment.BGMode.Sky,
            Sky = new Sky { SkyMaterial = sky },
            AmbientLightSource = Godot.Environment.AmbientSource.Sky,
            AmbientLightEnergy = 0.45f,
            TonemapMode = Godot.Environment.ToneMapper.Filmic,
            FogEnabled = true,
            FogLightColor = new Color(0.55f, 0.63f, 0.72f),
            FogDensity = 0.0025f,
            FogSkyAffect = 0.3f,
        };
        AddChild(new WorldEnvironment { Environment = env });

        var sun = new DirectionalLight3D
        {
            Name = "Gunes",
            LightEnergy = 1.0f,
            ShadowEnabled = true,
            DirectionalShadowMaxDistance = 60f,
        };
        AddChild(sun);
        sun.RotationDegrees = new Vector3(-50, -30, 0);
    }

    void BuildGround()
    {
        // Damalı zemin dokusu: yürürken hareket belli olsun (bir kare ≈ 4 m).
        const int n = 64;
        var img = Image.CreateEmpty(n, n, true, Image.Format.Rgb8);
        var a = new Color(0.27f, 0.42f, 0.21f);
        var b = new Color(0.24f, 0.38f, 0.19f);
        var rnd = new RandomNumberGenerator { Seed = 7 };
        for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++)
        {
            var c = ((x / 32) + (y / 32)) % 2 == 0 ? a : b;
            float d = rnd.RandfRange(-0.025f, 0.025f);
            img.SetPixel(x, y, new Color(c.R + d, c.G + d, c.B + d));
        }
        img.GenerateMipmaps();
        var mat = new StandardMaterial3D
        {
            AlbedoTexture = ImageTexture.CreateFromImage(img),
            Uv1Scale = new Vector3(128, 128, 1),
            Roughness = 1f,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmaps,
        };
        var ground = new MeshInstance3D
        {
            Name = "Zemin",
            Mesh = new PlaneMesh { Size = new Vector2(MapSize + 40, MapSize + 40), Material = mat },
            Position = new Vector3(MapSize / 2, 0, MapSize / 2),
        };
        AddChild(ground);
    }

    void BuildDecor()
    {
        // MultiMesh: yüzlerce ağaç/kaya tek çizim çağrısıyla (telefon için önemli).
        var rnd = new RandomNumberGenerator { Seed = 42 };
        var trees = new System.Collections.Generic.List<Transform3D>();
        var rocks = new System.Collections.Generic.List<Transform3D>();
        for (int i = 0; i < 450; i++)
        {
            float x, z;
            if (i < 225)
            {
                x = 500 + rnd.RandfRange(-120, 120);
                z = 500 + rnd.RandfRange(-120, 120);
            }
            else
            {
                x = rnd.RandfRange(12, MapSize - 12);
                z = rnd.RandfRange(12, MapSize - 12);
            }
            if (Mathf.Abs(x - 500) < 8 && Mathf.Abs(z - 500) < 8) continue; // doğma noktası boş kalsın
            float s = rnd.RandfRange(0.7f, 1.5f);
            float yaw = rnd.RandfRange(0, Mathf.Tau);
            var basis = new Basis(Vector3.Up, yaw).Scaled(new Vector3(s, s, s));
            if (rnd.Randf() < 0.7f) trees.Add(new Transform3D(basis, new Vector3(x, 0, z)));
            else rocks.Add(new Transform3D(basis, new Vector3(x, 0, z)));
        }

        AddMulti("Govdeler", new CylinderMesh { TopRadius = 0.2f, BottomRadius = 0.25f, Height = 3f },
            Mat(new Color(0.40f, 0.28f, 0.18f)), trees, new Vector3(0, 1.5f, 0));
        AddMulti("Yapraklar", new SphereMesh { Radius = 1.4f, Height = 2.6f, RadialSegments = 12, Rings = 6 },
            Mat(new Color(0.20f, 0.45f, 0.20f)), trees, new Vector3(0, 3.6f, 0));
        AddMulti("Kayalar", new BoxMesh { Size = new Vector3(1.6f, 0.9f, 1.2f) },
            Mat(new Color(0.50f, 0.50f, 0.52f)), rocks, new Vector3(0, 0.35f, 0));
    }

    void AddMulti(string name, PrimitiveMesh mesh, Material mat, System.Collections.Generic.List<Transform3D> items, Vector3 offset)
    {
        mesh.Material = mat;
        var mm = new MultiMesh { TransformFormat = MultiMesh.TransformFormatEnum.Transform3D, Mesh = mesh, InstanceCount = items.Count };
        for (int i = 0; i < items.Count; i++)
        {
            var t = items[i];
            mm.SetInstanceTransform(i, new Transform3D(t.Basis, t.Origin + t.Basis * offset));
        }
        AddChild(new MultiMeshInstance3D { Name = name, Multimesh = mm });
    }

    static StandardMaterial3D Mat(Color c) => new StandardMaterial3D { AlbedoColor = c, Roughness = 0.95f };

    /// Zemin yüksekliği. Şimdilik düz; harita gelince burada fizik ışını ile bakılacak.
    public static float GroundHeight(float x, float z) => 0f;
}
