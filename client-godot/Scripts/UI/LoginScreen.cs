// Giriş ekranı: kullanıcı adı + şifre, kayıt ekranına geçiş, sunucu adresi ayarı.

using Godot;

public partial class LoginScreen : UiScreen
{
    LineEdit _user, _pass, _host;
    Label _error, _devamAd, _devamHata;
    Button _serverBtn, _acikKal;
    Control _serverPanel;
    PanelContainer _devamKart, _formKart;
    bool _ilkAcilis = true;

    protected override void Build()
    {
        // Sol yarıda oyunun adı, sağ yarıda giriş kartı (yatay ekran).
        var titleBox = new VBoxContainer { CustomMinimumSize = new Vector2(900, 0) };
        AddChild(titleBox);
        UiKit.CenterAt(titleBox, 0.27f, 0.5f);
        var title = UiKit.Title(titleBox, GameTexts.GameTitle, UiTheme.FontTitle + 56);
        UiKit.Disli(UiKit.Label(titleBox, GameTexts.GameSubtitle, UiTheme.FontNormal + 4, null, HorizontalAlignment.Center));

        // Daha önce girilmişse: tek dokunuşla devam.
        var devam = UiKit.Card(this, 760, out _devamKart, 0.73f);
        UiKit.Title(devam, "Tekrar hoş geldin");
        _devamAd = UiKit.Label(devam, "", UiTheme.FontLarge, null, HorizontalAlignment.Center);
        _devamHata = UiKit.ErrorLine(devam);
        UiKit.Button(devam, "Devam Et", DevamEt, UiTheme.AccentDark, UiTheme.FontLarge, 130);
        UiKit.Button(devam, "Başka hesapla gir", () => KartSec(false), null, UiTheme.FontNormal, 90);

        var card = UiKit.Card(this, 760, out _formKart, 0.73f);
        UiKit.Title(card, "Giriş");
        UiKit.Label(card, "Kullanıcı adı", UiTheme.FontSmall, UiTheme.TextDim);
        _user = UiKit.UsernameOnly(UiKit.Input(card, "kullanıcı adın", 20));
        UiKit.Label(card, "Şifre", UiTheme.FontSmall, UiTheme.TextDim);
        _pass = UiKit.Input(card, "şifren", 64, secret: true);
        _acikKal = UiKit.Button(card, "", () => { Settings.AcikKal = !Settings.AcikKal; AcikKalYaz(); }, new Color(1, 1, 1, 0.05f), UiTheme.FontSmall, 70);
        _error = UiKit.ErrorLine(card);
        UiKit.Button(card, "Giriş Yap", DoLogin, UiTheme.AccentDark, UiTheme.FontLarge, 100);
        var alt = new HBoxContainer();
        alt.AddThemeConstantOverride("separation", 12);
        card.AddChild(alt);
        UiKit.Button(alt, "Yeni hesap aç", () => Ui.Show(Ui.Register), null, UiTheme.FontSmall, 80).SizeFlagsHorizontal = SizeFlags.ExpandFill;
        UiKit.Button(alt, "Şifremi unuttum", SifremiUnuttum, null, UiTheme.FontSmall, 80).SizeFlagsHorizontal = SizeFlags.ExpandFill;

        _user.TextSubmitted += _ => _pass.GrabFocus();
        _pass.TextSubmitted += _ => DoLogin();

        // Sağ altta sunucu adresi (test için: kendi bilgisayarın / VPS).
        _serverBtn = UiKit.Button(this, "", ToggleServerPanel, UiTheme.Dark, UiTheme.FontSmall, 70);
        UiKit.Corner(_serverBtn, 1f, 1f, new Vector2(30, 30), new Vector2(400, 70));
        BuildServerPanel();
    }

    void BuildServerPanel()
    {
        var p = new PanelContainer();
        p.AddThemeStyleboxOverride("panel", UiDoku.Kart(32));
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
            KartSec(!string.IsNullOrEmpty(Settings.CihazAnahtari));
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

    void UpdateServerLabel() => _serverBtn.Text = Ui.ServerHost == Settings.DefaultServerHost ? $"Sürüm {Settings.AppVersionName}  •  Sunucu" : "Sunucu: " + Ui.ServerHost;

    public override void OnShow()
    {
        _error.Text = "";
        _pass.Text = "";
        if (string.IsNullOrEmpty(_user.Text)) _user.Text = Settings.LastUser;
        _serverPanel.Visible = false;
        UpdateServerLabel();
        AcikKalYaz();
        _devamHata.Text = "";
        bool kayitli = !string.IsNullOrEmpty(Settings.CihazAnahtari);
        KartSec(kayitli);
        // Uygulama açılınca kayıtlı hesapla kendiliğinden girilir (komut satırından denemelerde değil). Sonradan bu
        // ekrana düşülürse (atılma, kopma) oyuncu kendisi basar.
        if (_ilkAcilis && kayitli && OS.GetCmdlineUserArgs().Length == 0) Callable.From(DevamEt).CallDeferred();
        _ilkAcilis = false;
    }

    void KartSec(bool devam)
    {
        _devamKart.Visible = devam;
        _formKart.Visible = !devam;
        _devamAd.Text = Settings.LastUser;
    }

    void AcikKalYaz() => _acikKal.Text = "Bu cihazda açık kal: " + (Settings.AcikKal ? "EVET" : "HAYIR");

    /// Şifre sormadan, sunucunun verdiği cihaz anahtarıyla gir.
    public void DevamEt()
    {
        _devamHata.Text = "";
        Ui.Run(Ui.CihazlaGirAsync, "Giriş yapılıyor...", e =>
        {
            if (string.IsNullOrEmpty(Settings.CihazAnahtari))
            {
                KartSec(false);
                _error.Text = "Uzun süredir girilmemiş. Şifreni yaz.";
            }
            else _devamHata.Text = GameTexts.Describe(e);
        });
    }

    /// Kurtarma koduyla (Hesap penceresinden önceden alınır) yeni şifre koyar.
    public void SifremiUnuttum() => Ui.Form.Ac("Şifremi unuttum",
        "Hesap bölümünden aldığın kurtarma kodunu ve yeni şifreni yaz. Kodun yoksa şifre yenilenemez.", "Şifremi yenile",
        new[]
        {
            new FormKutusu.Alan("kullanıcı adın", EnFazla: 20, KullaniciAdi: true, Deger: _user.Text), new FormKutusu.Alan("kurtarma kodu (XXXX-XXXX-XXXX-XXXX)", EnFazla: 24),
            new FormKutusu.Alan("yeni şifre", true), new FormKutusu.Alan("yeni şifreyi tekrar yaz", true),
        },
        d => GameTexts.CheckUsername(d[0].Trim()) ?? (d[1].Trim().Length == 0 ? "Kurtarma kodunu yaz." : null)
            ?? GameTexts.CheckPassword(d[2]) ?? (d[2] != d[3] ? "Şifreler aynı değil." : null),
        d => Ui.Client.RecoverAsync(d[0].Trim(), d[1], d[2]),
        r =>
        {
            KartSec(false);
            _pass.Text = "";
            Ui.ShowMessage("Şifren yenilendi", r.Message);
        });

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
