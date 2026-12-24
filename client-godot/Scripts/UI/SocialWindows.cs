// Arkadaş listesi ve posta (sunucu: server/internal/game/social.go, mail.go; 0.85.0).
//  - FriendInvitePanel : sana gelen arkadaşlık isteği (Kabul / Reddet), süre dolunca kapanır.
//  - FriendsWindow     : arkadaşlar (çevrimiçi, seviye, sınıf, harita; satırdan fısıltı, parti, posta, çıkar,
//                        engelle), bekleyen istekler ve engelleme listesi. Menü → Arkadaşlar.
//  - MailWindow        : gelen kutusu (oku, eki al, sil, cevap yaz) ve posta yazma (kime, konu, mesaj, eşya, Gold).
//                        Menü → Posta. Yeni posta gelince küçük bildirim çıkar, menüde rozet yanar.

using System;
using System.Collections.Generic;
using System.Globalization;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class FriendInvitePanel : PanelContainer
{
    Label _text, _timer;
    FriendInvite _inv;
    GameClient Client => NetworkManager.Instance.Client;

    public FriendInvitePanel()
    {
        var sb = UiTheme.Box(new Color(0.06f, 0.11f, 0.12f, 0.97f), 30);
        sb.BorderColor = new Color(0.4f, 0.8f, 0.75f);
        sb.SetBorderWidthAll(4);
        sb.SetCornerRadiusAll(16);
        AddThemeStyleboxOverride("panel", sb);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 14);
        AddChild(v);
        UiKit.Label(v, "ARKADAŞLIK İSTEĞİ", UiTheme.FontSmall, UiTheme.TextDim, HorizontalAlignment.Center);
        _text = UiKit.Label(v, "", UiTheme.FontNormal, UiTheme.Text, HorizontalAlignment.Center);
        _text.CustomMinimumSize = new Vector2(760, 0);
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

    public void Show(FriendInvite inv)
    {
        _inv = inv;
        _text.Text = $"{inv.FromName} seni arkadaş listesine eklemek istiyor.";
        Visible = true;
        MoveToFront();
        UpdateTimer();
    }

    public void Reply(bool accept)
    {
        if (_inv == null) return;
        Client.FriendReply(_inv.FromName, accept);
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
        _timer.Text = $"Cevap için {left} saniye (Arkadaşlar penceresinden de cevaplayabilirsin)";
    }

    public override void _Process(double delta)
    {
        if (Visible) UpdateTimer();
    }
}

public partial class FriendsWindow : GameWindow
{
    /// Satırdaki "Fısılda" ve "Posta": HudScreen sohbeti / posta penceresini açar.
    public Action<string> OnWhisper, OnMail;

    LineEdit _name;
    Button _tabFriends, _tabBlocked;
    VBoxContainer _list;
    Label _head;
    bool _showBlocked;

    public FriendsWindow() : base("Arkadaşlar", new Vector2(1500, 920))
    {
        UiKit.Label(Body, "Yalnız kendi ırkından ve çevrimiçi oyunculara istek gönderebilirsin; kabul edince ikinizin listesine de yazılır. " +
                          "Engellediğin oyuncu sana fısıltı, davet, takas isteği ve posta gönderemez.",
            UiTheme.FontSmall - 2, UiTheme.TextDim).AutowrapMode = TextServer.AutowrapMode.WordSmart;
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        Body.AddChild(row);
        _name = UiKit.Input(row, "oyuncunun adı", 16, false, UiTheme.FontNormal, 84);
        _name.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _name.TextSubmitted += _ => Add();
        var add = UiKit.Button(row, "İstek Gönder", Add, new Color(0.2f, 0.5f, 0.25f), UiTheme.FontNormal, 84);
        add.CustomMinimumSize = new Vector2(300, 84);
        var blk = UiKit.Button(row, "Engelle", BlockByName, UiTheme.Danger, UiTheme.FontNormal, 84);
        blk.CustomMinimumSize = new Vector2(200, 84);

        var tabs = new HBoxContainer();
        tabs.AddThemeConstantOverride("separation", 12);
        Body.AddChild(tabs);
        _tabFriends = UiKit.Button(tabs, "Arkadaşlar", () => { _showBlocked = false; Refresh(); }, null, UiTheme.FontSmall, 70);
        _tabFriends.CustomMinimumSize = new Vector2(330, 70);
        _tabBlocked = UiKit.Button(tabs, "Engellenenler", () => { _showBlocked = true; Refresh(); }, null, UiTheme.FontSmall, 70);
        _tabBlocked.CustomMinimumSize = new Vector2(330, 70);
        _head = UiKit.Label(tabs, "", UiTheme.FontSmall, UiTheme.TextDim);
        _head.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _head.HorizontalAlignment = HorizontalAlignment.Right;
        _head.VerticalAlignment = VerticalAlignment.Center;
        _list = Scroll(Body, 420);
        // Ağ aboneliği pencerenin kendisinde (silinince Listen bırakır; önceden HudScreen yapıyordu).
        Action<FriendList> onList = _ => { if (Visible) Refresh(); };
        Listen(c => c.OnFriendList += onList, c => c.OnFriendList -= onList);
    }

    /// Pencereyi aç ve sunucudan güncel listeyi iste.
    public void Request()
    {
        Open();
        Client.FriendListRequest();
    }

    void Add()
    {
        string n = (_name.Text ?? "").Trim();
        if (n.Length == 0)
        {
            GameUI.Instance?.Toast("Eklemek istediğin oyuncunun adını yaz (ya da oyuncuya dokunup \"Arkadaş ekle\" de)");
            return;
        }
        Client.FriendAdd(n);
        _name.Text = "";
    }

    void BlockByName()
    {
        string n = (_name.Text ?? "").Trim();
        if (n.Length == 0)
        {
            GameUI.Instance?.Toast("Engellemek istediğin oyuncunun adını yaz");
            return;
        }
        GameUI.Instance?.ShowConfirm("Engelle", $"{n} engellensin mi? Sana fısıltı, davet ve posta gönderemez; arkadaşsanız listeden çıkar.",
            "Engelle", () => { Client.Block(n); _name.Text = ""; });
    }

    public override void Refresh()
    {
        if (!Visible) return;
        var fl = Client.Friends;
        int nf = fl?.Friends.Count ?? 0, nb = fl?.Blocked.Count ?? 0;
        int on = 0;
        if (fl != null) foreach (var f in fl.Friends) if (f.Online) on++;
        _tabFriends.Text = $"Arkadaşlar {nf}/{(fl?.MaxFriends > 0 ? fl.MaxFriends : 50)}";
        _tabBlocked.Text = $"Engellenenler {nb}/{(fl?.MaxBlocked > 0 ? fl.MaxBlocked : 100)}";
        UiKit.SetButtonColor(_tabFriends, !_showBlocked ? UiTheme.AccentDark : UiTheme.Button);
        UiKit.SetButtonColor(_tabBlocked, _showBlocked ? UiTheme.AccentDark : UiTheme.Button);
        _head.Text = _showBlocked ? "" : $"{on} çevrimiçi";
        ClearChildren(_list);
        if (fl == null)
        {
            UiKit.Label(_list, "Yükleniyor…", UiTheme.FontSmall, UiTheme.TextDim);
            return;
        }
        if (_showBlocked)
        {
            if (nb == 0) UiKit.BosDurum(_list, "kilit", "Engellediğin kimse yok");
            foreach (var b in fl.Blocked) BlockedRow(b);
            return;
        }
        foreach (var r in fl.Requests) RequestRow(r);
        if (nf == 0)
            UiKit.BosDurum(_list, "arkadas", "Listende henüz kimse yok",
                "Yukarıya bir oyuncunun adını yaz ya da oyuncuya dokunup \"Arkadaş ekle\"ye bas.");
        foreach (var f in fl.Friends) FriendRow(f);
    }

    HBoxContainer Card(Color bg)
    {
        var card = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        var sb = UiTheme.Box(bg, 12);
        sb.SetCornerRadiusAll(10);
        card.AddThemeStyleboxOverride("panel", sb);
        _list.AddChild(card);
        var h = new HBoxContainer();
        h.AddThemeConstantOverride("separation", 10);
        card.AddChild(h);
        return h;
    }

    void RequestRow(string from)
    {
        var h = Card(new Color(0.08f, 0.2f, 0.2f, 0.97f));
        var l = UiKit.Label(h, $"{from} seni arkadaş eklemek istiyor", UiTheme.FontSmall, new Color(0.6f, 0.95f, 0.9f));
        l.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        l.VerticalAlignment = VerticalAlignment.Center;
        SmallButton(h, "Kabul Et", () => Client.FriendReply(from, true), new Color(0.2f, 0.5f, 0.25f));
        SmallButton(h, "Reddet", () => Client.FriendReply(from, false), UiTheme.Danger);
    }

    void FriendRow(FriendEntry f)
    {
        var h = Card(f.Online ? UiTheme.PanelLight : new Color(0.12f, 0.13f, 0.16f, 0.95f));
        var dot = UiKit.Label(h, "●", UiTheme.FontNormal, f.Online ? new Color(0.35f, 0.9f, 0.4f) : new Color(0.45f, 0.45f, 0.5f));
        dot.VerticalAlignment = VerticalAlignment.Center;
        if (Simge.Sinif(f.Class) is Texture2D sinif)
            h.AddChild(new TextureRect
            {
                Texture = sinif, CustomMinimumSize = new Vector2(44, 44), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, SizeFlagsVertical = SizeFlags.ShrinkCenter,
                Modulate = GameTexts.ClassColor(f.Class).Lightened(0.25f), MouseFilter = MouseFilterEnum.Ignore,
            });
        var v = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        v.AddThemeConstantOverride("separation", 0);
        h.AddChild(v);
        UiKit.Label(v, f.Name, UiTheme.FontSmall + 2, f.Online ? UiTheme.Text : UiTheme.TextDim);
        string where = string.IsNullOrEmpty(f.MapName) ? "" : (f.Online ? "  ·  " : "  ·  son: ") + f.MapName;
        UiKit.Label(v, $"Sv {f.Level} {GameTexts.ClassName(f.Class)}{where}{(f.Online ? "" : "  ·  çevrimdışı")}",
            UiTheme.FontSmall - 4, UiTheme.TextDim);
        string name = f.Name;
        long id = f.CharacterId;
        if (f.Online)
        {
            Mini(h, "Fısılda", () => { Close(); OnWhisper?.Invoke(name); }, UiTheme.Button);
            Mini(h, "Parti", () => Client.PartyInviteByName(name), new Color(0.16f, 0.36f, 0.5f));
        }
        Mini(h, "Posta", () => { Close(); OnMail?.Invoke(name); }, new Color(0.45f, 0.35f, 0.12f));
        Mini(h, "Çıkar", () => GameUI.Instance?.ShowConfirm("Arkadaşı çıkar", $"{name} arkadaş listenden çıkarılsın mı? (Onun listesinden de çıkarsın.)",
            "Çıkar", () => Client.FriendRemove(id)), UiTheme.Danger.Darkened(0.2f));
        Mini(h, "Engelle", () => GameUI.Instance?.ShowConfirm("Engelle", $"{name} engellensin mi? Arkadaşlığınız da biter.",
            "Engelle", () => Client.Block(name, id)), UiTheme.Danger);
    }

    // Otomatik test (--sosyal) için.
    public void TestShowBlocked() { _showBlocked = true; Refresh(); }
    public void TestShowFriends() { _showBlocked = false; Refresh(); }

    static void Mini(Node parent, string text, Action onClick, Color color)
    {
        var b = UiKit.Button(parent, text, onClick, color, UiTheme.FontSmall - 4, 64);
        b.CustomMinimumSize = new Vector2(132, 64);
        b.SizeFlagsVertical = SizeFlags.ShrinkCenter;
    }

    void BlockedRow(BlockedEntry b)
    {
        var h = Card(UiTheme.PanelLight);
        var l = UiKit.Label(h, b.Name, UiTheme.FontSmall, UiTheme.Text);
        l.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        l.VerticalAlignment = VerticalAlignment.Center;
        long id = b.CharacterId;
        SmallButton(h, "Engeli Kaldır", () => Client.Unblock(id)).CustomMinimumSize = new Vector2(240, 70);
    }
}

public partial class MailWindow : GameWindow
{
    public ItemPopup Popup;
    static readonly CultureInfo Tr = new CultureInfo("tr-TR");

    Button _tabInbox, _tabCompose;
    Control _inbox, _compose;
    // Gelen kutusu
    VBoxContainer _mailList, _detail;
    long _selected, _readSent;
    // Yazma
    LineEdit _to, _subject, _goldInput;
    TextEdit _body;
    Label _bodyCount, _fee, _status, _attachHead;
    GridContainer _attachGrid, _bagGrid;
    readonly List<ItemSlot> _attach = new List<ItemSlot>();
    readonly List<ItemSlot> _bag = new List<ItemSlot>();
    /// Eşya da tutulur: çanta sonradan dizilirse (Sırala, takma) yuvada başka bir eşya olabilir, o gönderilmesin.
    readonly List<(int slot, int count, string id, int plus)> _items = new();
    Button _send;
    bool _sending;
    ulong _sendAt;

    public MailWindow() : base("Posta", new Vector2(1700, 960))
    {
        var tabs = new HBoxContainer();
        tabs.AddThemeConstantOverride("separation", 12);
        Body.AddChild(tabs);
        _tabInbox = UiKit.Button(tabs, "Gelen Kutusu", () => ShowCompose(false), null, UiTheme.FontSmall, 70);
        _tabInbox.CustomMinimumSize = new Vector2(360, 70);
        _tabCompose = UiKit.Button(tabs, "Posta Yaz", () => ShowCompose(true), null, UiTheme.FontSmall, 70);
        _tabCompose.CustomMinimumSize = new Vector2(300, 70);

        // ---- Gelen kutusu: solda liste, sağda seçili posta ----
        var ib = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        ib.AddThemeConstantOverride("separation", 20);
        Body.AddChild(ib);
        _inbox = ib;
        var left = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 0.85f };
        ib.AddChild(left);
        _mailList = Scroll(left, 600);
        var right = new PanelContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        right.AddThemeStyleboxOverride("panel", UiTheme.Box(new Color(0.08f, 0.09f, 0.12f, 0.95f), 20));
        ib.AddChild(right);
        var rsc = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        right.AddChild(rsc);
        _detail = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _detail.AddThemeConstantOverride("separation", 10);
        rsc.AddChild(_detail);

        // ---- Yazma: solda alanlar ve ekler, sağda çanta ----
        var cp = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        cp.AddThemeConstantOverride("separation", 24);
        Body.AddChild(cp);
        _compose = cp;
        var form = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        form.AddThemeConstantOverride("separation", 10);
        cp.AddChild(form);
        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", 10);
        form.AddChild(head);
        _to = UiKit.Input(head, "Kime (oyuncunun adı)", 16, false, UiTheme.FontSmall, 72);
        _to.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _subject = UiKit.Input(head, "Konu", 30, false, UiTheme.FontSmall, 72);
        _subject.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _subject.SizeFlagsStretchRatio = 1.4f;
        _body = new TextEdit
        {
            PlaceholderText = "Mesaj", CustomMinimumSize = new Vector2(0, 150), WrapMode = TextEdit.LineWrappingMode.Boundary,
        };
        _body.AddThemeFontSizeOverride("font_size", UiTheme.FontSmall);
        _body.AddThemeStyleboxOverride("normal", UiTheme.Box(UiTheme.InputBg, 16));
        _body.AddThemeStyleboxOverride("focus", UiTheme.Box(UiTheme.InputBg, 16));
        _body.TextChanged += OnBodyChanged;
        form.AddChild(_body);
        _bodyCount = UiKit.Label(form, "", UiTheme.FontSmall - 4, UiTheme.TextDim, HorizontalAlignment.Right);
        _attachHead = UiKit.Label(form, "", UiTheme.FontSmall - 2, UiTheme.Accent);
        _attachGrid = new GridContainer { Columns = 5 };
        _attachGrid.AddThemeConstantOverride("h_separation", 8);
        form.AddChild(_attachGrid);
        var gr = new HBoxContainer();
        gr.AddThemeConstantOverride("separation", 10);
        form.AddChild(gr);
        var gl0 = UiKit.Label(gr, "Gold:", UiTheme.FontSmall, UiTheme.Text);
        gl0.VerticalAlignment = VerticalAlignment.Center;
        gl0.AutowrapMode = TextServer.AutowrapMode.Off;
        gl0.CustomMinimumSize = new Vector2(80, 0);
        _goldInput = UiKit.Input(gr, "0", 12, false, UiTheme.FontSmall, 70);
        _goldInput.CustomMinimumSize = new Vector2(280, 70);
        _goldInput.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        _goldInput.VirtualKeyboardType = LineEdit.VirtualKeyboardTypeEnum.Number;
        _goldInput.TextChanged += _ => UpdateFee();
        gr.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        _send = UiKit.Button(gr, "Gönder", Send, new Color(0.2f, 0.5f, 0.25f), UiTheme.FontNormal, 80);
        _send.CustomMinimumSize = new Vector2(300, 80);
        _send.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        _fee = UiKit.Label(form, "", UiTheme.FontSmall - 4, UiTheme.TextDim);
        _fee.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _status = UiKit.Label(form, "", UiTheme.FontSmall - 2, UiTheme.Error);
        _status.AutowrapMode = TextServer.AutowrapMode.WordSmart;

        var bagCol = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 0.75f };
        cp.AddChild(bagCol);
        UiKit.Label(bagCol, "Çantan (eşyaya dokun → Postaya Koy)", UiTheme.FontSmall - 2, UiTheme.Accent);
        var sc = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        bagCol.AddChild(sc);
        _bagGrid = new GridContainer { Columns = 5 };
        _bagGrid.AddThemeConstantOverride("h_separation", 8);
        _bagGrid.AddThemeConstantOverride("v_separation", 8);
        sc.AddChild(_bagGrid);

        _compose.Visible = false;
        Client.OnMailSendResult += OnSendResult;
        // Ağ aboneliği pencerenin kendisinde (silinince Listen bırakır; önceden HudScreen yapıyordu).
        Action<MailList> onList = _ => { if (Visible) Refresh(); };
        Listen(c => c.OnMailList += onList, c => c.OnMailList -= onList);
        Action<InventoryState> onInv = _ => { if (Visible) Refresh(); };
        Listen(c => c.OnInventory += onInv, c => c.OnInventory -= onInv);
    }

    public override void _ExitTree()
    {
        if (NetworkManager.Instance != null) Client.OnMailSendResult -= OnSendResult;
    }

    /// Gelen kutusunu aç (sunucudan güncel listeyi ister).
    public void Request()
    {
        ShowCompose(false);
        Open();
        Client.MailListRequest();
    }

    /// Posta yazmayı aç (arkadaş listesinden "Posta" ya da "Cevap Yaz").
    public void ComposeTo(string name, string subject = "")
    {
        Open();
        Client.MailListRequest();
        _to.Text = name ?? "";
        if (!string.IsNullOrEmpty(subject)) _subject.Text = subject;
        ShowCompose(true);
    }

    void ShowCompose(bool on)
    {
        _inbox.Visible = !on;
        _compose.Visible = on;
        UiKit.SetButtonColor(_tabInbox, !on ? UiTheme.AccentDark : UiTheme.Button);
        UiKit.SetButtonColor(_tabCompose, on ? UiTheme.AccentDark : UiTheme.Button);
        Refresh();
    }

    public override void Refresh()
    {
        if (!Visible) return;
        var ml = Client.Mail;
        int n = ml?.Mails.Count ?? 0;
        _tabInbox.Text = $"Gelen Kutusu {n}/{(ml?.MaxMails > 0 ? ml.MaxMails : 50)}" + (Client.UnreadMail > 0 ? $"  ({Client.UnreadMail} yeni)" : "");
        if (_compose.Visible) RefreshCompose();
        else RefreshInbox();
    }

    // ---------------- Gelen kutusu ----------------

    Mail Find(long id)
    {
        if (Client.Mail == null) return null;
        foreach (var m in Client.Mail.Mails) if (m.Id == id) return m;
        return null;
    }

    static bool HasAttach(Mail m) => m.Gold > 0 || m.Items.Count > 0;

    void RefreshInbox()
    {
        ClearChildren(_mailList);
        var ml = Client.Mail;
        if (ml == null)
        {
            UiKit.Label(_mailList, "Yükleniyor…", UiTheme.FontSmall, UiTheme.TextDim);
            ShowDetail(null);
            return;
        }
        if (ml.Mails.Count == 0)
            UiKit.BosDurum(_mailList, "posta", "Posta kutun boş");
        if (Find(_selected) == null) _selected = ml.Mails.Count > 0 ? ml.Mails[0].Id : 0;
        foreach (var m in ml.Mails) MailRow(m);
        var cur = Find(_selected);
        if (cur != null && !cur.Read && _readSent != cur.Id)
        {
            _readSent = cur.Id; // açılan posta okundu sayılır (sunucu listeyi yenileyip yollar)
            Client.MailRead(cur.Id);
        }
        ShowDetail(cur);
    }

    void MailRow(Mail m)
    {
        bool sel = m.Id == _selected;
        string from = m.Returned ? $"İade · {m.FromName}" : m.FromName;
        string when = DateTimeOffset.FromUnixTimeMilliseconds(m.SentMs).ToLocalTime().ToString("d MMM HH:mm", Tr);
        var b = new Button
        {
            FocusMode = FocusModeEnum.None, CustomMinimumSize = new Vector2(0, 104), SizeFlagsHorizontal = SizeFlags.ExpandFill,
            Alignment = HorizontalAlignment.Left, ClipText = true,
            Text = (!m.Read ? "● " : "") + m.Subject + "\n" + from + "  ·  " + when + (HasAttach(m) ? "  ·  ekli" : ""),
        };
        b.AddThemeFontSizeOverride("font_size", UiTheme.FontSmall - 2);
        b.AddThemeColorOverride("font_color", !m.Read ? new Color(1f, 0.88f, 0.55f) : UiTheme.Text);
        var bg = sel ? new Color(0.3f, 0.22f, 0.08f, 0.97f) : !m.Read ? new Color(0.16f, 0.2f, 0.28f, 0.97f) : new Color(0.11f, 0.12f, 0.15f, 0.95f);
        UiKit.SetButtonColor(b, bg);
        long id = m.Id;
        b.Pressed += () => Select(id);
        _mailList.AddChild(b);
    }

    void Select(long id)
    {
        _selected = id;
        RefreshInbox();
    }

    void ShowDetail(Mail m)
    {
        ClearChildren(_detail);
        if (m == null)
        {
            if (Client.Mail?.Mails.Count > 0) UiKit.Label(_detail, "Okumak için soldan bir posta seç.", UiTheme.FontSmall, UiTheme.TextDim);
            else UiKit.BosDurum(_detail, "canta", "Arkadaşına eşya ya da Gold yolla", "Posta Yaz'a bas, ekine çantandan eşya koy.");
            return;
        }
        UiKit.Label(_detail, m.Subject, UiTheme.FontNormal, UiTheme.Accent).AutowrapMode = TextServer.AutowrapMode.WordSmart;
        string when = DateTimeOffset.FromUnixTimeMilliseconds(m.SentMs).ToLocalTime().ToString("d MMMM yyyy HH:mm", Tr);
        UiKit.Label(_detail, (m.Returned ? $"İade edildi · {m.FromName} almadı" : $"Kimden: {m.FromName}") + $"   ·   {when}",
            UiTheme.FontSmall - 4, UiTheme.TextDim);
        if (m.ExpiresMs > 0)
        {
            double days = (m.ExpiresMs - SunucuSaati.SimdiMs) / 86_400_000.0;
            UiKit.Label(_detail, days >= 1 ? $"Ekler {Math.Ceiling(days):0} gün içinde alınmazsa göndericiye döner." : "Ekler bugün alınmazsa göndericiye döner.",
                UiTheme.FontSmall - 4, new Color(1f, 0.75f, 0.45f));
        }
        _detail.AddChild(new HSeparator());
        if (!string.IsNullOrEmpty(m.Body))
            UiKit.Label(_detail, m.Body, UiTheme.FontSmall, UiTheme.Text).AutowrapMode = TextServer.AutowrapMode.WordSmart;
        if (HasAttach(m))
        {
            _detail.AddChild(new HSeparator());
            UiKit.Label(_detail, "Ekler (dokun → Al)", UiTheme.FontSmall - 2, UiTheme.Accent);
            var g = new GridContainer { Columns = 5 };
            g.AddThemeConstantOverride("h_separation", 8);
            _detail.AddChild(g);
            for (int i = 0; i < m.Items.Count; i++)
            {
                var it = m.Items[i];
                var s = new ItemSlot(104);
                s.Set(it.ItemId, it.Count, it.Plus);
                int idx = i;
                long mid = m.Id;
                s.Tapped += () => Popup?.Show(it.ItemId, it.Count, new[] { ("Al", (Action)(() => Client.MailTake(mid, idx, false))) }, it.Plus);
                g.AddChild(s);
            }
            if (m.Gold > 0)
            {
                var gh = new HBoxContainer();
                gh.AddThemeConstantOverride("separation", 12);
                _detail.AddChild(gh);
                var gl = UiKit.Label(gh, Gold(m.Gold), UiTheme.FontNormal, HudArt.Gold);
                gl.SizeFlagsHorizontal = SizeFlags.ExpandFill;
                long mid = m.Id;
                SmallButton(gh, "Gold'u Al", () => Client.MailTake(mid, -1, false));
            }
        }
        var bh = new HBoxContainer();
        bh.AddThemeConstantOverride("separation", 14);
        _detail.AddChild(bh);
        long id = m.Id;
        if (HasAttach(m))
        {
            var all = UiKit.Button(bh, "Hepsini Al", () => Client.MailTake(id, 0, true), new Color(0.2f, 0.5f, 0.25f), UiTheme.FontSmall, 76);
            all.CustomMinimumSize = new Vector2(260, 76);
        }
        if (!m.Returned)
        {
            string from = m.FromName, subj = m.Subject;
            var reply = UiKit.Button(bh, "Cevap Yaz", () => ComposeTo(from, subj.StartsWith("Ynt: ") ? subj : Trim("Ynt: " + subj, 30)),
                UiTheme.Button, UiTheme.FontSmall, 76);
            reply.CustomMinimumSize = new Vector2(240, 76);
        }
        var del = UiKit.Button(bh, "Sil", () =>
        {
            if (HasAttach(m)) GameUI.Instance?.Toast("Önce postadaki ekleri al");
            else Client.MailDelete(id);
        }, UiTheme.Danger, UiTheme.FontSmall, 76);
        del.CustomMinimumSize = new Vector2(160, 76);
    }

    static string Trim(string s, int max) => s.Length <= max ? s : s.Substring(0, max);

    // ---------------- Yazma ----------------

    int MaxItems => Client.Mail?.MaxItems > 0 ? Client.Mail.MaxItems : 5;
    int BodyMax => Client.Mail?.BodyMax > 0 ? Client.Mail.BodyMax : 200;

    void OnBodyChanged()
    {
        if (_body.Text.Length > BodyMax)
        {
            int caret = _body.GetCaretColumn();
            _body.Text = _body.Text.Substring(0, BodyMax);
            _body.SetCaretLine(_body.GetLineCount() - 1);
            _body.SetCaretColumn(Math.Min(caret, _body.GetLine(_body.GetLineCount() - 1).Length));
        }
        _bodyCount.Text = $"{_body.Text.Length}/{BodyMax}";
    }

    long ParseGold()
    {
        string t = (_goldInput.Text ?? "").Replace(".", "").Replace(",", "").Replace(" ", "").Trim();
        return long.TryParse(t, out long g) && g > 0 ? g : 0;
    }

    void UpdateFee()
    {
        var ml = Client.Mail;
        long fee = ml?.Fee ?? 100;
        int pct = ml?.FeePercent ?? 1;
        long gold = ParseGold();
        long total = fee + gold * pct / 100;
        _fee.Text = $"Ücret: {Gold(total)} ({Gold(fee)} + gönderilen Gold'un %{pct}'i; ücret oyundan silinir)";
    }

    void RefreshCompose()
    {
        var ml = Client.Mail;
        int minLv = ml?.AttachMinLevel ?? 20;
        int myLv = Client.Me?.Level ?? Client.World?.Character?.Level ?? 0;
        bool canAttach = myLv >= minLv;
        _subject.MaxLength = ml?.SubjectMax > 0 ? ml.SubjectMax : 30;
        _attachHead.Text = canAttach
            ? $"Ekler ({_items.Count}/{MaxItems} eşya yığını) · dokun → Çıkar"
            : $"Gold ve eşya göndermek için en az {minLv}. seviye olmalısın; şimdilik yalnız yazı gönderebilirsin.";
        _attachHead.AddThemeColorOverride("font_color", canAttach ? UiTheme.Accent : UiTheme.Error);
        _goldInput.Editable = canAttach;
        if (!canAttach) { _items.Clear(); _goldInput.Text = ""; }
        _bodyCount.Text = $"{_body.Text.Length}/{BodyMax}";
        UpdateFee();

        EkleriDogrula();
        while (_attach.Count < MaxItems)
        {
            int idx = _attach.Count;
            var s = new ItemSlot(104) { EmptyText = "" };
            s.Tapped += () => AttachTapped(idx);
            _attachGrid.AddChild(s);
            _attach.Add(s);
        }
        for (int i = 0; i < _attach.Count; i++)
        {
            _attach[i].Visible = i < MaxItems && canAttach;
            _attach[i].Set(null, 0);
        }
        var inv = Client.Inventory;
        for (int i = 0; i < _items.Count && i < _attach.Count; i++)
        {
            var (slot, count, _, _) = _items[i];
            var it = BagItem(slot);
            if (it != null) _attach[i].Set(it.ItemId, count > 0 ? count : it.Count, it.Plus);
        }

        int size = inv?.Size > 0 ? inv.Size : 30;
        while (_bag.Count < size)
        {
            int idx = _bag.Count;
            var slot = new ItemSlot(96) { Group = "posta_canta", Index = idx };
            slot.Tapped += () => BagTapped(idx);
            _bagGrid.AddChild(slot);
            _bag.Add(slot);
        }
        for (int i = 0; i < _bag.Count; i++)
        {
            _bag[i].Visible = i < size;
            _bag[i].Set(null, 0);
            _bag[i].EmptyText = "";
        }
        if (inv != null)
            foreach (var it in inv.Items)
            {
                if (it.Slot < 0 || it.Slot >= _bag.Count) continue;
                int put = Attached(it.Slot);
                if (put == 0) _bag[it.Slot].Set(it.ItemId, it.Count, it.Plus);
                else if (put < it.Count) _bag[it.Slot].Set(it.ItemId, it.Count - put, it.Plus);
                else _bag[it.Slot].EmptyText = "postada";
            }
        // Cevap gelmeden bağlantı koptuysa düğme kilitli kalmasın.
        if (_sending && Time.GetTicksMsec() - _sendAt > 10000) _sending = false;
        _send.Disabled = _sending;
    }

    /// Yuvasındaki eşya değişmiş ekleri düşürür (aynı eşya başka yuvaya geçtiyse onu izler); düşen olduysa true.
    bool EkleriDogrula()
    {
        for (int i = 0; i < _items.Count; i++)
        {
            var (slot, count, id, plus) = _items[i];
            if (BagItem(slot) is { } it && it.ItemId == id && it.Plus == plus) continue;
            int yeni = -1;
            if (Client.Inventory != null)
                foreach (var st in Client.Inventory.Items)
                    if (st.ItemId == id && st.Plus == plus && !_items.Exists(o => o.slot == st.Slot)) { yeni = st.Slot; break; }
            if (yeni >= 0) _items[i] = (yeni, count, id, plus);
        }
        return _items.RemoveAll(o => BagItem(o.slot) is not { } it || it.ItemId != o.id || it.Plus != o.plus) > 0;
    }

    ItemStack BagItem(int slot)
    {
        var inv = Client.Inventory;
        if (inv == null) return null;
        foreach (var it in inv.Items) if (it.Slot == slot) return it;
        return null;
    }

    /// Postaya konan adet (0: konmadı); count 0 olarak tutulan "yığının hepsi" demektir.
    int Attached(int slot)
    {
        foreach (var (s, c, _, _) in _items)
            if (s == slot) return c > 0 ? c : BagItem(slot)?.Count ?? 0;
        return 0;
    }

    void BagTapped(int idx)
    {
        var s = _bag[idx];
        if (string.IsNullOrEmpty(s.ItemId) || Popup == null) return;
        var acts = new List<(string, Action)> { ("Postaya Koy", () => Attach(idx, 0)) };
        if (s.Count > 1) acts.Add(("1 Tane Koy", () => Attach(idx, 1)));
        Popup.Show(s.ItemId, s.Count, acts, s.Plus);
    }

    void Attach(int slot, int count)
    {
        int myLv = Client.Me?.Level ?? 0;
        int minLv = Client.Mail?.AttachMinLevel ?? 20;
        if (myLv < minLv)
        {
            GameUI.Instance?.Toast($"Eşya göndermek için en az {minLv}. seviye olmalısın");
            return;
        }
        int i = _items.FindIndex(o => o.slot == slot);
        if (i < 0 && _items.Count >= MaxItems)
        {
            GameUI.Instance?.Toast($"Bir postaya en fazla {MaxItems} eşya yığını konur");
            return;
        }
        var it = BagItem(slot);
        if (it == null) return;
        if (i >= 0) _items[i] = (slot, count == 0 ? 0 : Math.Min(it.Count, Attached(slot) + count), it.ItemId, it.Plus);
        else _items.Add((slot, count, it.ItemId, it.Plus));
        RefreshCompose();
    }

    void AttachTapped(int idx)
    {
        if (idx >= _items.Count) return;
        var it = BagItem(_items[idx].slot);
        if (it == null || Popup == null)
        {
            _items.RemoveAt(idx);
            RefreshCompose();
            return;
        }
        Popup.Show(it.ItemId, Attached(it.Slot), new[] { ("Postadan Çıkar", (Action)(() => { _items.RemoveAt(idx); RefreshCompose(); })) }, it.Plus);
    }

    void Send()
    {
        string to = (_to.Text ?? "").Trim(), subj = (_subject.Text ?? "").Trim();
        if (to == "" || subj == "")
        {
            _status.Text = to == "" ? "Alıcının adını yaz." : "Konu yaz.";
            return;
        }
        // Çanta bu arada değiştiyse ek düşer: oyuncu görmeden eksik posta gitmesin.
        if (EkleriDogrula())
        {
            RefreshCompose();
            _status.Text = "Çantan değişti; ekleri bir daha kontrol edip gönder.";
            return;
        }
        _sending = true;
        _sendAt = Time.GetTicksMsec();
        _send.Disabled = true;
        _status.Text = "";
        Client.MailSend(to, subj, _body.Text.Trim(), ParseGold(), _items.ConvertAll(o => (o.slot, o.count)));
    }

    // Otomatik test (--sosyal) için.
    public void TestFill(string subject, string body, string gold)
    {
        _subject.Text = subject;
        _body.Text = body;
        _goldInput.Text = gold;
        RefreshCompose();
    }
    public void TestAttach(int slot) => Attach(slot, 0);
    public void TestSend() => Send();
    public void TestTakeAll() { if (_selected != 0) Client.MailTake(_selected, 0, true); }

    void OnSendResult(MailSendResult r)
    {
        _sending = false;
        _send.Disabled = false;
        if (!r.Ok)
        {
            _status.Text = r.Message;
            return;
        }
        GameUI.Instance?.Toast(r.Message, 4);
        _to.Text = _subject.Text = _goldInput.Text = "";
        _body.Text = "";
        _items.Clear();
        _status.Text = "";
        if (Visible) ShowCompose(false);
    }
}
