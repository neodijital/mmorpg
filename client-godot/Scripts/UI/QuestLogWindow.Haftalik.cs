// Görevler penceresinin Haftalık sekmesi: haftanın hedefleri (server/data/hedefler.yaml), ödülleri ve hepsi bitince büyük
// ödül. İlerleme sekme açılınca sunucudan istenir (WeeklyGoals).

using System;
using Godot;
using Mmo.Net.Proto;

public partial class QuestLogWindow
{
    /// "Git" düğmesi: kule | zindan (HudScreen ilgili pencereyi açar).
    public Action<string> OnGit;

    public void OpenWeekly()
    {
        _sekme = Sekme.Haftalik;
        Client.AskWeekly();
        Open();
    }

    public void OnWeekly(WeeklyGoals _)
    {
        if (_sekme == Sekme.Haftalik) Yenile();
    }

    void RefreshWeekly()
    {
        _reset.Visible = false;
        var g = Client.Weekly;
        if (g == null)
        {
            _summary.Text = "";
            UiKit.Label(_list, "Yükleniyor...", UiTheme.FontSmall, UiTheme.TextDim);
            return;
        }
        int alinan = 0;
        for (int i = 0; i < g.Goals.Count; i++) if (g.Claimed[i]) alinan++;
        bool kucuk = (Client.Me?.Level ?? 0) < g.MinLevel;
        _summary.Text = kucuk ? $"Haftalık hedefler {g.MinLevel}. seviyede açılır."
            : $"Bu haftanın hedefleri: {alinan}/{g.Goals.Count} tamam. Yenilenme: {EventsWindow.When(g.EndsMs)}.";

        // Büyük ödül.
        bool hepsi = alinan == g.Goals.Count && g.Goals.Count > 0;
        var bk = BasarimPaneli(new Color(0.17f, 0.13f, 0.06f, 0.97f), new Color(HudArt.Gold, hepsi && !g.PrizeClaimed ? 1f : 0.5f));
        _list.AddChild(bk);
        var bh = UiKit.Add(bk, new HBoxContainer { MouseFilter = MouseFilterEnum.Pass });
        bh.AddThemeConstantOverride("separation", 16);
        foreach (var e in g.Prize) KulePencere.EsyaSimge(bh, e, 84);
        var bv = UiKit.Add(bh, new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = MouseFilterEnum.Ignore });
        UiKit.Label(bv, "Haftanın büyük ödülü", UiTheme.FontNormal, HudArt.Gold);
        var oduller = new System.Collections.Generic.List<string>();
        foreach (var e in g.Prize) oduller.Add(KulePencere.Esya(e));
        UiKit.Label(bv, $"Bütün hedeflerin ödülünü alınca: {string.Join(", ", oduller)}", UiTheme.FontSmall - 2, UiTheme.Text);
        if (g.PrizeClaimed) UiKit.Label(bh, "✓ Alındı", UiTheme.FontSmall, Done).VerticalAlignment = VerticalAlignment.Center;
        else
        {
            var b = SmallButton(bh, "Ödülü al", () => Client.ClaimWeekly(""), new Color(0.2f, 0.5f, 0.25f));
            b.Disabled = !hepsi || kucuk;
            b.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            b.CustomMinimumSize = new Vector2(220, 74);
        }

        for (int i = 0; i < g.Goals.Count; i++)
        {
            var h = g.Goals[i];
            long deger = Math.Min(g.Values[i], h.Need);
            bool tamam = deger >= h.Need, aldi = g.Claimed[i];
            var k = BasarimPaneli(tamam ? new Color(0.10f, 0.17f, 0.11f, 0.97f) : UiTheme.PanelLight, tamam ? new Color(Done, 0.6f) : new Color(0.3f, 0.32f, 0.38f));
            _list.AddChild(k);
            var s = UiKit.Add(k, new HBoxContainer { MouseFilter = MouseFilterEnum.Pass });
            s.AddThemeConstantOverride("separation", 18);
            s.AddChild(new BasarimMadalyasi(h.Id, tamam ? 1 : 0, 1, (float)deger / h.Need, 112));
            var v = UiKit.Add(s, new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
            v.AddThemeConstantOverride("separation", 6);
            var ust = UiKit.Add(v, new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore });
            UiKit.Label(ust, h.Name, UiTheme.FontSmall + 4, tamam ? Done : UiTheme.Text).SizeFlagsHorizontal = SizeFlags.ExpandFill;
            UiKit.Label(ust, $"+{UiKit.Sayi(h.Xp)} XP  +{UiKit.Sayi(h.Gold)} Gold", UiTheme.FontSmall - 2, HudArt.Gold);
            UiKit.Label(v, h.Description, UiTheme.FontSmall - 2, UiTheme.TextDim);
            var alt = UiKit.Add(v, new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore });
            alt.AddThemeConstantOverride("separation", 14);
            var bar = Bar((float)deger / h.Need, tamam ? Done : UiTheme.Accent);
            bar.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            bar.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            alt.AddChild(bar);
            UiKit.Label(alt, $"{UiKit.Sayi(deger)}/{UiKit.Sayi(h.Need)}", UiTheme.FontSmall - 2, UiTheme.Text);
            if (aldi)
            {
                var a = UiKit.Label(s, "✓ Alındı", UiTheme.FontSmall, Done, HorizontalAlignment.Center);
                a.CustomMinimumSize = new Vector2(170, 0);
                a.VerticalAlignment = VerticalAlignment.Center;
            }
            else if (tamam || h.Where != "")
            {
                string id = h.Id, yer = h.Where;
                var b = tamam ? SmallButton(s, "Ödülü al", () => Client.ClaimWeekly(id), new Color(0.2f, 0.5f, 0.25f)) : SmallButton(s, "Git", () => OnGit?.Invoke(yer), UiTheme.AccentDark);
                b.CustomMinimumSize = new Vector2(170, 74);
                b.SizeFlagsVertical = SizeFlags.ShrinkCenter;
                b.Disabled = tamam && kucuk;
            }
        }
    }
}
