// Karakter seçme ekranındaki "Hesap" penceresi: şifre, kurtarma kodu, karakter silme ve geri alma, hesap silme.
// İşlemleri login sunucusu yapar (server/internal/login/account.go); hepsi FormKutusu'ndan geçer.

using System;
using System.Threading.Tasks;
using Godot;
using Mmo.Net.Proto;

public partial class HesapPaneli : ColorRect
{
    readonly GameUI _ui;
    readonly Label _ad, _kodDurum;
    readonly VBoxContainer _karakterler;

    public HesapPaneli(GameUI ui)
    {
        _ui = ui;
        Color = new Color(0, 0, 0, 0.6f);
        var v = UiKit.Card(this, 1100, out var panel);
        panel.AddThemeStyleboxOverride("panel", UiDoku.Pencere(36));
        UiKit.Title(v, "Hesap", UiTheme.FontLarge);
        _ad = UiKit.Label(v, "", UiTheme.FontNormal, null, HorizontalAlignment.Center);
        _kodDurum = UiKit.Label(v, "", UiTheme.FontSmall, UiTheme.TextDim, HorizontalAlignment.Center);
        var sira = Sira(v);
        Genis(UiKit.Button(sira, "Şifreyi değiştir", SifreDegistir, UiTheme.Button, UiTheme.FontNormal, 90));
        Genis(UiKit.Button(sira, "Kurtarma kodu al", KodAl, UiTheme.Button, UiTheme.FontNormal, 90));
        _karakterler = new VBoxContainer();
        _karakterler.AddThemeConstantOverride("separation", 10);
        v.AddChild(_karakterler);
        var alt = Sira(v);
        Genis(UiKit.Button(alt, "Hesabımı sil", HesapSil, UiTheme.Danger, UiTheme.FontNormal, 90));
        Genis(UiKit.Button(alt, "Kapat", Kapat, null, UiTheme.FontNormal, 90));
        Visible = false;
    }

    static HBoxContainer Sira(Node ana)
    {
        var h = new HBoxContainer();
        h.AddThemeConstantOverride("separation", 16);
        ana.AddChild(h);
        return h;
    }

    static void Genis(Button b) => b.SizeFlagsHorizontal = SizeFlags.ExpandFill;

    public void Ac()
    {
        Yenile();
        Visible = true;
        MoveToFront();
    }

    public void Kapat() => Visible = false;

    void Yenile()
    {
        var l = _ui.Characters;
        _ad.Text = _ui.Username;
        bool kod = l?.HasRecovery ?? false;
        _kodDurum.Text = kod
            ? "Kurtarma kodun var. Şifreni unutursan giriş ekranında \"Şifremi unuttum\"a bas."
            : "Kurtarma kodun yok. Şifreni unutursan hesabını geri almanın yolu bu kod, şimdi al ve bir yere yaz.";
        _kodDurum.AddThemeColorOverride("font_color", kod ? UiTheme.TextDim : HudArt.Gold);
        foreach (var c in _karakterler.GetChildren()) { _karakterler.RemoveChild(c); c.QueueFree(); }
        if (l == null) return;
        foreach (var c in l.Characters)
            Satir($"{c.Name}  •  Seviye {c.Level} {GameTexts.ClassName(c.Class)}", UiTheme.Text, "Sil", UiTheme.Danger, () => KarakterSil(c));
        foreach (var d in l.Deleted)
        {
            var son = DateTimeOffset.FromUnixTimeMilliseconds(d.RestoreUntilMs).LocalDateTime;
            Satir($"{d.Name}  •  Seviye {d.Level}, silindi. Son gün: {son.ToString("d MMMM", UiKit.Tr)}", UiTheme.TextDim, "Geri al", UiTheme.AccentDark, () => GeriAl(d));
        }
    }

    void Satir(string yazi, Color renk, string dugme, Color dugmeRengi, Action bas)
    {
        var h = Sira(_karakterler);
        var y = UiKit.Label(h, yazi, UiTheme.FontSmall, renk);
        y.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        y.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        UiKit.Button(h, dugme, bas, dugmeRengi, UiTheme.FontSmall, 66).CustomMinimumSize = new Vector2(190, 66);
    }

    public void SifreDegistir() => _ui.Form.Ac("Şifreyi değiştir", "Diğer cihazlardaki açık girişler kapanır.", "Değiştir",
        new[] { new FormKutusu.Alan("şimdiki şifren", true), new FormKutusu.Alan("yeni şifre", true), new FormKutusu.Alan("yeni şifreyi tekrar yaz", true) },
        d => GameTexts.CheckPassword(d[1]) ?? (d[1] != d[2] ? "Şifreler aynı değil." : null),
        d => _ui.SifreDegistirAsync(d[0], d[1]),
        r =>
        {
            if (_ui.Characters != null) _ui.Characters.HasRecovery = false; // eski kod şifreyle birlikte düşer
            Yenile();
            _ui.ShowMessage("Şifren değişti", r.Message);
        });

    public void KodAl() => _ui.Form.Ac("Kurtarma kodu", "Yeni kod alınca eskisi geçmez olur. Kodu görmek için şifreni yaz.", "Kodu al",
        new[] { new FormKutusu.Alan("şifren", true) }, null,
        d => _ui.Client.RecoveryCodeAsync(d[0]),
        r =>
        {
            _ui.Characters.HasRecovery = true;
            Yenile();
            _ui.ShowConfirm("Kurtarma kodun", r.Message, "Kopyala", () =>
            {
                DisplayServer.ClipboardSet(r.Code);
                _ui.Toast("Kod kopyalandı. Güvenli bir yere yapıştır.");
            }, iptal: "Yazdım, kapat", one: r.Code);
        });

    public void KarakterSil(CharacterSummary c) => _ui.Form.Ac($"{c.Name} silinsin mi?",
        "Seviyesi, çantası ve görevleri gider. 7 gün içinde buradan geri alabilirsin, sonra geri gelmez. Banka hesabına ait olduğu için kalır.\nOnaylamak için karakterin adını yaz.",
        "Sil", new[] { new FormKutusu.Alan(c.Name, EnFazla: 16) },
        d => d[0].Trim() != c.Name ? "Karakterin adını aynen yaz: " + c.Name : null,
        d => ListeyleBirlikte(_ui.Client.DeleteCharacterAsync(c.Id, d[0].Trim())),
        ListeDegisti, tehlikeli: true);

    public void GeriAl(DeletedCharacter d) => _ui.Run(async () =>
    {
        var r = await ListeyleBirlikte(_ui.Client.RestoreCharacterAsync(d.Id));
        if (r.Ok) ListeDegisti(r);
        else _ui.ShowMessage("Olmadı", r.Message);
    }, "Lütfen bekle...");

    /// İşlem olduysa karakter listesini aynı bekleme içinde yeniler (GameUI.Run iç içe çalışmaz).
    async Task<AccountResult> ListeyleBirlikte(Task<AccountResult> islem)
    {
        var r = await islem;
        if (r.Ok) await _ui.RefreshCharactersAsync();
        return r;
    }

    void ListeDegisti(AccountResult r)
    {
        Yenile();
        _ui.CharacterSelect.OnShow();
        _ui.Toast(r.Message);
    }

    public void HesapSil() => _ui.Form.Ac("Hesabın silinsin mi?",
        "Bütün karakterlerin, bankan ve Gold'un 30 gün sonra kalıcı olarak gider. Bu süre içinde giriş yaparsan silme iptal olur.\nOnaylamak için şifreni yaz.",
        "Hesabımı sil", new[] { new FormKutusu.Alan("şifren", true) }, null,
        d => _ui.Client.DeleteAccountAsync(d[0]),
        r =>
        {
            Kapat();
            _ui.Logout();
            _ui.ShowMessage("Hesabın silinecek", r.Message);
        }, tehlikeli: true);
}
