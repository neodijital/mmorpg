// Arayüzü koddan kurmak için yardımcılar ve tema (renkler, köşe yuvarlaklığı, yazı boyutları).
// Görünümü değiştirmek için sadece UiTheme'deki değerleri değiştirmen yeterli.
// Arayüz 1920x1080 tasarım ölçüsünde yazılır; Godot farklı ekranlara kendisi ölçekler.

using System;
using Godot;

public static class UiTheme
{
    public static readonly Color Background = new Color(0.06f, 0.07f, 0.10f, 1f);
    public static readonly Color Panel = new Color(0.11f, 0.13f, 0.18f, 0.96f);
    public static readonly Color PanelLight = new Color(0.17f, 0.20f, 0.27f, 0.97f);
    public static readonly Color Accent = new Color(0.86f, 0.63f, 0.22f);
    public static readonly Color AccentDark = new Color(0.55f, 0.38f, 0.10f);
    public static readonly Color Button = new Color(0.22f, 0.26f, 0.35f);
    public static readonly Color Danger = new Color(0.70f, 0.22f, 0.20f);
    public static readonly Color Text = new Color(0.93f, 0.92f, 0.88f);
    public static readonly Color TextDim = new Color(0.65f, 0.67f, 0.72f);
    public static readonly Color Error = new Color(1f, 0.45f, 0.40f);
    public static readonly Color InputBg = new Color(0.05f, 0.06f, 0.08f, 0.92f);
    public static readonly Color Dark = new Color(0, 0, 0, 0.5f);

    public const int FontSmall = 30;
    public const int FontNormal = 36;
    public const int FontLarge = 46;
    public const int FontTitle = 72;
    public const int Radius = 10;

    public static Theme Build()
    {
        var t = new Theme { DefaultFontSize = FontNormal, DefaultFont = UiYazi.Metin };

        t.SetStylebox("panel", "PanelContainer", UiDoku.Pencere(28));
        t.SetStylebox("panel", "Panel", Box(Panel));
        t.SetFont("bold_font", "RichTextLabel", UiYazi.Kalin);
        t.SetFont("font", "Button", UiYazi.Kalin);

        t.SetStylebox("normal", "Button", UiDoku.Dugme(Button));
        t.SetStylebox("hover", "Button", UiDoku.Dugme(Button.Lightened(0.08f)));
        t.SetStylebox("pressed", "Button", UiDoku.Dugme(Button, basili: true));
        t.SetStylebox("disabled", "Button", UiDoku.Dugme(Button, kapali: true));

        // Kaydırma çubuğu: ince, altın tutamaklı.
        foreach (var tur in new[] { "VScrollBar", "HScrollBar" })
        {
            var ray = Box(new Color(0, 0, 0, 0.35f), 0);
            ray.ContentMarginLeft = ray.ContentMarginRight = ray.ContentMarginTop = ray.ContentMarginBottom = 5;
            ray.SetCornerRadiusAll(5);
            t.SetStylebox("scroll", tur, ray);
            t.SetStylebox("scroll_focus", tur, ray);
            foreach (var (ad, renk) in new[] { ("grabber", new Color(HudArt.Gold, 0.45f)), ("grabber_highlight", new Color(HudArt.Gold, 0.65f)), ("grabber_pressed", HudArt.Gold) })
            {
                var tut = Box(renk, 0);
                tut.SetCornerRadiusAll(5);
                t.SetStylebox(ad, tur, tut);
            }
        }
        t.SetStylebox("focus", "Button", new StyleBoxEmpty());
        t.SetColor("font_color", "Button", Text);
        t.SetColor("font_hover_color", "Button", Colors.White);
        t.SetColor("font_pressed_color", "Button", Text);
        t.SetColor("font_disabled_color", "Button", TextDim);

        var input = Box(InputBg, 18);
        input.BorderColor = new Color(1, 1, 1, 0.08f);
        input.SetBorderWidthAll(2);
        var inputFocus = (StyleBoxFlat)input.Duplicate();
        inputFocus.BorderColor = Accent;
        t.SetStylebox("normal", "LineEdit", input);
        t.SetStylebox("focus", "LineEdit", inputFocus);
        t.SetStylebox("read_only", "LineEdit", input);
        t.SetColor("font_color", "LineEdit", Text);
        t.SetColor("font_placeholder_color", "LineEdit", new Color(TextDim, 0.7f));
        t.SetColor("caret_color", "LineEdit", Accent);
        t.SetColor("selection_color", "LineEdit", new Color(Accent, 0.35f));

        t.SetColor("font_color", "Label", Text);
        t.SetColor("default_color", "RichTextLabel", Text);
        t.SetConstant("separation", "VBoxContainer", 16);
        t.SetConstant("separation", "HBoxContainer", 16);
        return t;
    }

    /// Düz renkli kutu (liste satırları, küçük kartlar). Çerçeveli pencere ve düğmeler: UiDoku.
    public static StyleBoxFlat Box(Color c, int padding = 28)
    {
        var b = new StyleBoxFlat { BgColor = c };
        b.SetCornerRadiusAll(Radius);
        b.SetContentMarginAll(padding);
        b.AntiAliasing = true;
        if (c == PanelLight) // liste satırları: ince, soluk kenar
        {
            b.BorderColor = new Color(HudArt.Gold, 0.16f);
            b.SetBorderWidthAll(1);
        }
        return b;
    }
}

/// Oyunun yazı tipleri (Yazi/KAYNAKLAR.md). Bulunmayan işaretler (▲ ✓ ★) Godot'nun kendi yazı tipinden gelir.
public static class UiYazi
{
    static Font _metin, _kalin, _baslik;
    public static Font Metin => _metin ??= Yukle("BarlowSemiCondensed-Medium");
    public static Font Kalin => _kalin ??= Yukle("BarlowSemiCondensed-Bold");
    /// Başlıklar ve büyük düğmeler.
    public static Font Baslik => _baslik ??= Yukle("Philosopher-Bold");

    static Font Yukle(string ad)
    {
        var f = GD.Load<FontFile>($"res://Yazi/{ad}.ttf");
        if (f == null) return ThemeDB.FallbackFont;
        return new FontVariation { BaseFont = f, Fallbacks = new Godot.Collections.Array<Font> { ThemeDB.FallbackFont } };
    }
}

/// İki doku katını üst üste çizen kutu: rengi değişen gövde + rengi sabit altın kenar.
public partial class KatliKutu : StyleBox
{
    public StyleBox Alt, Ust;
    public override void _Draw(Rid ci, Rect2 r)
    {
        Alt?.Draw(ci, r);
        Ust?.Draw(ci, r);
    }
}

/// Çerçeveli arayüz dokuları (tools/arayuz/doku_uret.py çizer; paylar oradaki ölçülerle aynı olmalı).
public static class UiDoku
{
    static readonly System.Collections.Generic.Dictionary<string, StyleBoxTexture> _doku = new();
    static readonly System.Collections.Generic.Dictionary<(Color, int, int), StyleBox> _dugme = new();

    static StyleBoxTexture Doku(string ad, float pay, float tasma, Color? renk = null)
    {
        string k = ad + (renk?.ToHtml() ?? "");
        if (_doku.TryGetValue(k, out var s)) return s;
        s = new StyleBoxTexture { Texture = GD.Load<Texture2D>($"res://Arayuz/{ad}.png"), ModulateColor = renk ?? Colors.White };
        s.SetTextureMarginAll(pay);
        s.SetExpandMarginAll(tasma);
        return _doku[k] = s;
    }

    static StyleBoxTexture Payli(StyleBoxTexture s, float ic)
    {
        var y = (StyleBoxTexture)s.Duplicate();
        y.SetContentMarginAll(ic);
        return y;
    }

    /// Pencere: altın çerçeve, köşe süsleri, gölge.
    public static StyleBox Pencere(float ic = 28) => Payli(Doku("pencere", 76, 10), ic);

    /// Pencerenin içinden öne çıkan kart (eşya bilgisi, mesaj kutusu).
    public static StyleBox Kart(float ic = 24) => Payli(Doku("kart", 32, 5), ic);

    /// Oyunun üstünde duran panel: yarı saydam zemin, ince altın kenar.
    public static StyleBox Hud(float ic = 12, float alfa = 0.74f)
    {
        var k = new KatliKutu { Alt = Doku("hud_zemin", 24, 1, new Color(1, 1, 1, alfa)), Ust = Doku("hud_kenar", 24, 1) };
        k.SetContentMarginAll(ic);
        return k;
    }

    /// Kabartmalı düğme. Aynı renkteki düğmeler aynı kutuyu paylaşır.
    public static StyleBox Dugme(Color c, bool basili = false, bool kapali = false, int ic = 14)
    {
        var k = (c, (basili ? 1 : 0) + (kapali ? 2 : 0), ic);
        if (_dugme.TryGetValue(k, out var hazir)) return hazir;
        // Gövde dokusu alta doğru koyulaşır: verilen renk ortada tutsun diye biraz açılır.
        var renk = kapali ? new Color(c.Lerp(new Color(0.2f, 0.21f, 0.24f), 0.6f), c.A * 0.7f) : new Color(c.Lightened(0.1f), c.A);
        var b = new KatliKutu
        {
            Alt = Doku(basili ? "dugme_basili" : "dugme", 22, 2, renk),
            Ust = Doku("dugme_kenar", 22, 2, new Color(1, 1, 1, kapali ? 0.25f : Mathf.Clamp(c.A * 1.2f, 0, basili ? 1f : 0.85f))),
        };
        b.SetContentMarginAll(ic);
        return _dugme[k] = b;
    }

    static StyleBoxTexture _yuva, _yuvaBas;
    /// Eşya yuvası: içe çökük koyu kare.
    public static StyleBox Yuva(bool basili = false) => basili
        ? _yuvaBas ??= YuvaKutu(new Color(1.5f, 1.4f, 1.2f))
        : _yuva ??= YuvaKutu(Colors.White);

    static StyleBoxTexture YuvaKutu(Color renk)
    {
        var s = Payli(Doku("yuva", 12, 0, renk), 6);
        s.ModulateColor = renk;
        return s;
    }

    public static Texture2D Resim(string ad) => GD.Load<Texture2D>($"res://Arayuz/{ad}.png");
}

public static class UiKit
{
    public static T Add<T>(Node parent, T child) where T : Node
    {
        parent.AddChild(child);
        return child;
    }

    public static Label Label(Node parent, string text, int size = UiTheme.FontNormal, Color? color = null,
        HorizontalAlignment align = HorizontalAlignment.Left)
    {
        var l = new Label { Text = text, HorizontalAlignment = align, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        l.AddThemeFontSizeOverride("font_size", size);
        if (color.HasValue) l.AddThemeColorOverride("font_color", color.Value);
        l.MouseFilter = Control.MouseFilterEnum.Ignore;
        parent.AddChild(l);
        if (parent is HBoxContainer) Callable.From(() => TekSatir(l)).CallDeferred();
        return l;
    }

    /// Yan yana dizilen satırda genişliği verilmemiş yazı bir harf eninde kalır ve harf harf alt alta iner: sarma kapanır.
    static void TekSatir(Label l)
    {
        if (!GodotObject.IsInstanceValid(l)) return;
        if (l.CustomMinimumSize.X <= 0 && (l.SizeFlagsHorizontal & Control.SizeFlags.Expand) == 0) l.AutowrapMode = TextServer.AutowrapMode.Off;
    }

    /// Kural listesi (kale savaşı, düello): her satır "Başlık: metin", başlıklar solda altın renkli sütunda.
    public static void Kurallar(Node parent, string metin)
    {
        foreach (var k in metin.Split('\n'))
        {
            int i = k.IndexOf(':');
            string bas = i is > 0 and < 12 ? k[..i] : "", son = bas != "" ? k[(i + 1)..].Trim() : k;
            if (son.Length > 0) son = char.ToUpper(son[0], Tr) + son[1..];
            var h = new HBoxContainer();
            h.AddThemeConstantOverride("separation", 12);
            parent.AddChild(h);
            var l = Label(h, bas == "" ? "•" : bas, UiTheme.FontSmall - 2, bas == "" ? UiTheme.TextDim : new Color(1f, 0.89f, 0.63f));
            l.CustomMinimumSize = new Vector2(150, 0);
            l.VerticalAlignment = VerticalAlignment.Top;
            l.SizeFlagsVertical = Control.SizeFlags.ShrinkBegin;
            Label(h, son, UiTheme.FontSmall - 2, UiTheme.Text).SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        }
    }

    /// Giriş ve kayıt ekranının sol yarısı: oyunun adı ve alt başlığı.
    public static void OyunAdi(Control ekran)
    {
        var kutu = new VBoxContainer { CustomMinimumSize = new Vector2(900, 0), MouseFilter = Control.MouseFilterEnum.Ignore };
        ekran.AddChild(kutu);
        CenterAt(kutu, 0.27f, 0.5f);
        // Logo tools/logo/ciz.py ile çizilir (26.12.2026: çelik yazı, mavi taşlı kılıç).
        kutu.AddChild(new TextureRect
        {
            Texture = GD.Load<Texture2D>("res://Arayuz/logo.png"), CustomMinimumSize = new Vector2(900, 519),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        });
        Disli(Label(kutu, GameTexts.GameSubtitle, UiTheme.FontNormal + 4, null, HorizontalAlignment.Center));
    }

    public static Label Title(Node parent, string text, int size = UiTheme.FontLarge + 8)
    {
        var l = Label(parent, text, size, UiTheme.Accent, HorizontalAlignment.Center);
        Baslik(l);
        return l;
    }

    /// Doğrudan dünyanın üstünde duran yazı: açık renk ve koyu dış çizgi (parlak gökte de okunur).
    public static Label Disli(Label l)
    {
        l.AddThemeColorOverride("font_color", UiTheme.Text);
        l.AddThemeConstantOverride("outline_size", 8);
        l.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.8f));
        return l;
    }

    /// Yazıyı başlık yapar: oyunun başlık yazı tipi, koyu dış çizgi ve gölge.
    public static Label Baslik(Label l)
    {
        l.AddThemeFontOverride("font", UiYazi.Baslik);
        l.AddThemeConstantOverride("outline_size", 6);
        l.AddThemeColorOverride("font_outline_color", new Color(0.05f, 0.03f, 0.01f, 0.85f));
        l.AddThemeColorOverride("font_shadow_color", new Color(0, 0, 0, 0.5f));
        l.AddThemeConstantOverride("shadow_offset_y", 3);
        l.AddThemeConstantOverride("shadow_offset_x", 0);
        return l;
    }

    public static Button Button(Node parent, string text, Action onClick, Color? color = null,
        int fontSize = UiTheme.FontNormal, float minHeight = 90)
    {
        var b = new Button { Text = text, CustomMinimumSize = new Vector2(0, minHeight), FocusMode = Control.FocusModeEnum.None };
        b.AddThemeFontSizeOverride("font_size", fontSize);
        if (fontSize >= UiTheme.FontLarge) b.AddThemeFontOverride("font", UiYazi.Baslik);
        if (color.HasValue) SetButtonColor(b, color.Value);
        b.Pressed += Tik;
        if (onClick != null) b.Pressed += onClick;
        parent.AddChild(b);
        return b;
    }

    /// Düğmeye basma sesi.
    public static void Tik() => Ses.Cal("tik", -4);

    public static void SetButtonColor(Button b, Color c)
    {
        b.AddThemeStyleboxOverride("normal", UiDoku.Dugme(c));
        b.AddThemeStyleboxOverride("hover", UiDoku.Dugme(c.Lightened(0.08f)));
        b.AddThemeStyleboxOverride("pressed", UiDoku.Dugme(c, basili: true));
        b.AddThemeStyleboxOverride("disabled", UiDoku.Dugme(c, kapali: true));
    }

    public static LineEdit Input(Node parent, string placeholder, int maxLength = 0, bool secret = false,
        int fontSize = UiTheme.FontNormal, float minHeight = 84)
    {
        var e = new LineEdit
        {
            PlaceholderText = placeholder,
            MaxLength = maxLength,
            Secret = secret,
            CustomMinimumSize = new Vector2(0, minHeight),
            VirtualKeyboardType = secret ? LineEdit.VirtualKeyboardTypeEnum.Password : LineEdit.VirtualKeyboardTypeEnum.Default,
            CaretBlink = true,
        };
        e.AddThemeFontSizeOverride("font_size", fontSize);
        parent.AddChild(e);
        return e;
    }

    /// Kullanıcı adı kutusu: sadece İngilizce harf, rakam ve _ yazılabilsin.
    public static LineEdit UsernameOnly(LineEdit e)
    {
        e.TextChanged += text =>
        {
            var sb = new System.Text.StringBuilder(text.Length);
            foreach (char ch in text)
                if (ch == '_' || (ch >= '0' && ch <= '9') || (ch >= 'a' && ch <= 'z') || (ch >= 'A' && ch <= 'Z'))
                    sb.Append(ch);
            if (sb.Length != text.Length)
            {
                int caret = e.CaretColumn;
                e.Text = sb.ToString();
                e.CaretColumn = Math.Min(caret - 1, e.Text.Length);
            }
        };
        return e;
    }

    /// Ortalanmış, içeriğine göre boyu uzayan kart. anchorX: 0.5 orta, 0.73 sağ yarı.
    public static VBoxContainer Card(Control parent, float width, out PanelContainer panel, float anchorX = 0.5f, float anchorY = 0.5f)
    {
        panel = new PanelContainer { CustomMinimumSize = new Vector2(width, 0) };
        parent.AddChild(panel);
        CenterAt(panel, anchorX, anchorY);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 14);
        panel.AddChild(v);
        return v;
    }

    /// Kontrolü ebeveynin (anchorX, anchorY) noktasına merkezler; boyu değişse de merkezde kalır.
    public static void CenterAt(Control c, float ax, float ay)
    {
        c.AnchorLeft = c.AnchorRight = ax;
        c.AnchorTop = c.AnchorBottom = ay;
        c.GrowHorizontal = Control.GrowDirection.Both;
        c.GrowVertical = Control.GrowDirection.Both;
        c.OffsetLeft = c.OffsetRight = c.OffsetTop = c.OffsetBottom = 0;
    }

    /// Kontrolü bir köşeye sabitler. corner: (0,0) sol üst, (1,1) sağ alt. margin içeri doğru boşluk.
    public static T Corner<T>(T c, float cx, float cy, Vector2 margin, Vector2 size) where T : Control
    {
        c.AnchorLeft = c.AnchorRight = cx;
        c.AnchorTop = c.AnchorBottom = cy;
        float x = cx < 0.5f ? margin.X : cx > 0.5f ? -margin.X - size.X : -size.X / 2;
        float y = cy < 0.5f ? margin.Y : cy > 0.5f ? -margin.Y - size.Y : -size.Y / 2;
        c.OffsetLeft = x;
        c.OffsetTop = y;
        c.OffsetRight = x + size.X;
        c.OffsetBottom = y + size.Y;
        c.GrowHorizontal = cx > 0.5f ? Control.GrowDirection.Begin : Control.GrowDirection.End;
        c.GrowVertical = cy > 0.5f ? Control.GrowDirection.Begin : Control.GrowDirection.End;
        return c;
    }

    public static T Fill<T>(T c) where T : Control
    {
        c.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
        return c;
    }

    public static Label ErrorLine(Node parent)
    {
        var l = Label(parent, "", UiTheme.FontSmall, UiTheme.Error, HorizontalAlignment.Center);
        l.CustomMinimumSize = new Vector2(0, 40);
        return l;
    }

    /// BBCode etiketlerini etkisizleştirir (oyuncunun yazdığı metin için).
    public static string EscapeBb(string s) => string.IsNullOrEmpty(s) ? "" : s.Replace("[", "[lb]");

    /// Boş liste: ortada soluk ikon, başlık ve ne yapılacağını söyleyen tek cümle (köşede kaybolan küçük yazı yerine).
    public static VBoxContainer BosDurum(Node parent, string ikon, string baslik, string yazi = "")
    {
        var v = Add(parent, new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill });
        v.AddThemeConstantOverride("separation", 10);
        Add(v, new Control { CustomMinimumSize = new Vector2(0, 28), MouseFilter = Control.MouseFilterEnum.Ignore });
        var res = Add(v, new Control { CustomMinimumSize = new Vector2(0, 120), MouseFilter = Control.MouseFilterEnum.Ignore });
        res.Draw += () => HudArt.Icon(res, ikon, res.Size / 2, 112, new Color(HudArt.Gold, 0.55f), shadow: false, mono: true);
        var b = Label(v, baslik, UiTheme.FontNormal, UiTheme.Text);
        b.HorizontalAlignment = HorizontalAlignment.Center;
        if (yazi == "") return v;
        var y = Label(v, yazi, UiTheme.FontSmall, UiTheme.TextDim);
        y.HorizontalAlignment = HorizontalAlignment.Center;
        y.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        return v;
    }

    public static readonly System.Globalization.CultureInfo Tr = new System.Globalization.CultureInfo("tr-TR");
    /// Binlik ayraçlı sayı, her yerde aynı: 1.250.000 (telefonun dili ne olursa olsun).
    public static string Sayi(long n) => n.ToString("N0", Tr);

    public static string Hex(Color c) => c.ToHtml(false);
}
