// SettingsPanel'in parçası (partial): Ayarlar → Destek ve kurallar. Hata, öneri ve itiraz GM'lerin listesine düşer
// (sunucu: /sikayetler), cevabı postayla gelir.

using Godot;
using Mmo.Net.Proto;

public partial class SettingsPanel
{
    Control DestekKur(Control ana)
    {
        var v = new VBoxContainer { CustomMinimumSize = new Vector2(0, 560) };
        v.AddThemeConstantOverride("separation", 14);
        ana.AddChild(v);
        UiKit.Label(v, "Yazdığını ekibimiz okur, cevabı posta kutuna gelir.", UiTheme.FontSmall, UiTheme.TextDim);
        var sira = new HBoxContainer();
        sira.AddThemeConstantOverride("separation", 12);
        v.AddChild(sira);
        DestekDugmesi(sira, "Hata bildir", ReportReason.ReportBug, "Ne yaparken oldu, ne görmen gerekirdi? Bulunduğun yer ve sürüm kendiliğinden eklenir.", "Olanı anlat");
        DestekDugmesi(sira, "Öneri yaz", ReportReason.ReportIdea, "Oyunda neyi değiştirmek ya da eklemek isterdin?", "Önerin");
        DestekDugmesi(sira, "Cezaya itiraz et", ReportReason.ReportAppeal, "Neden yanlış olduğunu düşündüğünü yaz.", "İtirazın");
        UiKit.Label(v, "Bir oyuncuyu şikâyet etmek için ona dokunup \"Şikâyet\"e bas ya da Arkadaşlar penceresine adını yaz.", UiTheme.FontSmall, UiTheme.TextDim);
        UiKit.Label(v, "Kurallar", UiTheme.FontNormal, HudArt.Gold);
        UiKit.Label(v, Kurallar.Metin, UiTheme.FontSmall, UiTheme.Text);
        UiKit.Label(v, "Cezalar", UiTheme.FontNormal, HudArt.Gold);
        UiKit.Label(v, Kurallar.Cezalar, UiTheme.FontSmall, UiTheme.Text);
        return v;
    }

    static void DestekDugmesi(Control sira, string ad, ReportReason sebep, string aciklama, string ipucu)
    {
        var b = UiKit.Button(sira, ad, () => GameUI.Instance?.Yazi.Yaz(ad, aciklama, ipucu,
            yazi => NetworkManager.Instance.Client.Report(sebep, yazi)), UiTheme.Button, UiTheme.FontNormal, 90);
        b.SizeFlagsHorizontal = SizeFlags.ExpandFill;
    }
}
