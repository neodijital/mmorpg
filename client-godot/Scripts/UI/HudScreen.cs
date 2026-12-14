// Oyun içi ekran (HUD):
//   sol üst  : karakter (ad, seviye) + HP / MP / XP çubukları + Gold, altında sohbet
//   üst orta : seçili hedefin adı ve canı
//   sağ üst  : Çanta, Karakter, Menü
//   sol alt  : joystick
//   sağ alt  : saldırı, 3 skill, 2 iksir
//   boş alan : dokun = hedef seç / sandık aç / NPC ile konuş; sürükle = kamera
// Bilgisayarda kısayollar: Boşluk saldır, 1-3 skill, Q/E iksir, I çanta, C karakter, Tab hedef bırak.

using System.Collections.Generic;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class HudScreen : UiScreen
{
    public ChatPanel Chat { get; private set; }
    public VirtualJoystick Joystick { get; private set; }
    public ItemPopup Popup { get; private set; }
    public InventoryWindow Inventory { get; private set; }
    public StatsWindow Stats { get; private set; }
    public ShopWindow Shop { get; private set; }
    public ChestWindow Chest { get; private set; }
    public MarketWindow Market { get; private set; }
    public SmithWindow Smith { get; private set; }

    HudTouch _touch;
    RichTextLabel _info;
    Label _ping, _gold;
    UiBar _hp, _mp, _xp;
    Control _target;
    Label _targetName;
    UiBar _targetHp;
    Control _menu, _death;
    Label _deathText;
    Button _statsBtn;
    ActionButton _attack, _potHp, _potMp;
    readonly ActionButton[] _skills = new ActionButton[3];
    List<SkillDef> _skillDefs = new List<SkillDef>();
    readonly List<GameWindow> _windows = new List<GameWindow>();
    double _nextRefresh;
    int _lastLevel = -1;

    GameClient Client => Ui.Client;

    protected override void Build()
    {
        Joystick = UiKit.Fill(new VirtualJoystick { Name = "Joystick" });
        AddChild(Joystick);
        _touch = UiKit.Fill(new HudTouch { Name = "Dokunma", Joystick = Joystick });
        AddChild(_touch);

        BuildInfo();

        // Sol: sohbet.
        Chat = new ChatPanel { Name = "Sohbet" };
        AddChild(Chat);
        UiKit.Corner(Chat, 0f, 0f, new Vector2(20, 262), new Vector2(760, 330));

        BuildTarget();

        // Sağ üst: menü butonları.
        var menuBtn = UiKit.Button(this, "Menü", ToggleMenu, UiTheme.Dark, UiTheme.FontNormal, 96);
        UiKit.Corner(menuBtn, 1f, 0f, new Vector2(20, 20), new Vector2(170, 96));
        _statsBtn = UiKit.Button(this, "Karakter", () => Toggle(Stats), UiTheme.Dark, UiTheme.FontNormal, 96);
        UiKit.Corner(_statsBtn, 1f, 0f, new Vector2(205, 20), new Vector2(210, 96));
        var invBtn = UiKit.Button(this, "Çanta", () => Toggle(Inventory), UiTheme.Dark, UiTheme.FontNormal, 96);
        UiKit.Corner(invBtn, 1f, 0f, new Vector2(430, 20), new Vector2(170, 96));
        BuildMenu();

        BuildActions();
        BuildDeath();

        // Pencereler.
        Inventory = AddWindow(new InventoryWindow { Name = "Canta" });
        Stats = AddWindow(new StatsWindow { Name = "Karakter" });
        Shop = AddWindow(new ShopWindow { Name = "Tuccar" });
        Market = AddWindow(new MarketWindow { Name = "Pazar" });
        Smith = AddWindow(new SmithWindow { Name = "Demirci" });
        Chest = new ChestWindow { Name = "Sandik" };
        AddChild(Chest);
        Popup = new ItemPopup { Name = "EsyaDetay" };
        AddChild(Popup);
        UiKit.CenterAt(Popup, 0.5f, 0.5f);
        Inventory.Popup = Popup;
        Inventory.OnSellToMarket = slot =>
        {
            Inventory.Close();
            Market.StartSell(slot);
        };

        _touch.Blockers.AddRange(new Control[] { _info.GetParent<Control>(), Chat, menuBtn, _statsBtn, invBtn, _menu, _death, Popup });
        foreach (var w in _windows) _touch.Blockers.Add(w);
        _touch.Blockers.Add(Chest);

        Client.OnPlayerState += _ => RefreshPanels();
        Client.OnInventory += _ => RefreshPanels();
        Client.OnChest += c => Chest.Show(c);
        Client.OnGameData += _ => _lastLevel = -1;
    }

    T AddWindow<T>(T w) where T : GameWindow
    {
        AddChild(w);
        UiKit.CenterAt(w, 0.5f, 0.52f);
        _windows.Add(w);
        return w;
    }

    void BuildInfo()
    {
        var info = new PanelContainer();
        info.AddThemeStyleboxOverride("panel", UiTheme.Box(UiTheme.Dark, 16));
        AddChild(info);
        UiKit.Corner(info, 0f, 0f, new Vector2(20, 20), new Vector2(760, 226));
        var iv = new VBoxContainer();
        iv.AddThemeConstantOverride("separation", 6);
        info.AddChild(iv);
        _info = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, MouseFilter = MouseFilterEnum.Ignore };
        _info.AddThemeFontSizeOverride("normal_font_size", UiTheme.FontSmall + 2);
        _info.AddThemeFontSizeOverride("bold_font_size", UiTheme.FontSmall + 2);
        iv.AddChild(_info);
        _hp = new UiBar(new Color(0.78f, 0.16f, 0.16f), 36);
        _mp = new UiBar(new Color(0.18f, 0.36f, 0.86f), 30);
        _xp = new UiBar(new Color(0.85f, 0.68f, 0.18f), 18);
        iv.AddChild(_hp);
        iv.AddChild(_mp);
        iv.AddChild(_xp);
        var row = new HBoxContainer();
        iv.AddChild(row);
        _gold = UiKit.Label(row, "", UiTheme.FontSmall, UiTheme.Accent);
        _gold.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _ping = UiKit.Label(row, "", UiTheme.FontSmall, UiTheme.TextDim, HorizontalAlignment.Right);
        _ping.AutowrapMode = TextServer.AutowrapMode.Off;
    }

    void BuildTarget()
    {
        var p = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        p.AddThemeStyleboxOverride("panel", UiTheme.Box(UiTheme.Dark, 14));
        AddChild(p);
        UiKit.Corner(p, 0.5f, 0f, new Vector2(0, 20), new Vector2(460, 104));
        p.OffsetLeft += 120; p.OffsetRight += 120; // sol üst bilgi kutusu ile sağ üst butonların arasında
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 4);
        p.AddChild(v);
        _targetName = UiKit.Label(v, "", UiTheme.FontSmall, null, HorizontalAlignment.Center);
        _targetName.AutowrapMode = TextServer.AutowrapMode.Off;
        _targetHp = new UiBar(new Color(0.75f, 0.18f, 0.16f), 30);
        v.AddChild(_targetHp);
        _target = p;
        _target.Visible = false;
    }

    void BuildMenu()
    {
        var p = new PanelContainer();
        p.AddThemeStyleboxOverride("panel", UiTheme.Box(UiTheme.PanelLight, 24));
        AddChild(p);
        UiKit.Corner(p, 1f, 0f, new Vector2(20, 135), new Vector2(460, 340));
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 14);
        p.AddChild(v);
        UiKit.Button(v, "Karakter Seç", () =>
        {
            _menu.Visible = false;
            Ui.BackToCharacterSelect();
        }, null, UiTheme.FontNormal, 96);
        UiKit.Button(v, "Çıkış Yap", () =>
        {
            _menu.Visible = false;
            Ui.Logout();
        }, UiTheme.Danger, UiTheme.FontNormal, 96);
        UiKit.Button(v, "Kapat", () => _menu.Visible = false, null, UiTheme.FontNormal, 86);
        _menu = p;
        _menu.Visible = false;
    }

    void BuildActions()
    {
        // Sağ alt köşe merkezli yay: büyük saldırı butonu, çevresinde skill'ler ve iksirler.
        var anchor = new Control { MouseFilter = MouseFilterEnum.Ignore };
        AddChild(anchor);
        UiKit.Corner(anchor, 1f, 1f, new Vector2(30, 30), new Vector2(560, 560));

        _attack = Action(anchor, "Saldır", new Color(0.62f, 0.2f, 0.18f), 230, new Vector2(560 - 245, 560 - 245),
            () => PlayerCombat.Instance?.AttackButton());
        var center = new Vector2(560 - 130, 560 - 130);
        Vector2 At(float deg, float r) => center + new Vector2(Mathf.Cos(Mathf.DegToRad(deg)), Mathf.Sin(Mathf.DegToRad(deg))) * r;
        float[] angles = { 180f, 225f, 270f };
        for (int i = 0; i < 3; i++)
        {
            int idx = i;
            _skills[i] = Action(anchor, "", new Color(0.24f, 0.3f, 0.5f), 150, At(angles[i], 250) - new Vector2(75, 75), () => UseSkill(idx));
        }
        _potHp = Action(anchor, "Can\nİksiri", new Color(0.6f, 0.15f, 0.22f), 112, At(200, 400) - new Vector2(56, 56), () => PlayerCombat.Instance?.DrinkPotion(true));
        _potMp = Action(anchor, "Mana\nİksiri", new Color(0.17f, 0.27f, 0.62f), 112, At(250, 400) - new Vector2(56, 56), () => PlayerCombat.Instance?.DrinkPotion(false));
    }

    ActionButton Action(Control parent, string text, Color color, float size, Vector2 pos, System.Action onPress)
    {
        var b = new ActionButton(text, color, size) { OnPress = onPress, Position = pos };
        parent.AddChild(b);
        _touch.Buttons.Add(b);
        return b;
    }

    void BuildDeath()
    {
        var dim = UiKit.Fill(new ColorRect { Color = new Color(0.25f, 0, 0, 0.35f), MouseFilter = MouseFilterEnum.Ignore });
        AddChild(dim);
        var box = new PanelContainer { CustomMinimumSize = new Vector2(820, 0) };
        dim.AddChild(box);
        UiKit.CenterAt(box, 0.5f, 0.45f);
        var v = new VBoxContainer();
        box.AddChild(v);
        UiKit.Title(v, "Öldün");
        _deathText = UiKit.Label(v, "", UiTheme.FontSmall, UiTheme.TextDim, HorizontalAlignment.Center);
        UiKit.Button(v, "Şehirde Diril", () => Client.Revive(), UiTheme.AccentDark, UiTheme.FontNormal, 100);
        _death = dim;
        _death.Visible = false;
    }

    // ---------------- Pencereler ----------------

    void Toggle(GameWindow w)
    {
        if (w.Visible) w.Close();
        else
        {
            CloseWindows(w == Inventory ? null : Inventory);
            w.Open();
        }
    }

    void CloseWindows(GameWindow except = null)
    {
        foreach (var w in _windows) if (w != except) w.Close();
        Popup.Visible = false;
        if (except == null) Chest.Close();
    }

    public void OpenShop()
    {
        CloseWindows();
        Shop.Open();
    }

    /// Demirci (eşya yükseltme). slot ≥ 0 ise o eşya seçili açılır.
    public void OpenSmith(int slot = -1)
    {
        CloseWindows();
        Smith.Select(slot);
        Smith.Open();
    }

    public void OpenMarket()
    {
        CloseWindows();
        Market.Open();
        Market.OnOpened();
    }

    void RefreshPanels()
    {
        foreach (var w in _windows) if (w.Visible) w.Refresh();
    }

    // ---------------- Kısayollar ----------------

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (!Visible || GameUI.IsTyping || e is not InputEventKey k || !k.Pressed || k.Echo) return;
        var pc = PlayerCombat.Instance;
        switch (k.Keycode)
        {
            case Key.Space: pc?.AttackButton(); break;
            case Key.Key1: UseSkill(0); break;
            case Key.Key2: UseSkill(1); break;
            case Key.Key3: UseSkill(2); break;
            case Key.Q: pc?.DrinkPotion(true); break;
            case Key.E: pc?.DrinkPotion(false); break;
            case Key.I: Toggle(Inventory); break;
            case Key.C: Toggle(Stats); break;
            case Key.Tab: pc?.ClearTarget(); break;
            default: return;
        }
        GetViewport().SetInputAsHandled();
    }

    void UseSkill(int i)
    {
        if (i >= _skillDefs.Count) return;
        var sk = _skillDefs[i];
        int lvl = Client.Me?.Level ?? 1;
        if (lvl < sk.Level)
        {
            Ui.Toast($"{sk.Name}: seviye {sk.Level}'de açılır");
            return;
        }
        PlayerCombat.Instance?.UseSkill(sk);
    }

    // ---------------- Ekran ----------------

    void ToggleMenu() => _menu.Visible = !_menu.Visible;

    public override void OnShow()
    {
        _menu.Visible = false;
        CloseWindows();
        _nextRefresh = 0;
        _lastLevel = -1;
        Refresh();
    }

    /// Yeni karaktere girilince eski sohbet silinsin.
    public void ResetForNewSession()
    {
        Chat.Clear();
        CloseWindows();
        _lastLevel = -1;
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        UpdateCombat();
        double now = Time.GetTicksMsec() / 1000.0;
        if (now < _nextRefresh) return;
        _nextRefresh = now + 0.5;
        Refresh();
    }

    /// Her kare: çubuklar, hedef, bekleme süreleri.
    void UpdateCombat()
    {
        var me = Client.Me;
        if (me != null)
        {
            _hp.Set(me.MaxHp > 0 ? (float)me.Hp / me.MaxHp : 0, $"{me.Hp} / {me.MaxHp}");
            _mp.Set(me.MaxMp > 0 ? (float)me.Mp / me.MaxMp : 0, $"{me.Mp} / {me.MaxMp}");
            _xp.Set(me.ExpNext > 0 ? (float)me.Exp / me.ExpNext : 1, "");
            _death.Visible = me.Dead;
            if (me.Dead) _deathText.Text = "Şehirde dirildiğinde kaybettiğin XP geri gelmez. Dikkatli ol!";
            if (me.Level != _lastLevel) SetupSkills(me.Level);
        }

        var pc = PlayerCombat.Instance;
        var t = pc?.Target;
        _target.Visible = t != null;
        if (t != null)
        {
            string lvl = t.Level > 0 ? $"Sv {t.Level}  " : "";
            _targetName.Text = lvl + t.DisplayName;
            _targetName.AddThemeColorOverride("font_color", t.Kind == EntityKind.Monster ? new Color(1f, 0.75f, 0.6f) : UiTheme.Text);
            _targetHp.Set(t.MaxHp > 0 ? (float)t.Hp / t.MaxHp : 0, t.MaxHp > 0 ? $"{t.Hp} / {t.MaxHp}" : "");
        }

        for (int i = 0; i < _skills.Length; i++)
        {
            var b = _skills[i];
            if (i >= _skillDefs.Count)
            {
                b.Visible = false;
                continue;
            }
            b.Visible = true;
            var sk = _skillDefs[i];
            double left = pc?.CooldownLeft(sk.Id) ?? 0;
            b.Cooldown = pc?.CooldownFraction(sk.Id) ?? 0;
            b.CooldownText = left > 0 ? $"{left:0.0}" : "";
            bool noMp = me != null && me.Mp < sk.Mp;
            b.Color = noMp ? new Color(0.2f, 0.22f, 0.3f) : new Color(0.24f, 0.3f, 0.5f);
        }
        if (pc != null)
        {
            _potHp.Badge = pc.PotionCount(true).ToString();
            _potMp.Badge = pc.PotionCount(false).ToString();
        }
    }

    void SetupSkills(int level)
    {
        var c = Client.World?.Character;
        if (c == null || !GameDB.Ready) return;
        _lastLevel = level;
        _skillDefs = GameDB.SkillsOf(c.Class);
        for (int i = 0; i < _skills.Length && i < _skillDefs.Count; i++)
        {
            var sk = _skillDefs[i];
            _skills[i].Text = WrapName(sk.Name);
            _skills[i].Locked = level < sk.Level;
            _skills[i].Badge = level < sk.Level ? $"Sv {sk.Level}" : $"{sk.Mp} MP";
        }
    }

    static string WrapName(string n)
    {
        int sp = n.IndexOf(' ');
        return sp > 0 ? n.Substring(0, sp) + "\n" + n.Substring(sp + 1) : n;
    }

    void Refresh()
    {
        var w = Client.World;
        if (w?.Character == null) return;
        var c = w.Character;
        var me = Client.Me;
        int level = me?.Level ?? c.Level;
        _info.Text = $"[b]{UiKit.EscapeBb(c.Name)}[/b]   Sv {level}   {GameTexts.ClassName(c.Class)}   " +
                     $"[color=#{UiKit.Hex(GameTexts.FactionColor(c.Faction))}]{GameTexts.FactionName(c.Faction)}[/color]";
        _gold.Text = me != null ? $"{me.Gold:N0} Gold" : "";
        int ms = Client.PingMs;
        int near = WorldView.Instance?.PlayerCount ?? 0;
        _ping.Text = $"Yakında {near} oyuncu · Ping {(ms > 0 ? ms + " ms" : "-")}";
        _ping.AddThemeColorOverride("font_color", ms <= 0 ? UiTheme.TextDim
            : ms < 120 ? new Color(0.5f, 0.88f, 0.5f) : ms < 250 ? new Color(0.88f, 0.75f, 0.38f) : UiTheme.Error);
        _statsBtn.Text = me != null && me.FreePoints > 0 ? $"Karakter +{me.FreePoints}" : "Karakter";
        // Dükkân/pazar penceresi açıkken uzaklaşınca kapansın.
        if (Shop.Visible) Shop.Refresh();
        if (Smith.Visible && !(PlayerCombat.Instance?.NearNpc("demirci") ?? true)) Smith.Close();
        if (Market.Visible && !(PlayerCombat.Instance?.NearNpc("pazarci") ?? true)) Market.Close();
    }

    public override void OnBack()
    {
        foreach (var w in _windows)
            if (w.Visible)
            {
                w.Close();
                return;
            }
        ToggleMenu();
    }
}
