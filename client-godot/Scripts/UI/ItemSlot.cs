using System;
using System.Collections.Generic;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

/// Eşya kutusunun zemini: derecesine göre renk ve çerçeve (Yavuz isteği 21.12.2026). Renk yalnız kademeyi gösterir:
/// Gümüş zeminsiz, Altın Kakmalı yeşil, Mithril mor, nadir mavi; unique setler kendi rengi + kendi çerçevesi
/// (Valor çift çizgi, Titan köşe perçinleri, Dragonlord süslü köşeler ve ışıltı). Derece sunucudan gelir
/// (ItemDef.grade ← esyalar.yaml derece / setler.yaml).
public static class KutuZemini
{
    public enum Cerceve { Duz, Cift, Percin, Suslu }

    public sealed class Stil
    {
        public Color Ic, Dis, Cizgi;
        public Cerceve Cerceve;
        public float Kalinlik = 2f;
        GradientTexture2D _tex;

        /// Ortası açık, kenarları koyu daire geçişli zemin (ortası biraz yukarıda: eşya gövdesinin arkası).
        public Texture2D Doku => _tex ??= new GradientTexture2D
        {
            Width = 64, Height = 64, Fill = GradientTexture2D.FillEnum.Radial,
            FillFrom = new Vector2(0.5f, 0.42f), FillTo = new Vector2(0.5f, 0.42f + 0.62f),
            Gradient = new Gradient { Offsets = new[] { 0.2f, 1f }, Colors = new[] { Ic, Dis } },
        };
    }

    static Stil S(string ic, string dis, string cizgi, Cerceve c = Cerceve.Duz, float k = 2f) =>
        new Stil { Ic = new Color(ic), Dis = new Color(dis), Cizgi = new Color(cizgi), Cerceve = c, Kalinlik = k };

    public static readonly Stil Normal = S("#2a2930", "#16151a", "#55525e");
    public static readonly Stil Gumus = S("#3a3d44", "#17181c", "#8a8f99");
    public static readonly Stil Altin = S("#3f8a3c", "#10280f", "#6fd06a");
    public static readonly Stil Mithril = S("#8a3fb0", "#22102e", "#c77bf0");
    public static readonly Stil Nadir = S("#2f62b8", "#0d1a36", "#6aa0ff");
    public static readonly Stil Unique = S("#b5781e", "#3a2205", "#ffc24a", Cerceve.Cift);
    public static readonly Stil Valor = S("#1f8a8a", "#06282a", "#5fe6dc", Cerceve.Cift);
    public static readonly Stil Titan = S("#a3322a", "#2e0a08", "#ff7a5c", Cerceve.Percin);
    public static readonly Stil Dragonlord = S("#b8861a", "#2e1c02", "#ffd65a", Cerceve.Suslu, 3f);

    public static Stil Of(ItemDef it)
    {
        if (it == null) return Normal;
        switch (it.Grade)
        {
            case "gumus": return Gumus;
            case "altin": return Altin;
            case "mithril": return Mithril;
            case "temel": return Valor;
            case "kahraman": return Titan;
            case "efsane": return Dragonlord;
        }
        return it.Unique ? Unique : it.Rare ? Nadir : Normal;
    }

    /// Zemini ve çerçeveyi r'ye çizer (ikon üstüne gelir, çerçeve süsleri ikondan sonra CizSus ile).
    public static void CizZemin(CanvasItem ci, Rect2 r, Stil s)
    {
        if (s.Cerceve == Cerceve.Suslu)
            for (int i = 1; i <= 3; i++) // dışa doğru sönen ışıltı
                ci.DrawRect(r.Grow(i * 1.5f), new Color(s.Cizgi, 0.22f - i * 0.06f), false, 1.5f);
        ci.DrawTextureRect(s.Doku, r, false);
        if (s.Cerceve == Cerceve.Suslu)
            for (int i = 0; i < 3; i++) // içe doğru hafif parıltı
                ci.DrawRect(r.Grow(-s.Kalinlik - 1 - i * 3), new Color(s.Cizgi, 0.12f - i * 0.035f), false, 3f);
    }

    public static void CizCerceve(CanvasItem ci, Rect2 r, Stil s)
    {
        ci.DrawRect(r.Grow(-s.Kalinlik / 2f), s.Cizgi, false, s.Kalinlik);
        ci.DrawRect(r.Grow(-s.Kalinlik - 0.5f), new Color(0, 0, 0, 0.55f), false, 1f);
        if (s.Cerceve != Cerceve.Duz)
            ci.DrawRect(r.Grow(-s.Kalinlik - 3f), new Color(s.Cizgi, 0.55f), false, 1f);
        float k = Mathf.Max(5f, r.Size.X * 0.065f);
        var koseler = new[] { r.Position, new Vector2(r.End.X, r.Position.Y), new Vector2(r.Position.X, r.End.Y), r.End };
        if (s.Cerceve == Cerceve.Percin)
            foreach (var p in koseler)
            {
                var m = p + (r.GetCenter() - p).Sign() * (s.Kalinlik + k * 0.55f);
                ci.DrawCircle(m + new Vector2(0.6f, 0.8f), k * 0.55f, new Color(0, 0, 0, 0.6f));
                ci.DrawCircle(m, k * 0.55f, s.Cizgi.Darkened(0.35f));
                ci.DrawCircle(m - new Vector2(k * 0.12f, k * 0.12f), k * 0.36f, s.Cizgi.Lightened(0.35f));
            }
        else if (s.Cerceve == Cerceve.Suslu)
            foreach (var p in koseler)
            {
                float d = k * 0.95f;
                var m = p + (r.GetCenter() - p).Sign() * (s.Kalinlik * 0.5f);
                var golge = new[] { m + new Vector2(0, -d - 1), m + new Vector2(d + 1, 0), m + new Vector2(0, d + 1), m + new Vector2(-d - 1, 0) };
                ci.DrawColoredPolygon(golge, new Color(0, 0, 0, 0.7f));
                var elmas = new[] { m + new Vector2(0, -d), m + new Vector2(d, 0), m + new Vector2(0, d), m + new Vector2(-d, 0) };
                ci.DrawPolygon(elmas, new[] { s.Cizgi.Lightened(0.6f), s.Cizgi, s.Cizgi.Darkened(0.5f), s.Cizgi });
            }
    }
}

/// Tıklanmayan eşya resmi (listeler, bilgi kartı): çanta kutusuyla aynı zemin, çerçeve ve sınıf simgesi.
public partial class EsyaResmi : Control
{
    string _id;
    public string ItemId { get => _id; set { _id = value; QueueRedraw(); } }
    public bool HasIcon => GameDB.ItemIcon(_id) != null;
    /// Takılıdan daha iyi (pazar listesinde yeşil ok).
    public bool DahaIyi;
    public EsyaResmi() { MouseFilter = MouseFilterEnum.Ignore; }

    public override void _Draw()
    {
        var icon = GameDB.ItemIcon(_id);
        if (icon == null) return;
        var it = GameDB.Item(_id);
        var r = new Rect2(Vector2.Zero, Size).Grow(-4);
        var stil = KutuZemini.Of(it);
        KutuZemini.CizZemin(this, r, stil);
        var area = r.Grow(-r.Size.X * 0.03f);
        DrawTextureRect(icon, new Rect2(area.Position + new Vector2(0, 1.5f), area.Size), false, new Color(0, 0, 0, 0.45f));
        DrawTextureRect(icon, area, false);
        KutuZemini.CizCerceve(this, r, stil);
        Simge.EsyaSiniflari(this, it, r);
        if (DahaIyi) Simge.IyiOku(this, r, Size.X * 1.3f);
    }
}

/// Envanterde/takılı bir yuvayı gösteren kare buton.
public partial class ItemSlot : Button
{
    public string ItemId;
    public int Count;
    public int Plus;
    /// Aşınma (on binde; tamir sistemi). Set sıfırlar, çağıran sonra atar; bilgi kartına taşınır.
    public int Wear;
    /// Oyuncunun kilitlediği eşya (sağ üstte kilit). Set sıfırlar, çağıran sonra atar.
    public bool Kilitli;
    /// Takılıdan daha iyi (çantada yeşil ok). Set sıfırlar, çağıran sonra atar.
    public bool DahaIyi;
    /// Çanta son kapandığından beri geldi: "YENİ" yazar.
    public bool Yeni;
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
        foreach (var s in new[] { "normal", "hover", "disabled" }) AddThemeStyleboxOverride(s, UiDoku.Yuva());
        AddThemeStyleboxOverride("pressed", UiDoku.Yuva(basili: true));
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
        DahaIyi = false;
        Kilitli = false;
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
                // Telefonda okunacak kadar büyük, uzun ad kareye sığacak kadar küçülür.
                int fs0 = (int)(Size.Y * 0.25f);
                int bosluk = EmptyText.IndexOf(' ');
                if (bosluk > 0)   // iki kelime (Kostüm Kask) alt alta: tek satırda okunmayacak kadar küçülüyordu
                {
                    fs0 = (int)(Size.Y * 0.23f);
                    DrawString(font, new Vector2(0, Size.Y / 2 - fs0 * 0.15f), EmptyText[..bosluk], HorizontalAlignment.Center, Size.X, fs0, new Color(1, 1, 1, 0.42f));
                    DrawString(font, new Vector2(0, Size.Y / 2 + fs0 * 0.95f), EmptyText[(bosluk + 1)..], HorizontalAlignment.Center, Size.X, fs0, new Color(1, 1, 1, 0.42f));
                    return;
                }
                float w0 = font.GetStringSize(EmptyText, HorizontalAlignment.Left, -1, fs0).X;
                if (w0 > Size.X - 12)
                {
                    fs0 = (int)(fs0 * (Size.X - 12) / w0);
                    w0 = font.GetStringSize(EmptyText, HorizontalAlignment.Left, -1, fs0).X;
                }
                DrawString(font, new Vector2((Size.X - w0) / 2, Size.Y / 2 + fs0 * 0.35f), EmptyText,
                    HorizontalAlignment.Left, -1, fs0, new Color(1, 1, 1, 0.42f));
            }
            return;
        }
        var it = GameDB.Item(ItemId);
        var col = GameDB.ItemColor(it);
        var inner = r.Grow(-Mathf.Max(4, Size.X * 0.045f));
        var icon = GameDB.ItemIcon(ItemId);
        if (icon != null)
        {
            DrawIconSlot(inner, it, icon, font);
            DrawUnmet(inner, it);
            if (Yeni) DrawYeni(inner);
            if (DahaIyi) Simge.IyiOku(this, inner, Size.X);
            if (Kilitli)
            {
                var k = new Vector2(inner.End.X - Size.X * 0.14f, inner.Position.Y + Size.X * 0.15f);
                DrawCircle(k, Size.X * 0.13f, new Color(0, 0, 0, 0.72f));
                HudArt.Icon(this, "kilit", k, Size.X * 0.17f, new Color(1f, 0.86f, 0.5f), mono: true);
            }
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

    /// Stat şartı tutmayan silah ya da zırh (takılamaz; takılıysa saldırısı ve zırhı sayılmaz): resmi karartılır, ince
    /// kırmızı çerçeve ve sağ altta yasak işareti. Bütün kareyi kırmızıya boyamak resmi okunmaz yapıyordu.
    void DrawUnmet(Rect2 inner, ItemDef it)
    {
        if (GameDB.MeetsStatReq(it)) return;
        var kirmizi = new Color(0.95f, 0.33f, 0.3f);
        DrawRect(inner, new Color(0.03f, 0.02f, 0.04f, 0.5f));
        DrawRect(inner.Grow(-1), new Color(kirmizi, 0.75f), false, 2);
        float y = Size.X * 0.085f;
        var m = inner.End - new Vector2(y, y) * 1.55f;
        DrawCircle(m, y * 1.25f, new Color(0, 0, 0, 0.75f));
        DrawArc(m, y * 0.85f, 0, Mathf.Tau, 24, kirmizi, y * 0.3f, true);
        var c = new Vector2(y, y) * 0.6f;
        DrawLine(m - c, m + c, kirmizi, y * 0.3f, true);
    }

    /// Çanta son kapandığından beri gelen eşya: sol üstte küçük altın "YENİ" şeridi.
    void DrawYeni(Rect2 inner)
    {
        var f = UiYazi.Kalin;
        int fs = (int)(Size.Y * 0.15f);
        float en = f.GetStringSize("YENİ", HorizontalAlignment.Left, -1, fs).X;
        var k = new Rect2(inner.Position + new Vector2(3, 3), new Vector2(en + 12, fs + 6));
        HudArt.RoundRect(this, k, HudArt.Gold, 5);
        DrawString(f, k.Position + new Vector2(6, fs * 0.92f + 1), "YENİ", HorizontalAlignment.Left, -1, fs, new Color(0.12f, 0.07f, 0.01f));
    }

    /// İkonlu kare: derecesinin zemini ve çerçevesi (KutuZemini), ortada ikon; sınıf simgesi sol altta, artı sol
    /// üstte, adet sağ altta.
    void DrawIconSlot(Rect2 inner, ItemDef it, Texture2D icon, Font font)
    {
        var stil = KutuZemini.Of(it);
        KutuZemini.CizZemin(this, inner, stil);
        var area = inner.Grow(-Size.X * 0.03f);
        DrawTextureRect(icon, new Rect2(area.Position + new Vector2(0, 1.5f), area.Size), false, new Color(0, 0, 0, 0.45f));
        DrawTextureRect(icon, area, false);
        KutuZemini.CizCerceve(this, inner, stil);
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
