// Nöbet Kulesi penceresi (Etkinlikler → Nöbet Kulesi → Aç) ve çıkış bitince açılan sonuç ekranı.
// Üç sekme: Kule (nasıl oynanır, ödüller), Sıralama (bu hafta), Nöbetçinin Günlüğü (bulunan sayfalar).
// Bütün denetim sunucuda (server/internal/game/kule.go).

using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class KulePencere : GameWindow
{
    readonly Label _rekor, _bugun, _hafta, _lanet, _engel;
    readonly Button _gir;
    readonly Button[] _sekmeler = new Button[3];
    readonly VBoxContainer _liste;
    int _sekme;
    TowerInfo _b;
    Label[] Yazilar => new[] { _rekor, _bugun, _hafta };

    public KulePencere() : base("Nöbet Kulesi", new Vector2(1360, 940))
    {
        var ust = new HBoxContainer();
        ust.AddThemeConstantOverride("separation", 14);
        Body.AddChild(ust);
        Label Kutu(string bas)
        {
            var k = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            var sb = HudArt.DuzKutu(12, 0.9f, 14);
            sb.BgColor = new Color(0.07f, 0.085f, 0.125f, 0.95f);
            k.AddThemeStyleboxOverride("panel", sb);
            ust.AddChild(k);
            var v = UiKit.Add(k, new VBoxContainer());
            v.AddThemeConstantOverride("separation", -2);
            UiKit.Label(v, bas, UiTheme.FontSmall - 6, UiTheme.TextDim, HorizontalAlignment.Center);
            return UiKit.Label(v, "–", UiTheme.FontNormal + 4, HudArt.Gold, HorizontalAlignment.Center);
        }
        _rekor = Kutu("Rekorun");
        _bugun = Kutu("Bugün");
        _hafta = Kutu("Bu hafta");
        _gir = UiKit.Button(ust, "Kuleye çık", Bas, new Color(0.2f, 0.5f, 0.25f), UiTheme.FontNormal, 100);
        _gir.CustomMinimumSize = new Vector2(330, 100);
        _engel = UiKit.Label(Body, "", UiTheme.FontSmall, new Color(1f, 0.6f, 0.52f));
        _lanet = UiKit.Label(Body, "", UiTheme.FontSmall - 2, new Color(1f, 0.72f, 0.5f));
        var s = new HBoxContainer();
        Body.AddChild(s);
        string[] ad = { "Kule", "Sıralama", "Nöbetçinin Günlüğü" };
        for (int i = 0; i < 3; i++)
        {
            int n = i;
            _sekmeler[i] = UiKit.Button(s, ad[i], () => Sekme(n), null, UiTheme.FontSmall + 2, 66);
            _sekmeler[i].SizeFlagsHorizontal = SizeFlags.ExpandFill;
        }
        _liste = Scroll(Body);
        Action<TowerInfo> g = b => { _b = b; Yenile(); };
        Listen(c => c.OnTowerInfo += g, c => c.OnTowerInfo -= g);
    }

    void Bas()
    {
        if (_b is { Inside: true }) Client.TowerLeave(); else Client.TowerEnter();
        Close();
    }

    public void Sekme(int n) { _sekme = n; Refresh(); }

    public void Request(int sekme = 0)
    {
        _b = null;
        _sekme = sekme;
        Open();
        Client.TowerInfoReq();
    }

    static string Sure(int sn) => $"{sn / 60}:{sn % 60:00}";

    public override void Refresh()
    {
        if (!Visible) return;
        var d = KuleSahnesi.Tarif;
        var b = _b;
        ClearChildren(_liste);
        for (int i = 0; i < 3; i++) UiKit.SetButtonColor(_sekmeler[i], i == _sekme ? UiTheme.AccentDark : UiTheme.Button);
        if (d == null) return;
        TitleLabel.Text = d.Name;
        bool ic = b is { Inside: true };
        _gir.Text = ic ? "Nöbeti bırak" : "Kuleye çık";
        UiKit.SetButtonColor(_gir, ic ? new Color(0.55f, 0.18f, 0.12f) : new Color(0.2f, 0.5f, 0.25f));
        _gir.Disabled = b == null || !ic && b.Blocked != "";
        _engel.Text = b is { Inside: false } ? b.Blocked : "";
        _engel.Visible = _engel.Text != "";
        _rekor.Text = b is { BestFloor: > 0 } ? $"{b.BestFloor}. kat" : "–";
        _bugun.Text = b is { TodayFloor: > 0 } ? $"{b.TodayFloor}. kat" : "–";
        _hafta.Text = b is { WeekFloor: > 0 } ? $"{b.WeekFloor}. kat" + (b.WeekRank > 0 ? $" · {b.WeekRank}." : "") : "–";
        _lanet.Text = b == null ? "" : $"Haftanın laneti, {b.Curse}: {b.CurseText}";
        if (_sekme == 1) Siralama(d, b);
        else if (_sekme == 2) Gunluk(d, b);
        else Kule(d, b);
    }

    void Bolum(string t) => UiKit.Label(_liste, t, UiTheme.FontSmall + 2, UiTheme.Accent);

    void Kule(TowerDef d, TowerInfo b)
    {
        UiKit.Label(_liste, d.Description, UiTheme.FontSmall, UiTheme.Text);
        UiKit.Kurallar(_liste, string.Join("\n",
            $"Giriş: {d.MinLevel}. seviyeden itibaren, günün her saatinde, istediğin kadar. Tek başına çıkılır.",
            $"Kat: gelen yaratıkları {d.FloorSeconds} saniyede yen. Her 5. katta bir bekçi vardır ({d.BossSeconds} saniye).",
            "Lütuf: her kattan sonra üç lütuftan birini seç. Lütuflar çıkış boyunca birikir.",
            "Kaçış: bekçi vurmadan önce yerde alan belirir. Alan dolmadan çıkarsan vurulmazsın.",
            "Bitiş: ölünce ya da süre dolunca çıkış biter. Ölüm cezası yoktur, temizlediğin katlar sayılır."));
        Bolum("Bugünün sandıkları");
        Oduller(d.Daily, k => b != null && b.TodayFloor >= k, "alındı");
        Bolum("İlk kez ulaşınca");
        Oduller(d.First, k => b != null && b.BestFloor >= k, "alındı");
    }

    /// Kat kutucukları: ulaşılan yeşil.
    void Oduller(IEnumerable<TowerPrize> l, Func<int, bool> tamam, string yazi)
    {
        var g = UiKit.Add(_liste, new GridContainer { Columns = 5, SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Pass });
        g.AddThemeConstantOverride("h_separation", 12);
        g.AddThemeConstantOverride("v_separation", 12);
        foreach (var p in l)
        {
            bool ok = tamam(p.Floor);
            var k = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Pass };
            var sb = UiTheme.Box(ok ? new Color(0.10f, 0.17f, 0.11f, 0.97f) : UiTheme.PanelLight, 10);
            sb.SetCornerRadiusAll(12);
            sb.SetBorderWidthAll(2);
            sb.BorderColor = ok ? new Color(0.45f, 0.75f, 0.45f, 0.7f) : new Color(0.3f, 0.32f, 0.38f);
            k.AddThemeStyleboxOverride("panel", sb);
            g.AddChild(k);
            var v = UiKit.Add(k, new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore });
            v.AddThemeConstantOverride("separation", 2);
            UiKit.Label(v, $"{p.Floor}. kat", UiTheme.FontSmall, ok ? new Color(0.62f, 0.9f, 0.55f) : HudArt.Gold, HorizontalAlignment.Center);
            var h = UiKit.Add(v, new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center, MouseFilter = MouseFilterEnum.Ignore });
            foreach (var i in p.Items) EsyaSimge(h, i, 56);
            string alt = ok ? yazi : string.Join(", ", p.Items.Select(Esya).Concat(p.Gold > 0 ? new[] { UiKit.Sayi(p.Gold) + " Gold" } : Array.Empty<string>()));
            UiKit.Label(v, alt, UiTheme.FontSmall - 6, UiTheme.TextDim, HorizontalAlignment.Center);
        }
    }

    void Siralama(TowerDef d, TowerInfo b)
    {
        if (b == null) { UiKit.Label(_liste, "Yükleniyor…", UiTheme.FontSmall, UiTheme.TextDim); return; }
        UiKit.Label(_liste, $"Bu haftanın en yüksek katı; eşitse daha kısa süren önde. Yenilenme: {EventsWindow.When(b.WeekEndsMs)}.", UiTheme.FontSmall - 2, UiTheme.TextDim);
        string odul = string.Join("   ", d.Weekly.Select(p => $"{p.Floor}. {string.Join(", ", p.Items.Select(Esya))}"));
        UiKit.Label(_liste, $"Ödül: {odul}. Birinci bir hafta \"{d.WeeklyTitle}\" unvanını taşır. En az {d.WeeklyMinFloor}. kat gerekir.", UiTheme.FontSmall - 2, UiTheme.Text);
        if (b.Ranking.Count == 0) UiKit.BosDurum(_liste, "etkinlik", "Bu hafta kuleye çıkan olmadı", "İlk nöbeti sen tut, birinci sıra senin olsun.");
        foreach (var r in b.Ranking) Satir(r);
        if (b.LastWeek.Count == 0) return;
        Bolum("Geçen haftanın ilk üçü");
        foreach (var r in b.LastWeek) Satir(r);
    }

    void Satir(TowerRank r)
    {
        var k = new PanelContainer { MouseFilter = MouseFilterEnum.Pass };
        var sb = UiTheme.Box(r.Me ? new Color(0.20f, 0.17f, 0.08f, 0.95f) : UiTheme.PanelLight, 10);
        if (r.Me) { sb.BorderColor = UiTheme.Accent; sb.SetBorderWidthAll(2); }
        k.AddThemeStyleboxOverride("panel", sb);
        _liste.AddChild(k);
        var h = UiKit.Add(k, new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore });
        h.AddThemeConstantOverride("separation", 16);
        var sira = UiKit.Label(h, $"{r.Rank}.", UiTheme.FontNormal, r.Rank switch { 1 => HudArt.Gold, 2 => new Color(0.82f, 0.86f, 0.92f), 3 => new Color(0.85f, 0.58f, 0.36f), _ => UiTheme.TextDim });
        sira.CustomMinimumSize = new Vector2(66, 0);
        var ad = UiKit.Label(h, r.Name, UiTheme.FontNormal, UiTheme.Text);
        ad.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        UiKit.Label(h, $"Sv {r.Level} {GameDB.Class(r.Class)?.Name}", UiTheme.FontSmall - 2, UiTheme.TextDim).VerticalAlignment = VerticalAlignment.Center;
        UiKit.Label(h, $"{r.Floor}. kat", UiTheme.FontNormal, HudArt.Gold);
        UiKit.Label(h, Sure(r.Seconds), UiTheme.FontSmall, UiTheme.TextDim).VerticalAlignment = VerticalAlignment.Center;
    }

    void Gunluk(TowerDef d, TowerInfo b)
    {
        if (b == null) { UiKit.Label(_liste, "Yükleniyor…", UiTheme.FontSmall, UiTheme.TextDim); return; }
        UiKit.Label(_liste, $"Kulede daha önce nöbet tutan birinin defterinden sayfalar. Bulunan: {b.Pages.Count}/{b.PageCount}. Yeni katlara çıktıkça açılır.", UiTheme.FontSmall - 2, UiTheme.TextDim);
        foreach (var p in b.Pages) Sayfa(_liste, p);
    }

    public static void Sayfa(Node ust, TowerPage p)
    {
        var k = new PanelContainer { MouseFilter = MouseFilterEnum.Pass, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var sb = UiTheme.Box(new Color(0.24f, 0.19f, 0.12f, 0.95f), 16);
        sb.BorderColor = new Color(0.55f, 0.42f, 0.22f, 0.8f);
        sb.SetBorderWidthAll(2);
        sb.SetCornerRadiusAll(8);
        k.AddThemeStyleboxOverride("panel", sb);
        ust.AddChild(k);
        var v = UiKit.Add(k, new VBoxContainer { MouseFilter = MouseFilterEnum.Ignore });
        v.AddThemeConstantOverride("separation", 2);
        UiKit.Label(v, $"{p.Floor}. katta bulundu", UiTheme.FontSmall - 6, new Color(0.85f, 0.68f, 0.4f));
        UiKit.Label(v, "“" + p.Text + "”", UiTheme.FontSmall, new Color(0.96f, 0.90f, 0.78f));
    }

    static (string kod, int adet) Ayir(string s)
    {
        int i = s.LastIndexOf(" x", StringComparison.Ordinal);
        return i > 0 && int.TryParse(s[(i + 2)..], out int n) ? (s[..i], n) : (s, 1);
    }

    /// "gumus_kutu x2" → "2 Gümüş Kutu".
    public static string Esya(string s)
    {
        var (kod, adet) = Ayir(s);
        string ad = GameDB.Item(kod)?.Name ?? kod;
        return adet == 1 ? ad : $"{adet} {ad}";
    }

    public static void EsyaSimge(Node ust, string s, float boy)
    {
        var kod = Ayir(s).kod;
        if (GameDB.ItemIcon(kod) != null) ust.AddChild(new EsyaResmi { ItemId = kod, CustomMinimumSize = new Vector2(boy, boy) });
    }
}

/// Çıkış bitince: kaçıncı kat, neden bitti, kazanılanlar. "Yeniden çık" harita yüklemeden baştan başlatır.
public partial class KuleSonuc : GameWindow
{
    TowerResult _r;
    ulong _bitis;
    Button _don;

    public KuleSonuc() : base("Nöbet bitti", new Vector2(1080, 0))
    {
        Action<TowerResult> h = Goster;
        Listen(c => c.OnTowerResult += h, c => c.OnTowerResult -= h);
        Action<TowerState> s = st => { if (st == null || st.Phase != 4) Visible = false; };
        Listen(c => c.OnTowerState += s, c => c.OnTowerState -= s);
    }

    public async void Goster(TowerResult r)
    {
        _r = r;
        _bitis = Time.GetTicksMsec() + (ulong)Mathf.Max(0, r.LeftMs);
        await ToSignal(GetTree().CreateTimer(1.0), SceneTreeTimer.SignalName.Timeout);   // son vuruş görünsün
        if (!IsInstanceValid(this) || !Client.InTower || Client.Tower.Phase != 4) return;
        Open();
        UiKit.CenterAt(this, 0.5f, 0.5f);
        Ses.Cal(r.NewBest ? "seviye" : "gorev", -2);
    }

    /// Kapatmak sonucu görüp kulede kalmak değildir: geldiği yere döner.
    protected override bool CanClose() { Client.TowerLeave(); return true; }

    public override void Refresh()
    {
        if (!Visible || _r == null) return;
        var r = _r;
        foreach (var c in Body.GetChildren()) { Body.RemoveChild(c); c.QueueFree(); }
        UiKit.Label(Body, r.Reason, UiTheme.FontSmall, UiTheme.TextDim, HorizontalAlignment.Center);
        UiKit.Baslik(UiKit.Label(Body, r.Floor > 0 ? $"{r.Floor}. KAT" : "İlk kat geçilemedi", 84, HudArt.Gold, HorizontalAlignment.Center));
        if (r.NewBest) UiKit.Label(Body, "Yeni rekorun!", UiTheme.FontNormal + 4, new Color(0.62f, 0.9f, 0.55f), HorizontalAlignment.Center);
        string s = $"Süre {r.Seconds / 60}:{r.Seconds % 60:00}  ·  {r.Kills} yaratık" + (r.WeekRank > 0 ? $"  ·  Haftanın {r.WeekRank}. sırası" : "");
        UiKit.Label(Body, s, UiTheme.FontSmall, UiTheme.Text, HorizontalAlignment.Center);
        UiKit.Label(Body, $"+{UiKit.Sayi(r.Xp)} XP   +{UiKit.Sayi(r.Gold)} Gold", UiTheme.FontNormal, HudArt.Gold, HorizontalAlignment.Center);
        if (r.Items.Count > 0)
        {
            var h = UiKit.Add(Body, new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center });
            h.AddThemeConstantOverride("separation", 14);
            foreach (var i in r.Items)
            {
                KulePencere.EsyaSimge(h, i, 76);
                UiKit.Label(h, KulePencere.Esya(i), UiTheme.FontSmall, UiTheme.Text).VerticalAlignment = VerticalAlignment.Center;
            }
        }
        if (r.Boons.Count > 0) UiKit.Label(Body, "Lütufların: " + string.Join(", ", r.Boons.Select(b => (Lutuf.Tanim(b.Id)?.Name ?? b.Id) + (b.Count > 1 ? $" x{b.Count}" : ""))),
            UiTheme.FontSmall - 4, UiTheme.TextDim, HorizontalAlignment.Center);
        if (r.Pages.Count > 0)
        {
            KulePencere.Sayfa(Body, r.Pages[^1]);
            if (r.Pages.Count > 1) UiKit.Label(Body, $"Nöbetçinin Günlüğü'ne {r.Pages.Count} sayfa eklendi.", UiTheme.FontSmall - 4, UiTheme.TextDim, HorizontalAlignment.Center);
        }
        var alt = UiKit.Add(Body, new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center });
        alt.AddThemeConstantOverride("separation", 24);
        UiKit.Button(alt, "Yeniden çık", () => Client.TowerEnter(), new Color(0.2f, 0.5f, 0.25f), UiTheme.FontNormal, 90).CustomMinimumSize = new Vector2(330, 90);
        _don = UiKit.Button(alt, "Geri dön", Close, UiTheme.Button, UiTheme.FontNormal, 90);
        _don.CustomMinimumSize = new Vector2(330, 90);
    }

    public override void _Process(double delta)
    {
        if (Visible && _don != null && IsInstanceValid(_don))
            _don.Text = $"Geri dön ({Mathf.Max(0, Mathf.CeilToInt(((long)_bitis - (long)Time.GetTicksMsec()) / 1000f))})";
    }
}
