// Oyuncular arası takas (sunucu: server/internal/game/trade.go).
//  - TradeInvitePanel : sana gelen takas isteği (Kabul / Reddet), süre dolunca kapanır.
//  - TradeWindow      : iki tarafın teklifi ve çantan. Çantadan eşyaya dokun → "Takasa Koy" (ya da basılı tutup
//                       teklif alanına sürükle), Gold yaz → "Gold Koy". Sonra "Kabul Ediyorum". Teklif değişince
//                       iki tarafın kabulü de düşer; ikisi de kabul edince takas sunucuda yapılır.
// Takas başlatmak: bir oyuncuya dokun → "Takas" (ya da sohbete /takas Ad).

using System;
using System.Collections.Generic;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class TradeInvitePanel : PanelContainer
{
    Label _text, _timer;
    TradeInvite _inv;
    GameClient Client => NetworkManager.Instance.Client;

    public TradeInvitePanel()
    {
        var sb = UiTheme.Box(new Color(0.12f, 0.10f, 0.05f, 0.97f), 30);
        sb.BorderColor = UiTheme.Accent;
        sb.SetBorderWidthAll(4);
        sb.SetCornerRadiusAll(16);
        AddThemeStyleboxOverride("panel", sb);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 14);
        AddChild(v);
        UiKit.Label(v, "TAKAS İSTEĞİ", UiTheme.FontSmall, UiTheme.TextDim, HorizontalAlignment.Center);
        _text = UiKit.Label(v, "", UiTheme.FontNormal, UiTheme.Text, HorizontalAlignment.Center);
        _text.CustomMinimumSize = new Vector2(760, 0);
        UiKit.Label(v, "İkiniz de eşya ve Gold koyup kabul edince takas olur.",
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

    public void Show(TradeInvite inv)
    {
        _inv = inv;
        _text.Text = $"{inv.FromName} seninle takas yapmak istiyor.";
        Visible = true;
        MoveToFront();
        UpdateTimer();
    }

    public void Reply(bool accept)
    {
        if (_inv == null) return;
        Client.TradeReply(_inv.FromName, accept);
        _inv = null;
        Visible = false;
    }

    void UpdateTimer()
    {
        if (_inv == null) return;
        long left = (_inv.ExpiresMs - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()) / 1000;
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

public partial class TradeWindow : GameWindow
{
    public ItemPopup Popup;
    const int OfferCols = 4;
    readonly List<ItemSlot> _mine = new List<ItemSlot>();
    readonly List<ItemSlot> _theirs = new List<ItemSlot>();
    readonly List<ItemSlot> _bag = new List<ItemSlot>();
    GridContainer _mineGrid, _theirGrid, _bagGrid;
    Label _mineTitle, _theirTitle, _mineGold, _theirGold, _status, _goldLock;
    Button _goldBtn;
    LineEdit _goldInput;
    Button _accept;
    bool _closingFromServer;

    // Kendi teklifim (sunucudan gelen son hâl): çanta yuvası → adet.
    readonly List<(int slot, int count)> _offer = new List<(int, int)>();
    long _gold;

    public TradeWindow() : base("Takas", new Vector2(1700, 940))
    {
        UiKit.Label(Body, "Çantandan eşyaya dokun ya da basılı tutup teklifine sürükle. İkiniz de kabul edince takas olur; teklif değişirse kabuller düşer.",
            UiTheme.FontSmall - 2, UiTheme.TextDim);
        var h = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        h.AddThemeConstantOverride("separation", 28);
        Body.AddChild(h);

        // Sol: iki teklif alt alta.
        var left = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        left.AddThemeConstantOverride("separation", 8);
        h.AddChild(left);
        _theirTitle = UiKit.Label(left, "", UiTheme.FontNormal, UiTheme.Accent);
        _theirGrid = OfferGrid(left);
        _theirGold = UiKit.Label(left, "", UiTheme.FontSmall, UiTheme.Text);
        left.AddChild(new HSeparator());
        _mineTitle = UiKit.Label(left, "", UiTheme.FontNormal, UiTheme.Accent);
        _mineGrid = OfferGrid(left);
        var gr = new HBoxContainer();
        gr.AddThemeConstantOverride("separation", 10);
        left.AddChild(gr);
        _mineGold = UiKit.Label(gr, "", UiTheme.FontSmall, UiTheme.Text);
        _mineGold.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _goldInput = UiKit.Input(gr, "Gold", 12, false, UiTheme.FontSmall, 70);
        _goldInput.CustomMinimumSize = new Vector2(240, 70);
        _goldInput.VirtualKeyboardType = LineEdit.VirtualKeyboardTypeEnum.Number;
        _goldBtn = SmallButton(gr, "Gold Koy", SetGold);
        // Güven şartı: oyun süresi yetmeyen oyuncu Gold koyamaz, Gold'lu takası kabul edemez (sunucu nedeni yazar).
        _goldLock = UiKit.Label(left, "", UiTheme.FontSmall, UiTheme.Error);
        _goldLock.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _goldLock.Visible = false;

        // Sağ: çanta.
        var right = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        right.SizeFlagsStretchRatio = 0.8f;
        h.AddChild(right);
        UiKit.Label(right, "Çantan", UiTheme.FontNormal, UiTheme.Accent);
        var sc = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        right.AddChild(sc);
        _bagGrid = new GridContainer { Columns = 5 };
        _bagGrid.AddThemeConstantOverride("h_separation", 8);
        _bagGrid.AddThemeConstantOverride("v_separation", 8);
        sc.AddChild(_bagGrid);

        // Alt: durum ve butonlar.
        _status = UiKit.Label(Body, "", UiTheme.FontSmall, UiTheme.Text);
        _status.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        var bh = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
        bh.AddThemeConstantOverride("separation", 30);
        Body.AddChild(bh);
        _accept = UiKit.Button(bh, "Kabul Ediyorum", ToggleAccept, new Color(0.2f, 0.5f, 0.25f), UiTheme.FontNormal, 84);
        _accept.CustomMinimumSize = new Vector2(420, 84);
        var cancel = UiKit.Button(bh, "Takası İptal Et", Cancel, UiTheme.Danger, UiTheme.FontNormal, 84);
        cancel.CustomMinimumSize = new Vector2(360, 84);

        // "Kapat" ya da geri tuşu takası iptal eder.
        Closed += () =>
        {
            if (!_closingFromServer && Client.InTrade) Client.TradeCancel();
            _closingFromServer = false;
        };
        // Ağ aboneliği pencerenin kendisinde (silinince Listen bırakır; önceden HudScreen yapıyordu).
        Action<TradeState> onTrade = OnState;
        Listen(c => c.OnTradeState += onTrade, c => c.OnTradeState -= onTrade);
    }

    GridContainer OfferGrid(Control parent)
    {
        var g = new GridContainer { Columns = OfferCols * 2 };
        g.AddThemeConstantOverride("h_separation", 6);
        g.AddThemeConstantOverride("v_separation", 6);
        parent.AddChild(g);
        return g;
    }

    /// Sunucudan takas durumu geldi: açıksa pencereyi aç/yenile, kapandıysa kapat ve nedenini göster.
    public void OnState(TradeState st)
    {
        if (st == null || !st.Open)
        {
            if (Visible)
            {
                _closingFromServer = true;
                Close();
            }
            if (st != null && !string.IsNullOrEmpty(st.Message)) GameUI.Instance?.Toast(st.Message, 4);
            return;
        }
        _offer.Clear();
        foreach (var it in st.Me.Items) _offer.Add((it.Slot, it.Count));
        _gold = st.Me.Gold;
        if (!Visible)
        {
            _goldInput.Text = "";
            Open();
        }
        else Refresh();
        if (!string.IsNullOrEmpty(st.Message)) _status.Text = st.Message;
    }

    void EnsureOffer(List<ItemSlot> list, GridContainer grid, string group, int n, bool mine)
    {
        while (list.Count < n)
        {
            int idx = list.Count;
            var slot = new ItemSlot(104) { Group = group, Index = idx };
            if (mine) slot.Tapped += () => MineTapped(idx);
            else slot.Tapped += () => TheirsTapped(idx);
            grid.AddChild(slot);
            list.Add(slot);
        }
        for (int i = 0; i < list.Count; i++) list[i].Visible = i < n;
    }

    public override void Refresh()
    {
        if (!Visible) return;
        var st = Client.Trade;
        if (st == null || !st.Open) return;
        int max = st.MaxItems > 0 ? st.MaxItems : 12;
        string other = st.Other?.Name ?? "?";
        TitleLabel.Text = $"Takas · {other}";

        EnsureOffer(_theirs, _theirGrid, null, max, false);
        foreach (var s in _theirs) s.Set(null, 0);
        for (int i = 0; i < st.Other.Items.Count && i < _theirs.Count; i++)
        {
            var it = st.Other.Items[i];
            _theirs[i].Set(it.ItemId, it.Count, it.Plus);
        }
        _theirTitle.Text = $"{other} veriyor" + (st.Other.Accepted ? "   ✔ KABUL ETTİ" : "");
        _theirTitle.AddThemeColorOverride("font_color", st.Other.Accepted ? new Color(0.5f, 0.9f, 0.5f) : UiTheme.Accent);
        _theirGold.Text = $"Gold: {Gold(st.Other.Gold)}";

        EnsureOffer(_mine, _mineGrid, "takas", max, true);
        foreach (var s in _mine) s.Set(null, 0);
        for (int i = 0; i < st.Me.Items.Count && i < _mine.Count; i++)
        {
            var it = st.Me.Items[i];
            _mine[i].Set(it.ItemId, it.Count, it.Plus);
        }
        _mineTitle.Text = "Sen veriyorsun" + (st.Me.Accepted ? "   ✔ KABUL ETTİN" : "");
        _mineTitle.AddThemeColorOverride("font_color", st.Me.Accepted ? new Color(0.5f, 0.9f, 0.5f) : UiTheme.Accent);
        _mineGold.Text = $"Gold: {Gold(st.Me.Gold)}  (sende {Gold(Client.Me?.Gold ?? 0)})";
        bool locked = !string.IsNullOrEmpty(st.GoldLock);
        _goldLock.Text = st.GoldLock;
        _goldLock.Visible = locked;
        _goldInput.Editable = !locked;
        _goldBtn.Disabled = locked;

        // Çanta: takasa konan adet düşülmüş hâliyle.
        var inv = Client.Inventory;
        int size = inv?.Size > 0 ? inv.Size : 30;
        while (_bag.Count < size)
        {
            int idx = _bag.Count;
            var slot = new ItemSlot(104) { Group = "canta", Index = idx, Draggable = true, OnDrop = Dropped };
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
                int left = it.Count - Offered(it.Slot);
                if (left > 0) _bag[it.Slot].Set(it.ItemId, left, it.Plus);
                else _bag[it.Slot].EmptyText = "takasta";
            }

        bool both = st.Me.Accepted && st.Other.Accepted;
        _accept.Text = st.Me.Accepted ? "Kabulü Geri Al" : "Kabul Ediyorum";
        UiKit.SetButtonColor(_accept, st.Me.Accepted ? UiTheme.Button : new Color(0.2f, 0.5f, 0.25f));
        if (string.IsNullOrEmpty(st.Message) || both)
            _status.Text = st.Me.Accepted
                ? (st.Other.Accepted ? "Takas yapılıyor…" : $"{other} kabul edince takas olur.")
                : st.Other.Accepted ? $"{other} kabul etti. Teklife bak, uygunsa sen de kabul et." : "";
    }

    int Offered(int bagSlot)
    {
        foreach (var o in _offer) if (o.slot == bagSlot) return o.count;
        return 0;
    }

    void Send() => Client.TradeSetOffer(_offer, _gold);

    void AddItem(int bagSlot, int count)
    {
        var inv = Client.Inventory;
        if (inv == null) return;
        int have = 0;
        foreach (var it in inv.Items) if (it.Slot == bagSlot) have = it.Count;
        if (have <= 0) return;
        int max = Client.Trade?.MaxItems > 0 ? Client.Trade.MaxItems : 12;
        int i = _offer.FindIndex(o => o.slot == bagSlot);
        if (i < 0 && _offer.Count >= max)
        {
            GameUI.Instance?.Toast($"Takasa en fazla {max} eşya koyabilirsin");
            return;
        }
        int now = i >= 0 ? _offer[i].count : 0;
        int n = Math.Min(have, now + (count <= 0 ? have : count));
        if (i >= 0) _offer[i] = (bagSlot, n);
        else _offer.Add((bagSlot, n));
        Send();
    }

    void RemoveItem(int offerIdx)
    {
        if (offerIdx < 0 || offerIdx >= _offer.Count) return;
        _offer.RemoveAt(offerIdx);
        Send();
    }

    void SetGold()
    {
        string t = _goldInput.Text.Replace(".", "").Replace(",", "").Replace(" ", "").Trim();
        if (t == "") t = "0";
        if (!long.TryParse(t, out long g) || g < 0)
        {
            GameUI.Instance?.Toast("Geçerli bir Gold miktarı yaz");
            return;
        }
        if (g > (Client.Me?.Gold ?? 0))
        {
            GameUI.Instance?.Toast("Bu kadar Gold'un yok");
            return;
        }
        _gold = g;
        Send();
    }

    void ToggleAccept()
    {
        var st = Client.Trade;
        if (st == null || !st.Open) return;
        Client.TradeAccept(!st.Me.Accepted);
    }

    void Cancel()
    {
        if (Client.InTrade) Client.TradeCancel();
    }

    void BagTapped(int idx)
    {
        var s = _bag[idx];
        if (string.IsNullOrEmpty(s.ItemId) || Popup == null) return;
        var acts = new List<(string, Action)> { ("Takasa Koy", () => AddItem(idx, 0)) };
        if (s.Count > 1)
        {
            acts.Add(("1 Tane Koy", () => AddItem(idx, 1)));
            if (s.Count >= 20) acts.Add(("10 Tane Koy", () => AddItem(idx, 10)));
        }
        Popup.Show(s.ItemId, s.Count, acts, s.Plus);
    }

    void MineTapped(int idx)
    {
        var s = _mine[idx];
        if (string.IsNullOrEmpty(s.ItemId) || Popup == null) return;
        Popup.Show(s.ItemId, s.Count, new[] { ("Takastan Çıkar", (Action)(() => RemoveItem(idx))) }, s.Plus);
    }

    void TheirsTapped(int idx)
    {
        var s = _theirs[idx];
        if (string.IsNullOrEmpty(s.ItemId) || Popup == null) return;
        Popup.Show(s.ItemId, s.Count, Array.Empty<(string, Action)>(), s.Plus);
    }

    /// Çantadan sürüklenen eşya teklif alanına bırakılınca takasa konur; çantada başka yuvaya bırakılırsa yer değişir.
    void Dropped(ItemSlot src, ItemSlot to)
    {
        if (to == null || to == src) return;
        if (to.Group == "takas") AddItem(src.Index, 0);
        else if (to.Group == "canta" && Offered(src.Index) == 0 && Offered(to.Index) == 0) Client.MoveItem(src.Index, to.Index);
    }
}
