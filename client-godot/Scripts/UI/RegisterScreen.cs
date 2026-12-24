// Kayıt ekranı: kullanıcı adı, şifre, şifre tekrar. Başarılı olunca otomatik giriş yapar.

using Godot;

public partial class RegisterScreen : UiScreen
{
    LineEdit _user, _pass, _pass2;
    Label _error;

    protected override void Build()
    {
        var card = UiKit.Card(this, 840, out _);
        UiKit.Title(card, "Yeni Hesap");
        UiKit.Label(card, "Kullanıcı adı 3-20 karakter (İngilizce harf, rakam, _)  •  Şifre en az 6 karakter",
            UiTheme.FontSmall, UiTheme.TextDim, HorizontalAlignment.Center);
        _user = UiKit.UsernameOnly(UiKit.Input(card, "kullanıcı adı seç", 20));
        _pass = UiKit.Input(card, "şifre", 64, secret: true);
        _pass2 = UiKit.Input(card, "şifreyi tekrar yaz", 64, secret: true);
        UiKit.Button(card, "Hesap açarak oyun kurallarını kabul edersin. Kuralları oku",
            () => Ui.ShowMessage("Oyun kuralları", Kurallar.Metin + "\n\n" + Kurallar.Cezalar), new Color(1, 1, 1, 0.05f), UiTheme.FontSmall, 64);
        _error = UiKit.ErrorLine(card);
        UiKit.Button(card, "Hesabı Oluştur", DoRegister, UiTheme.AccentDark, UiTheme.FontLarge, 100);
        UiKit.Button(card, "Geri", OnBack, null, UiTheme.FontNormal, 80);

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
