// Giriş ekranı: kullanıcı adı + şifre, kayıt ekranına geçiş, sunucu adresi ayarı.

using UnityEngine;
using UnityEngine.UI;

public class LoginScreen : UiScreen
{
    InputField _user, _pass, _host;
    Text _error, _serverLabel;
    GameObject _serverPanel;

    protected override void Build()
    {
        // Sol yarıda oyunun adı, sağ yarıda giriş kartı (yatay ekran).
        var title = UiFactory.Text("OyunAdi", Root, GameTexts.GameTitle, UiTheme.FontTitle + 28, TextAnchor.MiddleCenter, UiTheme.Accent);
        title.fontStyle = FontStyle.Bold;
        var trt = title.rectTransform;
        trt.anchorMin = trt.anchorMax = trt.pivot = new Vector2(0.27f, 0.5f);
        trt.anchoredPosition = new Vector2(0, 50);
        trt.sizeDelta = new Vector2(900, 150);
        var sub = UiFactory.Text("AltBaslik", Root, GameTexts.GameSubtitle, UiTheme.FontNormal, TextAnchor.MiddleCenter, UiTheme.TextDim);
        var srt = sub.rectTransform;
        srt.anchorMin = srt.anchorMax = srt.pivot = new Vector2(0.27f, 0.5f);
        srt.anchoredPosition = new Vector2(0, -50);
        srt.sizeDelta = new Vector2(900, 60);

        var card = Card(760, "Giriş", null, 0.73f);

        Label(card, "Kullanıcı adı");
        _user = UiFactory.UsernameOnly(UiFactory.Size(UiFactory.Input("KullaniciAdi", card, "kullanıcı adın", InputField.ContentType.Standard, 20), 84));
        Label(card, "Şifre");
        _pass = UiFactory.Size(UiFactory.Input("Sifre", card, "şifren", InputField.ContentType.Password, 64), 84);
        _error = ErrorLine(card);

        UiFactory.Size(UiFactory.Button("Giris", card, "Giriş Yap", DoLogin, UiTheme.AccentDark, UiTheme.FontLarge), 100);
        UiFactory.Size(UiFactory.Button("Kayit", card, "Hesabın yok mu? Kayıt ol", () => Ui.Show(Ui.Register)), 80);

        // Sağ altta sunucu adresi (test için: kendi bilgisayarın / VPS).
        var srv = UiFactory.Button("Sunucu", Root, "", ToggleServerPanel, new Color(0, 0, 0, 0.35f), UiTheme.FontSmall);
        UiFactory.Place((RectTransform)srv.transform, new Vector2(1f, 0f), new Vector2(-30, 30), new Vector2(560, 70));
        _serverLabel = srv.GetComponentInChildren<Text>();

        BuildServerPanel();
    }

    void BuildServerPanel()
    {
        var p = UiFactory.Panel("SunucuAyari", Root, UiTheme.PanelLight);
        var rt = p.rectTransform;
        UiFactory.Place(rt, new Vector2(1f, 0f), new Vector2(-30, 120), new Vector2(700, 0));
        UiFactory.Column(rt, 16, 32);
        var fit = p.gameObject.AddComponent<ContentSizeFitter>();
        fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        Label(rt, "Login sunucusunun adresi (IP veya alan adı)");
        _host = UiFactory.Size(UiFactory.Input("Adres", rt, "örn. 185.0.0.1", InputField.ContentType.Standard, 100), 90);
        var row = UiFactory.Rect("Butonlar", rt);
        UiFactory.Row(row, 16);
        UiFactory.Size(row, 90);
        UiFactory.Button("Kaydet", row, "Kaydet", () =>
        {
            Ui.SetServerHost(_host.text);
            UpdateServerLabel();
            _serverPanel.SetActive(false);
            Ui.Toast("Sunucu adresi: " + Ui.ServerHost);
        }, UiTheme.AccentDark);
        UiFactory.Button("Vazgec", row, "Vazgeç", () => _serverPanel.SetActive(false));
        _serverPanel = p.gameObject;
        _serverPanel.SetActive(false);
    }

    void ToggleServerPanel()
    {
        _host.text = Ui.ServerHost;
        _serverPanel.SetActive(!_serverPanel.activeSelf);
    }

    void UpdateServerLabel() => _serverLabel.text = "Sunucu: " + Ui.ServerHost + "  (değiştir)";

    public override void OnShow()
    {
        _error.text = "";
        _pass.text = "";
        if (string.IsNullOrEmpty(_user.text)) _user.text = PlayerPrefs.GetString("last_user", "");
        _serverPanel.SetActive(false);
        UpdateServerLabel();
    }

    /// Kayıt ekranından gelince kullanıcı adını doldurmak için.
    public void Prefill(string user) => _user.text = user;

    void DoLogin()
    {
        string u = _user.text.Trim(), p = _pass.text;
        if (u.Length == 0 || p.Length == 0)
        {
            _error.text = "Kullanıcı adı ve şifreyi yaz.";
            return;
        }
        _error.text = "";
        Ui.Run(() => Ui.LoginAndListAsync(u, p), "Giriş yapılıyor...", e => _error.text = GameTexts.Describe(e));
    }

    public override void OnBack()
    {
        if (_serverPanel.activeSelf) _serverPanel.SetActive(false);
        else Application.Quit();
    }
}
