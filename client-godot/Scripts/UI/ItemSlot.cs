using System;
using System.Collections.Generic;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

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
    /// Aşınma (on binde; tamir sistemi). Set sıfırlar, çağıran sonra atar; bilgi kartına taşınır.
    public int Wear;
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
        Wear = 0;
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
