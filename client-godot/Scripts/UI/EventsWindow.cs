// Etkinlikler penceresi ve Düello Sezonu (istemci 0.64.0).
// Etkinlikler (Yavuz isteği 18.12.2026): menü → Etkinlikler. Önce katıldığın / kayıtlı olduğun etkinlikler, sonra
// yaklaşanlar en yakından itibaren (sunucu: server/internal/game/events_list.go).
// Düello Sezonu (Yavuz kurgusu 17.12.2026): haftalık 1'e 1 eleme turnuvası. Kayıt, maçların ve turun eşleşmeleri bu
// pencerede; maç saati gelince davet kenardaki simgeyle gelir. Maçtayken üstte DuelBanner sayaç ve rakibi gösterir,
// skill barına turnuvanın ortak skill'leri gelir (HudScreen.SetupSkills). Sunucu: server/internal/game/duel.go.

using System;
using System.Globalization;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class EventsWindow : GameWindow
{
    VBoxContainer _list;
    Label _info;
    EventList _last;
    public Action OnOpenDuel, OnOpenCastle, OnOpenDungeon, OnOpenTower;

    public EventsWindow() : base("Etkinlikler", new Vector2(1400, 900))
    {
        _info = UiKit.Label(Body, "Katıldıkların önce, sonra yaklaşan etkinlikler en yakından itibaren.", UiTheme.FontSmall - 2, UiTheme.TextDim);
        _info.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _list = Scroll(Body);
        Action<EventList> h = l =>
        {
            _last = l;
            Refresh();
        };
        Listen(c => c.OnEventList += h, c => c.OnEventList -= h);
    }

    public void Request()
    {
        _last = null;
        Open();
        Client.EventList();
    }

    static readonly CultureInfo Tr = new CultureInfo("tr-TR");

    /// "Bugün 21:00", "Yarın 14:00", "Cumartesi 21:00" (İstanbul saati).
    public static string When(long ms)
    {
        if (ms <= 0) return "";
        // Etkinlik saatleri sunucuda İstanbul saatiyle yazılır (gün/saat metni); tarih de aynı saat diliminde (UTC+3, yaz saati yok).
        var tr = TimeSpan.FromHours(3);
        var t = DateTimeOffset.FromUnixTimeMilliseconds(ms).ToOffset(tr).DateTime;
        var today = DateTimeOffset.FromUnixTimeMilliseconds(SunucuSaati.SimdiMs).ToOffset(tr).Date;
        string day = t.Date == today ? "Bugün" : t.Date == today.AddDays(1) ? "Yarın" : t.ToString("dddd", Tr);
        return $"{day} {t:HH\\:mm}";
    }

    static string Left(long ms)
    {
        var s = (ms - SunucuSaati.SimdiMs) / 1000;
        if (s <= 0) return "";
        if (s < 3600) return $"{s / 60 + 1} dk sonra";
        if (s < 86400) return $"{s / 3600} sa {s % 3600 / 60} dk sonra";
        return $"{s / 86400} gün sonra";
    }

    public override void Refresh()
    {
        if (!Visible) return;
        ClearChildren(_list);
        if (_last == null)
        {
            UiKit.Label(_list, "Liste yükleniyor…", UiTheme.FontSmall, UiTheme.TextDim);
            return;
        }
        bool header = false, upcoming = false;
        foreach (var e in _last.Entries)
        {
            if (e.Joined && !header)
            {
                header = true;
                UiKit.Label(_list, "Katıldıkların", UiTheme.FontSmall, UiTheme.Accent);
            }
            if (!e.Joined && !upcoming)
            {
                upcoming = true;
                UiKit.Label(_list, "Yaklaşan etkinlikler", UiTheme.FontSmall, UiTheme.Accent);
            }
            AddRow(e);
        }
        if (_last.Entries.Count == 0) UiKit.Label(_list, "Şu an planlı etkinlik yok.", UiTheme.FontSmall, UiTheme.TextDim);
    }

    /// Satırın solunda büyük saat: hangi gün, saat kaçta, ne kadar kaldı (bir saatten az kaldıysa yeşil).
    void SaatKutusu(Container row, EventListEntry e)
    {
        var kutu = UiKit.Add(row, new PanelContainer { CustomMinimumSize = new Vector2(210, 0), SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore });
        var sb = UiTheme.Box(new Color(0.05f, 0.06f, 0.1f, 0.75f), 10);
        sb.SetCornerRadiusAll(8);
        kutu.AddThemeStyleboxOverride("panel", sb);
        var v = UiKit.Add(kutu, new VBoxContainer());
        v.AddThemeConstantOverride("separation", -4);
        void Yaz(string t, int boy, Color c) => UiKit.Label(v, t, boy, c, HorizontalAlignment.Center).AutowrapMode = TextServer.AutowrapMode.Off;
        var yesil = new Color(0.5f, 0.9f, 0.5f);
        if (e.Id is "zindan" or "kule") { Yaz(e.Joined ? "Şu an" : "Her saat", UiTheme.FontSmall, yesil); Yaz(e.Joined ? "içindesin" : "açık", UiTheme.FontNormal, yesil); return; }   // saati yok
        if (e.Running) { Yaz("Şu an", UiTheme.FontSmall, yesil); Yaz("sürüyor", UiTheme.FontNormal, yesil); return; }
        if (e.StartMs <= 0) { Yaz("Tarih yok", UiTheme.FontSmall, UiTheme.TextDim); return; }
        string ne = When(e.StartMs);
        int b = ne.LastIndexOf(' ');
        if (b > 0) Yaz(ne[..b], UiTheme.FontSmall - 4, UiTheme.TextDim);
        Yaz(ne[(b + 1)..], UiTheme.FontLarge, UiTheme.Accent);
        Yaz(Left(e.StartMs), UiTheme.FontSmall - 4, e.StartMs - SunucuSaati.SimdiMs < 3600000 ? yesil : UiTheme.Text);
    }

    void AddRow(EventListEntry e)
    {
        var box = new PanelContainer();
        var sb = UiTheme.Box(e.Joined ? new Color(0.16f, 0.13f, 0.06f, 0.95f) : UiTheme.PanelLight, 14);
        if (e.Joined)
        {
            sb.BorderColor = UiTheme.Accent;
            sb.SetBorderWidthAll(2);
        }
        box.AddThemeStyleboxOverride("panel", sb);
        // Satırın sağında etkinliğin haritasının resmi, sola doğru satırın rengine karışır.
        int harita = e.Id switch { "zindan" => 12, "kule" => 13, _ => 0 };
        foreach (var m in GameDB.Maps) if (harita == 0 && m.Name == e.MapName) harita = m.Id;
        if (ResimliKart.HaritaResmi(harita) is { } resim)
            box.Draw += () =>
            {
                var alan = new Rect2(box.Size.X * 0.42f, 3, box.Size.X * 0.58f - 3, box.Size.Y - 6);
                ResimliKart.Doldur(box, resim, alan, new Color(0.8f, 0.8f, 0.85f));
                var (dolu, acik) = (new Color(sb.BgColor, 1), new Color(sb.BgColor, 0.1f));
                var orta = alan.Position.X + alan.Size.X * 0.55f;
                foreach (var (x0, x1, c0, c1) in new[] { (alan.Position.X, orta, dolu, new Color(sb.BgColor, 0.58f)), (orta, alan.End.X, new Color(sb.BgColor, 0.58f), acik) })
                    box.DrawPolygon(new[] { new Vector2(x0, 3), new Vector2(x1, 3), new Vector2(x1, alan.End.Y), new Vector2(x0, alan.End.Y) }, new[] { c0, c1, c1, c0 });
            };
        _list.AddChild(box);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 16);
        box.AddChild(row);
        SaatKutusu(row, e);
        var text = new RichTextLabel
        {
            BbcodeEnabled = true, FitContent = true, ScrollActive = false,
            SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter, MouseFilter = MouseFilterEnum.Ignore,
        };
        text.AddThemeFontSizeOverride("normal_font_size", UiTheme.FontSmall);
        text.AddThemeFontSizeOverride("bold_font_size", UiTheme.FontNormal);
        string lv = e.MinLevel > 0 ? (e.MaxLevel > 0 ? $"Sv {e.MinLevel}-{e.MaxLevel}" : $"Sv {e.MinLevel}+") : "";
        int benim = Client.Me?.Level ?? 0;
        bool uygun = benim >= e.MinLevel && (e.MaxLevel <= 0 || benim <= e.MaxLevel);
        if (lv != "") lv = $"[color=#{(uygun ? "7fe07f" : "ff8a7a")}]{lv}[/color] · ";
        text.Text = $"[b][color=#ffc070]{UiKit.EscapeBb(e.Name)}[/color][/b]\n" +
                    $"[color=#9fd8ff]{UiKit.EscapeBb(e.MapName)}[/color] · {lv}[color=#b4b8c0]{UiKit.EscapeBb(e.Days)}[/color]" +
                    (string.IsNullOrEmpty(e.Info) ? "" : $"\n[color=#e8e6df]{UiKit.EscapeBb(e.Info)}[/color]") +
                    (string.IsNullOrEmpty(e.Description) ? "" : $"\n[color=#b4b8c0]{UiKit.EscapeBb(e.Description)}[/color]");
        row.AddChild(text);
        if (e.Id is "duello" or "kale_savasi" or "zindan" or "kule")
        {
            var b = SmallButton(row, "Aç", () => (e.Id switch { "duello" => OnOpenDuel, "zindan" => OnOpenDungeon, "kule" => OnOpenTower, _ => OnOpenCastle })?.Invoke(), UiTheme.AccentDark);
            b.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        }
    }
}

public partial class DuelWindow : GameWindow
{
    Label _phase, _msg;
    Button _register;
    VBoxContainer _list;
    DuelInfo _last;

    public DuelWindow() : base("Düello Sezonu", new Vector2(1200, 940))
    {
        _phase = UiKit.Label(Body, "", UiTheme.FontSmall, UiTheme.Text);
        _phase.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 16);
        Body.AddChild(row);
        _register = SmallButton(row, "Kayıt ol", () => Client.DuelRegister(), new Color(0.2f, 0.5f, 0.25f));
        _register.CustomMinimumSize = new Vector2(240, 70);
        _msg = UiKit.Label(row, "", UiTheme.FontSmall - 2, UiTheme.Accent);
        _msg.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _msg.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _list = Scroll(Body);
        Action<DuelInfo> h = d =>
        {
            _last = d;
            if (!string.IsNullOrEmpty(d.Message)) GameUI.Instance?.Toast(d.Message, 4);
            Refresh();
        };
        Listen(c => c.OnDuelInfo += h, c => c.OnDuelInfo -= h);
    }

    public void Request()
    {
        Open();
        Client.DuelInfo();
    }

    public override void Refresh()
    {
        if (!Visible) return;
        ClearChildren(_list);
        var d = _last;
        if (d == null)
        {
            _phase.Text = "Yükleniyor…";
            _register.Visible = false;
            _msg.Text = "";
            return;
        }
        TitleLabel.Text = d.Name;
        _phase.Text = d.PhaseText;
        _register.Visible = d.Phase == "kayit" && !d.Registered;
        _register.Disabled = !d.CanRegister;
        _msg.Text = d.Registered && d.Phase == "kayit" ? "Kayıtlısın. Kura çekilince maç saatin burada ve sohbette yazar."
            : d.Phase == "kayit" && !d.CanRegister ? $"Kayıt için en az {d.MinLevel}. seviye gerekir." : d.Message;

        if (d.MyMatches.Count > 0)
        {
            Section("Maçların");
            foreach (var m in d.MyMatches) MatchRow(m, true);
        }
        if (d.RoundMatches.Count > 0)
        {
            Section("Bu turun eşleşmeleri");
            foreach (var m in d.RoundMatches) MatchRow(m, false);
        }
        if (d.Podium.Count > 0)
        {
            Section(d.Phase == "bitti" ? "Bu sezonun ilk üçü" : "Geçen sezonun ilk üçü");
            UiKit.Label(_list, string.Join("   ", d.Podium), UiTheme.FontSmall, new Color(1f, 0.85f, 0.4f));
        }
        Section("Kurallar ve ödüller");
        UiKit.Kurallar(_list, d.Rules);
    }

    void Section(string t) => UiKit.Label(_list, t, UiTheme.FontSmall, UiTheme.Accent);

    void MatchRow(DuelMatchInfo m, bool mine)
    {
        var text = new RichTextLabel
        {
            BbcodeEnabled = true, FitContent = true, ScrollActive = false,
            SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore,
        };
        text.AddThemeFontSizeOverride("normal_font_size", UiTheme.FontSmall - 2);
        string a = string.IsNullOrEmpty(m.A) ? "[color=#8a8e96]?[/color]" : UiKit.EscapeBb(m.A);
        string b = string.IsNullOrEmpty(m.B) ? "[color=#8a8e96]?[/color]" : UiKit.EscapeBb(m.B);
        string res = string.IsNullOrEmpty(m.Winner) ? $"[color=#ffe3a0]{EventsWindow.When(m.TimeMs)}[/color]"
            : m.Winner == "-" ? "[color=#ff7a6a]ikisi de elendi[/color]" : $"[color=#7fe07f]Kazanan: {UiKit.EscapeBb(m.Winner)}[/color]";
        string note = string.IsNullOrEmpty(m.Note) ? "" : $" [color=#8a8e96]({UiKit.EscapeBb(m.Note)})[/color]";
        text.Text = $"[color=#9fd8ff]{UiKit.EscapeBb(m.RoundName)}[/color]  {a} - {b}  ·  {res}{note}";
        _list.AddChild(text);
    }
}

/// Maçtayken ekranın üstünde: tur, rakip, aşama ve kalan süre.
public partial class DuelBanner : PanelContainer
{
    Label _text;
    DuelState _st;

    public DuelBanner()
    {
        var sb = UiTheme.Box(new Color(0.16f, 0.05f, 0.04f, 0.88f), 14);
        sb.BorderColor = new Color(1f, 0.45f, 0.25f);
        sb.SetBorderWidthAll(2);
        sb.SetCornerRadiusAll(12);
        AddThemeStyleboxOverride("panel", sb);
        MouseFilter = MouseFilterEnum.Ignore;
        _text = UiKit.Label(this, "", UiTheme.FontSmall + 2, new Color(1f, 0.85f, 0.6f), HorizontalAlignment.Center);
        Visible = false;
    }

    public void Set(DuelState st)
    {
        _st = st != null && st.Active ? st : null;
        Visible = _st != null;
        Update();
    }

    void Update()
    {
        if (_st == null) return;
        long left = Math.Max(0, (_st.PhaseEndsMs - SunucuSaati.SimdiMs + 999) / 1000);
        string clock = $"{left / 60}:{left % 60:00}";
        string line = _st.Phase switch
        {
            "bekleme" => $"Rakibin bekleniyor · {clock}",
            "geri_sayim" => $"Başlıyor: {left}",
            "dovus" => $"Dövüş! · {clock}",
            _ => _st.Text,
        };
        _text.Text = $"{_st.RoundName} · Rakibin {_st.Opponent}\n{line}";
    }

    public override void _Process(double delta)
    {
        if (Visible) Update();
    }
}
