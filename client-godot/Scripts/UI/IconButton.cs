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

    public override void _Draw()
    {
        float d = Size.X;
        float r = d / 2 - 4;
        var c = new Vector2(Size.X / 2, r + 4);
        bool down = ButtonPressed || GetDrawMode() == DrawMode.Pressed;
        bool hover = GetDrawMode() == DrawMode.Hover;
        DrawCircle(c + new Vector2(0, 3), r + 2, new Color(0, 0, 0, 0.4f));
        if (IconKey == "kapat") // pencerelerdeki KapatDugmesi ile aynı kırmızı
            HudArt.Orb(this, c, r, new Color(0.28f, 0.05f, 0.05f), down ? new Color(0.45f, 0.1f, 0.09f) : new Color(0.72f, 0.2f, 0.17f), 8);
        else HudArt.Orb(this, c, r, new Color(HudArt.Navy, 0.92f), down ? HudArt.NavyLight.Lightened(0.15f) : hover ? HudArt.NavyLight.Lightened(0.08f) : HudArt.NavyLight, 6);
        HudArt.GoldRing(this, c, r, Mathf.Max(3, r * 0.08f));
        HudArt.Icon(this, IconKey, c, r * 1.05f, new Color(1f, 0.93f, 0.78f), shadow: true, mono: true);
        if (Caption != "") HudArt.Text(this, Caption, new Vector2(Size.X / 2, Size.Y - 14), 22, new Color(1f, 0.93f, 0.78f), 5);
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
