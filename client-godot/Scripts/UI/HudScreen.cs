// Oyun içi ekran (HUD):
//   sol üst  : küçük oyuncu kutusu (portre, ad, HP / MP çubukları, Gold); altında sıradaki görev
//   sol alt  : sohbet (PvP'de kim kimi yendi de buraya düşer), sağında dövüş kaydı (kullandığın skill'ler, hasar)
//   sağ      : küçük haritanın solunda, skill bölümünün üstünde parti üyeleri (ad, HP / MP çubuğu)
//   başka oyuncuların canı sadece dokunup seçince, sayısız çubuk olarak görünür (hedef kutusu ve baş üstü)
//   en üst   : etkinlik duyurusu kayan yazı (EventTicker; dokunmayı engellemez, görünürken üst ortadakiler aşağı kayar)
//   üst orta : seçili hedefin adı ve canı
//   sağ      : küçük haritanın solunda etkinlik başvuru simgesi (EventJoinDock; parti listesi altına kayar);
//              ortada etkinlik penceresi açılmaz
//   sağ üst  : ikonlu Çanta, Karakter, Menü (Menü tam ekran menüyü açar)
//   sol alt  : joystick
//   sağ alt  : büyük saldırı küresi (Saldır / Durdur), üstünde ve solunda L biçiminde 10 yuva
//              (1-8, Q, E): üstte 4'lü sıra, solda 2 sütun × 3 sıra. Yuvalara
//              hangi skill'in ya da iksirin konacağını oyuncu seçer (kalem butonu / Menü → Yetenekler).
//   en alt   : boydan boya XP şeridi
//   boş alan : dokun = hedef seç / sandık aç / NPC ile konuş; sürükle = kamera
// Bilgisayarda kısayollar: Boşluk saldır/durdur, 1-8 ve Q/E yuvalar, I çanta, C karakter, M menü, Tab hedef bırak.

using System.Collections.Generic;
using Godot;
using Mmo.Net;
using Mmo.Net.Proto;

public partial class HudScreen : UiScreen
{
    public ChatPanel Chat { get; private set; }
    public CombatLog CombatLog { get; private set; }
    public VirtualJoystick Joystick { get; private set; }
    public ItemPopup Popup { get; private set; }
    public InventoryWindow Inventory { get; private set; }
    public StatsWindow Stats { get; private set; }
    public ShopWindow Shop { get; private set; }
    public ChestWindow Chest { get; private set; }
    public MarketWindow Market { get; private set; }
    public TreasuryWindow Treasury { get; private set; }
    public MountWindow Mounts { get; private set; }
    public GateWindow Gates { get; private set; }
    public PvpWindow Pvp { get; private set; }
    public EventsWindow Events { get; private set; }
    public DuelWindow DuelWin { get; private set; }
    public DuelBanner DuelBanner { get; private set; }
    bool _duelBar; // Düello maçında: skill barı turnuvanın ortak skill'leri (kaydedilmez)
    public SmithWindow Smith { get; private set; }
    public BankWindow Bank { get; private set; }
    public KahyaWindow Kahya { get; private set; }
    public QuestLogWindow Quests { get; private set; }
    public EventJoinDock EventJoin { get; private set; }
    public EventBanner EventBanner { get; private set; }
    public EventTicker Ticker { get; private set; }
    public PartyFrame PartyFrame { get; private set; }
    public PartyInvitePanel PartyInvite { get; private set; }
    public PartyWindow Party { get; private set; }
    public ClanWindow Clan { get; private set; }
    public ClanInvitePanel ClanInvite { get; private set; }
    public TradeWindow Trade { get; private set; }
    public TradeInvitePanel TradeInvite { get; private set; }
    public FriendsWindow Friends { get; private set; }
    public MailWindow MailWin { get; private set; }
    public FriendInvitePanel FriendInvite { get; private set; }

    HudTouch _touch;
    RichTextLabel _info;
    Label _ping, _gold;
    UiBar _hp, _mp;
    XpStrip _xp;
    PortraitView _portrait;
    Control _playerPanel, _topRight;
    IconButton _menuBtn;
    HudMenu _gameMenu;
    SettingsPanel _settings;
    MiniMap _miniMap;
    QuestTracker _questTracker;
    WorldMapWindow _worldMap;
    Control _target;
    Label _targetName;
    UiBar _targetHp;
    KontrolSatiri _targetCc, _myCc;
    BuffSatiri _myBuffs;
    Button _partyInviteBtn, _tradeBtn, _clanInviteBtn, _friendBtn;
    Control _death;
    Label _deathText;
    IconButton _statsBtn;
    ActionButton _attack;
    IconButton _editBar;
    ActionBarEditor _barEditor;
    PanelContainer _aimBar;  // yere atılan büyüde nişan alırken: ne yapılacağı ve İptal
    Label _aimText;

    // Yuva içerikleri: "skill:<id>", PotHp, PotMp ya da "" (boş). Sıra: 0-3 = 1-4, 4-5 = Q/E, 6-9 = 5-8
    // (eski 6 yuvalı kayıtlar olduğu gibi okunur, yeni dört yuva boş eklenir).
    public const string PotHp = "iksir_can", PotMp = "iksir_mana";
    public static string SkillAction(string id) => "skill:" + id;
    /// Yuvaya konan binek: basınca biner, binekteyken basınca iner.
    public static string MountAction(string id) => "binek:" + id;
    /// Yuvaya konan yardımcı (peri): basınca çağrılır, yanındayken basınca gider.
    public static string CompanionAction(string id) => "yardimci:" + id;
    public const int SlotCount = 10;
    static readonly string[] SlotKeys = { "1", "2", "3", "4", "Q", "E", "5", "6", "7", "8" };
    readonly ActionButton[] _slots = new ActionButton[SlotCount];
    string[] _bar = new string[SlotCount];
    // İki ayrı diziliş: canavar keserken (Normal) ve karşı ırka saldırırken (PvP). _bar seçili olanı gösterir.
    string[] _barNormal = new string[SlotCount], _barPvp = new string[SlotCount];
    bool _pvpMode;
    ModeSwitch _modeSwitch;
    long _barChar = long.MinValue;
    List<SkillDef> _skillDefs = new List<SkillDef>();
    public string[] ActionBar => _bar;
    public ActionButton SlotButton(int i) => _slots[i];
    public ActionBarEditor BarEditor => _barEditor;
    public bool PvpMode => _pvpMode;
    public ModeSwitch ModeSwitchButton => _modeSwitch;
    readonly List<GameWindow> _windows = new List<GameWindow>();
    public NpcPrompt NpcPrompt { get; private set; }
    /// NPC'nin açtığı bir pencere açık mı (tüccar, demirci, banka, Kâhya, pazar, hazine, geçit, PvP)? Boşta pil ekranı
    /// bu sırada açılmaz.
    public bool NpcPenceresiAcik => Shop.Visible || Smith.Visible || Bank.Visible || Kahya.Visible || Market.Visible ||
                                    Treasury.Visible || Gates.Visible || Pvp.Visible;
    double _nextRefresh;
    int _lastLevel = -1;
    uint _lastTargetId;

    GameClient Client => Ui.Client;

    protected override void Build()
    {
        Joystick = UiKit.Fill(new VirtualJoystick { Name = "Joystick" });
        AddChild(Joystick);
        _touch = UiKit.Fill(new HudTouch { Name = "Dokunma", Joystick = Joystick });
        AddChild(_touch);

        BuildInfo();

        // Sol alt: sohbet (XP şeridinin hemen üstünde), sağında dövüş kaydı.
        Chat = new ChatPanel { Name = "Sohbet" };
        AddChild(Chat);
        UiKit.Corner(Chat, 0f, 1f, new Vector2(20, ChatBottom), new Vector2(ChatW, ChatH));
        CombatLog = new CombatLog { Name = "DovusKaydi" };
        AddChild(CombatLog);
        UiKit.Corner(CombatLog, 0f, 1f, new Vector2(20 + ChatW + 10, ChatBottom), new Vector2(LogW, ChatH - 76));
        Chat.SystemSink = CombatLog.AddInfo;
        // Joystick'in duruş yeri sohbetin üstüne çıksın (parmak nereye değerse orada belirir).
        Joystick.RestBottom = ChatBottom + ChatH + 40;

        BuildTarget();

        // Sağ üst: ikonlu yuvarlak butonlar.
        var top = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        top.AddThemeConstantOverride("separation", 14);
        AddChild(top);
        UiKit.Corner(top, 1f, 0f, new Vector2(20, 14), new Vector2(TopRightW, 142));
        var homeBtn = new IconButton("sehir", "Dönüş", 108);
        homeBtn.Pressed += ReturnToCity;
        top.AddChild(homeBtn);
        var invBtn = new IconButton("canta", "Çanta", 108);
        invBtn.Pressed += () => Toggle(Inventory);
        top.AddChild(invBtn);
        _statsBtn = new IconButton("kisi", "Karakter", 108);
        _statsBtn.Pressed += () => Toggle(Stats);
        top.AddChild(_statsBtn);
        var menuBtn = _menuBtn = new IconButton("menu", "Menü", 108);
        menuBtn.Pressed += ToggleMenu;
        top.AddChild(menuBtn);
        _topRight = top;

        _xp = new XpStrip { Name = "XP" };
        AddChild(_xp);
        _xp.AnchorLeft = 0; _xp.AnchorRight = 1; _xp.AnchorTop = _xp.AnchorBottom = 1;
        _xp.OffsetLeft = 0; _xp.OffsetRight = 0; _xp.OffsetTop = -44; _xp.OffsetBottom = 0;

        BuildActions();
        BuildDeath();

        // Sol üst, oyuncu kutusunun altında: sıradaki harita görevi. Dokununca Görevler (Harita Görevleri).
        // NPC düğmesinden, pencerelerden ve büyük haritadan önce eklenir: onların altında kalır.
        _questTracker = new QuestTracker { Name = "GorevTakip" };
        AddChild(_questTracker);
        UiKit.Corner(_questTracker, 0f, 0f, new Vector2(20, 16 + InfoH + 10), new Vector2(InfoW, 0));
        _questTracker.OnOpen = () => { CloseWindows(); Quests.OpenMap(); };

        // NPC'nin yanına gelince üstünde "Aç" düğmesi (pencerelerin altında kalır).
        NpcPrompt = new NpcPrompt { Name = "NpcDugmesi" };
        AddChild(NpcPrompt);
        NpcPrompt.Hidden = () => _windows.Exists(w => w.Visible);

        // Pencereler.
        Inventory = AddWindow(new InventoryWindow { Name = "Canta" });
        Stats = AddWindow(new StatsWindow { Name = "Karakter" });
        Shop = AddWindow(new ShopWindow { Name = "Tuccar" });
        Market = AddWindow(new MarketWindow { Name = "Pazar" });
        Treasury = AddWindow(new TreasuryWindow { Name = "Hazinedar" });
        Smith = AddWindow(new SmithWindow { Name = "Demirci" });
        Bank = AddWindow(new BankWindow { Name = "Banka" });
        Kahya = AddWindow(new KahyaWindow { Name = "Kahya" });
        Quests = AddWindow(new QuestLogWindow { Name = "Gorevler" });
        Party = AddWindow(new PartyWindow { Name = "Parti" });
        Clan = AddWindow(new ClanWindow { Name = "Klan" });
        // Parti listesi: sağda, küçük haritanın solunda (skill bölümünün üstü), üst üste en fazla 8 satır.
        PartyFrame = new PartyFrame { Name = "PartiListesi" };
        AddChild(PartyFrame);
        UiKit.Corner(PartyFrame, 1f, 0f, new Vector2(24 + 270 + 12, 166), new Vector2(PartyRow.Width, 0)); // boyu satır sayısına göre uzar (boş yer dokunmayı engellemesin)
        Mounts = AddWindow(new MountWindow { Name = "Binek" });
        Gates = AddWindow(new GateWindow { Name = "Gecit" });
        Events = AddWindow(new EventsWindow { Name = "Etkinlikler" });
        DuelWin = AddWindow(new DuelWindow { Name = "Duello" });
        Events.OnOpenDuel = () => { Events.Close(); DuelWin.Request(); };
        Pvp = AddWindow(new PvpWindow { Name = "PvP" });
        Trade = AddWindow(new TradeWindow { Name = "Takas" });
        Friends = AddWindow(new FriendsWindow { Name = "Arkadaslar" });
        MailWin = AddWindow(new MailWindow { Name = "Posta" });
        Friends.OnWhisper = n => Chat.StartWhisper(n);
        Friends.OnMail = n => { CloseWindows(); MailWin.ComposeTo(n); };
        Chest = new ChestWindow { Name = "Sandik" };
        AddChild(Chest);
        EventBanner = new EventBanner { Name = "EtkinlikSeridi" };
        AddChild(EventBanner);
        // Düello maçının şeridi: etkinlik şeridiyle aynı yerde (maçtayken etkinlikte olunmaz).
        DuelBanner = new DuelBanner { Name = "DuelloSeridi" };
        AddChild(DuelBanner);
        DuelBanner.AnchorLeft = DuelBanner.AnchorRight = 0.5f;
        DuelBanner.AnchorTop = DuelBanner.AnchorBottom = 0f;
        DuelBanner.OffsetLeft = -150; DuelBanner.OffsetRight = 450;
        DuelBanner.OffsetTop = 24; DuelBanner.OffsetBottom = 110;
        // Üst ortada, sol üstteki karakter panelinin sağında.
        EventBanner.AnchorLeft = EventBanner.AnchorRight = 0.5f;
        EventBanner.AnchorTop = EventBanner.AnchorBottom = 0f;
        EventBanner.OffsetLeft = -150; EventBanner.OffsetRight = 450;
        EventBanner.OffsetTop = 24; EventBanner.OffsetBottom = 84;
        // Kayan duyuru: en üstte, oyuncu kutusu ile sağ üst butonların arasındaki boşlukta, ince şerit.
        Ticker = new EventTicker { Name = "KayanDuyuru" };
        AddChild(Ticker);
        Ticker.AnchorLeft = 0; Ticker.AnchorRight = 1; Ticker.AnchorTop = Ticker.AnchorBottom = 0;
        Ticker.OffsetLeft = 20 + InfoW + 16; Ticker.OffsetRight = -(20 + TopRightW + 16);
        Ticker.OffsetTop = 0; Ticker.OffsetBottom = EventTicker.H;
        Ticker.OnShown = ShiftTopCenter;
        // Başvuru simgesi: sağ kenarda, küçük haritanın hemen solunda (birden çok etkinlik yan yana, sağdan sola).
        // Simge varken parti listesi simgenin altına kayar.
        EventJoin = new EventJoinDock { Name = "EtkinlikBasvuru" };
        AddChild(EventJoin);
        UiKit.Corner(EventJoin, 1f, 0f, new Vector2(24 + 270 + 12, 166), new Vector2(700, EventJoinDock.Icon));
        EventJoin.OnCountChanged = n =>
        {
            float top = 166 + (n > 0 ? EventJoinDock.Icon + 10 : 0);
            float d = top - PartyFrame.OffsetTop;
            PartyFrame.OffsetTop += d;
            PartyFrame.OffsetBottom += d;
        };
        PartyInvite = new PartyInvitePanel { Name = "PartiDaveti" };
        AddChild(PartyInvite);
        UiKit.CenterAt(PartyInvite, 0.5f, 0.3f);
        ClanInvite = new ClanInvitePanel { Name = "KlanDaveti" };
        AddChild(ClanInvite);
        UiKit.CenterAt(ClanInvite, 0.5f, 0.3f);
        TradeInvite = new TradeInvitePanel { Name = "TakasIstegi" };
        AddChild(TradeInvite);
        UiKit.CenterAt(TradeInvite, 0.5f, 0.3f);
        FriendInvite = new FriendInvitePanel { Name = "ArkadaslikIstegi" };
        AddChild(FriendInvite);
        UiKit.CenterAt(FriendInvite, 0.5f, 0.3f);
        Popup = new ItemPopup { Name = "EsyaDetay" };
        AddChild(Popup);
        UiKit.CenterAt(Popup, 0.5f, 0.5f);
        Inventory.Popup = Popup;
        Bank.Popup = Popup;
        Smith.Popup = Popup;
        Trade.Popup = Popup;
        MailWin.Popup = Popup;
        Pvp.Popup = Popup;
        Inventory.OnSellToMarket = slot =>
        {
            Inventory.Close();
            Market.StartSell(slot);
        };

        // Sağ üst, butonların altında: küçük harita. Dokununca büyük harita.
        _miniMap = new MiniMap { Name = "MiniHarita" };
        AddChild(_miniMap);
        UiKit.Corner(_miniMap, 1f, 0f, new Vector2(24, 166), new Vector2(270, 300));
        _worldMap = UiKit.Fill(new WorldMapWindow { Name = "Harita" });
        AddChild(_worldMap);
        _miniMap.OnOpen = ToggleWorldMap;

        // Tam ekran menü en üstte dursun.
        _gameMenu = UiKit.Fill(new HudMenu { Name = "Menu" });
        AddChild(_gameMenu);
        _gameMenu.OnInventory = () => Toggle(Inventory);
        _gameMenu.OnStats = () => Toggle(Stats);
        _gameMenu.OnReturnToCity = ReturnToCity;
        _gameMenu.OnMap = ToggleWorldMap;
        _gameMenu.OnQuests = () => Toggle(Quests);
        _gameMenu.OnSwitchCharacter = () => Ui.BackToCharacterSelect();
        _gameMenu.OnLogout = () => Ui.ShowConfirm("Çıkış Yap", "Hesabından çıkış yapılsın mı?", "Çıkış Yap", () => Ui.Logout());
        // Pazar her yerden açılır; oyuncu tezgâhları şehrin pazar meydanında durur.
        _gameMenu.OnMarket = OpenMarket;

        // Yuva düzenleyici: menünün de üstünde (menüden açılır).
        _barEditor = new ActionBarEditor { Name = "YuvaDuzenle" };
        AddChild(_barEditor);
        _barEditor.Slots = _slots;
        _barEditor.GetBar = () => _bar;
        _barEditor.SetBar = b => { _bar = b; if (_pvpMode) _barPvp = b; else _barNormal = b; SaveBar(); ApplySlots(); };
        _barEditor.OnReset = () => { _barEditor.SetBar(DefaultBar()); _barEditor.Refresh(); };
        _barEditor.GetPvp = () => _pvpMode;
        _barEditor.SetPvp = p => SetPvpMode(p, false);
        _gameMenu.OnSkills = OpenActionEditor;
        _gameMenu.OnParty = () => Toggle(Party);
        _gameMenu.OnMounts = () => Toggle(Mounts);
        _gameMenu.OnFriends = () => { CloseWindows(); Friends.Request(); };
        _gameMenu.OnMail = () => { CloseWindows(); MailWin.Request(); };
        Mounts.OnPlaceInBar = OpenActionEditor;
        Client.OnMountState += _ => ApplySlots();
        PlayerCombat.NpcInteracted += OnNpcInteracted;

        // Ayarlar (grafik kalitesi): menüden açılır, en üstte durur.
        _settings = UiKit.Fill(new SettingsPanel { Name = "Ayarlar" });
        AddChild(_settings);
        _gameMenu.OnSettings = OpenSettings;
        _gameMenu.OnPhoto = () => { CloseWindows(); FotoModu.Instance?.Ac(); };

        _touch.Blockers.AddRange(new Control[] { _playerPanel, Chat, _topRight, _miniMap, _questTracker, _worldMap, _gameMenu, _death, Popup, _barEditor, _editBar, _modeSwitch, _settings, PartyInvite, _partyInviteBtn, TradeInvite, _tradeBtn, ClanInvite, _clanInviteBtn, FriendInvite, _friendBtn });
        _touch.Blockers.Add(PartyFrame);
        foreach (var w in _windows) _touch.Blockers.Add(w);
        _touch.HitBlockers.Add(EventJoin.HitTest);
        _touch.Blockers.Add(Chest);

        // Skill yuvasına uzun basınca açılan bilgi kutusu.
        ActionButton.Tip = new SkillTip { Name = "SkillBilgi" };
        AddChild(ActionButton.Tip);

        // Eşya sürükle bırak katmanı (her şeyin üstünde çizilir, dokunuşları engellemez).
        AddChild(UiKit.Fill(new SlotDrag { Name = "Surukle" }));

        Client.OnPlayerState += _ => RefreshPanels();
        Client.OnInventory += _ => RefreshPanels();
        Client.OnChest += c => Chest.Show(c);
        Client.OnRewardState += OnRewards;
        Client.OnBoxOpened += OnBoxOpened;
        Client.OnServerError += OnBoxError;
        // Etkinlik daveti ortada pencere açmaz: kenarda yanıp sönen simge (PvP'de, dövüşte de aynı).
        Client.OnEventInvite += inv => EventJoin.Add(inv);
        Client.OnEventStatus += st => EventBanner.Set(st);
        Client.OnDuelState += st =>
        {
            DuelBanner.Set(st);
            if (st.Active != _duelBar || st.Active) SetupSkills(Client.Me?.Level ?? 1);
        };
        _gameMenu.OnEvents = () => { CloseWindows(); Events.Request(); };
        _gameMenu.OnClan = () => { CloseWindows(); Clan.Request(); };
        Client.OnClanInvite += inv => ClanInvite.Show(inv);
        Client.OnEventNotice += n => Ticker.Enqueue(n.Text); // eski sunucu
        Client.OnChat += m => { if (m.Channel == ChatChannel.ChatEvent) Ticker.Enqueue(m.Text); };
        Chat.CanJoinEvent = EventJoin.Has;
        Chat.JoinEvent = EventJoin.Join;
        Client.OnPartyInvite += inv => PartyInvite.Show(inv);
        Client.OnTradeInvite += inv => TradeInvite.Show(inv);
        // Arkadaş listesi ve posta (0.85.0)
        Client.OnFriendInvite += inv => { FriendInvite.Show(inv); UpdateMenuDot(); };
        // Pencerelerin kendi yenilemesi pencerede (Listen); burada yalnız menüdeki kırmızı nokta.
        Client.OnFriendList += _ => UpdateMenuDot();
        Client.OnMailList += _ => UpdateMenuDot();
        Client.OnMailNotice += n =>
        {
            UpdateMenuDot();
            if (!string.IsNullOrEmpty(n.FromName))
            {
                string what = n.Returned ? $"Posta iade edildi: {n.FromName} almadı · {n.Subject}" : $"Yeni posta: {n.FromName} · {n.Subject}";
                Ui.Toast(what, 4);
                Chat.AddSystem(what + " (Menü → Posta)", new Color(1f, 0.85f, 0.45f));
                if (MailWin.Visible) Client.MailListRequest();
            }
        };
        Client.OnTradeState += st => { if (st != null && st.Open) TradeInvite.Visible = false; };
        Client.OnPartyState += st => PartyFrame.Set(st);
        Client.OnGameData += _ => { _lastLevel = -1; _rewardHinted = false; EventBanner.Visible = false; EventJoin.Clear(); Ticker.Clear(); PartyInvite.Visible = false; TradeInvite.Visible = false; ClanInvite.Visible = false; FriendInvite.Visible = false; };
    }

    /// NPC'ye varınca türüne göre penceresini aç (PlayerCombat.NpcInteracted).
    void OnNpcInteracted(RemoteEntity e)
    {
        if (!IsInstanceValid(e)) return;
        if (e.Kind == EntityKind.Stall) OpenStall(e.DisplayName, e.Title);
        else if (e.TypeId == "tuccar") OpenShop();
        else if (e.TypeId == "hazinedar") OpenTreasury();
        else if (e.TypeId == "tellal") OpenMarket();
        else if (e.TypeId == "demirci") OpenSmith();
        else if (e.TypeId == GateView.TypeId) OpenGates();
        else if (e.TypeId == "pvp_tuccar") OpenPvp();
        else if (e.TypeId == "bankaci") OpenBank();
        else if (e.TypeId == "kahya") OpenKahya();
    }

    public override void _Notification(int what)
    {
        // Statik olay silinmiş ekranı tutmasın.
        if (what == NotificationPredelete) PlayerCombat.NpcInteracted -= OnNpcInteracted;
    }

    // Sol üst oyuncu kutusu ve sol alt sohbet / dövüş kaydı ölçüleri.
    const float InfoW = 520, InfoH = 128;
    const float TopRightW = 4 * 108 + 3 * 14;
    const float ChatW = 600, ChatH = 300, LogW = 440, ChatBottom = 52; // ChatBottom: XP şeridinin (44) üstü

    T AddWindow<T>(T w) where T : GameWindow
    {
        AddChild(w);
        UiKit.CenterAt(w, 0.5f, 0.52f);
        _windows.Add(w);
        return w;
    }

    void BuildInfo()
    {
        // Sol üst: portre + ad satırı, HP / MP, Gold ve ping.
        var info = new PanelContainer();
        info.AddThemeStyleboxOverride("panel", HudArt.PanelBox(8, 0.55f, 18));
        AddChild(info);
        UiKit.Corner(info, 0f, 0f, new Vector2(20, 16), new Vector2(InfoW, InfoH));
        _playerPanel = info;
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        info.AddChild(row);
        _portrait = new PortraitView(104);
        row.AddChild(_portrait);
        var iv = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
        iv.AddThemeConstantOverride("separation", 3);
        iv.Alignment = BoxContainer.AlignmentMode.Center;
        row.AddChild(iv);
        _info = new RichTextLabel { BbcodeEnabled = true, FitContent = true, ScrollActive = false, AutowrapMode = TextServer.AutowrapMode.Off, MouseFilter = MouseFilterEnum.Ignore };
        _info.AddThemeFontSizeOverride("normal_font_size", UiTheme.FontSmall - 8);
        _info.AddThemeFontSizeOverride("bold_font_size", UiTheme.FontSmall - 4);
        _info.AddThemeConstantOverride("outline_size", 5);
        _info.AddThemeColorOverride("font_outline_color", new Color(0, 0, 0, 0.8f));
        iv.AddChild(_info);
        _hp = new UiBar(new Color(0.82f, 0.16f, 0.14f), 24);
        _mp = new UiBar(new Color(0.2f, 0.42f, 0.92f), 20);
        iv.AddChild(_hp);
        iv.AddChild(_mp);
        var line = new HBoxContainer();
        iv.AddChild(line);
        _gold = UiKit.Label(line, "", UiTheme.FontSmall - 10, HudArt.Gold);
        _gold.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _ping = UiKit.Label(line, "", UiTheme.FontSmall - 12, UiTheme.TextDim, HorizontalAlignment.Right);
        _ping.AutowrapMode = TextServer.AutowrapMode.Off;
    }

    /// Kayan duyuru görünürken üst ortadakiler (hedef kutusu, etkinlik şeridi, hedef butonları, nişan çubuğu, buff çubuğu)
    /// şeridin altına kayar: duyuru hiçbir arayüzün üstüne binmesin.
    float _topShift;
    void ShiftTopCenter(bool tickerOn)
    {
        float want = tickerOn ? EventTicker.H - 14 : 0;
        float d = want - _topShift;
        if (d == 0) return;
        _topShift = want;
        foreach (var c in new Control[] { _target, EventBanner, _partyInviteBtn, _tradeBtn, _friendBtn, _aimBar, _myBuffs })
        {
            if (c == null) continue;
            c.OffsetTop += d;
            c.OffsetBottom += d;
        }
    }

    void BuildTarget()
    {
        var p = new PanelContainer { MouseFilter = MouseFilterEnum.Ignore };
        p.AddThemeStyleboxOverride("panel", HudArt.PanelBox(12, 0.6f, 18));
        AddChild(p);
        UiKit.Corner(p, 0.5f, 0f, new Vector2(0, 20), new Vector2(460, 104));
        p.OffsetLeft += 140; p.OffsetRight += 140; // sol üst bilgi kutusu ile sağ üst butonların arasında
        var v = new VBoxContainer();
        v.AddThemeConstantOverride("separation", 4);
        p.AddChild(v);
        _targetName = UiKit.Label(v, "", UiTheme.FontSmall, null, HorizontalAlignment.Center);
        _targetName.AutowrapMode = TextServer.AutowrapMode.Off;
        _targetHp = new UiBar(new Color(0.75f, 0.18f, 0.16f), 30);
        v.AddChild(_targetHp);
        // Hedefin kontrol etkileri (simge + kalan süre).
        _targetCc = new KontrolSatiri(40) { Visible = false };
        v.AddChild(_targetCc);
        _target = p;
        // Kendi kontrol etkilerin: ekranın ortasında, karakterin hemen altında.
        _myCc = new KontrolSatiri(60) { Visible = false };
        AddChild(_myCc);
        UiKit.Corner(_myCc, 0.5f, 0.64f, new Vector2(0, 0), new Vector2(520, 90));
        // Buff çubuğu: sol üstteki oyuncu kutusunun sağında (SC'ler, Şifacı buff'ları; üstlerinde kalan süre).
        _myBuffs = new BuffSatiri(62) { Visible = false };
        AddChild(_myBuffs);
        UiKit.Corner(_myBuffs, 0f, 0f, new Vector2(20 + InfoW + 10, 22), new Vector2(330, 62));
        _target.Visible = false;

        // Dokunduğun oyuncu kendi ırkındansa ve partinde değilse: "Partiye davet".
        _partyInviteBtn = UiKit.Button(this, "Partiye davet", InviteTarget, new Color(0.16f, 0.36f, 0.5f), UiTheme.FontSmall, 64);
        UiKit.Corner(_partyInviteBtn, 0.5f, 0f, new Vector2(0, 132), new Vector2(300, 64));
        _partyInviteBtn.OffsetLeft += 140; _partyInviteBtn.OffsetRight += 140;
        _partyInviteBtn.Visible = false;

        // Dokunduğun herhangi bir oyuncuyla (ırkı fark etmez): "Takas".
        _tradeBtn = UiKit.Button(this, "Takas", TradeTarget, new Color(0.5f, 0.38f, 0.12f), UiTheme.FontSmall, 64);
        UiKit.Corner(_tradeBtn, 0.5f, 0f, new Vector2(0, 132), new Vector2(300, 64));
        _tradeBtn.OffsetLeft += 140; _tradeBtn.OffsetRight += 140;
        _tradeBtn.Visible = false;

        // Klandaysan (Lider ya da Yardımcı) ve dokunduğun oyuncu kendi ırkından, klansızsa: "Klana davet" (0.87.0).
        _clanInviteBtn = UiKit.Button(this, "Klana davet", ClanInviteTarget, new Color(0.18f, 0.42f, 0.2f), UiTheme.FontSmall, 64);
        UiKit.Corner(_clanInviteBtn, 0.5f, 0f, new Vector2(0, 132), new Vector2(300, 64));
        _clanInviteBtn.OffsetLeft += 140; _clanInviteBtn.OffsetRight += 140;
        _clanInviteBtn.Visible = false;

        // Arkadaş ekle (0.89.0): dokunduğun kendi ırkından oyuncu arkadaş listende değilse: "Arkadaş ekle".
        _friendBtn = UiKit.Button(this, "Arkadaş ekle", FriendTarget, new Color(0.12f, 0.42f, 0.38f), UiTheme.FontSmall, 64);
        UiKit.Corner(_friendBtn, 0.5f, 0f, new Vector2(0, 132), new Vector2(300, 64));
        _friendBtn.OffsetLeft += 140; _friendBtn.OffsetRight += 140;
        _friendBtn.Visible = false;
    }

    void BuildActions()
    {
        // Sağ alt: büyük saldırı küresi; üstünde 4'lü sıra, solunda 2 sütun × 3 sıra = L biçiminde 10 yuva.
        // Hepsi aynı boyda. Henüz skill'i olmayan yuvalar boş daire olarak görünür.
        //
        //   6  5  3  4
        //   7  2  [Saldır]
        //   8  1  [      ]
        //   E  Q   Düzenle
        var anchor = new Control { MouseFilter = MouseFilterEnum.Ignore };
        AddChild(anchor);
        const float boxW = 520, boxH = 520;
        UiKit.Corner(anchor, 1f, 1f, new Vector2(24, 44), new Vector2(boxW, boxH));

        const float attack = 228, slot = 108, gap = 18, pitch = slot + 26;
        var center = new Vector2(boxW - 140, boxH - 270);
        float inner = attack / 2 + gap + slot / 2; // saldırı küresine bitişik sütun/sıra
        float outer = inner + pitch;
        Vector2 At(float x, float y) => center + new Vector2(x, y);
        _attack = Action(anchor, ActionButton.Kind.Attack, attack, center, () => PlayerCombat.Instance?.AttackButton());
        // Yuva sırası SlotKeys ile aynı: 1-4 küreye en yakın dört yuva (soldan yukarı doğru), Q/E en alt sıra
        // (varsayılan iksirler), 5-8 dış köşe ve dış sütun.
        Vector2[] pos =
        {
            At(-inner, -inner + 2 * pitch), // 1
            At(-inner, -inner + pitch),     // 2
            At(-inner + pitch, -inner),     // 3
            At(-inner + 2 * pitch, -inner), // 4
            At(-inner, -inner + 3 * pitch), // Q
            At(-outer, -inner + 3 * pitch), // E
            At(-inner, -inner),             // 5
            At(-outer, -inner),             // 6
            At(-outer, -inner + pitch),     // 7
            At(-outer, -inner + 2 * pitch), // 8
        };
        for (int i = 0; i < SlotCount; i++)
        {
            int idx = i;
            _slots[i] = Action(anchor, i == 4 || i == 5 ? ActionButton.Kind.Item : ActionButton.Kind.Skill, slot, pos[i], () => UseSlot(idx));
            _slots[i].Slot = SlotKeys[i];
        }

        // Yuvaları düzenle: saldırı küresinin altında, Q yuvasının sağında.
        _editBar = new IconButton("yetenek", "Düzenle", 80);
        _editBar.Pressed += OpenActionEditor;
        anchor.AddChild(_editBar);
        _editBar.MouseFilter = MouseFilterEnum.Stop;
        _editBar.Position = new Vector2(center.X + 10, pos[4].Y - 57);

        // Skill bölümünün sol altı (E yuvasının solu): Normal / PvP seçimi. Her modun yuva dizilişi ayrı saklanır.
        _modeSwitch = new ModeSwitch(new Vector2(240, 72)) { Name = "YuvaModu" };
        _modeSwitch.MouseFilter = MouseFilterEnum.Stop;
        _modeSwitch.OnChange = p => SetPvpMode(p, true);
        anchor.AddChild(_modeSwitch);
        _modeSwitch.Position = new Vector2(pos[5].X - slot / 2 - 18 - 240, pos[5].Y - 36);

        // Yere atılan büyü (Meteor...): nişan alırken üstte ne yapılacağı ve İptal.
        _aimBar = new PanelContainer { Visible = false };
        _aimBar.AddThemeStyleboxOverride("panel", HudArt.PanelBox(16, 0.88f));
        AddChild(_aimBar);
        // Oyuncu çerçevesiyle sağ üstteki butonların arasında (hedef çerçevesi nişan alırken gizlenir).
        UiKit.Corner(_aimBar, 0.5f, 0f, new Vector2(0, 18), new Vector2(620, 0));
        _aimBar.OffsetLeft += 140; _aimBar.OffsetRight += 140;
        var ah = new HBoxContainer();
        ah.AddThemeConstantOverride("separation", 18);
        _aimBar.AddChild(ah);
        _aimText = UiKit.Label(ah, "", UiTheme.FontSmall - 4, UiTheme.Text);
        _aimText.AutowrapMode = TextServer.AutowrapMode.WordSmart;
        _aimText.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _aimText.VerticalAlignment = VerticalAlignment.Center;
        var cancel = UiKit.Button(ah, "İptal", () => PlayerCombat.Instance?.CancelAim(), UiTheme.Danger, UiTheme.FontSmall, 76);
        cancel.CustomMinimumSize = new Vector2(150, 76);
        _touch.Blockers.Add(_aimBar);
    }

    ActionButton Action(Control parent, ActionButton.Kind kind, float size, Vector2 center, System.Action onPress)
    {
        var b = new ActionButton(kind, size) { OnPress = onPress, Position = center - new Vector2(size, size) / 2 };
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
        UiKit.Button(v, "Dönüş Noktasında Diril", () => Client.Revive(), UiTheme.AccentDark, UiTheme.FontNormal, 100);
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
        SlotDrag.Instance?.Cancel();
        Popup.Visible = false;
        if (except == null) Chest.Close();
    }

    public void OpenShop()
    {
        CloseWindows();
        Shop.Open();
    }

    /// Demirci (eşya yükseltme): yuvalı pencere ve yanında çanta. slot ≥ 0 ise o eşya Eşya yuvasına konmuş açılır.
    public void OpenSmith(int slot = -1)
    {
        if (Smith.Busy) return;
        CloseWindows();
        Smith.Select(slot);
        Smith.Open();
    }

    /// Ortak banka (Bankacı'ya dokununca).
    public void OpenBank()
    {
        CloseWindows();
        Bank.Open();
    }

    /// Kâhya: giriş ödülü ve günlük görevler.
    public void OpenKahya()
    {
        CloseWindows();
        Kahya.Open();
    }

    bool _rewardHinted;

    void OnRewards(RewardState st)
    {
        if (Kahya.Visible) Kahya.Refresh();
        if (Quests.Visible) Quests.Refresh();
        // Teslime hazır görev varsa Menü butonunda nokta.
        UpdateMenuDot();
        if (_gameMenu.Visible) _gameMenu.Refresh();
        // Girişte bir kez: alınacak ödül varsa hatırlat.
        if (_rewardHinted) return;
        _rewardHinted = true;
        bool questReady = false;
        foreach (var q in st.Quests) if (!q.Claimed && q.Have >= q.Need) questReady = true;
        if (!st.LoginClaimed || questReady)
            Ui.Toast("Şehirde seni bekleyen bir ödül var (Ödüller ve Görevler)", 5);
    }

    void OnBoxError(ErrorResponse e) => RevealFx.Instance?.CancelBox();

    void OnBoxOpened(BoxOpened b)
    {
        // Hazinedar'da açıldıysa sonucu efekt gösterir.
        if (RevealFx.Instance?.ResolveBox(b) ?? false) return;
        var parts = new List<string>();
        if (b.Gold > 0) parts.Add($"{b.Gold} Gold");
        bool special = false;
        foreach (var it in b.Items)
        {
            var def = GameDB.Item(it.ItemId);
            if (def != null && (def.Rare || def.Unique)) special = true;
            parts.Add(GameDB.ItemName(it.ItemId) + (it.Count > 1 ? $" x{it.Count}" : ""));
        }
        Ui.Toast($"{GameDB.ItemName(b.BoxId)}: " + string.Join(", ", parts), special ? 6 : 3.5);
    }

    public void OpenMarket()
    {
        CloseWindows();
        Market.Open();
        Market.OnOpened();
    }

    /// Meydandaki bir tezgâha dokunuldu: o satıcının malları.
    public void OpenStall(string seller, string title)
    {
        CloseWindows();
        Market.OpenStall(seller, title);
    }

    /// Geçit taşı: gidilebilecek haritaların listesi.
    public void OpenGates()
    {
        CloseWindows();
        Gates.Request();
    }

    /// PvP tüccarı: sıralama, puanım ve puanla alınan mallar.
    public void OpenPvp()
    {
        CloseWindows();
        Pvp.Request();
    }

    /// Hazinedar: kutuları/ödülleri açma.
    public void OpenTreasury()
    {
        CloseWindows();
        Treasury.Open();
        Treasury.Refresh();
    }

    void RefreshPanels()
    {
        foreach (var w in _windows) if (w.Visible) w.Refresh();
    }

    // ---------------- Kısayollar ----------------

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (!Visible || GameUI.IsTyping || FotoModu.Acik || e is not InputEventKey k || !k.Pressed || k.Echo) return;
        if (Smith.Busy) return; // Demirci animasyonu sürerken kısayollar (çanta, harita…) açılmaz
        var pc = PlayerCombat.Instance;
        switch (k.Keycode)
        {
            case Key.Space: pc?.AttackButton(); break;
            case Key.Key1: UseSlot(0); break;
            case Key.Key2: UseSlot(1); break;
            case Key.Key3: UseSlot(2); break;
            case Key.Key4: UseSlot(3); break;
            case Key.Key5: UseSlot(6); break;
            case Key.Key6: UseSlot(7); break;
            case Key.Key7: UseSlot(8); break;
            case Key.Key8: UseSlot(9); break;
            case Key.M: ToggleMenu(); break;
            case Key.H: ToggleWorldMap(); break;
            case Key.Q: UseSlot(4); break;
            case Key.E: UseSlot(5); break;
            case Key.I: Toggle(Inventory); break;
            case Key.C: Toggle(Stats); break;
            case Key.Tab: pc?.ClearTarget(); break;
            case Key.P: SetPvpMode(!_pvpMode, true); break;
            case Key.F10: CloseWindows(); FotoModu.Instance?.Ac(); break;
            default: return;
        }
        GetViewport().SetInputAsHandled();
    }

    // ---------------- Yuvalar ----------------

    SkillDef SlotSkill(int i)
    {
        var a = _bar[i];
        if (a == null || !a.StartsWith("skill:")) return null;
        string id = a.Substring(6);
        foreach (var sk in _skillDefs) if (sk.Id == id) return sk;
        return null;
    }

    void UseSlot(int i)
    {
        if (_barEditor.Visible) return;
        var a = _bar[i];
        if (a == PotHp) PlayerCombat.Instance?.DrinkPotion(true);
        else if (a == PotMp) PlayerCombat.Instance?.DrinkPotion(false);
        else if (a != null && a.StartsWith("binek:")) ToggleMount(a.Substring(6));
        else if (a != null && a.StartsWith("yardimci:")) ToggleCompanion(a.Substring(9));
        else UseSkill(SlotSkill(i));
    }

    string[] DefaultBar()
    {
        var b = new string[SlotCount];
        // Skill'ler önce 1-4'e, fazlası 5-8'e; iksirler Q/E'ye.
        int[] order = { 0, 1, 2, 3, 6, 7, 8, 9 };
        for (int i = 0; i < order.Length; i++) b[order[i]] = i < _skillDefs.Count ? SkillAction(_skillDefs[i].Id) : "";
        b[4] = PotHp;
        b[5] = PotMp;
        return b;
    }

    /// Karakter değişince iki modun kayıtlı dizilişini ve son seçili modu yükle.
    void LoadBar(long charId)
    {
        _barChar = charId;
        _barNormal = ValidBar(Settings.GetActionBar(charId, false)) ?? DefaultBar();
        // PvP dizilişi hiç kaydedilmemişse Normal'in kopyasıyla başlar.
        _barPvp = ValidBar(Settings.GetActionBar(charId, true)) ?? (string[])_barNormal.Clone();
        _pvpMode = Settings.GetPvpMode(charId);
        _bar = _pvpMode ? _barPvp : _barNormal;
        _modeSwitch?.Set(_pvpMode);
    }

    /// Normal / PvP arasında geçiş. Yuvalar o modun dizilişine döner; seçim karakter başına saklanır.
    public void SetPvpMode(bool pvp, bool toast)
    {
        PlayerCombat.Instance?.CancelAim();
        _pvpMode = pvp;
        _bar = pvp ? _barPvp : _barNormal;
        _modeSwitch?.Set(pvp);
        if (_barChar != long.MinValue) Settings.SetPvpMode(_barChar, pvp);
        ApplySlots();
        if (_barEditor.Visible) _barEditor.Refresh();
        if (toast) Ui.Toast(pvp ? "PvP modu: karşı ırka karşı skill dizilişi" : "Normal mod: canavar avı skill dizilişi");
    }

    /// Kayıtlı dizilişi denetle: sınıfa ait olmayan ya da tekrarlanan içerik boşalır. Bozuksa null.
    string[] ValidBar(string[] saved)
    {
        if (saved == null || (saved.Length != 6 && saved.Length != SlotCount)) return null;
        // 6 yuvalı eski kayıt: aynı yerlerinde kalır, yeni 5-8 yuvaları boş eklenir.
        if (saved.Length != SlotCount)
        {
            var grown = new string[SlotCount];
            for (int i = 0; i < SlotCount; i++) grown[i] = i < saved.Length ? saved[i] : "";
            saved = grown;
        }
        var seen = new HashSet<string>();
        for (int i = 0; i < SlotCount; i++)
        {
            var a = saved[i];
            bool ok = a == PotHp || a == PotMp || a.StartsWith("binek:") || a.StartsWith("yardimci:");
            if (a.StartsWith("skill:"))
                foreach (var sk in _skillDefs) if (SkillAction(sk.Id) == a) ok = true;
            if (!ok || !seen.Add(a)) saved[i] = "";
        }
        return saved;
    }

    void SaveBar()
    {
        if (_duelBar) return;
        if (_barChar != long.MinValue) Settings.SetActionBar(_barChar, _bar, _pvpMode);
    }

    /// Yuvaların görünüşünü içeriğe göre ayarla (ikon, kilit, MP rozeti).
    void ApplySlots()
    {
        int level = Client.Me?.Level ?? Client.World?.Character?.Level ?? 1;
        for (int i = 0; i < _slots.Length; i++)
        {
            var b = _slots[i];
            var a = _bar[i] ?? "";
            b.Cooldown = 0;
            b.CooldownText = "";
            b.Locked = b.NoMana = false;
            b.Text = "";
            if (a == PotHp || a == PotMp)
            {
                b.Style = ActionButton.Kind.Item;
                b.Icon = a;
                b.Badge = (PlayerCombat.Instance?.PotionCount(a == PotHp) ?? 0).ToString();
                continue;
            }
            b.Style = ActionButton.Kind.Skill;
            if (a.StartsWith("binek:"))
            {
                string mid = a.Substring(6);
                var ms = Client.Mounts;
                bool have = ms != null && ms.Owned.Contains(mid);
                b.Icon = "binek";
                b.Locked = ms != null && !have;
                b.Badge = !have ? "Yok" : ms.Active == mid ? "İn" : "Bin";
                continue;
            }
            if (a.StartsWith("yardimci:"))
            {
                string cid = a.Substring(9);
                var ms = Client.Mounts;
                bool have = ms != null && ms.Companions.Contains(cid);
                b.Icon = "peri";
                b.Locked = ms != null && !have;
                b.Badge = !have ? "Yok" : ms.Companion == cid ? "Gönder" : "Çağır";
                continue;
            }
            var sk = SlotSkill(i);
            if (sk == null)
            {
                b.Icon = b.Badge = "";
                continue;
            }
            b.Icon = HudArt.SkillIcon(sk);
            var (lockBadge, _) = GameDB.SkillLock(sk, level);
            b.Locked = lockBadge != "";
            b.Badge = lockBadge != "" ? lockBadge : $"{sk.Mp} MP";
        }
    }

    public void OpenActionEditor()
    {
        if (_duelBar)
        {
            Ui.Toast("Düello maçında skill barı değiştirilemez.");
            return;
        }
        PlayerCombat.Instance?.CancelAim();
        if (_skillDefs.Count == 0) SetupSkills(Client.Me?.Level ?? 1);
        CloseWindows();
        _gameMenu.Close();
        _worldMap.Close();
        _barEditor.Open(_skillDefs, Client.Me?.Level ?? 1);
    }

    /// Yuvadaki bineğe bas: binekteysen in, değilsen bin (sunucu dövüşte izin vermez, nedenini söyler).
    void ToggleMount(string id)
    {
        var ms = Client.Mounts;
        var def = GameDB.Mount(id);
        if (ms == null || def == null) return;
        if (!ms.Owned.Contains(id))
        {
            Ui.Toast($"{def.Name} sende yok: mührü kutulardan ve etkinlik ödüllerinden çıkar");
            return;
        }
        if (Client.Me?.Dead ?? false) return;
        Client.ToggleMount(ms.Active == id ? "" : id);
    }

    /// Yuvadaki periye bas: yanındaysa gider, değilse çağrılır.
    void ToggleCompanion(string id)
    {
        var ms = Client.Mounts;
        var def = GameDB.Companion(id);
        if (ms == null || def == null) return;
        if (!ms.Companions.Contains(id))
        {
            Ui.Toast($"{def.Name} sende yok: günlük giriş ödülünden 7 günlük gelir");
            return;
        }
        Client.ToggleCompanion(ms.Companion == id ? "" : id);
    }

    void UseSkill(SkillDef sk)
    {
        if (sk == null) return;
        int lvl = Client.Me?.Level ?? 1;
        var (_, why) = GameDB.SkillLock(sk, lvl);
        if (why != "" && !_duelBar)
        {
            Ui.Toast($"{sk.Name}: {why}");
            return;
        }
        PlayerCombat.Instance?.UseSkill(sk);
    }

    // ---------------- Ekran ----------------

    /// Bulunduğun haritanın dönüş noktasına ışınlan: bölgedeysen o bölgenin girişi, şehrin haritasındaysan şehir meydanı (sunucu dövüşte ve 30 sn içinde ikinci kez izin vermez, nedenini sohbete yazar).
    public void PressReturnToCity() => ReturnToCity();

    void ReturnToCity()
    {
        if (Client.Me?.Dead ?? false) return;
        Client.SendChat(ChatChannel.ChatLocal, "/sehir");
    }

    /// Büyük harita (küçük haritaya dokununca, H tuşu, menüdeki Harita).
    public void ToggleWorldMap()
    {
        if (!_worldMap.Visible)
        {
            CloseWindows();
            _gameMenu.Close();
        }
        _worldMap.Toggle();
    }

    /// Ayarlar penceresi (Menü → Ayarlar).
    public void OpenSettings()
    {
        CloseWindows();
        _gameMenu.Close();
        _settings.Open();
    }

    public void CloseSettings() => _settings.Close();
    public SettingsPanel SettingsView => _settings;

    public void ToggleMenu()
    {
        if (!_gameMenu.Visible) CloseWindows();
        _gameMenu.Toggle();
    }

    public override void OnShow()
    {
        _settings.Close();
        _barEditor.Close();
        _gameMenu.Close();
        _worldMap.Close();
        CloseWindows();
        _nextRefresh = 0;
        _lastLevel = -1;
        Refresh();
    }

    /// Yeni karaktere girilince eski sohbet silinsin.
    public void ResetForNewSession()
    {
        Chat.Clear();
        CombatLog.Clear();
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
            // Yazılar yalnız değer değişince yeniden üretilir (her karede yeni metin telefonda çöp toplayıcıyı yorar).
            if (me.Hp != _shownHp || me.MaxHp != _shownMaxHp)
            {
                _shownHp = me.Hp; _shownMaxHp = me.MaxHp;
                _hp.Set(me.MaxHp > 0 ? (float)me.Hp / me.MaxHp : 0, $"{me.Hp} / {me.MaxHp}");
            }
            if (me.Mp != _shownMp || me.MaxMp != _shownMaxMp)
            {
                _shownMp = me.Mp; _shownMaxMp = me.MaxMp;
                _mp.Set(me.MaxMp > 0 ? (float)me.Mp / me.MaxMp : 0, $"{me.Mp} / {me.MaxMp}");
            }
            if (me.Exp != _shownExp || me.ExpNext != _shownExpNext || me.Level != _shownXpLevel)
            {
                _shownExp = me.Exp; _shownExpNext = me.ExpNext; _shownXpLevel = me.Level;
                float xp = me.ExpNext > 0 ? (float)me.Exp / me.ExpNext : 1;
                _xp.Set(xp, $"Sv {me.Level}   EXP %{xp * 100:0.00}");
            }
            _death.Visible = me.Dead && !Client.InDuel; // maçta yenilen dirilmez, maç bitince eski hâliyle döner
            if (me.Dead) _deathText.Text = "Bulunduğun bölgenin girişinde dirilirsin (şehirdeysen şehirde). Kaybettiğin XP geri gelmez.";
            if (me.Level != _lastLevel) SetupSkills(me.Level);
        }

        var pc = PlayerCombat.Instance;
        var t = pc?.Target;
        _target.Visible = t != null && pc.Aiming == null;
        uint tid = pc?.TargetId ?? 0;
        bool newTarget = tid != _lastTargetId;
        _lastTargetId = tid;
        if (t != null)
        {
            // Ad ve renk yalnız hedef, seviye ya da ad değişince (tema rengi ezmek her karede yeniden düzen ister).
            if (newTarget || t.Level != _shownTargetLevel || t.DisplayName != _shownTargetName)
            {
                _shownTargetLevel = t.Level;
                _shownTargetName = t.DisplayName;
                string lvl = t.Level > 0 ? $"Sv {t.Level}  " : "";
                _targetName.Text = lvl + t.DisplayName;
                _targetName.AddThemeColorOverride("font_color", t.Kind == EntityKind.Monster ? new Color(1f, 0.75f, 0.6f) : UiTheme.Text);
            }
            // Oyuncunun canı sayıyla yazılmaz: sadece çubuğun doluluğu (canavarda sayı kalır).
            if (newTarget || t.Hp != _shownTargetHp || t.MaxHp != _shownTargetMaxHp)
            {
                _shownTargetHp = t.Hp; _shownTargetMaxHp = t.MaxHp;
                bool sayi = t.MaxHp > 0 && t.Kind != EntityKind.Player;
                _targetHp.Set(t.MaxHp > 0 ? (float)t.Hp / t.MaxHp : 0, sayi ? $"{t.Hp} / {t.MaxHp}" : "");
            }
            if (newTarget) _targetHp.Snap();
            _targetCc.Set(t.Effects, t.Sureler);
        }
        _myCc.Set(me?.Effects, LocalPlayer.Instance?.Sureler);
        _myBuffs.Set(me?.Effects, LocalPlayer.Instance?.Sureler);

        _partyInviteBtn.Visible = CanInvite(t) && !Client.InDuel;
        _tradeBtn.Visible = t != null && t.Kind == EntityKind.Player && t.EntityId != Client.MyEntityId && !Client.InTrade && !Client.InDuel;
        _modeSwitch.Visible = !Client.InDuel; // maçta yuva modu yok: bar turnuvanın ortak skill'leri
        // "Partiye davet" görünüyorsa Takas onun altına iner.
        float ty = _partyInviteBtn.Visible ? 204 : 132;
        _tradeBtn.OffsetTop = ty; _tradeBtn.OffsetBottom = ty + 64;
        _clanInviteBtn.Visible = CanClanInvite(t) && !Client.InDuel;
        float cy = ty + (_tradeBtn.Visible ? 72 : 0);
        _clanInviteBtn.OffsetTop = cy; _clanInviteBtn.OffsetBottom = cy + 64;
        _friendBtn.Visible = CanBefriend(t) && !Client.InDuel;
        float fy = cy + (_clanInviteBtn.Visible ? 72 : 0);
        _friendBtn.OffsetTop = fy; _friendBtn.OffsetBottom = fy + 64;

        _attack.Active = pc?.Attacking ?? false;
        var aiming = pc?.Aiming;
        _aimBar.Visible = aiming != null;
        if (aiming != null)
        {
            _aimText.Text = pc.AimInRange
                ? $"{aiming.Name}: daireyi sürükle, atmak için skill'e tekrar bas."
                : $"{aiming.Name}: menzil dışı (en fazla {aiming.Range:0} m). Daireyi beyaz halkanın içine çek.";
            _aimText.AddThemeColorOverride("font_color", pc.AimInRange ? UiTheme.Text : new Color(1f, 0.55f, 0.5f));
        }
        for (int i = 0; i < _slots.Length; i++)
        {
            var b = _slots[i];
            var a = _bar[i];
            if (!_barEditor.Visible) b.Highlight = aiming != null && a == SkillAction(aiming.Id);
            if (pc != null && (a == PotHp || a == PotMp))
            {
                b.Badge = Num(pc.PotionCount(a == PotHp));
                continue;
            }
            var sk = SlotSkill(i);
            if (sk == null) continue; // boş yuva
            double left = pc?.CooldownLeft(sk.Id) ?? 0;
            b.Cooldown = pc?.CooldownFraction(sk.Id) ?? 0;
            b.CooldownText = left <= 0 ? "" : left < 10 ? $"{left:0.0}" : $"{left:0}";
            b.NoMana = me != null && me.Mp < sk.Mp;
            // Kilit her karede: silah değişince ya da Zekâ şartı tutunca/tutmayınca hemen görünsün.
            if (!_duelBar)
            {
                string lockBadge = GameDB.SkillLockBadge(sk, me?.Level ?? 1);
                b.Locked = lockBadge != "";
                b.Badge = lockBadge != "" ? lockBadge : MpText(sk.Mp);
            }
        }
    }

    // Son gösterilen değerler (UpdateCombat yalnız değişince yazı üretir). -1: henüz gösterilmedi.
    int _shownHp = -1, _shownMaxHp = -1, _shownMp = -1, _shownMaxMp = -1, _shownXpLevel = -1;
    long _shownExp = -1, _shownExpNext = -1;
    int _shownTargetLevel = -1, _shownTargetHp = -1, _shownTargetMaxHp = -1;
    string _shownTargetName;

    // Yuva rozetleri ("12", "30 MP") her karede yeniden üretilmesin diye önbellek.
    static readonly Dictionary<int, string> NumCache = new Dictionary<int, string>(), MpCache = new Dictionary<int, string>();
    static string Num(int n)
    {
        if (!NumCache.TryGetValue(n, out var s)) NumCache[n] = s = n.ToString();
        return s;
    }
    static string MpText(int mp)
    {
        if (!MpCache.TryGetValue(mp, out var s)) MpCache[mp] = s = mp + " MP";
        return s;
    }

    bool CanInvite(RemoteEntity t)
    {
        var c = Client.World?.Character;
        if (t == null || c == null || t.Kind != EntityKind.Player || t.Faction != c.Faction) return false;
        var st = Client.Party;
        if (st == null || st.Members.Count == 0) return true;
        bool iLead = false;
        foreach (var m in st.Members)
        {
            if (m.EntityId == t.EntityId) return false; // zaten partide
            if (m.Leader && m.CharacterId == c.Id) iLead = true;
        }
        return iLead && st.Members.Count < PartyFrame.MaxMembers;
    }

    bool CanBefriend(RemoteEntity t)
    {
        var c = Client.World?.Character;
        if (t == null || c == null || t.Kind != EntityKind.Player || t.Faction != c.Faction || t.EntityId == Client.MyEntityId) return false;
        var fl = Client.Friends;
        if (fl == null) return true;
        foreach (var f in fl.Friends) if (f.Online && f.Name == t.DisplayName) return false;
        return true;
    }

    void FriendTarget()
    {
        var t = PlayerCombat.Instance?.Target;
        if (t == null) return;
        Client.FriendAddById(t.EntityId);
    }

    /// Menü butonundaki nokta: okunmamış posta sayısı, yoksa teslime hazır görev ya da arkadaşlık isteği için "!".
    void UpdateMenuDot()
    {
        int mail = Client.UnreadMail;
        bool alert = QuestLogWindow.ReadyCount(Client.Rewards) > 0 || (Client.Friends?.Requests.Count ?? 0) > 0;
        _menuBtn.SetDot(mail > 0 ? (mail > 9 ? "9+" : mail.ToString()) : alert ? "!" : "");
        if (_gameMenu.Visible) _gameMenu.Refresh();
    }

    bool CanClanInvite(RemoteEntity t)
    {
        var c = Client.World?.Character;
        var ci = Client.Clan;
        if (t == null || c == null || ci == null || !ci.InClan || ci.MyRole == ClanRole.ClanMember) return false;
        return t.Kind == EntityKind.Player && t.EntityId != Client.MyEntityId && t.Faction == c.Faction &&
               string.IsNullOrEmpty(t.Clan) && ci.Members.Count < ci.MaxMembers;
    }

    void ClanInviteTarget()
    {
        var t = PlayerCombat.Instance?.Target;
        if (t == null) return;
        Client.ClanInviteById(t.EntityId);
    }

    void TradeTarget()
    {
        var t = PlayerCombat.Instance?.Target;
        if (t == null) return;
        Client.TradeRequestById(t.EntityId);
    }

    void InviteTarget()
    {
        var t = PlayerCombat.Instance?.Target;
        if (t == null) return;
        Client.PartyInviteById(t.EntityId);
    }

    void SetupSkills(int level)
    {
        var c = Client.World?.Character;
        if (c == null || !GameDB.Ready) return;
        _lastLevel = level;
        if (Client.InDuel)
        {
            // Düello maçı: sınıf skill'leri yerine turnuvanın ortak seti, sunucunun verdiği sırayla 1-4 ve 5-8'e.
            _skillDefs = new List<SkillDef>();
            foreach (var id in Client.Duel.Skills)
                if (GameDB.Skill(id) is SkillDef s) _skillDefs.Add(s);
            _duelBar = true;
            _bar = DefaultBar();
            // Q/E: maçta herkese verilen iksirler (sayı DuelState'ten; çantadakiler kullanılmaz).
            _barEditor.Close();
            ApplySlots();
            return;
        }
        bool wasDuel = _duelBar;
        _duelBar = false;
        _skillDefs = GameDB.SkillsOf(c.Class);
        if (c.Id != _barChar || wasDuel) LoadBar(c.Id);
        ApplySlots();
    }

    void Refresh()
    {
        var w = Client.World;
        if (w?.Character == null) return;
        var c = w.Character;
        var me = Client.Me;
        int level = me?.Level ?? c.Level;
        _portrait.Set(c.Class, level);
        _info.Text = $"[b]{UiKit.EscapeBb(c.Name)}[/b]   {GameTexts.ClassName(c.Class)}   " +
                     $"[color=#{UiKit.Hex(GameTexts.FactionColor(c.Faction))}]{GameTexts.FactionName(c.Faction)}[/color]";
        _gold.Text = me != null ? $"{me.Gold:N0} Gold" : "";
        int ms = Client.PingMs;
        int near = WorldView.Instance?.PlayerCount ?? 0;
        _ping.Text = $"Yakında {near} oyuncu · Ping {(ms > 0 ? ms + " ms" : "-")}";
        _ping.AddThemeColorOverride("font_color", ms <= 0 ? UiTheme.TextDim
            : ms < 120 ? new Color(0.5f, 0.88f, 0.5f) : ms < 250 ? new Color(0.88f, 0.75f, 0.38f) : UiTheme.Error);
        _statsBtn.SetDot(me != null && me.FreePoints > 0 ? me.FreePoints.ToString() : "");
        if (_gameMenu.Visible) _gameMenu.Refresh();
        // Dükkân/pazar penceresi açıkken uzaklaşınca kapansın.
        if (Shop.Visible) Shop.Refresh();
        if (Smith.Visible && !(PlayerCombat.Instance?.NearNpc("demirci") ?? true)) Smith.Close();
        if (Smith.Visible && me != null) Smith.GoldChanged(me.Gold);
        if (Bank.Visible && !(PlayerCombat.Instance?.NearNpc("bankaci") ?? true)) Bank.Close();
        if (Treasury.Visible && !(PlayerCombat.Instance?.NearNpc("hazinedar") ?? true)) Treasury.Close();
        if (Pvp.Visible && !(PlayerCombat.Instance?.NearNpc("pvp_tuccar") ?? true)) Pvp.Close();
        if (Gates.Visible && !(PlayerCombat.Instance?.NearNpc(GateView.TypeId) ?? true)) Gates.Close();
        if (Kahya.Visible && !(PlayerCombat.Instance?.NearNpc("kahya") ?? true)) Kahya.Close();
        Quests.CheckNear();
    }

    public override void OnBack()
    {
        // Demirci'de örs animasyonu sürerken geri tuşu bir şey yapmaz (sonuç gelmeden pencere kapanmasın).
        if (Smith.Busy) return;
        if (_settings.Visible)
        {
            _settings.Close();
            return;
        }
        if (_barEditor.Visible)
        {
            _barEditor.Close();
            return;
        }
        if (PlayerCombat.Instance?.Aiming != null)
        {
            PlayerCombat.Instance.CancelAim();
            return;
        }
        if (_worldMap.Visible)
        {
            _worldMap.Close();
            return;
        }
        if (_gameMenu.Visible)
        {
            _gameMenu.Close();
            return;
        }
        foreach (var w in _windows)
            if (w.Visible)
            {
                w.Close();
                return;
            }
        ToggleMenu();
    }
}
