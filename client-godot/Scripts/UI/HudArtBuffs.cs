// Buff simgeleri: buff parşömenleri (SC) ve Şifacı'nın Can/Defans buff'ları; buff çubuğunda ve eşya ikonunda aynı
// simge görünür (Yavuz isteği 17.12.2026).
//   Atak SC: kırmızı kılıç + yukarı ok   Defans SC: altın kalkan + yukarı ok   Can SC: yeşil kalp + yukarı ok
//   Şifacı Can buff'ı: kalp + artı       Şifacı Defans buff'ı: kalkan + artı (Kutsama ve Koruma Duası'nın skill ikonu)
// Semboller game-icons.net (CC BY 3.0, client-godot/CREDITS.md).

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
        // Skill'lerin koyduğu buff'lar: o skill'in ikonu (SkillArt şablonu).
        "saldiri" => "skill:savas_narasi",
        "alinan_hasar" => "skill:kalkan_durusu",
        "kalkan" => "skill:isik_kalkani",
        "mana_kalkani" => "skill:mana_kalkani",
        "dayaniklilik" => "sifaci_can",
        "kontrol_bagisikligi" => "skill:demir_irade",
        "gorunmez" => "skill:golgeye_karis",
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
            case "sc_atak": ScSymbol(ci, "lorc/broadsword", new Color(0.92f, 0.22f, 0.2f), c, s, col, mono); break;
            case "sc_defans": ScSymbol(ci, "lorc/checked-shield", new Color(0.95f, 0.74f, 0.22f), c, s, col, mono); break;
            case "sc_can": ScSymbol(ci, "lorc/heart-organ", new Color(0.3f, 0.85f, 0.38f), c, s, col, mono); break;
            // Şifacı buff'ları: skill'in kendi ikonu (Kutsama, Koruma Duası).
            case "sifaci_can": BuffSkillTile(ci, "kutsama", "zeromancer/heart-plus", c, s, col, mono); break;
            case "sifaci_defans": BuffSkillTile(ci, "koruma_duasi", "delapouite/cross-shield", c, s, col, mono); break;
            default:
                return false;
        }
        return true;
    }

    /// SC simgesi: renkli game-icons.net sembolü + sağ altta beyaz yukarı ok. Sembol yoksa kodla çizilen eski simge.
    static void ScSymbol(CanvasItem ci, string icon, Color own, Vector2 c, float s, Color col, bool mono)
    {
        var tex = SkillArt.Symbol(icon);
        var tint = Tint(own, col, mono);
        float z = s * 0.92f;
        var rect = new Rect2(c - new Vector2(z, z) / 2 + new Vector2(-s * 0.06f, -s * 0.02f), new Vector2(z, z));
        if (tex != null)
        {
            if (!mono) ci.DrawTextureRect(tex, new Rect2(rect.Position + new Vector2(s * 0.03f, s * 0.04f), rect.Size), false, new Color(0, 0, 0, 0.6f * col.A));
            ci.DrawTextureRect(tex, rect, false, tint);
        }
        Arrow(ci, c + new Vector2(s * 0.27f, s * 0.2f), s * 0.42f, true, Tint(new Color(1f, 0.95f, 0.85f), col, mono));
    }

    /// Şifacı buff'ı: skill'in kendi şablon ikonu (sunucudan gelmediyse aynı sembol parti_buff çerçevesinde).
    static void BuffSkillTile(CanvasItem ci, string skill, string icon, Vector2 c, float s, Color col, bool mono)
    {
        var sk = GameDB.Skill(skill);
        if (SkillArt.Has(sk)) SkillArt.Tile(ci, c, s * 0.46f, sk, mono, col.A);
        else SkillArt.Tile(ci, c, s * 0.46f, "parti_buff", icon, "", 0, mono, col.A);
    }

    // ---- Şekiller ----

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
