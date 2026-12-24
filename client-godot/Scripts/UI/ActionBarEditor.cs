// Skill / iksir yuvalarını düzenleme ekranı (Menü → Yetenekler, ya da saldırı küresinin yanındaki kalem).
//   - Soldaki kutuda karakterin bütün skill'leri, iki iksir ve binekler durur. Sığmazsa yukarı-aşağı kaydırılır.
//   - Birine dokununca alttaki bilgi kartında ne işe yaradığı yazar (MP, bekleme, menzil, alan...).
//   - Birini parmakla sürükleyip sağ alttaki yuvarlak yuvalardan istediğine bırakırsın.
//   - Yuvadaki bir şeyi başka yuvaya sürüklersen ikisi yer değiştirir; yuvalardan dışarı sürüklersen yuva boşalır.
//   - Başlıktaki Normal / PvP seçimiyle iki dizilişten hangisinin düzenleneceği seçilir.
// Diziliş her karakter ve her mod için ayrı cihazda saklanır (Settings.SetActionBar).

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
    /// Hangi modun (Normal / PvP) dizilişi düzenleniyor; pencerenin başlığındaki seçimle değişir.
    public Func<bool> GetPvp;
    public Action<bool> SetPvp;
    ModeSwitch _mode;

    const float ItemSize = 116, ItemGap = 54, RowGap = 82;

    struct PaletteItem
    {
        public string Action, Icon, Name, Note;
        public bool Locked, IsItem;
        public SkillDef Skill;
        public MountDef Mount;
        public CompanionDef Companion;
        public Rect2 Rect; // global
    }

    readonly List<PaletteItem> _items = new List<PaletteItem>();
    PanelContainer _panel;
    Control _palette;
    DragGhost _ghost;
    SkillInfoCard _info;
    int _level = 1;

    // Kaydırma: palette sığmazsa parmakla yukarı-aşağı.
    float _scroll, _contentH;
    int _pressTouch = -1;   // palette basılmış, henüz sürükleme mi kaydırma mı belli değil
    int _pressItem = -1;
    Vector2 _pressPos;
    bool _scrolling;
    int _selected = -1;     // bilgi kartında gösterilen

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

        // Ekranın sol tarafında, yukarıdan aşağı: sağ alttaki yuvalar açıkta kalsın diye sağa taşmaz.
        _panel = new PanelContainer();
        _panel.AddThemeStyleboxOverride("panel", HudArt.PanelBox(20, 0.93f));
        AddChild(_panel);
        _panel.AnchorLeft = _panel.AnchorRight = 0;
        _panel.AnchorTop = 0;
        _panel.AnchorBottom = 1;
        _panel.OffsetLeft = 36;
        _panel.OffsetRight = 36 + 960;
        _panel.OffsetTop = 24;
        _panel.OffsetBottom = -24;
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 10);
        _panel.AddChild(v);
        var head = new HBoxContainer();
        head.AddThemeConstantOverride("separation", 18);
        v.AddChild(head);
        var title = UiKit.Baslik(UiKit.Label(head, "YETENEKLER", UiTheme.FontLarge, HudArt.Gold));
        title.AutowrapMode = TextServer.AutowrapMode.Off;
        title.AddThemeConstantOverride("outline_size", 6);
        title.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.8f));
        _mode = new ModeSwitch(new Vector2(240, 66)) { SizeFlagsVertical = SizeFlags.ShrinkCenter };
        _mode.OnChange = p => SetPvp?.Invoke(p);
        head.AddChild(_mode);
        var hint = UiKit.Label(head, "Dokun: ne işe yarar. Sürükle: sağ alttaki yuvaya koy.",
            UiTheme.FontSmall - 6, UiTheme.TextDim);
        hint.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        hint.HorizontalAlignment = HorizontalAlignment.Right;
        hint.VerticalAlignment = VerticalAlignment.Center;

        _palette = new Control
        {
            CustomMinimumSize = new Vector2(0, ItemSize + RowGap),
            SizeFlagsVertical = SizeFlags.ExpandFill,
            ClipContents = true,
            MouseFilter = MouseFilterEnum.Ignore,
        };
        _palette.Draw += DrawPalette;
        _palette.Resized += () => { ClampScroll(); _palette.QueueRedraw(); };
        v.AddChild(_palette);

        _info = new SkillInfoCard();
        v.AddChild(_info);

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
        _level = level;
        _scroll = 0;
        _selected = -1;
        foreach (var sk in skills)
        {
            var (lockBadge, _) = GameDB.SkillLock(sk, level);
            _items.Add(new PaletteItem
            {
                Action = HudScreen.SkillAction(sk.Id), Icon = HudArt.SkillIcon(sk), Name = sk.Name, Skill = sk,
                Locked = lockBadge != "", Note = lockBadge != "" ? lockBadge : $"{GameDB.SkillMp(sk)} MP",
            });
        }
        _items.Add(new PaletteItem { Action = HudScreen.PotHp, Icon = "iksir_can", Name = "Can İksiri", IsItem = true });
        _items.Add(new PaletteItem { Action = HudScreen.PotMp, Icon = "iksir_mana", Name = "Mana İksiri", IsItem = true });
        // Sahip olunan binekler: yuvaya konunca skill gibi basılıp binilir.
        var ms = NetworkManager.Instance?.Client?.Mounts;
        if (ms != null)
            foreach (var m in GameDB.AllMounts)
                if (ms.Owned.Contains(m.Id))
                    _items.Add(new PaletteItem { Action = HudScreen.MountAction(m.Id), Icon = HudArt.BinekIkonu(m), Name = m.Name, Mount = m, Note = $"Hız ×{m.Speed:0.0#}" });
        // Sahip olunan yardımcılar (peri): yuvaya konunca basılıp çağrılır / gönderilir.
        if (ms != null)
            foreach (var c in GameDB.AllCompanions)
                if (ms.Companions.Contains(c.Id))
                    _items.Add(new PaletteItem { Action = HudScreen.CompanionAction(c.Id), Icon = "peri", Name = c.Name, Companion = c, Note = "Yardımcı" });
        CancelDrag();
        _info.ShowHint();
        _mode.Set(GetPvp?.Invoke() ?? false);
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

    public override void _Notification(int what)
    {
        // Sürüklerken arka plana geçildi: parmağın kalktığı bildirilmeyebilir, o zaman yeni dokunuşlar yok sayılırdı.
        if (what == NotificationApplicationPaused || what == NotificationApplicationFocusOut) CancelDrag();
    }

    void CancelDrag()
    {
        _pressTouch = -1;
        _pressItem = -1;
        _scrolling = false;
        _dragTouch = -1;
        _dragAction = null;
        _dragFrom = -1;
        _hover = -1;
        _ghost?.Set(null, Vector2.Zero, false);
    }

    // ---------------- Çizim ----------------

    int Cols => Mathf.Max(1, (int)((_palette.Size.X - 16 + ItemGap) / (ItemSize + ItemGap)));

    float ContentHeight() => (_items.Count + Cols - 1) / Cols * (ItemSize + RowGap) - RowGap + 40;

    float MaxScroll => Mathf.Max(0, _contentH - _palette.Size.Y);

    void ClampScroll()
    {
        _contentH = ContentHeight();
        _scroll = Mathf.Clamp(_scroll, 0, MaxScroll);
    }

    void DrawPalette()
    {
        ClampScroll();
        int cols = Cols;
        var bar = GetBar?.Invoke();
        var origin = _palette.GetGlobalRect().Position;
        // Sütunları ortala: sağda kaydırma çubuğuna yer kalsın.
        float used = cols * ItemSize + (cols - 1) * ItemGap;
        float left = Mathf.Max(0, (_palette.Size.X - 16 - used) / 2);
        for (int i = 0; i < _items.Count; i++)
        {
            var it = _items[i];
            int cx = i % cols, cy = i / cols;
            var pos = new Vector2(left + cx * (ItemSize + ItemGap), 4 + cy * (ItemSize + RowGap) - _scroll);
            var rect = new Rect2(pos, new Vector2(ItemSize, ItemSize));
            it.Rect = new Rect2(origin + pos, rect.Size);
            _items[i] = it;
            if (pos.Y > _palette.Size.Y || pos.Y + ItemSize + RowGap < 0) continue; // görünmüyor

            var c = rect.GetCenter();
            float r = ItemSize / 2 - 4;
            if (i == _selected)
            {
                _palette.DrawCircle(c, r + 12, new Color(1f, 0.85f, 0.35f, 0.18f));
                _palette.DrawArc(c, r + 9, 0, Mathf.Tau, 56, new Color(1f, 0.88f, 0.4f, 0.95f), 4, true);
            }
            bool dragging = _dragFrom < 0 && _dragAction == it.Action;
            float alpha = dragging ? 0.35f : 1f;
            HudArt.SlotIcon(_palette, it.Icon, c, r, it.Locked, it.IsItem, alpha);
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
            // İsim kısaltılmaz: sığmayan iki satıra iner, altındaki not (MP) da bir satır kayar.
            string isim = IkiSatir(it.Name);
            float ek = isim.Contains('\n') ? 24 : 0;
            HudArt.Text(_palette, isim, c + new Vector2(0, r + 20 + ek / 2), 22, new Color(1f, 0.93f, 0.78f), 5);
            if (!string.IsNullOrEmpty(it.Note))
                HudArt.Text(_palette, it.Note, c + new Vector2(0, r + 46 + ek), 20, it.Locked ? new Color(1f, 0.85f, 0.55f) : new Color(0.75f, 0.88f, 1f), 4);
        }
        // Kaydırma çubuğu: hepsi sığmıyorsa sağda.
        if (MaxScroll > 1)
        {
            float h = _palette.Size.Y, x = _palette.Size.X - 8;
            float th = Mathf.Max(60, h * h / _contentH);
            float ty = (h - th) * _scroll / MaxScroll;
            HudArt.RoundRect(_palette, new Rect2(x - 4, 4, 8, h - 8), new Color(1, 1, 1, 0.08f), 4);
            HudArt.RoundRect(_palette, new Rect2(x - 4, ty, 8, th), new Color(HudArt.Gold, 0.75f), 4);
            // Altta daha var: hafif karartma.
            if (_scroll < MaxScroll - 1)
                for (int k = 0; k < 6; k++)
                    _palette.DrawRect(new Rect2(0, h - 36 + k * 6, x - 10, 6), new Color(0.02f, 0.03f, 0.06f, 0.08f * (k + 1)));
        }
    }

    /// Yuvarlağın altına sığmayan ismi ortasına en yakın boşluktan böler.
    static string IkiSatir(string name)
    {
        if (UiYazi.Kalin.GetStringSize(name, HorizontalAlignment.Left, -1, 22).X <= ItemSize + ItemGap - 8) return name;
        int en = -1;
        for (int i = 0; i < name.Length; i++)
            if (name[i] == ' ' && (en < 0 || Mathf.Abs(i - name.Length / 2) < Mathf.Abs(en - name.Length / 2))) en = i;
        return en < 0 ? name : name[..en] + "\n" + name[(en + 1)..];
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

    bool InPalette(Vector2 global) => _palette.IsVisibleInTree() && _palette.GetGlobalRect().HasPoint(global);

    int ItemAt(Vector2 global)
    {
        if (!InPalette(global)) return -1; // kaydırılıp görünmeyen yuvarlaklar sayılmaz
        for (int i = 0; i < _items.Count; i++)
        {
            var rc = _items[i].Rect;
            // Yuvarlak ve altındaki isim birlikte dokunulabilir.
            var hit = new Rect2(rc.Position - new Vector2(ItemGap / 2, 4), rc.Size + new Vector2(ItemGap, RowGap - 4));
            if (hit.HasPoint(global)) return i;
        }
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
        float slop = 18f * GetViewportRect().Size.Y / 1080f;
        if (e is InputEventScreenTouch t)
        {
            var pos = t.Position;
            if (t.Pressed)
            {
                if (_dragTouch >= 0 || _pressTouch >= 0) return;
                int slot = SlotAt(pos);
                var bar = GetBar?.Invoke();
                if (slot >= 0 && bar != null && slot < bar.Length && bar[slot] != "") StartDrag(t.Index, bar[slot], slot, pos);
                else if (InPalette(pos))
                {
                    // Dokunma mı, kaydırma mı, sürükleme mi: parmak kımıldayınca belli olur.
                    _pressTouch = t.Index;
                    _pressItem = ItemAt(pos);
                    _pressPos = pos;
                    _scrolling = false;
                }
                else return;
                GetViewport().SetInputAsHandled();
            }
            else if (t.Index == _dragTouch)
            {
                Drop(pos);
                GetViewport().SetInputAsHandled();
            }
            else if (t.Index == _pressTouch)
            {
                if (!_scrolling && _pressItem >= 0) Select(_pressItem); // kısa dokunma: bilgi kartı
                _pressTouch = -1;
                _pressItem = -1;
                _scrolling = false;
                GetViewport().SetInputAsHandled();
            }
        }
        else if (e is InputEventScreenDrag d)
        {
            if (d.Index == _dragTouch)
            {
                _dragPos = d.Position;
                _hover = SlotAt(_dragPos);
                _ghost.Set(IconOf(_dragAction), _dragPos, _hover >= 0);
                GetViewport().SetInputAsHandled();
            }
            else if (d.Index == _pressTouch)
            {
                var moved = d.Position - _pressPos;
                if (!_scrolling && moved.Length() > slop)
                {
                    // Dikine çekiş ve kaydırılacak yer var: kaydır. Yoksa yuvarlağı sürükle.
                    bool vertical = Mathf.Abs(moved.Y) > Mathf.Abs(moved.X) * 1.2f;
                    if ((vertical && MaxScroll > 1) || _pressItem < 0) _scrolling = true;
                    else
                    {
                        int item = _pressItem;
                        _pressTouch = -1;
                        _pressItem = -1;
                        Select(item);
                        StartDrag(d.Index, _items[item].Action, -1, d.Position);
                        GetViewport().SetInputAsHandled();
                        return;
                    }
                }
                if (_scrolling)
                {
                    _scroll = Mathf.Clamp(_scroll - d.Relative.Y, 0, MaxScroll);
                    _palette.QueueRedraw();
                }
                GetViewport().SetInputAsHandled();
            }
        }
        else if (e is InputEventMouseButton mb && mb.Pressed && InPalette(mb.Position) &&
                 (mb.ButtonIndex == MouseButton.WheelUp || mb.ButtonIndex == MouseButton.WheelDown))
        {
            _scroll = Mathf.Clamp(_scroll + (mb.ButtonIndex == MouseButton.WheelDown ? 80 : -80), 0, MaxScroll);
            _palette.QueueRedraw();
            GetViewport().SetInputAsHandled();
        }
    }

    /// Palettedeki bir içeriği seç: bilgi kartında göster.
    void Select(int i)
    {
        if (i < 0 || i >= _items.Count) return;
        _selected = i;
        var it = _items[i];
        if (it.Skill != null) _info.ShowSkill(it.Skill, _level, it.Icon);
        else if (it.Mount != null) _info.ShowMount(it.Mount);
        else if (it.Companion != null) _info.ShowCompanion(it.Companion);
        else _info.ShowPotion(it.Action == HudScreen.PotHp, it.Icon);
        _palette.QueueRedraw();
    }

    /// Otomatik test için: palettedeki içeriğe dokunmuş gibi seç.
    public void SelectAction(string action)
    {
        for (int i = 0; i < _items.Count; i++)
            if (_items[i].Action == action) Select(i);
    }

    /// Otomatik test için: paleti en alta kaydır (true) ya da en üste.
    public void ScrollTo(bool bottom)
    {
        ClampScroll();
        _scroll = bottom ? MaxScroll : 0;
        _palette.QueueRedraw();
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

    public void Refresh()
    {
        _palette?.QueueRedraw();
        _mode?.Set(GetPvp?.Invoke() ?? false);
    }

    /// Otomatik test için: başlıktaki Normal / PvP seçimi.
    public ModeSwitch ModeButton => _mode;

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
        HudArt.SlotIcon(this, _icon, c, r, false, false);
        DrawArc(c, r + 8, 0, Mathf.Tau, 48, _over ? new Color(0.5f, 1f, 0.5f) : new Color(HudArt.Gold, 0.6f), 4, true);
    }
}

/// Yetenekler penceresinin altındaki bilgi kartı: dokunulan skill'in (iksirin, bineğin) ne işe yaradığı.
public partial class SkillInfoCard : PanelContainer
{
    Label _name, _meta, _desc;
    SkillIconView _icon;

    public override void _Ready()
    {
        CustomMinimumSize = new Vector2(0, 196);
        AddThemeStyleboxOverride("panel", UiTheme.Box(new Color(0.05f, 0.06f, 0.1f, 0.85f), 16));
        var h = new HBoxContainer();
        h.AddThemeConstantOverride("separation", 20);
        AddChild(h);
        _icon = new SkillIconView { CustomMinimumSize = new Vector2(120, 120), SizeFlagsVertical = SizeFlags.ShrinkCenter };
        h.AddChild(_icon);
        var v = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        v.AddThemeConstantOverride("separation", 4);
        h.AddChild(v);
        _name = UiKit.Label(v, "", UiTheme.FontNormal, HudArt.Gold);
        _meta = UiKit.Label(v, "", UiTheme.FontSmall - 6, new Color(0.75f, 0.88f, 1f));
        _meta.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _desc = UiKit.Label(v, "", UiTheme.FontSmall - 3, UiTheme.Text);
        _desc.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        ShowHint();
    }

    public void ShowHint()
    {
        if (_name == null) return;
        _icon.Set("yetenek", false, false);
        _name.Text = "Bir yeteneğe dokun";
        _meta.Text = "";
        _desc.Text = "Ne işe yaradığı, MP'si, bekleme süresi ve menzili burada yazar. " +
            "Yuvaya koymak için sürükleyip sağ alttaki yuvaya bırak; yuvadakini dışarı sürüklersen yuva boşalır.";
        _desc.AddThemeColorOverride("font_color", UiTheme.TextDim);
    }

    public void ShowSkill(SkillDef sk, int level, string icon)
    {
        var (lockBadge, lockText) = GameDB.SkillLock(sk, level);
        _icon.Set(icon, lockBadge != "", false);
        _name.Text = sk.Name;
        var parts = new List<string> { SkillArt.Has(sk) ? SkillArt.TypeName(sk.IconType) : KindName(sk.Kind) };
        string el = ElementName(sk.Element);
        if (el != "") parts.Add(el);
        if (sk.Multiplier > 0) parts.Add(SkillArt.EffectLine(sk) + (sk.PowerTier > 0 ? $" (güç: {SkillArt.TierName(sk.PowerTier)})" : ""));
        parts.Add(AreaText(sk));
        if (sk.Target != "kendi" && sk.Area != "kendi_cevresi" && sk.Range > 0) parts.Add($"Menzil {sk.Range:0.#} m");
        if (sk.Mp > 0) parts.Add($"{GameDB.SkillMp(sk)} MP");
        if (sk.CooldownMs > 0) parts.Add($"Bekleme {sk.CooldownMs / 1000f:0.#} sn");
        parts.Add(level < sk.Level ? $"Seviye {sk.Level}'de açılır" : $"Seviye {sk.Level}");
        if (level >= sk.Level && lockText != "") parts.Add(lockText);
        _meta.Text = string.Join("  ·  ", parts);
        string d = string.IsNullOrEmpty(sk.Description) ? "" : sk.Description;
        if (sk.Area == "yer" || sk.Target == "yer")
            d += $"\nKullanış: skill'e bas, yere çıkan daireyi parmağınla istediğin yere sürükle, atmak için tekrar bas. " +
                 $"Daire {sk.Range:0} m'den uzaktaysa kırmızı olur ve atılmaz.";
        _desc.Text = d.Trim();
        _desc.AddThemeColorOverride("font_color", UiTheme.Text);
    }

    public void ShowPotion(bool hp, string icon)
    {
        int n = PlayerCombat.Instance?.PotionCount(hp) ?? 0;
        _icon.Set(icon, false, true);
        _name.Text = hp ? "Can İksiri" : "Mana İksiri";
        _meta.Text = $"Çantanda {n} adet";
        _desc.Text = hp ? "Basınca eksilen canına en uygun can iksirini içersin; canın hemen dolar."
                        : "Basınca eksilen MP'ne en uygun mana iksirini içersin; MP'n hemen dolar.";
        _desc.AddThemeColorOverride("font_color", UiTheme.Text);
    }

    public void ShowCompanion(CompanionDef c)
    {
        _icon.Set("peri", false, false);
        _name.Text = c.Name;
        _meta.Text = $"Yardımcı  ·  Sandık toplar ({c.PickupRange:0} m)";
        string d = string.IsNullOrEmpty(c.Description) ? "" : c.Description + "\n";
        _desc.Text = d + "Yuvaya koyunca basıp çağırırsın, tekrar basınca gönderirsin.";
        _desc.AddThemeColorOverride("font_color", UiTheme.Text);
    }

    public void ShowMount(MountDef m)
    {
        _icon.Set("binek", false, false);
        _name.Text = m.Name;
        _meta.Text = $"Binek  ·  Hız ×{m.Speed:0.0#}";
        string d = string.IsNullOrEmpty(m.Description) ? "" : m.Description + "\n";
        _desc.Text = d + "Yuvaya koyunca basıp binersin, tekrar basınca inersin. Dövüşteyken binilmez.";
        _desc.AddThemeColorOverride("font_color", UiTheme.Text);
    }

    static string KindName(string kind) => kind switch
    {
        "hasar" => "Hasar",
        "iyilestirme" => "İyileştirme",
        "guclendirme" => "Güçlendirme",
        "zayiflatma" => "Zayıflatma",
        "hareket" => "Hareket",
        "diriltme" => "Diriltme",
        _ => "Yetenek",
    };

    static string ElementName(string el) => el switch
    {
        "alev" => "Alev büyüsü",
        "buz" => "Buz büyüsü",
        "yildirim" => "Yıldırım büyüsü",
        _ => "",
    };

    static string AreaText(SkillDef sk) => sk.Area switch
    {
        "kendi_cevresi" => $"Çevrendeki {sk.Radius:0.#} m",
        "hedef_cevresi" => $"Hedefin {sk.Radius:0.#} m çevresi",
        "yer" => $"Yere atılır: {sk.Radius:0.#} m daire",
        _ => sk.Target switch
        {
            "kendi" => "Kendine",
            "dost" => "Dost oyuncuya ya da kendine",
            "olu_dost" => "Ölmüş dost oyuncuya",
            _ => "Tek hedef",
        },
    };
}

/// Kartın solundaki yuvarlak ikon.
public partial class SkillIconView : Control
{
    string _key = "";
    bool _locked, _item;

    public void Set(string key, bool locked, bool item)
    {
        _key = key;
        _locked = locked;
        _item = item;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var c = Size / 2;
        float r = Mathf.Min(Size.X, Size.Y) / 2 - 4;
        HudArt.SlotIcon(this, _key, c, r, _locked, _item);
    }
}
