// Oyun içi ekran (HUD):
//   sol üst  : karakter bilgisi + ping
//   sol      : sohbet
//   sol alt  : joystick
//   sağ üst  : menü (karakter seç / çıkış)
//   boş alan : kamerayı döndür / yakınlaştır
// 3. aşamada sağ alta saldırı ve skill butonları eklenecek.

using Godot;

public partial class HudScreen : UiScreen
{
    public ChatPanel Chat { get; private set; }
    public VirtualJoystick Joystick { get; private set; }

    RichTextLabel _info;
    Label _ping;
    Control _menu;
    double _nextRefresh;

    protected override void Build()
    {
        Joystick = UiKit.Fill(new VirtualJoystick { Name = "Joystick" });
        AddChild(Joystick);
        var touch = UiKit.Fill(new HudTouch { Name = "Dokunma", Joystick = Joystick });
        AddChild(touch);

        // Sol üst: karakter bilgisi.
        var info = new PanelContainer();
        info.AddThemeStyleboxOverride("panel", UiTheme.Box(UiTheme.Dark, 18));
        AddChild(info);
        UiKit.Corner(info, 0f, 0f, new Vector2(20, 20), new Vector2(800, 110));
        var iv = new VBoxContainer();
        iv.AddThemeConstantOverride("separation", 2);
        info.AddChild(iv);
        _info = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = MouseFilterEnum.Ignore };
        _info.AddThemeFontSizeOverride("normal_font_size", UiTheme.FontNormal);
        _info.AddThemeFontSizeOverride("bold_font_size", UiTheme.FontNormal);
        iv.AddChild(_info);
        _ping = UiKit.Label(iv, "", UiTheme.FontSmall, UiTheme.TextDim);

        // Sol: sohbet.
        Chat = new ChatPanel { Name = "Sohbet" };
        AddChild(Chat);
        UiKit.Corner(Chat, 0f, 0f, new Vector2(20, 145), new Vector2(800, 400));

        // Sağ üst: menü.
        var menuBtn = UiKit.Button(this, "Menü", ToggleMenu, UiTheme.Dark, UiTheme.FontNormal, 100);
        UiKit.Corner(menuBtn, 1f, 0f, new Vector2(20, 20), new Vector2(200, 100));
        BuildMenu();

        touch.Blockers.AddRange(new Control[] { info, Chat, menuBtn, _menu });
    }

    void BuildMenu()
    {
        var p = new PanelContainer();
        p.AddThemeStyleboxOverride("panel", UiTheme.Box(UiTheme.PanelLight, 24));
        AddChild(p);
        UiKit.Corner(p, 1f, 0f, new Vector2(20, 135), new Vector2(460, 340));
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 14);
        p.AddChild(v);
        UiKit.Button(v, "Karakter Seç", () =>
        {
            _menu.Visible = false;
            Ui.BackToCharacterSelect();
        }, null, UiTheme.FontNormal, 96);
        UiKit.Button(v, "Çıkış Yap", () =>
        {
            _menu.Visible = false;
            Ui.Logout();
        }, UiTheme.Danger, UiTheme.FontNormal, 96);
        UiKit.Button(v, "Kapat", () => _menu.Visible = false, null, UiTheme.FontNormal, 86);
        _menu = p;
        _menu.Visible = false;
    }

    void ToggleMenu() => _menu.Visible = !_menu.Visible;

    public override void OnShow()
    {
        _menu.Visible = false;
        _nextRefresh = 0;
        Refresh();
    }

    /// Yeni karaktere girilince eski sohbet silinsin.
    public void ResetForNewSession() => Chat.Clear();

    public override void _Process(double delta)
    {
        if (!Visible) return;
        double now = Time.GetTicksMsec() / 1000.0;
        if (now < _nextRefresh) return;
        _nextRefresh = now + 0.5;
        Refresh();
    }

    void Refresh()
    {
        var w = Ui.Client.World;
        if (w?.Character == null) return;
        var c = w.Character;
        _info.Text = $"[b]{UiKit.EscapeBb(c.Name)}[/b]   Sv {c.Level}   {GameTexts.ClassName(c.Class)}   " +
                     $"[color=#{UiKit.Hex(GameTexts.FactionColor(c.Faction))}]{GameTexts.FactionName(c.Faction)}[/color]";
        int ms = Ui.Client.PingMs;
        int near = WorldView.Instance?.Count ?? 0;
        _ping.Text = $"Yakında {near} oyuncu    Ping {(ms > 0 ? ms + " ms" : "-")}";
        _ping.AddThemeColorOverride("font_color", ms <= 0 ? UiTheme.TextDim
            : ms < 120 ? new Color(0.5f, 0.88f, 0.5f) : ms < 250 ? new Color(0.88f, 0.75f, 0.38f) : UiTheme.Error);
    }

    public override void OnBack() => ToggleMenu();
}
