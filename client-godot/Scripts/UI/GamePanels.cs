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

    readonly List<Action> _unsubscribe = new List<Action>();

    /// Ağ olayına abone olur: Listen(c => c.OnX += h, c => c.OnX -= h). Pencere bellekten silinince (QueueFree)
    /// abonelik kendiliğinden bırakılır; böylece GameClient silinmiş pencereyi çağırıp hata vermez.
    protected void Listen(Action<GameClient> add, Action<GameClient> remove)
    {
        var c = Client;
        add(c);
        _unsubscribe.Add(() => remove(c));
    }

    public override void _Notification(int what)
    {
        if (what != NotificationPredelete) return;
        foreach (var u in _unsubscribe) u();
        _unsubscribe.Clear();
    }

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
        if (!Visible || !CanClose()) return;
        Visible = false;
        Closed?.Invoke();
    }

    public abstract void Refresh();

    /// false dönerse pencere kapanmaz (ör. Demirci'de yükseltme animasyonu sürerken).
    protected virtual bool CanClose() => true;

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
    protected HBoxContainer Row(Control list, string itemId, int count, string extra, int plus = 0)
    {
        var row = new HBoxContainer();
        list.AddChild(row);
        var it = GameDB.Item(itemId);
        var icon = GameDB.ItemIcon(itemId);
        if (icon != null)
        {
            var box = new Panel { CustomMinimumSize = new Vector2(84, 84), MouseFilter = MouseFilterEnum.Ignore, SizeFlagsVertical = SizeFlags.ShrinkCenter };
            var frame = it != null && it.Unique ? GameDB.UniqueColor : it != null && it.Rare ? GameDB.RareColor : new Color(0.42f, 0.4f, 0.46f);
            var sb = new StyleBoxFlat { BgColor = new Color(0.09f, 0.085f, 0.11f), BorderColor = frame };
            sb.SetBorderWidthAll(it != null && (it.Rare || it.Unique) ? 3 : 2);
            sb.SetCornerRadiusAll(6);
            box.AddThemeStyleboxOverride("panel", sb);
            box.AddChild(UiKit.Fill(new TextureRect
            {
                Texture = icon, ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
                StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore,
            }));
            if (it != null && it.Classes.Count > 0 && it.Classes.Count < 4)
                box.AddChild(UiKit.Fill(new SinifKosesi { Item = it }));
            row.AddChild(box);
        }
        var name = new RichTextLabel
        {
            BbcodeEnabled = true, FitContent = true, ScrollActive = false,
            SizeFlagsHorizontal = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore,
            AutowrapMode = TextServer.AutowrapMode.Off,
        };
        name.AddThemeFontSizeOverride("normal_font_size", UiTheme.FontSmall + 2);
        name.Text = GameDB.ColoredName(itemId, plus) +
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

/// Eşya kutusunun sol alt köşesinde giyebilecek sınıfların simgeleri (listelerdeki küçük kutular için).
public partial class SinifKosesi : Control
{
    public ItemDef Item;
    public SinifKosesi() { MouseFilter = MouseFilterEnum.Ignore; }
    public override void _Draw() => Simge.EsyaSiniflari(this, Item, new Rect2(Vector2.Zero, Size).Grow(-3));
}

/// Envanterde/takılı bir yuvayı gösteren kare buton.
public partial class ItemSlot : Button
{
    public string ItemId;
    public int Count;
    public int Plus;
    public string EmptyText = "";
    /// 0'dan büyükse bu kare Gold'u gösterir (sandıkta ilk kare).
    public long Gold;

    // ---- Sürükle bırak (bkz. SlotDrag) ----
    /// Kare hangi ızgaraya ait ("canta", "banka", "takili"); boş değilse sürüklenen eşya buraya bırakılabilir.
    public string Group;
    /// Izgaradaki yuva numarası.
    public int Index;
    /// Basılı tutunca eşya sürüklenebilir mi.
    public bool Draggable;
    /// Sürükleme bitince (kaynak, bırakılan kare ya da null) çağrılır.
    public Action<ItemSlot, ItemSlot> OnDrop;
    /// Kısa dokunuş (basılı tutup sürüklemeye geçince gelmez). Pressed yerine bunu kullan.
    public event Action Tapped;

    public static readonly List<ItemSlot> DropTargets = new List<ItemSlot>();
    const double HoldSeconds = 0.3;
    bool _holding, _suppressTap;
    double _holdT;
    Vector2 _downAt;

    public ItemSlot(float size)
    {
        CustomMinimumSize = new Vector2(size, size);
        FocusMode = FocusModeEnum.None;
        ClipText = true;
        Pressed += () =>
        {
            if (_suppressTap) { _suppressTap = false; return; }
            Tapped?.Invoke();
        };
    }

    public override void _EnterTree() { if (Group != null) DropTargets.Add(this); }
    public override void _ExitTree() => DropTargets.Remove(this);

    public override void _GuiInput(InputEvent e)
    {
        if (e is InputEventMouseButton mb && mb.ButtonIndex == MouseButton.Left)
        {
            if (mb.Pressed)
            {
                _suppressTap = false;
                _holding = Draggable && !string.IsNullOrEmpty(ItemId) && SlotDrag.Instance != null;
                _holdT = 0;
                _downAt = mb.GlobalPosition;
            }
            else _holding = false;
        }
        else if (e is InputEventMouseMotion mm && _holding && mm.GlobalPosition.DistanceTo(_downAt) > 24)
            _holding = false; // kaydırıyor, sürüklemiyor
    }

    public override void _Process(double delta)
    {
        if (!_holding) return;
        _holdT += delta;
        if (_holdT < HoldSeconds) return;
        _holding = false;
        _suppressTap = true;
        SlotDrag.Instance?.Begin(this, _downAt);
    }

    /// Kare ekranda gerçekten görünüyor mu ve nokta üstünde mi (kaydırma alanının dışında kalan kısım sayılmaz).
    public bool Hit(Vector2 globalPoint)
    {
        if (!IsVisibleInTree() || !GetGlobalRect().HasPoint(globalPoint)) return false;
        for (var n = GetParent(); n != null; n = n.GetParent())
            if (n is ScrollContainer sc && !sc.GetGlobalRect().HasPoint(globalPoint)) return false;
        return true;
    }

    public ItemSlot() : this(120) { }

    public void Set(string itemId, int count, int plus = 0)
    {
        ItemId = itemId;
        Count = count;
        Plus = plus;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var r = new Rect2(Vector2.Zero, Size);
        var font = GetThemeDefaultFont();
        if (Gold > 0)
        {
            DrawGold(font);
            return;
        }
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
        var icon = GameDB.ItemIcon(ItemId);
        if (icon != null)
        {
            DrawIconSlot(inner, it, icon, font);
            DrawUnmet(inner, it);
            return;
        }
        DrawRect(inner, col.Darkened(0.55f));
        DrawRect(inner, col, false, it != null && (it.Rare || it.Unique) ? 5 : 3);
        if (it != null && it.Unique) DrawRect(inner.Grow(-6), GameDB.UniqueColor, false, 2);
        // Ad (en fazla iki satır) ortada, adet sağ altta.
        int fs = (int)(Size.Y * 0.15f);
        var lines = WrapName(font, GameDB.ItemName(ItemId), fs, Size.X - 22);
        float y = Size.Y * 0.47f - (lines.Count - 1) * fs * 0.55f;
        foreach (var line in lines)
        {
            float w = font.GetStringSize(line, HorizontalAlignment.Left, -1, fs).X;
            DrawString(font, new Vector2((Size.X - w) / 2, y), line, HorizontalAlignment.Left, -1, fs, GameDB.NameColor(it));
            y += fs * 1.1f;
        }
        if (Plus > 0)
        {
            int fp = (int)(Size.Y * 0.2f);
            DrawString(font, new Vector2(14, 14 + fp * 0.8f), $"+{Plus}", HorizontalAlignment.Left, -1, fp,
                Plus >= 7 ? GameDB.UniqueColor : new Color(1f, 0.92f, 0.6f));
        }
        if (Count > 1)
        {
            string c = Count.ToString();
            int fc = (int)(Size.Y * 0.2f);
            float cw = font.GetStringSize(c, HorizontalAlignment.Left, -1, fc).X;
            DrawString(font, new Vector2(Size.X - cw - 12, Size.Y - 14), c, HorizontalAlignment.Left, -1, fc, new Color(1f, 0.92f, 0.6f));
        }
        Simge.EsyaSiniflari(this, it, inner);
        DrawUnmet(inner, it);
    }

    /// Stat şartı tutmayan silah: kırmızı örtü ve kırmızı çerçeve (takılamaz; takılıysa saldırısı sayılmaz).
    void DrawUnmet(Rect2 inner, ItemDef it)
    {
        if (GameDB.MeetsStatReq(it)) return;
        DrawRect(inner, new Color(0.85f, 0.1f, 0.1f, 0.28f));
        DrawRect(inner, new Color(1f, 0.3f, 0.3f), false, 3);
    }
    /// İkonlu kare: koyu zemin, nadirlik renginde çerçeve, ortada ikon; artı sol üstte, adet sağ altta.
    void DrawIconSlot(Rect2 inner, ItemDef it, Texture2D icon, Font font)
    {
        bool rare = it != null && it.Rare, unique = it != null && it.Unique;
        var frame = unique ? GameDB.UniqueColor : rare ? GameDB.RareColor : new Color(0.42f, 0.4f, 0.46f);
        DrawRect(inner, new Color(0.09f, 0.085f, 0.11f));
        // Nadir/unique eşyada içe doğru hafif renkli parıltı.
        if (rare || unique)
            for (int i = 0; i < 4; i++)
                DrawRect(inner.Grow(-2 - i * 4), new Color(frame, 0.10f - i * 0.02f), false, 4);
        var area = inner.Grow(-Size.X * 0.04f);
        DrawTextureRect(icon, area, false);
        DrawRect(inner, frame, false, rare || unique ? 4 : 2);
        if (unique) DrawRect(inner.Grow(-5), new Color(GameDB.UniqueColor, 0.55f), false, 1.5f);
        Simge.EsyaSiniflari(this, it, inner);
        if (Plus > 0)
            ShadowText(font, $"+{Plus}", new Vector2(14, 14 + Size.Y * 0.16f), (int)(Size.Y * 0.2f),
                Plus >= 7 ? GameDB.UniqueColor : new Color(1f, 0.92f, 0.6f), false);
        if (Count > 1)
            ShadowText(font, Count.ToString(), new Vector2(Size.X - 12, Size.Y - 14), (int)(Size.Y * 0.2f),
                new Color(1f, 0.95f, 0.75f), true);
    }

    void ShadowText(Font font, string t, Vector2 pos, int fs, Color col, bool alignRight)
    {
        if (alignRight) pos.X -= font.GetStringSize(t, HorizontalAlignment.Left, -1, fs).X;
        DrawStringOutline(font, pos, t, HorizontalAlignment.Left, -1, fs, Mathf.Max(4, fs / 5), new Color(0, 0, 0, 0.9f));
        DrawString(font, pos, t, HorizontalAlignment.Left, -1, fs, col);
    }

    void DrawGold(Font font)
    {
        var gold = new Color(0.95f, 0.76f, 0.25f);
        var inner = new Rect2(Vector2.Zero, Size).Grow(-8);
        DrawRect(inner, new Color(0.22f, 0.17f, 0.05f));
        DrawRect(inner, gold, false, 3);
        // Üç üst üste para.
        float r = Size.X * 0.13f;
        var c = new Vector2(Size.X / 2, Size.Y * 0.42f);
        for (int i = 2; i >= 0; i--)
        {
            var cc = c + new Vector2((i - 1) * r * 0.9f, i == 1 ? -r * 0.5f : 0);
            DrawCircle(cc, r, gold.Darkened(0.35f));
            DrawCircle(cc, r * 0.8f, gold);
        }
        string t = Gold.ToString("N0", new System.Globalization.CultureInfo("tr-TR"));
        int fs = (int)(Size.Y * (t.Length > 6 ? 0.15f : 0.19f));
        float w = font.GetStringSize(t, HorizontalAlignment.Left, -1, fs).X;
        DrawString(font, new Vector2((Size.X - w) / 2, Size.Y - 16), t, HorizontalAlignment.Left, -1, fs, new Color(1f, 0.92f, 0.6f));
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
    TextureRect _icon;
    HBoxContainer _buttons;
    // Adet seçimi (ShowCount): yığılan eşyayı tüccardan alırken.
    VBoxContainer _countBox;
    LineEdit _countEdit;
    RichTextLabel _total;
    Button _buyBtn;
    int _count, _countMax;
    long _unit, _have;
    string _currency;
    Action<int> _onBuy;

    public ItemPopup()
    {
        CustomMinimumSize = new Vector2(900, 0);
        AddThemeStyleboxOverride("panel", UiTheme.Box(UiTheme.PanelLight, 24));
        var v = new VBoxContainer();
        AddChild(v);
        var top = new HBoxContainer();
        top.AddThemeConstantOverride("separation", 16);
        v.AddChild(top);
        _icon = new TextureRect
        {
            CustomMinimumSize = new Vector2(128, 128), ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered, MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsVertical = SizeFlags.ShrinkBegin,
        };
        top.AddChild(_icon);
        _text = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = MouseFilterEnum.Ignore, SizeFlagsHorizontal = SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(720, 0) };
        _text.AddThemeFontSizeOverride("normal_font_size", UiTheme.FontSmall);
        _text.AddThemeFontSizeOverride("bold_font_size", UiTheme.FontNormal);
        top.AddChild(_text);
        BuildCountBox(v);
        _buttons = new HBoxContainer();
        _buttons.AddThemeConstantOverride("separation", 10);
        v.AddChild(_buttons);
        Visible = false;
    }

    void BuildCountBox(VBoxContainer v)
    {
        _countBox = new VBoxContainer { Visible = false };
        _countBox.AddThemeConstantOverride("separation", 8);
        v.AddChild(_countBox);
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        _countBox.AddChild(row);
        var lbl = UiKit.Label(row, "Adet", UiTheme.FontSmall);
        lbl.AutowrapMode = TextServer.AutowrapMode.Off;
        lbl.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        UiKit.Button(row, "−", () => SetCount(_count - 1), UiTheme.Button, UiTheme.FontNormal, 76).CustomMinimumSize = new Vector2(84, 76);
        _countEdit = UiKit.Input(row, "1", 4, false, UiTheme.FontNormal, 76);
        _countEdit.CustomMinimumSize = new Vector2(150, 76);
        _countEdit.Alignment = HorizontalAlignment.Center;
        _countEdit.VirtualKeyboardType = LineEdit.VirtualKeyboardTypeEnum.Number;
        _countEdit.TextChanged += t =>
        {
            int.TryParse(t.Trim(), out int n);
            _count = Mathf.Clamp(n, 0, _countMax);
            UpdateTotal();
        };
        _countEdit.FocusExited += () => SetCount(_count);
        UiKit.Button(row, "+", () => SetCount(_count + 1), UiTheme.Button, UiTheme.FontNormal, 76).CustomMinimumSize = new Vector2(84, 76);
        foreach (int q in new[] { 10, 50, 100 })
        {
            int qq = q;
            var b = UiKit.Button(row, q.ToString(), () => SetCount(qq), UiTheme.Button, UiTheme.FontSmall, 76);
            b.CustomMinimumSize = new Vector2(96, 76);
        }
        UiKit.Button(row, "En çok", () => SetCount(MaxAffordable()), UiTheme.Button, UiTheme.FontSmall, 76).CustomMinimumSize = new Vector2(150, 76);
        _total = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = MouseFilterEnum.Ignore, CustomMinimumSize = new Vector2(850, 0) };
        _total.AddThemeFontSizeOverride("normal_font_size", UiTheme.FontSmall);
        _countBox.AddChild(_total);
    }

    int MaxAffordable() => _unit <= 0 ? _countMax : (int)Math.Clamp(_have / _unit, 1, _countMax);

    void SetCount(int n)
    {
        _count = Mathf.Clamp(n, 1, _countMax);
        _countEdit.Text = _count.ToString();
        UpdateTotal();
    }

    static readonly System.Globalization.CultureInfo Tr = new System.Globalization.CultureInfo("tr-TR");

    void UpdateTotal()
    {
        long total = _unit * _count;
        bool ok = _count >= 1 && total <= _have;
        _total.Text = $"[color=#e0a838]Toplam: {total.ToString("N0", Tr)} {_currency}[/color]" +
                      $"[color=#a0a4ad]  (tanesi {_unit.ToString("N0", Tr)} · elinde {_have.ToString("N0", Tr)})[/color]" +
                      (total > _have ? $"  [color=#ff6b6b]{_currency} yetmiyor[/color]" : "");
        if (_buyBtn != null)
        {
            _buyBtn.Text = _count >= 1 ? $"{_count} Al" : "Al";
            _buyBtn.Disabled = !ok;
        }
    }

    /// Yığılan eşyayı alırken adet sorar: adet kutusu (−/+, 10/50/100, en çok), canlı toplam fiyat ve "N Al".
    /// unit: tanesinin fiyatı, have: elindeki para/puan, currency: "Gold" ya da "puan", max: bir seferde en çok.
    public void ShowCount(string itemId, long unit, long have, string currency, int max, Action<int> buy, string footer = null)
    {
        Show(itemId, 1, Array.Empty<(string, Action)>(), 0, footer ?? "", false);
        (_unit, _have, _currency, _countMax, _onBuy) = (unit, have, currency, Math.Max(1, max), buy);
        _countBox.Visible = true;
        // "Vazgeç"in önüne "Al" düğmesi.
        _buyBtn = UiKit.Button(_buttons, "Al", () =>
        {
            if (_count < 1) return;
            Visible = false;
            _onBuy?.Invoke(_count);
        }, UiTheme.AccentDark, UiTheme.FontSmall, 76);
        _buyBtn.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _buttons.MoveChild(_buyBtn, 0);
        SetCount(1);
        ResetSize();
    }

    /// footer: kartın altına eklenecek satır (ör. dükkânda fiyat). Verilmezse tüccara satış fiyatı yazılır.
    public void Show(string itemId, int count, IEnumerable<(string, Action)> actions, int plus = 0, string footer = null, bool compare = true)
    {
        var it = GameDB.Item(itemId);
        _icon.Texture = GameDB.ItemIcon(itemId);
        _icon.Visible = _icon.Texture != null;
        string cmp = compare ? GameDB.CompareEquipped(it, plus) : "";
        footer ??= it != null && it.SellPrice > 0 ? $"[color=#a0a4ad]Tüccara satış: {GameDB.SellPrice(it, plus)} Gold[/color]" : "";
        _text.Text = $"[b]{GameDB.ColoredName(itemId, plus)}[/b]" +
                     (count > 1 ? $"  x{count}" : "") + "\n" + GameDB.Describe(it, plus) +
                     (cmp != "" ? "\n" + cmp : "") + (footer != "" ? "\n" + footer : "");
        foreach (var c in _buttons.GetChildren()) { _buttons.RemoveChild(c); c.QueueFree(); }
        _countBox.Visible = false;
        _buyBtn = null;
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
    EquipDoll _doll;
    readonly List<ItemSlot> _slots = new List<ItemSlot>();
    GridContainer _grid;
    Label _gold;

    public InventoryWindow() : base("Çanta", new Vector2(1500, 860))
    {
        var h = new HBoxContainer();
        h.AddThemeConstantOverride("separation", 30);
        h.SizeFlagsVertical = SizeFlags.ExpandFill;
        Body.AddChild(h);

        // Sol: takılı eşyalar, karakter penceresindekiyle aynı düzen (ortada karakter, yuvalar krokiye göre: EquipDoll).
        var left = new VBoxContainer();
        h.AddChild(left);
        _doll = new EquipDoll(500);
        left.AddChild(_doll);
        _gold = UiKit.Label(left, "", UiTheme.FontNormal, UiTheme.Accent);
        // Çöp kutusu: tüccara gidemeyen oyuncu eşyayı buraya sürükleyip çantasından siler (onay sorulur).
        // Gold'un altında durur; çanta ızgarasının hemen altında olsaydı sürüklerken ızgara kendiliğinden kayardı.
        var bottom = new HBoxContainer();
        bottom.AddThemeConstantOverride("separation", 16);
        left.AddChild(bottom);
        var trash = new TrashSlot(104);
        trash.Tapped += () => GameUI.Instance?.Toast("Silmek istediğin eşyayı basılı tutup çöp kutusuna sürükle.");
        bottom.AddChild(trash);
        trash.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        var hint = UiKit.Label(bottom, "Eşyayı silmek için basılı tutup\nçöp kutusuna sürükle (geri alınamaz)", UiTheme.FontSmall - 2, UiTheme.TextDim);
        hint.AutowrapMode = TextServer.AutowrapMode.Off;
        hint.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        // İkon lisansı (CC BY 3.0) yazar adı ister; ayrıntı: Esya/KAYNAKLAR.md.
        left.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        var credit = UiKit.Label(left, "Eşya ikonları: Lorc, Delapouite, Skoll, Lucas, DarkZaitzev, Caro Asercion, Sbed, Willdabeast, Sparker, Kier Heyl — game-icons.net, CC BY 3.0",
            UiTheme.FontSmall - 8, new Color(UiTheme.TextDim, 0.6f));
        credit.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        credit.CustomMinimumSize = new Vector2(540, 0);

        // Sağ: çanta yuvaları.
        var right = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        h.AddChild(right);
        UiKit.Label(right, "Çanta (dokun: kullan / tak / sat · basılı tut ve sürükle: yerini değiştir)", UiTheme.FontSmall, UiTheme.TextDim);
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
            int idx = _slots.Count;
            var slot = new ItemSlot(118) { Group = "canta", Index = idx, Draggable = true, OnDrop = Dropped };
            slot.Tapped += () => SlotPressed(idx);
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
        if (inv != null)
        {
            foreach (var st in inv.Items)
                if (st.Slot >= 0 && st.Slot < _slots.Count) _slots[st.Slot].Set(st.ItemId, st.Count, st.Plus);
        }
        _doll.Refresh();
        _gold.Text = Gold(Client.Me?.Gold ?? 0);
    }

    public void SlotPressed(int idx)
    {
        var s = _slots[idx];
        if (string.IsNullOrEmpty(s.ItemId)) return;
        var it = GameDB.Item(s.ItemId);
        var acts = new List<(string, Action)>();
        if (it != null && it.Type == "iksir") acts.Add(("Kullan", () => Client.UseItem(idx)));
        // Kutular çantadan açılmaz: Hazinedar'a götürülür (TreasuryWindow).
        else if (it != null && it.Type == "binek") acts.Add(("Bineği Öğren", () => Client.UseItem(idx)));
        else if (it != null && it.Type == "sc") acts.Add(("Oku (10 dk buff)", () => Client.UseItem(idx)));
        else if (it != null && it.EquipSlot != EquipSlot.EquipNone) acts.Add(("Tak", () => Client.UseItem(idx)));
        bool nearShop = PlayerCombat.Instance?.NearNpc("tuccar") ?? false;
        if (nearShop && it != null && it.SellPrice > 0)
        {
            int count = s.Count;
            acts.Add(("Tüccara Sat", () => Client.ShopSell(idx, count)));
        }
        // Pazar her yerden açılır (Menü → Pazar); tezgâh şehrin pazar meydanında kurulur.
        if (OnSellToMarket != null) acts.Add(("Pazara Koy", () => OnSellToMarket(idx)));
        bool nearSmith = PlayerCombat.Instance?.NearNpc("demirci") ?? false;
        if (nearSmith && GameDB.Upgradable(it)) acts.Add(("Yükselt", () => GameUI.Instance?.Hud?.OpenSmith(idx)));
        else if (nearSmith && GameDB.Mergeable(it) && s.Plus < GameDB.MergeMax(it)) acts.Add(("Birleştir", () => GameUI.Instance?.Hud?.OpenSmith(idx)));
        acts.Add(("Sil", () => AskDelete(idx)));
        Popup.Show(s.ItemId, s.Count, acts, s.Plus);
    }

    /// Eşyayı silmeden önce sorar; silinen eşya geri gelmez. Nadir, unique ya da artılı eşyada ayrıca uyarır.
    void AskDelete(int idx)
    {
        if (idx < 0 || idx >= _slots.Count) return;
        var s = _slots[idx];
        if (string.IsNullOrEmpty(s.ItemId)) return;
        string id = s.ItemId;
        int count = s.Count, plus = s.Plus;
        var it = GameDB.Item(id);
        string name = (count > 1 ? $"{count} × " : "") + GameDB.ItemName(id, plus);
        string body = $"{name} çantandan kalıcı olarak silinsin mi?\nSilinen eşya geri gelmez.";
        if (it != null && (it.Unique || it.Rare || plus > 0))
            body += it.Unique ? "\nDİKKAT: Bu eşya unique!" : it.Rare ? "\nDİKKAT: Bu eşya nadir!" : $"\nDİKKAT: Bu eşya +{plus} yükseltilmiş!";
        GameUI.Instance?.ShowConfirm("Eşyayı Sil", body, "Sil", () =>
        {
            // Onay beklerken yuva değiştiyse (sürüklendi, kullanıldı) yanlış eşyayı silme.
            var now = _slots[idx];
            if (now.ItemId != id || now.Plus != plus) return;
            Client.DeleteItem(idx, count);
        });
    }

    /// Çantadaki eşya sürüklenip bırakıldı: başka yuvaya (yer değiştir), takılı eşya yuvasına (tak) ya da çöp kutusuna (sil).
    void Dropped(ItemSlot src, ItemSlot to)
    {
        if (to == null || to == src) return;
        if (to.Group == TrashSlot.GroupName) AskDelete(src.Index);
        else if (to.Group == "canta") Client.MoveItem(src.Index, to.Index);
        else if (to.Group == "takili")
        {
            var it = GameDB.Item(src.ItemId);
            if (it != null && it.EquipSlot != EquipSlot.EquipNone) Client.UseItem(src.Index);
        }
    }
}

/// Çantanın altındaki çöp kutusu: eşya bırakılabilen bir kare (Group = "sil"), kendisi eşya tutmaz.
public partial class TrashSlot : ItemSlot
{
    public const string GroupName = "sil";

    public TrashSlot(float size) : base(size)
    {
        Group = GroupName;
        TooltipText = "Eşyayı sürükleyip bırak: sil";
    }

    public override void _Draw()
    {
        var r = new Rect2(Vector2.Zero, Size).Grow(-8);
        var red = new Color(0.86f, 0.3f, 0.26f);
        bool hover = SlotDrag.Active;
        DrawRect(r, new Color(0.16f, 0.06f, 0.06f, hover ? 0.95f : 0.8f));
        DrawRect(r, hover ? red.Lightened(0.2f) : red.Darkened(0.2f), false, hover ? 4 : 3);
        // Çöp kutusu: kapak, sap ve çizgili gövde.
        var col = hover ? red.Lightened(0.35f) : red;
        float w = r.Size.X, h = r.Size.Y, cx = r.Position.X + w / 2;
        float top = r.Position.Y + h * 0.2f, lidY = top + h * 0.08f;
        float th = Mathf.Max(3, w * 0.045f);
        DrawRect(new Rect2(cx - w * 0.1f, top, w * 0.2f, h * 0.06f), col, false, th * 0.7f);
        DrawLine(new Vector2(cx - w * 0.3f, lidY), new Vector2(cx + w * 0.3f, lidY), col, th);
        float bt = lidY + h * 0.06f, bb = r.Position.Y + h * 0.82f;
        var body = new[]
        {
            new Vector2(cx - w * 0.23f, bt), new Vector2(cx + w * 0.23f, bt),
            new Vector2(cx + w * 0.18f, bb), new Vector2(cx - w * 0.18f, bb), new Vector2(cx - w * 0.23f, bt),
        };
        DrawPolyline(body, col, th);
        for (int i = -1; i <= 1; i++)
            DrawLine(new Vector2(cx + i * w * 0.09f, bt + h * 0.08f), new Vector2(cx + i * w * 0.075f, bb - h * 0.08f), col, th * 0.7f);
    }

    public override void _Process(double delta)
    {
        base._Process(delta);
        // Sürükleme başlayıp bitince kutu parlasın/sönsün.
        bool a = SlotDrag.Active;
        if (a != _wasActive) { _wasActive = a; QueueRedraw(); }
    }
    bool _wasActive;
}

// ---------------------------------------------------------------- Karakter (statlar)

/// Karakter penceresi: üstte ad/sınıf/seviye, XP ve Gold; en solda ekipman (ortada karakterin 3B modeli, takılı eşya
/// yuvaları vücuttaki yerlerinde: EquipDoll), ortada dağıtılan özellikler (+ butonları), sağda savaş değerleri ve takılı eşyalardan gelen bonuslar (özellikler, dirençler, savunmalar) ile etkin etkiler.
/// İki sütun da kendi içinde kayar; pencere hiçbir ekranda taşmaz.
public partial class StatsWindow : GameWindow
{
    const string Good = "#7ee07e";
    const string Dim = "#a0a4ad";
    const string Head = "#e0a838";

    RichTextLabel _info;
    RichTextLabel _side;
    Label _free;
    readonly Dictionary<StatType, RichTextLabel> _values = new Dictionary<StatType, RichTextLabel>();
    readonly Dictionary<StatType, Button> _plus = new Dictionary<StatType, Button>();
    readonly Dictionary<StatType, Label> _hints = new Dictionary<StatType, Label>();
    readonly Dictionary<StatType, string> _hintText = new Dictionary<StatType, string>();
    EquipDoll _doll;

    public StatsWindow() : base("Karakter", new Vector2(1880, 840))
    {
        _info = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = MouseFilterEnum.Ignore };
        _info.AddThemeFontSizeOverride("normal_font_size", UiTheme.FontSmall + 2);
        _info.AddThemeFontSizeOverride("bold_font_size", UiTheme.FontSmall + 4);
        Body.AddChild(_info);

        var cols = new HBoxContainer { SizeFlagsVertical = SizeFlags.ExpandFill };
        cols.AddThemeConstantOverride("separation", 24);
        Body.AddChild(cols);

        // En sol: ekipman (karakter ve takılı eşyalar)
        _doll = new EquipDoll();
        cols.AddChild(_doll);

        // Orta: özellikler
        var left = Column(cols, 0.72f);
        _free = UiKit.Label(left, "", UiTheme.FontSmall + 2, UiTheme.Accent);
        AddStatRow(left, StatType.StatStr, "Güç", "Savaşçı ve Çevik vuruşu");
        AddStatRow(left, StatType.StatDex, "Çeviklik", "Kritik ve isabet");
        AddStatRow(left, StatType.StatInt, "Zekâ", "Büyü gücü ve MP");
        AddStatRow(left, StatType.StatVit, "Dayanıklılık", "HP ve defans");

        // Sağ: savaş değerleri ve bonuslar
        var right = Column(cols, 1f);
        _side = new RichTextLabel
        {
            BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = MouseFilterEnum.Ignore,
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
        };
        // Sol tarafta ekipman bölümü de olduğu için bu sütun biraz dar: yazı bir boy küçük (adlar tek satıra sığsın).
        _side.AddThemeFontSizeOverride("normal_font_size", UiTheme.FontSmall - 2);
        _side.AddThemeFontSizeOverride("bold_font_size", UiTheme.FontSmall + 2);
        _side.AddThemeConstantOverride("table_h_separation", 12);
        _side.AddThemeConstantOverride("table_v_separation", 4);
        right.AddChild(_side);
    }

    /// Koyu zeminli, kendi içinde dikey kayan bir sütun.
    VBoxContainer Column(Control parent, float ratio)
    {
        var panel = new PanelContainer
        {
            SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill, SizeFlagsStretchRatio = ratio,
        };
        var sb = new StyleBoxFlat { BgColor = new Color(0, 0, 0, 0.22f) };
        sb.SetCornerRadiusAll(14);
        sb.SetContentMarginAll(16);
        panel.AddThemeStyleboxOverride("panel", sb);
        parent.AddChild(panel);
        var sc = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled };
        panel.AddChild(sc);
        var list = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        list.AddThemeConstantOverride("separation", 10);
        sc.AddChild(list);
        return list;
    }

    void AddStatRow(Control parent, StatType st, string name, string hint)
    {
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 12);
        parent.AddChild(row);
        var col = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        col.AddThemeConstantOverride("separation", 0);
        row.AddChild(col);
        var top = new HBoxContainer();
        col.AddChild(top);
        var l = UiKit.Label(top, name, UiTheme.FontNormal);
        l.CustomMinimumSize = new Vector2(170, 0);
        l.AutowrapMode = TextServer.AutowrapMode.Off;
        var val = new RichTextLabel
        {
            BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = MouseFilterEnum.Ignore,
            AutowrapMode = TextServer.AutowrapMode.Off, SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
        };
        val.AddThemeFontSizeOverride("normal_font_size", UiTheme.FontNormal);
        val.AddThemeColorOverride("default_color", UiTheme.Accent);
        top.AddChild(val);
        _hints[st] = UiKit.Label(col, hint, UiTheme.FontSmall - 4, UiTheme.TextDim);
        _hintText[st] = hint;
        var b = UiKit.Button(row, "+", () => Client.AddStat(st, 1), UiTheme.AccentDark, UiTheme.FontLarge, 76);
        b.CustomMinimumSize = new Vector2(84, 76);
        b.SizeFlagsVertical = SizeFlags.ShrinkCenter;
        _values[st] = val;
        _plus[st] = b;
    }

    /// Takılı eşyalardan gelen toplam bonuslar.
    struct Gear
    {
        public int Str, Dex, Int, Vit, Atk, Def, Fire, Ice, Lightning, Sword, Dagger;
    }

    Gear SumGear()
    {
        var g = new Gear();
        var inv = Client.Inventory;
        if (inv == null) return g;
        foreach (var e in inv.Equipped)
        {
            if (string.IsNullOrEmpty(e.ItemId)) continue;
            var it = GameDB.Item(e.ItemId);
            if (it == null) continue;
            var (a, d) = GameDB.Power(it, e.Plus);
            g.Atk += a; g.Def += d;
            g.Str += it.Str; g.Dex += it.Dex; g.Int += it.Int; g.Vit += it.Vit;
            g.Fire += it.FireResist; g.Ice += it.IceResist; g.Lightning += it.LightningResist;
            g.Sword += it.SwordDefense; g.Dagger += it.DaggerDefense;
        }
        return g;
    }

    static string Cell(string a, string b) => $"[cell]{a}[/cell][cell padding=0,0,18,0]{b}[/cell]";
    static string Bonus(int v, string prefix = "+", string suffix = "") =>
        v > 0 ? $"[color={Good}]{prefix}{v}{suffix}[/color]" : v < 0 ? $"[color=#e06060]{v}{suffix}[/color]" : $"[color={Dim}]—[/color]";

    /// 1 puanın etkisi: "Saldırı +2, Kritik +%0,1" (değişmeyenler yazılmaz).
    static string PreviewText(StatInfo i)
    {
        var parts = new List<string>();
        if (i.DAttack != 0) parts.Add($"Saldırı {i.DAttack:+0;-0}");
        if (i.DArmor != 0) parts.Add($"Defans {i.DArmor:+0;-0}");
        if (i.DMaxHp != 0) parts.Add($"Can {i.DMaxHp:+0;-0}");
        if (i.DMaxMp != 0) parts.Add($"Mana {i.DMaxMp:+0;-0}");
        if (Mathf.Abs(i.DCrit) >= 0.0005f) parts.Add(($"Kritik +%{i.DCrit * 100:0.0}").Replace('.', ','));
        return string.Join(", ", parts);
    }

    public override void Refresh()
    {
        if (!Visible) return;
        var me = Client.Me;
        var c = Client.World?.Character;
        if (me == null || c == null) return;
        _doll.Refresh();
        var g = SumGear();

        string xp = me.ExpNext > 0 ? $"{me.Exp:N0} / {me.ExpNext:N0}" : "en üst seviye";
        _info.Text = $"[b]{UiKit.EscapeBb(c.Name)}[/b]  ·  {GameTexts.ClassName(c.Class)}  ·  Seviye {me.Level}\n" +
                     $"[color={Dim}]XP[/color] {xp}     [color={Head}]{Gold(me.Gold)}[/color]";

        // Stat kuralı (kurgu 2): her stat "taban (+eşya)"; taban = otomatik + serbest (sınıra sayılan), eşya ve buff ayrı.
        // "+" basmadan önce 1 puanın etkisi önizlenir (sunucu hesaplar); stat sınıra gelince "+" kapanır.
        bool duel = Client.InDuel; // maçta sunucu turnuva değerlerini yollar: eşyadan gelen yok sayılır
        int cap = me.StatCap;
        StatType[] order = { StatType.StatStr, StatType.StatDex, StatType.StatInt, StatType.StatVit };
        int[] totals = { me.Str, me.Dex, me.Int, me.Vit };
        for (int i = 0; i < order.Length; i++)
        {
            var st = order[i];
            var info = !duel && i < me.StatInfo.Count ? me.StatInfo[i] : null;
            int baseV = info?.Base ?? totals[i];
            int bonus = totals[i] - baseV;
            bool atCap = info != null && cap > 0 && baseV >= cap;
            string capTxt = atCap ? $"  [color=#e0a838][font_size={UiTheme.FontSmall - 2}]sınırda ({cap})[/font_size][/color]" : "";
            _values[st].Text = (bonus > 0 ? $"{baseV}  [color={Good}][font_size={UiTheme.FontSmall - 2}](+{bonus})[/font_size][/color]"
                : bonus < 0 ? $"{baseV}  [color=#e06060][font_size={UiTheme.FontSmall - 2}]({bonus})[/font_size][/color]"
                : baseV.ToString()) + capTxt;
            string preview = info == null || atCap ? "" : PreviewText(info);
            _hints[st].Text = preview != "" ? $"{_hintText[st]}  ·  +1 puan: {preview}" : _hintText[st];
            _plus[st].Disabled = me.FreePoints <= 0 || atCap;
            _plus[st].Visible = !duel;
        }
        _free.Text = duel ? "Düello maçı: herkesin puanı eşit dağıtılmış, puan dağıtılmaz"
            : (me.FreePoints > 0 ? $"Dağıtılacak puan: {me.FreePoints}" : "Dağıtılacak puan yok (her seviyede gelir)")
              + (cap > 0 ? $"  ·  bir stat en çok {cap} (eşya hariç)" : "");

        var sb = new System.Text.StringBuilder();
        sb.Append($"[b][color={Head}]Savaş Değerleri[/color][/b]\n[table=4]");
        sb.Append(Cell("Can (HP)", $"{me.Hp} / {me.MaxHp}"));
        sb.Append(Cell("Mana (MP)", $"{me.Mp} / {me.MaxMp}"));
        sb.Append(Cell("Saldırı", me.Attack.ToString()));
        sb.Append(Cell("Defans", me.Armor.ToString()));
        sb.Append(Cell("Kritik", $"%{me.CritChance * 100:0}"));
        // Şifa gücü (Sağlıkçı): şifa ve kalkanlar bununla (eşya saldırısı + Zekâ × 2), Güç topuzunda da.
        sb.Append(c.Class == CharacterClass.ClassPriest && me.HealPower > 0 ? Cell("Şifa gücü", me.HealPower.ToString()) : Cell("", ""));
        sb.Append("[/table]\n\n");
        // Takılı silahın stat şartı tutmuyorsa (ör. puan sıfırlandı) saldırısı sayılmaz: uyar.
        var inv = Client.Inventory;
        if (!duel && inv != null)
            foreach (var e in inv.Equipped)
                if (e.Slot == EquipSlot.EquipWeapon && GameDB.Item(e.ItemId) is ItemDef w && !GameDB.MeetsStatReq(w))
                    sb.Append($"[color=#ff6b6b]⚠ {UiKit.EscapeBb(w.Name)} için {w.ReqValue} {GameDB.StatName(w.ReqStat)} gerekli: " +
                              "silahın saldırısı sayılmıyor.[/color]\n\n");

        sb.Append($"[b][color={Head}]Bonus Statlar[/color][/b]  [color={Dim}](takılı eşyalardan)[/color]\n[table=4]");
        sb.Append(Cell("Saldırı", Bonus(g.Atk)));
        sb.Append(Cell("Defans", Bonus(g.Def)));
        sb.Append(Cell("Güç", Bonus(g.Str)));
        sb.Append(Cell("Çeviklik", Bonus(g.Dex)));
        sb.Append(Cell("Zekâ", Bonus(g.Int)));
        sb.Append(Cell("Dayanıklılık", Bonus(g.Vit)));
        sb.Append(Cell("Alev Direnci", Bonus(g.Fire)));
        sb.Append(Cell("Buz Direnci", Bonus(g.Ice)));
        sb.Append(Cell("Yıldırım Direnci", Bonus(g.Lightning)));
        sb.Append(Cell("Kılıç Savunması", Bonus(g.Sword, "%")));
        sb.Append(Cell("Hançer Savunması", Bonus(g.Dagger, "%")));
        sb.Append(Cell("", ""));
        sb.Append("[/table]");

        if (me.Effects.Count > 0)
        {
            var names = new List<string>();
            foreach (var e in me.Effects) names.Add(GameTexts.EffectName(e));
            sb.Append($"\n\n[b][color={Head}]Etkin Etkiler[/color][/b]\n{string.Join(", ", names)}");
        }
        _side.Text = sb.ToString();
    }
}

// ---------------------------------------------------------------- Tüccar (NPC dükkânı)

/// Tüccar: üstte Satın Al / Sat, altında türlere göre sekmeler ve ikonlu eşya kartları.
/// Bir karta dokununca eşyanın bilgi kartı açılır (özellikler, takılı olanla karşılaştırma, fiyat) ve oradan alınır/satılır.
/// Bölgelerdeki tüccarlar sadece kendi türlerini (ör. iksir) satar; hangilerini sattığı sunucudan gelir (MapShop).
public partial class ShopWindow : GameWindow
{
    GridContainer _grid;
    HBoxContainer _cats;
    Label _gold, _hint;
    bool _sellMode;
    string _cat = "iksir";
    Button _tabBuy, _tabSell;
    MapShop _shop;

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
        _tabBuy = UiKit.Button(top, "Satın Al", () => { _sellMode = false; Refresh(); }, null, UiTheme.FontNormal, 76);
        _tabSell = UiKit.Button(top, "Sat", () => { _sellMode = true; Refresh(); }, null, UiTheme.FontNormal, 76);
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

    ItemPopup Popup => GameUI.Instance?.Hud?.Popup;

    // Geliştirici aracı (DevAutomation) için: sekme seç, n. karta dokun.
    public void DevSelect(bool sell, string cat) { _sellMode = sell; if (cat != null) _cat = cat; Refresh(); }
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
        TitleLabel.Text = _shop != null && !string.IsNullOrEmpty(_shop.Name) ? _shop.Name + " · Dükkân" : "Tüccar";
        UiKit.SetButtonColor(_tabBuy, _sellMode ? UiTheme.Button : UiTheme.AccentDark);
        UiKit.SetButtonColor(_tabSell, _sellMode ? UiTheme.AccentDark : UiTheme.Button);
        _gold.Text = Gold(Client.Me?.Gold ?? 0);
        ClearChildren(_grid);
        ClearChildren(_cats);
        if (_sellMode) ShowSell();
        else ShowBuy();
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
            Card(it.Id, 1, 0, Gold(it.Price), tooLow ? $"{Gold(it.Price)} · {need}" : null, () => BuyInfo(item));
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

    void ShowSell()
    {
        _cats.Visible = false;
        var inv = Client.Inventory;
        int n = 0;
        if (inv != null)
            foreach (var st in inv.Items)
            {
                var it = GameDB.Item(st.ItemId);
                if (it == null || it.SellPrice <= 0) continue;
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
        _hint.Text = n == 0 ? "Tüccara satılabilecek eşyan yok." : "Satmak istediğin eşyaya dokun.";
    }

    /// İkonlu kart: kare, altında ad ve fiyat. warn varsa (ör. seviye yetmiyor) kart soluk ve uyarı kırmızı.
    void Card(string itemId, int count, int plus, string price, string warn, Action onTap)
    {
        var v = new VBoxContainer { CustomMinimumSize = new Vector2(214, 0) };
        v.AddThemeConstantOverride("separation", 2);
        _grid.AddChild(v);
        var slot = new ItemSlot(150) { SizeFlagsHorizontal = SizeFlags.ShrinkCenter };
        slot.Set(itemId, count, plus);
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

// ---------------------------------------------------------------- Sandık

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

// ---------------------------------------------------------------- Pazar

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

// Demirci (eşya yükseltme) penceresi: SmithWindow.cs
