// Üstte açılan küçük form: şifre değiştirme, kurtarma kodu, silme onayı, unutulan şifre (HesapPaneli, giriş ekranı).
// Gönderince iş çalışır; olmazsa sebep formun içinde yazar ve yazılanlar kalır, olursa form kapanır.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Godot;
using Mmo.Net.Proto;

public partial class FormKutusu : ColorRect
{
    public readonly record struct Alan(string Ipucu, bool Gizli = false, int EnFazla = 64, bool KullaniciAdi = false, string Deger = "");

    readonly Label _baslik, _aciklama, _hata;
    readonly VBoxContainer _alanKutu;
    readonly Button _gonder;
    readonly List<LineEdit> _alanlar = new List<LineEdit>();
    Func<string[], string> _kontrol;
    Func<string[], Task<AccountResult>> _is;
    Action<AccountResult> _oldu;

    public FormKutusu()
    {
        Color = new Color(0, 0, 0, 0.6f);
        var v = UiKit.Card(this, 900, out var panel);
        panel.AddThemeStyleboxOverride("panel", UiDoku.Pencere(36));
        _baslik = UiKit.Title(v, "", UiTheme.FontLarge);
        _aciklama = UiKit.Label(v, "", UiTheme.FontSmall, UiTheme.TextDim, HorizontalAlignment.Center);
        _alanKutu = new VBoxContainer();
        _alanKutu.AddThemeConstantOverride("separation", 12);
        v.AddChild(_alanKutu);
        _hata = UiKit.ErrorLine(v);
        var sira = new HBoxContainer();
        sira.AddThemeConstantOverride("separation", 16);
        v.AddChild(sira);
        UiKit.Button(sira, "Vazgeç", Kapat, null, UiTheme.FontNormal, 90).SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _gonder = UiKit.Button(sira, "", Gonder, UiTheme.AccentDark, UiTheme.FontNormal, 90);
        _gonder.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        Visible = false;
    }

    /// kontrol: göndermeden önce bakılır, hata cümlesi ya da null. oldu: iş başarıyla bitince.
    public void Ac(string baslik, string aciklama, string dugme, Alan[] alanlar, Func<string[], string> kontrol,
        Func<string[], Task<AccountResult>> is_, Action<AccountResult> oldu, bool tehlikeli = false)
    {
        _baslik.Text = baslik;
        _aciklama.Text = aciklama;
        _hata.Text = "";
        _gonder.Text = dugme;
        UiKit.SetButtonColor(_gonder, tehlikeli ? UiTheme.Danger : UiTheme.AccentDark);
        AlanlariSil();
        for (int i = 0; i < alanlar.Length; i++)
        {
            var a = alanlar[i];
            var e = UiKit.Input(_alanKutu, a.Ipucu, a.EnFazla, secret: a.Gizli);
            if (a.KullaniciAdi) UiKit.UsernameOnly(e);
            e.Text = a.Deger;
            int no = i;
            e.TextSubmitted += _ => { if (no + 1 < _alanlar.Count) _alanlar[no + 1].GrabFocus(); else Gonder(); };
            _alanlar.Add(e);
        }
        _kontrol = kontrol;
        _is = is_;
        _oldu = oldu;
        Visible = true;
        MoveToFront();
    }

    /// Yazılan şifre ekrandan ve bellekten kalksın diye alanlar her kapanışta silinir.
    void AlanlariSil()
    {
        foreach (var e in _alanlar) { _alanKutu.RemoveChild(e); e.QueueFree(); }
        _alanlar.Clear();
    }

    /// Alanı doldur (deneme aracı kullanır).
    public void Yaz(int no, string s) => _alanlar[no].Text = s;
    public string Hata => _hata.Text;

    public void Gonder()
    {
        var d = _alanlar.ConvertAll(e => e.Text).ToArray();
        _hata.Text = _kontrol?.Invoke(d) ?? "";
        if (_hata.Text != "") return;
        GameUI.Instance.Run(async () =>
        {
            var r = await _is(d);
            if (!r.Ok) { _hata.Text = r.Message; return; }
            var oldu = _oldu;
            Kapat();
            oldu?.Invoke(r);
        }, "Lütfen bekle...", e => _hata.Text = GameTexts.Describe(e));
    }

    public void Kapat()
    {
        foreach (var e in _alanlar) e.ReleaseFocus();
        AlanlariSil();
        _kontrol = null;
        _is = null;
        _oldu = null;
        Visible = false;
    }
}
