// Şehrin pazar meydanı (genel.yaml → pazar.alan; sunucudan GameData.city ile gelir): kalenin ortasındaki açık meydanın
// (tools/meshy/kale_meydan.py) içinde, taş döşeli dikdörtgen, çevresinde Meshy fener direkleri.
// Oyuncu tezgâhlarını (pazar karakterleri) sunucu yerleştirir; bu sınıf sadece meydanın zeminidir.
// Eski sürümdeki düz renkli flamalar, tahta kemer, dokusuz sandık ve fıçı yığınları kaldırıldı (Aralık 2026):
// Meshy kalesinin havasına uymuyorlardı. Burada yalnız dokulu şeyler durur.

using System.Collections.Generic;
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
        // Normal + pürüzlülük paketi Orta/Yüksek'te yakında okunur (Doga/doseme.gdshader).
        var paving = new ShaderMaterial { Shader = GD.Load<Shader>("res://Doga/doseme.gdshader") };
        paving.SetShaderParameter("albedo_tex", Nature.Tex("pavingstones009.jpg"));
        paving.SetShaderParameter("nor_tex", Nature.Tex("pavingstones009_nor.jpg"));
        paving.SetShaderParameter("tint", new Color(0.70f, 0.72f, 0.78f));
        paving.SetShaderParameter("uv_scale", new Vector2((w + 6) / 2.8f, (d + 6) / 2.8f));
        root.AddChild(new MeshInstance3D
        {
            Name = "Doseme",
            Mesh = new PlaneMesh { Size = new Vector2(w + 6, d + 6) },
            MaterialOverride = paving,
            Position = new Vector3(cx, y + 0.04f, cz),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        });

        // Fener direkleri döşemenin kenarında, ~12 m arayla, kolları meydana bakar. Kuzeyde ve güneyde ortadaki yol açık.
        var spots = new List<Vector3>();
        float hx = w / 2 + 2.2f, hz = d / 2 + 2.2f;
        // Fener modelinin kolu (fener.glb) yerel +Z yönünde; yaw ile kol "face" yönüne, meydanın içine döner.
        void Add(float x, float z, Vector2 face) => spots.Add(new Vector3(x, z, Mathf.RadToDeg(Mathf.Atan2(face.X, face.Y))));
        int nx = Mathf.Max(1, Mathf.RoundToInt(2 * hx / 12f)), nz = Mathf.Max(1, Mathf.RoundToInt(2 * hz / 12f));
        for (int i = 0; i <= nx; i++)
        {
            float x = -hx + i * 2 * hx / nx;
            if (Mathf.Abs(x) < 6f) continue;               // yol
            Add(cx + x, cz - hz, new Vector2(0, 1));
            Add(cx + x, cz + hz, new Vector2(0, -1));
        }
        for (int i = 1; i < nz; i++)
        {
            float z = -hz + i * 2 * hz / nz;
            Add(cx - hx, cz + z, new Vector2(1, 0));
            Add(cx + hx, cz + z, new Vector2(-1, 0));
        }
        Island.Lanterns(root, "PazarFenerleri", spots);

        // Meydanın adı: kuzey girişinde, yolun üstünde, yerden yüksekte duran yazı.
        root.AddChild(new Label3D
        {
            Text = string.IsNullOrEmpty(c.BazaarName) ? "Pazar" : c.BazaarName,
            FontSize = 64, OutlineSize = 10, PixelSize = 0.014f,
            Modulate = new Color(1f, 0.86f, 0.45f), OutlineModulate = new Color(0.2f, 0.1f, 0.03f),
            Billboard = BaseMaterial3D.BillboardModeEnum.FixedY,
            Position = new Vector3(cx, y + 7.1f, cz - hz),   // çiçekli kemerin üstünde (SehirSusleri.cs)
            VisibilityRangeEnd = 120f,
        });
    }
}
