// Oyun içi pencereler: Çanta (envanter + takılı eşyalar), Karakter (statlar), Tüccar (NPC dükkânı),
// Sandık (düşen ganimet) ve Pazar (oyuncular arası alım satım).
// Bütün işlemler sunucuya istek olarak gider; sonuç gelince (envanter/durum güncellemesi) pencere yenilenir.

using System;
using System.Collections.Generic;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

/// Ortada açılan, başlıklı ve kapatma butonlu pencere tabanı.
public abstract partial class GameWindow : PanelContainer
{
    protected VBoxContainer Body;
    protected Label TitleLabel;
    protected GameClient Client => NetworkManager.Instance.Client;
    public event Action Closed;

    protected GameWindow(string title, Vector2 size)
    {
        CustomMinimumSize = size;
        AddThemeStyleboxOverride("panel", UiTheme.Box(UiTheme.Panel, 24));
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 14);
        AddChild(v);
        var head = new HBoxContainer();
        v.AddChild(head);
        TitleLabel = UiKit.Label(head, title, UiTheme.FontLarge, UiTheme.Accent);
        TitleLabel.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var close = UiKit.Button(head, "Kapat", Close, UiTheme.Danger, UiTheme.FontSmall, 70);
        close.CustomMinimumSize = new Vector2(150, 70);
        Body = new VBoxContainer();
        Body.AddThemeConstantOverride("separation", 12);
        Body.SizeFlagsVertical = SizeFlags.ExpandFill;
        v.AddChild(Body);
        Visible = false;
    }

    public void Open()
    {
        Visible = true;
        MoveToFront();
        Refresh();
    }

    public void Close()
    {
        if (!Visible) return;
        Visible = false;
        Closed?.Invoke();
    }

    public abstract void Refresh();

    /// Kaydırılabilir liste alanı.
    protected VBoxContainer Scroll(Control parent, float minHeight = 0)
    {
        var sc = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0, minHeight),
        };
        parent.AddChild(sc);
        var list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 8);
        sc.AddChild(list);
        return list;
    }

    protected static void ClearChildren(Node n)
    {
        foreach (var c in n.GetChildren()) c.QueueFree();
    }

    /// Bir satır: solda renkli eşya adı ve açıklama, sağda butonlar.
    protected HBoxContainer Row(Control list, string itemId, int count, string extra)
    {
        var row = new HBoxContainer();
        list.AddChild(row);
        var it = GameDB.Item(itemId);
        var name = new RichTextLabel
        {
            BbcodeEnabled = true, FitContent = true, ScrollActive = false,
            SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore,
            AutowrapMode = TextServer.AutowrapMode.Off,
        };
        name.AddThemeFontSizeOverride("normal_font_size", UiTheme.FontSmall + 2);
        name.Text = $"[color=#{UiKit.Hex(GameDB.ItemColor(it))}]{UiKit.EscapeBb(GameDB.ItemName(itemId))}[/color]" +
                    (count > 1 ? $" x{count}" : "") + (extra != "" ? $"\n[color=#a0a4ad]{extra}[/color]" : "");
        row.AddChild(name);
        return row;
    }

    protected static Button SmallButton(Node parent, string text, Action onClick, Color? color = null)
    {
        var b = UiKit.Button(parent, text, onClick, color, UiTheme.FontSmall, 70);
        b.CustomMinimumSize = new Vector2(150, 70);
        return b;
    }

    protected static string Gold(long g) => g.ToString("N0", new System.Globalization.CultureInfo("tr-TR")) + " Gold";

    protected void Fail(ResultCode code, string message)
    {
        GameUI.Instance?.Toast(string.IsNullOrEmpty(message) ? GameTexts.Error(code) : message);
    }
}

/// Envanterde/takılı bir yuvayı gösteren kare buton.
public partial class ItemSlot : Button
{
    public string ItemId;
    public int Count;
    public string EmptyText = "";

    public ItemSlot(float size)
    {
        CustomMinimumSize = new Vector2(size, size);
        FocusMode = FocusModeEnum.None;
        ClipText = true;
    }

    public ItemSlot() : this(120) { }

    public void Set(string itemId, int count)
    {
        ItemId = itemId;
        Count = count;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var r = new Rect2(Vector2.Zero, Size);
        var font = GetThemeDefaultFont();
        if (string.IsNullOrEmpty(ItemId))
        {
            if (EmptyText != "")
            {
                int fs0 = (int)(Size.Y * 0.18f);
                float w0 = font.GetStringSize(EmptyText, HorizontalAlignment.Left, -1, fs0).X;
                DrawString(font, new Vector2((Size.X - w0) / 2, Size.Y / 2 + fs0 * 0.35f), EmptyText,
                    HorizontalAlignment.Left, -1, fs0, new Color(1, 1, 1, 0.3f));
            }
            return;
        }
        var it = GameDB.Item(ItemId);
        var col = GameDB.ItemColor(it);
        var inner = r.Grow(-8);
        DrawRect(inner, col.Darkened(0.55f));
        DrawRect(inner, col, false, it != null && it.Rare ? 5 : 3);
        // Ad (en fazla iki satır) ortada, adet sağ altta.
        int fs = (int)(Size.Y * 0.15f);
        var lines = WrapName(font, GameDB.ItemName(ItemId), fs, Size.X - 22);
        float y = Size.Y * 0.47f - (lines.Count - 1) * fs * 0.55f;
        foreach (var line in lines)
        {
            float w = font.GetStringSize(line, HorizontalAlignment.Left, -1, fs).X;
            DrawString(font, new Vector2((Size.X - w) / 2, y), line, HorizontalAlignment.Left, -1, fs, Colors.White);
            y += fs * 1.1f;
        }
        if (Count > 1)
        {
            string c = Count.ToString();
            int fc = (int)(Size.Y * 0.2f);
            float cw = font.GetStringSize(c, HorizontalAlignment.Left, -1, fc).X;
            DrawString(font, new Vector2(Size.X - cw - 12, Size.Y - 14), c, HorizontalAlignment.Left, -1, fc, new Color(1f, 0.92f, 0.6f));
        }
    }
    static List<string> WrapName(Font font, string name, int fs, float maxW)
    {
        var lines = new List<string>();
        string cur = "";
        foreach (var word in name.Split(' '))
        {
            string tryLine = cur == "" ? word : cur + " " + word;
            if (cur != "" && font.GetStringSize(tryLine, HorizontalAlignment.Left, -1, fs).X > maxW)
            {
                lines.Add(cur);
                cur = word;
            }
            else cur = tryLine;
        }
        if (cur != "") lines.Add(cur);
        if (lines.Count > 2) lines = new List<string> { lines[0], lines[1] + "…" };
        for (int i = 0; i < lines.Count; i++)
            while (lines[i].Length > 3 && font.GetStringSize(lines[i], HorizontalAlignment.Left, -1, fs).X > maxW)
                lines[i] = lines[i].Substring(0, lines[i].Length - 2) + "…";
        return lines;
    }
}

/// Bir eşyaya dokununca açılan detay kutusu ve işlem butonları.
public partial class ItemPopup : PanelContainer
{
    RichTextLabel _text;
    HBoxContainer _buttons;

    public ItemPopup()
    {
        CustomMinimumSize = new Vector2(760, 0);
        AddThemeStyleboxOverride("panel", UiTheme.Box(UiTheme.PanelLight, 24));
        var v = new VBoxContainer();
        AddChild(v);
        _text = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = MouseFilterEnum.Ignore };
        _text.AddThemeFontSizeOverride("normal_font_size", UiTheme.FontSmall);
        _text.AddThemeFontSizeOverride("bold_font_size", UiTheme.FontNormal);
        v.AddChild(_text);
        _buttons = new HBoxContainer();
        _buttons.AddThemeConstantOverride("separation", 10);
        v.AddChild(_buttons);
        Visible = false;
    }

    public void Show(string itemId, int count, IEnumerable<(string, Action)> actions)
    {
        var it = GameDB.Item(itemId);
        _text.Text = $"[b][color=#{UiKit.Hex(GameDB.ItemColor(it))}]{UiKit.EscapeBb(GameDB.ItemName(itemId))}[/color][/b]" +
                     (count > 1 ? $"  x{count}" : "") + "\n" + GameDB.Describe(it) +
                     (it != null && it.SellPrice > 0 ? $"\n[color=#a0a4ad]Tüccara satış: {it.SellPrice} Gold[/color]" : "");
        foreach (var c in _buttons.GetChildren()) c.QueueFree();
        foreach (var (label, act) in actions)
        {
            var a = act;
            var b = UiKit.Button(_buttons, label, () => { Visible = false; a(); }, null, UiTheme.FontSmall, 76);
            b.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        }
        var close = UiKit.Button(_buttons, "Vazgeç", () => Visible = false, UiTheme.Danger, UiTheme.FontSmall, 76);
        close.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        Visible = true;
        MoveToFront();
        ResetSize();
    }
}

// ---------------------------------------------------------------- Çanta

public partial class InventoryWindow : GameWindow
{
    public ItemPopup Popup;
    public Action<int> OnSellToMarket; // pazara koy (pazar penceresi)
    readonly ItemSlot[] _equip = new ItemSlot[12];
    readonly List<ItemSlot> _slots = new List<ItemSlot>();
    GridContainer _grid;
    Label _gold;

    static readonly EquipSlot[] EquipOrder =
    {
        EquipSlot.EquipHelmet, EquipSlot.EquipNecklace, EquipSlot.EquipEarring1, EquipSlot.EquipEarring2,
        EquipSlot.EquipWeapon, EquipSlot.EquipArmor, EquipSlot.EquipGloves, EquipSlot.EquipBelt,
        EquipSlot.EquipRing1, EquipSlot.EquipRing2, EquipSlot.EquipBoots,
    };

    public InventoryWindow() : base("Çanta", new Vector2(1500, 860))
    {
        var h = new HBoxContainer();
        h.AddThemeConstantOverride("separation", 30);
        h.SizeFlagsVertical = SizeFlags.ExpandFill;
        Body.AddChild(h);

        // Sol: takılı eşyalar.
        var left = new VBoxContainer();
        h.AddChild(left);
        UiKit.Label(left, "Takılı", UiTheme.FontSmall, UiTheme.TextDim);
        var eg = new GridContainer { Columns = 4 };
        eg.AddThemeConstantOverride("h_separation", 8);
        eg.AddThemeConstantOverride("v_separation", 8);
        left.AddChild(eg);
        foreach (var s in EquipOrder)
        {
            var slot = new ItemSlot(130) { EmptyText = GameDB.SlotName(s) };
            var es = s;
            slot.Pressed += () => EquipPressed(es);
            eg.AddChild(slot);
            _equip[(int)s] = slot;
        }
        _gold = UiKit.Label(left, "", UiTheme.FontNormal, UiTheme.Accent);

        // Sağ: çanta yuvaları.
        var right = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        h.AddChild(right);
        UiKit.Label(right, "Çanta (dokun: kullan / tak / sat)", UiTheme.FontSmall, UiTheme.TextDim);
        var sc = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        right.AddChild(sc);
        _grid = new GridContainer { Columns = 6 };
        _grid.AddThemeConstantOverride("h_separation", 8);
        _grid.AddThemeConstantOverride("v_separation", 8);
        sc.AddChild(_grid);
    }

    void EnsureSlots(int n)
    {
        while (_slots.Count < n)
        {
            var slot = new ItemSlot(118);
            int idx = _slots.Count;
            slot.Pressed += () => SlotPressed(idx);
            _grid.AddChild(slot);
            _slots.Add(slot);
        }
        for (int i = 0; i < _slots.Count; i++) _slots[i].Visible = i < n;
    }

    public override void Refresh()
    {
        if (!Visible) return;
        var inv = Client.Inventory;
        int size = inv?.Size > 0 ? inv.Size : 30;
        EnsureSlots(size);
        foreach (var s in _slots) s.Set(null, 0);
        foreach (var e in _equip) e?.Set(null, 0);
        if (inv != null)
        {
            foreach (var st in inv.Items)
                if (st.Slot >= 0 && st.Slot < _slots.Count) _slots[st.Slot].Set(st.ItemId, st.Count);
            foreach (var eq in inv.Equipped)
                if ((int)eq.Slot < _equip.Length && _equip[(int)eq.Slot] != null) _equip[(int)eq.Slot].Set(eq.ItemId, 1);
        }
        _gold.Text = Gold(Client.Me?.Gold ?? 0);
    }

    void SlotPressed(int idx)
    {
        var s = _slots[idx];
        if (string.IsNullOrEmpty(s.ItemId)) return;
        var it = GameDB.Item(s.ItemId);
        var acts = new List<(string, Action)>();
        if (it != null && it.Type == "iksir") acts.Add(("Kullan", () => Client.UseItem(idx)));
        else if (it != null && it.EquipSlot != EquipSlot.EquipNone) acts.Add(("Tak", () => Client.UseItem(idx)));
        bool nearShop = PlayerCombat.Instance?.NearNpc("tuccar") ?? false;
        bool nearMarket = PlayerCombat.Instance?.NearNpc("pazarci") ?? false;
        if (nearShop && it != null && it.SellPrice > 0)
        {
            int count = s.Count;
            acts.Add(("Tüccara Sat", () => Client.ShopSell(idx, count)));
        }
        if (nearMarket && OnSellToMarket != null) acts.Add(("Pazara Koy", () => OnSellToMarket(idx)));
        Popup.Show(s.ItemId, s.Count, acts);
    }

    void EquipPressed(EquipSlot slot)
    {
        var s = _equip[(int)slot];
        if (string.IsNullOrEmpty(s.ItemId)) return;
        Popup.Show(s.ItemId, 1, new[] { ("Çıkar", (Action)(() => Client.Unequip(slot))) });
    }
}

// ---------------------------------------------------------------- Karakter (statlar)

public partial class StatsWindow : GameWindow
{
    RichTextLabel _info;
    Label _free;
    readonly Dictionary<StatType, Label> _values = new Dictionary<StatType, Label>();
    readonly List<Button> _plus = new List<Button>();

    public StatsWindow() : base("Karakter", new Vector2(1000, 820))
    {
        _info = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = MouseFilterEnum.Ignore };
        _info.AddThemeFontSizeOverride("normal_font_size", UiTheme.FontSmall + 2);
        Body.AddChild(_info);
        _free = UiKit.Label(Body, "", UiTheme.FontNormal, UiTheme.Accent);
        AddStatRow(StatType.StatStr, "Güç", "Savaşçı ve Çevik vuruşu");
        AddStatRow(StatType.StatDex, "Çeviklik", "Kritik ve isabet");
        AddStatRow(StatType.StatInt, "Zekâ", "Büyü gücü ve MP");
        AddStatRow(StatType.StatVit, "Dayanıklılık", "HP");
    }

    void AddStatRow(StatType st, string name, string hint)
    {
        var row = new HBoxContainer();
        Body.AddChild(row);
        var l = UiKit.Label(row, name, UiTheme.FontNormal);
        l.CustomMinimumSize = new Vector2(280, 0);
        var val = UiKit.Label(row, "0", UiTheme.FontNormal, UiTheme.Accent);
        val.CustomMinimumSize = new Vector2(110, 0);
        var h = UiKit.Label(row, hint, UiTheme.FontSmall, UiTheme.TextDim);
        h.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var b = UiKit.Button(row, "+", () => Client.AddStat(st, 1), UiTheme.AccentDark, UiTheme.FontLarge, 80);
        b.CustomMinimumSize = new Vector2(100, 80);
        _values[st] = val;
        _plus.Add(b);
    }

    public override void Refresh()
    {
        if (!Visible) return;
        var me = Client.Me;
        var c = Client.World?.Character;
        if (me == null || c == null) return;
        string xp = me.ExpNext > 0 ? $"{me.Exp:N0} / {me.ExpNext:N0}" : "en üst seviye";
        _info.Text = $"[b]{UiKit.EscapeBb(c.Name)}[/b]  ·  {GameTexts.ClassName(c.Class)}  ·  Seviye {me.Level}\n" +
                     $"HP {me.Hp}/{me.MaxHp}   MP {me.Mp}/{me.MaxMp}\n" +
                     $"Saldırı {me.Attack}   Zırh {me.Armor}   Kritik %{me.CritChance * 100:0}\n" +
                     $"XP {xp}\n[color=#e0a838]{Gold(me.Gold)}[/color]";
        _values[StatType.StatStr].Text = me.Str.ToString();
        _values[StatType.StatDex].Text = me.Dex.ToString();
        _values[StatType.StatInt].Text = me.Int.ToString();
        _values[StatType.StatVit].Text = me.Vit.ToString();
        _free.Text = me.FreePoints > 0 ? $"Dağıtılacak puan: {me.FreePoints}" : "Dağıtılacak puan yok (her seviyede gelir)";
        foreach (var b in _plus) b.Disabled = me.FreePoints <= 0;
    }
}

// ---------------------------------------------------------------- Tüccar (NPC dükkânı)

public partial class ShopWindow : GameWindow
{
    VBoxContainer _list;
    Label _gold;
    bool _sellMode;
    Button _tabBuy, _tabSell;

    public ShopWindow() : base("Tüccar Haydar", new Vector2(1200, 860))
    {
        var tabs = new HBoxContainer();
        Body.AddChild(tabs);
        _tabBuy = UiKit.Button(tabs, "Satın Al", () => { _sellMode = false; Refresh(); }, null, UiTheme.FontNormal, 76);
        _tabSell = UiKit.Button(tabs, "Sat", () => { _sellMode = true; Refresh(); }, null, UiTheme.FontNormal, 76);
        _tabBuy.SizeFlagsHorizontal = _tabSell.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _gold = UiKit.Label(Body, "", UiTheme.FontNormal, UiTheme.Accent);
        _list = Scroll(Body);
    }

    public override void Refresh()
    {
        if (!Visible) return;
        if (!(PlayerCombat.Instance?.NearNpc("tuccar") ?? true))
        {
            Close();
            return;
        }
        UiKit.SetButtonColor(_tabBuy, _sellMode ? UiTheme.Button : UiTheme.AccentDark);
        UiKit.SetButtonColor(_tabSell, _sellMode ? UiTheme.AccentDark : UiTheme.Button);
        _gold.Text = Gold(Client.Me?.Gold ?? 0);
        ClearChildren(_list);
        if (!_sellMode)
        {
            foreach (var id in GameDB.ShopItems)
            {
                var it = GameDB.Item(id);
                if (it == null) continue;
                var row = Row(_list, id, 1, $"{it.Price} Gold · {GameDB.TypeName(it.Type)} · Sv {it.Level}");
                var iid = id;
                SmallButton(row, "Al", () => Client.ShopBuy(iid, 1));
                if (it.Type == "iksir") SmallButton(row, "10 Al", () => Client.ShopBuy(iid, 10));
                if (it.Type == "iksir") SmallButton(row, "100 Al", () => Client.ShopBuy(iid, 100));
            }
        }
        else
        {
            var inv = Client.Inventory;
            if (inv == null || inv.Items.Count == 0) UiKit.Label(_list, "Çantan boş.", UiTheme.FontSmall, UiTheme.TextDim);
            if (inv == null) return;
            foreach (var st in inv.Items)
            {
                var it = GameDB.Item(st.ItemId);
                if (it == null || it.SellPrice <= 0) continue;
                var row = Row(_list, st.ItemId, st.Count, $"Tanesi {it.SellPrice} Gold");
                int slot = st.Slot, cnt = st.Count;
                SmallButton(row, "1 Sat", () => Client.ShopSell(slot, 1));
                if (cnt > 1) SmallButton(row, "Hepsi", () => Client.ShopSell(slot, cnt));
            }
        }
    }
}

// ---------------------------------------------------------------- Sandık

public partial class ChestWindow : GameWindow
{
    public uint ChestId { get; private set; }
    ChestContents _c;
    VBoxContainer _list;

    public ChestWindow() : base("Sandık", new Vector2(1000, 700))
    {
        _list = Scroll(Body);
        var all = UiKit.Button(Body, "Hepsini Al", () =>
        {
            if (_c == null) return;
            Client.TakeChest(ChestId, -1, true);
        }, UiTheme.AccentDark, UiTheme.FontNormal, 90);
    }

    public void Show(ChestContents c)
    {
        if (c.Closed)
        {
            if (c.ChestId == ChestId) Close();
            return;
        }
        ChestId = c.ChestId;
        _c = c;
        if (!Visible) Open();
        else Refresh();
    }

    public override void Refresh()
    {
        if (!Visible || _c == null) return;
        ClearChildren(_list);
        if (_c.Gold > 0)
        {
            var row = new HBoxContainer();
            _list.AddChild(row);
            var l = UiKit.Label(row, Gold(_c.Gold), UiTheme.FontNormal, UiTheme.Accent);
            l.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            SmallButton(row, "Al", () => Client.TakeChest(ChestId, -2, true));
        }
        foreach (var st in _c.Items)
        {
            var row = Row(_list, st.ItemId, st.Count, GameDB.TypeName(GameDB.Item(st.ItemId)?.Type));
            int idx = st.Slot;
            SmallButton(row, "Al", () => Client.TakeChest(ChestId, idx, false));
        }
        if (_c.Gold == 0 && _c.Items.Count == 0) UiKit.Label(_list, "Sandık boş.", UiTheme.FontSmall, UiTheme.TextDim);
    }
}

// ---------------------------------------------------------------- Pazar

public partial class MarketWindow : GameWindow
{
    enum Tab { Search, Mine, Sell }
    Tab _tab = Tab.Search;
    readonly Button[] _tabs = new Button[3];
    HBoxContainer _searchBar;
    LineEdit _query;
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

    public MarketWindow() : base("Pazarcı Nazlı · Pazar", new Vector2(1500, 900))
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

        _searchBar = new HBoxContainer();
        Body.AddChild(_searchBar);
        _query = UiKit.Input(_searchBar, "Eşya adı (boş = hepsi)", 40, false, UiTheme.FontNormal, 76);
        _query.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _query.TextSubmitted += _ => Search(0);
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
        if (!(PlayerCombat.Instance?.NearNpc("pazarci") ?? true))
        {
            Close();
            return;
        }
        for (int i = 0; i < 3; i++) UiKit.SetButtonColor(_tabs[i], (int)_tab == i ? UiTheme.AccentDark : UiTheme.Button);
        _searchBar.Visible = _tab == Tab.Search;
        _sellForm.Visible = _tab == Tab.Sell && _sellSlot >= 0;
        if (_tab == Tab.Sell) ShowSellList();
        else ShowResults();
    }

    public void OnOpened()
    {
        _tab = Tab.Search;
        _query.Text = "";
        Refresh();
        Search(0);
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
                OnlyMine = _tab == Tab.Mine,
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
        _status.Text = _results.Count == 0 ? (_tab == Tab.Mine ? "Hiç ilanın yok." : "Sonuç yok.")
            : _tab == Tab.Mine ? $"{_results.Count} ilanın var (en fazla {max})." : $"{_results.Count} ilan";
        foreach (var l in _results)
        {
            var left = TimeSpan.FromMilliseconds(Math.Max(0, l.ExpiresAtMs - DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()));
            string extra = $"{Gold(l.Price)}" + (l.Count > 1 ? $" (tanesi {l.Price / l.Count:N0})" : "") +
                           $" · {UiKit.EscapeBb(l.SellerName)} · {(int)left.TotalHours} sa kaldı";
            var row = Row(_list, l.ItemId, l.Count, extra);
            var id = l.Id;
            var item = l.ItemId;
            SmallButton(row, "Bilgi", () => GameUI.Instance.Hud.Popup.Show(item, l.Count, new (string, Action)[0]));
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
        _status.Text = $"Satmak istediğin eşyayı seç. Satılınca fiyattan %{tax} vergi kesilir; Gold, çevrimdışıyken bile hesabına geçer.";
        var inv = Client.Inventory;
        if (inv == null) return;
        foreach (var st in inv.Items)
        {
            var row = Row(_list, st.ItemId, st.Count, GameDB.TypeName(GameDB.Item(st.ItemId)?.Type));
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
        long net = p - p * tax / 100;
        _sellInfo.Text = $"{GameDB.ItemName(st.ItemId)} (çantada {st.Count})" + (p > 0 ? $" · eline geçecek: {Gold(net)}" : "");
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
