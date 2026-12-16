// Skill / iksir yuvalarını düzenleme ekranı (Menü → Yetenekler, ya da saldırı küresinin yanındaki kalem).
//   - Soldaki kutuda karakterin bütün skill'leri ve iki iksir durur.
//   - Birini parmakla sürükleyip sağ alttaki yuvarlak yuvalardan istediğine bırakırsın.
//   - Yuvadaki bir şeyi başka yuvaya sürüklersen ikisi yer değiştirir; yuvalardan dışarı sürüklersen yuva boşalır.
// Diziliş her karakter için cihazda saklanır (Settings.SetActionBar).

using System;
using System.Collections.Generic;
using Godot;
using Mmo.Net.Proto;

public partial class ActionBarEditor : Control
{
    /// HudScreen doldurur: ekrandaki yuvalar (sırası = kayıt sırası) ve yuva içeriği okuma/yazma.
    public ActionButton[] Slots;
    public Func<string[]> GetBar;
    public Action<string[]> SetBar;
    public Action OnReset;

    const float ItemSize = 128, ItemGap = 34;

    struct PaletteItem
    {
        public string Action, Icon, Name, Note;
        public bool Locked, IsItem;
        public Rect2 Rect; // global
    }

    readonly List<PaletteItem> _items = new List<PaletteItem>();
    PanelContainer _panel;
    Control _palette;
    DragGhost _ghost;

    int _dragTouch = -1;
    string _dragAction;   // sürüklenen içerik
    int _dragFrom = -1;   // yuvadan sürükleniyorsa yuva numarası; paletteden ise -1
    Vector2 _dragPos;
    int _hover = -1;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        UiKit.Fill(this);
        var dim = UiKit.Fill(new ColorRect { Color = new Color(0, 0, 0, 0.35f), MouseFilter = MouseFilterEnum.Ignore });
        AddChild(dim);

        _panel = new PanelContainer();
        _panel.AddThemeStyleboxOverride("panel", HudArt.PanelBox(22, 0.92f));
        AddChild(_panel);
        UiKit.Corner(_panel, 0f, 0.5f, new Vector2(40, 0), new Vector2(940, 600));
        _panel.OffsetTop -= 60; _panel.OffsetBottom -= 60;
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 14);
        _panel.AddChild(v);
        var title = UiKit.Label(v, "YETENEK YUVALARI", UiTheme.FontLarge, HudArt.Gold);
        title.AddThemeConstantOverride("outline_size", 6);
        title.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.8f));
        var hint = UiKit.Label(v, "Skill'i, iksiri ya da bineği sürükleyip sağ alttaki istediğin yuvaya bırak. " +
            "Yuvadakini başka yuvaya sürüklersen yer değiştirirler; dışarı sürüklersen yuva boşalır.",
            UiTheme.FontSmall - 4, UiTheme.TextDim);
        hint.AutowrapMode = TextServer.AutowrapMode.WordSmart;

        _palette = new Control { CustomMinimumSize = new Vector2(0, ItemSize * 2 + 120), MouseFilter = MouseFilterEnum.Ignore };
        _palette.Draw += DrawPalette;
        v.AddChild(_palette);

        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 16);
        v.AddChild(row);
        var reset = UiKit.Button(row, "Varsayılan Diziliş", () => OnReset?.Invoke(), UiTheme.Button, UiTheme.FontSmall, 86);
        reset.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        var ok = UiKit.Button(row, "Tamam", Close, UiTheme.AccentDark, UiTheme.FontSmall, 86);
        ok.SizeFlagsHorizontal = SizeFlags.ExpandFill;

        _ghost = UiKit.Fill(new DragGhost { MouseFilter = MouseFilterEnum.Ignore });
        AddChild(_ghost);
        Visible = false;
    }

    /// Palette: sınıfın skill'leri + iki iksir.
    public void Open(List<SkillDef> skills, int level)
    {
        _items.Clear();
        foreach (var sk in skills)
            _items.Add(new PaletteItem
            {
                Action = HudScreen.SkillAction(sk.Id), Icon = HudArt.SkillIcon(sk), Name = sk.Name,
                Locked = level < sk.Level, Note = level < sk.Level ? $"Sv {sk.Level}" : $"{sk.Mp} MP",
            });
        _items.Add(new PaletteItem { Action = HudScreen.PotHp, Icon = "iksir_can", Name = "Can İksiri", IsItem = true });
        _items.Add(new PaletteItem { Action = HudScreen.PotMp, Icon = "iksir_mana", Name = "Mana İksiri", IsItem = true });
        // Sahip olunan binekler: yuvaya konunca skill gibi basılıp binilir.
        var ms = NetworkManager.Instance?.Client?.Mounts;
        if (ms != null)
            foreach (var m in GameDB.AllMounts)
                if (ms.Owned.Contains(m.Id))
                    _items.Add(new PaletteItem { Action = HudScreen.MountAction(m.Id), Icon = "binek", Name = m.Name, Note = $"Hız ×{m.Speed:0.0#}" });
        CancelDrag();
        Visible = true;
        SetHighlight(true);
        _palette.QueueRedraw();
    }

    public void Close()
    {
        CancelDrag();
        SetHighlight(false);
        Visible = false;
    }

    void SetHighlight(bool on)
    {
        if (Slots == null) return;
        foreach (var s in Slots) s.Highlight = on;
    }

    void CancelDrag()
    {
        _dragTouch = -1;
        _dragAction = null;
        _dragFrom = -1;
        _hover = -1;
        _ghost?.Set(null, Vector2.Zero, false);
    }

    // ---------------- Çizim ----------------

    void DrawPalette()
    {
        int cols = Mathf.Max(1, (int)((_palette.Size.X + ItemGap) / (ItemSize + ItemGap)));
        var bar = GetBar?.Invoke();
        var origin = _palette.GetGlobalRect().Position;
        for (int i = 0; i < _items.Count; i++)
        {
            var it = _items[i];
            int cx = i % cols, cy = i / cols;
            var pos = new Vector2(cx * (ItemSize + ItemGap), cy * (ItemSize + 60));
            var rect = new Rect2(pos, new Vector2(ItemSize, ItemSize));
            it.Rect = new Rect2(origin + pos, rect.Size);
            _items[i] = it;

            var c = rect.GetCenter();
            float r = ItemSize / 2 - 4;
            bool dragging = _dragFrom < 0 && _dragAction == it.Action;
            float alpha = dragging ? 0.35f : 1f;
            _palette.DrawCircle(c + new Vector2(0, r * 0.06f), r * 1.02f, new Color(0, 0, 0, 0.45f * alpha));
            HudArt.Orb(_palette, c, r, HudArt.Navy, it.IsItem ? new Color(0.22f, 0.2f, 0.26f) : HudArt.NavyLight, 8);
            var ic = it.Locked ? new Color(0.6f, 0.6f, 0.65f, 0.5f * alpha) : new Color(1, 1, 1, alpha);
            HudArt.Icon(_palette, it.Icon, c, r * 1.05f, ic, shadow: true, mono: it.Locked);
            _palette.DrawArc(c, r, 0, Mathf.Tau, 56, new Color(HudArt.GoldDark, 0.9f), Mathf.Max(4, r * 0.08f), true);
            _palette.DrawArc(c, r - 1, 0, Mathf.Tau, 56, new Color(HudArt.Gold, 0.8f), Mathf.Max(2, r * 0.035f), true);
            if (it.Locked) HudArt.Icon(_palette, "kilit", c + new Vector2(r * 0.6f, r * 0.6f), r * 0.5f, new Color(0.95f, 0.88f, 0.7f), shadow: true, mono: true);

            // Şu an hangi yuvada duruyor: köşede yuvanın tuşu.
            int at = bar == null ? -1 : Array.IndexOf(bar, it.Action);
            if (at >= 0 && Slots != null && at < Slots.Length)
            {
                var sc = c + new Vector2(-r * 0.78f, -r * 0.78f);
                _palette.DrawCircle(sc, 20, new Color(0.15f, 0.45f, 0.15f, 0.95f));
                _palette.DrawArc(sc, 20, 0, Mathf.Tau, 24, new Color(HudArt.Gold, 0.8f), 2, true);
                HudArt.Text(_palette, Slots[at].Slot, sc, 22, Colors.White, 0);
            }
            HudArt.Text(_palette, it.Name, c + new Vector2(0, r + 26), 22, new Color(1f, 0.93f, 0.78f), 5);
            if (!string.IsNullOrEmpty(it.Note))
                HudArt.Text(_palette, it.Note, c + new Vector2(0, r + 52), 18, it.Locked ? new Color(1f, 0.85f, 0.55f) : new Color(0.75f, 0.88f, 1f), 4);
        }
    }

    // ---------------- Sürükle-bırak ----------------

    int SlotAt(Vector2 global)
    {
        if (Slots == null) return -1;
        for (int i = 0; i < Slots.Length; i++)
        {
            var r = Slots[i].GetGlobalRect();
            float rad = Mathf.Min(r.Size.X, r.Size.Y) / 2 + 14; // parmak için biraz pay
            if (global.DistanceTo(r.GetCenter()) <= rad) return i;
        }
        return -1;
    }

    int ItemAt(Vector2 global)
    {
        for (int i = 0; i < _items.Count; i++)
            if (global.DistanceTo(_items[i].Rect.GetCenter()) <= ItemSize / 2) return i;
        return -1;
    }

    string IconOf(string action)
    {
        foreach (var it in _items) if (it.Action == action) return it.Icon;
        return "";
    }

    public override void _Input(InputEvent e)
    {
        if (!Visible) return;
        if (e is InputEventScreenTouch t)
        {
            var pos = t.Position;
            if (t.Pressed)
            {
                if (_dragTouch >= 0) return;
                int item = ItemAt(pos);
                int slot = item < 0 ? SlotAt(pos) : -1;
                var bar = GetBar?.Invoke();
                if (item >= 0) StartDrag(t.Index, _items[item].Action, -1, pos);
                else if (slot >= 0 && bar != null && slot < bar.Length && bar[slot] != "") StartDrag(t.Index, bar[slot], slot, pos);
                else return;
                GetViewport().SetInputAsHandled();
            }
            else if (t.Index == _dragTouch)
            {
                Drop(pos);
                GetViewport().SetInputAsHandled();
            }
        }
        else if (e is InputEventScreenDrag d && d.Index == _dragTouch)
        {
            _dragPos = d.Position;
            _hover = SlotAt(_dragPos);
            _ghost.Set(IconOf(_dragAction), _dragPos, _hover >= 0);
            GetViewport().SetInputAsHandled();
        }
    }

    void StartDrag(int touch, string action, int from, Vector2 pos)
    {
        _dragTouch = touch;
        _dragAction = action;
        _dragFrom = from;
        _dragPos = pos;
        _hover = SlotAt(pos);
        _ghost.Set(IconOf(action), pos, _hover >= 0);
        _palette.QueueRedraw();
    }

    void Drop(Vector2 pos)
    {
        var bar = GetBar?.Invoke();
        if (bar == null || _dragAction == null)
        {
            CancelDrag();
            return;
        }
        bar = (string[])bar.Clone();
        int to = SlotAt(pos);
        if (to >= 0)
        {
            if (_dragFrom >= 0)
            {
                // yuvadan yuvaya: yer değiştir
                (bar[to], bar[_dragFrom]) = (bar[_dragFrom], bar[to]);
            }
            else
            {
                // paletteden: başka yuvada varsa oradan alınır, o yuvaya buranın eskisi geçer
                int was = Array.IndexOf(bar, _dragAction);
                if (was >= 0) bar[was] = bar[to];
                bar[to] = _dragAction;
            }
            SetBar?.Invoke(bar);
        }
        else if (_dragFrom >= 0)
        {
            bar[_dragFrom] = ""; // dışarı sürüklendi: yuva boşalsın
            SetBar?.Invoke(bar);
        }
        CancelDrag();
        _palette.QueueRedraw();
    }

    public void Refresh() => _palette?.QueueRedraw();

    /// Otomatik test için: palettedeki bir içeriğin ekrandaki merkezi.
    public Vector2 ItemCenter(string action)
    {
        foreach (var it in _items) if (it.Action == action) return it.Rect.GetCenter();
        return Vector2.Zero;
    }
}

/// Sürüklenen ikonun parmağın altında görünen kopyası.
public partial class DragGhost : Control
{
    string _icon;
    Vector2 _pos;
    bool _over;

    public void Set(string icon, Vector2 globalPos, bool overSlot)
    {
        _icon = icon;
        _pos = globalPos - GetGlobalRect().Position;
        _over = overSlot;
        QueueRedraw();
    }

    public override void _Draw()
    {
        if (string.IsNullOrEmpty(_icon)) return;
        // Parmak ikonu kapatmasın: biraz yukarıda çiz.
        var c = _pos + new Vector2(0, -70);
        float r = 62;
        DrawCircle(c + new Vector2(0, 6), r, new Color(0, 0, 0, 0.4f));
        HudArt.Orb(this, c, r, HudArt.Navy, HudArt.NavyLight, 8);
        HudArt.Icon(this, _icon, c, r * 1.05f, Colors.White, shadow: true);
        DrawArc(c, r, 0, Mathf.Tau, 48, _over ? new Color(0.5f, 1f, 0.5f) : HudArt.Gold, 5, true);
    }
}
