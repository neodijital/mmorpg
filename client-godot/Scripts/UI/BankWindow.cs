// Ortak banka penceresi ve eşya kareleri için sürükle bırak.
//
// Banka hesaba aittir: hesaptaki üç karakter de Bankacı'da aynı eşyaları görür. Solda banka, sağda çanta;
// bir eşyaya basılı tutup sürükleyince bankaya konur, çantaya alınır ya da aynı ızgarada yeri değişir.
// Kısa dokunuş eşya kutusunu açar (Bankaya Koy / Çantaya Al).

using System;
using System.Collections.Generic;
using Godot;
using Mmo.Net.Proto;

/// Basılı tutulan eşya karesini parmağın altında taşır, bırakılınca altındaki kareye iletir.
/// HUD'un en üstünde tam ekran durur, dokunuşları engellemez.
public partial class SlotDrag : Control
{
    public static SlotDrag Instance { get; private set; }
    public static bool Active => Instance?._src != null;
    /// Parmağın şu anki yeri (kanvas koordinatı); sayfa düğmeleri sürüklerken sayfa çevirmek için okur.
    public static Vector2 Pos => Instance?._pos ?? Vector2.Zero;
    /// Sürükleme başladığında kaynağın yuva numarası. Banka sürükleme sırasında sayfa çevirince aynı kare
    /// başka yuvayı gösterir; bırakınca eşyanın geldiği yuva için bu kullanılır.
    public static int SrcIndex { get; private set; }

    ItemSlot _src;
    string _srcItem;
    int _srcCount;
    ItemSlot _hover;
    Vector2 _pos;

    public SlotDrag()
    {
        MouseFilter = MouseFilterEnum.Ignore;
        ZIndex = 100;
    }

    public override void _EnterTree() => Instance = this;
    public override void _ExitTree() { if (Instance == this) Instance = null; }

    public void Begin(ItemSlot src, Vector2 at)
    {
        _src = src;
        _srcItem = src.ItemId;
        _srcCount = src.Count;
        SrcIndex = src.Index;
        _pos = at;
        _hover = Find(_pos);
        if (Settings.Titresim && OS.HasFeature("mobile")) Input.VibrateHandheld(25);
        QueueRedraw();
    }

    public void Cancel()
    {
        _src = null;
        _hover = null;
        QueueRedraw();
    }

    /// Olayın görüntü (viewport) koordinatı → kanvas (GetGlobalRect) koordinatı.
    Vector2 Canvas(Vector2 viewportPos) => GetViewport().GetCanvasTransform().AffineInverse() * viewportPos;

    ItemSlot Find(Vector2 p)
    {
        foreach (var t in ItemSlot.DropTargets)
            if (t.Hit(p)) return t;
        return null;
    }

    public override void _Input(InputEvent e)
    {
        if (_src == null) return;
        if (e is InputEventMouseMotion mm)
        {
            _pos = Canvas(mm.Position);
            _hover = Find(_pos);
            QueueRedraw();
            GetViewport().SetInputAsHandled(); // sürüklerken arkadaki liste kaymasın
        }
        else if (e is InputEventScreenDrag)
            GetViewport().SetInputAsHandled();
        else if (e is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left && !mb.Pressed)
        {
            var src = _src;
            _pos = Canvas(mb.Position);
            var to = Find(_pos);
            Cancel();
            if (IsInstanceValid(src)) src.OnDrop?.Invoke(src, to);
        }
    }

    public override void _Process(double delta)
    {
        if (_src == null) return;
        if (!IsInstanceValid(_src) || !_src.IsVisibleInTree())
        {
            Cancel();
            return;
        }
        // Kaydırılabilir bir ızgaranın üst/alt kenarına gelince liste kendiliğinden kaysın.
        foreach (var t in ItemSlot.DropTargets)
        {
            if (!t.IsVisibleInTree()) continue;
            var sc = t.GetParent()?.GetParent() as ScrollContainer;
            if (sc == null) continue;
            var r = sc.GetGlobalRect();
            if (_pos.X < r.Position.X || _pos.X > r.End.X) continue;
            float edge = 90;
            if (_pos.Y < r.Position.Y + edge && _pos.Y > r.Position.Y - 40) sc.ScrollVertical -= (int)(900 * delta);
            else if (_pos.Y > r.End.Y - edge && _pos.Y < r.End.Y + 40) sc.ScrollVertical += (int)(900 * delta);
            break;
        }
    }

    public override void _Draw()
    {
        if (_src == null) return;
        var local = _pos - GetGlobalPosition();
        if (_hover != null && _hover != _src)
        {
            var hr = _hover.GetGlobalRect();
            var hc = _hover.Group == TrashSlot.GroupName ? new Color(1f, 0.35f, 0.3f) : new Color(1f, 0.85f, 0.35f);
            DrawRect(new Rect2(hr.Position - GetGlobalPosition(), hr.Size).Grow(2), hc, false, 5);
        }
        float s = _src.Size.X * 1.05f;
        var rect = new Rect2(local - new Vector2(s / 2, s * 0.75f), new Vector2(s, s));
        var it = GameDB.Item(_srcItem);
        DrawRect(rect, new Color(0.09f, 0.085f, 0.11f, 0.85f));
        var icon = GameDB.ItemIcon(_srcItem);
        if (icon != null) DrawTextureRect(icon, rect.Grow(-8), false, new Color(1, 1, 1, 0.92f));
        else DrawRect(rect.Grow(-10), GameDB.ItemColor(it));
        DrawRect(rect, it != null && it.Unique ? GameDB.UniqueColor : it != null && it.Rare ? GameDB.RareColor : new Color(0.9f, 0.85f, 0.7f), false, 3);
        if (_srcCount > 1)
        {
            var font = GetThemeDefaultFont();
            int fs = (int)(s * 0.2f);
            string c = _srcCount.ToString();
            float w = font.GetStringSize(c, HorizontalAlignment.Left, -1, fs).X;
            var p = rect.End - new Vector2(w + 10, 12);
            DrawStringOutline(font, p, c, HorizontalAlignment.Left, -1, fs, 5, new Color(0, 0, 0, 0.9f));
            DrawString(font, p, c, HorizontalAlignment.Left, -1, fs, new Color(1f, 0.95f, 0.75f));
        }
    }
}

// ---------------------------------------------------------------- Banka

public partial class BankWindow : GameWindow
{
    /// Banka sayfası: 7 sütun × 5 satır. Yuva sayısı sunucudan gelir (genel.yaml banka_yuva_sayisi, 210 = 6 sayfa).
    public const int Cols = 7, Rows = 5, PerPage = Cols * Rows;
    /// Sürüklerken eşya bir sayfa düğmesinin üstünde bu kadar bekleyince o sayfa açılır.
    const double PageHoverSeconds = 0.45;

    public ItemPopup Popup;
    /// Bankanın görünen sayfasındaki 35 kare; sayfa değişince Index'leri (yuva numarası) kayar.
    readonly List<ItemSlot> _bank = new List<ItemSlot>();
    readonly List<ItemSlot> _bag = new List<ItemSlot>();
    readonly List<Button> _pageButtons = new List<Button>();
    GridContainer _bankGrid, _bagGrid;
    HBoxContainer _pageBar;
    Label _bankInfo;
    int _page, _bankSize = 210;
    int _hoverPage = -1;
    double _hoverT;

    public int Page => _page;
    public IReadOnlyList<Button> PageButtons => _pageButtons;
    public int PageCount => Math.Max(1, (_bankSize + PerPage - 1) / PerPage);

    public BankWindow() : base("Banka", new Vector2(1640, 900))
    {
        Kisi("bankaci");
        TitleLabel.Text = "Banka · hesabındaki bütün karakterlerin ortak bankası";
        UiKit.Label(Body, "Basılı tut ve sürükle: bankaya koy, çantaya al ya da yerini değiştir. Başka sayfaya taşımak için eşyayı sayfa numarasının üstünde beklet. Dokun: eşyayı gör.",
            UiTheme.FontSmall, UiTheme.TextDim).AutowrapMode = TextServer.AutowrapMode.WordSmart;
        var h = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        h.AddThemeConstantOverride("separation", 30);
        Body.AddChild(h);

        // Banka: kaydırma yok, 7×5 ızgara ve altında sayfa düğmeleri.
        var bv = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsStretchRatio = 1.45f };
        bv.AddThemeConstantOverride("separation", 10);
        h.AddChild(bv);
        _bankInfo = UiKit.Label(bv, "Banka", UiTheme.FontNormal, UiTheme.Accent);
        _bankGrid = new GridContainer { Columns = Cols };
        _bankGrid.AddThemeConstantOverride("h_separation", 8);
        _bankGrid.AddThemeConstantOverride("v_separation", 8);
        bv.AddChild(_bankGrid);
        for (int i = 0; i < PerPage; i++)
        {
            var slot = new ItemSlot(108) { Group = "banka", Index = i, Draggable = true, OnDrop = Dropped };
            slot.Tapped += () => Tapped("banka", slot.Index);
            _bankGrid.AddChild(slot);
            _bank.Add(slot);
        }
        // Izgara genişliğinde (7 kare + 6 boşluk), ızgaranın tam altında.
        _pageBar = new HBoxContainer { SizeFlagsHorizontal = SizeFlags.ShrinkBegin, CustomMinimumSize = new Vector2(Cols * 108 + (Cols - 1) * 8, 0) };
        _pageBar.AddThemeConstantOverride("separation", 8);
        bv.AddChild(_pageBar);

        _bagGrid = BagGrid(h);
        // Ağ aboneliği pencerenin kendisinde (silinince Listen bırakır; önceden HudScreen yapıyordu).
        Action<BankState> onBank = _ => Yenile();
        Listen(c => c.OnBank += onBank, c => c.OnBank -= onBank);
    }

    GridContainer BagGrid(Control parent)
    {
        var v = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        parent.AddChild(v);
        UiKit.Label(v, "Çanta", UiTheme.FontNormal, UiTheme.Accent);
        var sc = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        v.AddChild(sc);
        var g = new GridContainer { Columns = 5 };
        g.AddThemeConstantOverride("h_separation", 8);
        g.AddThemeConstantOverride("v_separation", 8);
        sc.AddChild(g);
        return g;
    }

    void EnsureBag(int n)
    {
        while (_bag.Count < n)
        {
            int idx = _bag.Count;
            var slot = new ItemSlot(108) { Group = "canta", Index = idx, Draggable = true, OnDrop = Dropped };
            slot.Tapped += () => Tapped("canta", idx);
            _bagGrid.AddChild(slot);
            _bag.Add(slot);
        }
        for (int i = 0; i < _bag.Count; i++) _bag[i].Visible = i < n;
    }

    /// Sayfa düğmeleri: sayfa sayısı kadar, her birinde o sayfadaki eşya sayısı; açık olan vurgulu.
    void BuildPageBar(int[] counts)
    {
        int n = PageCount;
        while (_pageButtons.Count < n)
        {
            int p = _pageButtons.Count;
            var b = UiKit.Button(_pageBar, (p + 1).ToString(), () => ShowPage(p), null, UiTheme.FontNormal, 84);
            b.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            _pageButtons.Add(b);
        }
        for (int p = 0; p < _pageButtons.Count; p++)
        {
            var b = _pageButtons[p];
            b.Visible = p < n;
            if (p >= n) continue;
            int c = counts != null && p < counts.Length ? counts[p] : 0;
            b.Text = c > 0 ? $"{p + 1}  ·  {c}" : (p + 1).ToString();
            var col = p == _page ? UiTheme.Accent.Darkened(0.45f) : (p == _hoverPage ? new Color(0.35f, 0.3f, 0.15f) : new Color(0.14f, 0.15f, 0.2f));
            UiKit.SetButtonColor(b, col);
        }
    }

    public void ShowPage(int p)
    {
        _page = Math.Clamp(p, 0, PageCount - 1);
        Refresh();
    }

    public new void Open()
    {
        Client.BankOpen();
        _page = 0;
        _bagGrid.GetParent<ScrollContainer>().ScrollVertical = 0;
        base.Open();
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        // Eşya sürüklenirken bir sayfa düğmesinin üstünde bekletilirse o sayfa açılır (sayfalar arası taşıma).
        int over = -1;
        if (Visible && SlotDrag.Active)
        {
            var pos = SlotDrag.Pos;
            for (int p = 0; p < _pageButtons.Count; p++)
                if (_pageButtons[p].IsVisibleInTree() && _pageButtons[p].GetGlobalRect().HasPoint(pos)) { over = p; break; }
        }
        if (over != _hoverPage)
        {
            _hoverPage = over;
            _hoverT = 0;
            if (Visible) Refresh();
        }
        if (over < 0 || over == _page) return;
        _hoverT += delta;
        if (_hoverT >= PageHoverSeconds) ShowPage(over);
    }

    public override void Refresh()
    {
        if (!Visible) return;
        if (!(PlayerCombat.Instance?.NearNpc("bankaci") ?? true))
        {
            Close();
            return;
        }
        var bank = Client.Bank;
        _bankSize = bank?.Size > 0 ? bank.Size : (Client.Data?.BankSize > 0 ? Client.Data.BankSize : 210);
        if (_page >= PageCount) _page = PageCount - 1;
        int start = _page * PerPage;
        for (int i = 0; i < _bank.Count; i++)
        {
            _bank[i].Index = start + i;
            _bank[i].Visible = start + i < _bankSize;
            _bank[i].Set(null, 0);
        }
        int used = 0;
        var counts = new int[PageCount];
        if (bank != null)
            foreach (var st in bank.Items)
            {
                if (st.Slot < 0 || st.Slot >= _bankSize) continue;
                used++;
                counts[st.Slot / PerPage]++;
                int local = st.Slot - start;
                if (local >= 0 && local < PerPage) { _bank[local].Set(st.ItemId, st.Count, st.Plus); _bank[local].Kilitli = st.Locked; }
            }
        _bankInfo.Text = bank == null ? "Banka (açılıyor…)" : $"Banka ({used}/{_bankSize})  ·  Sayfa {_page + 1}/{PageCount}";
        BuildPageBar(counts);

        var inv = Client.Inventory;
        EnsureBag(inv?.Size > 0 ? inv.Size : 30);
        foreach (var s in _bag) s.Set(null, 0);
        if (inv != null)
            foreach (var st in inv.Items)
                if (st.Slot >= 0 && st.Slot < _bag.Count) { _bag[st.Slot].Set(st.ItemId, st.Count, st.Plus); _bag[st.Slot].Kilitli = st.Locked; }
    }

    void Dropped(ItemSlot src, ItemSlot to)
    {
        if (to == null) return;
        // Banka karesi sürükleme sırasında sayfa çevrilince başka yuvayı gösterir; eşyanın geldiği yuva başlangıçtaki.
        int from = src.Group == "banka" ? SlotDrag.SrcIndex : src.Index;
        if (src.Group == to.Group && from == to.Index) return;
        switch (src.Group, to.Group)
        {
            case ("canta", "canta"): Client.MoveItem(from, to.Index); break;
            case ("canta", "banka"): Client.BankDeposit(from, to.Index); break;
            case ("banka", "banka"): Client.BankMove(from, to.Index); break;
            case ("banka", "canta"): Client.BankWithdraw(from, to.Index); break;
        }
    }

    void Tapped(string group, int idx)
    {
        ItemSlot s = null;
        if (group == "canta") s = _bag[idx];
        else
            foreach (var b in _bank)
                if (b.Index == idx) s = b;
        if (s == null || string.IsNullOrEmpty(s.ItemId) || Popup == null) return;
        var acts = new List<(string, Action)>();
        int count = s.Count;
        string stored = GameDB.StoredCostumeText(group == "canta" ? Client.Inventory?.Items : Client.Bank?.Items, idx);
        if (group == "canta")
        {
            acts.Add(("Bankaya Koy", () => Client.BankDeposit(idx)));
            if (count > 1) acts.Add(("1 Tane Koy", () => Client.BankDeposit(idx, -1, 1)));
        }
        else
        {
            acts.Add(("Çantaya Al", () => Client.BankWithdraw(idx)));
            if (count > 1) acts.Add(("1 Tane Al", () => Client.BankWithdraw(idx, -1, 1)));
        }
        Popup.Show(s.ItemId, s.Count, acts, s.Plus, stored);
    }
}
