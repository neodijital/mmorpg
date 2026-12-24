// Klan (lonca), ilk aşama (0.87.0, Yavuz isteği 19.12.2026; sunucu: server/internal/game/clan.go, değerler klanlar.yaml).
//  - ClanWindow      : Menü → Klan Bilgisi. Klansızsan kurma formu; klandaysan üç sekme:
//                      Üyeler (çevrimiçi durumu, rol, seviye, bağış; Lider/Yardımcı için davet ve rol düğmeleri),
//                      Bağış (günde 3, kademe seç) ve Dükkân (klan parasıyla, kişi başı haftalık sınırlı).
//  - ClanInvitePanel : sana gelen klan daveti (Kabul / Reddet), süre dolunca kapanır.
// Sohbette klan kanalı: "/k mesaj". Oyuncuların adının altında <Klan adı> yazar (NameTag.SetClan).

using System;
using System.Globalization;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class ClanWindow : GameWindow
{
    enum Tab { Members, Donate, Shop }

    static readonly CultureInfo Tr = new CultureInfo("tr-TR");
    static readonly Color ClanGreen = new Color(0.55f, 1f, 0.55f);

    Label _head, _sub;
    HBoxContainer _tabs;
    Button _tabMembers, _tabDonate, _tabShop;
    VBoxContainer _list;
    HBoxContainer _bottom;
    Tab _tab = Tab.Members;
    double _poll;

    public ClanWindow() : base("Klan Bilgisi", new Vector2(1300, 960))
    {
        _head = UiKit.Label(Body, "", UiTheme.FontNormal, ClanGreen);
        _sub = UiKit.Label(Body, "", UiTheme.FontSmall - 2, UiTheme.TextDim);
        _sub.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _tabs = new HBoxContainer();
        _tabs.AddThemeConstantOverride("separation", 12);
        Body.AddChild(_tabs);
        _tabMembers = TabButton("Üyeler", Tab.Members);
        _tabDonate = TabButton("Bağış", Tab.Donate);
        _tabShop = TabButton("Dükkân", Tab.Shop);
        _list = Scroll(Body);
        _bottom = new HBoxContainer();
        _bottom.AddThemeConstantOverride("separation", 12);
        Body.AddChild(_bottom);
        Action<ClanInfo> h = _ => Refresh();
        Listen(c => c.OnClanInfo += h, c => c.OnClanInfo -= h);
    }

    Button TabButton(string text, Tab tab)
    {
        var b = UiKit.Button(_tabs, text, () => { _tab = tab; _armed = ""; Refresh(); }, UiTheme.Button, UiTheme.FontSmall, 70);
        b.CustomMinimumSize = new Vector2(220, 70);
        return b;
    }

    /// 0 Üyeler, 1 Bağış, 2 Dükkân (oto-test için).
    public void ShowTab(int t)
    {
        _tab = (Tab)t;
        Refresh();
    }

    public void Request()
    {
        Open();
        Client.ClanInfoReq();
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        // Açıkken arada bir tazele (üyelerin çevrimiçi durumu).
        _poll += delta;
        if (_poll >= 15 && !Yaziyor(_createName) && !Yaziyor(_inviteName))   // ad yazılırken liste kurulursa klavye kapanır
        {
            _poll = 0;
            Client.ClanInfoReq();
        }
        TickConfirm();
    }

    static string Num(long n) => n.ToString("N0", Tr);

    static string RoleName(ClanRole r) => r switch
    {
        ClanRole.ClanLeader => "Lider",
        ClanRole.ClanOfficer => "Yardımcı",
        _ => "Üye",
    };

    static string Ago(long ms)
    {
        if (ms <= 0) return "çevrimdışı";
        var s = (SunucuSaati.SimdiMs - ms) / 1000;
        if (s < 3600) return $"{Math.Max(1, s / 60)} dk önce";
        if (s < 86400) return $"{s / 3600} saat önce";
        return $"{s / 86400} gün önce";
    }

    static string Wait(long ms)
    {
        long m = ms / 60000;
        return m >= 60 ? $"{m / 60} saat {m % 60} dakika" : $"{Math.Max(1, m)} dakika";
    }

    public override void Refresh()
    {
        if (!Visible) return;
        // Yazılmakta olan adlar tazelemede kaybolmasın.
        string createText = IsInstanceValid(_createName) ? _createName.Text : "";
        string inviteText = IsInstanceValid(_inviteName) ? _inviteName.Text : "";
        bool createOdak = Yaziyor(_createName), inviteOdak = Yaziyor(_inviteName);
        _createName = null;
        _inviteName = null;
        ClearChildren(_list);
        ClearChildren(_bottom);
        try { Build(); }
        finally
        {
            if (_createName != null) _createName.Text = createText;
            if (_inviteName != null) _inviteName.Text = inviteText;
            if (createOdak) YazmayaDon(_createName);
            if (inviteOdak) YazmayaDon(_inviteName);
        }
    }

    static bool Yaziyor(LineEdit e) => e != null && IsInstanceValid(e) && e.HasFocus();

    /// Yeni kurulan kutuda yazmaya kaldığı yerden devam (klan bilgisi yazarken gelirse).
    static void YazmayaDon(LineEdit e)
    {
        if (e == null) return;
        e.CaretColumn = e.Text.Length;
        e.CallDeferred(LineEdit.MethodName.Edit);
    }

    void Build()
    {
        var ci = Client.Clan;
        if (ci == null)
        {
            _head.Text = "";
            _sub.Text = "Yükleniyor…";
            _tabs.Visible = false;
            return;
        }
        if (!ci.InClan)
        {
            _tabs.Visible = false;
            NoClan(ci);
            return;
        }
        _tabs.Visible = true;
        _head.Text = $"<{ci.Name}>   {ci.Level}. seviye   ·   {ci.Members.Count}/{ci.MaxMembers} üye   ·   sen: {RoleName(ci.MyRole)}";
        _sub.Text = $"Klan parası: {Num(ci.Points)}   ·   Bugün kalan bağış: {ci.DonationsLeft}/{ci.DailyDonations}   ·   Sohbette klana yazmak için: /k mesaj";
        // Seçili sekme altın, ötekiler soluk.
        foreach (var (b, t) in new[] { (_tabMembers, Tab.Members), (_tabDonate, Tab.Donate), (_tabShop, Tab.Shop) })
        {
            bool on = t == _tab;
            b.SelfModulate = on ? new Color(1.6f, 1.25f, 0.6f) : new Color(1, 1, 1, 0.85f);
            b.AddThemeColorOverride("font_color", on ? new Color(1f, 0.9f, 0.6f) : UiTheme.TextDim);
        }
        switch (_tab)
        {
            case Tab.Donate: Donate(ci); break;
            case Tab.Shop: Shop(ci); break;
            default: Members(ci); break;
        }
    }

    // ---------------- Klansız: kurma ----------------

    LineEdit _createName;

    void NoClan(ClanInfo ci)
    {
        _head.Text = "Bir klanda değilsin";
        _sub.Text = "Klana bir Lider ya da Yardımcı davet edince girersin (davet ekranda çıkar). Ya da kendi klanını kur.";
        var c = Client.World?.Character;
        string race = c != null ? GameTexts.FactionName(c.Faction) : "";
        var rules = UiKit.Label(_list,
            $"• {ci.CreateLevel}. seviye ve {Gold(ci.CreateGold)} gerekir, Gold geri gelmez.\n" +
            $"• Ad {ci.NameMin}-{ci.NameMax} harf: harf, rakam, kelime arasında tek boşluk.\n" +
            $"• Yalnız kendi ırkından ({race}) oyuncular girer. Bağış klanı büyütür, üye yeri artar.",
            UiTheme.FontSmall, UiTheme.Text);
        rules.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        if (ci.JoinWaitMs > 0)
            UiKit.Label(_list, $"Klandan ayrıldığın için {Wait(ci.JoinWaitMs)} sonra klana girebilir ya da klan kurabilirsin.",
                UiTheme.FontSmall, UiTheme.Error).AutowrapMode = TextServer.AutowrapMode.WordSmart;
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        _list.AddChild(row);
        _createName = UiKit.Input(row, "klanın adı", ci.NameMax, false, UiTheme.FontNormal, 84);
        _createName.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _createName.TextSubmitted += _ => Create();
        var b = UiKit.Button(row, $"Klan Kur ({Num(ci.CreateGold)} Gold)", Create, new Color(0.2f, 0.5f, 0.25f), UiTheme.FontSmall, 84);
        b.CustomMinimumSize = new Vector2(420, 84);
        bool can = (Client.Me?.Level ?? 0) >= ci.CreateLevel && (Client.Me?.Gold ?? 0) >= ci.CreateGold && ci.JoinWaitMs <= 0;
        b.Disabled = !can;
        if (!can && ci.JoinWaitMs <= 0)
            UiKit.Label(_list, (Client.Me?.Level ?? 0) < ci.CreateLevel ? $"Seviyen yetmiyor ({ci.CreateLevel}. seviye gerekli)." : "Gold'un yetmiyor.",
                UiTheme.FontSmall - 2, UiTheme.TextDim);
        LevelsTable(ci);
    }

    void Create()
    {
        string n = (_createName?.Text ?? "").Trim();
        if (n.Length == 0)
        {
            GameUI.Instance?.Toast("Klanın adını yaz");
            return;
        }
        Client.ClanCreate(n);
    }

    void LevelsTable(ClanInfo ci)
    {
        UiKit.Label(_list, "Klan seviyeleri", UiTheme.FontSmall, UiTheme.Accent);
        // Yan yana beş kart: kaçıncı seviye, kaç üye, kaç klan XP'si (alt alta beş satır yazı yerine).
        var sira = UiKit.Add(_list, new HBoxContainer());
        sira.AddThemeConstantOverride("separation", 10);
        foreach (var l in ci.Levels)
        {
            bool simdi = ci.InClan && l.Level == ci.Level;
            var kart = UiKit.Add(sira, new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
            var kutu = UiTheme.Box(simdi ? new Color(0.12f, 0.3f, 0.16f, 0.9f) : new Color(0.13f, 0.15f, 0.22f, 0.9f), 10);
            kutu.SetCornerRadiusAll(8);
            kart.AddThemeStyleboxOverride("panel", kutu);
            var v = UiKit.Add(kart, new VBoxContainer());
            v.AddThemeConstantOverride("separation", 0);
            foreach (var (yazi, boy, renk) in new[]
                     {
                         ($"{l.Level}. seviye", UiTheme.FontSmall - 2, simdi ? ClanGreen : UiTheme.Accent),
                         ($"{l.MaxMembers} üye", UiTheme.FontSmall, UiTheme.Text),
                         (l.Xp > 0 ? $"{Num(l.Xp)} XP" : "başlangıç", UiTheme.FontSmall - 4, UiTheme.TextDim),
                     })
                UiKit.Label(v, yazi, boy, renk).HorizontalAlignment = HorizontalAlignment.Center;
        }
    }

    // ---------------- Üyeler ----------------

    LineEdit _inviteName;

    void Members(ClanInfo ci)
    {
        bool canInvite = ci.MyRole != ClanRole.ClanMember;
        if (canInvite)
        {
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 12);
            _list.AddChild(row);
            _inviteName = UiKit.Input(row, "davet edilecek oyuncunun adı", 16, false, UiTheme.FontSmall, 74);
            _inviteName.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            _inviteName.TextSubmitted += _ => Invite();
            var inv = UiKit.Button(row, "Davet Et", Invite, new Color(0.2f, 0.5f, 0.25f), UiTheme.FontSmall, 74);
            inv.CustomMinimumSize = new Vector2(240, 74);
        }
        long me = Client.World?.Character?.Id ?? 0;
        int online = 0;
        foreach (var m in ci.Members) if (m.Online) online++;
        UiKit.Label(_list, $"Üyeler: {ci.Members.Count}/{ci.MaxMembers}   ·   çevrimiçi {online}", UiTheme.FontSmall, UiTheme.Accent);
        foreach (var m in ci.Members) MemberRow(ci, m, m.CharacterId == me);

        // Alt: ayrıl / dağıt.
        if (ci.MyRole != ClanRole.ClanLeader)
            Confirm(_bottom, "ayril", "Klandan Ayrıl", () => Client.ClanLeave(), UiTheme.Danger, 320);
        else if (ci.Members.Count == 1)
            Confirm(_bottom, "dagit", "Klanı Dağıt", () => Client.ClanDisband(), UiTheme.Danger, 320);
        else
            UiKit.Label(_bottom, "Lider ayrılmadan önce liderliği bir üyeye devretmeli.", UiTheme.FontSmall - 4, UiTheme.TextDim);
    }

    void Invite()
    {
        string n = (_inviteName?.Text ?? "").Trim();
        if (n.Length == 0)
        {
            GameUI.Instance?.Toast("Davet edeceğin oyuncunun adını yaz (ya da oyuncuya dokunup \"Klana davet\" de)");
            return;
        }
        Client.ClanInviteByName(n);
        _inviteName.Text = "";
    }

    void MemberRow(ClanInfo ci, ClanMemberInfo m, bool me)
    {
        var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var sb = UiTheme.Box(me ? new Color(0.14f, 0.22f, 0.12f, 0.97f) : UiTheme.PanelLight, 12);
        sb.SetCornerRadiusAll(10);
        card.AddThemeStyleboxOverride("panel", sb);
        _list.AddChild(card);
        var h = new HBoxContainer();
        h.AddThemeConstantOverride("separation", 12);
        card.AddChild(h);
        if (Simge.Sinif(m.Class) is Texture2D sinif)
            h.AddChild(new TextureRect
            {
                Texture = sinif, CustomMinimumSize = new Vector2(44, 44), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, SizeFlagsVertical = SizeFlags.ShrinkCenter,
                Modulate = GameTexts.ClassColor(m.Class).Lightened(0.25f), MouseFilter = MouseFilterEnum.Ignore,
            });
        var text = new RichTextLabel
        {
            BbcodeEnabled = true, FitContent = true, ScrollActive = false,
            SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore,
        };
        text.AddThemeFontSizeOverride("normal_font_size", UiTheme.FontSmall - 2);
        string role = m.Role == ClanRole.ClanLeader ? "[color=#ffd27a]★ Lider[/color]"
            : m.Role == ClanRole.ClanOfficer ? "[color=#9fd8ff]Yardımcı[/color]" : "[color=#a0a4ad]Üye[/color]";
        string state = m.Online ? "[color=#7fe07f]● çevrimiçi[/color]" : $"[color=#8a8e96]○ {Ago(m.LastSeenMs)}[/color]";
        text.Text = $"[b]{UiKit.EscapeBb(m.Name)}[/b]   {role}   {state}\n" +
                    $"[color=#a0a4ad]Sv {m.Level} {GameTexts.ClassName(m.Class)}   ·   bağış {Num(m.Donated)} Gold[/color]";
        h.AddChild(text);
        if (me) return;
        long id = m.CharacterId;
        bool lead = ci.MyRole == ClanRole.ClanLeader;
        if (lead && m.Role == ClanRole.ClanMember)
            SmallButton(h, "Yardımcı yap", () => Client.ClanSetRole(id, ClanRole.ClanOfficer), UiTheme.Button).CustomMinimumSize = new Vector2(230, 70);
        if (lead && m.Role == ClanRole.ClanOfficer)
            SmallButton(h, "Üye yap", () => Client.ClanSetRole(id, ClanRole.ClanMember), UiTheme.Button).CustomMinimumSize = new Vector2(170, 70);
        if (lead)
            Confirm(h, "lider" + id, "Lider yap", () => Client.ClanSetRole(id, ClanRole.ClanLeader), UiTheme.AccentDark, 190);
        if (lead || (ci.MyRole == ClanRole.ClanOfficer && m.Role == ClanRole.ClanMember))
            Confirm(h, "cikar" + id, "Çıkar", () => Client.ClanKick(id), UiTheme.Danger, 170);
    }

    // ---------------- Bağış ----------------

    void Donate(ClanInfo ci)
    {
        string xp = ci.NextXp > 0
            ? $"Klan XP'si: {Num(ci.Xp)} / {Num(ci.NextXp)} ({ci.Level + 1}. seviyeye {Num(ci.NextXp - ci.Xp)} kaldı)"
            : $"Klan XP'si: {Num(ci.Xp)} (en yüksek seviye)";
        UiKit.Label(_list, xp, UiTheme.FontSmall, ClanGreen);
        if (ci.NextXp > 0)
        {
            long from = 0;
            foreach (var l in ci.Levels) if (l.Level == ci.Level) from = l.Xp;
            var bar = new ProgressBar
            {
                MinValue = 0, MaxValue = Math.Max(1, ci.NextXp - from), Value = Math.Max(0, ci.Xp - from),
                ShowPercentage = false, CustomMinimumSize = new Vector2(0, 26),
            };
            var bg = new StyleBoxFlat { BgColor = new Color(0, 0, 0, 0.5f) };
            bg.SetCornerRadiusAll(8);
            var fill = new StyleBoxFlat { BgColor = new Color(0.3f, 0.75f, 0.3f) };
            fill.SetCornerRadiusAll(8);
            bar.AddThemeStyleboxOverride("background", bg);
            bar.AddThemeStyleboxOverride("fill", fill);
            _list.AddChild(bar);
        }
        var info = UiKit.Label(_list,
            $"Günde en çok {ci.DailyDonations} kez bağış yapabilirsin (bugün kalan: {ci.DonationsLeft}). Bağışlanan Gold oyundan silinir; " +
            "klana XP, sana klan parası verir. Klan parasıyla Dükkân'dan alışveriş yaparsın; klandan ayrılsan da paran kalır.",
            UiTheme.FontSmall - 2, UiTheme.TextDim);
        info.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        long gold = Client.Me?.Gold ?? 0;
        UiKit.Label(_list, $"Gold'un: {Num(gold)}", UiTheme.FontSmall - 2, UiTheme.Text);
        for (int i = 0; i < ci.Tiers.Count; i++)
        {
            var t = ci.Tiers[i];
            int tier = i;
            var row = new HBoxContainer();
            row.AddThemeConstantOverride("separation", 16);
            _list.AddChild(row);
            var b = UiKit.Button(row, $"{Num(t.Gold)} Gold bağışla", () => Client.ClanDonate(tier), new Color(0.5f, 0.38f, 0.12f), UiTheme.FontSmall, 80);
            b.CustomMinimumSize = new Vector2(440, 80);
            b.SizeFlagsHorizontal = SizeFlags.ShrinkBegin;
            b.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            b.Disabled = ci.DonationsLeft <= 0 || gold < t.Gold;
            var l = UiKit.Label(row, $"klana +{Num(t.Xp)} XP, sana +{Num(t.Points)} klan parası", UiTheme.FontSmall, UiTheme.Text);
            l.AutowrapMode = TextServer.AutowrapMode.Off;
            l.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            l.VerticalAlignment = VerticalAlignment.Center;
        }
        LevelsTable(ci);
    }

    // ---------------- Dükkân ----------------

    void Shop(ClanInfo ci)
    {
        UiKit.Label(_list, $"Klan paran: {Num(ci.Points)}   ·   Sınırlar her pazartesi yenilenir.", UiTheme.FontSmall, ClanGreen);
        foreach (var s in ci.Shop)
        {
            bool locked = ci.Level < s.MinClanLevel;
            bool full = s.Bought >= s.WeeklyLimit;
            string extra = locked ? $"Klan {s.MinClanLevel}. seviyeye çıkınca açılır"
                : $"Bu hafta {s.Bought}/{s.WeeklyLimit}   ·   {Num(s.Price)} klan parası";
            var row = Row(_list, s.ItemId, s.Count, extra);
            string id = s.Id;
            var b = SmallButton(row, locked ? "Kilitli" : full ? "Bitti" : $"Al ({Num(s.Price)})", () => Client.ClanShopBuy(id),
                new Color(0.2f, 0.5f, 0.25f));
            b.CustomMinimumSize = new Vector2(220, 70);
            b.SizeFlagsVertical = SizeFlags.ShrinkCenter;
            b.Disabled = locked || full || ci.Points < s.Price;
        }
    }
}

/// Sana gelen klan daveti: Kabul / Reddet, süre dolunca kapanır.
public partial class ClanInvitePanel : PanelContainer
{
    Label _text, _timer;
    ClanInvite _inv;
    GameClient Client => NetworkManager.Instance.Client;

    public ClanInvitePanel()
    {
        var sb = UiTheme.Box(new Color(0.07f, 0.14f, 0.08f, 0.97f), 30);
        sb.BorderColor = new Color(0.55f, 1f, 0.55f);
        sb.SetBorderWidthAll(4);
        sb.SetCornerRadiusAll(16);
        AddThemeStyleboxOverride("panel", sb);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 14);
        AddChild(v);
        UiKit.Label(v, "KLAN DAVETİ", UiTheme.FontSmall, UiTheme.TextDim, HorizontalAlignment.Center);
        _text = UiKit.Label(v, "", UiTheme.FontNormal, UiTheme.Text, HorizontalAlignment.Center);
        _text.CustomMinimumSize = new Vector2(760, 0);
        _text.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        UiKit.Label(v, "Kendi isteğinle ayrılırsan 24 saat başka klana giremezsin.",
            UiTheme.FontSmall - 2, UiTheme.TextDim, HorizontalAlignment.Center);
        _timer = UiKit.Label(v, "", UiTheme.FontSmall, UiTheme.Text, HorizontalAlignment.Center);
        var h = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        h.AddThemeConstantOverride("separation", 30);
        v.AddChild(h);
        var yes = UiKit.Button(h, "Kabul Et", () => Reply(true), new Color(0.2f, 0.5f, 0.25f), UiTheme.FontNormal, 90);
        yes.CustomMinimumSize = new Vector2(280, 90);
        var no = UiKit.Button(h, "Reddet", () => Reply(false), UiTheme.Danger, UiTheme.FontNormal, 90);
        no.CustomMinimumSize = new Vector2(280, 90);
        Visible = false;
    }

    public void Show(ClanInvite inv)
    {
        _inv = inv;
        _text.Text = $"{inv.FromName} seni <{inv.ClanName}> klanına çağırıyor ({inv.ClanLevel}. seviye, {inv.Members} üye).";
        Visible = true;
        MoveToFront();
        UpdateTimer();
    }

    public void Reply(bool accept)
    {
        if (_inv == null) return;
        Client.ReplyClan(_inv.ClanName, accept);
        _inv = null;
        Visible = false;
    }

    void UpdateTimer()
    {
        if (_inv == null) return;
        long left = (_inv.ExpiresMs - SunucuSaati.SimdiMs) / 1000;
        if (left <= 0)
        {
            _inv = null;
            Visible = false;
            return;
        }
        _timer.Text = $"Cevap için {left} saniye";
    }

    public override void _Process(double delta)
    {
        if (Visible) UpdateTimer();
    }
}
