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
    bool _hasMore;
    int _arama;        // son aramanın numarası: sekme değişince eskisinin geç gelen sonucu gösterilmez

    // Tür düğmeleri (sunucu türe göre süzer) ve "Bana uygun" (sınıfı ya da stat şartı tutmayanlar gizlenir).
    static readonly (string tur, string ad)[] Turler =
    {
        ("", "Hepsi"), ("silah", "Silah"), ("zirh", "Zırh"), ("kask", "Kask"), ("eldiven", "Eldiven"), ("cizme", "Çizme"), ("yuzuk", "Yüzük"),
        ("kupe", "Küpe"), ("kolye", "Kolye"), ("kemer", "Kemer"), ("iksir", "İksir"), ("parsomen", "Scroll"), ("kutu", "Kutu"), ("sureli", "Binek"), ("kostum", "Kostüm"),
    };
    readonly Button[] _turBtn = new Button[Turler.Length];
    HBoxContainer _turBar;
    Button _uygunBtn;
    string _tur = "";
    bool _uygun;

    // Satış formu
    VBoxContainer _sellForm;
    int _sellSlot = -1;
    string _sellId = ""; int _sellPlus;   // seçilen eşya: çanta dizilince yuvada başka eşya olabilir
    LineEdit _count, _price;
    Label _sellInfo;
    RichTextLabel _sellTotal;

    // Tezgâh görünümü: meydanda bir tezgâha dokununca sadece o satıcının malları.
    string _seller = "";
    HBoxContainer _stallBar;
    Label _stallLabel;
    // İlanlarım: tezgâh tabelası
    HBoxContainer _signBar;
    LineEdit _sign;

    public MarketWindow() : base("Pazar", new Vector2(1500, 900))
    {
        Kisi("tellal");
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
        SmallButton(_stallBar, "Satıcıya Yaz", () =>
        {
            string who = _seller;
            Close();
            GameUI.Instance?.Hud?.Ozel?.Ac(who);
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
        _uygunBtn = SmallButton(_searchBar, "Bana uygun", () => { _uygun = !_uygun; TurRenkleri(); Search(0); });
        SmallButton(_searchBar, "Ara", () => Search(0), UiTheme.AccentDark);
        _turBar = new HBoxContainer();
        _turBar.AddThemeConstantOverride("separation", 6);
        Body.AddChild(_turBar);
        for (int i = 0; i < Turler.Length; i++)
        {
            string tur = Turler[i].tur;
            _turBtn[i] = UiKit.Button(_turBar, Turler[i].ad, () => { _tur = tur; TurRenkleri(); Search(0); }, null, UiTheme.FontSmall - 4, 66);
            _turBtn[i].SizeFlagsHorizontal = SizeFlags.ExpandFill;
        }

        _status = UiKit.Label(Body, "", UiTheme.FontSmall, UiTheme.TextDim);
        _list = Scroll(Body);

        // Satış formu: oyuncu adet ve TANE fiyatını yazar, toplamı oyun hesaplar
        // (sunucuya toplam fiyat gider; alıcı ilanın hepsini alır).
        _sellForm = new VBoxContainer();
        _sellForm.AddThemeConstantOverride("separation", 10);
        Body.AddChild(_sellForm);
        _sellInfo = UiKit.Label(_sellForm, "", UiTheme.FontNormal, UiTheme.Accent);
        _sellInfo.AutowrapMode = TextServer.AutowrapMode.Off;
        _sellInfo.ClipText = true;
        var fr = new HBoxContainer();
        fr.AddThemeConstantOverride("separation", 10);
        _sellForm.AddChild(fr);
        FormLabel(fr, "Adet");
        UiKit.Button(fr, "−", () => StepCount(-1), UiTheme.Button, UiTheme.FontNormal, 72).CustomMinimumSize = new Vector2(72, 72);
        _count = UiKit.Input(fr, "1", 6, false, UiTheme.FontNormal, 72);
        _count.CustomMinimumSize = new Vector2(140, 72);
        _count.Alignment = HorizontalAlignment.Center;
        _count.VirtualKeyboardType = LineEdit.VirtualKeyboardTypeEnum.Number;
        _count.TextChanged += _ => UpdateSellInfo();
        UiKit.Button(fr, "+", () => StepCount(1), UiTheme.Button, UiTheme.FontNormal, 72).CustomMinimumSize = new Vector2(72, 72);
        UiKit.Button(fr, "Hepsi", () => StepCount(int.MaxValue), UiTheme.Button, UiTheme.FontSmall, 72).CustomMinimumSize = new Vector2(120, 72);
        fr.AddChild(new Control { CustomMinimumSize = new Vector2(30, 0) });
        FormLabel(fr, "Tane fiyatı");
        _price = UiKit.Input(fr, "Gold", 12, false, UiTheme.FontNormal, 72);
        _price.CustomMinimumSize = new Vector2(260, 72);
        _price.Alignment = HorizontalAlignment.Right;
        _price.VirtualKeyboardType = LineEdit.VirtualKeyboardTypeEnum.Number;
        _price.TextChanged += _ => UpdateSellInfo();
        _price.TextSubmitted += _ => ListItem();
        FormLabel(fr, "Gold", UiTheme.Accent);
        var br = new HBoxContainer();
        br.AddThemeConstantOverride("separation", 10);
        _sellForm.AddChild(br);
        _sellTotal = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false,
            AutowrapMode = TextServer.AutowrapMode.WordSmart, MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ShrinkCenter };
        _sellTotal.AddThemeFontSizeOverride("normal_font_size", UiTheme.FontSmall);
        br.AddChild(_sellTotal);
        UiKit.Button(br, "İlana Koy", ListItem, UiTheme.AccentDark, UiTheme.FontNormal, 72).CustomMinimumSize = new Vector2(260, 72);
        _sellForm.Visible = false;
    }

    /// İlanlarım sekmesi (tezgâh tabelası burada).
    public void ShowMine() => SetTab(Tab.Mine);

    void TurRenkleri()
    {
        for (int i = 0; i < Turler.Length; i++) UiKit.SetButtonColor(_turBtn[i], Turler[i].tur == _tur ? UiTheme.AccentDark : UiTheme.Button);
        UiKit.SetButtonColor(_uygunBtn, _uygun ? UiTheme.AccentDark : UiTheme.Button);
    }

    /// Bu eşyayı şimdi takabilir / kullanabilir miyim?
    bool BanaUygun(string itemId)
    {
        var it = GameDB.Item(itemId);
        var me = Client.Me;
        var c = Client.World?.Character;
        if (it == null || me == null || c == null) return true;
        if (it.Classes.Count > 0 && !it.Classes.Contains(c.Class)) return false;
        return GameDB.MeetsStatReq(it);
    }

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

    /// Oto-test: satış formunu doldurur / ilana koyar.
    public void DevFillSell(int count, long unit)
    {
        _count.Text = count.ToString();
        _price.Text = unit.ToString();
        UpdateSellInfo();
    }
    public void DevListNow() => ListItem();
    /// Oto-test: tür düğmesine / "Bana uygun"a bas; ekrandaki ilanların eşya kodları.
    public void DevTur(string tur) => _turBtn[Array.FindIndex(Turler, t => t.tur == tur)].EmitSignal(BaseButton.SignalName.Pressed);
    public void DevUygun() => _uygunBtn.EmitSignal(BaseButton.SignalName.Pressed);
    public string DevIlanlar() => string.Join(",", _results.ConvertAll(l => l.ItemId));
    /// Oto-test: bu ilanın Satın Al'ına / çantadaki yuvanın Seç'ine bas.
    public void DevBuy(MarketListing l) => Buy(l);
    public void DevSell(int slot) { SetTab(Tab.Sell); PickForSale(slot); }
    /// Oto-test: Ara sonuçlarındaki başkasının ilk ilanına Satın Al'a bas; ilan yoksa false.
    public bool DevBuyFirst()
    {
        var l = _results.Find(x => !x.Mine);
        if (l == null) return false;
        Buy(l);
        return true;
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
        _turBar.Visible = _searchBar.Visible;
        TurRenkleri();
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
        _tur = "";
        _uygun = false;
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
        int no = ++_arama;
        if (page == 0) _results.Clear();   // öbür sekmenin ilanları burada durmasın
        _status.Text = "Aranıyor...";
        try
        {
            bool ara = _tab == Tab.Search && _seller == "";
            // "Bana uygun" sayfanın çoğunu eleyebilir: liste boş kalmasın diye en çok 5 sayfa peş peşe istenir.
            for (int sayfa = page, yeni = 0; sayfa < page + 5; sayfa++)
            {
                var r = await Client.MarketSearchAsync(new MarketSearchRequest
                {
                    Query = _query.Text.Trim(),
                    MinPlus = _seller != "" ? 0 : int.TryParse(_minPlus.Text.Trim().TrimStart('+'), out int mp) ? mp : 0,
                    Type = ara ? _tur : "",
                    OnlyMine = _tab == Tab.Mine,
                    SellerName = _tab == Tab.Search ? _seller : "",
                    Page = sayfa,
                });
                if (no != _arama || !IsInstanceValid(this)) return;   // bu arada yeni arama başladı
                if (r.Result != ResultCode.Ok)
                {
                    _status.Text = GameTexts.Error(r.Result);
                    return;
                }
                foreach (var l in r.Listings)
                    if (!ara || !_uygun || BanaUygun(l.ItemId)) { _results.Add(l); yeni++; }
                _page = sayfa;
                _hasMore = r.HasMore;
                if (!_hasMore || !ara || !_uygun || yeni >= 10) break;
            }
            ShowResults();
        }
        catch (Exception e)
        {
            if (no == _arama && IsInstanceValid(this)) _status.Text = GameTexts.Describe(e);
        }
    }

    void ShowResults()
    {
        if (_tab == Tab.Sell) return;
        ClearChildren(_list);
        int max = Client.Data?.MarketMaxListings ?? 0;
        string where = Client.Data?.City?.BazaarName ?? "pazar meydanı";
        if (_results.Count == 0)
        {
            var (baslik, yazi) =
                _tab == Tab.Mine ? ("Hiç ilanın yok", $"Sat sayfasından bir eşya koyunca tezgâhın {where} içinde kurulur.") :
                _seller != "" ? ("Bu tezgâhta mal kalmamış", "") :
                _query.Text.Trim() == "" && _minPlus.Text.Trim() == "" && _tur == "" && !_uygun
                    ? ("Şu an satılık eşya yok", "İlk tezgâhı sen aç: Sat sayfasından bir eşya koy, oyundan çıksan da satılır.")
                    : ("Bu aramaya uyan eşya yok", "Hepsi'ne bas, adı kısalt ya da \"Bana uygun\"u kapat.");
            UiKit.BosDurum(_list, "pazar", baslik, yazi);
        }
        _status.Text = _results.Count == 0 ? ""
            : _tab == Tab.Mine ? $"{_results.Count} ilanın var (en fazla {max}). Tezgâhın {where} içinde, oyundan çıksan da açık."
            : _seller != "" ? $"{_results.Count} mal" : $"{_results.Count} ilan";
        foreach (var l in _results)
        {
            var left = TimeSpan.FromMilliseconds(Math.Max(0, l.ExpiresAtMs - SunucuSaati.SimdiMs));
            string extra = (l.Count > 1 ? $"Tanesi {Gold(l.Price / l.Count)} (hepsi {Gold(l.Price)})" : Gold(l.Price)) +
                           $" · {UiKit.EscapeBb(l.SellerName)} · {(int)left.TotalHours} sa kaldı" +
                           (!l.Mine && Kat(l) >= PahaliKat ? $" · [color=#ff6b6b]normalin {Kat(l):0.#} katı[/color]" : "");
            var row = Row(_list, l.ItemId, l.Count, extra, l.Plus,
                iyi: !l.Mine && OneriKarti.Fayda(GameDB.Item(l.ItemId), l.Plus, Client.Inventory, out _) > 0);
            var id = l.Id;
            var item = l.ItemId;
            int lplus = l.Plus;
            long lprice = l.Price;
            bool mine = l.Mine;
            int lcount = l.Count;
            var listing = l;
            SmallButton(row, "Bilgi", () => GameUI.Instance?.Hud?.Popup?.Show(item, lcount,
                mine ? new (string, Action)[0] : new (string, Action)[] { ("Satın Al", () => Buy(listing)) }, lplus,
                (lcount > 1 ? $"[color=#e0a838]Tanesi: {Gold(lprice / lcount)} · {lcount} adet, hepsi: {Gold(lprice)}[/color]" : $"[color=#e0a838]İlan fiyatı: {Gold(lprice)}[/color]")));
            if (l.Mine) SmallButton(row, "İptal", () => Cancel(id), UiTheme.Danger);
            else SmallButton(row, "Satın Al", () => Buy(listing), UiTheme.AccentDark);
        }
        if (_hasMore) UiKit.Button(_list, "Daha fazla", () => Search(_page + 1), null, UiTheme.FontSmall, 70);
    }

    /// Kısmi alım: fiyatı adede tam bölünen çok adetli ilanda adet sorulur (1..ilandaki), kalan ilanda kalır.
    /// Bölünmeyen eski ilan ve tek eşya toptan alınır.
    void Buy(MarketListing l)
    {
        long gold = Client.Me?.Gold ?? 0;
        if (l.Count > 1 && l.Price % l.Count == 0)
        {
            long unit = l.Price / l.Count;
            var id = l.Id;
            GameUI.Instance?.Hud?.Popup?.ShowCount(l.ItemId, unit, gold, "Gold", l.Count, n => Onayla(l, unit * n, () => BuyCount(id, n, unit * n)),
                $"[color=#a0a4ad]Bu ilanda {l.Count} tane var · satıcı {UiKit.EscapeBb(l.SellerName)}[/color]", l.Plus);
            return;
        }
        Onayla(l, l.Price, () => BuyCount(l.Id, 0, l.Price));
    }

    /// Tane fiyatı son satışların kaç katı (bilinmiyorsa 0).
    static double Kat(MarketListing l) => l.TypicalPrice > 0 ? (double)l.Price / l.Count / l.TypicalPrice : 0;
    const double PahaliKat = 2;

    /// Yanlış dokunuşla büyük harcama olmasın: normalinden pahalı ilanda ya da elindeki Gold'un dörtte birini aşan alışta sorar.
    void Onayla(MarketListing l, long tutar, Action al)
    {
        double kat = Kat(l);
        long gold = Client.Me?.Gold ?? 0;
        bool pahali = kat >= PahaliKat;
        if (gold < tutar || (!pahali && tutar * 4 < gold)) { al(); return; }
        string yazi = $"{GameDB.ItemName(l.ItemId, l.Plus)} için {Gold(tutar)} ödeyeceksin.";
        if (pahali) yazi += $"\n\nDikkat: bu eşyanın tanesi genelde {Gold(l.TypicalPrice)} civarı. Bu ilan {kat:0.#} katı.";
        GameUI.Instance.ShowConfirm(pahali ? "Fiyat normalden yüksek" : "Satın al", yazi, "Satın Al", al, tehlikeli: pahali);
    }

    /// n = 0: hepsi.
    void BuyCount(long id, int n, long price)
    {
        if ((Client.Me?.Gold ?? 0) < price)
        {
            GameUI.Instance.Toast("Yeterli Gold yok.");
            return;
        }
        GameUI.Instance.Run(async () =>
        {
            var r = await Client.MarketBuyAsync(id, n);
            if (r.Result != ResultCode.Ok)
            {
                Fail(r.Result, r.Message);
                return;
            }
            GameUI.Instance.Toast(string.IsNullOrEmpty(r.Message) ? "Satın aldın." : r.Message);
            var l = _results.Find(x => x.Id == id);
            if (l != null && n > 0 && n < l.Count)
            {
                l.Price -= l.Price / l.Count * n;
                l.Count -= n;
            }
            else _results.RemoveAll(x => x.Id == id);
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
            if (r.Result is ResultCode.Ok or ResultCode.ErrNotFound) _results.RemoveAll(x => x.Id == id);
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
            if (st.Locked || st.ExpiresMs > 0 || GameDB.Item(st.ItemId)?.Bound == true) continue;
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
        _sellId = st.ItemId;
        _sellPlus = st.Plus;
        _count.Text = st.Count.ToString();
        _price.Text = "";
        _sellForm.Visible = true;
        _fiyat = null;
        ShowSellList();
        UpdateSellInfo();
        FiyatSor(st.ItemId, st.Plus);
    }

    MarketPriceInfo _fiyat;   // seçili eşyanın bugünkü fiyatları (gelene kadar null)

    async void FiyatSor(string id, int plus)
    {
        try
        {
            var f = await Client.MarketPriceAsync(id, plus);
            if (!IsInstanceValid(this) || _sellId != id || _sellPlus != plus) return;
            _fiyat = f;
            UpdateSellInfo();
        }
        catch (Exception e) { GD.PushWarning("[Pazar] fiyat sorulamadı: " + e.Message); }
    }

    ItemStack FindSlot(int slot)
    {
        var inv = Client.Inventory;
        if (inv == null) return null;
        foreach (var s in inv.Items) if (s.Slot == slot) return s;
        return null;
    }

    static Label FormLabel(Node parent, string text, Color? color = null)
    {
        var l = UiKit.Label(parent, text, UiTheme.FontSmall, color ?? UiTheme.TextDim);
        l.AutowrapMode = TextServer.AutowrapMode.Off; // dar kutuda harf harf alt alta dizilmesin
        l.VerticalAlignment = VerticalAlignment.Center;
        l.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        return l;
    }

    /// Satış formunda seçili eşya; yuvasında artık başka bir eşya varsa seçim düşer (yanlış eşya ilana konmasın).
    ItemStack Secili()
    {
        var st = FindSlot(_sellSlot);
        if (st != null && st.ItemId == _sellId && st.Plus == _sellPlus) return st;
        _sellSlot = -1;
        _sellForm.Visible = false;
        return null;
    }

    void StepCount(int d)
    {
        var st = Secili();
        if (st == null) return;
        int.TryParse(_count.Text.Trim(), out int n);
        n = d == int.MaxValue ? st.Count : Math.Clamp(n + d, 1, st.Count);
        _count.Text = n.ToString();
        UpdateSellInfo();
    }

    const long MaxPrice = 1_000_000_000_000; // sunucudaki üst sınır (market.go → marketList)

    /// Adet × tane fiyatı; geçersizse 0.
    static long TotalOf(int count, long unit) =>
        count < 1 || unit < 1 || unit > MaxPrice / count ? 0 : unit * count;

    void UpdateSellInfo()
    {
        var st = Secili();
        if (st == null)
        {
            _sellInfo.Text = "";
            _sellTotal.Text = "";
            return;
        }
        _sellInfo.Text = $"{GameDB.ItemName(st.ItemId, st.Plus)}  ·  çantada {st.Count}";
        if (_fiyat != null)
            _sellInfo.Text += (_fiyat.Typical > 0 ? $"  ·  genelde ~{Gold(_fiyat.Typical)}" : "") +
                              (_fiyat.Lowest > 0 ? $"  ·  en ucuz ilan {Gold(_fiyat.Lowest)}" : "  ·  başka ilan yok");
        int tax = Client.Data?.MarketTaxPercent ?? 0;
        int.TryParse(_count.Text.Trim(), out int n);
        long.TryParse(_price.Text.Trim(), out long unit);
        long p = TotalOf(n, unit);
        if (n < 1 || n > st.Count)
            _sellTotal.Text = $"[color=#ff6b6b]Adet 1 ile {st.Count} arasında olmalı.[/color]";
        else if (p <= 0)
            _sellTotal.Text = "[color=#a0a4ad]Bir tanesini kaça satacağını yaz; toplamı oyun hesaplar.[/color]";
        else
        {
            long cut = p * tax / 100; // sunucudaki gibi aşağı yuvarlanır (market.go → marketTax)
            _sellTotal.Text = $"Toplam: [color=#e0a838]{Gold(p)}[/color]  ·  vergi %{tax}: {Gold(cut)}  ·  eline geçecek: [color=#7ddc7d]{Gold(p - cut)}[/color]";
        }
    }

    void ListItem()
    {
        var st = Secili();
        if (st == null)
        {
            ShowSellList();
            GameUI.Instance.Toast("Çantan değişti; satacağın eşyayı yeniden seç.");
            return;
        }
        if (!int.TryParse(_count.Text.Trim(), out int count) || count < 1 || count > st.Count)
        {
            GameUI.Instance.Toast($"Adet 1 ile {st.Count} arasında olmalı.");
            return;
        }
        if (!long.TryParse(_price.Text.Trim(), out long unit) || unit < 1)
        {
            GameUI.Instance.Toast("Bir tanesinin fiyatını yaz.");
            return;
        }
        long price = TotalOf(count, unit);
        if (price <= 0)
        {
            GameUI.Instance.Toast("Fiyat çok yüksek.");
            return;
        }
        int slot = _sellSlot;
        long normal = _fiyat?.Typical > 0 ? _fiyat.Typical : _fiyat?.Lowest ?? 0;
        if (normal > 0 && unit * 3 <= normal)
            GameUI.Instance.ShowConfirm("Fiyat düşük", $"Tanesini {Gold(unit)} yazdın. Bugünkü fiyatı yaklaşık {Gold(normal)}. Yine de konsun mu?",
                "İlana Koy", () => IlanaKoy(slot, count, price), tehlikeli: true);
        else IlanaKoy(slot, count, price);
    }

    void IlanaKoy(int slot, int count, long price)
    {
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
