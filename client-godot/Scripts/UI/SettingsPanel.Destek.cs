// SettingsPanel'in parçası (partial): Ayarlar → Destek ve kurallar. Hata, soru, öneri ve itiraz numaralı bir talep
// olur (sunucu: internal/game/ticket.go); yazışma Taleplerim penceresinde (TalepWindow.cs).

using Godot;

public partial class SettingsPanel
{
    Control DestekKur(Control ana)
    {
        var v = new VBoxContainer { CustomMinimumSize = new Vector2(0, 560) };
        v.AddThemeConstantOverride("separation", 14);
        ana.AddChild(v);
        UiKit.Label(v, "Hata, soru, öneri, hesap sorunu ya da cezaya itiraz: talep aç, ekibimiz cevap yazsın.", UiTheme.FontSmall, UiTheme.TextDim);
        var sira = new HBoxContainer();
        sira.AddThemeConstantOverride("separation", 12);
        v.AddChild(sira);
        UiKit.Button(sira, "Yeni talep aç", TalepWindow.YeniTalep, UiTheme.Button, UiTheme.FontNormal, 90).SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _talepler = UiKit.Button(sira, "Taleplerim", () => OnTalepler?.Invoke(), UiTheme.AccentDark, UiTheme.FontNormal, 90);
        _talepler.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        UiKit.Label(v, "Bir oyuncuyu şikâyet etmek için onu seç, üstte adının yazdığı kutuya dokunup \"Şikâyet\"e bas ya da Arkadaşlar penceresine adını yaz.", UiTheme.FontSmall, UiTheme.TextDim);
        UiKit.Label(v, "Kurallar", UiTheme.FontNormal, HudArt.Gold);
        UiKit.Label(v, Kurallar.Metin, UiTheme.FontSmall, UiTheme.Text);
        UiKit.Label(v, "Cezalar", UiTheme.FontNormal, HudArt.Gold);
        UiKit.Label(v, Kurallar.Cezalar, UiTheme.FontSmall, UiTheme.Text);
        return v;
    }

    public System.Action OnTalepler;
    Button _talepler;

    void DestekYenile()
    {
        int n = NetworkManager.Instance?.Client?.UnreadTickets ?? 0;
        _talepler.Text = n > 0 ? $"Taleplerim ({n} yeni cevap)" : "Taleplerim";
    }
}
