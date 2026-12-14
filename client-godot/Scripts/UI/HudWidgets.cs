// Oyun ekranı parçaları: dolum çubuğu (HP/MP/XP), yuvarlak aksiyon butonu (saldırı, skill, iksir).

using System;
using Godot;

/// Yatay dolum çubuğu ve üstünde yazı.
public partial class UiBar : Control
{
    public Color Fill = new Color(0.8f, 0.2f, 0.2f);
    public Color Back = new Color(0, 0, 0, 0.55f);
    float _value = 1f;
    Label _label;

    public UiBar(Color fill, float height = 34)
    {
        Fill = fill;
        CustomMinimumSize = new Vector2(0, height);
        MouseFilter = MouseFilterEnum.Ignore;
        _label = new Label { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        _label.AddThemeFontSizeOverride("font_size", (int)(height * 0.72f));
        _label.AddThemeConstantOverride("outline_size", 6);
        _label.AddThemeColorOverride("font_outline_color", Colors.Black);
        AddChild(_label);
        UiKit.Fill(_label);
    }

    public UiBar() : this(new Color(0.8f, 0.2f, 0.2f)) { }

    public void Set(float value, string text)
    {
        _value = Mathf.Clamp(value, 0, 1);
        _label.Text = text;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var r = new Rect2(Vector2.Zero, Size);
        DrawRect(r, Back);
        DrawRect(new Rect2(Vector2.Zero, new Vector2(Size.X * _value, Size.Y)), Fill);
        DrawRect(r, new Color(1, 1, 1, 0.15f), false, 2);
    }
}

/// Yuvarlak aksiyon butonu: üstünde yazı, bekleme süresinde kararır, altında küçük sayı.
public partial class ActionButton : Control
{
    public Action OnPress;
    public Color Color = new Color(0.25f, 0.3f, 0.42f);
    public string Text = "";
    public string Badge = "";
    public float Cooldown;      // 0..1 kalan bekleme oranı
    public string CooldownText = "";
    public bool Locked;
    float _pressedAnim;

    public ActionButton(string text, Color color, float size)
    {
        Text = text;
        Color = color;
        CustomMinimumSize = new Vector2(size, size);
        Size = new Vector2(size, size);
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public ActionButton() : this("", new Color(0.25f, 0.3f, 0.42f), 120) { }

    /// HudTouch çağırır: dokunma butonun üstündeyse basar (çoklu dokunmada da çalışsın diye
    /// butonlar kendi girdisini değil, ham dokunmayı kullanır).
    public bool TryPress(Vector2 globalPos)
    {
        if (!IsVisibleInTree()) return false;
        var r = GetGlobalRect();
        float rad = Mathf.Min(r.Size.X, r.Size.Y) / 2;
        if (globalPos.DistanceTo(r.GetCenter()) > rad) return false;
        _pressedAnim = 1;
        if (!Locked) OnPress?.Invoke();
        return true;
    }

    public override void _Process(double delta)
    {
        if (_pressedAnim > 0) _pressedAnim = Mathf.Max(0, _pressedAnim - (float)delta * 6);
        QueueRedraw();
    }

    public override void _Draw()
    {
        var c = Size / 2;
        float r = Mathf.Min(Size.X, Size.Y) / 2 - 2;
        float s = 1 - 0.06f * _pressedAnim;
        var col = Locked ? Color.Darkened(0.55f) : Color;
        DrawCircle(c, r * s, new Color(0, 0, 0, 0.45f));
        DrawCircle(c, r * s * 0.92f, col);
        if (Cooldown > 0)
        {
            // Saat yönünde azalan karanlık dilim.
            int n = 32;
            var pts = new Vector2[n + 2];
            pts[0] = c;
            for (int i = 0; i <= n; i++)
            {
                float a = -Mathf.Pi / 2 + Mathf.Tau * Cooldown * i / n;
                pts[i + 1] = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r * s * 0.92f;
            }
            DrawColoredPolygon(pts, new Color(0, 0, 0, 0.6f));
        }
        DrawArc(c, r * s * 0.92f, 0, Mathf.Tau, 48, new Color(1, 1, 1, 0.25f), 3);
        var font = GetThemeDefaultFont();
        int fs = (int)(r * (Text.Length > 8 ? 0.26f : 0.34f));
        string label = Cooldown > 0 && CooldownText != "" ? CooldownText : Text;
        DrawMultilineCentered(font, label, c, fs, Locked ? new Color(1, 1, 1, 0.45f) : Colors.White);
        if (Badge != "")
            DrawString(font, new Vector2(c.X - r * 0.6f, c.Y + r * 0.82f), Badge, HorizontalAlignment.Center, r * 1.2f,
                (int)(r * 0.28f), new Color(1f, 0.92f, 0.6f));
    }

    void DrawMultilineCentered(Font font, string text, Vector2 c, int fs, Color col)
    {
        var lines = text.Split('\n');
        float lh = fs * 1.1f;
        float y = c.Y - lh * (lines.Length - 1) / 2 + fs * 0.35f;
        foreach (var line in lines)
        {
            float w = font.GetStringSize(line, HorizontalAlignment.Left, -1, fs).X;
            DrawString(font, new Vector2(c.X - w / 2, y), line, HorizontalAlignment.Left, -1, fs, col);
            y += lh;
        }
    }
}
