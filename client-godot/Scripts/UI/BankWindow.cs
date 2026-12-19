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

    ItemSlot _src;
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
        _pos = at;
        _hover = Find(_pos);
        if (OS.HasFeature("mobile")) Input.VibrateHandheld(25);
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
        var it = GameDB.Item(_src.ItemId);
        DrawRect(rect, new Color(0.09f, 0.085f, 0.11f, 0.85f));
        var icon = GameDB.ItemIcon(_src.ItemId);
        if (icon != null) DrawTextureRect(icon, rect.Grow(-8), false, new Color(1, 1, 1, 0.92f));
        else DrawRect(rect.Grow(-10), GameDB.ItemColor(it));
        DrawRect(rect, it != null && it.Unique ? GameDB.UniqueColor : it != null && it.Rare ? GameDB.RareColor : new Color(0.9f, 0.85f, 0.7f), false, 3);
        if (_src.Count > 1)
        {
            var font = GetThemeDefaultFont();
            int fs = (int)(s * 0.2f);
            string c = _src.Count.ToString();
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
    public ItemPopup Popup;
    readonly List<ItemSlot> _bank = new List<ItemSlot>();
    readonly List<ItemSlot> _bag = new List<ItemSlot>();
    GridContainer _bankGrid, _bagGrid;
    Label _bankInfo;

    public BankWindow() : base("Banka", new Vector2(1640, 900))
    {
        TitleLabel.Text = "Banka · hesabındaki bütün karakterlerin ortak bankası";
        UiKit.Label(Body, "Basılı tut ve sürükle: bankaya koy, çantaya al ya da yerini değiştir. Dokun: eşyayı gör.",
            UiTheme.FontSmall, UiTheme.TextDim);
        var h = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        h.AddThemeConstantOverride("separation", 30);
        Body.AddChild(h);
        _bankGrid = Grid(h, "Banka", 7, out _bankInfo);
        _bankGrid.GetParent<ScrollContainer>().GetParent<Control>().SizeFlagsStretchRatio = 1.45f;
        _bagGrid = Grid(h, "Çanta", 5, out _);
        // Ağ aboneliği pencerenin kendisinde (silinince Listen bırakır; önceden HudScreen yapıyordu).
        Action<BankState> onBank = _ => Refresh();
        Listen(c => c.OnBank += onBank, c => c.OnBank -= onBank);
    }

    GridContainer Grid(Control parent, string title, int cols, out Label info)
    {
        var v = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        parent.AddChild(v);
        info = UiKit.Label(v, title, UiTheme.FontNormal, UiTheme.Accent);
        var sc = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        v.AddChild(sc);
        var g = new GridContainer { Columns = cols };
        g.AddThemeConstantOverride("h_separation", 8);
        g.AddThemeConstantOverride("v_separation", 8);
        sc.AddChild(g);
        return g;
    }

    void Ensure(List<ItemSlot> list, GridContainer grid, string group, int n)
    {
        while (list.Count < n)
        {
            int idx = list.Count;
            var slot = new ItemSlot(108) { Group = group, Index = idx, Draggable = true, OnDrop = Dropped };
            slot.Tapped += () => Tapped(group, idx);
            grid.AddChild(slot);
            list.Add(slot);
        }
        for (int i = 0; i < list.Count; i++) list[i].Visible = i < n;
    }

    public new void Open()
    {
        Client.BankOpen();
        foreach (var g in new[] { _bankGrid, _bagGrid }) g.GetParent<ScrollContainer>().ScrollVertical = 0;
        base.Open();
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
        int bankSize = bank?.Size > 0 ? bank.Size : (Client.Data?.BankSize > 0 ? Client.Data.BankSize : 60);
        Ensure(_bank, _bankGrid, "banka", bankSize);
        foreach (var s in _bank) s.Set(null, 0);
        int used = 0;
        if (bank != null)
            foreach (var st in bank.Items)
                if (st.Slot >= 0 && st.Slot < _bank.Count) { _bank[st.Slot].Set(st.ItemId, st.Count, st.Plus); used++; }
        _bankInfo.Text = bank == null ? "Banka (açılıyor…)" : $"Banka ({used}/{bankSize})";

        var inv = Client.Inventory;
        Ensure(_bag, _bagGrid, "canta", inv?.Size > 0 ? inv.Size : 30);
        foreach (var s in _bag) s.Set(null, 0);
        if (inv != null)
            foreach (var st in inv.Items)
                if (st.Slot >= 0 && st.Slot < _bag.Count) _bag[st.Slot].Set(st.ItemId, st.Count, st.Plus);
    }

    void Dropped(ItemSlot src, ItemSlot to)
    {
        if (to == null || to == src) return;
        switch (src.Group, to.Group)
        {
            case ("canta", "canta"): Client.MoveItem(src.Index, to.Index); break;
            case ("canta", "banka"): Client.BankDeposit(src.Index, to.Index); break;
            case ("banka", "banka"): Client.BankMove(src.Index, to.Index); break;
            case ("banka", "canta"): Client.BankWithdraw(src.Index, to.Index); break;
        }
    }

    void Tapped(string group, int idx)
    {
        var s = group == "banka" ? _bank[idx] : _bag[idx];
        if (string.IsNullOrEmpty(s.ItemId) || Popup == null) return;
        var acts = new List<(string, Action)>();
        int count = s.Count;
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
        Popup.Show(s.ItemId, s.Count, acts, s.Plus);
    }
}
