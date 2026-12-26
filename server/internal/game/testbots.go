package game

// PvP test botları (Yavuz isteği 17.12.2026; ayarlar genel.yaml → gm.test_botlari).
// GM, PvP haritasında sohbete /bot yazınca sunucunun içinde sahte oyuncular doğar: GM'in ırkından her sınıftan
// dost_her_siniftan tane (GM'in yanında), öbür ırktan her sınıftan dusman_her_siniftan tane (GM'in önünde).
// Bağlantıları yoktur (conn == nil): dünya döngüsü onları gerçek oyuncu gibi işler (AOI, otomatik saldırı, skill,
// etkiler, ölüm, dirilme) ama paket göndermez. Hareketleri, saldırıları ve skill'leri gerçek oyuncunun paketleriyle
// aynı yoldan (handleMove, handleAttack, handleUseSkill, drinkPotion, handleRevive) geçer: sunucunun hız, menzil,
// bekleme ve MP denetimleri onlara da uygulanır.
//
// Kayıt bırakmazlar: veritabanına yazılmaz (saveAsync), PvP puanı vermez/almaz ve sıralamaya girmez (pvpDeath).
// /bot sil, GM'in oyundan çıkması ya da sunucunun yeniden açılması hepsini kaldırır.

import (
	"fmt"
	"math"
	"slices"
	"strings"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
	"mmo/internal/store"
)

// testBot, botun yapay zekâ durumu (Player.bot).
type testBot struct {
	owner    *Player // botları çağıran GM
	friendly bool    // GM'in ırkından
	index    int     // GM'in çevresinde durduğu yer için sıra

	nextThink time.Time
	goal      *[2]float32  // yürümek istediği yer (nil = dur)
	path      [][2]float32 // goal'e giden ara noktalar (dünya koordinatı)
	pathGoal  [2]float32   // path hangi hedef için hesaplandı
	pathAt    time.Time    // path ne zaman hesaplandı
	pathLen   float32      // path'in uzunluğu (metre)
	stuck     int          // ardışık geri çekilme
	enemy     uint32       // şu an kovaladığı düşman
	skills    []*gamedata.Skill
	hpPotion  string
	mpPotion  string
	mount     string // uzun yolda (kamptan savaşa dönerken) bindiği binek
	noBuff    bool   // buff'lı modda bile SC okumaz, Şifacı ise buff vermez (karışık dövüş testleri)
	kacan     bool   // uzaktan vuran bot yakın dövüşçüden koşarak uzak durur (yalnız ölçüm: pvp_sim_test.go)
	yol       string // oyun tarzı: "" (sınıfın olağan yolu), botOkcu (yaylı Çevik), botAtak (Güç topuzlu Sağlıkçı)
}

// Oyun tarzları (sınıf oyun tarzları 5. aşama, Yavuz isteği 18.12.2026): /bot yollar her taraftan bu altı tarzı
// birer bot olarak çağırır; ölçüm testleri (PVP_TTK, PVP_SIM, PVE_SIM) de bunları kullanır.
const (
	botOkcu = "okcu" // Çevik, yay: menzilin %80-90'ından (17-19 m) vurur, yaklaşana Kaçış Atışı
	botAtak = "atak" // Sağlıkçı, Güç topuzu: puanlar Güç'e, yakına girip Kutsal Darbe / Arındıran Vuruş
	// Sınıfın olağan yolu, adı açıkça yazılsın diye (davranış "" ile aynı).
	botHancer = "hancer"
	botSifa   = "sifa"
)

type botBuild struct {
	class pb.CharacterClass
	yol   string
}

var botBuilds = []botBuild{
	{pb.CharacterClass_CLASS_WARRIOR, ""}, {pb.CharacterClass_CLASS_ROGUE, botHancer}, {pb.CharacterClass_CLASS_ROGUE, botOkcu},
	{pb.CharacterClass_CLASS_MAGE, ""}, {pb.CharacterClass_CLASS_PRIEST, botSifa}, {pb.CharacterClass_CLASS_PRIEST, botAtak},
}

// buildName: tarzın adı (tablolar ve bot adları için).
func buildName(d *gamedata.Data, b botBuild) string {
	switch b.yol {
	case botOkcu:
		return "Okçu Çevik"
	case botAtak:
		return "Atak Sağlıkçı"
	case botHancer:
		return "Hançer Çevik"
	case botSifa:
		return "Şifa Sağlıkçı"
	}
	return d.Classes[b.class].Ad
}

const (
	botThinkEvery  = 300 * time.Millisecond
	botPathEvery   = 3 * time.Second
	botFollowDist  = 6  // dost bot GM'den bu kadar uzaklaşınca peşinden gider
	botMountDist   = 35 // düşman yokken hedef bu kadar uzaktaysa bineğe biner
	botHealBelow   = 0.65
	botPotionBelow = 0.40
	botKiteBelow   = 6 // Okçu botu düşman bu kadar yaklaşınca uzaklaşır ve Kaçış Atışı kullanır
)

var botClassOrder = []pb.CharacterClass{pb.CharacterClass_CLASS_WARRIOR, pb.CharacterClass_CLASS_ROGUE,
	pb.CharacterClass_CLASS_MAGE, pb.CharacterClass_CLASS_PRIEST}

const botHelp = `PvP test botları (yalnız PvP haritasında):
/bot — yanına kendi ırkından, karşına öbür ırktan 60. seviye botlar çağırır (varsa yenilenir)
/bot sil — bütün botları kaldırır
/bot dur — botları dondurur (saldırmaz, yürümez); /bot devam — sürdürür
/bot durum — botların canı ve kaç kez öldükleri
/bot buffli — botlar SC okur, Şifacı botu dostlarına Can/Defans buff'ı verir (varsayılan: genel.yaml gm.test_botlari.buff)
/bot buffsuz — SC yok, Şifacı buff'ı yok (botlar yeniden çağrılır)
/bot yollar — her taraftan altı oyun tarzı birer bot: Savaşçı, Hançer Çevik, Okçu Çevik, Büyücü, Şifa Sağlıkçı, Atak Sağlıkçı`

// handleBotCommand: GM'in /bot komutu.
func (w *World) handleBotCommand(p *Player, args []string) {
	cfg := w.data.Genel.GM.TestBotlari
	sub := ""
	if len(args) > 0 {
		sub = args[0]
	}
	switch sub {
	case "sil", "kaldir":
		n := w.removeTestBots(nil)
		w.sendSystem(p, fmt.Sprintf("%d test botu kaldırıldı.", n))
		return
	case "dur":
		w.botsPaused = true
		for _, b := range w.testBots {
			b.target, b.bot.goal, b.bot.path = 0, nil, nil
		}
		w.sendSystem(p, "Test botları donduruldu (/bot devam ile sürer).")
		return
	case "devam":
		w.botsPaused = false
		w.sendSystem(p, "Test botları devam ediyor.")
		return
	case "durum":
		w.sendSystem(p, w.botStatus())
		return
	case "yardim", "?":
		w.sendSystem(p, botHelp)
		return
	case "buffli", "buffsuz":
		on := sub == "buffli"
		w.botBuffs = &on
	case "yollar":
	case "":
	default:
		w.sendSystem(p, botHelp)
		return
	}
	if !cfg.Acik {
		w.sendSystem(p, "Test botları kapalı (genel.yaml → gm.test_botlari.acik).")
		return
	}
	h := w.pvpMap(p.X, p.Z)
	if h == nil {
		w.sendSystem(p, "Botlar yalnız PvP haritasında çağrılır (Savaş Ovası ya da War Camp Area).")
		return
	}
	if p.Faction == pb.Faction_FACTION_NONE {
		w.sendSystem(p, "Irkın olmadan bot çağrılamaz.")
		return
	}
	w.removeTestBots(nil)
	w.botsPaused = false
	enemy := pb.Faction_FACTION_SECOND
	if p.Faction == pb.Faction_FACTION_SECOND {
		enemy = pb.Faction_FACTION_FIRST
	}
	level := cfg.Seviye
	if level <= 0 || level > w.data.MaxLevel {
		level = w.data.MaxLevel
	}
	dist := float32(cfg.DusmanUzaklik)
	if dist <= 0 {
		dist = 40
	}
	ex, ez := w.botFrontSpot(p, h, dist)
	nf, ne := 0, 0
	if sub == "yollar" {
		for i, bb := range botBuilds {
			a := float64(i) / float64(len(botBuilds)) * 2 * math.Pi
			x, z := w.botSpot(h, p.X+3*float32(math.Cos(a)), p.Z+3*float32(math.Sin(a)), p.X, p.Z)
			w.spawnBuildBot(p, true, nf, bb, p.Faction, level, x, z, 0, 1)
			nf++
			x, z = w.botSpot(h, ex+4*float32(math.Cos(a)), ez+4*float32(math.Sin(a)), ex, ez)
			w.spawnBuildBot(p, false, ne, bb, enemy, level, x, z, 0, 1)
			ne++
		}
		w.log.Info("test botları (yollar) çağrıldı", "gm", p.Name, "dost", nf, "dusman", ne)
		w.sendSystem(p, fmt.Sprintf("%d dost, %d düşman bot çağrıldı (altı oyun tarzı).", nf, ne))
		return
	}
	for _, c := range botClassOrder {
		if w.data.Classes[c] == nil {
			continue
		}
		for i := 0; i < cfg.DostHerSiniftan; i++ {
			a := float64(nf) / float64(max(1, cfg.DostHerSiniftan*4)) * 2 * math.Pi
			x, z := w.botSpot(h, p.X+3*float32(math.Cos(a)), p.Z+3*float32(math.Sin(a)), p.X, p.Z)
			w.spawnTestBot(p, true, nf, c, p.Faction, level, x, z, i, cfg.DostHerSiniftan)
			nf++
		}
		for i := 0; i < cfg.DusmanHerSiniftan; i++ {
			a := float64(ne) / float64(max(1, cfg.DusmanHerSiniftan*4)) * 2 * math.Pi
			x, z := w.botSpot(h, ex+4*float32(math.Cos(a)), ez+4*float32(math.Sin(a)), ex, ez)
			w.spawnTestBot(p, false, ne, c, enemy, level, x, z, i, cfg.DusmanHerSiniftan)
			ne++
		}
	}
	w.log.Info("test botları çağrıldı", "gm", p.Name, "dost", nf, "dusman", ne)
	buffs := "buff'sız"
	if w.botBuffsOn() {
		buffs = "buff'lı (SC + Şifacı)"
	}
	w.sendSystem(p, fmt.Sprintf("%d dost ve %d düşman test botu geldi (%d. seviye, +%d %d. seviye eşya, %s). "+
		"Puan yazılmaz. /bot sil ile kaldır, /bot dur ile dondur.", nf, ne, level, cfg.Arti, cfg.EsyaSeviyesi, buffs))
}

// botFrontSpot: düşmanların toplanacağı yer: GM'in dist metre önü. Orası kaya/göl ise ya da oraya ancak uzun bir
// dolambaçla varılıyorsa sırayla sağa-sola dönülerek kısa yoldan varılan bir yer aranır.
func (w *World) botFrontSpot(p *Player, h *gamedata.Harita, dist float32) (float32, float32) {
	for _, off := range []float64{0, 30, -30, 60, -60, 90, -90, 120, -120, 150, -150, 180} {
		for _, k := range []float32{1, 0.6} {
			yaw := (float64(p.Yaw) + off) * math.Pi / 180
			x, z := p.X+float32(math.Sin(yaw))*dist*k, p.Z+float32(math.Cos(yaw))*dist*k
			if !h.Contains(x, z) || !w.walkable(x, z) {
				continue
			}
			if h.Terrain == nil {
				return x, z
			}
			if pts, ok := h.Terrain.FindPath(p.X-h.OffX, p.Z, x-h.OffX, z, 20000); ok && pathLength(p.X-h.OffX, p.Z, pts) < dist*k*1.4 {
				return x, z
			}
		}
	}
	return p.X, p.Z
}

func pathLength(x, z float32, pts [][2]float32) float32 {
	var l float32
	for _, q := range pts {
		l += float32(math.Sqrt(float64(dist2(x, z, q[0], q[1]))))
		x, z = q[0], q[1]
	}
	return l
}

// botSpot: (x, z) haritada ve yürünebilir değilse yedek noktayı (fx, fz) kullanır.
func (w *World) botSpot(h *gamedata.Harita, x, z, fx, fz float32) (float32, float32) {
	if h.Contains(x, z) && w.walkable(x, z) {
		return x, z
	}
	return fx, fz
}

func botName(d *gamedata.Data, friendly bool, bb botBuild, i, of int) string {
	side := "Düşman"
	if friendly {
		side = "Dost"
	}
	name := side + " " + d.Classes[bb.class].Ad
	if bb.yol != "" {
		name = side + " " + buildName(d, bb)
	}
	if of > 1 {
		name += fmt.Sprintf(" %d", i+1)
	}
	return name
}

func (w *World) spawnTestBot(owner *Player, friendly bool, index int, class pb.CharacterClass, faction pb.Faction,
	level int32, x, z float32, i, of int) *Player {
	return w.spawnBuildBot(owner, friendly, index, botBuild{class: class}, faction, level, x, z, i, of)
}

// spawnBuildBot: spawnTestBot'un oyun tarzlı hali (bb.yol: "", botOkcu, botAtak).
func (w *World) spawnBuildBot(owner *Player, friendly bool, index int, bb botBuild, faction pb.Faction,
	level int32, x, z float32, i, of int) *Player {
	class := bb.class
	d := w.data
	cfg := d.Genel.GM.TestBotlari
	w.nextID++
	if w.nextID == 0 {
		w.nextID = 1
	}
	name := botName(d, friendly, bb, i, of)
	id := -int64(w.nextID) // gerçek karakterlerle (pozitif numaralar) karışmaz
	p := &Player{
		Entity: Entity{ID: w.nextID, Kind: KindPlayer, Name: name, Class: class, Faction: faction, Level: level,
			X: x, Z: z, Yaw: owner.Yaw, cell: -1},
		char:      &store.Character{ID: id, AccountID: id, Name: name, Class: int16(class), Faction: int16(faction), Level: level},
		clientVer: math.MaxInt32, // arazi ve geçit denetimleri tam uygulansın
		known:     make(map[uint32]uint32),
		lastSave:  time.Now(),
		lastMove:  time.Now(),
		cooldowns: make(map[string]time.Time),
		progress:  &Progress{},
		bot:       &testBot{owner: owner, friendly: friendly, index: index, yol: bb.yol},
	}
	if friendly {
		p.Yaw = owner.Yaw
	} else {
		p.Yaw = owner.Yaw + 180
	}
	w.outfitBot(p, cfg.EsyaSeviyesi, cfg.Arti)
	b := p.bot
	b.hpPotion, b.mpPotion = bestPotions(d)
	if cfg.Iksir > 0 && b.hpPotion != "" {
		p.inv.Add(d, b.hpPotion, cfg.Iksir)
	}
	// Mana iksiri herkese (Yavuz 20.12.2026: ana skill'ler azami MP'nin yüzdesini harcıyor, Savaşçı da mana içer).
	if cfg.Iksir > 0 && b.mpPotion != "" {
		p.inv.Add(d, b.mpPotion, cfg.Iksir)
	}
	if w.botBuffsOn() {
		for _, it := range d.ItemOrder {
			if it.IsBuffScroll() {
				p.inv.Add(d, it.Kod, 20)
			}
		}
	}
	if len(d.Binek.Order) > 0 { // ilk (en sıradan) binek
		b.mount = d.Binek.Order[0].Kod
		p.progress.Mounts = []string{b.mount}
	}
	w.recalc(p)
	p.HP, p.MP = p.MaxHP, p.dv.MaxMP
	w.botScrolls(p)

	w.players[p.ID] = p
	w.byName[strings.ToLower(name)] = p
	w.byChar[id] = p
	w.grid.Add(&p.Entity)
	w.testBots = append(w.testBots, p)
	return p
}

// outfitBot: botun sınıfına, seviyesine ve oyun tarzına göre serbest puanlarını dağıtır, eşyasını takar (en çok esyaSv.
// seviye, +arti) ve skill'lerini sıralar. Değerleri hesaplamaz (recalc).
func (w *World) outfitBot(p *Player, esyaSv int32, arti int) {
	d, class, level, b := w.data, p.Class, p.Level, p.bot
	p.alloc = gamedata.Stats{}
	// Serbest puanlar: üçte ikisi ana özelliğe (stat sınırına kadar), kalanı Dayanıklılık'a (o da sınıra kadar).
	free := d.FreePointsTotal(level)
	main := free * 2 / 3
	base := d.BaseStats(class, level)
	limit := d.Genel.Stat.Sinir
	mainStat := d.Classes[class].AnaOzellik
	if b.yol == botAtak {
		mainStat = "guc" // Atak Sağlıkçısı: Güç topuzu için
	}
	switch mainStat {
	case "guc":
		main = min(main, max(0, limit-base.Guc))
		p.alloc.Guc = main
	case "cev":
		main = min(main, max(0, limit-base.Cev))
		p.alloc.Cev = main
	default:
		main = min(main, max(0, limit-base.Zeka))
		p.alloc.Zeka = main
	}
	p.alloc.Day = min(free-main, max(0, limit-base.Day))
	p.inv = NewInventory(d.Genel.Envanter.YuvaSayisi)
	w.equipBotGear(p, esyaSv, arti, b.yol)
	b.skills = nil
	for _, sk := range d.SkillOrder {
		if sk.Class == class && sk.Seviye <= level {
			b.skills = append(b.skills, sk)
		}
	}
	// Güçlü vuruşlar önce denensin (çarpanı yüksek olan). Ana skill (saniyede bir basılan) en sona: başka skill
	// hazır değilken boşluğu o doldurur.
	slices.SortStableFunc(b.skills, func(a, c *gamedata.Skill) int {
		switch {
		case a.Ana != c.Ana:
			if c.Ana {
				return -1
			}
			return 1
		case a.Carpan > c.Carpan:
			return -1
		case a.Carpan < c.Carpan:
			return 1
		}
		return 0
	})
}

// equipBotGear: her yuvaya, sınıfın takabildiği, seviyesi lv'yi geçmeyen en iyi normal (nadir/unique/boss olmayan)
// eşyayı takar; yükseltilebilen türler +plus olur. Yüzük ve küpeden iki farklı taş seçilir.
//
// Silah tarza göre seçilir: Okçu yalnız yay, Atak Sağlıkçı yalnız Güç topuzu (normal Güç topuzu olmadığı için
// nadirler de: Grimmaul, Forgemaul), diğerleri yay dışındaki silahlar.
func (w *World) equipBotGear(p *Player, lv int32, plus int, yol string) {
	d := w.data
	if lv <= 0 {
		lv = p.Level
	}
	plus = min(max(plus, 0), d.Upgrade.EnYuksek)
	own := ownStats(d, p)
	for _, tur := range []string{"silah", "zirh", "kask", "eldiven", "cizme", "yuzuk", "kupe", "kemer", "kolye"} {
		var cands []*gamedata.Item
		for _, it := range d.ItemOrder {
			// Eşya seviyesi istenen kademeyi aşmasın; silah ve zırhta ayrıca botun kendi statı şartı karşılasın.
			fits := it.Seviye <= lv && it.MeetsStatReq(own)
			rare := it.Nadir
			if it.IsWeapon() {
				switch yol {
				case botOkcu:
					fits = fits && it.IsBow()
				case botAtak:
					fits, rare = fits && it.Req.Stat == "guc", false
				default:
					fits = fits && !it.IsBow()
				}
			}
			if it.Tur == tur && it.Slot != pb.EquipSlot_EQUIP_NONE && it.AllowedFor(p.Class) && fits &&
				!rare && !it.Unique && it.Kaynak == "" {
				cands = append(cands, it)
			}
		}
		if len(cands) == 0 {
			continue
		}
		slices.SortStableFunc(cands, func(a, b *gamedata.Item) int {
			if a.Seviye != b.Seviye {
				return int(b.Seviye - a.Seviye)
			}
			return int((b.Saldiri + b.Zirh) - (a.Saldiri + a.Zirh))
		})
		pl := 0
		if slices.Contains(d.Upgrade.Turler, tur) {
			pl = plus
		}
		for k, s := range gamedata.SlotsFor(cands[0].Slot) {
			it := cands[min(k, len(cands)-1)]
			if it.Seviye != cands[0].Seviye { // ikinci yüzük/küpe de aynı kademeden olsun
				it = cands[0]
			}
			p.inv.Equip[s], p.inv.EquipPlus[s] = it.Kod, pl
		}
	}
}

// bestPotions: en çok can ve en çok mana dolduran iksirler.
func bestPotions(d *gamedata.Data) (hp, mp string) {
	var bh, bm int32
	for _, it := range d.ItemOrder {
		if !it.IsPotion() {
			continue
		}
		if it.HP > bh {
			hp, bh = it.Kod, it.HP
		}
		if it.MP > bm {
			mp, bm = it.Kod, it.MP
		}
	}
	return
}

// removeTestBots: owner'ın (nil ise herkesin) botlarını kaldırır; kaç bot kalktığını döner.
func (w *World) removeTestBots(owner *Player) int {
	n := 0
	kept := w.testBots[:0]
	var gone []*Player
	for _, b := range w.testBots {
		if owner == nil || b.bot.owner == owner {
			gone = append(gone, b)
			continue
		}
		kept = append(kept, b)
	}
	w.testBots = kept
	for _, b := range gone {
		if w.players[b.ID] == b {
			w.removePlayer(b, "test botu kaldırıldı")
			n++
		}
	}
	return n
}

func (w *World) botStatus() string {
	if len(w.testBots) == 0 {
		return "Test botu yok. Çağırmak için PvP haritasında /bot yaz."
	}
	var sb strings.Builder
	sb.WriteString(fmt.Sprintf("%d test botu", len(w.testBots)))
	if w.botsPaused {
		sb.WriteString(" (donduruldu)")
	}
	for _, b := range w.testBots {
		state := fmt.Sprintf("%d/%d", b.HP, b.MaxHP)
		if b.Dead {
			state = "ölü"
		}
		sb.WriteString(fmt.Sprintf("\n%s: %s", b.Name, state))
	}
	return sb.String()
}

// ---- Yapay zekâ ----

// updateTestBots: her tick, dünya döngüsünden.
func (w *World) updateTestBots(now time.Time) {
	if len(w.testBots) == 0 {
		return
	}
	dt := 1 / float32(w.cfg.TickRate)
	for _, p := range w.testBots {
		if w.players[p.ID] != p {
			continue
		}
		w.botTick(p, now, dt)
	}
}

func (w *World) botTick(p *Player, now time.Time, dt float32) {
	b := p.bot
	cfg := w.data.Genel.GM.TestBotlari
	if p.Dead {
		wait := cfg.DirilmeSn
		if wait <= 0 {
			wait = 5
		}
		if !w.botsPaused && now.Sub(p.diedAt) > time.Duration(wait*float64(time.Second)) {
			w.handleRevive(p) // PvP haritasında ırkının kampında
			b.goal, b.path, b.enemy, b.stuck = nil, nil, 0, 0
		}
		return
	}
	if w.botsPaused {
		if p.Moving {
			w.handleMove(p, &pb.MoveRequest{Position: &pb.Vec2{X: p.X, Z: p.Z}, Yaw: p.Yaw})
		}
		return
	}
	w.botPotions(p, now)
	if !now.Before(b.nextThink) {
		w.botScrolls(p)
		b.nextThink = now.Add(botThinkEvery)
		w.botThink(p, now)
		// Kilit düşünme aralığından önce bitecekse hemen ardından düşün: seri basan oyuncu gibi, vuruş kaybetmeden.
		if p.gcdUntil.After(now) && p.gcdUntil.Before(b.nextThink) {
			b.nextThink = p.gcdUntil
		}
	}
	w.botMove(p, now, dt)
}

func (w *World) botPotions(p *Player, now time.Time) {
	if now.Before(p.potionUntil) {
		return
	}
	b := p.bot
	use := func(id string) {
		for i, s := range p.inv.Slots {
			if s.ID == id && s.Count > 0 {
				w.drinkPotion(p, i, w.data.Items[id])
				return
			}
		}
	}
	switch {
	case p.MaxHP > 0 && float64(p.HP) < float64(p.MaxHP)*botPotionBelow && b.hpPotion != "":
		use(b.hpPotion)
	case p.dv.MaxMP > 0 && float64(p.MP) < float64(p.dv.MaxMP)*0.25 && b.mpPotion != "":
		use(b.mpPotion)
	}
}

// botBuffsOn: botlar SC okur ve Şifacı botu buff verir mi (/bot buffli|buffsuz, yoksa genel.yaml).
func (w *World) botBuffsOn() bool {
	if w.botBuffs != nil {
		return *w.botBuffs
	}
	return w.data.Genel.GM.TestBotlari.Buff
}

// botScrolls: üstünde olmayan tipin SC'sini okur (çantada varsa).
func (w *World) botScrolls(p *Player) {
	if p.Dead || p.bot.noBuff {
		return
	}
	now := time.Now()
	for i, s := range p.inv.Slots {
		it := w.data.Items[s.ID]
		if it == nil || !it.IsBuffScroll() || s.Count <= 0 || p.fx.buffSum(gamedata.BuffGroup(it.Buff), now) > 0 {
			continue
		}
		w.useBuffScroll(p, i, it)
	}
}

// skillReady: bot bu skill'i şimdi kullanabilir mi (sunucu yine de denetler).
func (w *World) skillReady(p *Player, sk *gamedata.Skill, now time.Time) bool {
	return p.Level >= sk.Seviye && p.MP >= w.skillMPNeed(p, sk) && !now.Before(p.gcdUntil) && !now.Before(p.cooldowns[sk.Kod]) &&
		sk.WeaponOK(w.activeWeapon(p)) && ownStats(w.data, p).Zeka >= w.data.Genel.Sifa.IntReq(sk, p.Level)
}

func (w *World) skillRange(p *Player, sk *gamedata.Skill) float32 {
	r := sk.Menzil
	if r <= 0 {
		r = w.data.Classes[p.Class].Menzil
	}
	return float32(r)
}

func (w *World) castBot(p *Player, sk *gamedata.Skill, target uint32, pt *pb.Vec2) {
	w.handleUseSkill(p, &pb.UseSkillRequest{SkillId: sk.Kod, TargetId: target, Point: pt})
}

// botThink: hedef seçer, skill kullanır, nereye yürüyeceğine karar verir.
func (w *World) botThink(p *Player, now time.Time) {
	b := p.bot
	h := w.pvpMap(p.X, p.Z)
	if h == nil {
		b.goal = nil
		return
	}
	stunned := p.fx.stunned(now) || p.fx.rooted(now)

	// Kontrol altındaysa kendini kurtaran skill (Demir İrade, Arındırma).
	if stunned {
		for _, sk := range b.skills {
			if sk.Temizle && sk.TargetKind() == "kendi" && w.skillReady(p, sk, now) {
				w.castBot(p, sk, p.ID, nil)
				return
			}
		}
	}

	// Sağlıkçı: önce dostları.
	if w.botSupport(p, h, now) {
		return
	}

	enemy := w.botPickEnemy(p, h, now)
	if enemy == nil {
		b.enemy = 0
		if p.target != 0 && w.castleGateByID(p, p.target) == nil {
			w.handleAttack(p, &pb.AttackRequest{TargetId: 0})
		}
		if p.castle != nil {
			w.castleBotGoal(p)
		} else {
			w.botIdleGoal(p, h)
		}
		return
	}
	b.enemy = enemy.ID
	if p.target != enemy.ID {
		w.handleAttack(p, &pb.AttackRequest{TargetId: enemy.ID})
	}
	d := float32(math.Sqrt(float64(dist2(p.X, p.Z, enemy.X, enemy.Z))))
	reach := float32(w.meleeRange(p)) // Güç topuzlu Sağlıkçı yakına girer
	if b.kacan && !stunned && w.botKite(p, enemy, d, reach, now) {
		return
	}

	// Okçu: düşman yaklaştıysa önce Kaçış Atışı.
	if !stunned && b.yol == botOkcu && d < botKiteBelow {
		for _, sk := range b.skills {
			if sk.Hareket == "geri" && sk.Tur == gamedata.SkillDamage && w.skillReady(p, sk, now) {
				w.castBot(p, sk, enemy.ID, nil)
				return
			}
		}
	}
	// Skill: ilk uygun olan.
	if !stunned {
		for _, sk := range b.skills {
			if !w.skillReady(p, sk, now) {
				continue
			}
			switch sk.Tur {
			case gamedata.SkillDamage, gamedata.SkillDebuff:
				if sk.BuffBozma && !enemy.fx.canPause(now) {
					continue // etkisiz bırakılacak can/defans buff'ı yok
				}
				if sk.Hareket == "geri" && d > botKiteBelow {
					continue // Kaçış Atışı: yalnız düşman yaklaşınca
				}
				if w.kosarkenOlmaz(p, sk, now) {
					continue // koşarken ok ve büyü atılmaz: önce dur
				}
				r := w.skillRange(p, sk) + float32(w.data.Genel.Dovus.MenzilPayi)
				switch {
				case sk.Alan == gamedata.AreaGround:
					if d <= r {
						w.castBot(p, sk, enemy.ID, &pb.Vec2{X: enemy.X, Z: enemy.Z})
						return
					}
				case sk.Alan == gamedata.AreaAroundSelf && sk.Hareket == "":
					if d <= float32(sk.Yaricap) {
						w.castBot(p, sk, enemy.ID, nil)
						return
					}
				default:
					if d <= r {
						w.castBot(p, sk, enemy.ID, nil)
						return
					}
				}
			case gamedata.SkillBuff:
				if sk.Temizle || d > 20 || slices.ContainsFunc(sk.Etkiler, func(e gamedata.SkillEffect) bool {
					return e.Tur == gamedata.FxInvisible || gamedata.BuffGroup(e.Tur) != "" // Can/Defans buff'ı botSupport'ta
				}) {
					continue
				}
				if slices.ContainsFunc(sk.Etkiler, func(e gamedata.SkillEffect) bool { return p.fx.has(e.Tur, now) }) {
					continue // etkisi zaten üstünde
				}
				w.castBot(p, sk, p.ID, nil)
				return
			}
		}
	}

	// Menzile gir; menzildeyse dur ve düşmana dön. Dost botlar düşmana ancak uzun bir dolambaçla (kaya yığını,
	// göl) varılıyorsa peşine düşmez, yerinde bekler: iki taraf engelin çevresinde birbirini kovalayıp dönmesin.
	// Okçu yaklaşan düşmandan yürüyerek kaçmaz: koşarken ok atılamadığı için (yay.durma_suresi) durup vurur,
	// arayı yalnız Kaçış Atışı ile açar (yukarıda).
	if b.friendly && p.castle == nil && d > reach && b.path != nil && b.pathLen > 2*d+10 {
		b.goal = nil
	} else if b.kacan && b.yol != botOkcu && d < reach*0.6 && reach >= 8 && float32(w.meleeRange(enemy)) <= 4 {
		return // botKite kaçış yönünü verdi
	} else if d > reach*0.9 {
		keep := max(reach*0.6, 1.2)
		if b.yol == botOkcu {
			keep = reach * 0.8
		}
		dx, dz := p.X-enemy.X, p.Z-enemy.Z
		l := max(d, 0.01)
		b.goal = &[2]float32{enemy.X + dx/l*keep, enemy.Z + dz/l*keep}
	} else {
		b.goal = nil
		if yaw := yawDeg(enemy.X-p.X, enemy.Z-p.Z); yaw != p.Yaw {
			w.handleMove(p, &pb.MoveRequest{Position: &pb.Vec2{X: p.X, Z: p.Z}, Yaw: yaw})
		}
	}
}

// botKite: uzaktan vuran (Büyücü, Şifa Sağlıkçı) iyi oynayan oyuncu gibi yakın dövüşçüden uzaklaşır: menzilinin
// yarısından yakındaysa ters yöne koşar, dibine girildiyse Işınlanma kullanır.
// Skill'i yine botThink atar; yalnız Işınlanma kullandıysa true.
func (w *World) botKite(p, enemy *Player, d, reach float32, now time.Time) bool {
	if p.bot.yol == botOkcu || float32(w.meleeRange(enemy)) > 4 || reach < 8 || d > reach*0.6 {
		return false
	}
	dx, dz := p.X-enemy.X, p.Z-enemy.Z
	l := max(d, 0.01)
	dx, dz = dx/l, dz/l
	if d < 5 {
		for _, sk := range p.bot.skills {
			if sk.Hareket == "ileri" && w.skillReady(p, sk, now) {
				p.Yaw = yawDeg(dx, dz)
				w.castBot(p, sk, p.ID, nil)
				return true
			}
		}
	}
	if dur := w.data.Genel.Dovus.BuyucuDurmaSuresi; p.Class == pb.CharacterClass_CLASS_MAGE && dur > 0 &&
		p.gcdUntil.Sub(now).Seconds() < dur {
		p.bot.goal = nil // Büyücü koşarken büyü atamaz: kilit biterken durur, atınca yine koşar
		return false
	}
	p.bot.goal = &[2]float32{p.X + dx*8, p.Z + dz*8}
	return false
}

// botSupport: iyileştirme ve diriltme skill'i olan bot için dostlarına bakar. Bir şey yaptıysa true.
func (w *World) botSupport(p *Player, h *gamedata.Harita, now time.Time) bool {
	b := p.bot
	var heal, revive []*gamedata.Skill
	for _, sk := range b.skills {
		switch sk.Tur {
		case gamedata.SkillHeal:
			heal = append(heal, sk)
		case gamedata.SkillRevive:
			revive = append(revive, sk)
		}
	}
	if len(heal) == 0 && len(revive) == 0 {
		return w.botBuffAllies(p, h, now)
	}
	if p.fx.stunned(now) || p.fx.has(gamedata.FxSilence, now) {
		return false
	}
	var hurt, dead *Player
	worst := botHealBelow
	for _, op := range w.players {
		if !ally(op, p) || !h.Contains(op.X, op.Z) || !within(p.X, p.Z, op.X, op.Z, 30) {
			continue
		}
		if op.Dead {
			if op != p && dead == nil {
				dead = op
			}
			continue
		}
		if r := float64(op.HP) / float64(max(op.MaxHP, 1)); r < worst {
			hurt, worst = op, r
		}
	}
	for _, sk := range revive {
		if dead != nil && w.skillReady(p, sk, now) && now.Sub(dead.diedAt) < time.Duration(sk.DiriltmeSuresi*float64(time.Second)) &&
			within(p.X, p.Z, dead.X, dead.Z, w.skillRange(p, sk)) {
			w.castBot(p, sk, dead.ID, nil)
			return true
		}
	}
	if hurt == nil {
		return w.botBuffAllies(p, h, now)
	}
	for _, sk := range heal {
		if !w.skillReady(p, sk, now) {
			continue
		}
		if sk.Alan == gamedata.AreaSingle {
			if within(p.X, p.Z, hurt.X, hurt.Z, w.skillRange(p, sk)) {
				w.castBot(p, sk, hurt.ID, nil)
				return true
			}
			continue
		}
		if within(p.X, p.Z, hurt.X, hurt.Z, float32(sk.Yaricap)) {
			w.castBot(p, sk, hurt.ID, nil)
			return true
		}
	}
	// İyileştirme hazır ama yaralı uzakta: ona doğru git.
	for _, sk := range heal {
		if w.skillReady(p, sk, now) && !within(p.X, p.Z, hurt.X, hurt.Z, w.skillRange(p, sk)*0.8) {
			b.goal = &[2]float32{hurt.X, hurt.Z}
			return true
		}
	}
	return false
}

// botBuffAllies: buff'lı modda Şifacı botu, Can ya da Defans buff'ı olmayan dostuna (kendisi dahil) Kutsama ve
// Koruma Duası verir. Bir şey yaptıysa true.
func (w *World) botBuffAllies(p *Player, h *gamedata.Harita, now time.Time) bool {
	if !w.botBuffsOn() || p.bot.noBuff || p.fx.stunned(now) || p.fx.has(gamedata.FxSilence, now) {
		return false
	}
	for _, sk := range p.bot.skills {
		if sk.Tur != gamedata.SkillBuff || len(sk.Etkiler) == 0 || !w.skillReady(p, sk, now) {
			continue
		}
		g := gamedata.BuffGroup(sk.Etkiler[0].Tur)
		if g == "" {
			continue
		}
		rng := w.skillRange(p, sk)
		for _, op := range w.players {
			if op.Dead || !ally(op, p) || !h.Contains(op.X, op.Z) || !within(p.X, p.Z, op.X, op.Z, rng) ||
				op.fx.buffSum(g, now) >= w.data.Genel.Buff.Value(sk.Etkiler[0].Tur) || op.fx.buffLocked(sk.Etkiler[0].Tur, now) ||
				op.fx.pausedLeft(sk.Etkiler[0].Tur, now) > 0 {
				continue
			}
			w.castBot(p, sk, op.ID, nil)
			return true
		}
	}
	return false
}

// botPickEnemy: kovaladığı düşman hâlâ geçerliyse o, değilse görüş içindeki en yakın öbür ırk oyuncusu.
func (w *World) botPickEnemy(p *Player, h *gamedata.Harita, now time.Time) *Player {
	b := p.bot
	view := float32(w.data.Genel.GM.TestBotlari.Gorus)
	if view <= 0 {
		view = 50
	}
	if cur := w.players[b.enemy]; cur != nil && w.canHurtPlayer(p, cur, now) && (p.castle == nil || w.castleBotSees(p, cur)) && within(p.X, p.Z, cur.X, cur.Z, view*1.3) {
		return cur
	}
	var best *Player
	bestD := view * view
	for _, op := range w.players {
		if ally(op, p) || (p.castle != nil && !w.castleBotSees(p, op)) || !w.canHurtPlayer(p, op, now) {
			continue
		}
		if d := dist2(p.X, p.Z, op.X, op.Z); d < bestD {
			best, bestD = op, d
		}
	}
	return best
}

// botIdleGoal: düşman yokken dostlar GM'in yanında durur, düşmanlar GM'e doğru yürür (savaşı aramaya).
func (w *World) botIdleGoal(p *Player, h *gamedata.Harita) {
	b := p.bot
	o := b.owner
	if o == nil || w.players[o.ID] != o || !h.Contains(o.X, o.Z) {
		b.goal = nil
		return
	}
	// Düşmanlar GM'in 8 m çevresine (GM ölüyse üstüne yığılmasınlar), dostlar 3 m çevresine.
	ring, n := float32(3), 4
	if !b.friendly {
		ring, n = 8, 8
	}
	if within(p.X, p.Z, o.X, o.Z, max(botFollowDist, ring+2)) {
		b.goal = nil
	} else {
		a := float64(b.index)/float64(n)*2*math.Pi + math.Pi/4
		b.goal = &[2]float32{o.X + ring*float32(math.Cos(a)), o.Z + ring*float32(math.Sin(a))}
	}
	// Uzun yol (kamptan dönüş): bineğe bin. Saldırınca ya da vurulunca sunucu kendisi indirir.
	if b.goal != nil && p.Mount == "" && b.mount != "" && !within(p.X, p.Z, b.goal[0], b.goal[1], botMountDist) {
		w.handleMountToggle(p, &pb.MountToggleRequest{MountId: b.mount})
	}
}

// botMove: goal'e doğru bir tick'lik adım atar (gerekirse araziyi dolaşan yol hesaplar).
func (w *World) botMove(p *Player, now time.Time, dt float32) {
	b := p.bot
	if x, z, ok := w.kacis(p, now); ok { // boss'un kırmızı alanından çık
		b.goal = &[2]float32{x, z}
		b.path, b.pathGoal, b.pathAt = [][2]float32{{x, z}}, *b.goal, now
	}
	if b.goal == nil || p.fx.rooted(now) {
		if p.Moving {
			w.handleMove(p, &pb.MoveRequest{Position: &pb.Vec2{X: p.X, Z: p.Z}, Yaw: p.Yaw})
		}
		return
	}
	g := *b.goal
	if within(p.X, p.Z, g[0], g[1], 0.6) {
		b.goal, b.path = nil, nil
		if p.Moving {
			w.handleMove(p, &pb.MoveRequest{Position: &pb.Vec2{X: p.X, Z: p.Z}, Yaw: p.Yaw})
		}
		return
	}
	h := w.data.MapAt(p.X, p.Z)
	if b.path == nil || !within(b.pathGoal[0], b.pathGoal[1], g[0], g[1], 4) || now.Sub(b.pathAt) > botPathEvery || b.stuck > 3 {
		b.path, b.pathGoal, b.pathAt = nil, g, now
		if h != nil && h.Terrain != nil {
			if pts, ok := h.Terrain.FindPath(p.X-h.OffX, p.Z, g[0]-h.OffX, g[1], 40000); ok {
				for _, q := range pts {
					b.path = append(b.path, [2]float32{q[0] + h.OffX, q[1]})
				}
			}
		}
		if b.path == nil {
			b.path = [][2]float32{g}
		}
		b.pathLen = pathLength(p.X, p.Z, b.path)
		if b.stuck > 3 {
			b.stuck = 0
		}
	}
	for len(b.path) > 1 && within(p.X, p.Z, b.path[0][0], b.path[0][1], 0.6) {
		b.path = b.path[1:]
	}
	wp := b.path[0]
	dx, dz := wp[0]-p.X, wp[1]-p.Z
	d := float32(math.Sqrt(float64(dx*dx + dz*dz)))
	// Sunucu hızı son harekete göre geçen süreyle denetler (handleMove); adım da ona göre.
	el := min(float32(now.Sub(p.lastMove).Seconds()), 2*dt)
	step := min(w.cfg.MoveSpeed*w.speedMul(p, now)*el*0.95, d)
	if d < 0.01 {
		return
	}
	nx, nz := p.X+dx/d*step, p.Z+dz/d*step
	ox, oz := p.X, p.Z
	w.handleMove(p, &pb.MoveRequest{Position: &pb.Vec2{X: nx, Z: nz}, Yaw: yawDeg(dx, dz), Moving: true})
	if p.X == ox && p.Z == oz {
		b.stuck++         // sunucu geri çekti (hız, arazi): yolu yeniden hesapla
		if b.stuck > 20 { // uzun süre kıpırdayamadı: en yakın açık yere çık
			x, z := w.unstuck(p.X, p.Z)
			w.teleport(p, x, z)
			b.stuck, b.path = 0, nil
		}
	} else {
		b.stuck = 0
	}
}
