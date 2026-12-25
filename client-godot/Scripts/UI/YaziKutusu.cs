// Üstte açılan yazı kutusu: oyuncu şikâyeti, hata bildirimi, öneri, itiraz (HudScreen, Ayarlar → Destek, giriş ekranı).
// Başlık, açıklama, istenirse seçenek düğmeleri ve bir açma kapama satırı, yazı alanı. Gönderince onGonder çalışır.

using System;
using Godot;
using Mmo.Net.Proto;

public partial class YaziKutusu : ColorRect
{
    public const int EnFazla = 300;   // sunucu: reportNoteMax

    static readonly (ReportReason sebep, string ad)[] Sebepler =
    {
        (ReportReason.ReportAbuse, "Küfür, taciz"), (ReportReason.ReportCheat, "Hile, bot"), (ReportReason.ReportScam, "Dolandırıcılık"),
        (ReportReason.ReportAdvert, "Reklam, satış"), (ReportReason.ReportName, "Uygunsuz ad"), (ReportReason.ReportOther, "Diğer"),
    };

    static readonly (ReportReason sebep, string ad)[] Konular =
    {
        (ReportReason.ReportBug, "Hata"), (ReportReason.ReportQuestion, "Soru"), (ReportReason.ReportIdea, "Öneri"),
        (ReportReason.ReportAccount, "Hesap sorunu"), (ReportReason.ReportAppeal, "Cezaya itiraz"),
    };

    readonly Label _baslik, _aciklama, _sayac;
    readonly GridContainer _secenekler;
    readonly TextEdit _yazi;
    readonly OnayKutusu _ek;
    readonly Button _gonder;
    Action<int, string, bool> _onGonder;
    int _secili = -1, _enAz;
    bool _ekAcik;
    string _ekYazi = "";

    public YaziKutusu()
    {
        Color = new Color(0, 0, 0, 0.6f);
        var v = UiKit.Card(this, 1100, out var panel);
        panel.AddThemeStyleboxOverride("panel", UiDoku.Pencere(36));
        _baslik = UiKit.Title(v, "", UiTheme.FontLarge);
        _aciklama = UiKit.Label(v, "", UiTheme.FontSmall, UiTheme.TextDim, HorizontalAlignment.Center);
        _secenekler = new GridContainer { Columns = 3 };
        _secenekler.AddThemeConstantOverride("h_separation", 12);
        _secenekler.AddThemeConstantOverride("v_separation", 12);
        v.AddChild(_secenekler);
        _yazi = new TextEdit { CustomMinimumSize = new Vector2(0, 170), WrapMode = TextEdit.LineWrappingMode.Boundary };
        _yazi.AddThemeFontSizeOverride("font_size", UiTheme.FontSmall);
        _yazi.AddThemeStyleboxOverride("normal", UiTheme.Box(UiTheme.InputBg, 16));
        _yazi.AddThemeStyleboxOverride("focus", UiTheme.Box(UiTheme.InputBg, 16));
        _yazi.TextChanged += Yenile;
        v.AddChild(_yazi);
        _sayac = UiKit.Label(v, "", UiTheme.FontSmall - 4, UiTheme.TextDim, HorizontalAlignment.Right);
        _ek = UiKit.Add(v, new OnayKutusu("", acik => _ekAcik = acik));
        var sira = new HBoxContainer();
        sira.AddThemeConstantOverride("separation", 16);
        v.AddChild(sira);
        UiKit.Button(sira, "Vazgeç", Kapat, null, UiTheme.FontNormal, 90).SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _gonder = UiKit.Button(sira, "Gönder", Gonder, UiTheme.AccentDark, UiTheme.FontNormal, 90);
        _gonder.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        Visible = false;
    }

    /// Oyuncu şikâyeti: sebep seçilir, yazı isteğe bağlı, "Engelle de" açılabilir. onGonder(sebep, yazı, engelle).
    public void Sikayet(string oyuncu, Action<ReportReason, string, bool> onGonder)
    {
        Ac($"{oyuncu}: şikâyet et", "Son sohbet mesajları ve yeri kayda kendiliğinden eklenir. Şikâyet ettiğini göremez.", "Ne oldu? (yazmasan da olur)", 0,
            (i, yazi, engelle) => onGonder(Sebepler[i].sebep, yazi, engelle));
        Secenekler(Sebepler);
        _ekYazi = "Bu oyuncuyu engelle de";
        Yenile();
    }

    void Secenekler((ReportReason sebep, string ad)[] liste)
    {
        for (int i = 0; i < liste.Length; i++)
        {
            int no = i;
            var b = UiKit.Button(_secenekler, liste[i].ad, () => Sec(no), UiTheme.Button, UiTheme.FontSmall, 80);
            b.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        }
        _secenekler.Visible = true;
    }

    /// Yeni destek talebi: konu seçilir, olan anlatılır.
    public void Talep(Action<ReportReason, string> onGonder)
    {
        Ac("Yeni destek talebi", "Bulunduğun yer ve oyun sürümü kendiliğinden eklenir. Şifreni yazma, kimse senden istemez.", "Ne oldu, ne bekliyordun?", 10,
            (i, yazi, _) => onGonder(Konular[i].sebep, yazi));
        Secenekler(Konular);
        Yenile();
    }

    /// Yalnız yazı: hata, öneri, itiraz.
    public void Yaz(string baslik, string aciklama, string ipucu, Action<string> onGonder) =>
        Ac(baslik, aciklama, ipucu, 10, (_, yazi, _) => onGonder(yazi));

    void Ac(string baslik, string aciklama, string ipucu, int enAz, Action<int, string, bool> onGonder)
    {
        foreach (var c in _secenekler.GetChildren()) { _secenekler.RemoveChild(c); c.QueueFree(); }
        _secenekler.Visible = false;
        _baslik.Text = baslik;
        _aciklama.Text = aciklama;
        _yazi.PlaceholderText = ipucu;
        _yazi.Text = "";
        _enAz = enAz;
        _onGonder = onGonder;
        _secili = -1;
        _ekAcik = false;
        _ekYazi = "";
        Visible = true;
        MoveToFront();
        Yenile();
    }

    /// Sebep seç (deneme aracı da kullanır).
    public void Sec(int no) { _secili = no; Yenile(); }
    public void YaziYaz(string s) { _yazi.Text = s; Yenile(); }

    void Yenile()
    {
        if (_yazi.Text.Length > EnFazla)
        {
            _yazi.Text = _yazi.Text.Substring(0, EnFazla);
            _yazi.SetCaretLine(_yazi.GetLineCount() - 1);
            _yazi.SetCaretColumn(_yazi.GetLine(_yazi.GetLineCount() - 1).Length);
        }
        int n = _yazi.Text.Trim().Length;
        _sayac.Text = n < _enAz ? $"en az {_enAz} harf" : $"{_yazi.Text.Length} / {EnFazla}";
        for (int i = 0; i < _secenekler.GetChildCount(); i++)
            UiKit.SetButtonColor((Button)_secenekler.GetChild(i), i == _secili ? UiTheme.AccentDark : UiTheme.Button);
        _ek.Visible = _ekYazi != "";
        _ek.Text = _ekYazi;
        _ek.Isaretli = _ekAcik;
        _gonder.Disabled = n < _enAz || (_secenekler.Visible && _secili < 0);
    }

    public void Gonder()
    {
        if (_gonder.Disabled) return;
        var is_ = _onGonder;
        string yazi = _yazi.Text.Trim();
        Kapat();
        is_?.Invoke(_secili, yazi, _ekAcik);
    }

    public void Kapat()
    {
        _yazi.ReleaseFocus();
        Visible = false;
    }
}
