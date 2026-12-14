// Giriş ekranı: kullanıcı adı + şifre, kayıt ekranına geçiş, sunucu adresi ayarı.

using Godot;

public partial class LoginScreen : UiScreen
{
    LineEdit _user, _pass, _host;
    Label _error;
    Button _serverBtn;
    Control _serverPanel;

    protected override void Build()
    {
        // Sol yarıda oyunun adı, sağ yarıda giriş kartı (yatay ekran).
        var titleBox = new VBoxContainer { CustomMinimumSize = new Vector2(900, 0) };
        AddChild(titleBox);
        UiKit.CenterAt(titleBox, 0.27f, 0.5f);
        var title = UiKit.Title(titleBox, GameTexts.GameTitle, UiTheme.FontTitle + 36);
        UiKit.Label(titleBox, GameTexts.GameSubtitle, UiTheme.FontNormal, UiTheme.TextDim, HorizontalAlignment.Center);

        var card = UiKit.Card(this, 760, out _, 0.73f);
        UiKit.Title(card, "Giriş");
        UiKit.Label(card, "Kullanıcı adı", UiTheme.FontSmall, UiTheme.TextDim);
        _user = UiKit.UsernameOnly(UiKit.Input(card, "kullanıcı adın", 20));
        UiKit.Label(card, "Şifre", UiTheme.FontSmall, UiTheme.TextDim);
        _pass = UiKit.Input(card, "şifren", 64, secret: true);
        _error = UiKit.ErrorLine(card);
        UiKit.Button(card, "Giriş Yap", DoLogin, UiTheme.AccentDark, UiTheme.FontLarge, 100);
        UiKit.Button(card, "Hesabın yok mu? Kayıt ol", () => Ui.Show(Ui.Register), null, UiTheme.FontNormal, 80);

        _user.TextSubmitted += _ => _pass.GrabFocus();
        _pass.TextSubmitted += _ => DoLogin();

        // Sağ altta sunucu adresi (test için: kendi bilgisayarın / VPS).
        _serverBtn = UiKit.Button(this, "", ToggleServerPanel, UiTheme.Dark, UiTheme.FontSmall, 70);
        UiKit.Corner(_serverBtn, 1f, 1f, new Vector2(30, 30), new Vector2(620, 70));
        BuildServerPanel();
    }

    void BuildServerPanel()
    {
        var p = new PanelContainer();
        p.AddThemeStyleboxOverride("panel", UiTheme.Box(UiTheme.PanelLight, 32));
        AddChild(p);
        UiKit.Corner(p, 1f, 1f, new Vector2(30, 120), new Vector2(700, 300));
        var v = new VBoxContainer();
        p.AddChild(v);
        UiKit.Label(v, "Login sunucusunun adresi (IP veya alan adı)", UiTheme.FontSmall, UiTheme.TextDim);
        _host = UiKit.Input(v, "örn. 185.0.0.1", 100);
        var row = new HBoxContainer();
        v.AddChild(row);
        var save = UiKit.Button(row, "Kaydet", () =>
        {
            Ui.SetServerHost(_host.Text);
            UpdateServerLabel();
            _serverPanel.Visible = false;
            Ui.Toast("Sunucu adresi: " + Ui.ServerHost);
        }, UiTheme.AccentDark);
        save.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var cancel = UiKit.Button(row, "Vazgeç", () => _serverPanel.Visible = false);
        cancel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _serverPanel = p;
        _serverPanel.Visible = false;
    }

    void ToggleServerPanel()
    {
        _host.Text = Ui.ServerHost;
        _serverPanel.Visible = !_serverPanel.Visible;
    }

    void UpdateServerLabel() => _serverBtn.Text = "Sunucu: " + Ui.ServerHost + "  (değiştir)";

    public override void OnShow()
    {
        _error.Text = "";
        _pass.Text = "";
        if (string.IsNullOrEmpty(_user.Text)) _user.Text = Settings.LastUser;
        _serverPanel.Visible = false;
        UpdateServerLabel();
    }

    /// Kayıt ekranından gelince kullanıcı adını doldurmak için.
    public void Prefill(string user) => _user.Text = user;

    void DoLogin()
    {
        string u = _user.Text.Trim(), p = _pass.Text;
        if (u.Length == 0 || p.Length == 0)
        {
            _error.Text = "Kullanıcı adı ve şifreyi yaz.";
            return;
        }
        _error.Text = "";
        Ui.Run(() => Ui.LoginAndListAsync(u, p), "Giriş yapılıyor...", e => _error.Text = GameTexts.Describe(e));
    }

    public override void OnBack()
    {
        if (_serverPanel.Visible) _serverPanel.Visible = false;
        else GetTree().Quit();
    }
}
