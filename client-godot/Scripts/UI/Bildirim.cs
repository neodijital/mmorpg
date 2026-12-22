using Godot;

/// Üst ortadaki kısa bildirimlerden biri: koyu, yuvarlak zeminde tek yazı. Süresi dolunca solup kendini siler (GameUI.Toast).
public partial class Bildirim : PanelContainer
{
    public string Yazi { get; }
    /// Kalan süre (sn). 0'ın altında solmaya başlar.
    public double Kalan;

    const double Solma = 0.25;

    public Bildirim(string yazi, double sure)
    {
        Yazi = yazi;
        Kalan = sure;
        MouseFilter = MouseFilterEnum.Ignore;
        SizeFlagsHorizontal = SizeFlags.ShrinkCenter;
        var sb = UiTheme.Box(new Color(0.03f, 0.04f, 0.07f, 0.78f));
        sb.ContentMarginLeft = sb.ContentMarginRight = 30;
        sb.ContentMarginTop = sb.ContentMarginBottom = 10;
        sb.SetCornerRadiusAll(28);
        AddThemeStyleboxOverride("panel", sb);
        var l = UiKit.Label(this, yazi, UiTheme.FontNormal, null, HorizontalAlignment.Center);
        // Kısa yazı kendi genişliğinde dursun, uzunu satıra bölünsün.
        float w = ThemeDB.FallbackFont.GetStringSize(yazi, HorizontalAlignment.Left, -1, UiTheme.FontNormal).X;
        if (w <= 1200) l.AutowrapMode = TextServer.AutowrapMode.Off;
        else l.CustomMinimumSize = new Vector2(1200, 0);
    }

    public Bildirim() : this("", 0) { }

    public override void _Process(double delta)
    {
        Kalan -= delta;
        if (Kalan < 0) Modulate = new Color(1, 1, 1, Mathf.Clamp(1f + (float)(Kalan / Solma), 0f, 1f));
        if (Kalan < -Solma) QueueFree();
    }
}
