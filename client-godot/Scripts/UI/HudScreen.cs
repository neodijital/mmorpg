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
    /// Özel mesaj penceresi; bir oyuncuya yazmak için Ozel.Ac(ad).
    public OzelMesaj Ozel { get; private set; }
    OzelMesajHaberi _ozelHaber;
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
    public WheelWindow Wheel { get; private set; }
    public MagazaWindow Magaza { get; private set; }
    public DuelWindow DuelWin { get; private set; }
    public DuelBanner DuelBanner { get; private set; }
    public KalePanel KaleSerit { get; private set; }
    public KalePencere KaleWin { get; private set; }
    public ZindanPencere ZindanWin { get; private set; }
    public KulePencere KuleWin { get; private set; }
    public KuleSonuc KuleBitis { get; private set; }
    public LutufSecimi Lutuflar { get; private set; }
    public KuleGostergesi KuleSerit { get; private set; }
    public KaleSonuc KaleBitti { get; private set; }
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
    public RehberWindow Rehber { get; private set; }
    public TalepWindow Talepler { get; private set; }
    public FriendInvitePanel FriendInvite { get; private set; }

    /// Çantaya giren eşya ve Gold'un satırları; eşya takınca değişen statlar.
    public GanimetAkisi Ganimet { get; private set; }
    public StatFarki StatFark { get; private set; }

    HudTouch _touch;
    RichTextLabel _info;
    Label _ping, _gold, _yakin;
    UiBar _hp, _mp;
    XpStrip _xp;
    PortraitView _portrait;
    Control _playerPanel, _topRight;
    IconButton _menuBtn, _cantaBtn;
    HudMenu _gameMenu;
    SettingsPanel _settings;
    MiniMap _miniMap;
    QuestTracker _questTracker;
    WorldMapWindow _worldMap;
    public WorldMapWindow WorldMap => _worldMap;
    Control _target;
    Label _targetName, _targetNot;
    UiBar _targetHp;
    KontrolSatiri _targetCc, _myCc;
    BuffSatiri _myBuffs;
    Control _death;
    Label _deathText;
    OlumOzeti _olumOzeti;
    Button _dirilBtn;
    IconButton _statsBtn;
    ActionButton _attack;
    IconButton _editBar;
    IconButton _targetBtn;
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

    /// Arayüzün en uzun kurulumu: "yield return 0" olan yerlerde bölünür, giriş ekranı beklemez (UiScreen.cs).
    protected override IEnumerable<int> Adimlar()
    {
        Joystick = UiKit.Fill(new VirtualJoystick { Name = "Joystick" });
        AddChild(Joystick);   yield return 0;
        _touch = UiKit.Fill(new HudTouch { Name = "Dokunma", Joystick = Joystick });
        AddChild(_touch);   yield return 0;

        // Oyuncunun yerini ve boyunu değiştirebildiği bölümler (Ayarlar → Ekran düzeni, EkranDuzeni.cs).
        _gOyuncu = Grup("oyuncu", "Karakter ve görev", 0, 0, () => new Rect2(20, 16, InfoW, InfoH + 10 + 106));
        _gSohbet = Grup("sohbet", "Sohbet", 0, 1, () => new Rect2(20, Size.Y - ChatBottom - ChatH, ChatW, ChatH));
        _gKayit = Grup("kayit", "Dövüş kaydı", 0, 1, () => new Rect2(20 + ChatW + 10, Size.Y - ChatBottom - ChatH, CombatLog.OffsetRight - CombatLog.OffsetLeft, ChatH));

        BuildInfo();   yield return 0;

        // Sol alt: sohbet (XP şeridinin hemen üstünde), sağında dövüş kaydı.
        Chat = new ChatPanel { Name = "Sohbet" };
        _gSohbet.AddChild(Chat);   yield return 0;
        UiKit.Corner(Chat, 0f, 1f, new Vector2(20, ChatBottom), new Vector2(ChatW, ChatH));
        CombatLog = new CombatLog { Name = "DovusKaydi" };
        _gKayit.AddChild(CombatLog);
        UiKit.Corner(CombatLog, 0f, 1f, new Vector2(20 + ChatW + 10, ChatBottom), new Vector2(LogW, ChatH - 76));
        Chat.InfoSink = CombatLog.AddInfo;
        // Dövüş kaydının üstündeki boşluk: pencere kapalıyken gelen özel mesajın haberi.
        _ozelHaber = new OzelMesajHaberi { Name = "OzelMesajHaberi" };
        _gKayit.AddChild(_ozelHaber);
        UiKit.Corner(_ozelHaber, 0f, 1f, new Vector2(20 + ChatW + 10, ChatBottom + ChatH - OzelMesajHaberi.Boy), new Vector2(LogW, OzelMesajHaberi.Boy));
        _ozelHaber.Pressed += () => Ozel.Ac(Ozel.SonOkunmamis.ad, yaz: false);
        // Joystick'in duruş yeri sohbetin üstüne çıksın (parmak nereye değerse orada belirir).
        Joystick.RestBottom = ChatBottom + ChatH + 40;

        BuildTarget();   yield return 0;

        // Sağ üst: ikonlu yuvarlak butonlar.
        var top = new HBoxContainer { MouseFilter = MouseFilterEnum.Ignore };
        top.AddThemeConstantOverride("separation", 14);
        AddChild(top);
        UiKit.Corner(top, 1f, 0f, new Vector2(20, 14), new Vector2(TopRightW, 142));
        var homeBtn = new IconButton("sehir", "Dönüş", 108);
        homeBtn.Pressed += ReturnToCity;
        top.AddChild(homeBtn);
        var invBtn = _cantaBtn = new IconButton("canta", "Çanta", 108);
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

        BuildActions();   yield return 0;
        BuildDeath();

        // Sol üst, oyuncu kutusunun altında: sıradaki harita görevi. Dokununca Görevler (Harita Görevleri).
        // NPC düğmesinden, pencerelerden ve büyük haritadan önce eklenir: onların altında kalır.
        _questTracker = new QuestTracker { Name = "GorevTakip" };
        _gOyuncu.AddChild(_questTracker);
        UiKit.Corner(_questTracker, 0f, 0f, new Vector2(20, 16 + InfoH + 10), new Vector2(InfoW, 0));
        _questTracker.OnOpen = () => { CloseWindows(); Quests.OpenMap(); };

        // NPC'nin yanına gelince üstünde "Aç" düğmesi (pencerelerin altında kalır).
        NpcPrompt = new NpcPrompt { Name = "NpcDugmesi" };
        AddChild(NpcPrompt);   yield return 0;
        NpcPrompt.Hidden = () => _windows.Exists(w => w.Visible) || (Kutlama?.Gorunen ?? "") != "";   // duyurunun üstüne binmesin

        BuildKolaylik();   yield return 0;

        // Pencereler.
        Inventory = AddWindow(new InventoryWindow { Name = "Canta" });   yield return 0;
        Stats = AddWindow(new StatsWindow { Name = "Karakter" });   yield return 0;
        Shop = AddWindow(new ShopWindow { Name = "Tuccar" });   yield return 0;
        Market = AddWindow(new MarketWindow { Name = "Pazar" });   yield return 0;
        Treasury = AddWindow(new TreasuryWindow { Name = "Hazinedar" });
        Smith = AddWindow(new SmithWindow { Name = "Demirci" });   yield return 0;
        Bank = AddWindow(new BankWindow { Name = "Banka" });   yield return 0;
        Kahya = AddWindow(new KahyaWindow { Name = "Kahya" });   yield return 0;
        Quests = AddWindow(new QuestLogWindow { Name = "Gorevler" });   yield return 0;
        Party = AddWindow(new PartyWindow { Name = "Parti" });   yield return 0;
        Clan = AddWindow(new ClanWindow { Name = "Klan" });   yield return 0;
        // Parti listesi: sağda, küçük haritanın solunda (skill bölümünün üstü), üst üste en fazla 8 satır.
        _gParti = Grup("parti", "Parti ve başvuru", 1, 0, () => new Rect2(Size.X - 24 - 270 - 12 - PartyRow.Width, 166, PartyRow.Width, 250));
        PartyFrame = new PartyFrame { Name = "PartiListesi" };
        _gParti.AddChild(PartyFrame);
        UiKit.Corner(PartyFrame, 1f, 0f, new Vector2(24 + 270 + 12, 166), new Vector2(PartyRow.Width, 0)); // boyu satır sayısına göre uzar (boş yer dokunmayı engellemesin)
        Mounts = AddWindow(new MountWindow { Name = "Binek" });   yield return 0;
        Gates = AddWindow(new GateWindow { Name = "Gecit" });
        Events = AddWindow(new EventsWindow { Name = "Etkinlikler" });
        Wheel = AddWindow(new WheelWindow { Name = "SansCarki" });   yield return 0;
        Magaza = AddWindow(new MagazaWindow { Name = "Magaza" });   yield return 0;
        Mounts.OnStore = urun => { Mounts.Close(); Magaza.Request(urun); };
        DuelWin = AddWindow(new DuelWindow { Name = "Duello" });
        Events.OnOpenDuel = () => { Events.Close(); DuelWin.Request(); };
        KaleWin = AddWindow(new KalePencere { Name = "KalePenceresi" });   yield return 0;
        KaleBitti = AddWindow(new KaleSonuc { Name = "KaleSonucu" });
        ZindanWin = AddWindow(new ZindanPencere { Name = "ZindanPenceresi" });
        Events.OnOpenDungeon = () => { Events.Close(); ZindanWin.Request(); };
        KuleWin = AddWindow(new KulePencere { Name = "KulePenceresi" });   yield return 0;
        KuleBitis = AddWindow(new KuleSonuc { Name = "KuleSonucu" });
        Events.OnOpenTower = () => { Events.Close(); KuleWin.Request(); };
        Quests.OnGit = yer => { Quests.Close(); if (yer == "kule") KuleWin.Request(); else if (yer == "zindan") ZindanWin.Request(); };
        Events.OnOpenCastle = () => { Events.Close(); KaleWin.Request(); };
        Pvp = AddWindow(new PvpWindow { Name = "PvP" });   yield return 0;
        Trade = AddWindow(new TradeWindow { Name = "Takas" });   yield return 0;
        Friends = AddWindow(new FriendsWindow { Name = "Arkadaslar" });   yield return 0;
        MailWin = AddWindow(new MailWindow { Name = "Posta" });   yield return 0;
        Rehber = AddWindow(new RehberWindow { Name = "Rehber" });   yield return 0;
        Talepler = AddWindow(new TalepWindow { Name = "Talepler" });   yield return 0;
        Friends.OnWhisper = n => Ozel.Ac(n);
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
        DuelBanner.OffsetLeft = -120; DuelBanner.OffsetRight = 400;   // hedef kutusuyla aynı sütun
        DuelBanner.OffsetTop = 24; DuelBanner.OffsetBottom = 110;
        // Kale Savaşı'nın göstergesi: karakter paneli ile sağ üst butonların arasında.
        KaleSerit = new KalePanel { Name = "KaleSeridi" };
        AddChild(KaleSerit);
        UiKit.Corner(KaleSerit, 0.5f, 0f, new Vector2(0, 8), new Vector2(KalePanel.W, KalePanel.H));
        float kaleX = (20 + InfoW - 20 - TopRightW) / 2;
        KaleSerit.OffsetLeft += kaleX; KaleSerit.OffsetRight += kaleX;
        KaleSerit.OnShown = _ => ShiftTopCenter(Ticker?.Visible ?? false);
        KaleSerit.OnDuyuru = (baslik, alt, renk) => Kutlama.Duyur(baslik, alt, renk);
        // Nöbet Kulesi'nin göstergesi: Kale göstergesiyle aynı yerde (ikisi birden olmaz).
        KuleSerit = new KuleGostergesi { Name = "KuleGostergesi" };
        AddChild(KuleSerit);   yield return 0;
        UiKit.Corner(KuleSerit, 0.5f, 0f, new Vector2(0, 8), new Vector2(KuleGostergesi.W, KuleGostergesi.H));
        KuleSerit.OffsetLeft += kaleX; KuleSerit.OffsetRight += kaleX;
        KuleSerit.VisibilityChanged += () => ShiftTopCenter(Ticker?.Visible ?? false);
        // Üst ortada, sol üstteki karakter panelinin sağında.
        EventBanner.AnchorLeft = EventBanner.AnchorRight = 0.5f;
        EventBanner.AnchorTop = EventBanner.AnchorBottom = 0f;
        EventBanner.OffsetLeft = -120; EventBanner.OffsetRight = 400;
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
        _gParti.AddChild(EventJoin);   yield return 0;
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
        AddChild(Popup);   yield return 0;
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
        _gHarita = Grup("harita", "Küçük harita", 1, 0, () => new Rect2(Size.X - 24 - 270, 166, 270, 300));
        _gHarita.AddChild(_miniMap);   yield return 0;
        UiKit.Corner(_miniMap, 1f, 0f, new Vector2(24, 166), new Vector2(270, 300));
        _worldMap = UiKit.Fill(new WorldMapWindow { Name = "Harita" });
        AddChild(_worldMap);   yield return 0;
        _miniMap.OnOpen = ToggleWorldMap;

        // Özel mesaj: _windows'a girmez, başka pencere açılınca kapanmaz ve oyunu karartmaz.
        Ozel = new OzelMesaj { Name = "OzelMesaj" };
        AddChild(Ozel);   yield return 0;
        Ozel.Degisti = OzelMesajDegisti;
        Chat.OnOzelMesaj = (ad, yazi) =>
        {
            if (ad == "") ad = Ozel.SonYazan;
            if (ad == "") Ui.Toast("Henüz sana özel mesaj yazan olmadı");
            else if (yazi == "") Ozel.Ac(ad);
            else Ozel.Gonder(ad, yazi);
        };

        // Kuledeki lütuf kartları: oyunun üstünde, menünün altında.
        Lutuflar = UiKit.Fill(new LutufSecimi { Name = "LutufSecimi" });
        AddChild(Lutuflar);

        // Tam ekran menü en üstte dursun.
        _gameMenu = UiKit.Fill(new HudMenu { Name = "Menu" });
        AddChild(_gameMenu);   yield return 0;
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
        AddChild(_barEditor);   yield return 0;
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
        _gameMenu.OnMessages = () => { CloseWindows(); Ozel.AcListe(); };
        _gameMenu.OnMail = () => { CloseWindows(); MailWin.Request(); };
        Mounts.OnPlaceInBar = OpenActionEditor;
        Client.OnMountState += _ => ApplySlots();
        PlayerCombat.NpcInteracted += OnNpcInteracted;

        // Ekran düzeni: bölümler sürüklenir, büyütülüp küçültülür.
        _duzen = UiKit.Fill(new EkranDuzeni());
        _duzen.Kur(Joystick, new[] { _gBeceri, _gSohbet, _gKayit, _gOyuncu, _gHarita, _gParti });
        AddChild(_duzen);   yield return 0;
        _duzen.OnClose = () => { DuzenDegisti(); OpenSettings(); };

        // Ayarlar (grafik kalitesi): menüden açılır, en üstte durur.
        _settings = UiKit.Fill(new SettingsPanel { Name = "Ayarlar" });
        AddChild(_settings);   yield return 0;
        _gameMenu.OnSettings = OpenSettings;
        _settings.OnDuzen = OpenDuzen;
        _settings.OnTalepler = () => { _settings.Close(); Talepler.Request(); };
        _gameMenu.OnPhoto = () => { CloseWindows(); FotoModu.Instance?.Ac(); };

        _touch.Blockers.AddRange(new Control[] { _playerPanel, Chat, _topRight, _miniMap, _questTracker, _worldMap, _gameMenu, _death, Popup, _barEditor, _editBar, _targetBtn, _modeSwitch, _settings, _duzen, PartyInvite, TradeInvite, ClanInvite, FriendInvite, _hedefDugme, _oyuncuMenu });
        _touch.Blockers.Add(PartyFrame);
        _touch.Blockers.Add(Lutuflar);
        _touch.Blockers.Add(Ozel);
        _touch.Blockers.Add(_ozelHaber);
        foreach (var w in _windows) _touch.Blockers.Add(w);
        _touch.HitBlockers.Add(EventJoin.HitTest);
        _touch.Blockers.Add(Chest);

        // Skill yuvasına uzun basınca açılan bilgi kutusu.
        ActionButton.Tip = new SkillTip { Name = "SkillBilgi" };
        AddChild(ActionButton.Tip);

        // Çantaya girenler: skill tuşlarının solunda, "Topla" düğmesinin üstünde. Stat farkı: karakterin ayağının altında.
        Ganimet = new GanimetAkisi { Name = "Ganimet", Hedef = () => _cantaBtn, PencereAcik = () => _windows.Exists(w => w.Visible) };
        AddChild(Ganimet);
        UiKit.Corner(Ganimet, 1f, 1f, new Vector2(24 + 520 + 12, 256), new Vector2(430, 280));
        StatFark = new StatFarki { Name = "StatFarki", Konusan = () => Konusma };
        AddChild(StatFark);
        UiKit.Corner(StatFark, 0.5f, 1f, new Vector2(0, 300), new Vector2(1500, 80));

        // Eşya sürükle bırak katmanı (her şeyin üstünde çizilir, dokunuşları engellemez).
        AddChild(UiKit.Fill(new SlotDrag { Name = "Surukle" }));

        Client.OnPlayerState += DurumGeldi;
        Client.OnInventory += _ => RefreshPanels();
        Client.OnChest += SandikGeldi;
        Client.OnRewardState += OnRewards;
        Client.OnBeastBook += b => Quests.OnBeastBook(b);
        Client.OnAchievements += b => Quests.OnAchievements(b);
        Client.OnAchievementUnlocked += Kutlama.Basarim;
        Client.OnWeekly += b => Quests.OnWeekly(b);
        Client.OnTowerState += KuleDurumu;
        Client.OnTreasureState += HazineDurumu;
        Client.OnTreasureResult += HazineBulundu;
        Client.OnTowerChoice += c => { CloseWindows(); Lutuflar.Goster(c, Client.Tower); };
        Client.OnDeathRecap += r => _olumOzeti.Goster(r);
        Client.OnBoxOpened += OnBoxOpened;
        Client.OnServerError += OnBoxError;
        // Etkinlik daveti ortada pencere açmaz: kenarda yanıp sönen simge (PvP'de, dövüşte de aynı).
        Client.OnEventInvite += inv => EventJoin.Add(inv);
        Client.OnEventStatus += st => { EventBanner.Set(st); if (Client.InCastle) EventBanner.Visible = false; };
        Client.OnCastleState += st => { KaleSerit.Set(st); if (st != null) EventBanner.Visible = false; };
        Client.OnDuelState += st =>
        {
            DuelBanner.Set(st);
            if (Client.InDuel) Ticker.Clear();
            if (st.Active != _duelBar || st.Active) SetupSkills(Client.Me?.Level ?? 1);
        };
        _gameMenu.OnEvents = () => { CloseWindows(); Events.Request(); };
        _gameMenu.OnGuide = () => { CloseWindows(); Rehber.Open(); };
        _gameMenu.OnStore = () => { CloseWindows(); Magaza.Request(); };
        _gameMenu.OnWheel = () => { CloseWindows(); Wheel.Request(); };
        _gameMenu.OnClan = () => { CloseWindows(); Clan.Request(); };
        Client.OnClanInvite += inv => ClanInvite.Show(inv);
        Client.OnEventNotice += n => Ticker.Enqueue(n.Text); // eski sunucu
        Client.OnChat += m => { if (m.Channel == ChatChannel.ChatEvent && !Client.InDuel) Ticker.Enqueue(m.Text); };   // maçta yalnız sohbette
        Chat.CanJoinEvent = EventJoin.Has;
        Chat.JoinEvent = EventJoin.Join;
        Client.OnPartyInvite += inv => PartyInvite.Show(inv);
        Client.OnTradeInvite += inv => TradeInvite.Show(inv);
        Client.OnReportResult += r => GameUI.Instance?.Toast(r.Message, 5);
        Client.OnTicketState += st =>
        {
            UpdateMenuDot();
            if (!st.List && st.Open == null && st.Message == "" && st.Unread > 0) Ui.Toast("Destek talebine cevap geldi: Ayarlar → Destek → Taleplerim", 5);
        };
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
                CombatLog.AddInfo(what + " (Menü → Posta)", new Color(1f, 0.85f, 0.45f));
                if (MailWin.Visible) Client.MailListRequest();
            }
        };
        Client.OnTradeState += st => { if (st != null && st.Open) TradeInvite.Visible = false; };
        Client.OnPartyState += st => PartyFrame.Set(st);
        Client.OnGameData += _ => { _lastLevel = -1; _rewardHinted = false; Oneri.Sifirla(); EventBanner.Visible = false; EventJoin.Clear(); Ticker.Clear(); PartyInvite.Visible = false; TradeInvite.Visible = false; ClanInvite.Visible = false; FriendInvite.Visible = false; };
        Callable.From(DuzenDegisti).CallDeferred();   // kurulum sürerken gelen boyut değişimi
    }

    public override void _Notification(int what)
    {
        if (what == NotificationResized && Kuruldu) Callable.From(DuzenDegisti).CallDeferred();   // düğmeler yerleşince
        // Statik olay silinmiş ekranı tutmasın.
        if (what != NotificationPredelete) return;
        PlayerCombat.NpcInteracted -= OnNpcInteracted;
        if (Olaylar.Instance is { } o) o.GorevBitti -= IlkOdul;
    }

    /// Dar ekranda (tablet, çentikli 16:9) dövüş kaydı daralır, Normal/PvP düğmesinin altına girmez.
    void KayitGenisligi()
    {
        // Oyuncu kaydı ya da skill bölümünü kendi yerleştirdiyse (EkranDuzeni.cs) daraltma ona göre anlamsız.
        if (_gKayit.Ozel || _gBeceri.Ozel) { _ozelHaber.OffsetRight = CombatLog.OffsetRight = CombatLog.OffsetLeft + LogW; return; }
        float bos = _modeSwitch.GetGlobalRect().Position.X - GetGlobalRect().Position.X - 12 - CombatLog.OffsetLeft;
        Konusma.OffsetRight = _ozelHaber.OffsetRight = CombatLog.OffsetRight = CombatLog.OffsetLeft + Mathf.Clamp(bos, 240, LogW);
    }

    /// Hikâyenin konuşma kutusu sohbetin üstünde açılır: sohbet taşınınca (solak düzeni) onunla gider, skill tuşlarını örtmez.
    void KonusmaYeri()
    {
        const float en = ChatW + 10 + LogW;
        float x = 20, alt = -ChatBottom;
        if (_gSohbet.Ozel)
        {
            var s = _gSohbet.Yer();
            x = Mathf.Clamp(s.GetCenter().X > Size.X / 2 ? s.End.X - en : s.Position.X, 20, Mathf.Max(20, Size.X - en - 20));
            alt = Mathf.Min(s.End.Y - Size.Y, -ChatBottom);
        }
        Konusma.OffsetLeft = x;
        if (_gSohbet.Ozel || _gKayit.Ozel || _gBeceri.Ozel) Konusma.OffsetRight = x + en;
        Konusma.OffsetBottom = alt;
        Konusma.OffsetTop = alt - ChatH;
    }

    // Sol üst oyuncu kutusu ve sol alt sohbet / dövüş kaydı ölçüleri.
    const float InfoW = 520, InfoH = 146;
    const float TopRightW = 4 * 108 + 3 * 14;
    const float ChatW = 600, ChatH = 300, LogW = 440, ChatBottom = 52; // ChatBottom: XP şeridinin (44) üstü

    DuzenGrubu _gOyuncu, _gSohbet, _gKayit, _gBeceri, _gParti, _gHarita;
    EkranDuzeni _duzen;
    public EkranDuzeni Duzen => _duzen;

    DuzenGrubu Grup(string kod, string ad, float kx, float ky, System.Func<Rect2> alan)
    {
        var g = new DuzenGrubu(kod, ad, new Vector2(kx, ky)) { Alan = alan };
        AddChild(g);
        return g;
    }

    public void OpenDuzen()
    {
        CloseWindows();
        _gameMenu.Close();
        _settings.Close();
        _duzen.Open();
    }

    /// Düzen değişince ona bağlı yerler: kayan duyuru, büyüyen oyuncu kutusunun sağından başlar.
    void DuzenDegisti()
    {
        KayitGenisligi();
        KonusmaYeri();
        var oyuncu = _gOyuncu.Yer();
        Ticker.OffsetLeft = oyuncu.Position.Y < EventTicker.H ? Mathf.Min(oyuncu.End.X + 16, Size.X * 0.5f) : 20 + InfoW + 16;
    }

    ColorRect _pencerePerde;

    /// Pencere açılınca arkasındaki oyun ve düğmeler hafif kararır: yazılar iç içe görünmesin. Dokunuşu tutmaz.
    void PerdeyiKoy(GameWindow w)
    {
        _pencerePerde.Visible = true;
        MoveChild(_pencerePerde, -1);
        MoveChild(w, -1);
    }

    void PerdeyiKaldir() => _pencerePerde.Visible = _windows.Exists(w => w.Visible);

    T AddWindow<T>(T w) where T : GameWindow
    {
        if (_pencerePerde == null)
            AddChild(_pencerePerde = UiKit.Fill(new Perde { Name = "PencerePerdesi", Color = new Color(0, 0, 0, 0.4f), MouseFilter = MouseFilterEnum.Ignore, Visible = false }));
        w.Acildi += () => PerdeyiKoy(w);
        w.VisibilityChanged += PerdeyiKaldir;
        AddChild(w);
        UiKit.CenterAt(w, 0.5f, 0.52f);
        _windows.Add(w);
        return w;
    }

    void BuildInfo()
    {
        // Sol üst: portre + ad satırı, HP / MP, Gold ve ping.
        var info = new PanelContainer();
        info.AddThemeStyleboxOverride("panel", HudArt.PanelBox(8, 0.74f));
        _gOyuncu.AddChild(info);
        UiKit.Corner(info, 0f, 0f, new Vector2(20, 16), new Vector2(InfoW, InfoH));
        _playerPanel = info;
        var row = new HBoxContainer();
        row.AddThemeConstantOverride("separation", 10);
        info.AddChild(row);
        _portrait = new PortraitView(122);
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
        _hp = new UiBar(new Color(0.82f, 0.16f, 0.14f), 34);
        _mp = new UiBar(new Color(0.2f, 0.42f, 0.92f), 27);
        iv.AddChild(_hp);
        iv.AddChild(_mp);
        var line = new HBoxContainer();
        iv.AddChild(line);
        line.AddThemeConstantOverride("separation", 14);
        _gold = UiKit.Label(line, "", UiTheme.FontSmall - 6, HudArt.Gold);
        _gold.AutowrapMode = TextServer.AutowrapMode.Off;
        _gold.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _yakin = UiKit.Label(line, "", UiTheme.FontSmall - 8, UiTheme.TextDim, HorizontalAlignment.Right);
        _yakin.AutowrapMode = TextServer.AutowrapMode.Off;
        _ping = UiKit.Label(line, "", UiTheme.FontSmall - 8, UiTheme.TextDim, HorizontalAlignment.Right);
        _ping.AutowrapMode = TextServer.AutowrapMode.Off;
    }

    /// Kayan duyuru görünürken üst ortadakiler (hedef kutusu, etkinlik şeridi, hedef butonları, nişan çubuğu, buff çubuğu)
    /// şeridin altına kayar: duyuru hiçbir arayüzün üstüne binmesin.
    float _topShift;
    void ShiftTopCenter(bool tickerOn)
    {
        float duyuru = tickerOn ? EventTicker.H - 14 : 0;
        // Kale göstergesi duyurunun altına, öbürleri göstergenin de altına iner.
        if (KaleSerit != null) { KaleSerit.OffsetTop = 8 + duyuru; KaleSerit.OffsetBottom = 8 + duyuru + KalePanel.H; }
        if (KuleSerit != null) { KuleSerit.OffsetTop = 8 + duyuru; KuleSerit.OffsetBottom = 8 + duyuru + KuleGostergesi.H; }
        float want = duyuru + (KaleSerit?.Visible ?? false ? KalePanel.H - 8 : KuleSerit?.Visible ?? false ? KuleGostergesi.H + KuleGostergesi.LutufBoy + 12 : 0);
        float d = want - _topShift;
        if (d == 0) return;
        _topShift = want;
        foreach (var c in new Control[] { EventBanner, DuelBanner, _myBuffs })
        {
            if (c == null) continue;
            c.OffsetTop += d;
            c.OffsetBottom += d;
        }
    }

    int _kuleKat, _kuleEvre = -1;

    /// Kulenin durumu: gösterge, sahnenin göğü ve ışığı, kat duyuruları.
    void KuleDurumu(TowerState st)
    {
        KuleSerit.Set(st);
        if (st == null || st.Phase != 2) Lutuflar.Kapat();
        if (st == null) { (_kuleKat, _kuleEvre) = (0, -1); return; }
        KuleSahnesi.GokSec(st.Sky);
        KuleSahnesi.Instance?.Durum(st);
        if (st.Phase == 2 && _kuleEvre == 1) KuleSahnesi.Instance?.Dalga();
        if (st.Phase == 1 && (st.Floor != _kuleKat || _kuleEvre != 1))
        {
            string bekci = "";
            if (st.Boss && KuleSahnesi.Tarif is { Belts.Count: > 0 } d) bekci = GameDB.Monster(d.Belts[(st.Floor - 1) / 5 % d.Belts.Count].BossId)?.Name ?? "";
            Kutlama.Duyur($"{st.Floor}. KAT", bekci != "" ? $"Bekçi: {bekci}. Yerdeki alan dolmadan kaç!" : st.Belt, bekci != "" ? new Color(1f, 0.45f, 0.28f) : HudArt.Gold, 125);
        }
        (_kuleKat, _kuleEvre) = (st.Floor, st.Phase);
    }

    float _hedefKayma;

    /// Hedef kutusu ve altındaki düğmeler, etkinlik ya da düello şeridi açıkken onun altına iner: rakibin canı
    /// şeridin arkasında kalmasın.
    void HedefYeri()
    {
        // Dar ekranda (tablet, çentik) kutu sol üstteki bilgi kutusuyla sağ üst düğmelerin arasına sığsın.
        float sol = 20 + InfoW + 10 - Size.X / 2, sag = _topRight.Position.X - 12 - Size.X / 2;
        float en = Mathf.Min(520, sag - sol), x = Mathf.Max(sol, Mathf.Min(140 - en / 2, sag - en));
        if (Size.X > 0 && !Mathf.IsEqualApprox(_target.OffsetLeft, x) | !Mathf.IsEqualApprox(_target.OffsetRight, x + en)) (_target.OffsetLeft, _target.OffsetRight) = (x, x + en);
        Control serit = DuelBanner.Visible ? DuelBanner : EventBanner.Visible ? EventBanner : null;
        float want = _topShift + (serit != null ? serit.Size.Y + 16 : 0);
        float d = want - _hedefKayma;
        if (d == 0) return;
        _hedefKayma = want;
        foreach (var c in new Control[] { _target, _aimBar })
        {
            c.OffsetTop += d;
            c.OffsetBottom += d;
        }
    }

    void BuildDeath()
    {
        var dim = UiKit.Fill(new Perde { Color = new Color(0.25f, 0, 0, 0.35f), MouseFilter = MouseFilterEnum.Ignore });
        AddChild(dim);
        var box = new PanelContainer { CustomMinimumSize = new Vector2(820, 0) };
        dim.AddChild(box);
        UiKit.CenterAt(box, 0.5f, 0.45f);
        var v = new VBoxContainer();
        box.AddChild(v);
        v.AddThemeConstantOverride("separation", 18);
        UiKit.Title(v, "Öldün").AddThemeColorOverride("font_color", new Color(1f, 0.42f, 0.35f));
        _deathText = UiKit.Label(v, "", UiTheme.FontSmall, UiTheme.Text, HorizontalAlignment.Center);
        _olumOzeti = UiKit.Add(v, new OlumOzeti { Name = "OlumOzeti" });
        _dirilBtn = UiKit.Button(v, "Dönüş Noktasında Diril", () => Client.Revive(), UiTheme.AccentDark, UiTheme.FontNormal, 100);
        _death = dim;
        _death.Visible = false;
    }

    bool _devOlum;
    /// Oto-test: ölmeden ölüm ekranı; null kapatır.
    public void DevOlum(DeathRecap r)
    {
        _death.Visible = _devOlum = r != null;
        _deathText.Text = "Seviyene uygun, daha kolay bir yaratık dene.";
        _olumOzeti.Goster(r);
    }

    // ---------------- Kısayollar ----------------

    public override void _UnhandledKeyInput(InputEvent e)
    {
        if (!Visible || GameUI.IsTyping || FotoModu.Acik || WorldBuilder.YuklemeEkraniAcik || e is not InputEventKey k || !k.Pressed || k.Echo) return;
        if (Smith.Busy) return; // Demirci animasyonu sürerken kısayollar (çanta, harita…) açılmaz
        var pc = PlayerCombat.Instance;
        switch (k.Keycode)
        {
            case Key.Space: pc?.AttackButton(); break;
            case Key.Z: pc?.SelectNearestEnemy(); break;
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
        _duzen.Close();   // Ayarlar'a döner: ondan önce
        _settings.Close();
        _barEditor.Close();
        _gameMenu.Close();
        _oyuncuMenu.Kapat();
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
        Ozel.YeniOturum(Client.World?.Character?.Name ?? "");
        CombatLog.Clear();
        CloseWindows();
        _lastLevel = -1;
    }

    public override void _Process(double delta)
    {
        if (!Visible) return;
        UpdateCombat();
        UpdateKolaylik(delta);
        double now = Time.GetTicksMsec() / 1000.0;
        if (now < _nextRefresh) return;
        _nextRefresh = now + 0.5;
        Refresh();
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
        _gold.Text = me != null ? $"{UiKit.Sayi(me.Gold)} Gold" : "";
        int ms = Client.PingMs;
        int near = WorldView.Instance?.PlayerCount ?? 0;
        _yakin.Text = near > 0 ? $"Yakında {near}" : "";
        _ping.Text = ms > 0 ? $"{ms} ms" : "- ms";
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
        if (Pvp.Visible && !Pvp.Ornek && !(PlayerCombat.Instance?.NearNpc("pvp_tuccar") ?? true)) Pvp.Close();
        if (Gates.Visible && !Gates.Ornek && !(PlayerCombat.Instance?.NearNpc(GateView.TypeId) ?? true)) Gates.Close();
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
        if (_duzen.Visible)
        {
            _duzen.Close();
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
        if (_oyuncuMenu.Visible)
        {
            _oyuncuMenu.Kapat();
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
        if (Ozel.Visible)
        {
            Ozel.Kapat();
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
