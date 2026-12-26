using System;
using Godot;
using Mmo.Net.Proto;

/// İkonlu yuvarlak buton (sağ üst: Çanta, Karakter, Menü); altında küçük yazı, köşesinde kırmızı nokta.
public partial class IconButton : Button
{
    public string IconKey;
    public string Caption;
    public string Dot = ""; // boş değilse köşede kırmızı nokta (içinde sayı olabilir)

    public IconButton(string icon, string caption, float size)
    {
        IconKey = icon;
        Caption = caption;
        Flat = true;
        FocusMode = FocusModeEnum.None;
        CustomMinimumSize = new Vector2(size, size + (caption != "" ? 34 : 0));
        Pressed += UiKit.Tik;
        AddThemeStyleboxOverride("normal", new StyleBoxEmpty());
        AddThemeStyleboxOverride("hover", new StyleBoxEmpty());
        AddThemeStyleboxOverride("pressed", new StyleBoxEmpty());
        AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
    }

    public IconButton() : this("menu", "", 100) { }

    public void SetDot(string dot)
    {
        if (dot == Dot) return;
        Dot = dot;
        QueueRedraw();
    }

    float _parla;

    /// Kısa altın parlama (çantaya eşya girince).
    public void Parla()
    {
        CreateTween().TweenMethod(Callable.From<float>(v => { _parla = v; QueueRedraw(); }), 1f, 0f, 0.45);
    }

    public override void _Draw()
    {
        float d = Size.X;
        float r = (d / 2 - 4) * (1 + 0.1f * _parla);
        var c = new Vector2(Size.X / 2, d / 2);
        bool down = ButtonPressed || GetDrawMode() == DrawMode.Pressed;
        bool hover = GetDrawMode() == DrawMode.Hover;
        DrawCircle(c + new Vector2(0, 3), r + 2, new Color(0, 0, 0, 0.4f));
        if (IconKey == "kapat") // pencerelerdeki KapatDugmesi ile aynı kırmızı
            HudArt.Orb(this, c, r, new Color(0.28f, 0.05f, 0.05f), down ? new Color(0.45f, 0.1f, 0.09f) : new Color(0.72f, 0.2f, 0.17f));
        else HudArt.Orb(this, c, r, new Color(HudArt.Navy, 0.92f), down ? HudArt.NavyLight.Lightened(0.15f) : hover ? HudArt.NavyLight.Lightened(0.08f) : HudArt.NavyLight);
        HudArt.GoldRing(this, c, r + 2);
        HudArt.Icon(this, IconKey, c, r * 1.05f, new Color(1f, 0.93f, 0.78f), shadow: true, mono: true);
        if (_parla > 0) DrawArc(c, r + 4 + 12 * (1 - _parla), 0, Mathf.Tau, 48, new Color(1f, 0.9f, 0.55f, _parla), 5, true);
        if (Caption != "") HudArt.Text(this, Caption, new Vector2(Size.X / 2, Size.Y - 14), 26, new Color(1f, 0.95f, 0.84f), 8);
        if (Dot != "")
        {
            var dc = c + new Vector2(r * 0.72f, -r * 0.72f);
            float dr = Dot.Length > 0 && Dot != "!" ? 16 : 11;
            DrawCircle(dc, dr + 2, new Color(0.3f, 0, 0));
            DrawCircle(dc, dr, new Color(0.9f, 0.15f, 0.12f));
            if (Dot != "!") HudArt.Text(this, Dot, dc, 20, Colors.White, 0);
        }
    }
}
