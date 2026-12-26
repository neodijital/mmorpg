package game

import (
	"context"
	"fmt"
	"log/slog"
	"maps"
	"math"
	"math/rand/v2"
	"runtime/debug"
	"strings"
	"sync/atomic"
	"time"
	"unicode"
	"unicode/utf8"

	"mmo/internal/gamedata"
	"mmo/internal/netx"
	"mmo/internal/pb"
	"mmo/internal/session"
	"mmo/internal/store"
	"mmo/internal/suzgec"
)

const (
	KindPlayer = 1

	viewRadiusCells = 1 // kendi karesi + çevresindeki 8 kare
	maxChatRunes    = 200
)

// Entity, haritadaki her şeyin (oyuncu, NPC, canavar) ortak kısmıdır.
type Entity struct {
	ID         uint32
	Kind       int32
	Name       string
	Class      pb.CharacterClass
	Faction    pb.Faction
	Level      int32
	X, Z       float32
	Yaw        float32
	Moving     bool
	HP         int32
	MaxHP      int32
	Dead       bool
	TypeID     string             // canavar/NPC türü
	Owner      uint32             // sandığın sahibi (oyuncu varlık numarası)
	Title      string             // pazar tezgâhının tabelası
	Weapon     string             // oyuncunun kuşandığı silahın kodu (başkaları elinde görsün diye)
	WeaponPlus int32              // o silahın artısı (istemci ışıltıyı buna göre çizer)
	Gear       []*pb.EquippedItem // oyuncunun silah dışındaki takılı eşyaları (başkaları karakterin üstünde görsün diye)
	Mount      string             // oyuncunun bindiği binek (boşsa yaya)
	Companion  string             // oyuncunun yanındaki yardımcı (peri; boşsa yok)
	Effects    []string           // üstündeki etkiler (effects.go): sersem, gorunmez... istemci gösterir
	EffectEnds []time.Time        // Effects ile aynı sırada bitiş zamanları (istemciye kalan ms olarak gider)
	// EffectPaused: Effects ile aynı sırada Büyü Bozma'nın bitişi (etkisiz değilse sıfır; hiçbiri değilse nil).
	EffectPaused []time.Time
	Wares        []*pb.StallWare // pazar tezgâhının vitrini: satılan ilk 4 mal (stalls.go)
	Clan         string          // oyuncunun klanının adı (clan.go; klansızsa boş)
	Pose         string          // oyuncunun süren hareketi (hareket.go: dans, oturma; yoksa boş)
	Team         int32           // Kale Savaşı'ndaki klanı (castle_war.go; savaş dışında 0)

	lookDirty bool // görünüşü (silahı) değişti: görenlere spawns ile yeniden gönderilir
	dirty     bool // bu tick'te hareket etti mi
	hpDirty   bool // bu tick'te canı değişti mi
	cell      int
	cellPos   int
	cellGrid  *Grid // eklendiği AOI katmanı (aoi.go)
	inst      int32 // örnek (instance) numarası: 0 ana dünya; Jungle odaları kendi numarasıyla (jungle.go)
}

func (e *Entity) info() *pb.EntityInfo {
	return &pb.EntityInfo{
		EntityId: e.ID, Kind: e.Kind, Name: e.Name, Class: e.Class, Faction: e.Faction,
		Level: e.Level, Position: &pb.Vec2{X: e.X, Z: e.Z}, Yaw: e.Yaw, Moving: e.Moving,
		Hp: e.HP, MaxHp: e.MaxHP, TypeId: e.TypeID, Dead: e.Dead, OwnerId: e.Owner, Title: e.Title,
		Weapon: e.Weapon, WeaponPlus: e.WeaponPlus, Gear: e.Gear,
		Mount:          e.Mount,
		Companion:      e.Companion,
		Effects:        e.Effects,
		EffectMs:       msLeft(e.EffectEnds),
		EffectPausedMs: msLeft(e.EffectPaused),
		StallWares:     e.Wares,
		Clan:           e.Clan,
		Team:           e.Team,
		Pose:           e.Pose,
	}
}

// Player, dünyadaki bir oyuncu. Tüm alanlarına sadece dünya döngüsü dokunur.
type Player struct {
	Entity
	castle      *castleSide // Kale Savaşı'ndaki klanı (castle_war.go; savaşta değilse nil)
	castleFx    []castleFx  // savaşa girerken üstünde olan buff'lar: çıkınca geri gelir
	char        *store.Character
	conn        *netx.Conn // nil ise bağlantı kopmuş, geri dönmesi bekleniyor
	resumeToken string
	linkdeadAt  time.Time
	hazine      *hazineIs // hazine haritasının o anki işi (hazine.go)
	link        linkState // bağlantının sessizliği (kopma.go)

	known    map[uint32]uint32 // gördüğü varlık → son görüldüğü tick
	lastMove time.Time
	// moveSpare: ağ takılması için biriken yürüme payı (metre, bkz. moveAllowed).
	moveSpare float32
	lastChat  time.Time
	// Sohbet ve ceza (report.go)
	lastPublic   string // herkese açık kanala yazdığı son satır (tekrar sınırı)
	lastPublicAt time.Time
	standing     store.Standing // hesabın süren cezası
	// Tüccara bu oturumda satılanlar, eskiden yeniye (lock.go)
	sold   []soldItem
	soldID int64
	istek  istekSayaci // ağır ve başkasını rahatsız eden isteklerin sınırı (istek.go)
	// clientVer: istemcinin protokol sürümü; geçitler 2 ve üstünü ister (eski istemci başka haritada yürüyemez).
	clientVer    int32
	appCode      int32     // uygulamanın sürüm kodu (surum.go)
	guncelleAt   time.Time // yeni sürüm çıktı: bu anda oyundan çıkarılır
	lastRecall   time.Time
	lastGateWarn time.Time
	lastSave     time.Time
	playMark     time.Time // oyun süresinin en son char.PlaySeconds'a eklendiği an (oyuna girişte başlar)
	// performans özeti (perf.go)
	lastPerf      time.Time
	perfDev       *perfDevice
	perfCrashSent bool

	// Arkadaş, engel ve posta (social.go, mail.go)
	friends  map[int64]*friendInfo // arkadaşın karakter numarası → son bilinen hâli
	blocks   map[int64]string      // engellenen karakter → adı
	mailBusy bool                  // gönderilen postanın alıcısı aranıyor
	mailOpen bool                  // posta kutusunu açtı (değişince liste yeniden gönderilir)

	// Dövüş ve eşya
	dv          derived
	alloc       gamedata.Stats // dağıtılmış serbest puanlar
	exp         int64          // bu seviyedeki XP
	gold        int64
	MP          int32
	inv         *Inventory
	target      uint32
	nextAttack  time.Time
	lastCombat  time.Time
	okBekle     okBekle   // yürürken basılan ok, durunca atılır (combo.go)
	lastStep    time.Time // son yer değiştirdiği an (yay.durma_suresi: Okçu koşarken ok atamaz)
	combatSince time.Time // bu dövüşün başladığı an (dövüş dışındayken sıfır; PvP iyileştirme azalması)
	nextRegen   time.Time
	cooldowns   map[string]time.Time
	gcdUntil    time.Time
	potionUntil time.Time
	// Telafi (genel.yaml → dovus.telafi_suresi): ana skill dışında kullanılan skill'lerin kilit yüzünden ana skill'e
	// basılamayan süresi (saniye); telafiUntil'e kadar ilk hasar vuruşuna o kadar ana vuruş olarak eklenir.
	combo       comboDurum // animasyonu adımla kesme (combo.go)
	telafi      float64
	telafiUntil time.Time
	mpFrac      float64 // yüzdeyle MP harcayan skill'lerin (mp_yuzde) henüz düşülmemiş MP küsuratı

	openChest     uint32         // açık sandık penceresi
	pendingNotes  []string       // girişte gösterilecek sistem mesajları (teslimatlar)
	statInfo      []*pb.StatInfo // stat önizlemesi (stats.go); düello maçında nil
	needInit      bool           // GameData + durum bir sonraki tick'te gönderilecek
	ready         bool           // giriş yanıtı gitti; artık paket gönderilebilir
	stateDirty    bool
	invDirty      bool
	pendingCombat []*pb.CombatEvent
	pendingAreas  []*pb.AreaCast
	pendingArrows []*pb.ArrowShot
	pendingCasts  []*pb.SkillCast
	pendingEmotes []*pb.EmoteEvent
	// yerde beliren saldırı alanları ve iptalleri (uyari.go)
	pendingWarnings []*pb.GroundWarning
	pendingCancels  []uint32
	lastEmote       time.Time     // son hareketi (hareket.go)
	emoteCounted    time.Time     // hareketin başarıma son sayıldığı an
	alinan          []alinanHasar // son saniyelerde aldığı vuruşlar (olum_ozeti.go)

	progress     *Progress // giriş ödülü ve günlük görevler
	event        *eventRun // katıldığı saatli etkinlik (yoksa nil)
	rewardsDirty bool

	// Binek (mount.go)
	nextMount  time.Time // bir sonraki bin/in en erken
	fastUntil  time.Time // indikten sonra hız denetimi bu ana kadar fastMul katında kalır
	fastMul    float32
	mountDirty bool

	nextCompanion time.Time // yardımcıyı çağır/gönder en erken (companion.go)

	fx     effects   // süreli etkiler (effects.go)
	diedAt time.Time // son ölüm anı (Diriltme için)

	// PvP (pvp.go)
	pvpKiller    *Player               // şu an vuran oyuncu (damagePlayer'ın içinde; ölümü PvP sayar)
	loadingUntil time.Time             // istemci haritayı yüklüyor: hasar almaz, hedef olmaz (loading.go)
	pvpSafeUntil time.Time             // PvP haritasında dirilince öbür ırktan hasar almaz
	pvpKills     map[int64][]time.Time // öldürdüğü karakter → puan aldığı anlar (aynı hedef sınırı)
	pvpFight     pvpFight              // son PvP dövüşünde yediği hasar (ölüm logu, pvp.go)

	gm      bool            // oyun yöneticisi (gm.go)
	olmez   bool            // GM denemesi (/olmez): canı bitince dolar
	gmQuery string          // son /ver araması
	gmGiven map[string]bool // o aramayla verilmiş eşyalar (aynı komut sıradakileri getirir)

	// Düello Sezonu (duel.go): açık maçı ve maçtan önceki hâli (maç bitince geri yüklenir).
	duel      *duelLive
	duelSaved *duelSaved
	duelLevel int32    // maçtaki seviye (duello.yaml → degerler.seviye)
	duelPots  [2]int32 // maçta kalan can ve mana iksiri (duello.yaml → iksir)

	hire     *hire  // kiralık parti botu ise kiralama kaydı (kiralik.go); gerçek oyuncuda nil
	hireCity bool   // surların içinde: kiralık botları yanında değil (kiralik.go → hireInCity)
	hireSent string // gönderilen son kiralık parti durumunun özeti (boş: gönderilmedi)

	bot *testBot // PvP test botu ise yapay zekâsı (testbots.go); gerçek oyuncuda nil
}

// ---- Dünya döngüsüne gelen olaylar ----

type joinResult struct {
	player *Player
	resp   *pb.Envelope
}

type evJoin struct {
	conn   *netx.Conn
	ticket session.WorldTicket
	char   *store.Character
	// Çevrimdışıyken gelen Gold/eşya (pazar satışları vb.)
	deliveries []store.Delivery
	bank       []byte // hesabın ortak bankası (JSON; nil ise hiç kullanılmamış)
	friends    []store.FriendRow
	blocks     []store.BlockRow
	standing   store.Standing
	appCode    int32 // uygulamanın sürüm kodu (surum.go)
	clientVer  int32 // istemcinin protokol sürümü (Settings.ClientVersion)
	reply      chan joinResult
}

type evResume struct {
	conn  *netx.Conn
	token string
	reply chan joinResult
}

type evPacket struct {
	player *Player
	conn   *netx.Conn
	env    *pb.Envelope
}

// evReady: giriş yanıtı istemciye gönderildi; artık oyun verisi ve durum gönderilebilir
// (yanıttan önce gitmesinler diye).
type evReady struct {
	player *Player
	conn   *netx.Conn
}

type evDisconnect struct {
	player *Player
	conn   *netx.Conn
}

type WorldConfig struct {
	MapID        int32
	MinX, MinZ   float32
	MaxX, MaxZ   float32
	CellSize     float32
	TickRate     int
	MoveSpeed    float32
	MaxPlayers   int
	ResumeGrace  time.Duration
	SaveInterval time.Duration
	ChatCooldown time.Duration
	Data         *gamedata.Data
}

// World, bir haritanın tüm durumudur. Tek bir goroutine'de çalışır (kilit gerekmez):
// ağdan gelen her şey olay kanalı üzerinden bu döngüye gelir.
type World struct {
	cfg    WorldConfig
	grid   *Grid
	log    *slog.Logger
	saver  *Saver
	perf   *PerfWriter // performans özetleri (perf.go); nil olabilir
	events chan any
	// sonUygulama: telefonlara sunulan en yeni APK'nın kodu, 0 = yok (surum.go).
	sonUygulama atomic.Int32

	players   map[uint32]*Player
	byAccount map[int64]*Player
	byName    map[string]*Player // küçük harf isim
	byResume  map[string]*Player
	// recentLeft: az önce çıkan karakterlerin (recentLeftKeep) son hâli; badTicks: art arda çöken tick sayısı.
	recentLeft map[int64]leftChar
	// delivered: sunucu açıldığından beri verilen teslimatlar. Hızlı çıkıp giren oyuncuya, silinmesi daha
	// yazılmamış teslimat ikinci kez verilmez.
	delivered map[int64]bool
	// storeBusy: mağaza isteği veritabanında bekleyen hesaplar (magaza.go).
	storeBusy map[int64]bool
	storeDB   StoreDB
	storePay  StorePay // nil: gerçek para satışı yok
	badTicks  int
	delayed   []delayedFn // efekt bitince çalışacak işler (kutu/yükseltme duyuruları)
	nextID    uint32
	tick      uint32

	data        *gamedata.Data
	monsters    map[uint32]*Monster
	zones       []*healZone // Kutsal Alan gibi süreli alanlar (skills.go)
	npcs        map[uint32]*Entity
	shops       []*gamedata.Dukkan // şehirdeki Tüccar ve bölge tüccarları
	chests      map[uint32]*Chest
	bosses      []*bossState
	timedEvents []*eventRun
	zindanlar   []*zindanRun      // açık zindanlar (zindan.go)
	hazineAcik  map[string][]bool // haritanın girişinden yürünerek varılan kareler (hazine.go)
	kuleler     []*kuleRun        // süren kule çıkışları (kule.go)
	kuleHafta   kuleHaftasi
	uyarilar    []*uyari // yerde bekleyen saldırı alanları (uyari.go)
	nextUyari   uint32
	junglePrio  map[int64]bool // karakter → geçen Jungle'da eşleşme bulamadı, bir sonrakinde öncelikli (jungle.go)
	nextInst    int32          // son açılan örnek (instance) numarası
	gates       []gate
	byChar      map[int64]*Player
	banks       map[int64]*Inventory // hesabın ortak bankası (bkz. bank.go)

	parties      map[int64]*Party      // parti numarası → parti (bkz. party.go)
	partyByChar  map[int64]*Party      // karakter → partisi
	partyInvites map[int64]partyInvite // davet edilen karakter → bekleyen davet
	board        map[int64]*boardEntry // Parti Ara ilanları: karakter → ilan (party_board.go)
	nextPartyID  int64

	clans       map[int64]*Clan      // klan numarası → klan (bkz. clan.go)
	clanByChar  map[int64]*Clan      // karakter → klanı
	clanInvites map[int64]clanInvite // davet edilen karakter → bekleyen klan daveti
	nextClanID  int64

	trades       map[int64]*Trade      // karakter → içinde olduğu takas (bkz. trade.go)
	tradeInvites map[int64]tradeInvite // istek gelen karakter → bekleyen takas isteği

	friendInvites map[int64]map[int64]time.Time // istek gelen karakter → gönderen karakter → bitiş (social.go)
	mail          map[int64][]*store.Mail       // alıcı karakter → posta kutusu (mail.go)
	nextMailID    int64
	charLookup    func(ctx context.Context, name string, asker int64) (*store.CharBrief, error)
	mod           ModStore                 // şikâyet ve ceza kayıtları (report.go); testte nil olabilir
	chatLog       map[int64][]chatLine     // karakter → son sohbet satırları (şikâyet kanıtı)
	reportLog     map[int64][]time.Time    // hesap → son bir saatteki bildirimleri
	reported      map[reportKey]time.Time  // aynı şikâyetin tekrarı
	sales         map[itemKey][]salePrice  // pazardaki son satışların tane fiyatı (prices.go)
	standings     map[int64]store.Standing // bu oturumda verilen cezalar (veritabanından yeni)
	panelDone     map[int64]bool           // yapılmış, silinmesi yazma sırasında bekleyen panel işleri (panel.go)
	lookupSync    bool                     // test: charLookup'ı arka plana atmadan hemen çağır

	market        map[int64]*store.Listing
	nextListingID int64
	stalls        map[int64]*Stall     // satıcı karakter → meydandaki tezgâhı
	sellerInfo    map[int64]SellerInfo // satıcıların sınıf/seviye/tabelası
	tellal        *Entity
	tellalTurn    int
	nextTellal    time.Time
	stallsLoaded  bool // LoadStalls bitti (sonraki tezgâhlar kurulunca tabelası hemen duyurulur)
	rng           *rand.Rand
	lastDay       string

	pvpRank     map[int64]*pvpRankEntry // bu haftanın PvP puanları (pvp.go)
	pvpRankWeek string
	pvpAwards   pvpAwards   // haftanın ilk 10'una verilen unvanlar (pvp_awards.go)
	castle      castleState // kalenin sahibi, kayıtlar ve kasa (castle.go)
	raceBonus   raceBonus   // Sınır Savaşı'nı kazanan ırkın XP bonusu (border.go)

	testBots   []*Player // GM'in /bot ile çağırdığı PvP test botları (testbots.go)
	hiredBots  int       // dünyadaki kiralık botlar (oyuncu kapasitesinden sayılmaz)
	botsPaused bool      // /bot dur
	botBuffs   *bool     // /bot buffli | buffsuz (nil: genel.yaml gm.test_botlari.buff)

	duel duelRuntime // Düello Sezonu (duel.go)

	stats *Stats
}

func NewWorld(cfg WorldConfig, saver *Saver, stats *Stats, log *slog.Logger) *World {
	// Dünya bütün haritaları kapsamalı (haritalar.yaml).
	if cfg.Data != nil {
		mx, mz := cfg.Data.WorldMax()
		cfg.MaxX, cfg.MaxZ = max(cfg.MaxX, mx), max(cfg.MaxZ, mz)
	}
	return &World{
		cfg:           cfg,
		grid:          NewGrid(cfg.MinX, cfg.MinZ, cfg.MaxX, cfg.MaxZ, cfg.CellSize),
		log:           log,
		saver:         saver,
		events:        make(chan any, 16384),
		players:       make(map[uint32]*Player),
		byAccount:     make(map[int64]*Player),
		byName:        make(map[string]*Player),
		byResume:      make(map[string]*Player),
		recentLeft:    make(map[int64]leftChar),
		delivered:     make(map[int64]bool),
		storeBusy:     make(map[int64]bool),
		stats:         stats,
		data:          cfg.Data,
		monsters:      make(map[uint32]*Monster),
		npcs:          make(map[uint32]*Entity),
		chests:        make(map[uint32]*Chest),
		byChar:        make(map[int64]*Player),
		banks:         make(map[int64]*Inventory),
		parties:       make(map[int64]*Party),
		partyByChar:   make(map[int64]*Party),
		partyInvites:  make(map[int64]partyInvite),
		board:         make(map[int64]*boardEntry),
		clans:         make(map[int64]*Clan),
		clanByChar:    make(map[int64]*Clan),
		clanInvites:   make(map[int64]clanInvite),
		trades:        make(map[int64]*Trade),
		tradeInvites:  make(map[int64]tradeInvite),
		friendInvites: make(map[int64]map[int64]time.Time),
		chatLog:       make(map[int64][]chatLine),
		reportLog:     make(map[int64][]time.Time),
		reported:      make(map[reportKey]time.Time),
		standings:     make(map[int64]store.Standing),
		sales:         make(map[itemKey][]salePrice),
		mail:          make(map[int64][]*store.Mail),
		market:        make(map[int64]*store.Listing),
		stalls:        make(map[int64]*Stall),
		sellerInfo:    make(map[int64]SellerInfo),
		pvpRank:       make(map[int64]*pvpRankEntry),
		rng:           rand.New(rand.NewPCG(uint64(time.Now().UnixNano()), 7)),
	}
}

type cityNPC struct {
	typ string
	npc gamedata.NPC
}

// cityNPCs, genel.yaml'da adı yazılı şehir NPC'leri (Populate yerleştirir, GameData haritaya yollar).
func cityNPCs(d *gamedata.Data) []cityNPC {
	s := d.Genel.Sehir
	var out []cityNPC
	for _, n := range []cityNPC{{"tuccar", s.Tuccar}, {"hazinedar", s.Hazinedar}, {"demirci", s.Demirci}, {"kahya", s.Kahya},
		{"tellal", s.Tellal}, {"bankaci", s.Bankaci}, {"pvp_tuccar", s.PvPTuccar}} {
		if n.npc.Ad != "" {
			out = append(out, n)
		}
	}
	return out
}

// Populate, NPC'leri ve canavarları haritaya yerleştirir (Run'dan önce bir kez).
func (w *World) Populate() {
	for _, n := range cityNPCs(w.data) {
		w.nextID++
		e := &Entity{ID: w.nextID, Kind: KindNPC, Name: n.npc.Ad, TypeID: n.typ, X: n.npc.X, Z: n.npc.Z, Yaw: n.npc.Yon,
			HP: 1, MaxHP: 1, Level: 1, cell: -1}
		w.npcs[e.ID] = e
		w.grid.Add(e)
		if n.typ == "tellal" {
			w.tellal = e
		}
	}
	w.placeShops()
	w.placeGates()
	w.spawnMonsters()
	w.setupBosses(time.Now())
	w.setupEvents(time.Now())
}

// leftChar: oyundan yeni çıkan karakterin son hâli (join, veritabanındaki satır yerine bunu kullanır).
type leftChar struct {
	char *store.Character
	at   time.Time
}

// recentLeftKeep: son hâl bu kadar tutulur. Veritabanı kesintisinde kayıt saverOutage kadar gecikebilir.
const recentLeftKeep = saverOutage + time.Minute

// Post, dünya döngüsüne bir olay gönderir (her goroutine'den çağrılabilir).
func (w *World) Post(ev any) { w.events <- ev }

// Run, ctx iptal edilene kadar dünyayı çalıştırır; çıkarken herkesi kaydeder.
func (w *World) Run(ctx context.Context) {
	period := time.Second / time.Duration(w.cfg.TickRate)
	ticker := time.NewTicker(period)
	defer ticker.Stop()
	for {
		select {
		case <-ctx.Done():
			w.shutdown()
			return
		case ev := <-w.events:
			w.safely("olay", func() { w.handle(ev) }, ev)
		case <-ticker.C:
			start := time.Now()
			if w.safely("tick", w.doTick, nil) {
				w.badTicks = 0
			} else if w.badTicks++; w.badTicks >= maxBadTicks {
				// Dünya kendine gelemiyor: herkesi kaydedip kapan, servis yeniden başlatsın.
				w.log.Error("dünya döngüsü art arda çöktü, sunucu kapanıyor", "tick", w.badTicks)
				w.shutdown()
				return
			}
			took := time.Since(start)
			w.stats.TickMicros.Set(took.Microseconds())
			if took > period {
				w.log.Warn("tick gecikti", "sure", took, "oyuncu", len(w.players))
			}
		}
	}
}

// maxBadTicks: art arda bu kadar tick çökerse (10 saniye) dünya kapanır.
const maxBadTicks = 100

// safely, fn'i çalıştırır; panik olursa yığınıyla loglar ve false döner. Tek bir oyuncunun paketi ya da tek bir
// canavar yüzünden sunucu herkes için kapanmasın, son kayıttan sonraki ilerleme kaybolmasın.
func (w *World) safely(what string, fn func(), ev any) (ok bool) {
	defer func() {
		r := recover()
		if r == nil {
			return
		}
		ok = false
		w.log.Error("dünya döngüsünde panik", "yer", what, "olay", fmt.Sprintf("%T", ev), "hata", r, "yigin", string(debug.Stack()))
		var reply chan joinResult // giriş bekleyen bağlantı sonsuza kadar beklemesin
		switch e := ev.(type) {
		case evJoin:
			reply = e.reply
		case evResume:
			reply = e.reply
		case evPacket:
			w.log.Error("panik yapan paket", "oyuncu", e.player.Name, "paket", fmt.Sprintf("%T", e.env.Payload))
		}
		if reply != nil {
			select {
			case reply <- joinResult{resp: enterResp(pb.ResultCode_ERR_INTERNAL)}:
			default:
			}
		}
	}()
	fn()
	return true
}

func (w *World) handle(ev any) {
	switch e := ev.(type) {
	case evJoin:
		e.reply <- w.join(e)
	case evResume:
		e.reply <- w.resume(e)
	case evPacket:
		if e.player.conn != e.conn { // eski bağlantıdan kalan paket
			return
		}
		w.handlePacket(e.player, e.env)
	case evCall:
		e.fn()
	case evReady:
		if e.player.conn == e.conn {
			e.player.needInit = true
			e.player.ready = true
		}
	case evDisconnect:
		p := e.player
		if p.conn == e.conn && p.conn != nil {
			p.conn = nil
			p.linkdeadAt = time.Now()
			p.Moving = false
			p.dirty = true
			if tr := w.tradeOf(p); tr != nil {
				w.closeTrade(tr, p.Name+" adlı oyuncunun bağlantısı koptu; takas iptal edildi.", false)
			}
			w.friendsRefresh(p)
		}
	}
}

func enterResp(r pb.ResultCode) *pb.Envelope {
	return &pb.Envelope{Payload: &pb.Envelope_EnterWorldResp{EnterWorldResp: &pb.EnterWorldResponse{Result: r}}}
}

func (w *World) join(e evJoin) joinResult {
	st, ok := w.standings[e.ticket.AccountID]
	if !ok {
		st = e.standing
	}
	if time.Now().Before(st.BannedUntil) {
		return joinResult{resp: enterResp(pb.ResultCode_ERR_ACCOUNT_BANNED)}
	}
	// Aynı hesap zaten oyunda mı? (ör. uygulama kapanıp yeniden açıldı)
	if old := w.byAccount[e.ticket.AccountID]; old != nil {
		if old.char.ID == e.char.ID {
			// Aynı karakter: veritabanından değil bellekteki güncel halinden devam et.
			old.clientVer = e.clientVer
			old.appCode = e.appCode
			if w.tooOldFor(e.clientVer, old.X, old.Z) {
				w.teleport(old, w.data.Genel.Sehir.X, w.data.Genel.Sehir.Z)
			}
			w.attach(old, e.conn)
			old.target = 0 // yeni oturum: ekranı yüklenirken kendiliğinden vurmayı sürdürmesin
			if now := time.Now(); now.Sub(old.lastCombat) >= loadingCombat {
				w.startLoading(old, now)
			}
			w.friendsRefresh(old)
			w.applyDeliveries(old, e.deliveries)
			return joinResult{player: old, resp: w.enterWorldOK(old)}
		}
		w.removePlayer(old, "aynı hesapla başka karakter girdi")
	}
	if len(w.players)-w.hiredBots >= w.cfg.MaxPlayers {
		return joinResult{resp: enterResp(pb.ResultCode_ERR_SERVER_FULL)}
	}

	w.nextID++
	if w.nextID == 0 {
		w.nextID = 1
	}
	ch := e.char
	if l, ok := w.recentLeft[ch.ID]; ok {
		// Az önce çıktı: kaydı veritabanına henüz yazılmamış olabilir, okunan satır eski kalır. Bellekteki son hâli esas.
		c := *l.char
		ch = &c
		delete(w.recentLeft, ch.ID)
	}
	x, z := ch.X, ch.Z
	if h := w.data.MapAt(x, z); (h == nil && len(w.data.Maps) > 0) || (h != nil && h.ID != ch.MapID) || w.data.IsEventMap(h) ||
		!w.grid.InBounds(x, z) || w.tooOldFor(e.clientVer, x, z) {
		// Kayıttaki konum haritasıyla uyuşmuyorsa (harita kaldırıldı vb.) şehirde başlat.
		x, z = w.data.Genel.Sehir.X, w.data.Genel.Sehir.Z
	}
	x, z = w.unstuck(x, z)
	p := &Player{
		Entity: Entity{
			ID: w.nextID, Kind: KindPlayer, Name: ch.Name,
			Class: pb.CharacterClass(ch.Class), Faction: pb.Faction(ch.Faction), Level: ch.Level,
			X: x, Z: z, Yaw: ch.Yaw, cell: -1,
		},
		char:      ch,
		clientVer: e.clientVer,
		appCode:   e.appCode,
		known:     make(map[uint32]uint32),
		lastSave:  time.Now(),
		playMark:  time.Now(),
		cooldowns: make(map[string]time.Time),
		gm:        w.isGMName(ch.Name),
	}
	p.standing = e.standing
	if s, ok := w.standings[ch.AccountID]; ok {
		p.standing = s
	}
	w.loadCombatState(p, ch)
	p.loadSocial(e.friends, e.blocks)
	w.applyGM(p)
	w.bankFor(ch.AccountID, w.data.Classes[p.Class].Kod, e.bank)
	w.players[p.ID] = p
	w.byAccount[ch.AccountID] = p
	w.byName[strings.ToLower(ch.Name)] = p
	w.byChar[ch.ID] = p
	w.grid.Add(&p.Entity)
	w.attach(p, e.conn)
	w.startLoading(p, time.Now())
	w.applyDeliveries(p, e.deliveries)
	w.socialOnJoin(p)
	w.clanOnJoin(p)
	w.castleOnJoin(p)
	if w.stalls[ch.ID] != nil {
		w.syncStall(ch.ID) // seviyesi değişmiş olabilir
	}
	w.stats.Players.Set(int64(len(w.players)))
	w.log.Info("oyuncu girdi", "isim", p.Name, "varlik", p.ID, "ip", e.conn.RemoteIP, "toplam", len(w.players))
	return joinResult{player: p, resp: w.enterWorldOK(p)}
}

// attach, oyuncuya yeni bir bağlantı bağlar ve yeni bir devam jetonu verir.
func (w *World) attach(p *Player, c *netx.Conn) {
	if p.conn != nil && p.conn != c {
		p.conn.SendAndClose(&pb.Envelope{Payload: &pb.Envelope_Kick{Kick: &pb.Kick{
			Reason: pb.ResultCode_OK, Message: "başka bir cihazdan bağlanıldı"}}})
	}
	p.conn = c
	p.ready = false
	// Eski bağlantı sessizce ölmüş olabilir: o arada karşı tarafın değiştirdiği teklifi bu oyuncu görmedi. Takas kapanır.
	if tr := w.tradeOf(p); tr != nil {
		w.closeTrade(tr, p.Name+" yeniden bağlandı; takas iptal edildi.", false)
	}
	p.linkdeadAt = time.Time{}
	if p.resumeToken != "" {
		delete(w.byResume, p.resumeToken)
	}
	p.resumeToken = session.NewToken()
	w.byResume[p.resumeToken] = p
	p.lastMove = time.Now()
	// Görüş listesini sıfırla: bir sonraki tick'te çevredeki herkes yeniden gönderilir.
	clear(p.known)
}

// loadCombatState, veritabanındaki karakterden seviye, özellik, envanter, HP/MP kurar.
func (w *World) loadCombatState(p *Player, ch *store.Character) {
	d := w.data
	if d.Classes[p.Class] == nil {
		w.log.Warn("bilinmeyen sınıf, savaşçı sayıldı", "isim", ch.Name, "sinif", ch.Class)
		p.Class = pb.CharacterClass_CLASS_WARRIOR
	}
	p.Level = min(max(ch.Level, 1), d.MaxLevel)
	p.alloc = gamedata.Stats{Guc: ch.StatStr, Cev: ch.StatDex, Zeka: ch.StatInt, Day: ch.StatVit}
	p.exp = max(ch.Exp, 0)
	p.gold = max(ch.Gold, 0)
	inv, fresh, dropped := LoadInventory(d, d.Genel.Envanter.YuvaSayisi, d.Classes[p.Class].Kod, ch.Inventory, ch.Equipment)
	p.inv = inv
	if fresh {
		w.giveStarterKit(p)
	}
	if len(dropped) > 0 {
		w.log.Warn("veri dosyasında olmayan eşyalar envanterden düştü", "isim", ch.Name, "esyalar", dropped)
	}
	w.recalc(p)
	for p.Level < d.MaxLevel && p.exp >= d.XPNeeded(p.Level) { // XP tablosu değiştiyse
		p.exp -= d.XPNeeded(p.Level)
		p.Level++
	}
	w.recalc(p)
	p.progress = loadProgress(ch.Progress)
	p.progress.surelendir(time.Now())
	w.dinlen(p, time.Now())
	w.migrateStatRule(p, fresh)
	w.applyPvPTitle(p, time.Now())
	w.refreshQuests(p, time.Now())
	w.expireTimed(p, time.Now())
	w.expireCostumes(p, time.Now())
	if len(p.progress.Kostum) > 0 {
		w.recalc(p) // kostüm bonusu (progress ilk hesaptan sonra yüklendi)
	}
	if c := p.progress.Yardimci; c != "" && w.ownsCompanion(p, c) { // çağrılı yardımcı yine yanında
		p.Companion = c
	} else {
		p.progress.Yardimci = ""
	}
	p.HP = min(ch.HP, p.MaxHP)
	p.MP = min(max(ch.MP, 0), p.dv.MaxMP)
	if p.HP <= 0 { // ölü çıkış yapmışsa bulunduğu haritanın dönüş noktasında dirilir
		o := d.Genel.Olum
		p.HP = max(1, int32(float64(p.MaxHP)*o.DirilmeHPOrani))
		p.MP = int32(float64(p.dv.MaxMP) * o.DirilmeMPOrani)
		p.X, p.Z = w.playerHome(p)
	}
}

func (w *World) enterWorldOK(p *Player) *pb.Envelope {
	minX, minZ, maxX, maxZ := w.mapBounds(p.X, p.Z)
	return &pb.Envelope{Payload: &pb.Envelope_EnterWorldResp{EnterWorldResp: &pb.EnterWorldResponse{
		Result:             pb.ResultCode_OK,
		EntityId:           p.ID,
		Character:          &pb.CharacterSummary{Id: p.char.ID, Name: p.Name, Class: p.Class, Faction: p.Faction, Level: p.Level, MapId: w.mapID(p.X, p.Z)},
		Position:           &pb.Vec2{X: p.X, Z: p.Z},
		Yaw:                p.Yaw,
		MoveSpeed:          w.cfg.MoveSpeed,
		TickRate:           int32(w.cfg.TickRate),
		ResumeToken:        p.resumeToken,
		ResumeGraceSeconds: int32(w.cfg.ResumeGrace.Seconds()),
		MapMin:             &pb.Vec2{X: minX, Z: minZ},
		MapMax:             &pb.Vec2{X: maxX, Z: maxZ},
	}}}
}

func (w *World) resume(e evResume) joinResult {
	p := w.byResume[e.token]
	if p == nil {
		return joinResult{resp: &pb.Envelope{Payload: &pb.Envelope_ResumeResp{ResumeResp: &pb.ResumeResponse{
			Result: pb.ResultCode_ERR_INVALID_TOKEN}}}}
	}
	w.attach(p, e.conn)
	w.friendsRefresh(p)
	w.stats.Resumes.Add(1)
	return joinResult{player: p, resp: &pb.Envelope{Payload: &pb.Envelope_ResumeResp{ResumeResp: &pb.ResumeResponse{
		Result:      pb.ResultCode_OK,
		EntityId:    p.ID,
		Position:    &pb.Vec2{X: p.X, Z: p.Z},
		Yaw:         p.Yaw,
		ResumeToken: p.resumeToken,
	}}}}
}

func (w *World) removePlayer(p *Player, reason string) {
	if p.bot == nil && len(w.testBots) > 0 {
		w.removeTestBots(p) // GM çıkınca çağırdığı botlar da gider
	}
	w.removeHires(p) // kiraladığı botlar da gider (süreleri kayıtta kalır)
	if p.conn != nil {
		p.conn.SendAndClose(&pb.Envelope{Payload: &pb.Envelope_Kick{Kick: &pb.Kick{Message: reason}}})
		p.conn = nil
	}
	w.partyOnRemove(p)
	w.clanOnRemove(p)
	w.tradeOnRemove(p)
	w.socialOnRemove(p)
	w.kuleOnRemove(p)
	w.hazineBirak(p)
	w.duelOnRemove(p) // maçtaysa maçı bırakır, maçtan önceki hâline döner (kaydedilmeden önce)
	w.grid.Remove(&p.Entity)
	delete(w.players, p.ID)
	if w.byAccount[p.char.AccountID] == p {
		delete(w.byAccount, p.char.AccountID)
	}
	if w.byName[strings.ToLower(p.Name)] == p {
		delete(w.byName, strings.ToLower(p.Name))
	}
	delete(w.byResume, p.resumeToken)
	if w.byChar[p.char.ID] == p {
		delete(w.byChar, p.char.ID)
	}
	w.saveAsync(p)
	if p.bot == nil {
		w.recentLeft[p.char.ID] = leftChar{char: w.snapshot(p), at: time.Now()}
	}
	w.stats.Players.Set(int64(len(w.players)))
	w.log.Info("oyuncu çıktı", "isim", p.Name, "neden", reason, "toplam", len(w.players))
	// Diğer oyuncuların görüş listesinden bir sonraki tick'te otomatik düşer.
}

func (w *World) saveAsync(p *Player) {
	p.lastSave = time.Now()
	if p.bot != nil { // test botları veritabanına yazılmaz
		return
	}
	w.saver.Save(w.snapshot(p))
}

// ---- Paketler ----

func (w *World) handlePacket(p *Player, env *pb.Envelope) {
	if !w.istekHakki(p, env.Payload, time.Now()) {
		return
	}
	switch m := env.Payload.(type) {
	case *pb.Envelope_MoveReq:
		w.handleMove(p, m.MoveReq)
	case *pb.Envelope_ChatSend:
		w.handleChat(p, m.ChatSend)
	case *pb.Envelope_AttackReq:
		p.loadingUntil = time.Time{}
		w.handleAttack(p, m.AttackReq)
	case *pb.Envelope_UseSkillReq:
		p.loadingUntil = time.Time{}
		w.handleUseSkill(p, m.UseSkillReq)
	case *pb.Envelope_UseItemReq:
		p.loadingUntil = time.Time{}
		w.handleUseItem(p, m.UseItemReq)
	case *pb.Envelope_UnequipReq:
		w.handleUnequip(p, m.UnequipReq)
	case *pb.Envelope_ShopBuyReq:
		w.handleShopBuy(p, m.ShopBuyReq)
	case *pb.Envelope_ShopSellReq:
		w.handleShopSell(p, m.ShopSellReq)
	case *pb.Envelope_AddStatReq:
		w.handleAddStat(p, m.AddStatReq)
	case *pb.Envelope_StatResetReq:
		w.handleStatReset(p)
	case *pb.Envelope_ReviveReq:
		w.handleRevive(p)
	case *pb.Envelope_PvpRankingReq:
		w.handlePvpRanking(p, env.Seq)
	case *pb.Envelope_PvpBuyReq:
		w.handlePvpBuy(p, env.Seq, m.PvpBuyReq)
	case *pb.Envelope_GateListReq:
		w.handleGateList(p, env.Seq)
	case *pb.Envelope_GateTravelReq:
		w.handleGateTravel(p, m.GateTravelReq)
	case *pb.Envelope_OpenChestReq:
		w.handleOpenChest(p, m.OpenChestReq)
	case *pb.Envelope_TakeChestReq:
		w.handleTakeChest(p, m.TakeChestReq)
	case *pb.Envelope_MarketSearchReq:
		w.handleMarketSearch(p, env.Seq, m.MarketSearchReq)
	case *pb.Envelope_MarketListReq:
		w.handleMarketList(p, env.Seq, m.MarketListReq)
	case *pb.Envelope_MarketBuyReq:
		w.handleMarketBuy(p, env.Seq, m.MarketBuyReq)
	case *pb.Envelope_UpgradeReq:
		w.handleUpgrade(p, env.Seq, m.UpgradeReq)
	case *pb.Envelope_RepairReq:
		w.handleRepair(p, env.Seq)
	case *pb.Envelope_WheelInfoReq:
		w.handleWheelInfo(p, env.Seq)
	case *pb.Envelope_WheelSpinReq:
		w.handleWheelSpin(p, env.Seq, m.WheelSpinReq)
	case *pb.Envelope_StoreInfoReq:
		w.handleStoreInfo(p, env.Seq)
	case *pb.Envelope_StoreBuyReq:
		w.handleStoreBuy(p, env.Seq, m.StoreBuyReq)
	case *pb.Envelope_StorePurchaseReq:
		w.handleStorePurchase(p, env.Seq, m.StorePurchaseReq)
	case *pb.Envelope_MapLoaded:
		w.handleMapLoaded(p, m.MapLoaded)
	case *pb.Envelope_PerfSummary:
		w.handlePerfSummary(p, m.PerfSummary)
	case *pb.Envelope_MergeReq:
		w.handleMerge(p, env.Seq, m.MergeReq)
	case *pb.Envelope_ClaimLoginReq:
		w.handleClaimLogin(p)
	case *pb.Envelope_StorySeenReq:
		w.handleStorySeen(p, m.StorySeenReq)
	case *pb.Envelope_EmoteReq:
		w.handleEmote(p, m.EmoteReq)
	case *pb.Envelope_AchievementListReq:
		w.sendBasarimlar(p, time.Now())
	case *pb.Envelope_TitleSelectReq:
		w.handleTitleSelect(p, m.TitleSelectReq)
	case *pb.Envelope_BeastBookReq:
		p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_BeastBook{BeastBook: &pb.BeastBook{Kills: maps.Clone(w.beasts(p))}}})
	case *pb.Envelope_ClaimQuestReq:
		w.handleClaimQuest(p, m.ClaimQuestReq)
	case *pb.Envelope_EventReply:
		w.handleEventReply(p, m.EventReply)
	case *pb.Envelope_MarketCancelReq:
		w.handleMarketCancel(p, env.Seq, m.MarketCancelReq)
	case *pb.Envelope_InvMoveReq:
		w.handleInvMove(p, m.InvMoveReq)
	case *pb.Envelope_InvDeleteReq:
		w.handleInvDelete(p, m.InvDeleteReq)
	case *pb.Envelope_ItemLockReq:
		w.handleItemLock(p, m.ItemLockReq)
	case *pb.Envelope_ShopBuybackReq:
		w.handleShopBuyback(p, m.ShopBuybackReq)
	case *pb.Envelope_MarketPriceReq:
		w.handleMarketPrice(p, env.Seq, m.MarketPriceReq)
	case *pb.Envelope_BankOpenReq:
		w.handleBankOpen(p)
	case *pb.Envelope_BankDepositReq:
		w.handleBankDeposit(p, m.BankDepositReq)
	case *pb.Envelope_BankWithdrawReq:
		w.handleBankWithdraw(p, m.BankWithdrawReq)
	case *pb.Envelope_BankMoveReq:
		w.handleBankMove(p, m.BankMoveReq)
	case *pb.Envelope_StallTitleReq:
		w.handleStallTitle(p, env.Seq, m.StallTitleReq)
	case *pb.Envelope_PartyInviteReq:
		w.handlePartyInvite(p, m.PartyInviteReq)
	case *pb.Envelope_PartyBoardReq:
		w.handlePartyBoard(p, m.PartyBoardReq)
	case *pb.Envelope_PartyInviteReply:
		w.handlePartyInviteReply(p, m.PartyInviteReply)
	case *pb.Envelope_PartyLeaveReq:
		w.handlePartyLeave(p)
	case *pb.Envelope_PartyKickReq:
		w.handlePartyKick(p, m.PartyKickReq)
	case *pb.Envelope_PartyLeaderReq:
		w.handlePartyLeader(p, m.PartyLeaderReq)
	case *pb.Envelope_CostumeHideReq:
		w.handleCostumeHide(p, m.CostumeHideReq)
	case *pb.Envelope_CostumeRemoveReq:
		w.handleCostumeRemove(p, m.CostumeRemoveReq)
	case *pb.Envelope_MountToggleReq:
		w.handleMountToggle(p, m.MountToggleReq)
	case *pb.Envelope_DuelInfoReq:
		w.handleDuelInfo(p)
	case *pb.Envelope_DuelPotionReq:
		w.handleDuelPotion(p, m.DuelPotionReq)
	case *pb.Envelope_DuelRegisterReq:
		w.handleDuelRegister(p)
	case *pb.Envelope_EventListReq:
		w.handleEventList(p)
	case *pb.Envelope_CompanionToggleReq:
		w.handleCompanionToggle(p, m.CompanionToggleReq)
	case *pb.Envelope_TradeReq:
		w.handleTradeRequest(p, m.TradeReq)
	case *pb.Envelope_TradeInviteReply:
		w.handleTradeInviteReply(p, m.TradeInviteReply)
	case *pb.Envelope_TradeOffer:
		w.handleTradeOffer(p, m.TradeOffer)
	case *pb.Envelope_TradeAccept:
		w.handleTradeAccept(p, m.TradeAccept)
	case *pb.Envelope_TradeCancel:
		w.handleTradeCancel(p)
	case *pb.Envelope_FriendListReq:
		w.sendFriendList(p)
	case *pb.Envelope_FriendAddReq:
		w.handleFriendAdd(p, m.FriendAddReq)
	case *pb.Envelope_FriendInviteReply:
		w.handleFriendInviteReply(p, m.FriendInviteReply)
	case *pb.Envelope_FriendRemoveReq:
		w.handleFriendRemove(p, m.FriendRemoveReq)
	case *pb.Envelope_TicketReq:
		w.handleTicket(p, m.TicketReq)
	case *pb.Envelope_ReportReq:
		w.handleReport(p, m.ReportReq)
	case *pb.Envelope_BlockReq:
		w.handleBlock(p, m.BlockReq)
	case *pb.Envelope_MailListReq:
		w.handleMailList(p)
	case *pb.Envelope_MailSendReq:
		w.handleMailSend(p, m.MailSendReq)
	case *pb.Envelope_MailReadReq:
		w.handleMailRead(p, m.MailReadReq)
	case *pb.Envelope_MailTakeReq:
		w.handleMailTake(p, m.MailTakeReq)
	case *pb.Envelope_MailDeleteReq:
		w.handleMailDelete(p, m.MailDeleteReq)
	case *pb.Envelope_ClanInfoReq:
		w.handleClanInfo(p)
	case *pb.Envelope_ClanCreateReq:
		w.handleClanCreate(p, m.ClanCreateReq)
	case *pb.Envelope_ClanInviteReq:
		w.handleClanInvite(p, m.ClanInviteReq)
	case *pb.Envelope_ClanInviteReply:
		w.handleClanInviteReply(p, m.ClanInviteReply)
	case *pb.Envelope_ClanLeaveReq:
		w.handleClanLeave(p)
	case *pb.Envelope_ClanDisbandReq:
		w.handleClanDisband(p)
	case *pb.Envelope_ClanKickReq:
		w.handleClanKick(p, m.ClanKickReq)
	case *pb.Envelope_ClanRoleReq:
		w.handleClanRole(p, m.ClanRoleReq)
	case *pb.Envelope_ClanDonateReq:
		w.handleClanDonate(p, m.ClanDonateReq)
	case *pb.Envelope_ClanShopBuyReq:
		w.handleClanShopBuy(p, m.ClanShopBuyReq)
	case *pb.Envelope_DungeonInfoReq:
		w.sendDungeonInfo(p)
	case *pb.Envelope_DungeonEnterReq:
		w.handleDungeonEnter(p)
	case *pb.Envelope_DungeonLeaveReq:
		w.handleDungeonLeave(p)
	case *pb.Envelope_TowerInfoReq:
		w.sendTowerInfo(p)
	case *pb.Envelope_TowerEnterReq:
		w.handleTowerEnter(p)
	case *pb.Envelope_TowerLeaveReq:
		w.handleTowerLeave(p)
	case *pb.Envelope_TowerChooseReq:
		w.handleTowerChoose(p, m.TowerChooseReq)
	case *pb.Envelope_TreasureDigReq:
		w.handleTreasureDig(p)
	case *pb.Envelope_WeeklyGoalsReq:
		w.sendHedefler(p)
	case *pb.Envelope_WeeklyGoalClaimReq:
		w.handleHedefAl(p, m.WeeklyGoalClaimReq)
	case *pb.Envelope_HireInfoReq:
		w.sendHireInfo(p)
	case *pb.Envelope_HireReq:
		w.handleHire(p, m.HireReq)
	case *pb.Envelope_HireWaitReq:
		w.handleHireWait(p, m.HireWaitReq)
	case *pb.Envelope_CastleInfoReq:
		w.sendCastleInfo(p, "")
	case *pb.Envelope_CastleRegisterReq:
		w.handleCastleRegister(p)
	case *pb.Envelope_CastleRosterReq:
		w.handleCastleRoster(p, m.CastleRosterReq)
	case *pb.Envelope_CastleEnterReq:
		w.handleCastleEnter(p)
	}
}

func finite(f float32) bool {
	return !math.IsNaN(float64(f)) && !math.IsInf(float64(f), 0)
}

// handleMove: istemci konumunu kendisi hesaplar ve bildirir; sunucu bunun fiziksel olarak
// mümkün olup olmadığını (hız, harita sınırı) kontrol eder. Değilse istemciyi geri çeker.
func (w *World) handleMove(p *Player, req *pb.MoveRequest) {
	if req.Position == nil {
		return
	}
	nx, nz, yaw := req.Position.X, req.Position.Z, req.Yaw
	now := time.Now()
	if !finite(nx) || !finite(nz) || !finite(yaw) {
		w.correct(p)
		return
	}
	if p.Dead || p.fx.rooted(now) { // ölüler, sersemleyen, donan ve kafesteki yürüyemez
		w.correct(p)
		return
	}
	allowed := w.moveAllowed(p, now)
	dx, dz := nx-p.X, nz-p.Z
	dist := float32(math.Sqrt(float64(dx*dx + dz*dz)))
	if dist > allowed || !w.sameMap(p.X, p.Z, nx, nz) || !w.canWalk(p, nx, nz) || !w.jungleAllows(p, nx, nz) || !w.zindanAllows(p, nz) || !w.duelAllows(p, nx, nz) || !w.castleAllows(p, nx, nz) {
		w.stats.Corrections.Add(1)
		w.correct(p)
		p.lastMove = now
		return
	}
	p.lastMove = now
	p.moveSpare -= dist // eksiye düşebilir (en çok moveSlack): paket başına pay ucu açık birikmez
	defer func() {      // lastStep güncellendikten sonra
		w.comboAdim(p, dist, req.Moving, now)
		w.okBekleyen(p, now)
	}()
	if dist > 0 || p.Yaw != yaw || p.Moving != req.Moving {
		if dist > 0.05 {
			p.lastStep = now
			p.poseBitir()
		}
		p.X, p.Z, p.Yaw, p.Moving = nx, nz, yaw, req.Moving
		p.dirty = true
		w.grid.Moved(&p.Entity)
		if req.Moving || dist > 0.05 {
			p.loadingUntil = time.Time{} // yer değiştiriyorsa yüklemesi bitmiştir ("yürümüyorum" dese de)
		}
		w.checkGate(p)
		w.checkTreasure(p)
	}
}

// Mobil ağda bağlantı kısa süre takılınca istemcinin konum paketleri birikip birlikte gelir: aralarında neredeyse hiç
// süre geçmez, ama her biri 0,1 saniyelik yolu bildirir. Yalnız son paketten geçen süreye bakmak dürüst oyuncuyu geri
// çekiyordu. Bu yüzden kullanılmayan yürüme payı moveSpareMax saniyeye kadar birikir. Pay gerçek hızın yalnız
// moveSpareRate katıyla dolar ve her adımda gidilen yol kadar azalır, yani uzun vadede kimse bundan hızlı gidemez.
// moveSlack bir kez kullanılabilen toleranstır: paket başına verilseydi (24.12.2026'ya kadar öyleydi, 0,5 m) saniyede
// 50 paket yollayan hileli istemci 25 m/sn ile koşardı.
const (
	moveSpareRate = 1.05
	moveSpareMax  = 2.0 // saniye
	moveSlack     = 0.8 // metre
)

// moveAllowed: bu pakette gidilebilecek en uzun yol. Son paketten geçen süreyi biriken paya da ekler.
func (w *World) moveAllowed(p *Player, now time.Time) float32 {
	since := float32(max(now.Sub(p.lastMove).Seconds(), 0))
	speed := w.cfg.MoveSpeed * w.speedMul(p, now) // binekte daha hızlı
	p.moveSpare = min(p.moveSpare+speed*moveSpareRate*since, speed*moveSpareMax)
	return p.moveSpare + moveSlack
}

func (w *World) correct(p *Player) {
	if p.conn == nil {
		return
	}
	p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_Correction{Correction: &pb.PositionCorrection{
		Position: &pb.Vec2{X: p.X, Z: p.Z}, Yaw: p.Yaw}}})
}

// cleanText, veritabanına yazılacak metinden denetim karakterlerini atar. Postgres 0 baytını kabul etmez: böyle bir konu
// ya da mesaj, ekleriyle birlikte bütün kaydı reddettirir ve sıradaki kayıtları bekletirdi.
func cleanText(s string, lines bool) string {
	return strings.TrimSpace(strings.Map(func(r rune) rune {
		if unicode.IsControl(r) && !(lines && r == '\n') {
			return -1
		}
		return r
	}, s))
}

func sanitizeChat(s string) string {
	if !utf8.ValidString(s) {
		return ""
	}
	var b strings.Builder
	n := 0
	for _, r := range s {
		if unicode.IsControl(r) {
			continue
		}
		b.WriteRune(r)
		n++
		if n >= maxChatRunes {
			break
		}
	}
	return strings.TrimSpace(b.String())
}

func (w *World) handleChat(p *Player, req *pb.ChatSend) {
	now := time.Now()
	// Gitmeyen özel mesajın nedeni, istemcide o konuşmanın içinde görünür.
	fail := func(code pb.ResultCode, msg string) {
		e := &pb.ErrorResponse{Result: code, Message: msg}
		if req.Channel == pb.ChatChannel_CHAT_WHISPER {
			e.WhisperTo = cleanText(req.TargetName, false)
		}
		p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_Error{Error: e}})
	}
	if now.Sub(p.lastChat) < w.cfg.ChatCooldown {
		fail(pb.ResultCode_ERR_RATE_LIMITED, "Çok hızlı yazıyorsun, mesajın gitmedi.")
		return
	}
	text := sanitizeChat(req.Text)
	if text == "" {
		return
	}
	p.lastChat = now
	if w.handleGMCommand(p, text) {
		return
	}
	if isRecallCommand(text) && p.duel != nil {
		w.sendSystem(p, "Düello maçında dönüş kullanılamaz; maç bitince geldiğin yere dönersin.")
		return
	}
	if isRecallCommand(text) {
		w.recall(p, now)
		return
	}
	if isPvPCommand(text) {
		w.pvpRankingChat(p)
		return
	}
	if name, ok := isTradeCommand(text); ok {
		if name == "" {
			w.sendSystem(p, "Takas için: /takas OyuncuAdı (ya da oyuncuyu seçip üstteki ad kutusundan Takas'a bas).")
			return
		}
		w.handleTradeRequest(p, &pb.TradeRequest{TargetName: name})
		return
	}
	if why := w.checkChat(p, req.Channel, text, now); why != "" {
		fail(pb.ResultCode_ERR_BAD_REQUEST, why)
		return
	}
	var to int64
	if t := w.byName[strings.ToLower(req.TargetName)]; t != nil && req.Channel == pb.ChatChannel_CHAT_WHISPER {
		to = t.char.ID
	}
	w.logChat(p, req.Channel, to, text, now) // kanıt süzülmeden saklanır
	if publicChannel(req.Channel) {
		p.lastPublic, p.lastPublicAt = text, now
		text = suzgec.Yildizla(text)
	}
	w.stats.Chats.Add(1)
	msg := &pb.Envelope{Payload: &pb.Envelope_ChatMsg{ChatMsg: &pb.ChatMessage{
		Channel: req.Channel, FromName: p.Name, FromEntityId: p.ID, Text: text, Official: p.gm}}}

	switch req.Channel {
	case pb.ChatChannel_CHAT_LOCAL:
		w.grid.ForEachNear(p.inst, p.X, p.Z, viewRadiusCells, func(e *Entity) {
			if e.Kind == KindPlayer {
				if op := w.players[e.ID]; op != nil && op.conn != nil && !blockedBy(op, p) {
					op.conn.Send(msg)
				}
			}
		})
	case pb.ChatChannel_CHAT_TRADE:
		if !w.onMarketMap(p) {
			w.sendSystem(p, fmt.Sprintf("Pazar sohbeti yalnız pazarın olduğu haritada (%s) yazılır ve okunur.", w.marketMap().Ad))
			return
		}
		w.sendTrade(msg, p)
	case pb.ChatChannel_CHAT_GLOBAL:
		for _, op := range w.players {
			if op.conn != nil && !blockedBy(op, p) {
				op.conn.Send(msg)
			}
		}
	case pb.ChatChannel_CHAT_WHISPER:
		target := w.byName[strings.ToLower(req.TargetName)]
		if target == nil || target.conn == nil {
			fail(pb.ResultCode_ERR_CHARACTER_NOT_FOUND, "Oyuncu çevrimiçi değil. Ona posta yazabilirsin.")
			return
		}
		if blockedBy(target, p) {
			fail(pb.ResultCode_ERR_INVALID_TARGET, "Mesaj gönderilemedi.")
			return
		}
		msg.GetChatMsg().TargetName = target.Name
		target.conn.Send(msg)
		if target != p {
			p.conn.Send(msg) // gönderen de kendi mesajını görsün
		}
	case pb.ChatChannel_CHAT_PARTY:
		w.partyChat(p, msg)
	case pb.ChatChannel_CHAT_CLAN:
		w.clanChat(p, msg)
	}
}

// ---- Tick ----

func (w *World) doTick() {
	w.tick++
	tick := w.tick
	now := time.Now()
	w.runDelayed(now)
	dt := 1 / float32(w.cfg.TickRate)

	for _, m := range w.monsters {
		w.updateMonster(m, now, dt)
	}
	if tick%companionSweep == 0 {
		w.updateCompanions()
	}
	if tick%uint32(w.cfg.TickRate) == 0 { // saniyede bir
		w.updateChests(now)
		w.updateBosses(now)
		w.updateEvents(now)
		w.updateZindan(now)
		w.updateKuleHafta(now)
		w.updateDuel(now)
		w.updateParties(now)
		w.updateTrades(now)
		w.updateFriendInvites(now)
		w.updateSurum(now)
		w.updateMapQuests()
		w.updateBasarimlar(now)
		w.stallAds(now)
	}
	if tick%(uint32(w.cfg.TickRate)*60) == 0 { // dakikada bir
		w.expireListings(now)
		w.expireMail(now)
		w.updateDay(now)
		w.rollPvPWeek(now)
		w.sweepChatLog(now)
		w.sweepReports(now)
		for _, p := range w.players {
			w.expireTimed(p, now)
			w.expireCostumes(p, now)
		}
		for id, l := range w.recentLeft {
			if now.Sub(l.at) > recentLeftKeep {
				delete(w.recentLeft, id)
			}
		}
	}
	if iv := w.data.Genel.Pazar.TellalAraligi; iv > 0 && w.tellal != nil && now.After(w.nextTellal) {
		if !w.nextTellal.IsZero() {
			w.tellalShout(now)
		}
		if len(w.stalls) == 0 {
			iv *= tellalBosKat
		}
		w.nextTellal = now.Add(time.Duration(iv * float64(time.Second)))
	}
	w.updateUyarilar(now)
	w.updateKuleler(now)
	w.updateHazineler(now)
	w.updateZones(now)
	w.updateTestBots(now)
	w.updateHires(now)
	for _, p := range w.players {
		w.updatePlayerEffects(p, now)
		w.updatePlayerCombat(p, now)
	}

	for _, p := range w.players {
		if p.conn == nil || !p.ready {
			p.pendingCombat = p.pendingCombat[:0]
			p.pendingAreas = p.pendingAreas[:0]
			p.pendingArrows = p.pendingArrows[:0]
			p.pendingCasts = p.pendingCasts[:0]
			p.pendingEmotes = p.pendingEmotes[:0]
			p.pendingWarnings, p.pendingCancels = p.pendingWarnings[:0], p.pendingCancels[:0]
			continue
		}
		if p.needInit {
			p.needInit = false
			p.conn.Send(w.gameDataMsg(p))
			p.stateDirty, p.invDirty, p.rewardsDirty = true, true, true
			for _, n := range p.pendingNotes {
				w.sendSystem(p, n)
			}
			p.pendingNotes = nil
			if pt := w.partyOf(p); pt != nil {
				w.sendPartyStateTo(p, w.partyStateMsg(pt)) // yeniden bağlanınca partiyi görsün
			}
			p.hireSent = "" // kiralık parti durumu bir sonraki saniyede yeniden gider
			if p.clientVer >= castleMinClient && w.castle.Sahip != 0 {
				p.conn.Send(w.castleOwnerMsg())
			}
			p.mountDirty = true
			if w.unreadMail(p.char.ID) > 0 {
				w.mailNotice(p.char.ID, nil) // okunmamış posta rozeti
			}
			w.ticketBadge(p)
			if p.duel == nil {
				w.duelLoginNote(p)
			} else if p.duel != nil {
				w.sendDuelState(p.duel) // yeniden bağlandı
			}
			w.kuleInit(p, now)
			w.hazineInit(p, now)
		}
		var upd *pb.WorldUpdate
		ensure := func() {
			if upd == nil {
				upd = &pb.WorldUpdate{Tick: tick}
			}
		}
		gor := func(e *Entity) {
			if e.ID == p.ID {
				return
			}
			if _, seen := p.known[e.ID]; !seen {
				ensure()
				upd.Spawns = append(upd.Spawns, e.info())
			} else {
				if e.lookDirty {
					ensure()
					upd.Spawns = append(upd.Spawns, e.info())
				}
				if e.dirty {
					ensure()
					if p.clientVer < packedMovesMinClient || !packMove(upd, e) {
						upd.Moves = append(upd.Moves, &pb.EntityMove{
							EntityId: e.ID, Position: &pb.Vec2{X: e.X, Z: e.Z}, Yaw: e.Yaw, Moving: e.Moving, Mount: e.Mount})
					}
				}
				if e.hpDirty {
					ensure()
					upd.Hps = append(upd.Hps, &pb.EntityHp{EntityId: e.ID, Hp: e.HP, MaxHp: e.MaxHP, Dead: e.Dead})
				}
			}
			p.known[e.ID] = tick
		}
		w.grid.ForEachNear(p.inst, p.X, p.Z, viewRadiusCells, gor)
		w.zindanKapilariGor(p, gor)
		if len(p.pendingCombat) > 0 {
			ensure()
			upd.Combat = p.pendingCombat
			p.pendingCombat = nil
		}
		if len(p.pendingAreas) > 0 {
			ensure()
			upd.Areas = p.pendingAreas
			p.pendingAreas = nil
		}
		if len(p.pendingArrows) > 0 {
			ensure()
			upd.Arrows = p.pendingArrows
			p.pendingArrows = nil
		}
		if len(p.pendingCasts) > 0 {
			ensure()
			upd.Casts = p.pendingCasts
			p.pendingCasts = nil
		}
		if len(p.pendingWarnings)+len(p.pendingCancels) > 0 {
			ensure()
			upd.Warnings, upd.WarningCancels = p.pendingWarnings, p.pendingCancels
			p.pendingWarnings, p.pendingCancels = nil, nil
		}
		if len(p.pendingEmotes) > 0 {
			ensure()
			upd.Emotes = p.pendingEmotes
			p.pendingEmotes = nil
		}
		for id, t := range p.known {
			if t != tick {
				ensure()
				upd.Despawns = append(upd.Despawns, id)
				delete(p.known, id)
			}
		}
		if upd != nil {
			p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_WorldUpdate{WorldUpdate: upd}})
		}
		if p.invDirty {
			p.invDirty = false
			p.conn.Send(w.inventoryMsg(p, now))
		}
		if p.lookDirty {
			p.stateDirty = true // kendi etkileri (kalan süreleriyle) PlayerState'te gider
		}
		if p.stateDirty {
			p.stateDirty = false
			p.conn.Send(w.playerStateMsg(p))
		}
		if p.rewardsDirty {
			p.rewardsDirty = false
			p.conn.Send(w.rewardStateMsg(p, now))
		}
		if p.mountDirty {
			p.mountDirty = false
			p.conn.Send(w.mountStateMsg(p, now))
		}
	}

	for _, m := range w.monsters {
		m.dirty, m.hpDirty, m.lookDirty = false, false, false
	}
	for _, ev := range w.timedEvents {
		for _, f := range ev.flags {
			f.ent.lookDirty = false
		}
		if ev.castle != nil {
			for _, g := range ev.castle.gates {
				g.ent.hpDirty = false
			}
		}
	}
	for _, p := range w.players {
		p.dirty, p.hpDirty, p.lookDirty = false, false, false
		p.sampleLink()
		if p.conn == nil && p.bot == nil && now.Sub(p.linkdeadAt) > w.cfg.ResumeGrace {
			w.removePlayer(p, "bağlantı zaman aşımı")
			continue
		}
		if now.Sub(p.lastSave) > w.cfg.SaveInterval {
			w.saveAsync(p)
		}
	}
}

func (w *World) shutdown() {
	w.log.Info("dünya kapanıyor, oyuncular kaydediliyor", "oyuncu", len(w.players))
	for _, p := range w.players {
		w.removePlayer(p, "sunucu kapanıyor")
	}
}
