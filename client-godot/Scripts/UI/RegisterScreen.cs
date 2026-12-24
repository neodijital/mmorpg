// Kayıt ekranı: kullanıcı adı, şifre, şifre tekrar. Başarılı olunca otomatik giriş yapar.

using Godot;

public partial class RegisterScreen : UiScreen
{
    LineEdit _user, _pass, _pass2;
    Label _error;

    protected override void Build()
    {
        // Giriş ekranıyla aynı yerleşim: solda oyunun adı, sağda kart.
        UiKit.OyunAdi(this);
        var card = UiKit.Card(this, 800, out _, 0.72f);
        UiKit.Title(card, "Yeni Hesap");
        UiKit.Label(card, "Kullanıcı adı (3-20 harf ya da rakam, Türkçe harf olmaz)", UiTheme.FontSmall, UiTheme.TextDim);
        _user = UiKit.UsernameOnly(UiKit.Input(card, "kullanıcı adı seç", 20));
        UiKit.Label(card, "Şifre (en az 6 karakter)", UiTheme.FontSmall, UiTheme.TextDim);
        _pass = UiKit.Input(card, "şifre", 64, secret: true);
        _pass2 = UiKit.Input(card, "şifreyi tekrar yaz", 64, secret: true);
        _error = UiKit.ErrorLine(card);
        UiKit.Button(card, "Hesabı Oluştur", DoRegister, UiTheme.AccentDark, UiTheme.FontLarge, 100);
        UiKit.Label(card, "Hesap açarak oyun kurallarını kabul edersin.", UiTheme.FontSmall, UiTheme.TextDim, HorizontalAlignment.Center);
        var alt = new HBoxContainer();
        alt.AddThemeConstantOverride("separation", 12);
        card.AddChild(alt);
        UiKit.Button(alt, "Geri", OnBack, null, UiTheme.FontSmall, 80).SizeFlagsHorizontal = SizeFlags.ExpandFill;
        UiKit.Button(alt, "Kuralları oku", () => Ui.ShowMessage("Oyun kuralları", Kurallar.Metin + "\n\n" + Kurallar.Cezalar),
            null, UiTheme.FontSmall, 80).SizeFlagsHorizontal = SizeFlags.ExpandFill;

        _user.TextSubmitted += _ => _pass.GrabFocus();
        _pass.TextSubmitted += _ => _pass2.GrabFocus();
        _pass2.TextSubmitted += _ => DoRegister();
    }

    public override void OnShow()
    {
        _error.Text = "";
        _pass.Text = _pass2.Text = "";
    }

    void DoRegister()
    {
        string u = _user.Text.Trim(), p = _pass.Text;
        string err = GameTexts.CheckUsername(u) ?? GameTexts.CheckPassword(p);
        if (err == null && p != _pass2.Text) err = "Şifreler aynı değil.";
        if (err != null)
        {
            _error.Text = err;
            return;
        }
        _error.Text = "";
        Ui.Run(async () =>
        {
            await Ui.Client.RegisterAsync(u, p);
            Ui.Login.Prefill(u);
            Ui.Toast("Hesabın oluşturuldu!");
            await Ui.LoginAndListAsync(u, p);
        }, "Hesap oluşturuluyor...", e => _error.Text = GameTexts.Describe(e));
    }

    public override void OnBack() => Ui.Show(Ui.Login);
}
