using System;
using Godot;
using Mmo.Net.Proto;

/// Yatay, yuvarlak köşeli dolum çubuğu ve üstünde yazı. Değer düşünce arkasında açık renkli
/// bir "kayıp" izi kısa süre kalır.
public partial class UiBar : Control
{
    public Color Fill = new Color(0.8f, 0.2f, 0.2f);
    public Color Back = new Color(0, 0, 0, 0.6f);
    float _value = 1f, _trail = 1f;
    double _trailWait;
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
        value = Mathf.Clamp(value, 0, 1);
        if (value < _value) _trailWait = 0.35;
        if (value > _trail) _trail = value;
        if (_value != value) QueueRedraw();
        _value = value;
        _label.Text = text;
    }

    /// Yeni hedef seçilince eski hedefin izi görünmesin.
    public void Snap() => _trail = _value;

    public override void _Process(double delta)
    {
        if (_trail <= _value) return;
        if (_trailWait > 0) _trailWait -= delta;
        else _trail = Mathf.Max(_value, _trail - (float)delta * 0.8f);
        QueueRedraw();
    }

    public override void _Draw()
    {
        float h = Size.Y;
        int rad = (int)(h / 2);
        var full = new Rect2(Vector2.Zero, Size);
        HudArt.RoundRect(this, full, Back, rad);
        float inset = Mathf.Max(2, h * 0.1f);
        float w = Size.X - inset * 2, ih = h - inset * 2;
        void Seg(float frac, Color col)
        {
            float fw = w * frac;
            if (fw < 1) return;
            HudArt.RoundRect(this, new Rect2(inset, inset, fw, ih), col, (int)Mathf.Min(ih / 2, fw / 2));
        }
        Seg(_trail, new Color(0.88f, 0.5f, 0.2f, 0.85f));
        Seg(_value, Fill);
        // Üst parlaklık ve alt gölge: çubuk düz renk yerine hafif kabarık görünsün.
        float fwv = w * _value;
        if (fwv > ih)
        {
            HudArt.RoundRect(this, new Rect2(inset + ih * 0.25f, inset + ih * 0.1f, fwv - ih * 0.5f, ih * 0.3f), new Color(1, 1, 1, 0.22f), (int)(ih * 0.15f));
            HudArt.RoundRect(this, new Rect2(inset, inset + ih * 0.65f, fwv, ih * 0.35f), new Color(0, 0, 0, 0.18f), (int)(ih * 0.17f));
        }
        HudArt.RoundRect(this, full, new Color(0, 0, 0, 0), rad, new Color(HudArt.Gold, 0.35f), 2);
    }
}
