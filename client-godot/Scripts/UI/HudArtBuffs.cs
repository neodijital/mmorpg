// Buff simgeleri: buff parşömenleri (SC) ve Şifacı'nın Can/Defans buff'ları; buff çubuğunda ve eşya ikonunda aynı
// simge görünür (Yavuz isteği 17.12.2026). Koddan çizilir.
//   Atak SC: kırmızı kılıç + yukarı ok   Defans SC: altın kalkan + yukarı ok   Can SC: yeşil kalp + yukarı ok
//   Şifacı Can buff'ı: kalp + artı       Şifacı Defans buff'ı: kalkan + artı

using Godot;

public static partial class HudArt
{
    /// Buff/etki koduna göre buff çubuğundaki simge (yoksa "").
    public static string BuffIcon(string fx) => fx switch
    {
        "sc_atak" => "sc_atak",
        "sc_defans" => "sc_defans",
        "sc_can" => "sc_can",
        "sifaci_can" => "sifaci_can",
        "sifaci_defans" => "sifaci_defans",
        "saldiri" => "yildiz",
        "alinan_hasar" => "kilit",
        "kalkan" => "kutsal",
        "mana_kalkani" => "asa",
        "dayaniklilik" => "sifaci_can",
        "kontrol_bagisikligi" => "kilit",
        "gorunmez" => "golge",
        _ => "",
    };

    /// Buff çubuğunda gösterilen etkiler (sırası ekrandaki sıra): önce SC'ler, sonra Şifacı buff'ları, sonra diğerleri.
    public static readonly string[] BuffOrder = { "sc_atak", "sc_defans", "sc_can", "sifaci_defans", "sifaci_can",
        "dayaniklilik", "saldiri", "alinan_hasar", "kalkan", "mana_kalkani", "kontrol_bagisikligi", "gorunmez" };

    /// Buff simgeleri; anahtar tanınmazsa false.
    static bool DrawBuffIcon(CanvasItem ci, string key, Vector2 c, float s, Color col, bool mono)
    {
        Color T(Color own) => Tint(own, col, mono);
        switch (key)
        {
            case "sc_atak":
                Sword(ci, c + new Vector2(-s * 0.06f, s * 0.06f), s * 0.92f, -45, 1f, T(new Color(1f, 0.45f, 0.4f)), T(new Color(0.75f, 0.12f, 0.12f)));
                Arrow(ci, c + new Vector2(s * 0.27f, s * 0.2f), s * 0.42f, true, T(new Color(1f, 0.95f, 0.85f)));
                break;
            case "sc_defans":
                Shield(ci, c + new Vector2(-s * 0.06f, 0), s * 0.82f, T(new Color(0.95f, 0.75f, 0.3f)), T(new Color(1f, 0.93f, 0.65f)));
                Arrow(ci, c + new Vector2(s * 0.27f, s * 0.2f), s * 0.42f, true, T(new Color(1f, 0.95f, 0.85f)));
                break;
            case "sc_can":
                Heart(ci, c + new Vector2(-s * 0.06f, -s * 0.02f), s * 0.8f, T(new Color(0.35f, 0.85f, 0.4f)));
                Arrow(ci, c + new Vector2(s * 0.27f, s * 0.2f), s * 0.42f, true, T(new Color(1f, 0.95f, 0.85f)));
                break;
            case "sifaci_can":
                Heart(ci, c + new Vector2(-s * 0.04f, -s * 0.02f), s * 0.8f, T(new Color(0.9f, 0.3f, 0.35f)));
                Cross(ci, c + new Vector2(s * 0.26f, s * 0.24f), s * 0.36f, T(new Color(0.45f, 0.95f, 0.5f)), T(Colors.White));
                break;
            case "sifaci_defans":
                Shield(ci, c + new Vector2(-s * 0.04f, 0), s * 0.8f, T(new Color(0.55f, 0.62f, 0.78f)), T(Gold));
                Cross(ci, c + new Vector2(s * 0.26f, s * 0.24f), s * 0.36f, T(new Color(0.45f, 0.95f, 0.5f)), T(Colors.White));
                break;
            default:
                return false;
        }
        return true;
    }

    // ---- Şekiller ----

    /// Kalkan: üstü düz, altı sivri; ortasında açık renk şerit.
    static void Shield(CanvasItem ci, Vector2 c, float s, Color body, Color rim)
    {
        Poly(ci, c, s, 0, rim, -0.78f, -0.85f, 0.78f, -0.85f, 0.78f, 0.05f, 0, 0.95f, -0.78f, 0.05f);
        Poly(ci, c, s, 0, body, -0.64f, -0.72f, 0.64f, -0.72f, 0.64f, 0.02f, 0, 0.78f, -0.64f, 0.02f);
        Poly(ci, c, s, 0, new Color(1, 1, 1, 0.28f * body.A), -0.1f, -0.72f, 0.1f, -0.72f, 0.1f, 0.68f, 0, 0.78f, -0.1f, 0.68f);
    }

    /// Kalp.
    static void Heart(CanvasItem ci, Vector2 c, float s, Color col)
    {
        ci.DrawCircle(c + new Vector2(-s * 0.2f, -s * 0.12f), s * 0.24f, col);
        ci.DrawCircle(c + new Vector2(s * 0.2f, -s * 0.12f), s * 0.24f, col);
        Poly(ci, c, s, 0, col, -0.88f, -0.12f, 0.88f, -0.12f, 0, 0.8f);
        ci.DrawCircle(c + new Vector2(-s * 0.24f, -s * 0.2f), s * 0.07f, new Color(1, 1, 1, 0.5f * col.A));
    }

    /// Ok (yukarı ya da aşağı): koyu kenarlı küçük rozet.
    static void Arrow(CanvasItem ci, Vector2 c, float s, bool up, Color col)
    {
        float k = up ? 1 : -1;
        var shadow = new Color(0, 0, 0, 0.7f * col.A);
        for (int pass = 0; pass < 2; pass++)
        {
            float g = pass == 0 ? 1.3f : 1f;
            var cc = pass == 0 ? shadow : col;
            Poly(ci, c, s * g, 0, cc, 0, -0.9f * k, 0.6f, -0.1f * k, -0.6f, -0.1f * k);
            Poly(ci, c, s * g, 0, cc, -0.24f, -0.15f * k, 0.24f, -0.15f * k, 0.24f, 0.8f * k, -0.24f, 0.8f * k);
        }
    }
}
