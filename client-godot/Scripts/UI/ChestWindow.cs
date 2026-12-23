using System;
using System.Collections.Generic;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

/// Canavar kesilince düşen sandık: sandığın üstünde açılan iki sütunlu küçük ızgara.
/// İlk kare her zaman Gold, sonra eşyalar. Bir kareye dokun = onu al. Altta "Hepsini Al".
public partial class ChestWindow : PanelContainer
{
    public uint ChestId { get; private set; }
    public float SlotSize = 112;
    ChestContents _c;
    GridContainer _grid;
    readonly List<ItemSlot> _slots = new List<ItemSlot>();
    GameClient Client => NetworkManager.Instance.Client;

    public ChestWindow()
    {
        var box = UiTheme.Box(new Color(0.05f, 0.05f, 0.07f, 0.92f), 8);
        box.BorderColor = new Color(0.55f, 0.45f, 0.25f, 0.9f);
        box.SetBorderWidthAll(2);
        AddThemeStyleboxOverride("panel", box);
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 6);
        AddChild(v);
        _grid = new GridContainer { Columns = 2 };
        _grid.AddThemeConstantOverride("h_separation", 4);
        _grid.AddThemeConstantOverride("v_separation", 4);
        v.AddChild(_grid);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 4);
        v.AddChild(row);
        var all = UiKit.Button(row, "Hepsi", () => Client.TakeChest(ChestId, -1, true), UiTheme.AccentDark, UiTheme.FontSmall - 4, 56);
        all.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var x = UiKit.Button(row, "X", Close, UiTheme.Danger, UiTheme.FontSmall - 4, 56);
        x.CustomMinimumSize = new Vector2(64, 56);
        Visible = false;
    }

    public void Show(ChestContents c)
    {
        if (c.Closed)
        {
            if (c.ChestId == ChestId) Close();
            return;
        }
        if (!Visible || ChestId != c.ChestId) Ses.Cal("sandik", -4);
        ChestId = c.ChestId;
        _c = c;
        Visible = true;
        MoveToFront();
        Refresh();
        Follow();
    }

    public void Close()
    {
        Visible = false;
        _c = null;
    }

    void Refresh()
    {
        if (_c == null) return;
        // Önce Gold, sonra eşyalar; en az 2×4, hep çift sayıda kare.
        int n = (_c.Gold > 0 ? 1 : 0) + _c.Items.Count;
        int cells = System.Math.Max(8, n + (n % 2));
        while (_slots.Count < cells)
        {
            var slot = new ItemSlot(SlotSize);
            int idx = _slots.Count;
            slot.Pressed += () => Take(idx);
            _grid.AddChild(slot);
            _slots.Add(slot);
        }
        for (int i = 0; i < _slots.Count; i++)
        {
            _slots[i].Visible = i < cells;
            _slots[i].Set(null, 0);
            _slots[i].Gold = 0;
        }
        int k = 0;
        if (_c.Gold > 0) _slots[k++].Gold = _c.Gold;
        foreach (var st in _c.Items) _slots[k++].Set(st.ItemId, st.Count);
        foreach (var s in _slots) s.QueueRedraw();
        ResetSize();
    }

    void Take(int cell)
    {
        if (_c == null) return;
        int k = cell;
        if (_c.Gold > 0)
        {
            if (k == 0)
            {
                Client.TakeChest(ChestId, -2, true);
                return;
            }
            k--;
        }
        if (k < _c.Items.Count) Client.TakeChest(ChestId, _c.Items[k].Slot, false);
    }

    public override void _Process(double delta)
    {
        if (Visible) Follow();
    }

    /// Sandığın ekrandaki yerinin hemen üstünde dursun; ekran dışına taşmasın. Sandık kaybolur ya da uzaklaşırsan kapanır.
    void Follow()
    {
        var wv = WorldView.Instance;
        var cam = GetViewport().GetCamera3D();
        if (wv == null || cam == null || !wv.TryGet(ChestId, out var e))
        {
            Close();
            return;
        }
        var me = LocalPlayer.Instance;
        if (me != null && me.GlobalPosition.DistanceTo(e.GlobalPosition) > 10)
        {
            Close();
            return;
        }
        var top = e.GlobalPosition + new Vector3(0, 0.8f, 0);
        if (cam.IsPositionBehind(top)) return;
        var p = cam.UnprojectPosition(top);
        var vp = GetViewportRect().Size;
        var size = Size;
        var pos = new Vector2(p.X + 40, p.Y - size.Y * 0.6f);
        pos.X = Mathf.Clamp(pos.X, 10, vp.X - size.X - 10);
        pos.Y = Mathf.Clamp(pos.Y, 130, vp.Y - size.Y - 10);
        GlobalPosition = pos;
    }
}
