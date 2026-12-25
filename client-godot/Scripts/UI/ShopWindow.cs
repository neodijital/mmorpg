using System;
using System.Collections.Generic;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

/// Tüccar: üstte Satın Al / Sat, altında türlere göre sekmeler ve ikonlu eşya kartları.
/// Bir karta dokununca eşyanın bilgi kartı açılır (özellikler, takılı olanla karşılaştırma, fiyat) ve oradan alınır/satılır.
/// Bölgelerdeki tüccarlar sadece kendi türlerini (ör. iksir) satar; hangilerini sattığı sunucudan gelir (MapShop).
public partial class ShopWindow : GameWindow
{
    GridContainer _grid;
    HBoxContainer _cats;
    Label _gold, _hint;
    bool _sellMode, _geriAl;   // _geriAl: satılanları geri alma sayfası
    string _cat = "iksir";
    Button _tabBuy, _tabSell, _tabBack;
    MapShop _shop;
    object _cizilen;   // kartların kurulduğu durum (Refresh)

    // Sekmeler: ad ve içerdiği eşya türleri.
    static readonly (string key, string name, string[] types)[] Categories =
    {
        ("iksir", "İksir", new[] { "iksir" }),
        ("silah", "Silah", new[] { "silah" }),
        ("zirh", "Zırh", new[] { "zirh", "kask", "eldiven", "cizme", "kemer" }),
        ("taki", "Takı", new[] { "yuzuk", "kupe", "kolye" }),
        ("diger", "Diğer", new[] { "parsomen", "diger" }),
    };

    public ShopWindow() : base("Tüccar", new Vector2(1500, 900))
    {
        var top = new HBoxContainer();
        top.AddThemeConstantOverride("separation", 12);
        Body.AddChild(top);
        _tabBuy = UiKit.Button(top, "Satın Al", () => { _sellMode = _geriAl = false; Refresh(); }, null, UiTheme.FontNormal, 76);
        _tabSell = UiKit.Button(top, "Sat", () => { _sellMode = true; _geriAl = false; Refresh(); }, null, UiTheme.FontNormal, 76);
        _tabBack = UiKit.Button(top, "Geri Al", () => { _sellMode = false; _geriAl = true; Refresh(); }, null, UiTheme.FontNormal, 76);
        _tabBack.CustomMinimumSize = new Vector2(260, 76);
        _tabBuy.CustomMinimumSize = _tabSell.CustomMinimumSize = new Vector2(260, 76);
        top.AddChild(new Control { SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        _gold = UiKit.Label(top, "", UiTheme.FontNormal, UiTheme.Accent);
        _gold.AutowrapMode = TextServer.AutowrapMode.Off;
        _gold.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        _cats = new HBoxContainer();
        _cats.AddThemeConstantOverride("separation", 10);
        Body.AddChild(_cats);
        _hint = UiKit.Label(Body, "", UiTheme.FontSmall, UiTheme.TextDim);
        var sc = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        Body.AddChild(sc);
        _grid = new GridContainer { Columns = 6, SizeFlagsHorizontal = SizeFlags.ExpandFill };
        _grid.AddThemeConstantOverride("h_separation", 14);
        _grid.AddThemeConstantOverride("v_separation", 14);
        sc.AddChild(_grid);
    }

    /// Öneri kartından gelindi: dükkân açılınca bu eşyanın sekmesi ve bilgisi açılır (bir kez).
    public static string Onerilen;
    /// "Çantan doldu" önerisinden gelindi: dükkân Sat sayfasında açılır (bir kez).
    public static bool SatisAc;
    public bool SatisAcik => _sellMode;

    ItemPopup Popup => GameUI.Instance?.Hud?.Popup;

    // Geliştirici aracı (DevAutomation) için: sekme seç, n. karta dokun.
    public void DevSelect(bool sell, string cat, bool geriAl = false) { _sellMode = sell; _geriAl = geriAl; if (cat != null) _cat = cat; Refresh(); }
    public void DevTap(int n)
    {
        int i = 0;
        foreach (var c in _grid.GetChildren())
            if (c is VBoxContainer v && v.GetChild(0) is ItemSlot sl && !v.IsQueuedForDeletion() && i++ == n) { sl.EmitSignal(BaseButton.SignalName.Pressed); return; }
    }

    public override void Refresh()
    {
        if (!Visible) return;
        var npc = PlayerCombat.Instance?.NearestNpc("tuccar");
        if (npc == null && PlayerCombat.Instance != null)
        {
            Close();
            return;
        }
        if (npc != null) _shop = GameDB.ShopAt(npc.GlobalPosition.X, npc.GlobalPosition.Z);
        _gold.Text = Gold(Client.Me?.Gold ?? 0);
        // HUD bu pencereyi yarım saniyede bir yeniler (uzaklaşınca kapansın). Kartlar aynıysa yeniden kurulmaz:
        // önceden parmağın altındaki kart silinip yenisi geliyor, dokunuşların bir kısmı boşa gidiyordu.
        var me = Client.Me;
        var icerik = (_sellMode, _geriAl, Client.Sold, _cat, _shop, Client.Inventory, GameDB.ShopItems, me?.Level, me?.Str, me?.Dex, me?.Int, me?.Vit);
        if (icerik.Equals(_cizilen) && !SatisAc && Onerilen == null) return;
        TitleLabel.Text = _shop != null && !string.IsNullOrEmpty(_shop.Name) ? _shop.Name + " · Dükkân" : "Tüccar";
        if (SatisAc) { _sellMode = true; _geriAl = false; }
        SatisAc = false;
        ItemDef onerilen = null;
        if (Onerilen != null)
        {
            onerilen = Wares().Find(it => it.Id == Onerilen);
            Onerilen = null;
            if (onerilen != null)
            {
                _sellMode = _geriAl = false;
                _cat = Array.Find(Categories, c => Array.IndexOf(c.types, onerilen.Type) >= 0).key ?? _cat;
            }
        }
        UiKit.SetButtonColor(_tabBuy, _sellMode || _geriAl ? UiTheme.Button : UiTheme.AccentDark);
        UiKit.SetButtonColor(_tabBack, _geriAl ? UiTheme.AccentDark : UiTheme.Button);
        UiKit.SetButtonColor(_tabSell, _sellMode ? UiTheme.AccentDark : UiTheme.Button);
        ClearChildren(_grid);
        ClearChildren(_cats);
        if (_geriAl) ShowBack();
        else if (_sellMode) ShowSell();
        else ShowBuy();
        _cizilen = (_sellMode, _geriAl, Client.Sold, _cat, _shop, Client.Inventory, GameDB.ShopItems, me?.Level, me?.Str, me?.Dex, me?.Int, me?.Vit);
        if (onerilen != null) BuyInfo(onerilen);
    }

    /// Bu tüccarın sattığı ve oyuncunun sınıfına uyan eşyalar.
    List<ItemDef> Wares()
    {
        var list = new List<ItemDef>();
        var myClass = Client.World?.Character?.Class ?? CharacterClass.ClassNone;
        foreach (var id in GameDB.ShopItems)
        {
            var it = GameDB.Item(id);
            if (!GameDB.ShopSells(_shop, it)) continue;
            // Başka sınıfın silah ve zırhı listeyi kalabalıklaştırmasın.
            if (myClass != CharacterClass.ClassNone && it.Classes.Count > 0 && !it.Classes.Contains(myClass)) continue;
            list.Add(it);
        }
        return list;
    }

    void ShowBuy()
    {
        var wares = Wares();
        var present = new List<(string key, string name, string[] types)>();
        foreach (var c in Categories)
            if (wares.Exists(it => Array.IndexOf(c.types, it.Type) >= 0)) present.Add(c);
        if (present.Count > 0 && !present.Exists(c => c.key == _cat)) _cat = present[0].key;
        if (present.Count > 1)
            foreach (var c in present)
            {
                var key = c.key;
                var b = UiKit.Button(_cats, c.name, () => { _cat = key; Refresh(); }, key == _cat ? UiTheme.AccentDark : UiTheme.Button, UiTheme.FontSmall, 66);
                b.CustomMinimumSize = new Vector2(190, 66);
            }
        _cats.Visible = present.Count > 1;
        bool potionsOnly = _shop != null && _shop.Types_.Count == 1 && _shop.Types_[0] == "iksir";
        _hint.Text = potionsOnly
            ? "Burada sadece iksir satılır (silah ve zırh şehirdeki Tüccar'da). Bir iksire dokun: ne doldurduğunu gör, satın al."
            : "Bir eşyaya dokun: özelliklerini gör, takılı olanla karşılaştır, satın al.";
        var types = Array.Find(Categories, c => c.key == _cat).types;
        int myLevel = Client.Me?.Level ?? 0;
        foreach (var it in wares)
        {
            if (present.Count > 1 && Array.IndexOf(types, it.Type) < 0) continue;
            // Silahta seviye değil stat şartı (karakterin kendi statı) bakılır.
            bool weapon = !string.IsNullOrEmpty(it.ReqStat);
            bool tooLow = weapon ? !GameDB.MeetsStatReq(it) : myLevel > 0 && it.Level > myLevel;
            string need = weapon ? $"{it.ReqValue} {GameDB.StatName(it.ReqStat)}" : $"Sv {it.Level}";
            var item = it;
            bool iyi = !tooLow && OneriKarti.Fayda(it, 0, Client.Inventory, out _) > 0;
            Card(it.Id, 1, 0, Gold(it.Price) + (iyi ? "\n[color=#7ee07e]Seninkinden iyi[/color]" : ""), tooLow ? $"{Gold(it.Price)} · {need}" : null, () => BuyInfo(item), iyi);
        }
    }

    void BuyInfo(ItemDef it)
    {
        long gold = Client.Me?.Gold ?? 0;
        var id = it.Id;
        // Yığılan eşya (iksir, parşömen, tılsım...): adet sorulur.
        if (it.MaxStack > 1)
        {
            Popup?.ShowCount(id, it.Price, gold, "Gold", 1000, n => Client.ShopBuy(id, n));
            return;
        }
        var acts = new List<(string, Action)> { ("Al", () => Client.ShopBuy(id, 1)) };
        string price = $"[color=#e0a838]Fiyat: {Gold(it.Price)}[/color]" +
                       (gold < it.Price ? "  [color=#ff6b6b]Gold'un yetmiyor[/color]" : "");
        Popup?.Show(it.Id, 1, acts, 0, price);
    }

    /// "Gereksizleri Sat": işe yaramayan sıradan silah ve zırhları tek onayla satar (telefonda tek tek dokunmak yorucu).
    void TopluSat(InventoryState inv)
    {
        var satilacak = new List<ItemStack>();
        if (inv != null)
            foreach (var st in inv.Items)
                if (OneriKarti.Gereksiz(st, inv)) satilacak.Add(st.Clone());
        if (satilacak.Count == 0) return;
        long toplam = 0;
        var sayi = new Dictionary<string, int>();
        foreach (var st in satilacak)
        {
            toplam += GameDB.SellPrice(GameDB.Item(st.ItemId), 0) * st.Count;
            string ad = GameDB.Item(st.ItemId).Name;
            sayi[ad] = sayi.GetValueOrDefault(ad) + st.Count;
        }
        var adlar = new List<string>();
        foreach (var (ad, k) in sayi) adlar.Add(k > 1 ? $"{ad} x{k}" : ad);
        string liste = adlar.Count <= 10 ? string.Join(", ", adlar) : string.Join(", ", adlar.GetRange(0, 9)) + $" ve {adlar.Count - 9} çeşit daha";
        _cats.Visible = true;
        var b = UiKit.Button(_cats, $"Gereksizleri Sat ({satilacak.Count} eşya, {Gold(toplam)})", () =>
            GameUI.Instance?.ShowConfirm("Gereksizleri Sat",
                $"{liste}\n\nToplam {Gold(toplam)}. Sana yaramayan sıradan silah ve zırhlar satılır; takı, nadir ve yükseltilmiş eşyalara dokunulmaz.",
                "Sat", () => Sat(satilacak)), UiTheme.AccentDark, UiTheme.FontSmall, 66);
        b.CustomMinimumSize = new Vector2(620, 66);
    }

    void Sat(List<ItemStack> liste)
    {
        // Onay beklerken çanta değişmiş olabilir: yuvada hâlâ aynı eşya duruyorsa sat.
        var inv = Client.Inventory;
        if (inv == null) return;
        foreach (var st in liste)
            foreach (var s in inv.Items)
                if (s.Slot == st.Slot && s.ItemId == st.ItemId && s.Plus == st.Plus && s.Count == st.Count) Client.ShopSell(s.Slot, s.Count);
    }

    void ShowSell()
    {
        _cats.Visible = false;
        var inv = Client.Inventory;
        int n = 0, kilitli = 0;
        if (inv != null)
            foreach (var st in inv.Items)
            {
                var it = GameDB.Item(st.ItemId);
                if (it == null || it.SellPrice <= 0) continue;
                if (st.Locked) { kilitli++; continue; }
                int slot = st.Slot, cnt = st.Count, plus = st.Plus;
                var iid = st.ItemId;
                long price = GameDB.SellPrice(it, plus);
                Card(st.ItemId, st.Count, st.Plus, $"Tanesi {Gold(price)}", null, () =>
                {
                    var acts = new List<(string, Action)> { ("1 Sat", () => Client.ShopSell(slot, 1)) };
                    if (cnt > 1) acts.Add(($"Hepsini Sat ({cnt})", () => Client.ShopSell(slot, cnt)));
                    Popup?.Show(iid, cnt, acts, plus,
                        $"[color=#e0a838]Tüccar tanesine {Gold(price)} verir" + (cnt > 1 ? $" (hepsi: {Gold(price * cnt)})" : "") + "[/color]");
                });
                n++;
            }
        TopluSat(inv);
        _hint.Text = n == 0 ? "Tüccara satılabilecek eşyan yok." : "Satmak istediğin eşyaya dokun. Yanlış sattığını \"Geri Al\"dan aynı fiyata alırsın.";
        if (kilitli > 0) _hint.Text += $" {kilitli} kilitli eşyan gösterilmiyor.";
    }

    /// Bu oturumda satılanlar satıldığı fiyata, silinenler satış fiyatının 10 katına geri alınır (fiyatı sunucu yazar).
    void ShowBack()
    {
        _cats.Visible = false;
        int n = Client.Sold?.Items.Count ?? 0;
        _hint.Text = n == 0 ? "Bu oturumda eşya satmadın ve silmedin. Yanlışlıkla sattığın ya da sildiğin eşya burada görünür."
            : "Sattığını aynı fiyata, sildiğini daha pahalıya geri alırsın. Oyundan çıkınca liste silinir.";
        for (int i = 0; i < n; i++)
        {
            var x = Client.Sold.Items[i];
            long id = x.Id;
            string fiyat = $"[color=#e0a838]Geri alma fiyatı: {Gold(x.Price)}[/color]" +
                           ((Client.Me?.Gold ?? 0) < x.Price ? "  [color=#ff6b6b]Gold'un yetmiyor[/color]" : "");
            Card(x.Item.ItemId, x.Item.Count, x.Item.Plus, (x.Deleted ? "[color=#ff9a6b]Silindi[/color]  " : "") + Gold(x.Price), null, () =>
                Popup?.Show(x.Item.ItemId, x.Item.Count, new (string, Action)[] { ("Geri Al", () => Client.ShopBuyback(id)) }, x.Item.Plus, fiyat, wear: x.Item.Wear));
        }
    }

    /// İkonlu kart: kare, altında ad ve fiyat. warn varsa (ör. seviye yetmiyor) kart soluk ve uyarı kırmızı.
    void Card(string itemId, int count, int plus, string price, string warn, Action onTap, bool iyi = false)
    {
        var v = new VBoxContainer { CustomMinimumSize = new Vector2(214, 0) };
        v.AddThemeConstantOverride("separation", 2);
        _grid.AddChild(v);
        var slot = new ItemSlot(150) { SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
        slot.Set(itemId, count, plus);
        slot.DahaIyi = iyi;
        slot.Pressed += onTap;
        v.AddChild(slot);
        var name = new RichTextLabel
        {
            BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = MouseFilterEnum.Ignore,
            AutowrapMode = TextServer.AutowrapMode.WordSmart, CustomMinimumSize = new Vector2(214, 0),
        };
        name.AddThemeFontSizeOverride("normal_font_size", UiTheme.FontSmall - 4);
        name.Text = $"[center]{GameDB.ColoredName(itemId, plus)}\n" +
                    (warn != null ? $"[color=#ff6b6b]{warn}[/color]" : $"[color=#e0a838]{price}[/color]") + "[/center]";
        v.AddChild(name);
        if (warn != null) slot.Modulate = new Color(1, 1, 1, 0.55f);
    }
}
