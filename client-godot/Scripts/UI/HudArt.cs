// Oyun içi arayüzün çizimleri: ikonlar (skill, menü, iksir), sınıf portresi, altın çerçeveler.
// Hepsi koddan, basit şekillerle çizilir; dışarıdan resim dosyası kullanılmaz.
// Koordinatlar: ikon merkezi c, boyu s (ikon yaklaşık s × s kareye sığar).

using System;
using Godot;
using Mmo.Net.Proto;

public static partial class HudArt
{
    public static readonly Color Gold = new Color(0.93f, 0.76f, 0.38f);
    public static readonly Color GoldDark = new Color(0.52f, 0.37f, 0.14f);
    public static readonly Color Navy = new Color(0.07f, 0.09f, 0.16f);
    public static readonly Color NavyLight = new Color(0.16f, 0.21f, 0.34f);

    // ---------------- Yardımcılar ----------------

    /// Birim koordinatlı (-1..1) noktaları döndürüp ölçekleyerek çokgen çizer.
    /// Döndürülmüş elips (peri kanadı).
    static void WingShape(CanvasItem ci, Vector2 c, float rx, float ry, float rotDeg, Color col)
    {
        var pts = new Vector2[20];
        float r = Mathf.DegToRad(rotDeg);
        for (int i = 0; i < pts.Length; i++)
        {
            float a = Mathf.Tau * i / pts.Length;
            pts[i] = c + new Vector2(Mathf.Cos(a) * rx, Mathf.Sin(a) * ry).Rotated(r);
        }
        ci.DrawColoredPolygon(pts, col);
    }

    static void Poly(CanvasItem ci, Vector2 c, float s, float rotDeg, Color col, params float[] xy)
    {
        var pts = new Vector2[xy.Length / 2];
        float a = Mathf.DegToRad(rotDeg), cs = Mathf.Cos(a), sn = Mathf.Sin(a), h = s / 2;
        for (int i = 0; i < pts.Length; i++)
        {
            float x = xy[i * 2], y = xy[i * 2 + 1];
            pts[i] = c + new Vector2(x * cs - y * sn, x * sn + y * cs) * h;
        }
        ci.DrawColoredPolygon(pts, col);
    }

    static Vector2 Rot(Vector2 c, float s, float rotDeg, float x, float y)
    {
        float a = Mathf.DegToRad(rotDeg);
        return c + new Vector2(x * Mathf.Cos(a) - y * Mathf.Sin(a), x * Mathf.Sin(a) + y * Mathf.Cos(a)) * s / 2;
    }

    /// Merkezden kenara renk geçişli daire (ışık sol üstten gelir).
    public static void Orb(CanvasItem ci, Vector2 c, float r, Color edge, Color mid, int steps = 10)
    {
        for (int i = 0; i < steps; i++)
        {
            float t = (float)i / (steps - 1);
            var off = new Vector2(-0.18f, -0.22f) * r * t;
            ci.DrawCircle(c + off, r * (1 - 0.8f * t), edge.Lerp(mid, t));
        }
    }

    /// Altın halka: koyu dış çizgi, parlak iç çizgi.
    public static void GoldRing(CanvasItem ci, Vector2 c, float r, float w, float alpha = 1f)
    {
        ci.DrawArc(c, r, 0, Mathf.Tau, 64, new Color(GoldDark, alpha), w, true);
        ci.DrawArc(c, r - w * 0.15f, -2.4f, -0.4f, 24, new Color(1f, 0.93f, 0.7f, 0.85f * alpha), w * 0.45f, true);
        ci.DrawArc(c, r - w * 0.1f, 0, Mathf.Tau, 64, new Color(Gold, 0.75f * alpha), w * 0.55f, true);
    }

    /// Ortalanmış, dış çizgili yazı.
    public static void Text(CanvasItem ci, string text, Vector2 center, int fs, Color col, int outline = 6)
    {
        var font = UiYazi.Kalin;
        var lines = text.Split('\n');
        float lh = fs * 1.1f;
        float y = center.Y - lh * (lines.Length - 1) / 2 + fs * 0.35f;
        foreach (var line in lines)
        {
            float w = font.GetStringSize(line, HorizontalAlignment.Left, -1, fs).X;
            var p = new Vector2(center.X - w / 2, y);
            if (outline > 0) ci.DrawStringOutline(font, p, line, HorizontalAlignment.Left, -1, fs, outline, new Color(0, 0, 0, 0.85f));
            ci.DrawString(font, p, line, HorizontalAlignment.Left, -1, fs, col);
            y += lh;
        }
    }

    public static void RoundRect(CanvasItem ci, Rect2 r, Color bg, int radius, Color? border = null, int borderW = 2)
    {
        var sb = new StyleBoxFlat { BgColor = bg, AntiAliasing = true };
        sb.SetCornerRadiusAll(radius);
        if (border.HasValue)
        {
            sb.BorderColor = border.Value;
            sb.SetBorderWidthAll(borderW);
        }
        ci.DrawStyleBox(sb, r);
    }

    /// Paneller: oyunun üstünde duranlar yarı saydam ve ince altın kenarlı, opak olanlar (0,9 ve üstü) pencere çerçeveli.
    public static StyleBox PanelBox(int padding = 16, float alpha = 0.62f) =>
        alpha >= 0.9f ? UiDoku.Pencere(padding + 10) : UiDoku.Hud(padding, alpha);

    /// Koyu, ince altın kenarlı düz kutu (rengi ve kenarı sonradan değişen yerler).
    public static StyleBoxFlat DuzKutu(int padding = 16, float alpha = 0.62f, int radius = 22)
    {
        var b = new StyleBoxFlat
        {
            BgColor = new Color(Navy, alpha),
            BorderColor = new Color(Gold, 0.45f),
            AntiAliasing = true,
        };
        b.SetBorderWidthAll(2);
        b.SetCornerRadiusAll(radius);
        b.ContentMarginLeft = b.ContentMarginRight = b.ContentMarginTop = b.ContentMarginBottom = padding;
        return b;
    }

    // ---------------- Portre ----------------

    public static string ClassIcon(CharacterClass c) => c switch
    {
        CharacterClass.ClassWarrior => "kilic",
        CharacterClass.ClassRogue => "hancer",
        CharacterClass.ClassMage => "asa",
        CharacterClass.ClassPriest => "kutsal",
        _ => "kisi",
    };

    /// Yuvarlak sınıf portresi ve sağ altta seviye rozeti.
    public static void Portrait(CanvasItem ci, Vector2 c, float r, CharacterClass cls, int level)
    {
        var cc = GameTexts.ClassColor(cls);
        ci.DrawCircle(c + new Vector2(0, r * 0.06f), r * 1.02f, new Color(0, 0, 0, 0.45f));
        Orb(ci, c, r * 0.94f, cc.Darkened(0.75f), cc.Darkened(0.15f), 12);
        Icon(ci, ClassIcon(cls), c + new Vector2(0, r * 0.04f), r * 1.15f, new Color(1f, 0.97f, 0.9f), shadow: true);
        GoldRing(ci, c, r, Mathf.Max(4, r * 0.1f));
        if (level <= 0) return;
        var bc = c + new Vector2(r * 0.72f, r * 0.72f);
        float br = r * 0.36f;
        ci.DrawCircle(bc, br, Navy);
        GoldRing(ci, bc, br, Mathf.Max(3, br * 0.18f));
        Text(ci, level.ToString(), bc, (int)(br * (level >= 100 ? 0.8f : 1.0f)), Colors.White, 4);
    }

    // ---------------- Skill ikonları ----------------

    /// Skill'in ikon anahtarı: "skill:<kod>" (SkillArt şablonuyla çizilir; tipi, sembolü ve gücü sunucudan gelir).
    /// Eski sunucu ikon bilgisi göndermezse genel kılıç ikonu.
    public static string SkillIcon(SkillDef sk) => SkillArt.Has(sk) ? "skill:" + sk.Id : "darbe";

    public static bool IsSkillKey(string key) => key != null && key.StartsWith("skill:");

    /// "skill:<kod>" anahtarının skill'i (değilse null).
    public static SkillDef SkillOfKey(string key) => IsSkillKey(key) ? GameDB.Skill(key.Substring(6)) : null;

    /// Yuva ikonu: skill ise şablon (kendi çerçevesiyle), değilse lacivert küre + ikon + altın halka.
    public static void SlotIcon(CanvasItem ci, string key, Vector2 c, float r, bool locked, bool item, float alpha = 1f)
    {
        var sk = SkillOfKey(key);
        if (sk != null)
        {
            SkillArt.Tile(ci, c, r * 0.95f, sk, locked, alpha);
            return;
        }
        ci.DrawCircle(c + new Vector2(0, r * 0.06f), r * 1.02f, new Color(0, 0, 0, 0.45f * alpha));
        Orb(ci, c, r, Navy, item ? new Color(0.22f, 0.2f, 0.26f) : NavyLight, 8);
        var ic = locked ? new Color(0.6f, 0.6f, 0.65f, 0.5f * alpha) : new Color(1, 1, 1, alpha);
        Icon(ci, key, c, r * 1.05f, ic, shadow: true, mono: locked);
        ci.DrawArc(c, r, 0, Mathf.Tau, 56, new Color(GoldDark, 0.9f * alpha), Mathf.Max(4, r * 0.08f), true);
        ci.DrawArc(c, r - 1, 0, Mathf.Tau, 56, new Color(Gold, 0.8f * alpha), Mathf.Max(2, r * 0.035f), true);
    }

    /// İkon çizer. col: tek renkli ikonların rengi; renkli ikonlar (ateş, buz...) kendi rengini kullanır
    /// ama col'un saydamlığını alır. shadow: arkasına koyu gölge.
    public static void Icon(CanvasItem ci, string key, Vector2 c, float s, Color col, bool shadow = false, bool mono = false)
    {
        if (SkillOfKey(key) is SkillDef sk)
        {
            SkillArt.Tile(ci, c, s * 0.47f, sk, mono, col.A);
            return;
        }
        if (shadow) DrawIcon(ci, key, c + new Vector2(s * 0.03f, s * 0.04f), s, new Color(0, 0, 0, 0.55f * col.A), true);
        DrawIcon(ci, key, c, s, col, mono);
    }

    static Color Tint(Color own, Color col, bool mono) => mono ? col : new Color(own, own.A * col.A);

    static void DrawIcon(CanvasItem ci, string key, Vector2 c, float s, Color col, bool mono)
    {
        switch (key)
        {
            case "kilic": Sword(ci, c, s, -45, 1f, Tint(new Color(0.9f, 0.93f, 1f), col, mono), Tint(Gold, col, mono)); break;
            case "hancer": Sword(ci, c, s * 0.82f, -45, 0.62f, Tint(new Color(0.85f, 0.95f, 0.9f), col, mono), Tint(new Color(0.55f, 0.85f, 0.5f), col, mono)); break;
            case "darbe":
                Burst(ci, c + new Vector2(s * 0.12f, -s * 0.12f), s * 0.62f, 8, Tint(new Color(1f, 0.6f, 0.2f), col, mono));
                Sword(ci, c, s, -45, 1f, Tint(new Color(0.92f, 0.94f, 1f), col, mono), Tint(Gold, col, mono));
                break;
            case "yarma":
                ci.DrawArc(c + new Vector2(0, s * 0.05f), s * 0.38f, Mathf.Pi * 0.95f, Mathf.Pi * 2.05f, 24, Tint(new Color(1f, 0.75f, 0.35f, 0.9f), col, mono), s * 0.09f, true);
                ci.DrawArc(c + new Vector2(0, s * 0.05f), s * 0.28f, Mathf.Pi * 1.1f, Mathf.Pi * 1.9f, 20, Tint(new Color(1f, 0.9f, 0.6f, 0.7f), col, mono), s * 0.05f, true);
                Sword(ci, c + new Vector2(0, s * 0.08f), s * 0.8f, -90, 1f, Tint(new Color(0.92f, 0.94f, 1f), col, mono), Tint(Gold, col, mono));
                break;
            case "yildiz": Star(ci, c, s * 0.9f, Tint(new Color(1f, 0.82f, 0.3f), col, mono), Tint(new Color(1f, 0.95f, 0.7f), col, mono)); break;
            case "zehir":
                Drop(ci, c + new Vector2(0, s * 0.04f), s * 0.8f, Tint(new Color(0.35f, 0.8f, 0.3f), col, mono));
                ci.DrawCircle(c + new Vector2(-s * 0.1f, s * 0.12f), s * 0.07f, Tint(new Color(0.85f, 1f, 0.7f, 0.8f), col, mono));
                break;
            case "golge":
                ci.DrawCircle(c, s * 0.38f, Tint(new Color(0.62f, 0.45f, 0.95f), col, mono));
                ci.DrawCircle(c + new Vector2(s * 0.16f, -s * 0.1f), s * 0.33f, mono ? new Color(0, 0, 0, 0) : new Color(0.08f, 0.06f, 0.16f, col.A));
                Sword(ci, c + new Vector2(s * 0.08f, s * 0.05f), s * 0.6f, -45, 0.62f, Tint(new Color(0.85f, 0.8f, 1f), col, mono), Tint(new Color(0.6f, 0.45f, 0.95f), col, mono));
                break;
            case "ates": Flame(ci, c, s, Tint(new Color(0.95f, 0.35f, 0.1f), col, mono), Tint(new Color(1f, 0.85f, 0.3f), col, mono)); break;
            case "alev_yagmuru":
                Flame(ci, c + new Vector2(-s * 0.24f, -s * 0.16f), s * 0.5f, Tint(new Color(0.95f, 0.35f, 0.1f), col, mono), Tint(new Color(1f, 0.85f, 0.3f), col, mono));
                Flame(ci, c + new Vector2(s * 0.24f, -s * 0.16f), s * 0.5f, Tint(new Color(0.95f, 0.35f, 0.1f), col, mono), Tint(new Color(1f, 0.85f, 0.3f), col, mono));
                Flame(ci, c + new Vector2(0, s * 0.16f), s * 0.6f, Tint(new Color(0.95f, 0.35f, 0.1f), col, mono), Tint(new Color(1f, 0.85f, 0.3f), col, mono));
                break;
            case "buz":
                Poly(ci, c, s, 0, Tint(new Color(0.55f, 0.85f, 1f), col, mono), 0, -0.95f, 0.22f, -0.1f, 0, 0.95f, -0.22f, -0.1f);
                Poly(ci, c + new Vector2(-s * 0.26f, s * 0.12f), s * 0.6f, -30, Tint(new Color(0.75f, 0.93f, 1f), col, mono), 0, -0.9f, 0.22f, 0, 0, 0.9f, -0.22f, 0);
                Poly(ci, c + new Vector2(s * 0.26f, s * 0.12f), s * 0.6f, 30, Tint(new Color(0.75f, 0.93f, 1f), col, mono), 0, -0.9f, 0.22f, 0, 0, 0.9f, -0.22f, 0);
                Poly(ci, c, s, 0, Tint(new Color(1f, 1f, 1f, 0.6f), col, mono), 0, -0.85f, 0.08f, -0.1f, 0, 0.6f);
                break;
            case "sifa": Cross(ci, c, s * 0.8f, Tint(new Color(0.4f, 0.9f, 0.45f), col, mono), Tint(new Color(0.85f, 1f, 0.85f), col, mono)); break;
            case "toplu_sifa":
                ci.DrawArc(c, s * 0.44f, 0, Mathf.Tau, 40, Tint(new Color(0.5f, 0.95f, 0.55f, 0.75f), col, mono), s * 0.05f, true);
                Cross(ci, c, s * 0.62f, Tint(new Color(0.4f, 0.9f, 0.45f), col, mono), Tint(new Color(0.85f, 1f, 0.85f), col, mono));
                break;
            case "kutsal": Sun(ci, c, s, Tint(new Color(1f, 0.86f, 0.4f), col, mono), Tint(new Color(1f, 0.98f, 0.85f), col, mono)); break;
            case "asa":
                ci.DrawLine(c + new Vector2(-s * 0.3f, s * 0.42f), c + new Vector2(s * 0.14f, -s * 0.2f), Tint(new Color(0.7f, 0.5f, 0.3f), col, mono), s * 0.08f, true);
                ci.DrawCircle(c + new Vector2(s * 0.2f, -s * 0.28f), s * 0.17f, Tint(new Color(0.45f, 0.75f, 1f), col, mono));
                ci.DrawCircle(c + new Vector2(s * 0.16f, -s * 0.32f), s * 0.06f, Tint(new Color(1f, 1f, 1f, 0.8f), col, mono));
                break;
            case "iksir_can": Potion(ci, c, s, Tint(new Color(0.9f, 0.2f, 0.25f), col, mono), col, mono); break;
            case "iksir_mana": Potion(ci, c, s, Tint(new Color(0.25f, 0.45f, 0.95f), col, mono), col, mono); break;

            // ---- tek renkli arayüz ikonları ----
            case "canta":
                Poly(ci, c, s, 0, col, -0.62f, -0.2f, 0.62f, -0.2f, 0.72f, 0.82f, -0.72f, 0.82f);
                ci.DrawArc(c + new Vector2(0, -s * 0.12f), s * 0.2f, Mathf.Pi, Mathf.Tau, 16, col, s * 0.07f, true);
                ci.DrawRect(new Rect2(c + new Vector2(-s * 0.36f, -s * 0.12f), new Vector2(s * 0.72f, s * 0.05f)), new Color(0, 0, 0, 0.35f * col.A));
                ci.DrawRect(new Rect2(c + new Vector2(-s * 0.07f, -s * 0.02f), new Vector2(s * 0.14f, s * 0.12f)), new Color(0, 0, 0, 0.35f * col.A));
                break;
            case "kisi":
                ci.DrawCircle(c + new Vector2(0, -s * 0.2f), s * 0.2f, col);
                Poly(ci, c, s, 0, col, -0.7f, 0.85f, -0.62f, 0.3f, -0.35f, 0.1f, 0.35f, 0.1f, 0.62f, 0.3f, 0.7f, 0.85f);
                break;
            case "menu":
                for (int i = 0; i < 4; i++)
                {
                    var o = new Vector2(i % 2 == 0 ? -1 : 1, i < 2 ? -1 : 1) * s * 0.17f;
                    ci.DrawRect(new Rect2(c + o - Vector2.One * s * 0.13f, Vector2.One * s * 0.26f), col);
                }
                break;
            case "pazar":
                Poly(ci, c, s, 0, col, -0.8f, -0.25f, -0.6f, -0.75f, 0.6f, -0.75f, 0.8f, -0.25f);
                for (int i = 0; i < 4; i++)
                    ci.DrawCircle(c + new Vector2((-0.6f + i * 0.4f) * s / 2, -s * 0.12f), s * 0.1f, col);
                ci.DrawRect(new Rect2(c + new Vector2(-s * 0.33f, -s * 0.02f), new Vector2(s * 0.08f, s * 0.42f)), col);
                ci.DrawRect(new Rect2(c + new Vector2(s * 0.25f, -s * 0.02f), new Vector2(s * 0.08f, s * 0.42f)), col);
                ci.DrawRect(new Rect2(c + new Vector2(-s * 0.42f, s * 0.32f), new Vector2(s * 0.84f, s * 0.1f)), col);
                break;
            case "cikis":
                ci.DrawPolyline(new[] { c + new Vector2(s * 0.05f, -s * 0.38f), c + new Vector2(-s * 0.35f, -s * 0.38f), c + new Vector2(-s * 0.35f, s * 0.38f), c + new Vector2(s * 0.05f, s * 0.38f) }, col, s * 0.08f, true);
                ci.DrawLine(c + new Vector2(-s * 0.1f, 0), c + new Vector2(s * 0.3f, 0), col, s * 0.09f, true);
                Poly(ci, c + new Vector2(s * 0.3f, 0), s * 0.36f, 0, col, -0.2f, -0.8f, 0.9f, 0, -0.2f, 0.8f);
                break;
            case "sehir":
                // Ev: çatı, gövde, kapı
                Poly(ci, c, s, 0, col, -0.8f, -0.05f, 0f, -0.8f, 0.8f, -0.05f);
                ci.DrawRect(new Rect2(c + new Vector2(-s * 0.3f, -s * 0.06f), new Vector2(s * 0.6f, s * 0.46f)), col);
                ci.DrawRect(new Rect2(c + new Vector2(-s * 0.08f, s * 0.12f), new Vector2(s * 0.16f, s * 0.28f)), new Color(0, 0, 0, 0.45f * col.A));
                break;
            case "degistir":
                ci.DrawArc(c, s * 0.3f, -Mathf.Pi * 0.95f, -Mathf.Pi * 0.1f, 20, col, s * 0.08f, true);
                ci.DrawArc(c, s * 0.3f, Mathf.Pi * 0.05f, Mathf.Pi * 0.9f, 20, col, s * 0.08f, true);
                Poly(ci, Rot(c, s * 0.6f, 0, 0.95f, -0.2f), s * 0.3f, 90, col, -0.9f, -0.8f, 0.9f, 0, -0.9f, 0.8f);
                Poly(ci, Rot(c, s * 0.6f, 0, -0.95f, 0.2f), s * 0.3f, -90, col, -0.9f, -0.8f, 0.9f, 0, -0.9f, 0.8f);
                break;
            case "kilit":
                ci.DrawArc(c + new Vector2(0, -s * 0.1f), s * 0.18f, Mathf.Pi, Mathf.Tau, 16, col, s * 0.08f, true);
                ci.DrawLine(c + new Vector2(-s * 0.18f, -s * 0.1f), c + new Vector2(-s * 0.18f, s * 0.02f), col, s * 0.08f);
                ci.DrawLine(c + new Vector2(s * 0.18f, -s * 0.1f), c + new Vector2(s * 0.18f, s * 0.02f), col, s * 0.08f);
                RoundRect(ci, new Rect2(c + new Vector2(-s * 0.3f, 0), new Vector2(s * 0.6f, s * 0.42f)), col, (int)(s * 0.06f));
                break;
            case "foto":
                // Fotoğraf makinesi: gövde, üstte vizör, ortada mercek
                RoundRect(ci, new Rect2(c + new Vector2(-s * 0.42f, -s * 0.22f), new Vector2(s * 0.84f, s * 0.56f)), col, (int)(s * 0.07f));
                ci.DrawRect(new Rect2(c + new Vector2(-s * 0.16f, -s * 0.34f), new Vector2(s * 0.32f, s * 0.14f)), col);
                ci.DrawCircle(c + new Vector2(0, s * 0.06f), s * 0.19f, new Color(0, 0, 0, 0.5f * col.A));
                ci.DrawCircle(c + new Vector2(0, s * 0.06f), s * 0.11f, col);
                break;
            case "ayarlar":
                for (int i = 0; i < 8; i++)
                    Poly(ci, c, s, i * 45, col, -0.13f, -0.82f, 0.13f, -0.82f, 0.16f, -0.5f, -0.16f, -0.5f);
                ci.DrawArc(c, s * 0.27f, 0, Mathf.Tau, 32, col, s * 0.16f, true);
                break;
            case "gorev":
                RoundRect(ci, new Rect2(c + new Vector2(-s * 0.32f, -s * 0.4f), new Vector2(s * 0.64f, s * 0.8f)), col, (int)(s * 0.05f));
                for (int i = 0; i < 3; i++)
                    ci.DrawRect(new Rect2(c + new Vector2(-s * 0.2f, -s * 0.22f + i * s * 0.17f), new Vector2(s * 0.4f, s * 0.05f)), new Color(0, 0, 0, 0.5f * col.A));
                ci.DrawCircle(c + new Vector2(s * 0.3f, s * 0.36f), s * 0.14f, col);
                Text(ci, "!", c + new Vector2(s * 0.3f, s * 0.35f), (int)(s * 0.24f), new Color(0, 0, 0, 0.8f * col.A), 0);
                break;
            case "klan":
                Poly(ci, c, s, 0, col, -0.7f, -0.75f, 0.7f, -0.75f, 0.7f, 0f, 0f, 0.85f, -0.7f, 0f);
                Poly(ci, c, s * 0.55f, 0, new Color(0, 0, 0, 0.35f * col.A), -0.7f, -0.75f, 0.7f, -0.75f, 0.7f, 0f, 0f, 0.85f, -0.7f, 0f);
                break;
            case "siralama":
                ci.DrawRect(new Rect2(c + new Vector2(-s * 0.4f, -s * 0.05f), new Vector2(s * 0.24f, s * 0.4f)), col);
                ci.DrawRect(new Rect2(c + new Vector2(-s * 0.12f, -s * 0.3f), new Vector2(s * 0.24f, s * 0.65f)), col);
                ci.DrawRect(new Rect2(c + new Vector2(s * 0.16f, s * 0.08f), new Vector2(s * 0.24f, s * 0.27f)), col);
                Text(ci, "1", c + new Vector2(0, -s * 0.1f), (int)(s * 0.24f), new Color(0, 0, 0, 0.6f * col.A), 0);
                break;
            case "parti":
                // Üç kişi: ortadaki önde.
                foreach (float dx in new[] { -0.3f, 0.3f })
                {
                    var sc = new Color(col, col.A * 0.65f);
                    ci.DrawCircle(c + new Vector2(s * dx, -s * 0.2f), s * 0.13f, sc);
                    Poly(ci, c + new Vector2(s * dx, -s * 0.02f), s * 0.6f, 0, sc, -0.7f, 0.85f, -0.62f, 0.3f, -0.35f, 0.1f, 0.35f, 0.1f, 0.62f, 0.3f, 0.7f, 0.85f);
                }
                ci.DrawCircle(c + new Vector2(0, -s * 0.14f), s * 0.17f, col);
                Poly(ci, c + new Vector2(0, s * 0.1f), s * 0.75f, 0, col, -0.7f, 0.85f, -0.62f, 0.3f, -0.35f, 0.1f, 0.35f, 0.1f, 0.62f, 0.3f, 0.7f, 0.85f);
                break;
            case "arkadas":
                ci.DrawCircle(c + new Vector2(s * 0.16f, -s * 0.22f), s * 0.15f, new Color(col, col.A * 0.7f));
                Poly(ci, c + new Vector2(s * 0.16f, 0), s * 0.75f, 0, new Color(col, col.A * 0.7f), -0.7f, 0.85f, -0.62f, 0.3f, -0.35f, 0.1f, 0.35f, 0.1f, 0.62f, 0.3f, 0.7f, 0.85f);
                ci.DrawCircle(c + new Vector2(-s * 0.12f, -s * 0.16f), s * 0.17f, col);
                Poly(ci, c + new Vector2(-s * 0.12f, s * 0.08f), s * 0.8f, 0, col, -0.7f, 0.85f, -0.62f, 0.3f, -0.35f, 0.1f, 0.35f, 0.1f, 0.62f, 0.3f, 0.7f, 0.85f);
                break;
            case "posta":
                // Zarf: gövde, kapak üçgeni ve mühür
                RoundRect(ci, new Rect2(c + new Vector2(-s * 0.72f, -s * 0.48f), new Vector2(s * 1.44f, s * 0.96f)), col, (int)(s * 0.06f));
                Poly(ci, c, s, 0, new Color(0, 0, 0, 0.45f * col.A), -0.72f, -0.48f, 0.72f, -0.48f, 0f, 0.12f);
                Poly(ci, c, s, 0, col, -0.6f, -0.48f, 0.6f, -0.48f, 0f, 0.02f);
                ci.DrawCircle(c + new Vector2(0, s * 0.02f), s * 0.13f, Tint(new Color(0.8f, 0.15f, 0.12f), col, mono));
                break;
            case "yetenek":
                Star(ci, c, s * 0.85f, col, col);
                break;
            case "hedef":
                // Nişangâh: halka, dört çentik ve ortada nokta (en yakın düşmanı seç)
                ci.DrawArc(c, s * 0.52f, 0, Mathf.Tau, 32, col, s * 0.1f, true);
                for (int k = 0; k < 4; k++)
                {
                    var dir = Vector2.Right.Rotated(k * Mathf.Pi / 2);
                    ci.DrawLine(c + dir * s * 0.3f, c + dir * s * 0.85f, col, s * 0.1f, true);
                }
                ci.DrawCircle(c, s * 0.12f, col);
                break;
            case "etkinlik":
                ci.DrawLine(c + new Vector2(-s * 0.3f, -s * 0.42f), c + new Vector2(-s * 0.3f, s * 0.42f), col, s * 0.07f, true);
                Poly(ci, c, s, 0, col, -0.55f, -0.8f, 0.7f, -0.55f, -0.55f, -0.05f);
                break;
            case "store":
                // Alışveriş çantası ve üstünde değerli taş (tek renkte taş, çantadan oyulmuş gibi görünür)
                Poly(ci, c, s, 0, col, -0.62f, -0.28f, 0.62f, -0.28f, 0.72f, 0.82f, -0.72f, 0.82f);
                ci.DrawArc(c + new Vector2(0, -s * 0.14f), s * 0.17f, Mathf.Pi, Mathf.Tau, 16, col, s * 0.06f, true);
                {
                    var gem = mono ? new Color(0.06f, 0.07f, 0.11f, col.A) : new Color(0.2f, 0.75f, 0.95f, col.A);
                    var facet = mono ? new Color(col, col.A * 0.45f) : new Color(0.75f, 0.95f, 1f, col.A);
                    var gc = c + new Vector2(0, s * 0.15f);
                    Poly(ci, gc, s * 0.4f, 0, gem, 0, -0.9f, 0.75f, -0.25f, 0, 0.95f, -0.75f, -0.25f);
                    Poly(ci, gc, s * 0.4f, 0, facet, 0, -0.9f, 0.3f, -0.25f, -0.3f, -0.25f);
                }
                break;
            case "cark":
                // Şans çarkı: dilimli daire, göbek ve üstte kırmızı işaretçi
                ci.DrawCircle(c + new Vector2(0, s * 0.05f), s * 0.4f, col);
                for (int k = 0; k < 8; k += 2)
                {
                    float a0 = k * Mathf.Tau / 8, a1 = a0 + Mathf.Tau / 8;
                    Poly(ci, c + new Vector2(0, s * 0.05f), s * 0.7f, 0, new Color(0, 0, 0, 0.4f * col.A), 0, 0, Mathf.Cos(a0), Mathf.Sin(a0),
                        Mathf.Cos((a0 + a1) / 2), Mathf.Sin((a0 + a1) / 2), Mathf.Cos(a1), Mathf.Sin(a1));
                }
                ci.DrawCircle(c + new Vector2(0, s * 0.05f), s * 0.07f, col);
                Poly(ci, c, s, 0, new Color(0.9f, 0.25f, 0.2f, col.A), -0.18f, -0.92f, 0.18f, -0.92f, 0f, -0.55f);
                break;
            case "ors":
                // Örs ve çekiç
                Poly(ci, c, s, 0, col, -0.75f, 0.1f, 0.75f, 0.1f, 0.45f, 0.35f, 0.25f, 0.35f, 0.3f, 0.7f, -0.3f, 0.7f, -0.25f, 0.35f, -0.45f, 0.35f);
                Poly(ci, c, s, 0, col, -0.75f, 0.1f, -0.95f, -0.05f, -0.75f, -0.05f);
                ci.DrawLine(c + new Vector2(-s * 0.05f, -s * 0.05f), c + new Vector2(s * 0.3f, -s * 0.42f), col, s * 0.07f, true);
                Poly(ci, c + new Vector2(-s * 0.08f, -s * 0.3f), s * 0.5f, -45, col, -0.6f, -0.25f, 0.6f, -0.25f, 0.6f, 0.25f, -0.6f, 0.25f);
                break;
            case "harita":
                // Katlanmış harita ve üstünde konum iğnesi
                Poly(ci, c, s, 0, col, -0.8f, -0.6f, -0.28f, -0.78f, -0.28f, 0.62f, -0.8f, 0.8f);
                Poly(ci, c, s, 0, new Color(col, col.A * 0.75f), -0.22f, -0.78f, 0.25f, -0.6f, 0.25f, 0.8f, -0.22f, 0.62f);
                Poly(ci, c, s, 0, col, 0.31f, -0.6f, 0.8f, -0.78f, 0.8f, 0.62f, 0.31f, 0.8f);
                ci.DrawCircle(c + new Vector2(s * 0.02f, -s * 0.12f), s * 0.16f, new Color(0.9f, 0.25f, 0.2f, col.A));
                Poly(ci, c + new Vector2(s * 0.02f, -s * 0.12f), s * 0.32f, 0, new Color(0.9f, 0.25f, 0.2f, col.A), -0.45f, 0.2f, 0.45f, 0.2f, 0, 1.0f);
                ci.DrawCircle(c + new Vector2(s * 0.02f, -s * 0.12f), s * 0.06f, new Color(1, 1, 1, col.A));
                break;
            case "binek":
                // At başı (sola bakan): boyun, alın, burun; koyu yele ve göz
                Poly(ci, c, s, 0, col, 0.1f, -0.85f, 0.25f, -0.6f, 0.55f, -0.4f, 0.75f, 0.15f, 0.7f, 0.85f, 0.05f, 0.85f,
                    0f, 0.25f, -0.35f, 0.25f, -0.7f, 0.15f, -0.78f, -0.05f, -0.4f, -0.45f, -0.05f, -0.62f);
                Poly(ci, c, s, 0, new Color(0, 0, 0, 0.35f * col.A), 0.25f, -0.6f, 0.55f, -0.4f, 0.75f, 0.15f, 0.7f, 0.6f, 0.52f, 0.1f, 0.35f, -0.35f);
                ci.DrawCircle(c + new Vector2(-s * 0.1f, -s * 0.15f), s * 0.05f, new Color(0, 0, 0, 0.7f * col.A));
                ci.DrawCircle(c + new Vector2(-s * 0.33f, s * 0.04f), s * 0.03f, new Color(0, 0, 0, 0.5f * col.A));
                break;
            case "peri":
            {
                // Peri: iki çift yarı saydam kanat, parlayan küçük gövde, baş ve ışık tozu.
                var wing = Tint(new Color(0.7f, 0.92f, 1f, 0.75f), col, mono);
                var wing2 = Tint(new Color(0.95f, 0.75f, 1f, 0.7f), col, mono);
                for (int side = -1; side <= 1; side += 2)
                {
                    WingShape(ci, c + new Vector2(side * s * 0.24f, -s * 0.14f), s * 0.3f, s * 0.17f, side * -35f, wing);
                    WingShape(ci, c + new Vector2(side * s * 0.19f, s * 0.12f), s * 0.2f, s * 0.11f, side * 35f, wing2);
                }
                ci.DrawCircle(c, s * 0.2f, Tint(new Color(1f, 0.95f, 0.7f, 0.25f), col, mono));
                Poly(ci, c, s, 0, Tint(new Color(0.55f, 0.85f, 1f), col, mono), 0f, -0.08f, 0.14f, 0.36f, -0.14f, 0.36f);
                ci.DrawCircle(c + new Vector2(0, -s * 0.16f), s * 0.1f, Tint(new Color(1f, 0.9f, 0.8f), col, mono));
                ci.DrawCircle(c + new Vector2(0, -s * 0.21f), s * 0.07f, Tint(new Color(1f, 0.82f, 0.4f), col, mono));
                foreach (var (dx, dy, r) in new[] { (0.36f, -0.38f, 0.035f), (-0.4f, 0.3f, 0.03f), (0.3f, 0.36f, 0.025f) })
                    ci.DrawCircle(c + new Vector2(dx * s, dy * s), r * s, Tint(new Color(1f, 1f, 0.85f), col, mono));
                break;
            }
            case "kapat":
                ci.DrawLine(c + new Vector2(-s * 0.28f, -s * 0.28f), c + new Vector2(s * 0.28f, s * 0.28f), col, s * 0.1f, true);
                ci.DrawLine(c + new Vector2(s * 0.28f, -s * 0.28f), c + new Vector2(-s * 0.28f, s * 0.28f), col, s * 0.1f, true);
                break;
            default:
                if (DrawBuffIcon(ci, key, c, s, col, mono)) break;
                ci.DrawCircle(c, s * 0.3f, col);
                break;
        }
    }

    // ---------------- Şekiller ----------------

    /// Kılıç: rot ucun baktığı açı (-45 sağ üst, -90 yukarı). bladeLen: 1 tam boy, küçükse hançer.
    static void Sword(CanvasItem ci, Vector2 c, float s, float rot, float bladeLen, Color blade, Color hilt)
    {
        float r = rot + 270; // çizimde uç -x yönünde; (r - 90) = rot + 180
        float top = -0.95f + (1 - bladeLen) * 0.9f;
        // Bıçak (u: sap yönü aşağı)
        Poly(ci, c, s, r - 90, blade, top, 0, top + 0.15f, -0.11f, 0.38f, -0.11f, 0.38f, 0.11f, top + 0.15f, 0.11f);
        Poly(ci, c, s, r - 90, new Color(1, 1, 1, 0.45f * blade.A), top + 0.12f, 0, 0.36f, -0.03f, 0.36f, 0);
        // Balçak, sap, topuz
        Poly(ci, c, s, r - 90, hilt, 0.38f, -0.32f, 0.48f, -0.32f, 0.48f, 0.32f, 0.38f, 0.32f);
        Poly(ci, c, s, r - 90, hilt.Darkened(0.35f), 0.48f, -0.06f, 0.8f, -0.06f, 0.8f, 0.06f, 0.48f, 0.06f);
        ci.DrawCircle(Rot(c, s, r - 90, 0.86f, 0), s * 0.06f, hilt);
    }

    static void Flame(CanvasItem ci, Vector2 c, float s, Color outer, Color inner)
    {
        Poly(ci, c, s, 0, outer, 0, -0.95f, 0.3f, -0.45f, 0.55f, -0.1f, 0.6f, 0.35f, 0.4f, 0.75f, 0, 0.9f, -0.4f, 0.75f, -0.6f, 0.35f, -0.5f, -0.05f, -0.3f, 0.15f, -0.2f, -0.3f);
        Poly(ci, c, s, 0, inner, 0.02f, -0.3f, 0.25f, 0.1f, 0.32f, 0.45f, 0.15f, 0.72f, -0.15f, 0.72f, -0.32f, 0.45f, -0.22f, 0.12f);
    }

    static void Cross(CanvasItem ci, Vector2 c, float s, Color col, Color hi)
    {
        float a = s * 0.18f, b = s * 0.5f;
        ci.DrawRect(new Rect2(c.X - a, c.Y - b, a * 2, b * 2), col);
        ci.DrawRect(new Rect2(c.X - b, c.Y - a, b * 2, a * 2), col);
        ci.DrawRect(new Rect2(c.X - a * 0.4f, c.Y - b * 0.85f, a * 0.8f, b * 1.7f), new Color(hi, hi.A * 0.5f));
    }

    static void Star(CanvasItem ci, Vector2 c, float s, Color col, Color hi)
    {
        var pts = new Vector2[10];
        for (int i = 0; i < 10; i++)
        {
            float a = -Mathf.Pi / 2 + i * Mathf.Pi / 5;
            float rr = (i % 2 == 0 ? 0.5f : 0.21f) * s;
            pts[i] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rr;
        }
        ci.DrawColoredPolygon(pts, col);
        ci.DrawCircle(c, s * 0.1f, new Color(hi, hi.A * 0.7f));
    }

    static void Burst(CanvasItem ci, Vector2 c, float s, int n, Color col)
    {
        var pts = new Vector2[n * 2];
        for (int i = 0; i < n * 2; i++)
        {
            float a = i * Mathf.Pi / n;
            float rr = (i % 2 == 0 ? 0.5f : 0.25f) * s;
            pts[i] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rr;
        }
        ci.DrawColoredPolygon(pts, col);
    }

    static void Sun(CanvasItem ci, Vector2 c, float s, Color col, Color hi)
    {
        for (int i = 0; i < 12; i++)
            Poly(ci, c, s, i * 30, new Color(col, col.A * (i % 2 == 0 ? 1f : 0.7f)), -0.08f, -0.5f, 0, (i % 2 == 0 ? -0.92f : -0.75f), 0.08f, -0.5f);
        ci.DrawCircle(c, s * 0.27f, col);
        ci.DrawCircle(c, s * 0.18f, hi);
    }

    static void Drop(CanvasItem ci, Vector2 c, float s, Color col)
    {
        ci.DrawCircle(c + new Vector2(0, s * 0.15f), s * 0.3f, col);
        Poly(ci, c, s, 0, col, 0, -0.85f, 0.52f, 0.2f, -0.52f, 0.2f);
    }

    static void Potion(CanvasItem ci, Vector2 c, float s, Color liquid, Color col, bool mono)
    {
        var glass = mono ? col : new Color(0.85f, 0.9f, 1f, 0.9f * col.A);
        ci.DrawCircle(c + new Vector2(0, s * 0.14f), s * 0.33f, glass);
        ci.DrawCircle(c + new Vector2(0, s * 0.14f), s * 0.28f, liquid);
        ci.DrawRect(new Rect2(c + new Vector2(-s * 0.1f, -s * 0.36f), new Vector2(s * 0.2f, s * 0.24f)), glass);
        ci.DrawRect(new Rect2(c + new Vector2(-s * 0.13f, -s * 0.44f), new Vector2(s * 0.26f, s * 0.1f)), mono ? col : new Color(0.6f, 0.42f, 0.25f, col.A));
        ci.DrawCircle(c + new Vector2(-s * 0.1f, s * 0.05f), s * 0.07f, new Color(1, 1, 1, 0.55f * col.A));
    }
}
