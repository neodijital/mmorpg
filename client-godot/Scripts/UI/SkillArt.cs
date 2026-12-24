// Skill ikonları (Yavuz isteği 17.12.2026): oyuncu yazı okumadan, yalnız ikona bakarak skill'in ne yaptığını ve ne
// kadar güçlü olduğunu anlasın. Tek şablon: her skill ikonu (skill barı, Yetenekler penceresi, sürüklenen ikon, bilgi
// kartı, uzun basınca açılan kutu, buff çubuğu) buradan çizilir.
//
//   Çerçeve biçimi = ikon_tipi (renk görmeyen de biçimden anlasın), arka plan = tipin rengi:
//     hasar          kırmızı kare           iyilestirme   yeşil yuvarlak
//     parti_buff     mavi yuvarlak + iç halka                dusman_debuff kırık kenarlı mor
//     kontrol        turuncu altıgen        savunma       altın kalkan
//     hareket        camgöbeği ok uçlu
//   Ortada beyaz sembol: game-icons.net (CC BY 3.0; Simgeler/skill/<yazar>_<ad>.svg, yazarlar CREDITS.md'de).
//   Büyü (element) skill'inde sağ üst köşe elementin rengi: alev turuncu, buz camgöbeği, yıldırım mor-beyaz.
//   Alt kenarda 1-3 güç çentiği: hasar skill'inin çarpanı sınıfın hasar skill'leri arasında düşük / orta / yüksek
//   (sunucu hesaplar: gamedata.DamageTiers).

using System.Collections.Generic;
using Mmo.Net.Proto;
using Godot;

public static class SkillArt
{
    public static readonly string[] Types = { "hasar", "iyilestirme", "parti_buff", "dusman_debuff", "kontrol", "savunma", "hareket" };

    /// Tipin arka plan rengi.
    public static Color TypeColor(string type) => type switch
    {
        "hasar" => new Color(0.78f, 0.16f, 0.13f),
        "iyilestirme" => new Color(0.18f, 0.62f, 0.27f),
        "parti_buff" => new Color(0.2f, 0.42f, 0.88f),
        "dusman_debuff" => new Color(0.52f, 0.22f, 0.72f),
        "kontrol" => new Color(0.93f, 0.5f, 0.1f),
        "savunma" => new Color(0.82f, 0.63f, 0.14f),
        "hareket" => new Color(0.08f, 0.66f, 0.76f),
        _ => new Color(0.3f, 0.32f, 0.4f),
    };

    /// Tipin Türkçe adı (uzun basınca açılan kutu, Yetenekler penceresi).
    public static string TypeName(string type) => type switch
    {
        "hasar" => "Hasar",
        "iyilestirme" => "İyileştirme",
        "parti_buff" => "Parti güçlendirme",
        "dusman_debuff" => "Düşmanı zayıflatma",
        "kontrol" => "Kontrol",
        "savunma" => "Savunma",
        "hareket" => "Hareket",
        _ => "Yetenek",
    };

    public static bool Has(SkillDef sk) => sk != null && !string.IsNullOrEmpty(sk.IconType);

    /// Sembolün dokusu (yoksa null).
    /// "charging" bir pil resmi çıktı (atılma değil, şarj): sunucudaki ad aynı kalır, koşan boğa çizilir.
    public static Texture2D Symbol(string icon) =>
        string.IsNullOrEmpty(icon) ? null : Simge.Al("skill/" + (icon == "delapouite/charging" ? "delapouite/charging-bull" : icon).Replace('/', '_'));

    static readonly Dictionary<string, Vector2[]> Unit = new();

    /// Çerçevenin birim biçimi (merkez 0, yarıçap ~1, y aşağı).
    static Vector2[] UnitShape(string type)
    {
        if (Unit.TryGetValue(type ?? "", out var u)) return u;
        var pts = new List<Vector2>();
        switch (type)
        {
            case "hasar": // köşeleri hafif yuvarlak kare
            {
                float h = 0.86f, cr = 0.16f;
                Vector2[] cs = { new(h - cr, -h + cr), new(h - cr, h - cr), new(-h + cr, h - cr), new(-h + cr, -h + cr) };
                for (int k = 0; k < 4; k++)
                    for (int i = 0; i <= 5; i++)
                    {
                        float a = -Mathf.Pi / 2 + k * Mathf.Pi / 2 + i * (Mathf.Pi / 2) / 5;
                        pts.Add(cs[k] + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * cr);
                    }
                break;
            }
            case "dusman_debuff": // kırık kenarlı: yuvarlak, 7 yerinden V çatlak
            {
                int n = 56;
                for (int i = 0; i < n; i++)
                {
                    float a = -Mathf.Pi / 2 + Mathf.Tau * i / n;
                    float r = i % 8 == 4 ? 0.74f : 0.97f;
                    pts.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
                }
                break;
            }
            case "kontrol": // altıgen (sivri yanlar)
                for (int i = 0; i < 6; i++)
                {
                    float a = Mathf.Tau * i / 6;
                    pts.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 1.0f);
                }
                break;
            case "savunma": // kalkan: üstü düz, yanları aşağıda kavisle sivri uca iner
                pts.Add(new Vector2(-0.84f, -0.86f));
                pts.Add(new Vector2(0.84f, -0.86f));
                for (int i = 0; i <= 10; i++)
                {
                    float t = i / 10f;
                    pts.Add(new Vector2(0.84f * (1 - t * t), 0.05f + 0.95f * Mathf.Sin(t * Mathf.Pi / 2)));
                }
                for (int i = 9; i >= 0; i--)
                {
                    float t = i / 10f;
                    pts.Add(new Vector2(-0.84f * (1 - t * t), 0.05f + 0.95f * Mathf.Sin(t * Mathf.Pi / 2)));
                }
                break;
            case "hareket": // ok uçlu etiket: sağda sivri, solda çentik
                pts.AddRange(new Vector2[] { new(-0.92f, -0.74f), new(0.34f, -0.74f), new(1.0f, 0), new(0.34f, 0.74f),
                    new(-0.92f, 0.74f), new(-0.62f, 0) });
                break;
            default: // iyilestirme, parti_buff: yuvarlak
            {
                int n = 48;
                for (int i = 0; i < n; i++)
                {
                    float a = Mathf.Tau * i / n;
                    pts.Add(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.97f);
                }
                break;
            }
        }
        u = pts.ToArray();
        Unit[type ?? ""] = u;
        return u;
    }

    /// Çerçevenin ekrandaki köşeleri.
    public static Vector2[] Shape(string type, Vector2 c, float r)
    {
        var u = UnitShape(type);
        var p = new Vector2[u.Length];
        for (int i = 0; i < u.Length; i++) p[i] = c + u[i] * r;
        return p;
    }

    static Color Gray(Color c, bool dim) =>
        dim ? new Color(c.V * 0.12f + 0.12f, c.V * 0.12f + 0.13f, c.V * 0.12f + 0.18f, c.A) : c;

    /// Skill ikonunun tamamı. c: merkez, r: yarıçap (çerçeve ~r'ye kadar). dim: kilitli/açılmamış (gri).
    /// alpha: bütün ikonun saydamlığı (sürüklerken).
    public static void Tile(CanvasItem ci, Vector2 c, float r, SkillDef sk, bool dim = false, float alpha = 1f) =>
        Tile(ci, c, r, sk.IconType, sk.Icon, sk.Element, sk.PowerTier, dim, alpha);

    public static void Tile(CanvasItem ci, Vector2 c, float r, string type, string icon, string element, int tier,
        bool dim = false, float alpha = 1f)
    {
        // 512 px SVG küçük çizilirken kenarı tırtıklı olmasın.
        if (ci.TextureFilter != CanvasItem.TextureFilterEnum.LinearWithMipmaps)
            ci.TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps;
        var col = Gray(TypeColor(type), dim);
        var shape = Shape(type, c, r);

        // Gölge.
        var sh = Shape(type, c + new Vector2(0, r * 0.07f), r * 1.02f);
        ci.DrawColoredPolygon(sh, new Color(0, 0, 0, 0.45f * alpha));

        // Arka plan: üstü açık, altı koyu.
        var cols = new Color[shape.Length];
        for (int i = 0; i < shape.Length; i++)
        {
            float t = Mathf.Clamp((shape[i].Y - (c.Y - r)) / (2 * r), 0, 1);
            cols[i] = new Color(col.Lightened(0.18f).Lerp(col.Darkened(0.45f), t), alpha);
        }
        ci.DrawPolygon(shape, cols);

        // Büyü: sağ üst köşe elementin rengi.
        var el = Element.Parse(element);
        if (el != Elem.Yok)
        {
            var tri = new[] { c + new Vector2(-r * 0.25f, -r * 1.4f), c + new Vector2(r * 1.4f, -r * 1.4f), c + new Vector2(r * 1.4f, r * 0.25f) };
            var ec = Gray(Element.Renk(el), dim);
            foreach (var piece in Geometry2D.IntersectPolygons(shape, tri))
                ci.DrawColoredPolygon(piece, new Color(ec, 0.95f * alpha));
            if (el == Elem.Yildirim) // yıldırım: beyaz çekirdek çizgisi
                ci.DrawLine(c + new Vector2(r * 0.4f, -r * 0.86f), c + new Vector2(r * 0.86f, -r * 0.4f),
                    new Color(1, 1, 1, 0.85f * alpha), Mathf.Max(1.5f, r * 0.05f), true);
        }

        // Ortada beyaz sembol (gölgeli).
        var tex = Symbol(icon);
        if (tex != null)
        {
            float s = r * 1.18f;
            var sc = c + new Vector2(type == "hareket" ? -r * 0.08f : 0, tier > 0 ? -r * 0.08f : 0);
            var rect = new Rect2(sc - new Vector2(s, s) / 2, new Vector2(s, s));
            ci.DrawTextureRect(tex, new Rect2(rect.Position + new Vector2(r * 0.03f, r * 0.05f), rect.Size), false, new Color(0, 0, 0, 0.55f * alpha));
            ci.DrawTextureRect(tex, rect, false, new Color(Colors.White, dim ? 0.42f * alpha : alpha));
        }

        // Çerçeve: koyu dış çizgi + tipin açık rengi.
        var loop = new Vector2[shape.Length + 1];
        shape.CopyTo(loop, 0);
        loop[shape.Length] = shape[0];
        float w = Mathf.Max(3f, r * 0.11f);
        ci.DrawPolyline(loop, new Color(0.03f, 0.03f, 0.06f, 0.9f * alpha), w + Mathf.Max(2f, r * 0.05f), true);
        ci.DrawPolyline(loop, new Color(col.Lightened(dim ? 0.22f : 0.45f), alpha), w, true);
        if (type == "parti_buff") // iki halka: iyileştirmenin tek halkasından ayrılsın
            ci.DrawArc(c, r * 0.74f, 0, Mathf.Tau, 40, new Color(col.Lightened(0.55f), 0.9f * alpha), Mathf.Max(2f, r * 0.06f), true);

        // Güç çentikleri: alt kenarda 1-3.
        if (tier > 0 && !dim)
        {
            float bw = r * 0.15f, bh = r * 0.2f, gap = r * 0.08f;
            float total = 3 * bw + 2 * gap;
            float y = c.Y + r * (type == "savunma" ? 0.5f : 0.6f);
            for (int i = 0; i < 3; i++)
            {
                var br = new Rect2(c.X - total / 2 + i * (bw + gap), y - bh / 2, bw, bh);
                ci.DrawRect(br.Grow(Mathf.Max(1.5f, r * 0.035f)), new Color(0.03f, 0.03f, 0.06f, 0.85f * alpha));
                ci.DrawRect(br, i < tier ? new Color(1f, 0.97f, 0.88f, alpha) : new Color(1, 1, 1, 0.18f * alpha));
            }
        }
    }

    /// Bekleme: çerçevenin içinde saat yönünde azalan karanlık dilim. left: kalan oran (0..1).
    public static void Cooldown(CanvasItem ci, Vector2 c, float r, string type, float left)
    {
        if (left <= 0) return;
        var shape = Shape(type, c, r * 0.98f);
        int n = 40;
        var pie = new Vector2[n + 2];
        pie[0] = c;
        for (int i = 0; i <= n; i++)
        {
            float a = -Mathf.Pi / 2 + Mathf.Tau * left * i / n;
            pie[i + 1] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r * 1.6f;
        }
        var dark = new Color(0, 0, 0, 0.62f);
        if (left >= 0.999f) ci.DrawColoredPolygon(shape, dark);
        else
            foreach (var piece in Geometry2D.IntersectPolygons(shape, pie))
                ci.DrawColoredPolygon(piece, dark);
        ci.DrawColoredPolygon(shape, new Color(0, 0, 0, 0.18f));
    }

    /// Çerçeveyi verilen renkle yeniden çizer (MP yetmiyor: kırmızı).
    public static void Outline(CanvasItem ci, Vector2 c, float r, string type, Color col, float width)
    {
        var shape = Shape(type, c, r);
        var loop = new Vector2[shape.Length + 1];
        shape.CopyTo(loop, 0);
        loop[shape.Length] = shape[0];
        ci.DrawPolyline(loop, col, width, true);
    }

    /// Uzun basınca açılan kutunun ve Yetenekler penceresinin tek cümlelik etkisi.
    public static string EffectLine(SkillDef sk)
    {
        if (sk.Multiplier > 0)
        {
            // İyileştirme şifa gücüyle (eşya saldırısı + Zekâ × 2), hasar saldırıyla.
            string s = (sk.Kind == "iyilestirme" ? "Şifa gücü × " : "Saldırı × ") + Num(sk.Multiplier);
            if (sk.PvpMultiplier > 0) s += " (oyunculara × " + Num(sk.PvpMultiplier) + ")";
            if (sk.ArrowCount > 1) s = $"{sk.ArrowCount} ok, ok başına " + s.Replace("Saldırı ×", "saldırı ×") + $" · {Num(sk.FanAngle)}° yelpaze";
            return s;
        }
        string d = sk.Description ?? "";
        int dot = d.IndexOf(". ");
        return dot > 0 ? d.Substring(0, dot + 1) : d;
    }

    static readonly System.Globalization.CultureInfo Tr = new("tr-TR");
    static string Num(float v) => v.ToString("0.##", Tr);

    /// Güç çentiğinin anlamı.
    public static string TierName(int tier) => tier switch
    {
        1 => "düşük",
        2 => "orta",
        3 => "yüksek",
        _ => "",
    };
}
