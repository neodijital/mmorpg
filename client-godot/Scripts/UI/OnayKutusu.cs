using System;
using Godot;

/// Kutucuk ve yanında yazısı: bütün satır dokunulur, işaretliyse kutuda altın tik görünür.
public partial class OnayKutusu : Button
{
    const float Kutu = 44;
    bool _isaretli;

    public bool Isaretli
    {
        get => _isaretli;
        set { _isaretli = value; QueueRedraw(); }
    }

    public OnayKutusu() : this("", null) { }

    public OnayKutusu(string yazi, Action<bool> degisti)
    {
        Text = yazi;
        Alignment = HorizontalAlignment.Left;
        CustomMinimumSize = new Vector2(0, 76);
        AddThemeFontSizeOverride("font_size", UiTheme.FontSmall);
        foreach (var ad in new[] { "normal", "hover", "pressed", "focus", "disabled" })
            AddThemeStyleboxOverride(ad, new StyleBoxEmpty { ContentMarginLeft = Kutu + 22 });
        Pressed += () =>
        {
            UiKit.Tik();
            Isaretli = !Isaretli;
            degisti?.Invoke(Isaretli);
        };
    }

    public override void _Draw()
    {
        var r = new Rect2(4, (Size.Y - Kutu) / 2, Kutu, Kutu);
        HudArt.RoundRect(this, r, UiTheme.InputBg, 8, _isaretli ? UiTheme.Accent : UiTheme.TextDim, 3);
        if (!_isaretli) return;
        var o = r.Position;
        DrawPolyline(new[] { o + new Vector2(10, 23), o + new Vector2(19, 32), o + new Vector2(35, 12) }, UiTheme.Accent, 6, true);
    }
}
