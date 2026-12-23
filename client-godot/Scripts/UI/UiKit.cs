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

    public const int FontSmall = 28;
    public const int FontNormal = 34;
    public const int FontLarge = 44;
    public const int FontTitle = 72;
    public const int Radius = 18;

    public static Theme Build()
    {
        var t = new Theme { DefaultFontSize = FontNormal };

        t.SetStylebox("panel", "PanelContainer", Box(Panel));
        t.SetStylebox("panel", "Panel", Box(Panel));

        t.SetStylebox("normal", "Button", Box(Button, 14));
        t.SetStylebox("hover", "Button", Box(Button.Lightened(0.08f), 14));
        t.SetStylebox("pressed", "Button", Box(Button.Darkened(0.2f), 14));
        t.SetStylebox("disabled", "Button", Box(new Color(Button, 0.5f), 14));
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

    public static StyleBoxFlat Box(Color c, int padding = 28)
    {
        var b = new StyleBoxFlat { BgColor = c };
        b.SetCornerRadiusAll(Radius);
        b.SetContentMarginAll(padding);
        b.AntiAliasing = true;
        return b;
    }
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
        return l;
    }

    public static Label Title(Node parent, string text, int size = UiTheme.FontLarge + 8)
    {
        var l = Label(parent, text, size, UiTheme.Accent, HorizontalAlignment.Center);
        l.AddThemeConstantOverride("outline_size", 0);
        return l;
    }

    public static Button Button(Node parent, string text, Action onClick, Color? color = null,
        int fontSize = UiTheme.FontNormal, float minHeight = 90)
    {
        var b = new Button { Text = text, CustomMinimumSize = new Vector2(0, minHeight), FocusMode = Control.FocusModeEnum.None };
        b.AddThemeFontSizeOverride("font_size", fontSize);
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
        b.AddThemeStyleboxOverride("normal", UiTheme.Box(c, 14));
        b.AddThemeStyleboxOverride("hover", UiTheme.Box(c.Lightened(0.08f), 14));
        b.AddThemeStyleboxOverride("pressed", UiTheme.Box(c.Darkened(0.2f), 14));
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

    public static string Hex(Color c) => c.ToHtml(false);
}
