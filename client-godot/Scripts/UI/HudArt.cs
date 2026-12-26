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
    public static void Orb(CanvasItem ci, Vector2 c, float r, Color edge, Color mid)
    {
        Daire(ci, "daire", c, r, edge);
        Daire(ci, "daire_isik", c, r, new Color(mid, edge.A));
    }

    /// Kabarık altın halka; dış kenarı r'de. kalin: Saldır düğmesinin geniş çerçevesi.
    public static void GoldRing(CanvasItem ci, Vector2 c, float r, float alpha = 1f, bool kalin = false) =>
        Daire(ci, kalin ? "halka_kalin" : "halka", c, r, new Color(1, 1, 1, alpha));

    /// Yuvarlak düğme dokuları (tools/arayuz/doku_uret.py, daire): 256 px, dairenin yarıçapı 126 px.
    public static void Daire(CanvasItem ci, string ad, Vector2 c, float r, Color renk)
    {
        if (!_daire.TryGetValue(ad, out var t)) _daire[ad] = t = UiDoku.Resim(ad);
        if (ci.TextureFilter != CanvasItem.TextureFilterEnum.LinearWithMipmaps) ci.TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps;
        float y = r * 128f / 126f;
        ci.DrawTextureRect(t, new Rect2(c.X - y, c.Y - y, 2 * y, 2 * y), false, renk);
    }

    static readonly System.Collections.Generic.Dictionary<string, Texture2D> _daire = new();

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
    /// yuz verilirse simge yerine o resim (YuzPortre) dairenin içinde görünür.
    public static void Portrait(CanvasItem ci, Vector2 c, float r, CharacterClass cls, int level, Texture2D yuz = null)
    {
        var cc = GameTexts.ClassColor(cls);
        ci.DrawCircle(c + new Vector2(0, r * 0.06f), r * 1.02f, new Color(0, 0, 0, 0.45f));
        Orb(ci, c, r * 0.94f, cc.Darkened(0.75f), cc.Darkened(0.15f));
        if (yuz != null) DaireResim(ci, yuz, c, r * 0.95f);
        else Icon(ci, ClassIcon(cls), c + new Vector2(0, r * 0.04f), r * 1.15f, new Color(1f, 0.97f, 0.9f), shadow: true);
        GoldRing(ci, c, r + 2);
        SeviyeRozeti(ci, c, r, level);
    }

    /// Resmi daire biçiminde keserek çizer.
    public static void DaireResim(CanvasItem ci, Texture2D t, Vector2 c, float r, Color? renk = null)
    {
        const int n = 48;
        var (nokta, uv) = (new Vector2[n], new Vector2[n]);
        for (int i = 0; i < n; i++)
        {
            var y = Vector2.FromAngle(Mathf.Tau * i / n);
            nokta[i] = c + y * r;
            uv[i] = new Vector2(0.5f, 0.5f) + y * 0.5f;
        }
        if (ci.TextureFilter != CanvasItem.TextureFilterEnum.LinearWithMipmaps) ci.TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps;
        ci.DrawColoredPolygon(nokta, renk ?? Colors.White, uv, t);
    }

    /// Portrenin sağ altındaki seviye rozeti.
    public static void SeviyeRozeti(CanvasItem ci, Vector2 c, float r, int level, Color? renk = null)
    {
        if (level <= 0) return;
        var bc = c + new Vector2(r * 0.72f, r * 0.72f);
        float br = r * 0.38f;
        ci.DrawCircle(bc, br, Navy);
        GoldRing(ci, bc, br + 1);
        Text(ci, level.ToString(), bc, (int)(br * (level >= 100 ? 0.95f : 1.15f)), renk ?? Colors.White, 4);
    }

    // ---------------- Skill ikonları ----------------

    /// Skill'in ikon anahtarı: "skill:<kod>" (SkillArt şablonuyla çizilir; tipi, sembolü ve gücü sunucudan gelir).
    /// Eski sunucu ikon bilgisi göndermezse genel kılıç ikonu.
    public static string SkillIcon(SkillDef sk) => SkillArt.Has(sk) ? "skill:" + sk.Id : "darbe";

    /// Bineğin ikonu: kuş binekte kartal başı, ötekilerde at başı.
    public static string BinekIkonu(MountDef m) => m?.Model == "kartal" ? "kus" : "binek";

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
        Orb(ci, c, r, Navy, item ? new Color(0.22f, 0.2f, 0.26f) : NavyLight);
        var ic = locked ? new Color(0.6f, 0.6f, 0.65f, 0.5f * alpha) : new Color(1, 1, 1, alpha);
        Icon(ci, key, c, r * 1.05f, ic, shadow: true, mono: locked);
        GoldRing(ci, c, r + 2, alpha);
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

    // Arayüz ikonlarının resimleri (Simgeler/arayuz, game-icons.net; yazarlar CREDITS.md'de). Burada olmayan anahtar aşağıda
    // çizgiyle çizilir. null da saklanır: olmayan dosya her karede aranmaz.
    static readonly System.Collections.Generic.Dictionary<string, Texture2D> _simge = new();
    static Texture2D Simge(string key)
    {
        if (_simge.TryGetValue(key, out var t)) return t;
        string yol = $"res://Simgeler/arayuz/{key}.svg";
        return _simge[key] = ResourceLoader.Exists(yol) ? GD.Load<Texture2D>(yol) : null;
    }

    static void DrawIcon(CanvasItem ci, string key, Vector2 c, float s, Color col, bool mono)
    {
        // Can ve mana iksiri: çantadaki şişenin kendi resmi, kendi renginde (tek renkli istenince boyanır).
        string sise = key == "iksir_can" ? "orta_can_iksiri" : key == "iksir_mana" ? "orta_mana_iksiri" : key == "kutu" ? "altin_kutu" : null;
        if ((sise != null ? GameDB.ItemIcon(sise) : Simge(key)) is Texture2D resim)
        {
            if (ci.TextureFilter != CanvasItem.TextureFilterEnum.LinearWithMipmaps) ci.TextureFilter = CanvasItem.TextureFilterEnum.LinearWithMipmaps;
            float e = s * (sise != null ? 1.15f : 1f);
            ci.DrawTextureRect(resim, new Rect2(c - Vector2.One * e / 2, Vector2.One * e), false, sise != null && !mono ? new Color(1, 1, 1, col.A) : col);
            return;
        }
        switch (key)
        {
            case "altin":   // üst üste üç para
                for (int i = 2; i >= 0; i--)
                {
                    var p = c + new Vector2((i - 1) * s * 0.22f, i == 1 ? -s * 0.14f : s * 0.08f);
                    var para = Tint(new Color(0.95f, 0.76f, 0.25f), col, mono);
                    ci.DrawCircle(p, s * 0.27f, para.Darkened(0.45f), true, -1, true);
                    ci.DrawCircle(p, s * 0.21f, para, true, -1, true);
                }
                break;
            case "elmas":   // mağaza parası: kesme taş
            {
                var tas = Tint(new Color(0.42f, 0.82f, 1f), col, mono);
                Vector2 P(float x, float y) => c + new Vector2(x, y) * s;
                Vector2 ta = P(-0.27f, -0.36f), tb = P(0.27f, -0.36f), sol = P(-0.47f, -0.08f), sag = P(0.47f, -0.08f), uc = P(0, 0.46f), ia = P(-0.17f, -0.08f), ib = P(0.17f, -0.08f), ust = P(0, -0.36f);
                ci.DrawColoredPolygon(new[] { ta, tb, sag, uc, sol }, tas);
                if (mono) break;
                ci.DrawColoredPolygon(new[] { ta, ia, sol }, tas.Lightened(0.25f));
                ci.DrawColoredPolygon(new[] { ta, ust, ia }, tas.Lightened(0.6f));
                ci.DrawColoredPolygon(new[] { ust, ib, ia }, tas.Lightened(0.4f));
                ci.DrawColoredPolygon(new[] { tb, sag, ib }, tas.Darkened(0.12f));
                ci.DrawColoredPolygon(new[] { sol, ia, uc }, tas.Lightened(0.12f));
                ci.DrawColoredPolygon(new[] { ib, sag, uc }, tas.Darkened(0.35f));
                ci.DrawPolyline(new[] { ta, tb, sag, uc, sol, ta }, tas.Darkened(0.55f), Mathf.Max(1.5f, s * 0.025f), true);
                break;
            }
            case "xp":      // dört uçlu yıldız
            {
                var uc = new Vector2[8];
                for (int i = 0; i < 8; i++) uc[i] = c + Vector2.Up.Rotated(i * Mathf.Pi / 4) * s * (i % 2 == 0 ? 0.48f : 0.17f);
                ci.DrawColoredPolygon(uc, Tint(new Color(0.45f, 0.75f, 1f), col, mono));
                ci.DrawCircle(c, s * 0.12f, Tint(new Color(0.9f, 0.97f, 1f), col, mono), true, -1, true);
                break;
            }
            case "kalite1": case "kalite2": case "kalite3":   // grafik kademesi: dolu çubuk sayısı
                for (int i = 0; i < 3; i++)
                {
                    float boy = s * (0.32f + 0.24f * i);
                    ci.DrawRect(new Rect2(c.X - s * 0.4f + i * s * 0.29f, c.Y + s * 0.4f - boy, s * 0.21f, boy),
                        new Color(col, col.A * (i <= key[6] - '1' ? 1f : 0.25f)));
                }
                break;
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
            case "menu":
                for (int i = 0; i < 4; i++)
                {
                    var o = new Vector2(i % 2 == 0 ? -1 : 1, i < 2 ? -1 : 1) * s * 0.17f;
                    ci.DrawRect(new Rect2(c + o - Vector2.One * s * 0.13f, Vector2.One * s * 0.26f), col);
                }
                break;
            case "siralama":
                ci.DrawRect(new Rect2(c + new Vector2(-s * 0.4f, -s * 0.05f), new Vector2(s * 0.24f, s * 0.4f)), col);
                ci.DrawRect(new Rect2(c + new Vector2(-s * 0.12f, -s * 0.3f), new Vector2(s * 0.24f, s * 0.65f)), col);
                ci.DrawRect(new Rect2(c + new Vector2(s * 0.16f, s * 0.08f), new Vector2(s * 0.24f, s * 0.27f)), col);
                Text(ci, "1", c + new Vector2(0, -s * 0.1f), (int)(s * 0.24f), new Color(0, 0, 0, 0.6f * col.A), 0);
                break;
            case "ors":
                // Örs ve çekiç
                Poly(ci, c, s, 0, col, -0.75f, 0.1f, 0.75f, 0.1f, 0.45f, 0.35f, 0.25f, 0.35f, 0.3f, 0.7f, -0.3f, 0.7f, -0.25f, 0.35f, -0.45f, 0.35f);
                Poly(ci, c, s, 0, col, -0.75f, 0.1f, -0.95f, -0.05f, -0.75f, -0.05f);
                ci.DrawLine(c + new Vector2(-s * 0.05f, -s * 0.05f), c + new Vector2(s * 0.3f, -s * 0.42f), col, s * 0.07f, true);
                Poly(ci, c + new Vector2(-s * 0.08f, -s * 0.3f), s * 0.5f, -45, col, -0.6f, -0.25f, 0.6f, -0.25f, 0.6f, 0.25f, -0.6f, 0.25f);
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
            case "rehber":
                // Soru işareti: halkanın içinde.
                ci.DrawArc(c, s * 0.44f, 0, Mathf.Tau, 40, col, s * 0.08f, true);
                Text(ci, "?", c, (int)(s * 0.66f), col, 0);
                break;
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
