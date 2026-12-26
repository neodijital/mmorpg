// Tam ekran oyun menüsü (sağ üstteki Menü butonu, Esc / Geri tuşu):
//   sol sütun : karakter kartı (portre, seviye, EXP), büyük kartlar, altta vurgulu Pazar
//   sağ       : 3 sütunlu ikon ızgarası (Çanta, Karakter, ... , Çıkış Yap)
//   orta      : oyun görünür kalır; boş yere dokununca menü kapanır.
// Henüz açılmamış mağaza soluk ve "YAKINDA" etiketli durur.

using System;
using System.Collections.Generic;
using Godot;
using Mmo.Net.Proto;

public partial class HudMenu : Control
{
    public Action OnInventory, OnStats, OnMarket, OnSwitchCharacter, OnLogout, OnReturnToCity, OnMap, OnSkills, OnSettings, OnQuests, OnParty, OnMounts, OnEvents, OnPhoto, OnClan, OnFriends, OnMail, OnMessages, OnWheel, OnGuide, OnStore;

    CharacterCard _card;
    MenuTile _wheel, _quests, _friends, _mail, _messages, _settingsTile, _store;

    public override void _Ready()
    {
        MouseFilter = MouseFilterEnum.Stop;
        var dim = UiKit.Fill(new Perde { Color = new Color(0, 0, 0, 0.45f) });
        AddChild(dim);
        dim.GuiInput += e =>
        {
            if (e is InputEventMouseButton mb && mb.Pressed && mb.ButtonIndex == MouseButton.Left) Close();
        };

        // ---- Sol sütun ----
        var left = new PanelContainer();
        left.AddThemeStyleboxOverride("panel", HudArt.PanelBox(16, 0.9f));
        AddChild(left);
        left.AnchorLeft = left.AnchorRight = 0;
        left.AnchorTop = 0;
        left.AnchorBottom = 1;
        left.OffsetLeft = 24; left.OffsetRight = 24 + 580; left.OffsetTop = 24; left.OffsetBottom = -24;
        var lv = new VBoxContainer();
        lv.AddThemeConstantOverride("separation", 12);
        left.AddChild(lv);

        _card = new CharacterCard();
        _card.Pressed += () => Run(OnStats);
        lv.AddChild(_card);
        Tile(lv, "sehir", "Dönüş", true, () => Run(OnReturnToCity), note: "Bölgenin girişine ışınlan (dövüşte olmaz)");
        Tile(lv, "degistir", "Karakter Değiştir", true, () => Run(OnSwitchCharacter), note: "Karakter seçme ekranına dön");
        Tile(lv, "klan", "Klan Bilgisi", true, () => Run(OnClan), note: "Üyeler, bağış, dükkân · sohbette /k");
        Tile(lv, "etkinlik", "Etkinlikler", true, () => Run(OnEvents), note: "Yaklaşan etkinlikler · Düello Sezonu");
        Tile(lv, "rehber", "Nasıl Yapılır?", true, () => Run(OnGuide), note: "Yükseltme, Gold, parti, bölge geçişi…");
        lv.AddChild(new Control { SizeFlagsVertical = SizeFlags.ExpandFill, MouseFilter = MouseFilterEnum.Ignore });
        var market = Tile(lv, "pazar", "PAZAR", true, () => Run(OnMarket), note: "Her yerden al-sat · tezgâhın meydanda");
        market.Highlight = true;
        market.CustomMinimumSize = new Vector2(0, 120);

        // ---- Sağ: ızgara ----
        var right = new PanelContainer();
        right.AddThemeStyleboxOverride("panel", HudArt.PanelBox(16, 0.9f));
        AddChild(right);
        right.AnchorLeft = right.AnchorRight = 1;
        right.AnchorTop = 0;
        right.AnchorBottom = 1;
        right.OffsetLeft = -24 - 650; right.OffsetRight = -24; right.OffsetTop = 24; right.OffsetBottom = -24;
        var rv = new VBoxContainer();
        rv.AddThemeConstantOverride("separation", 14);
        right.AddChild(rv);

        var head = new HBoxContainer();
        rv.AddChild(head);
        var title = UiKit.Baslik(UiKit.Label(head, "Menü", UiTheme.FontLarge, HudArt.Gold));
        title.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        title.VerticalAlignment = VerticalAlignment.Center;
        title.AddThemeConstantOverride("outline_size", 6);
        title.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.8f));
        head.AddChild(new KapatDugmesi(Close));

        var sep = new ColorRect { Color = new Color(HudArt.Gold, 0.3f), CustomMinimumSize = new Vector2(0, 2), MouseFilter = MouseFilterEnum.Ignore };
        rv.AddChild(sep);

        var grid = new GridContainer { Columns = 3 };
        grid.AddThemeConstantOverride("h_separation", 12);
        grid.AddThemeConstantOverride("v_separation", 12);
        rv.AddChild(grid);
        var sz = new Vector2(198, 160); // 15 kutucuk, 5 sıra: 1080 yükseklikte sığsın
        GridTile(grid, "canta", "Çanta", sz, () => Run(OnInventory));
        GridTile(grid, "kisi", "Karakter", sz, () => Run(OnStats));
        GridTile(grid, "yetenek", "Yetenekler", sz, () => Run(OnSkills));
        _quests = GridTile(grid, "gorev", "Görevler", sz, () => Run(OnQuests));
        GridTile(grid, "parti", "Parti", sz, () => Run(OnParty));
        _friends = GridTile(grid, "arkadas", "Arkadaşlar", sz, () => Run(OnFriends));
        _mail = GridTile(grid, "posta", "Posta", sz, () => Run(OnMail));
        _messages = GridTile(grid, "mesaj", "Mesajlar", sz, () => Run(OnMessages));
        GridTile(grid, "harita", "Harita", sz, () => Run(OnMap));
        GridTile(grid, "binek", "Binek", sz, () => Run(OnMounts));
        _wheel = GridTile(grid, "cark", "Şans Çarkı", sz, () => Run(OnWheel));
        // Mağaza kapalıyken "YAKINDA" durur (Refresh); açık olduğunu sunucu söyler.
        _store = GridTile(grid, "store", "Mağaza", sz, () => { if (_store.Soon) GameUI.Instance?.Toast("Mağaza yakında açılıyor"); else Run(OnStore); });
        _store.Soon = true;
        _settingsTile = GridTile(grid, "ayarlar", "Ayarlar", sz, () => Run(OnSettings));
        GridTile(grid, "foto", "Fotoğraf", sz, () => Run(OnPhoto));
        var exit = GridTile(grid, "cikis", "Çıkış Yap", sz, () => Run(OnLogout));
        exit.Danger = true;

        Visible = false;
    }

    MenuTile Tile(Control parent, string icon, string caption, bool horizontal, Action onPress, string note = "")
    {
        var t = new MenuTile(icon, caption, new Vector2(0, 100), horizontal) { Note = note };
        Hook(t, onPress);
        parent.AddChild(t);
        return t;
    }

    MenuTile GridTile(Control parent, string icon, string caption, Vector2 size, Action onPress)
    {
        var t = new MenuTile(icon, caption, size);
        Hook(t, onPress);
        parent.AddChild(t);
        return t;
    }

    void Hook(MenuTile t, Action onPress)
    {
        t.Pressed += onPress;
    }

    void Run(Action a)
    {
        Close();
        a?.Invoke();
    }

    public void Open()
    {
        Refresh();
        Visible = true;
    }

    public void Close() => Visible = false;

    public void Toggle()
    {
        if (Visible) Close();
        else Open();
    }

    public void Refresh()
    {
        var client = NetworkManager.Instance?.Client;
        var c = client?.World?.Character;
        if (c == null) return;
        var me = client.Me;
        _card.Set(c.Name, c.Class, c.Faction, me?.Level ?? c.Level,
            me == null ? 0 : me.ExpNext > 0 ? (float)me.Exp / me.ExpNext : 1, me?.FreePoints ?? 0, me != null && me.ExpNext <= 0);
        int ready = QuestLogWindow.ReadyCount(client.Rewards);
        _quests.SetBadge(ready > 0 ? $"{ready} hazır" : QuestLogWindow.Summary(client.Rewards), ready > 0);
        // Okunmamış posta ve bekleyen arkadaşlık isteği rozeti.
        _mail.SetBadge(client.UnreadMail > 0 ? $"{client.UnreadMail} yeni" : "", client.UnreadMail > 0);
        int mesaj = GameUI.Instance?.Hud?.Ozel?.Okunmamis ?? 0;
        _messages.SetBadge(mesaj > 0 ? $"{mesaj} yeni" : "", mesaj > 0);
        _settingsTile.SetBadge(client.UnreadTickets > 0 ? $"{client.UnreadTickets} cevap" : "", client.UnreadTickets > 0);
        WheelWindow.DurumSor();
        _wheel.SetBadge(WheelWindow.BedavaHak > 0 ? "Bedava" : "", WheelWindow.BedavaHak > 0);
        MagazaWindow.DurumSor(() => { if (IsInstanceValid(this) && Visible) Refresh(); });
        if (_store.Soon == MagazaWindow.Acik)
        {
            _store.Soon = !MagazaWindow.Acik;
            _store.QueueRedraw();
        }
        int req = client.Friends?.Requests.Count ?? 0;
        _friends.SetBadge(req > 0 ? $"{req} istek" : "", req > 0);
    }
}

/// Menünün sol üstündeki karakter kartı: portre, ad, seviye, sınıf, ulus ve EXP.
public partial class CharacterCard : Button
{
    string _name = "";
    CharacterClass _class;
    Faction _faction;
    int _level, _points;
    float _exp;
    bool _enUst;   // son seviye: XP yerine yazısı çıkar

    public CharacterCard()
    {
        Flat = true;
        FocusMode = FocusModeEnum.None;
        CustomMinimumSize = new Vector2(0, 250);
        foreach (var s in new[] { "normal", "hover", "pressed", "focus" })
            AddThemeStyleboxOverride(s, new StyleBoxEmpty());
    }

    public override void _EnterTree() => YuzPortre.Degisti += QueueRedraw;
    public override void _ExitTree() => YuzPortre.Degisti -= QueueRedraw;

    public void Set(string name, CharacterClass cls, Faction faction, int level, float exp, int points, bool enUst)
    {
        _name = name; _class = cls; _faction = faction; _level = level; _exp = Mathf.Clamp(exp, 0, 1); _points = points; _enUst = enUst;
        QueueRedraw();
    }

    public override void _Draw()
    {
        var r = new Rect2(Vector2.Zero, Size);
        var cc = GameTexts.ClassColor(_class);
        bool down = GetDrawMode() == DrawMode.Pressed;
        HudArt.RoundRect(this, r, cc.Darkened(down ? 0.6f : 0.72f), 16, new Color(HudArt.Gold, 0.6f), 2);
        // Sağa doğru kararan perde: yazı okunaklı kalsın.
        for (int i = 0; i < 8; i++)
            DrawRect(new Rect2(Size.X * (0.3f + i * 0.0875f), 2, Size.X * 0.0875f + 1, Size.Y - 4), new Color(0, 0, 0, 0.06f * i));

        float pr = 84;
        HudArt.Portrait(this, new Vector2(24 + pr, 30 + pr), pr, _class, _level, YuzPortre.Resim);

        var font = UiYazi.Kalin;
        float x = 24 + pr * 2 + 28;
        void Line(string text, float y, int fs, Color col)
        {
            DrawStringOutline(font, new Vector2(x, y), text, HorizontalAlignment.Left, Size.X - x - 16, fs, 5, new Color(0, 0, 0, 0.8f));
            DrawString(font, new Vector2(x, y), text, HorizontalAlignment.Left, Size.X - x - 16, fs, col);
        }
        Line("KARAKTER BİLGİSİ", 50, 22, new Color(HudArt.Gold, 0.85f));
        Line(_name, 96, 40, Colors.White);
        Line($"Sv {_level}  ·  {GameTexts.ClassName(_class)}", 138, 28, new Color(0.9f, 0.9f, 0.92f));
        Line(GameTexts.FactionName(_faction), 176, 26, GameTexts.FactionColor(_faction));

        // EXP çubuğu
        var bar = new Rect2(24, Size.Y - 44, Size.X - 48, 26);
        HudArt.RoundRect(this, bar, new Color(0, 0, 0, 0.6f), 11, new Color(HudArt.Gold, 0.4f), 1);
        if (_exp > 0.01f)
            HudArt.RoundRect(this, new Rect2(bar.Position + new Vector2(3, 3), new Vector2((bar.Size.X - 6) * _exp, bar.Size.Y - 6)), new Color(0.86f, 0.62f, 0.16f), 8);
        HudArt.Text(this, _enUst ? "En üst seviye" : GameTexts.XpYuzde(_exp), bar.GetCenter(), 21, Colors.White, 4);

        if (_points > 0)
        {
            string t = $"+{_points} puan";
            float w = font.GetStringSize(t, HorizontalAlignment.Left, -1, 22).X + 24;
            var pill = new Rect2(Size.X - w - 16, 16, w, 34);
            HudArt.RoundRect(this, pill, new Color(0.75f, 0.15f, 0.12f), 17);
            HudArt.Text(this, t, pill.GetCenter(), 22, Colors.White, 0);
        }
    }
}
