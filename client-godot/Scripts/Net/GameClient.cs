// Login → karakter → oyun sunucusu akışını ve mobil için otomatik yeniden bağlanmayı yönetir.
// Unity'den bağımsız saf C#; Unity tarafında NetworkManager her karede Poll() çağırır.
// Olaylar (OnWorldUpdate vb.) her zaman Poll() içinde, yani ana iş parçacığında tetiklenir.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Mmo.Net.Proto;

namespace Mmo.Net
{
    public enum ClientState
    {
        Disconnected,
        LoggedIn,       // login sunucusundayız (karakter seçimi)
        InWorld,        // oyun sunucusundayız
        Reconnecting,   // bağlantı koptu, devam jetonuyla geri dönülüyor
    }

    public sealed class NetException : Exception
    {
        public ResultCode Code { get; }
        public NetException(ResultCode code) : base(code.ToString()) { Code = code; }
        /// ErrAccountBanned: cezanın sebebi ve bitişi (Unix ms); bilinmiyorsa boş ve 0.
        public string BanReason { get; init; } = "";
        public long BannedUntilMs { get; init; }
    }

    public sealed class GameClient : IDisposable
    {
        /// Sürüm numarası: sunucudaki min_client_version'dan küçükse giriş reddedilir.
        public int ClientVersion = 1;
        /// Uygulamanın sürüm kodu (APK): sunucuda daha yenisi varsa girilmez, oyundaysa çıkarılır.
        public int AppCode;
        public string LoginHost = "127.0.0.1";
        public int LoginPort = 7000;

        public ClientState State { get; private set; } = ClientState.Disconnected;
        public EnterWorldResponse World { get; private set; }
        public uint MyEntityId => World?.EntityId ?? 0;
        public int PingMs { get; private set; }

        public event Action<ClientState> OnStateChanged;
        public event Action<WorldUpdate> OnWorldUpdate;
        public event Action<PositionCorrection> OnCorrection;
        public event Action<ChatMessage> OnChat;
        public event Action<string> OnKicked;
        /// Yeniden bağlanma tamamen başarısız oldu: kullanıcıyı giriş ekranına döndür.
        public event Action OnSessionLost;
        /// Sunucuda daha yeni sürüm var, bu uygulamayla oynanamaz: güncelleme ekranı açılır.
        public event Action OnVersionOld;
        public event Action<ErrorResponse> OnServerError;

        // ---- Dövüş, eşya, pazar ----
        /// Oyun verisi (eşya/skill/canavar isimleri); sunucu girişte gönderir.
        public GameData Data { get; private set; }
        /// Kendi karakterimin son durumu (HP, MP, XP, Gold...).
        public PlayerState Me { get; private set; }
        public InventoryState Inventory { get; private set; }
        public event Action<GameData> OnGameData;
        public event Action<PlayerState> OnPlayerState;
        public event Action<InventoryState> OnInventory;
        public event Action<SkillUsed> OnSkillUsed;
        public event Action<ChestContents> OnChest;
        /// Hesabın ortak bankası (Bankacı'da açılınca gelir).
        public BankState Bank { get; private set; }
        public event Action<BankState> OnBank;
        /// Kâhya: giriş ödülü serisi ve günlük görevler (sunucu değiştikçe gönderir).
        public RewardState Rewards { get; private set; }
        /// Yaratık Defteri'nin sayıları; defter açılınca istenir (AskBeastBook), o zamana dek null.
        public BeastBook Beasts { get; private set; }
        public event Action<RewardState> OnRewardState;
        public event Action<BeastBook> OnBeastBook;
        /// Başarımların durumu; sekme açılınca istenir (AskAchievements), o zamana dek null.
        public AchievementList Achievements { get; private set; }
        public event Action<AchievementList> OnAchievements;
        public event Action<AchievementUnlocked> OnAchievementUnlocked;
        public event Action<DeathRecap> OnDeathRecap;
        public event Action<BoxOpened> OnBoxOpened;
        /// Saatli etkinlik daveti ve katıldığın etkinliğin durumu.
        public event Action<EventInvite> OnEventInvite;
        public event Action<EventStatus> OnEventStatus;
        public event Action<EventNotice> OnEventNotice;
        /// Parti: aynı ırktan en fazla 8 kişi. Party null ya da üyesiz = partide değilsin.
        public PartyState Party { get; private set; }
        public event Action<PartyState> OnPartyState;
        public event Action<PartyInvite> OnPartyInvite;
        /// Gerçek oyuncularla parti. Kiralık botlarla parti (yalnız sana özel) burada sayılmaz: InHiredParty.
        public bool InParty => Party != null && Party.Members.Count > 0 && !InHiredParty;
        public bool InHiredParty
        {
            get
            {
                if (Party != null)
                    foreach (var m in Party.Members) if (m.Hired) return true;
                return false;
            }
        }
        /// Kiralık parti üyeleri (sunucu kiralik.go): istenince ve kiralama değişince gelir.
        public HireInfo Hire { get; private set; }
        public event Action<HireInfo> OnHireInfo;

        /// Klan (0.87.0, sunucu clan.go): son ClanInfo (Klan Bilgisi açılınca ve klan değişince gelir).
        public ClanInfo Clan { get; private set; }
        public event Action<ClanInfo> OnClanInfo;
        public event Action<ClanInvite> OnClanInvite;
        public bool InClan => Clan != null && Clan.InClan;

        /// Takas: açık takasın son durumu (Trade null ya da Open false = takasta değilsin).
        public TradeState Trade { get; private set; }
        public event Action<TradeState> OnTradeState;
        public event Action<TradeInvite> OnTradeInvite;
        public bool InTrade => Trade != null && Trade.Open;

        /// Arkadaş listesi (0.85.0): istenince ve her değişimde gelir.
        public FriendList Friends { get; private set; }
        public event Action<FriendList> OnFriendList;
        public event Action<ReportResult> OnReportResult;
        /// Destek talepleri: liste, açılan talep ya da yalnız okunmamış cevap sayısı.
        public event Action<TicketState> OnTicketState;
        public int UnreadTickets { get; private set; }
        public event Action<SoldList> OnSoldList;
        public event Action<FriendInvite> OnFriendInvite;
        /// Posta kutusu (kutu açılınca ve değişince gelir) ve okunmamış posta sayısı (bildirimle de güncellenir).
        public MailList Mail { get; private set; }
        public int UnreadMail { get; private set; }
        public event Action<MailList> OnMailList;
        public event Action<MailNotice> OnMailNotice;
        public event Action<MailSendResult> OnMailSendResult;

        /// Binekler: sahip olunanlar ve şu an binilen (girişte ve değişince gelir).
        public MountState Mounts { get; private set; }
        public event Action<MountState> OnMountState;
        /// Yardımcı (peri) sahibinin bir sandığını topladı: peri sandığa uçar.
        public event Action<CompanionPickup> OnCompanionPickup;
        public event Action<GateListResponse> OnGateList;
        /// Düello Sezonu (0.64.0): kayıt/turnuva bilgisi ve maçtaki durum. Duel null ya da Active false = maçta değilsin.
        public event Action<DuelInfo> OnDuelInfo;
        public DuelState Duel { get; private set; }
        public bool InDuel => Duel != null && Duel.Active;
        public event Action<DuelState> OnDuelState;
        /// Klan Kale Savaşı (0.174.0): savaştaki durum (saniyede bir), pencere bilgisi, sonuç ve kalenin sahibi. Kale.cs.
        public CastleState Castle { get; private set; }
        public bool InCastle => Castle != null && Castle.Active;
        public event Action<CastleState> OnCastleState;
        public event Action<CastleInfo> OnCastleInfo;
        public event Action<DungeonInfo> OnDungeonInfo;
        /// Nöbet Kulesi (0.281.0): içerideyken saniyede bir gelen durum (dışarıdayken null), lütuf seçimi, sonuç ve pencere bilgisi.
        public TowerState Tower { get; private set; }
        public bool InTower => Tower != null;
        public event Action<TowerState> OnTowerState;
        public event Action<TowerInfo> OnTowerInfo;
        /// Üstündeki Hazine Haritası (yoksa null).
        public TreasureState Treasure { get; private set; }
        public event Action<TreasureState> OnTreasureState;
        public event Action<TreasureResult> OnTreasureResult;
        public event Action<TowerChoice> OnTowerChoice;
        public event Action<TowerResult> OnTowerResult;
        /// Haftalık hedefler; sekme açılınca istenir (AskWeekly), o zamana dek null.
        public WeeklyGoals Weekly { get; private set; }
        public event Action<WeeklyGoals> OnWeekly;
        public event Action<CastleResult> OnCastleResult;
        public CastleOwner CastleOwner { get; private set; }
        public event Action<CastleOwner> OnCastleOwner;
        /// Etkinlikler penceresi: bütün etkinlikler (katıldıkların önce, sonra yaklaşanlar).
        public event Action<EventList> OnEventList;
        public event Action<PvpRankingResponse> OnPvpRanking;

        NetConnection _login;
        NetConnection _game;
        /// Ağ taklidi açıkken (yalnız oto-test) bırakılma zamanını bekleyen paketler.
        readonly Queue<(long, Envelope)> _bekleyen = new Queue<(long, Envelope)>();
        string _gameHost;
        int _gamePort;
        string _resumeToken;
        bool _reconnecting;

        // Kopan oturumu kendiliğinden yeniden açmak için (yalnız bellekte; Logout siler).
        LoginRequest _giris;   // kullanıcı adı ve şifre ya da cihaz anahtarı
        long _karakter;
        /// InWorld'e yeni bir oyun oturumuyla mı gelindi (giriş ya da sunucu yeniden başlayınca kendiliğinden giriş)?
        /// Devam jetonuyla dönülünce false: karakter dünyada kalmıştı.
        public bool YeniOturum { get; private set; }

        /// Sunucu kapanırken attığı oyuncuya bu yazıyı yollar (server/internal/game/world.go → shutdown).
        const string SunucuKapaniyor = "sunucu kapanıyor";
        /// Sunucudan bu kadar süre hiç paket gelmezse (5 sn'de bir ping yanıtı gelmeli) bağlantı ölmüş sayılır: Wi-Fi'dan
        /// mobil veriye geçince soket çoğu zaman hata vermeden donuyor, oyun dakikalarca hareketsiz kalıyordu.
        const long SessizlikMs = 12000;
        /// Uygulama arka plandan döndü (ana iş parçacığı DonusEsigiMs'den uzun durdu): soket o arada çoğu zaman sessizce
        /// ölmüştür. İlk paket bu kadar sürede gelmezse 12 sn beklenmez, yeniden bağlanılır.
        const long DonusSessizlikMs = 4000, DonusEsigiMs = 8000;
        /// Sunucu yeniden başlarken (güncelleme) en uzun bekleme.
        const int YenidenGirisSn = 150;
        long _sonPoll, _sessizlikBasi;
        bool _donus;   // arka plandan dönüldü, henüz paket gelmedi
        DateTime _lastPing = DateTime.MinValue;
        bool _disposed;

        // ---------------- Login sunucusu ----------------

        async Task<NetConnection> LoginConn()
        {
            if (_login == null || _login.IsClosed)
                _login = await NetConnection.ConnectAsync(LoginHost, LoginPort);
            return _login;
        }

        /// Login sunucusuna istek. Yanıt gelmezse bağlantı bırakılır: sonraki deneme ölü sokette beklemesin.
        /// oturum: istek giriş yapılmış olmasını ister. Login sunucusu 2 dakika sessiz bağlantıyı kapatır (karakter
        /// oluşturma ekranında kolayca geçer); o zaman aynı bilgilerle yeniden girilir.
        async Task<Envelope> LoginRequest(Envelope env, bool oturum)
        {
            if (oturum && (_login == null || _login.IsClosed) && _giris != null)
            {
                try { await GirisYap(_giris); }
                catch (Exception e)
                {
                    _login?.Dispose();   // giriş yapılmamış açık bağlantı kalmasın
                    _login = null;
                    // Cihaz anahtarı iptal edilmiş: beklemek düzeltmez (YenidenGir bu koda bakar).
                    if (e is NetException { Code: ResultCode.ErrInvalidToken }) throw new NetException(ResultCode.ErrInvalidCredentials);
                    throw;
                }
            }
            var c = await LoginConn();
            try { return await c.RequestAsync(env); }
            catch (Exception)
            {
                c.Dispose();
                if (_login == c) _login = null;
                throw;
            }
        }

        async Task<LoginResponse> GirisYap(LoginRequest istek)
        {
            var r = await LoginRequest(new Envelope { LoginReq = istek }, false);
            if (r.LoginResp?.Result == ResultCode.ErrAccountBanned)
                throw new NetException(ResultCode.ErrAccountBanned) { BanReason = r.LoginResp.BanReason, BannedUntilMs = r.LoginResp.BannedUntilMs };
            Check(r.LoginResp?.Result);
            if (r.LoginResp.DeletionCancelled) SilmeIptalOldu = true;
            return r.LoginResp;
        }

        /// Kapalı hesabın itirazı: girişi az önce reddedilen bağlantıdan gider (kopmuşsa sunucu yeniden giriş ister).
        public async Task<ReportResult> AppealAsync(string text) =>
            (await LoginRequest(new Envelope { AppealReq = new AppealRequest { Text = text ?? "" } }, false)).ReportResult
            ?? throw new NetException(ResultCode.ErrInternal);

        // ---- Hesap işlemleri (HesapPaneli.cs, giriş ekranı) ----

        /// Son girişte bekleyen hesap silme iptal oldu; okuyan sıfırlar.
        public bool SilmeIptalOldu { get; set; }

        async Task<AccountResult> Hesap(Envelope env, bool oturum = true) =>
            (await LoginRequest(env, oturum)).AccountResult ?? throw new NetException(ResultCode.ErrInternal);

        /// Olduysa cevapta bu cihazın yeni anahtarı gelir; kopunca yeniden giriş onunla yapılır.
        public async Task<AccountResult> ChangePasswordAsync(string eski, string yeni)
        {
            var r = await Hesap(new Envelope { ChangePasswordReq = new ChangePasswordRequest { OldPassword = eski, NewPassword = yeni } });
            if (r.Ok && r.DeviceToken != "") _giris = new LoginRequest { DeviceToken = r.DeviceToken, ClientVersion = ClientVersion, AppCode = AppCode };
            return r;
        }

        public Task<AccountResult> RecoveryCodeAsync(string sifre) =>
            Hesap(new Envelope { RecoveryCodeReq = new RecoveryCodeRequest { Password = sifre } });

        public Task<AccountResult> RecoverAsync(string user, string kod, string yeni) =>
            Hesap(new Envelope { RecoverReq = new RecoverRequest { Username = user, Code = kod, NewPassword = yeni } }, false);

        public Task<AccountResult> DeleteCharacterAsync(long id, string ad) =>
            Hesap(new Envelope { DeleteCharReq = new DeleteCharacterRequest { CharacterId = id, Name = ad } });

        public Task<AccountResult> RestoreCharacterAsync(long id) =>
            Hesap(new Envelope { RestoreCharReq = new RestoreCharacterRequest { CharacterId = id } });

        public Task<AccountResult> DeleteAccountAsync(string sifre) =>
            Hesap(new Envelope { DeleteAccountReq = new DeleteAccountRequest { Password = sifre } });

        public async Task RegisterAsync(string username, string password)
        {
            var r = await LoginRequest(new Envelope
            {
                RegisterReq = new RegisterRequest { Username = username, Password = password, ClientVersion = ClientVersion }
            }, false);
            Check(r.RegisterResp?.Result);
        }

        public async Task LoginAsync(string username, string password)
        {
            var istek = new LoginRequest { Username = username, Password = password, ClientVersion = ClientVersion, AppCode = AppCode };
            await GirisYap(istek);
            _giris = istek;
            SetState(ClientState.LoggedIn);
        }

        /// Şifreyle giriş; cevapta "bu cihazda açık kal" anahtarı gelir (eski sunucuda boş).
        public async Task<string> LoginRememberAsync(string username, string password)
        {
            var istek = new LoginRequest { Username = username, Password = password, ClientVersion = ClientVersion, AppCode = AppCode };
            var r = await GirisYap(new LoginRequest(istek) { Remember = true });
            // Kopunca yeniden giriş anahtarla olur; şifre bellekte tutulmaz.
            _giris = r.DeviceToken == "" ? istek : new LoginRequest { DeviceToken = r.DeviceToken, ClientVersion = ClientVersion, AppCode = AppCode };
            SetState(ClientState.LoggedIn);
            return r.DeviceToken;
        }

        /// Cihaz anahtarıyla (şifresiz) giriş; hesabın kullanıcı adını verir.
        public async Task<string> LoginWithDeviceAsync(string token)
        {
            var istek = new LoginRequest { DeviceToken = token, ClientVersion = ClientVersion, AppCode = AppCode };
            var r = await GirisYap(istek);
            _giris = istek;
            SetState(ClientState.LoggedIn);
            return r.Username;
        }

        /// Cihaz anahtarını sunucuda iptal eder (çıkış). Cevabı yok; oyuncu bekletilmez, ulaşılamazsa anahtar süresi
        /// dolunca düşer.
        public async Task ForgetDeviceAsync(string token)
        {
            using var c = await NetConnection.ConnectAsync(LoginHost, LoginPort);
            c.Send(new Envelope { ForgetDeviceReq = new ForgetDeviceRequest { DeviceToken = token } });
            await Task.Delay(1000);
        }

        public async Task<CharacterListResponse> GetCharactersAsync()
        {
            var r = await LoginRequest(new Envelope { CharListReq = new CharacterListRequest() }, true);
            Check(r.CharListResp?.Result);
            return r.CharListResp;
        }

        public async Task<CharacterSummary> CreateCharacterAsync(string name, CharacterClass cls, Faction faction)
        {
            var r = await LoginRequest(new Envelope
            {
                CreateCharReq = new CreateCharacterRequest { Name = name, Class = cls, Faction = faction }
            }, true);
            Check(r.CreateCharResp?.Result);
            return r.CreateCharResp.Character;
        }

        /// Karakteri seçer, oyun sunucusuna bağlanır ve dünyaya girer.
        public async Task EnterWorldAsync(long characterId)
        {
            CloseGame();
            var (conn, w) = await DunyayaBaglan(characterId);
            DunyayaGir(conn, w, characterId);
        }

        /// Karakteri seçip oyun sunucusuna bağlanır; istemcinin durumuna henüz dokunmaz.
        async Task<(NetConnection, EnterWorldResponse)> DunyayaBaglan(long characterId)
        {
            var r = await LoginRequest(new Envelope
            {
                SelectCharReq = new SelectCharacterRequest { CharacterId = characterId }
            }, true);
            Check(r.SelectCharResp?.Result);
            var sel = r.SelectCharResp;

            // Login bağlantısına artık gerek yok.
            _login?.Dispose();
            _login = null;

            _gameHost = sel.GameHost;
            _gamePort = sel.GamePort;
            var conn = await NetConnection.ConnectAsync(_gameHost, _gamePort);
            try
            {
                var e = await conn.RequestAsync(new Envelope
                {
                    EnterWorldReq = new EnterWorldRequest { WorldToken = sel.WorldToken, ClientVersion = ClientVersion, AppCode = AppCode }
                });
                Check(e.EnterWorldResp?.Result);
                return (conn, e.EnterWorldResp);
            }
            catch (Exception)
            {
                conn.Dispose();
                throw;
            }
        }

        /// Yeni oyun oturumunu başlatır. Bağlantı ancak burada Poll'a açılır: ilk paketler (çanta, durum) eski
        /// oturumun verisi silindikten sonra işlenir.
        void DunyayaGir(NetConnection conn, EnterWorldResponse w, long characterId)
        {
            CloseGame();
            World = w;
            Me = null;
            Inventory = null;
            Bank = null;
            Rewards = null;
            Beasts = null;
            Achievements = null;
            Tower = null;
            Treasure = null;
            Weekly = null;
            Mounts = null;
            Sold = null;   // geri alma listesi önceki oturumundu
            _karakter = characterId;
            _resumeToken = w.ResumeToken;
            _game = conn;
            YeniOturum = true;
            SetState(ClientState.InWorld);
        }

        // ---------------- Oyun içi gönderimler ----------------

        public void SendMove(float x, float z, float yaw, bool moving)
        {
            if (State != ClientState.InWorld) return;
            _game?.Send(new Envelope
            {
                MoveReq = new MoveRequest { Position = new Vec2 { X = x, Z = z }, Yaw = yaw, Moving = moving }
            });
        }

        public void SendChat(ChatChannel channel, string text, string whisperTo = "")
        {
            if (State != ClientState.InWorld || string.IsNullOrWhiteSpace(text)) return;
            _game?.Send(new Envelope
            {
                ChatSend = new ChatSend { Channel = channel, Text = text, TargetName = whisperTo ?? "" }
            });
        }

        void SendGame(Envelope env)
        {
            if (State != ClientState.InWorld) return;
            _game?.Send(env);
        }

        /// Performans özeti (PerformansOzeti.cs); yanıtı yok.
        /// Harita kuruldu, yükleme ekranı kapandı (sunucudaki yükleme koruması biter).
        public void SendMapLoaded(int mapId) => SendGame(new Envelope { MapLoaded = new MapLoaded { MapId = mapId } });

        public void SendPerf(PerfSummary ozet) => SendGame(new Envelope { PerfSummary = ozet });

        public void Attack(uint targetId) => SendGame(new Envelope { AttackReq = new AttackRequest { TargetId = targetId } });
        public void UseSkill(string skillId, uint targetId) =>
            SendGame(new Envelope { UseSkillReq = new UseSkillRequest { SkillId = skillId, TargetId = targetId } });

        /// Yere atılan alan skill'i (Meteor, Alev Yağmuru...): işaretlenen dairenin merkezi (dünya x, z).
        public void UseSkillAt(string skillId, float x, float z) =>
            SendGame(new Envelope { UseSkillReq = new UseSkillRequest { SkillId = skillId, Point = new Vec2 { X = x, Z = z } } });
        /// Kostümü tak: bonus "atak", "defans" ya da "can" (parça zaten üstündeyse süre uzar, bonus değişmez).
        public void WearCostume(int slot, string bonus) => SendGame(new Envelope { UseItemReq = new UseItemRequest { Slot = slot, Option = bonus ?? "" } });
        /// Kostümü çıkarıp çantaya koy; bonusu ve süresi eşyada kalır.
        public void RemoveCostume(EquipSlot slot) => SendGame(new Envelope { CostumeRemoveReq = new CostumeRemoveRequest { Slot = slot } });
        public void HideCostume(EquipSlot slot, bool hidden) => SendGame(new Envelope { CostumeHideReq = new CostumeHideRequest { Slot = slot, Hidden = hidden } });
        public void UseItem(int slot) => SendGame(new Envelope { UseItemReq = new UseItemRequest { Slot = slot } });
        /// Eşyayı tak. Yüzük ve küpede iki yuvadan biri seçilebilir; seçilmezse ilk boş yuva, yoksa ilk yuva.
        public void Equip(int slot, EquipSlot yuva = EquipSlot.EquipNone) => SendGame(new Envelope { UseItemReq = new UseItemRequest
        {
            Slot = slot,
            Option = yuva switch
            {
                EquipSlot.EquipRing1 or EquipSlot.EquipEarring1 => "1",
                EquipSlot.EquipRing2 or EquipSlot.EquipEarring2 => "2",
                _ => "",
            },
        } });
        public void Unequip(EquipSlot slot) => SendGame(new Envelope { UnequipReq = new UnequipRequest { EquipSlot = slot } });
        public void ShopBuy(string itemId, int count) =>
            SendGame(new Envelope { ShopBuyReq = new ShopBuyRequest { ItemId = itemId, Count = count } });
        public void ShopSell(int slot, int count) =>
            SendGame(new Envelope { ShopSellReq = new ShopSellRequest { Slot = slot, Count = count } });
        public void AddStat(StatType stat, int amount) =>
            SendGame(new Envelope { AddStatReq = new AddStatRequest { Stat = stat, Amount = amount } });
        /// Kâhya'da Gold karşılığı bütün dağıtılmış puanları geri alır (fiyat Me.StatResetPrice).
        public void ResetStats() => SendGame(new Envelope { StatResetReq = new StatResetRequest() });
        public void Revive() => SendGame(new Envelope { ReviveReq = new ReviveRequest() });
        public void OpenChest(uint id) => SendGame(new Envelope { OpenChestReq = new OpenChestRequest { ChestId = id } });
        public void TakeChest(uint id, int index, bool gold = false) =>
            SendGame(new Envelope { TakeChestReq = new TakeChestRequest { ChestId = id, Index = index, TakeGold = gold } });

        /// Çantada sürükle bırak: from yuvasındaki eşyayı to yuvasına taşır (doluysa yer değiştirir).
        public void MoveItem(int from, int to) =>
            SendGame(new Envelope { InvMoveReq = new InventoryMoveRequest { From = from, To = to } });
        /// Çantadaki yuvadaki eşyayı kalıcı olarak siler (çöp kutusu). count = 0: bütün yığın.
        public void DeleteItem(int slot, int count = 0) =>
            SendGame(new Envelope { InvDeleteReq = new InventoryDeleteRequest { Slot = slot, Count = count } });
        public void BankOpen() => SendGame(new Envelope { BankOpenReq = new BankOpenRequest() });
        /// Çantadaki yuvayı bankaya koyar. to = -1: ilk uygun yuva. count = 0: hepsi.
        public void BankDeposit(int slot, int to = -1, int count = 0) =>
            SendGame(new Envelope { BankDepositReq = new BankDepositRequest { Slot = slot, To = to, Count = count } });
        public void BankWithdraw(int slot, int to = -1, int count = 0) =>
            SendGame(new Envelope { BankWithdrawReq = new BankWithdrawRequest { Slot = slot, To = to, Count = count } });
        public void BankMove(int from, int to) =>
            SendGame(new Envelope { BankMoveReq = new BankMoveRequest { From = from, To = to } });
        /// Bineğe bin; zaten bindiği bineği ya da boş verirsen in.
        public void ToggleMount(string mountId) =>
            SendGame(new Envelope { MountToggleReq = new MountToggleRequest { MountId = mountId ?? "" } });
        /// Yardımcıyı (periyi) çağır; zaten yanındakini ya da boş verirsen gönder.
        public void ToggleCompanion(string id) =>
            SendGame(new Envelope { CompanionToggleReq = new CompanionToggleRequest { CompanionId = id ?? "" } });
        public void ClaimLoginReward() => SendGame(new Envelope { ClaimLoginReq = new ClaimLoginRewardRequest() });
        /// Bir hikâye anlatımı görüldü ("acilis", "son" ya da bölümün kodu): bir daha kendiliğinden oynamaz.
        /// Karakter hareketi (GameData.emotes): selam, dans, oturma. Hareketi herkese, yapana da, sunucu duyurur.
        public void Emote(string id) => SendGame(new Envelope { EmoteReq = new EmoteRequest { Id = id } });
        public void AskAchievements() => SendGame(new Envelope { AchievementListReq = new AchievementListRequest() });
        /// Adın altında görünen unvan (boş: gösterme).
        public void SelectTitle(string unvan) => SendGame(new Envelope { TitleSelectReq = new TitleSelectRequest { Title = unvan } });

        public void AskBeastBook() => SendGame(new Envelope { BeastBookReq = new BeastBookRequest() });

        public void StorySeen(string id) =>
            SendGame(new Envelope { StorySeenReq = new StorySeenRequest { Id = id } });

        public void ClaimQuest(string questId) =>
            SendGame(new Envelope { ClaimQuestReq = new ClaimQuestRequest { QuestId = questId } });

        // ---- Klan Kale Savaşı ----
        public void DungeonInfoReq() => SendGame(new Envelope { DungeonInfoReq = new DungeonInfoRequest() });
        public void DungeonEnter() => SendGame(new Envelope { DungeonEnterReq = new DungeonEnterRequest() });
        public void TreasureDig() => SendGame(new Envelope { TreasureDigReq = new TreasureDigRequest() });
        public void TowerInfoReq() => SendGame(new Envelope { TowerInfoReq = new TowerInfoRequest() });
        public void TowerEnter() => SendGame(new Envelope { TowerEnterReq = new TowerEnterRequest() });
        public void TowerLeave() => SendGame(new Envelope { TowerLeaveReq = new TowerLeaveRequest() });
        public void TowerChoose(string id) => SendGame(new Envelope { TowerChooseReq = new TowerChooseRequest { Id = id } });
        public void TowerReroll() => SendGame(new Envelope { TowerChooseReq = new TowerChooseRequest { Reroll = true } });
        public void AskWeekly() => SendGame(new Envelope { WeeklyGoalsReq = new WeeklyGoalsRequest() });
        public void ClaimWeekly(string id) => SendGame(new Envelope { WeeklyGoalClaimReq = new WeeklyGoalClaimRequest { Id = id } });
        public void DungeonLeave() => SendGame(new Envelope { DungeonLeaveReq = new DungeonLeaveRequest() });
        public void CastleInfoReq() => SendGame(new Envelope { CastleInfoReq = new CastleInfoRequest() });
        public void CastleRegister() => SendGame(new Envelope { CastleRegisterReq = new CastleRegisterRequest() });
        public void CastleEnter() => SendGame(new Envelope { CastleEnterReq = new CastleEnterRequest() });
        public void CastleRoster(System.Collections.Generic.IEnumerable<long> asil, System.Collections.Generic.IEnumerable<long> yedek)
        {
            var r = new CastleRosterRequest();
            r.Starters.AddRange(asil);
            r.Reserves.AddRange(yedek);
            SendGame(new Envelope { CastleRosterReq = r });
        }

        // ---- Klan ----
        public void ClanInfoReq() => SendGame(new Envelope { ClanInfoReq = new ClanInfoRequest() });
        public void ClanCreate(string name) => SendGame(new Envelope { ClanCreateReq = new ClanCreateRequest { Name = name ?? "" } });
        public void ClanInviteByName(string name) =>
            SendGame(new Envelope { ClanInviteReq = new ClanInviteRequest { TargetName = name ?? "" } });
        public void ClanInviteById(uint entityId) =>
            SendGame(new Envelope { ClanInviteReq = new ClanInviteRequest { TargetId = entityId } });
        public void ReplyClan(string clanName, bool accept) =>
            SendGame(new Envelope { ClanInviteReply = new ClanInviteReply { ClanName = clanName ?? "", Accept = accept } });
        public void ClanLeave() => SendGame(new Envelope { ClanLeaveReq = new ClanLeaveRequest() });
        public void ClanDisband() => SendGame(new Envelope { ClanDisbandReq = new ClanDisbandRequest() });
        public void ClanKick(long charId) => SendGame(new Envelope { ClanKickReq = new ClanKickRequest { CharacterId = charId } });
        public void ClanSetRole(long charId, ClanRole role) =>
            SendGame(new Envelope { ClanRoleReq = new ClanRoleRequest { CharacterId = charId, Role = role } });
        public void ClanDonate(int tier) => SendGame(new Envelope { ClanDonateReq = new ClanDonateRequest { Tier = tier } });
        public void ClanShopBuy(string id) => SendGame(new Envelope { ClanShopBuyReq = new ClanShopBuyRequest { Id = id ?? "" } });

        public void PartyInviteByName(string name) =>
            SendGame(new Envelope { PartyInviteReq = new PartyInviteRequest { TargetName = name ?? "" } });
        public void PartyInviteById(uint entityId) =>
            SendGame(new Envelope { PartyInviteReq = new PartyInviteRequest { TargetId = entityId } });
        public void ReplyParty(string fromName, bool accept) =>
            SendGame(new Envelope { PartyInviteReply = new PartyInviteReply { FromName = fromName ?? "", Accept = accept } });
        public void TradeRequestById(uint entityId) =>
            SendGame(new Envelope { TradeReq = new TradeRequest { TargetId = entityId } });
        public void TradeReply(string fromName, bool accept) =>
            SendGame(new Envelope { TradeInviteReply = new TradeInviteReply { FromName = fromName ?? "", Accept = accept } });
        /// Teklifin tamamı: (çanta yuvası, adet) listesi ve Gold.
        public void TradeSetOffer(System.Collections.Generic.IEnumerable<(int slot, int count)> items, long gold)
        {
            var o = new TradeSetOffer { Gold = gold };
            foreach (var (slot, count) in items) o.Items.Add(new TradeOfferItem { Slot = slot, Count = count });
            SendGame(new Envelope { TradeOffer = o });
        }
        // ---- Arkadaş listesi ve engelleme ----
        public void FriendListRequest() => SendGame(new Envelope { FriendListReq = new FriendListRequest() });
        public void FriendAdd(string name) => SendGame(new Envelope { FriendAddReq = new FriendAddRequest { Name = name ?? "" } });
        public void FriendAddById(uint entityId) => SendGame(new Envelope { FriendAddReq = new FriendAddRequest { TargetId = entityId } });
        public void FriendReply(string fromName, bool accept) =>
            SendGame(new Envelope { FriendInviteReply = new FriendInviteReply { FromName = fromName ?? "", Accept = accept } });
        public void FriendRemove(long characterId) => SendGame(new Envelope { FriendRemoveReq = new FriendRemoveRequest { CharacterId = characterId } });
        public void Block(string name, long characterId = 0) =>
            SendGame(new Envelope { BlockReq = new BlockRequest { Name = name ?? "", CharacterId = characterId } });
        /// Oyuncu şikâyeti (hedefle) ya da destek yazısı (ReportBug, ReportAppeal, ReportIdea). Cevabı OnReportResult.
        public void Report(ReportReason reason, string note, string name = "", uint entityId = 0) =>
            SendGame(new Envelope { ReportReq = new ReportRequest { Reason = reason, Note = note ?? "", TargetName = name ?? "", TargetId = entityId } });
        /// Destek talepleri listesi / bir talep (reply doluysa önce yazılır). Cevabı OnTicketState.
        public void TicketList() => SendGame(new Envelope { TicketReq = new TicketRequest() });
        public void TicketOpen(long id, string reply = "") => SendGame(new Envelope { TicketReq = new TicketRequest { Id = id, Reply = reply ?? "" } });
        public void Unblock(long characterId) => SendGame(new Envelope { BlockReq = new BlockRequest { CharacterId = characterId, Unblock = true } });

        // ---- Posta ----
        public void MailListRequest() => SendGame(new Envelope { MailListReq = new MailListRequest() });
        public void MailSend(string to, string subject, string body, long gold, System.Collections.Generic.IEnumerable<(int slot, int count)> items)
        {
            var r = new MailSendRequest { To = to ?? "", Subject = subject ?? "", Body = body ?? "", Gold = gold };
            foreach (var (slot, count) in items) r.Items.Add(new MailAttach { Slot = slot, Count = count });
            SendGame(new Envelope { MailSendReq = r });
        }
        public void MailRead(long id) => SendGame(new Envelope { MailReadReq = new MailReadRequest { Id = id } });
        public void MailTake(long id, int index, bool all) => SendGame(new Envelope { MailTakeReq = new MailTakeRequest { Id = id, Index = index, All = all } });
        public void MailDelete(long id) => SendGame(new Envelope { MailDeleteReq = new MailDeleteRequest { Id = id } });

        public void TradeAccept(bool accept) => SendGame(new Envelope { TradeAccept = new TradeAccept { Accept = accept } });
        public void TradeCancel() => SendGame(new Envelope { TradeCancel = new TradeCancel() });
        /// Parti Ara ilanları (Menü → Parti → Parti Ara).
        public PartyBoard Board { get; private set; }
        public event Action<PartyBoard> OnPartyBoard;
        public void PartyBoardSend(PartyBoardAction action, string note = "", long characterId = 0) =>
            SendGame(new Envelope { PartyBoardReq = new PartyBoardRequest { Action = action, Note = note ?? "", CharacterId = characterId } });

        public void PartyLeave() => SendGame(new Envelope { PartyLeaveReq = new PartyLeaveRequest() });
        public void HireInfoReq() => SendGame(new Envelope { HireInfoReq = new HireInfoRequest() });
        public void HireMember(string kind) => SendGame(new Envelope { HireReq = new HireRequest { Kind = kind ?? "" } });
        /// Kiralık üyeyi beklemeye alır (waiting) ya da çağırır.
        public void HireWait(long id, bool waiting) =>
            SendGame(new Envelope { HireWaitReq = new HireWaitRequest { Id = id, Waiting = waiting } });
        public void PartyKick(long characterId) =>
            SendGame(new Envelope { PartyKickReq = new PartyKickRequest { CharacterId = characterId } });
        public void PartyMakeLeader(long characterId) =>
            SendGame(new Envelope { PartyLeaderReq = new PartyLeaderRequest { CharacterId = characterId } });

        public void ReplyEvent(string eventId, bool accept) =>
            SendGame(new Envelope { EventReply = new EventReply { EventId = eventId, Accept = accept } });

        async Task<Envelope> GameRequest(Envelope env)
        {
            var g = _game;
            if (State != ClientState.InWorld || g == null) throw new NetException(ResultCode.ErrNotAuthenticated);
            return await g.RequestAsync(env);
        }

        public void LockItem(int slot, EquipSlot equip, bool locked) =>
            SendGame(new Envelope { ItemLockReq = new ItemLockRequest { Slot = slot, Equip = equip, Locked = locked } });
        /// Tüccara bu oturumda satılanlar (yeniden eskiye); null: henüz satış yok.
        public SoldList Sold { get; private set; }
        public void ShopBuyback(long id) => SendGame(new Envelope { ShopBuybackReq = new ShopBuybackRequest { Id = id } });

        /// Eşyanın pazardaki tipik ve en ucuz tane fiyatı.
        public async Task<MarketPriceInfo> MarketPriceAsync(string itemId, int plus) =>
            (await GameRequest(new Envelope { MarketPriceReq = new MarketPriceRequest { ItemId = itemId, Plus = plus } })).MarketPriceInfo;

        public async Task<MarketSearchResponse> MarketSearchAsync(MarketSearchRequest req) =>
            (await GameRequest(new Envelope { MarketSearchReq = req })).MarketSearchResp;

        public async Task<MarketListResponse> MarketListAsync(int slot, int count, long price) =>
            (await GameRequest(new Envelope { MarketListReq = new MarketListRequest { Slot = slot, Count = count, Price = price } })).MarketListResp;

        /// count: kaç tane (0 = hepsi).
        public async Task<MarketBuyResponse> MarketBuyAsync(long id, int count = 0) =>
            (await GameRequest(new Envelope { MarketBuyReq = new MarketBuyRequest { ListingId = id, Count = count } })).MarketBuyResp;

        public async Task<MarketCancelResponse> MarketCancelAsync(long id) =>
            (await GameRequest(new Envelope { MarketCancelReq = new MarketCancelRequest { ListingId = id } })).MarketCancelResp;

        /// Pazar meydanındaki tezgâhına tabela as (boş = kaldır).
        public async Task<StallTitleResponse> StallTitleAsync(string title) =>
            (await GameRequest(new Envelope { StallTitleReq = new StallTitleRequest { Title = title ?? "" } })).StallTitleResp;

        /// Çantadaki eşyayı Demirci'de bir artı yükseltir.
        public async Task<UpgradeResponse> UpgradeAsync(int slot, bool useCharm = false) =>
            (await GameRequest(new Envelope { UpgradeReq = new UpgradeRequest { Slot = slot, UseCharm = useCharm } })).UpgradeResp;

        /// Giyilen ve çantadaki bütün aşınmış eşyaları tamir eder (her yerde).
        public async Task<RepairResponse> RepairAsync() =>
            (await GameRequest(new Envelope { RepairReq = new RepairRequest() })).RepairResp;

        /// Şans Çarkı: dilimler ve bugünkü haklar.
        public async Task<WheelState> WheelInfoAsync() =>
            (await GameRequest(new Envelope { WheelInfoReq = new WheelInfoRequest() })).WheelState;

        /// Şans Çarkı'nı çevirir: bedava hak varsa o, yoksa (useGold ise) Gold'la.
        public async Task<WheelSpinResponse> WheelSpinAsync(bool useGold) =>
            (await GameRequest(new Envelope { WheelSpinReq = new WheelSpinRequest { UseGold = useGold } })).WheelSpinResp;

        /// Mağaza: bakiye, ürünler ve para paketleri.
        public async Task<StoreState> StoreInfoAsync() =>
            (await GameRequest(new Envelope { StoreInfoReq = new StoreInfoRequest() })).StoreState;

        /// Mağaza parasıyla ürün alır. price: ekranda görünen fiyat (değiştiyse sunucu satmaz).
        public async Task<StoreBuyResponse> StoreBuyAsync(string productId, long price) =>
            (await GameRequest(new Envelope { StoreBuyReq = new StoreBuyRequest { ProductId = productId, Price = price } })).StoreBuyResp;

        /// Takı birleştirme (Demirci): çanta yuvalarındaki aynı takılar + Accessory Scroll.
        public async Task<MergeResponse> MergeAsync(IEnumerable<int> slots)
        {
            var req = new MergeRequest();
            req.Slots.AddRange(slots);
            return (await GameRequest(new Envelope { MergeReq = req })).MergeResp;
        }

        /// Geçit taşının listesini iste (yanıt OnGateList).
        public void GateList() => SendGame(new Envelope { GateListReq = new GateListRequest() });

        /// Düello Sezonu bilgisi (yanıt OnDuelInfo) ve kayıt (yanıt yine OnDuelInfo, Message dolu).
        public void DuelInfo() => SendGame(new Envelope { DuelInfoReq = new DuelInfoRequest() });
        public void DuelPotion(bool mp) => SendGame(new Envelope { DuelPotionReq = new DuelPotionRequest { Mp = mp } });
        public void DuelRegister() => SendGame(new Envelope { DuelRegisterReq = new DuelRegisterRequest() });
        /// Etkinlik listesi (yanıt OnEventList).
        public void EventList() => SendGame(new Envelope { EventListReq = new EventListRequest() });

        /// Listeden seçilen haritaya git (geçidin yanında).
        public void GateTravel(int mapId) => SendGame(new Envelope { GateTravelReq = new GateTravelRequest { MapId = mapId } });

        /// PvP sıralaması, puanım ve PvP tüccarının malları (yanıt OnPvpRanking).
        public void PvpRanking() => SendGame(new Envelope { PvpRankingReq = new PvpRankingRequest() });

        /// PvP tüccarından al; başarılıysa güncel puan OnPvpRanking ile gelir, olmazsa hata mesajı.
        public void PvpBuy(string itemId, int count) =>
            SendGame(new Envelope { PvpBuyReq = new PvpBuyRequest { ItemId = itemId, Count = count } });

        // ---------------- Ana döngü ----------------

        /// Unity Update() içinden her karede çağır.
        public void Poll()
        {
            if (_disposed) return;
            var g = _game;
            // Ana iş parçacığı durakladıysa (uygulama arka plandaydı, harita kuruluyordu) sessizlik baştan sayılır ve
            // hemen ping atılır: sunucu hâlâ oradaysa yanıtı gelir.
            long an = Environment.TickCount64;
            if (an - _sonPoll > 2000)
            {
                _donus = _sonPoll > 0 && an - _sonPoll > DonusEsigiMs;
                _sessizlikBasi = an;
                _lastPing = DateTime.MinValue;
            }
            _sonPoll = an;
            if (g != null)
            {
                if (AgTaklidi.Acik)
                {
                    while (g.TryDequeue(out var env)) _bekleyen.Enqueue((AgTaklidi.Birak(), env));
                    long simdi = AgTaklidi.SimdiMs;
                    while (_bekleyen.Count > 0 && _bekleyen.Peek().Item1 <= simdi) Dispatch(_bekleyen.Dequeue().Item2);
                }
                else while (g == _game && g.TryDequeue(out var env)) Dispatch(env);

                if (State == ClientState.InWorld)
                {
                    if (g.SonAlinanMs > _sessizlikBasi) _donus = false;
                    if (g.IsClosed || an - Math.Max(g.SonAlinanMs, _sessizlikBasi) > (_donus ? DonusSessizlikMs : SessizlikMs))
                    {
                        StartReconnect();
                    }
                    else if ((DateTime.UtcNow - _lastPing).TotalSeconds >= 5)
                    {
                        _lastPing = DateTime.UtcNow;
                        g.Send(new Envelope { Ping = new Ping { ClientTimeMs = Environment.TickCount64 } });
                    }
                }
            }
        }

        void Dispatch(Envelope env)
        {
            switch (env.PayloadCase)
            {
                case Envelope.PayloadOneofCase.WorldUpdate: Raise(OnWorldUpdate, env.WorldUpdate); break;
                case Envelope.PayloadOneofCase.Correction: Raise(OnCorrection, env.Correction); break;
                case Envelope.PayloadOneofCase.ChatMsg: Raise(OnChat, env.ChatMsg); break;
                case Envelope.PayloadOneofCase.Pong:
                    PingMs = (int)(Environment.TickCount64 - env.Pong.ClientTimeMs);
                    SunucuSaati.Olc(env.Pong.ServerTimeMs, PingMs);
                    break;
                case Envelope.PayloadOneofCase.Error: Raise(OnServerError, env.Error); break;
                case Envelope.PayloadOneofCase.GameData:
                    // Yeni giriş: partideysek sunucu hemen ardından PartyState gönderir.
                    Party = null;
                    Board = null;
                    Raise(OnPartyState, null);
                    Hire = null;
                    Trade = null; // yeni girişte açık takas kalmaz
                    Raise(OnTradeState, null);
                    // Düello ve Kale Savaşı kopukken bitmiş (ya da sunucu yeniden başlamış) olabilir ve bunu ayrıca haber veren
                    // olmaz; sürüyorsa sunucu durumunu yeniden yollar.
                    if (Duel is { Active: true }) Raise(OnDuelState, Duel = new DuelState());
                    if (Castle != null) Raise(OnCastleState, Castle = null);
                    Friends = null;
                    Mail = null;
                    UnreadMail = 0;
                    UnreadTickets = 0;
                    Raise(OnMailNotice, new MailNotice());
                    Data = env.GameData;
                    Clan = null; // klan bilgisi aşağıdaki istekle gelir (başın üstündeki klan adı için)
                    Raise(OnGameData, Data);
                    ClanInfoReq();
                    break;
                case Envelope.PayloadOneofCase.PlayerState:
                    Me = env.PlayerState;
                    if (World?.Character != null) World.Character.Level = Me.Level;
                    Raise(OnPlayerState, Me);
                    break;
                case Envelope.PayloadOneofCase.Inventory:
                    Inventory = env.Inventory;
                    Raise(OnInventory, Inventory);
                    break;
                case Envelope.PayloadOneofCase.SkillUsed: Raise(OnSkillUsed, env.SkillUsed); break;
                case Envelope.PayloadOneofCase.ChestContents: Raise(OnChest, env.ChestContents); break;
                case Envelope.PayloadOneofCase.BankState:
                    Bank = env.BankState;
                    Raise(OnBank, Bank);
                    break;
                case Envelope.PayloadOneofCase.RewardState:
                    Rewards = env.RewardState;
                    Raise(OnRewardState, Rewards);
                    break;
                case Envelope.PayloadOneofCase.BeastBook:
                    Beasts = env.BeastBook;
                    Raise(OnBeastBook, Beasts);
                    break;
                case Envelope.PayloadOneofCase.AchievementList:
                    Achievements = env.AchievementList;
                    Raise(OnAchievements, Achievements);
                    break;
                case Envelope.PayloadOneofCase.AchievementUnlocked: Raise(OnAchievementUnlocked, env.AchievementUnlocked); break;
                case Envelope.PayloadOneofCase.DeathRecap: Raise(OnDeathRecap, env.DeathRecap); break;
                case Envelope.PayloadOneofCase.BoxOpened: Raise(OnBoxOpened, env.BoxOpened); break;
                case Envelope.PayloadOneofCase.MountState:
                    Mounts = env.MountState;
                    Raise(OnMountState, Mounts);
                    break;
                case Envelope.PayloadOneofCase.CompanionPickup: Raise(OnCompanionPickup, env.CompanionPickup); break;
                case Envelope.PayloadOneofCase.EventInvite: Raise(OnEventInvite, env.EventInvite); break;
                case Envelope.PayloadOneofCase.GateListResp: Raise(OnGateList, env.GateListResp); break;
                case Envelope.PayloadOneofCase.DuelInfo: Raise(OnDuelInfo, env.DuelInfo); break;
                case Envelope.PayloadOneofCase.EventList: Raise(OnEventList, env.EventList); break;
                case Envelope.PayloadOneofCase.DuelState:
                    Duel = env.DuelState;
                    Raise(OnDuelState, Duel);
                    break;
                case Envelope.PayloadOneofCase.CastleState:
                    Castle = env.CastleState.Active ? env.CastleState : null;
                    Raise(OnCastleState, Castle);
                    break;
                case Envelope.PayloadOneofCase.TowerState:
                    Tower = env.TowerState.Active ? env.TowerState : null;
                    Raise(OnTowerState, Tower);
                    break;
                case Envelope.PayloadOneofCase.TreasureState:
                    Treasure = env.TreasureState.Active ? env.TreasureState : null;
                    Raise(OnTreasureState, Treasure);
                    break;
                case Envelope.PayloadOneofCase.TreasureResult: Raise(OnTreasureResult, env.TreasureResult); break;
                case Envelope.PayloadOneofCase.TowerInfo: Raise(OnTowerInfo, env.TowerInfo); break;
                case Envelope.PayloadOneofCase.TowerChoice: Raise(OnTowerChoice, env.TowerChoice); break;
                case Envelope.PayloadOneofCase.TowerResult: Raise(OnTowerResult, env.TowerResult); break;
                case Envelope.PayloadOneofCase.WeeklyGoals:
                    Weekly = env.WeeklyGoals;
                    Raise(OnWeekly, Weekly);
                    break;
                case Envelope.PayloadOneofCase.DungeonInfo: Raise(OnDungeonInfo, env.DungeonInfo); break;
                case Envelope.PayloadOneofCase.CastleInfo: Raise(OnCastleInfo, env.CastleInfo); break;
                case Envelope.PayloadOneofCase.CastleResult: Raise(OnCastleResult, env.CastleResult); break;
                case Envelope.PayloadOneofCase.CastleOwner:
                    CastleOwner = env.CastleOwner;
                    Raise(OnCastleOwner, CastleOwner);
                    break;
                case Envelope.PayloadOneofCase.PvpRankingResp: Raise(OnPvpRanking, env.PvpRankingResp); break;
                case Envelope.PayloadOneofCase.EventStatus: Raise(OnEventStatus, env.EventStatus); break;
                case Envelope.PayloadOneofCase.EventNotice: Raise(OnEventNotice, env.EventNotice); break;
                case Envelope.PayloadOneofCase.PartyState:
                    Party = env.PartyState;
                    Raise(OnPartyState, Party);
                    break;
                case Envelope.PayloadOneofCase.HireInfo:
                    Hire = env.HireInfo;
                    Raise(OnHireInfo, Hire);
                    break;
                case Envelope.PayloadOneofCase.PartyBoard:
                    Board = env.PartyBoard;
                    Raise(OnPartyBoard, Board);
                    break;
                case Envelope.PayloadOneofCase.PartyInvite: Raise(OnPartyInvite, env.PartyInvite); break;
                case Envelope.PayloadOneofCase.ClanInfo:
                    Clan = env.ClanInfo;
                    Raise(OnClanInfo, env.ClanInfo);
                    break;
                case Envelope.PayloadOneofCase.ClanInvite: Raise(OnClanInvite, env.ClanInvite); break;
                case Envelope.PayloadOneofCase.TradeInvite: Raise(OnTradeInvite, env.TradeInvite); break;
                case Envelope.PayloadOneofCase.TradeState:
                    Trade = env.TradeState;
                    Raise(OnTradeState, Trade);
                    break;
                case Envelope.PayloadOneofCase.FriendList:
                    Friends = env.FriendList;
                    Raise(OnFriendList, Friends);
                    break;
                case Envelope.PayloadOneofCase.FriendInvite: Raise(OnFriendInvite, env.FriendInvite); break;
                case Envelope.PayloadOneofCase.MailList:
                    Mail = env.MailList;
                    UnreadMail = Mail.Unread;
                    Raise(OnMailList, Mail);
                    break;
                case Envelope.PayloadOneofCase.MailNotice:
                    UnreadMail = env.MailNotice.Unread;
                    Raise(OnMailNotice, env.MailNotice);
                    break;
                case Envelope.PayloadOneofCase.SoldList: Sold = env.SoldList; Raise(OnSoldList, env.SoldList); break;
                case Envelope.PayloadOneofCase.TicketState:
                    // Olmayan talep cevabı sayıyı bilmez; öbürlerinde sayı her zaman günceldir.
                    if (env.TicketState.List || env.TicketState.Open != null || env.TicketState.Unread > 0) UnreadTickets = env.TicketState.Unread;
                    Raise(OnTicketState, env.TicketState);
                    break;
                case Envelope.PayloadOneofCase.ReportResult: Raise(OnReportResult, env.ReportResult); break;
                case Envelope.PayloadOneofCase.MailSendResult: Raise(OnMailSendResult, env.MailSendResult); break;
                case Envelope.PayloadOneofCase.Kick:
                    if (env.Kick.Message == SunucuKapaniyor && !string.IsNullOrEmpty(_resumeToken))
                    {
                        StartReconnect(true); // güncelleme: açılınca kendiliğinden dön
                        break;
                    }
                    // Atıldıysak yeniden bağlanmaya çalışma.
                    _resumeToken = null;
                    CloseGame();
                    SetState(ClientState.Disconnected);
                    Raise(OnKicked, env.Kick.Message);
                    if (env.Kick.Reason == ResultCode.ErrVersionMismatch) Raise(OnVersionOld);
                    break;
            }
        }

        // ---------------- Yeniden bağlanma ----------------

        /// Deneme: oyun bağlantısını habersiz keser (telefonun ağı gitmiş gibi).
        public void DevKopar() => _game?.Dispose();

        /// Telefon uykudan döndüğünde de çağrılabilir (OnApplicationPause(false)).
        public void CheckConnection()
        {
            if (State == ClientState.InWorld && (_game == null || _game.IsClosed)) StartReconnect();
        }

        async void StartReconnect(bool sunucuKapandi = false)
        {
            if (_reconnecting || string.IsNullOrEmpty(_resumeToken)) return;
            _reconnecting = true;
            string jeton = _resumeToken;
            SetState(ClientState.Reconnecting);
            CloseGame();
            try
            {
                // Sunucu kapanırken jeton da silinir: doğrudan yeniden girilir.
                bool dondu = !sunucuKapandi && await JetonlaDon(jeton);
                if (!dondu && !Birakildi(jeton)) dondu = await YenidenGir(jeton);
                if (dondu || Birakildi(jeton)) return;
                _resumeToken = null;
                SetState(ClientState.Disconnected);
                Raise(OnSessionLost);
            }
            finally
            {
                _reconnecting = false;
            }
        }

        /// Beklerken oyuncu çıkış yaptı (Logout jetonu siler) ya da istemci kapandı: eski oturuma dönülmez.
        bool Birakildi(string jeton) => _disposed || _resumeToken != jeton;

        /// Devam jetonuyla dönmeyi dener; karakter dünyada beklediği sürece (ResumeGrace) uğraşır.
        async Task<bool> JetonlaDon(string jeton)
        {
            int graceSec = World != null && World.ResumeGraceSeconds > 0 ? World.ResumeGraceSeconds : 30;
            var deadline = DateTime.UtcNow.AddSeconds(graceSec);
            int delayMs = 500;
            while (!Birakildi(jeton) && DateTime.UtcNow < deadline)
            {
                NetConnection conn = null;
                try
                {
                    conn = await NetConnection.ConnectAsync(_gameHost, _gamePort, 4000);
                    var r = await conn.RequestAsync(new Envelope
                    {
                        ResumeReq = new ResumeRequest { ResumeToken = jeton }
                    }, 5000);
                    if (Birakildi(jeton)) return false;
                    var rr = r.ResumeResp;
                    if (rr == null || rr.Result == ResultCode.ErrInvalidToken)
                        return false; // sunucu bizi çoktan çıkarmış (bağlantı finally'de kapanır)
                    if (rr.Result != ResultCode.Ok) throw new NetException(rr.Result);
                    _game = conn;
                    conn = null; // artık _game'in; aşağıdaki finally kapatmasın
                    _resumeToken = rr.ResumeToken;
                    if (World != null)
                    {
                        World.EntityId = rr.EntityId;
                        World.Position = rr.Position;
                        World.Yaw = rr.Yaw;
                    }
                    YeniOturum = false;
                    SetState(ClientState.InWorld);
                    // Sunucu görüş listemizi sıfırladı: bir sonraki WorldUpdate herkesi yeniden spawn eder.
                    Raise(OnCorrection, new PositionCorrection { Position = rr.Position, Yaw = rr.Yaw });
                    return true;
                }
                catch (Exception)
                {
                    // Zaman aşımı ya da hata: açılmış ama kullanılmayan bağlantıyı hemen kapat
                    // (yoksa her deneme bir soket ve bir okuma iş parçacığı bırakırdı).
                    conn?.Dispose();
                    conn = null;
                    await Task.Delay(delayMs);
                    delayMs = Math.Min(delayMs * 2, 4000);
                }
                finally
                {
                    conn?.Dispose();
                }
            }
            return false;
        }

        /// Oturum sunucuda kalmadı (sunucu güncellendi ya da uygulama uzun süre arkadaydı): aynı bilgilerle giriş yapıp
        /// aynı karakterle dünyaya döner. Sunucu kapalıyken açılmasını bekler.
        async Task<bool> YenidenGir(string jeton)
        {
            if (_giris == null || _karakter == 0) return false;
            var deadline = DateTime.UtcNow.AddSeconds(YenidenGirisSn);
            int delayMs = 1000;
            while (!Birakildi(jeton) && DateTime.UtcNow < deadline)
            {
                try
                {
                    var (conn, w) = await DunyayaBaglan(_karakter);
                    if (Birakildi(jeton))
                    {
                        conn.Dispose();
                        return false;
                    }
                    DunyayaGir(conn, w, _karakter);
                    return true;
                }
                catch (NetException e) when (e.Code is ResultCode.ErrInvalidCredentials or ResultCode.ErrAccountBanned
                    or ResultCode.ErrVersionMismatch or ResultCode.ErrCharacterNotFound)
                {
                    return false; // beklemek düzeltmez
                }
                catch (Exception)
                {
                    await Task.Delay(delayMs);
                    delayMs = Math.Min(delayMs * 2, 5000);
                }
            }
            return false;
        }

        // ---------------- Yardımcılar ----------------

        void Check(ResultCode? code)
        {
            if (code == ResultCode.ErrVersionMismatch) Raise(OnVersionOld);
            if (code == null) throw new NetException(ResultCode.ErrInternal);
            if (code.Value != ResultCode.Ok) throw new NetException(code.Value);
        }

        /// Bir olay dinleyicisi hata verince çağrılır (NetworkManager Godot konsoluna yazar).
        /// Hata yutulur: aynı olayın diğer dinleyicileri ve sıradaki paketler yine işlenir.
        public Action<Exception> ListenerError;

        // Olayları dinleyici dinleyici çağırır: biri hata verirse diğerleri mesajı yine alır
        // (düz Invoke ilk hatada durur ve istemcinin bir kısmı sunucuyla ayrışırdı).
        void Raise<T>(Action<T> ev, T arg)
        {
            if (ev == null) return;
            foreach (var d in ev.GetInvocationList())
            {
                try { ((Action<T>)d)(arg); }
                catch (Exception e) { ReportListenerError(e); }
            }
        }

        void Raise(Action ev)
        {
            if (ev == null) return;
            foreach (var d in ev.GetInvocationList())
            {
                try { ((Action)d)(); }
                catch (Exception e) { ReportListenerError(e); }
            }
        }

        void ReportListenerError(Exception e)
        {
            try { ListenerError?.Invoke(e); }
            catch { /* raporlayıcı da hata verirse yoksay */ }
        }

        void SetState(ClientState s)
        {
            if (State == s) return;
            State = s;
            Raise(OnStateChanged, s);
        }

        void CloseGame()
        {
            _game?.Dispose();
            _game = null;
        }

        public void Logout()
        {
            _resumeToken = null;
            _giris = null;
            _karakter = 0;
            CloseGame();
            _login?.Dispose();
            _login = null;
            SetState(ClientState.Disconnected);
        }

        public void Dispose()
        {
            _disposed = true;
            Logout();
        }
    }

    /// Yalnız ölçüm için (DevAutomation --ag-gecikme / --ag-oynama / --ag-kayip): oyun sunucusundan gelen paketleri
    /// mobil ağ gibi geciktirir. Bağlantı TCP olduğu için kayıp, paketin yeniden gönderilene kadar (RTO, 200-400 ms)
    /// beklemesi ve arkasındakileri de bekletmesi demektir; sıra hiç bozulmaz.
    public static class AgTaklidi
    {
        public static int GecikmeMs;     // sabit tek yön gecikme
        public static int OynamaMs;      // her pakete 0..OynamaMs arası ek gecikme
        public static float KayipYuzde;  // paketin "kaybolup" yeniden gönderilme olasılığı (%)
        public static bool Acik => GecikmeMs > 0 || OynamaMs > 0 || KayipYuzde > 0;

        static readonly System.Diagnostics.Stopwatch Saat = System.Diagnostics.Stopwatch.StartNew();
        static readonly Random Zar = new Random(12345);   // aynı tohum: önce/sonra aynı ağ koşulları
        static long _son;

        public static long SimdiMs => Saat.ElapsedMilliseconds;

        /// Az önce gelen bir paketin uygulamaya verileceği an (ms).
        public static long Birak()
        {
            long t = SimdiMs + GecikmeMs + (OynamaMs > 0 ? Zar.Next(OynamaMs + 1) : 0);
            if (KayipYuzde > 0 && Zar.NextDouble() * 100 < KayipYuzde) t += 200 + Zar.Next(201);
            if (t < _son) t = _son;   // TCP: önceki paket gelmeden sonraki verilmez
            _son = t;
            return t;
        }
    }
}
