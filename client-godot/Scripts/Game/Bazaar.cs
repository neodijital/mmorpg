// Şehrin pazar meydanı (genel.yaml → pazar.alan; sunucudan GameData.city ile gelir): taş döşeli meydan,
// girişte adının yazdığı kemer, çevresinde flamalar, fenerler, sandık ve fıçı yığınları.
// Oyuncu tezgâhlarını (pazar karakterleri) sunucu yerleştirir; bu sınıf sadece meydanın süsüdür.

using Godot;
using Mmo.Net.Proto;

public static class Bazaar
{
    public static void Build(Node3D parent, CityDef c)
    {
        if (c == null || c.BazaarCenter == null || c.BazaarWidth <= 0 || c.BazaarDepth <= 0) return;
        var root = new Node3D { Name = "PazarMeydani" };
        parent.AddChild(root);
        float cx = c.BazaarCenter.X, cz = c.BazaarCenter.Z, w = c.BazaarWidth, d = c.BazaarDepth;
        float y = WorldBuilder.GroundHeight(cx, cz);

        // Taş döşeme (meydanın biraz dışına taşar).
        var paving = new StandardMaterial3D
        {
            AlbedoTexture = Nature.Tex("pavingstones009.jpg"),
            AlbedoColor = new Color(0.78f, 0.68f, 0.56f),
            Uv1Scale = new Vector3((w + 6) / 4f, (d + 6) / 4f, 1),
            Roughness = 0.95f,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
        };
        root.AddChild(new MeshInstance3D
        {
            Name = "Doseme",
            Mesh = new PlaneMesh { Size = new Vector2(w + 6, d + 6) },
            MaterialOverride = paving,
            Position = new Vector3(cx, y + 0.04f, cz),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });
        // Ortadaki yol (güney kapısına iner): kenarlarında taş bordür.
        foreach (int s in new[] { -1, 1 })
            Mat.Part(root, new BoxMesh { Size = new Vector3(0.35f, 0.12f, d + 6) }, Mat.Solid(new Color(0.36f, 0.33f, 0.3f)), new Vector3(cx + s * 3.2f, y + 0.06f, cz));

        var wood = Mat.Solid(new Color(0.42f, 0.28f, 0.16f));
        var iron = Mat.Solid(new Color(0.18f, 0.18f, 0.2f), 0.4f);
        var glow = new StandardMaterial3D { AlbedoColor = new Color(1f, 0.8f, 0.45f), EmissionEnabled = true, Emission = new Color(1f, 0.7f, 0.3f), EmissionEnergyMultiplier = 1.6f };
        Color[] flags = { new Color(0.8f, 0.2f, 0.18f), new Color(0.95f, 0.75f, 0.2f), new Color(0.15f, 0.45f, 0.75f), new Color(0.2f, 0.6f, 0.3f) };

        // Giriş kemeri (kuzey kenarında, yolun üstünde) ve adı.
        float zn = cz + d / 2 + 2.5f;
        foreach (int s in new[] { -1, 1 })
            Mat.Part(root, new BoxMesh { Size = new Vector3(0.7f, 6f, 0.7f) }, wood, new Vector3(cx + s * 4.2f, y + 3f, zn));
        Mat.Part(root, new BoxMesh { Size = new Vector3(9.6f, 1.2f, 0.5f) }, wood, new Vector3(cx, y + 6.2f, zn));
        foreach (float face in new[] { 1f, -1f })
            root.AddChild(new Label3D
            {
                Text = string.IsNullOrEmpty(c.BazaarName) ? "Pazar" : c.BazaarName,
                FontSize = 64, OutlineSize = 10, PixelSize = 0.012f,
                Modulate = new Color(1f, 0.86f, 0.45f), OutlineModulate = new Color(0.2f, 0.1f, 0.03f),
                Position = new Vector3(cx, y + 6.2f, zn + face * 0.27f),
                RotationDegrees = new Vector3(0, face > 0 ? 0 : 180, 0),
                VisibilityRangeEnd = 120f,
            });

        // Çevrede flamalı direkler ve fenerler (köşeler ve kenarlar boyunca).
        int i = 0;
        void Pole(float x, float z)
        {
            Mat.Part(root, new CylinderMesh { TopRadius = 0.07f, BottomRadius = 0.09f, Height = 5f }, wood, new Vector3(x, y + 2.5f, z));
            var col = flags[i++ % flags.Length];
            Mat.Part(root, new BoxMesh { Size = new Vector3(0.03f, 1.4f, 0.9f) }, Mat.Solid(col), new Vector3(x, y + 4.2f, z + 0.5f));
            // fener
            Mat.Part(root, new BoxMesh { Size = new Vector3(0.28f, 0.36f, 0.28f) }, glow, new Vector3(x, y + 3.0f, z));
            Mat.Part(root, new BoxMesh { Size = new Vector3(0.34f, 0.06f, 0.34f) }, iron, new Vector3(x, y + 3.21f, z));
        }
        float hx = w / 2 + 2, hz = d / 2 + 2;
        for (float x = -hx; x <= hx + 0.1f; x += 12f)
        {
            if (Mathf.Abs(x) < 6) continue;
            Pole(cx + x, cz - hz);
            Pole(cx + x, cz + hz);
        }
        for (float z = -hz + 10; z < hz - 4; z += 10f)
        {
            Pole(cx - hx, z + cz);
            Pole(cx + hx, z + cz);
        }
        // Meydanın üstünde çapraz flama ipleri (yolun üstünden).
        for (float z = -hz + 6; z < hz; z += 8f)
            for (int k = -3; k <= 3; k++)
            {
                var col = flags[(int)(z + k + 40) % flags.Length];
                Mat.Part(root, new PrismMesh { Size = new Vector3(0.45f, 0.6f, 0.02f) }, Mat.Solid(col),
                    new Vector3(cx + k * 0.9f, y + 5.6f, cz + z), new Vector3(180, 0, 0));
            }

        // Sandık ve fıçı yığınları (köşelerde).
        var rng = new RandomNumberGenerator { Seed = 4242 };
        foreach (var k in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) })
        {
            var p = new Vector3(cx + k.X * (w / 2 + 1), y, cz + k.Y * (d / 2 + 0.5f));
            for (int n = 0; n < 4; n++)
            {
                var off = new Vector3(rng.RandfRange(-1.5f, 1.5f), 0, rng.RandfRange(-1f, 1f));
                if (n % 2 == 0)
                    Mat.Part(root, new BoxMesh { Size = new Vector3(0.9f, 0.9f, 0.9f) }, wood, p + off + new Vector3(0, 0.45f + (n == 2 ? 0.9f : 0), 0),
                        new Vector3(0, rng.RandfRange(0, 40), 0));
                else
                {
                    Mat.Part(root, new CylinderMesh { TopRadius = 0.4f, BottomRadius = 0.4f, Height = 1.0f }, Mat.Solid(new Color(0.5f, 0.33f, 0.18f)), p + off + new Vector3(0, 0.5f, 0));
                    Mat.Part(root, new CylinderMesh { TopRadius = 0.42f, BottomRadius = 0.42f, Height = 0.08f }, iron, p + off + new Vector3(0, 0.75f, 0));
                }
            }
        }
    }
}
