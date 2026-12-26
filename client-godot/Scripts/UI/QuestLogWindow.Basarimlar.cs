// Görevler penceresinin beşinci sekmesi: Başarımlar (server/data/basarimlar.yaml). Üstte puan ve kazanılan unvanlar
// (dokununca seçilir, adın altında görünür), altta konularına göre başarımlar. Ödül yalnız puan ve unvandır.
// Tanımlar GameData'dan, ilerleme sekme açılınca sunucudan gelir (AchievementList).

using System.Collections.Generic;
using Godot;
using Mmo.Net.Proto;

public partial class QuestLogWindow
{
    /// Başarımlar sekmesiyle aç; ilerleme sunucudan yeniden istenir.
    public void OpenAchievements()
    {
        _sekme = Sekme.Basarimlar;
        Client.AskAchievements();
        Open();
    }

    public void OnAchievements(AchievementList _)
    {
        if (_sekme == Sekme.Basarimlar) Yenile();
    }

    void RefreshAchievements()
    {
        _reset.Visible = false;
        var l = Client.Achievements;
        if (l == null)
        {
            _summary.Text = "";
            UiKit.Label(_list, "Yükleniyor...", UiTheme.FontSmall, UiTheme.TextDim);
            return;
        }
        var durum = new Dictionary<string, AchievementProgress>();
        foreach (var e in l.Entries) durum[e.Id] = e;
        int biten = 0, toplam = 0, enCok = 0;
        foreach (var d in GameDB.Basarimlar)
        {
            toplam += d.Steps.Count;
            foreach (var s in d.Steps) enCok += s.Points;
            if (durum.TryGetValue(d.Id, out var p)) biten += p.StepsDone;
        }
        _summary.Text = $"{UiKit.Sayi(l.Points)}/{UiKit.Sayi(enCok)} başarım puanı · {biten}/{toplam} basamak. Başarımlar güç vermez, unvan kazandırır.";
        _list.AddChild(UnvanKarti(l));

        string grup = null;
        GridContainer izgara = null;
        foreach (var d in GameDB.Basarimlar)
        {
            if (d.Group != grup)
            {
                grup = d.Group;
                UiKit.Label(_list, grup, UiTheme.FontNormal, HudArt.Gold);
                izgara = UiKit.Add(_list, new GridContainer { Columns = 2, SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Pass });
                izgara.AddThemeConstantOverride("h_separation", 14);
                izgara.AddThemeConstantOverride("v_separation", 14);
            }
            izgara.AddChild(BasarimKarti(d, durum.GetValueOrDefault(d.Id)));
        }
    }

    static PanelContainer BasarimPaneli(Color zemin, Color kenar)
    {
        var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.Fill, MouseFilter = MouseFilterEnum.Pass };
        var sb = UiTheme.Box(zemin, 16);
        sb.BorderColor = kenar;
        sb.SetBorderWidthAll(2);
        sb.SetCornerRadiusAll(12);
        card.AddThemeStyleboxOverride("panel", sb);
        return card;
    }

    Control UnvanKarti(AchievementList l)
    {
        var card = BasarimPaneli(UiTheme.PanelLight, new Color(HudArt.Gold, 0.55f));
        var v = UiKit.Add(card, new VBoxContainer { MouseFilter = MouseFilterEnum.Pass });
        v.AddThemeConstantOverride("separation", 10);
        string ust = l.FixedTitle != "" ? $"Şu an \"{l.FixedTitle}\" unvanın görünüyor; süresi bitince seçtiğin döner."
            : l.Titles.Count == 0 ? "Henüz unvanın yok. Aşağıda yanında unvan yazan basamakları tamamla."
            : "Adının altında görünecek unvanı seç:";
        UiKit.Label(v, ust, UiTheme.FontSmall - 2, UiTheme.TextDim);
        if (l.Titles.Count == 0) return card;
        var sira = UiKit.Add(v, new HFlowContainer { MouseFilter = MouseFilterEnum.Pass });
        sira.AddThemeConstantOverride("h_separation", 10);
        sira.AddThemeConstantOverride("v_separation", 10);
        void Sec(string yazi, string unvan)
        {
            var b = SmallButton(sira, yazi, () => Client.SelectTitle(unvan), l.Title == unvan ? UiTheme.AccentDark : null);
            b.MouseFilter = MouseFilterEnum.Pass;
        }
        Sec("Unvansız", "");
        foreach (string u in l.Titles) Sec(u, u);
        return card;
    }

    static Control BasarimKarti(AchievementDef d, AchievementProgress p)
    {
        int biten = Mathf.Min(p?.StepsDone ?? 0, d.Steps.Count);
        long deger = p?.Value ?? 0;
        bool tamam = biten == d.Steps.Count;
        var siradaki = d.Steps[tamam ? biten - 1 : biten];
        var card = BasarimPaneli(tamam ? new Color(0.10f, 0.17f, 0.11f, 0.97f) : UiTheme.PanelLight, tamam ? new Color(Done, 0.6f) : new Color(0.3f, 0.32f, 0.38f));
        var yan = UiKit.Add(card, new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore });
        yan.AddThemeConstantOverride("separation", 16);
        yan.AddChild(new BasarimMadalyasi(d.Id, biten, d.Steps.Count, tamam ? 1f : (float)deger / siradaki.Need));
        var v = UiKit.Add(yan, new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        v.AddThemeConstantOverride("separation", 6);

        var bas = UiKit.Add(v, new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore });
        var ad = UiKit.Label(bas, d.Name, UiTheme.FontSmall + 2, biten > 0 ? UiTheme.Text : UiTheme.TextDim);
        ad.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        UiKit.Add(bas, new BasamakNoktalari(biten, d.Steps.Count));

        UiKit.Label(v, d.Description.Replace("{n}", UiKit.Sayi(siradaki.Need)), UiTheme.FontSmall - 4, UiTheme.TextDim);
        v.AddChild(Bar(tamam ? 1f : (float)deger / siradaki.Need, tamam ? Done : UiTheme.Accent));

        var alt = UiKit.Add(v, new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore });
        alt.AddThemeConstantOverride("separation", 12);
        var sayi = UiKit.Label(alt, tamam ? "✓ Tamamlandı" : $"{UiKit.Sayi(deger)}/{UiKit.Sayi(siradaki.Need)}", UiTheme.FontSmall - 4, tamam ? Done : UiTheme.Text);
        sayi.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        string odul = tamam ? siradaki.Title : $"+{siradaki.Points} puan" + (siradaki.Title != "" ? $" · Unvan: {siradaki.Title}" : "");
        if (odul != "") UiKit.Label(alt, odul, UiTheme.FontSmall - 4, HudArt.Gold, HorizontalAlignment.Right).AutowrapMode = TextServer.AutowrapMode.Off;
        sayi.AutowrapMode = TextServer.AutowrapMode.Off;
        return card;
    }
}

/// Başarımın basamakları: dolu ve boş noktalar.
public partial class BasamakNoktalari : Control
{
    readonly int _dolu, _hepsi;

    public BasamakNoktalari(int dolu, int hepsi)
    {
        (_dolu, _hepsi) = (dolu, hepsi);
        CustomMinimumSize = new Vector2(hepsi * 24, 24);
        SizeFlagsVertical = SizeFlags.ShrinkCenter;
        MouseFilter = MouseFilterEnum.Ignore;
    }

    public override void _Draw()
    {
        for (int i = 0; i < _hepsi; i++)
        {
            var c = new Vector2(12 + i * 24, Size.Y / 2);
            if (i < _dolu) DrawCircle(c, 8, HudArt.Gold);
            else DrawArc(c, 7, 0, Mathf.Tau, 20, new Color(HudArt.Gold, 0.45f), 2.5f, true);
        }
    }
}
