using System;
using System.Collections.Generic;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class MarketWindow : GameWindow
{
    enum Tab { Search, Mine, Sell }
    Tab _tab = Tab.Search;
    readonly Button[] _tabs = new Button[3];
    HBoxContainer _searchBar;
    LineEdit _query, _minPlus;
    VBoxContainer _list;
    Label _status;
    int _page;
    List<MarketListing> _results = new List<MarketListing>();
    bool _hasMore, _loading;

    // Satış formu
    VBoxContainer _sellForm;
    int _sellSlot = -1;
    LineEdit _count, _price;
    Label _sellInfo;

    // Tezgâh görünümü: meydanda bir tezgâha dokununca sadece o satıcının malları.
    string _seller = "";
    HBoxContainer _stallBar;
    Label _stallLabel;
    // İlanlarım: tezgâh tabelası
    HBoxContainer _signBar;
    LineEdit _sign;

    public MarketWindow() : base("Pazar", new Vector2(1500, 900))
    {
        var tabs = new HBoxContainer();
        Body.AddChild(tabs);
        string[] names = { "Ara", "İlanlarım", "Sat" };
        for (int i = 0; i < 3; i++)
        {
            var t = (Tab)i;
            _tabs[i] = UiKit.Button(tabs, names[i], () => SetTab(t), null, UiTheme.FontNormal, 76);
            _tabs[i].SizeFlagsHorizontal = SizeFlags.ExpandFill;
        }
        // Pazar sohbeti: alım-satım konuşmaları için sohbetin Pazar kanalını açar.
        var talk = UiKit.Button(tabs, "Pazar Sohbeti", () =>
        {
            Close();
            GameUI.Instance?.Hud?.Chat?.StartTrade();
        }, UiTheme.Dark, UiTheme.FontSmall, 76);
        talk.AddThemeColorOverride("font_color", ChatPanel.TradeColor);
        talk.CustomMinimumSize = new Vector2(250, 76);

        _stallBar = new HBoxContainer();
        Body.AddChild(_stallBar);
        _stallLabel = UiKit.Label(_stallBar, "", UiTheme.FontNormal, ChatPanel.TradeColor);
        _stallLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _stallLabel.VerticalAlignment = VerticalAlignment.Center;
        _stallLabel.ClipText = true;
        SmallButton(_stallBar, "Satıcıya Fısılda", () =>
        {
            string who = _seller;
            Close();
            GameUI.Instance?.Hud?.Chat?.StartWhisper(who);
        }, UiTheme.AccentDark);
        SmallButton(_stallBar, "Bütün Pazar", () =>
        {
            _seller = "";
            Refresh();
            Search(0);
        });
        _stallBar.Visible = false;

        _signBar = new HBoxContainer();
        Body.AddChild(_signBar);
        UiKit.Label(_signBar, "Tabelan", UiTheme.FontSmall);
        _sign = UiKit.Input(_signBar, "Tezgâhına yazı as: \"Ucuz iksir!\"", 32, false, UiTheme.FontNormal, 76);
        _sign.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _sign.TextSubmitted += _ => SaveSign();
        SmallButton(_signBar, "As", SaveSign, UiTheme.AccentDark);
        _signBar.Visible = false;

        _searchBar = new HBoxContainer();
        Body.AddChild(_searchBar);
        _query = UiKit.Input(_searchBar, "Eşya adı (boş = hepsi)", 40, false, UiTheme.FontNormal, 76);
        _query.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _query.TextSubmitted += _ => Search(0);
        _minPlus = UiKit.Input(_searchBar, "En az +", 2, false, UiTheme.FontNormal, 76);
        _minPlus.CustomMinimumSize = new Vector2(190, 76);
        _minPlus.VirtualKeyboardType = LineEdit.VirtualKeyboardTypeEnum.Number;
        _minPlus.TextSubmitted += _ => Search(0);
        SmallButton(_searchBar, "Ara", () => Search(0), UiTheme.AccentDark);

        _status = UiKit.Label(Body, "", UiTheme.FontSmall, UiTheme.TextDim);
        _list = Scroll(Body);

        _sellForm = new VBoxContainer();
        Body.AddChild(_sellForm);
        _sellInfo = UiKit.Label(_sellForm, "", UiTheme.FontSmall, UiTheme.Text);
        var fr = new HBoxContainer();
        _sellForm.AddChild(fr);
        UiKit.Label(fr, "Adet", UiTheme.FontSmall);
        _count = UiKit.Input(fr, "1", 6, false, UiTheme.FontNormal, 76);
        _count.CustomMinimumSize = new Vector2(180, 76);
        _count.VirtualKeyboardType = LineEdit.VirtualKeyboardTypeEnum.Number;
        UiKit.Label(fr, "Toplam fiyat", UiTheme.FontSmall);
        _price = UiKit.Input(fr, "Gold", 12, false, UiTheme.FontNormal, 76);
        _price.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _price.VirtualKeyboardType = LineEdit.VirtualKeyboardTypeEnum.Number;
        _price.TextChanged += _ => UpdateSellInfo();
        SmallButton(fr, "İlana Koy", ListItem, UiTheme.AccentDark);
        _sellForm.Visible = false;
    }

    /// İlanlarım sekmesi (tezgâh tabelası burada).
    public void ShowMine() => SetTab(Tab.Mine);

    void SetTab(Tab t)
    {
        _tab = t;
        _sellSlot = -1;
        Refresh();
        if (t != Tab.Sell) Search(0);
    }

    /// Çantadan "Pazara Koy" ile gelindi.
    public void StartSell(int slot)
    {
        if (!Visible) Open();
        _tab = Tab.Sell;
        Refresh();
        PickForSale(slot);
    }

    public override void Refresh()
    {
        if (!Visible) return;
        var city = Client.Data?.City;
        TitleLabel.Text = city != null && !string.IsNullOrEmpty(city.BazaarName) ? $"Pazar · {city.BazaarName}" : "Pazar";
        for (int i = 0; i < 3; i++) UiKit.SetButtonColor(_tabs[i], (int)_tab == i ? UiTheme.AccentDark : UiTheme.Button);
        bool stall = _tab == Tab.Search && _seller != "";
        _stallBar.Visible = stall;
        _searchBar.Visible = _tab == Tab.Search && !stall;
        _signBar.Visible = _tab == Tab.Mine;
        if (city != null && city.StallTitleMax > 0) _sign.MaxLength = city.StallTitleMax;
        _sellForm.Visible = _tab == Tab.Sell && _sellSlot >= 0;
        if (_tab == Tab.Sell) ShowSellList();
        else ShowResults();
    }

    public void OnOpened()
    {
        _tab = Tab.Search;
        _seller = "";
        _query.Text = "";
        _minPlus.Text = "";
        Refresh();
        Search(0);
    }

    /// Meydandaki bir tezgâha dokunuldu: sadece o satıcının malları.
    public void OpenStall(string seller, string title)
    {
        if (!Visible) Open();
        _tab = Tab.Search;
        _seller = seller ?? "";
        _query.Text = "";
        _minPlus.Text = "";
        _stallLabel.Text = $"Tezgâh: {_seller}" + (string.IsNullOrWhiteSpace(title) ? "" : $"  ·  “{title}”");
        Refresh();
        Search(0);
    }

    void SaveSign()
    {
        string t = (_sign.Text ?? "").Trim();
        GameUI.Instance.Run(async () =>
        {
            var r = await Client.StallTitleAsync(t);
            if (r.Result != ResultCode.Ok) Fail(r.Result, r.Message);
            else
            {
                _sign.Text = r.Title;
                GameUI.Instance.Toast(r.Message);
            }
        });
    }

    async void Search(int page)
    {
        if (_loading) return;
        _loading = true;
        _status.Text = "Aranıyor...";
        try
        {
            var r = await Client.MarketSearchAsync(new MarketSearchRequest
            {
                Query = _query.Text.Trim(),
                MinPlus = _seller != "" ? 0 : int.TryParse(_minPlus.Text.Trim().TrimStart('+'), out int mp) ? mp : 0,
                OnlyMine = _tab == Tab.Mine,
                SellerName = _tab == Tab.Search ? _seller : "",
                Page = page,
            });
            if (r.Result != ResultCode.Ok)
            {
                _status.Text = GameTexts.Error(r.Result);
                return;
            }
            if (page == 0) _results.Clear();
            _results.AddRange(r.Listings);
            _page = page;
            _hasMore = r.HasMore;
            ShowResults();
        }
        catch (Exception e)
        {
            _status.Text = GameTexts.Describe(e);
        }
        finally
        {
            _loading = false;
        }
    }

    void ShowResults()
    {
        if (_tab == Tab.Sell) return;
        ClearChildren(_list);
        int max = Client.Data?.MarketMaxListings ?? 0;
        string where = Client.Data?.City?.BazaarName ?? "pazar meydanı";
        _status.Text = _results.Count == 0
                ? (_tab == Tab.Mine ? $"Hiç ilanın yok. Bir eşya koyunca tezgâhın {where} içinde kurulur." :
                   _seller != "" ? "Bu tezgâhta mal kalmamış." : "Sonuç yok.")
            : _tab == Tab.Mine ? $"{_results.Count} ilanın var (en fazla {max}). Tezgâhın {where} içinde, oyundan çıksan da açık."
            : _seller != "" ? $"{_results.Count} mal" : $"{_results.Count} ilan";
        foreach (var l in _results)
        {
            var left = TimeSpan.FromMilliseconds(Math.Max(0, l.ExpiresAtMs - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));
            string extra = $"{Gold(l.Price)}" + (l.Count > 1 ? $" (tanesi {l.Price / l.Count:N0})" : "") +
                           $" · {UiKit.EscapeBb(l.SellerName)} · {(int)left.TotalHours} sa kaldı";
            var row = Row(_list, l.ItemId, l.Count, extra, l.Plus);
            var id = l.Id;
            var item = l.ItemId;
            int lplus = l.Plus;
            long lprice = l.Price;
            bool mine = l.Mine;
            int lcount = l.Count;
            SmallButton(row, "Bilgi", () => GameUI.Instance?.Hud?.Popup?.Show(item, lcount,
                mine ? new (string, Action)[0] : new (string, Action)[] { ("Satın Al", () => Buy(id, lprice)) }, lplus,
                $"[color=#e0a838]İlan fiyatı: {Gold(lprice)}" + (lcount > 1 ? $" (tanesi {lprice / lcount:N0})" : "") + "[/color]"));
            if (l.Mine) SmallButton(row, "İptal", () => Cancel(id), UiTheme.Danger);
            else SmallButton(row, "Satın Al", () => Buy(id, l.Price), UiTheme.AccentDark);
        }
        if (_hasMore) UiKit.Button(_list, "Daha fazla", () => Search(_page + 1), null, UiTheme.FontSmall, 70);
    }

    void Buy(long id, long price)
    {
        if ((Client.Me?.Gold ?? 0) < price)
        {
            GameUI.Instance.Toast("Yeterli Gold yok.");
            return;
        }
        GameUI.Instance.Run(async () =>
        {
            var r = await Client.MarketBuyAsync(id);
            if (r.Result != ResultCode.Ok) Fail(r.Result, r.Message);
            else GameUI.Instance.Toast(string.IsNullOrEmpty(r.Message) ? "Satın aldın." : r.Message);
            _results.RemoveAll(x => x.Id == id);
            ShowResults();
        });
    }

    void Cancel(long id)
    {
        GameUI.Instance.Run(async () =>
        {
            var r = await Client.MarketCancelAsync(id);
            if (r.Result != ResultCode.Ok) Fail(r.Result, r.Message);
            else GameUI.Instance.Toast(string.IsNullOrEmpty(r.Message) ? "İlan kaldırıldı, eşya çantana döndü." : r.Message);
            _results.RemoveAll(x => x.Id == id);
            ShowResults();
        });
    }

    void ShowSellList()
    {
        ClearChildren(_list);
        int tax = Client.Data?.MarketTaxPercent ?? 0;
        _status.Text = $"Satmak istediğin eşyayı seç. Tezgâhın meydanda kurulur ve oyundan çıksan da açık kalır. İlan vermek ücretsizdir; satılınca fiyattan %{tax} vergi kesilir ve Gold, çevrimdışıyken bile hesabına geçer.";
        var inv = Client.Inventory;
        if (inv == null) return;
        foreach (var st in inv.Items)
        {
            var row = Row(_list, st.ItemId, st.Count, GameDB.TypeName(GameDB.Item(st.ItemId)?.Type), st.Plus);
            int slot = st.Slot;
            SmallButton(row, _sellSlot == slot ? "Seçili" : "Seç", () => PickForSale(slot),
                _sellSlot == slot ? UiTheme.AccentDark : (Color?)null);
        }
    }

    void PickForSale(int slot)
    {
        _sellSlot = slot;
        var st = FindSlot(slot);
        if (st == null) return;
        _count.Text = st.Count.ToString();
        _price.Text = "";
        _sellForm.Visible = true;
        ShowSellList();
        UpdateSellInfo();
    }

    ItemStack FindSlot(int slot)
    {
        var inv = Client.Inventory;
        if (inv == null) return null;
        foreach (var s in inv.Items) if (s.Slot == slot) return s;
        return null;
    }

    void UpdateSellInfo()
    {
        var st = FindSlot(_sellSlot);
        if (st == null)
        {
            _sellInfo.Text = "";
            return;
        }
        int tax = Client.Data?.MarketTaxPercent ?? 0;
        long.TryParse(_price.Text.Trim(), out long p);
        long cut = p * tax / 100; // sunucudaki gibi aşağı yuvarlanır (market.go → marketTax)
        _sellInfo.Text = $"{GameDB.ItemName(st.ItemId, st.Plus)} (çantada {st.Count})"
            + (p > 0 ? $" · vergi %{tax}: {Gold(cut)} · satılınca eline geçecek: {Gold(p - cut)}" : "");
    }

    void ListItem()
    {
        var st = FindSlot(_sellSlot);
        if (st == null) return;
        if (!int.TryParse(_count.Text.Trim(), out int count) || count < 1 || count > st.Count)
        {
            GameUI.Instance.Toast($"Adet 1 ile {st.Count} arasında olmalı.");
            return;
        }
        if (!long.TryParse(_price.Text.Trim(), out long price) || price < 1)
        {
            GameUI.Instance.Toast("Geçerli bir fiyat yaz.");
            return;
        }
        int slot = _sellSlot;
        GameUI.Instance.Run(async () =>
        {
            var r = await Client.MarketListAsync(slot, count, price);
            if (r.Result != ResultCode.Ok)
            {
                Fail(r.Result, r.Message);
                return;
            }
            GameUI.Instance.Toast(string.IsNullOrEmpty(r.Message) ? "İlan pazara kondu." : r.Message);
            _sellSlot = -1;
            _sellForm.Visible = false;
            ShowSellList();
        });
    }
}
