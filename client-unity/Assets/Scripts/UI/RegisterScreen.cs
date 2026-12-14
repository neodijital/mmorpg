// Kayıt ekranı: kullanıcı adı, şifre, şifre tekrar. Başarılı olunca otomatik giriş yapar.

using UnityEngine.UI;

public class RegisterScreen : UiScreen
{
    InputField _user, _pass, _pass2;
    Text _error;

    protected override void Build()
    {
        var card = Card(820, "Yeni Hesap", "Kullanıcı adı 3-20 karakter (İngilizce harf, rakam, _) • Şifre en az 6 karakter");

        _user = UiFactory.UsernameOnly(UiFactory.Size(UiFactory.Input("KullaniciAdi", card, "kullanıcı adı seç", InputField.ContentType.Standard, 20), 84));
        _pass = UiFactory.Size(UiFactory.Input("Sifre", card, "şifre", InputField.ContentType.Password, 64), 84);
        _pass2 = UiFactory.Size(UiFactory.Input("Sifre2", card, "şifreyi tekrar yaz", InputField.ContentType.Password, 64), 84);
        _error = ErrorLine(card);

        UiFactory.Size(UiFactory.Button("KayitOl", card, "Hesabı Oluştur", DoRegister, UiTheme.AccentDark, UiTheme.FontLarge), 100);
        UiFactory.Size(UiFactory.Button("Geri", card, "Geri", OnBack), 80);
    }

    public override void OnShow()
    {
        _error.text = "";
        _pass.text = _pass2.text = "";
    }

    void DoRegister()
    {
        string u = _user.text.Trim(), p = _pass.text;
        string err = GameTexts.CheckUsername(u) ?? GameTexts.CheckPassword(p);
        if (err == null && p != _pass2.text) err = "Şifreler aynı değil.";
        if (err != null)
        {
            _error.text = err;
            return;
        }
        _error.text = "";
        Ui.Run(async () =>
        {
            await Ui.Client.RegisterAsync(u, p);
            Ui.Login.Prefill(u);
            Ui.Toast("Hesabın oluşturuldu!");
            await Ui.LoginAndListAsync(u, p);
        }, "Hesap oluşturuluyor...", e => _error.text = GameTexts.Describe(e));
    }

    public override void OnBack() => Ui.Show(Ui.Login);
}
