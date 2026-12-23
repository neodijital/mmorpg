package game

// Klan Kale Savaşı'nın kendisi (kurallar etkinlikler.yaml → kale; kayıt ve kasa castle.go). Dostluk ırka değil klana
// bağlıdır: savaştaki oyuncunun Player.castle'ı dolu olur, aynı castleSide dost, farklısı düşmandır (ally).
//
// Taht ve kuleler Sınır Savaşı bayrağı gibi ele geçirilir. Tahtı tutan klan iç avluda, öbürleri kampta dirilir; taht
// el değiştirince yeni sahip iç avluya, eskisi onun boşalan kampına geçer. Kendi kampında ya da iç avluda olan
// vuruşamaz, başkasınınkine kimse giremez.

import (
	"cmp"
	"fmt"
	"math"
	"slices"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
	"mmo/internal/store"
)

const castleGateTypeID = "kale_kapisi"

const castleInner = 0 // castleSide.base: iç avlu (1..3: kamp)

// castleSide: savaştaki bir klan.
type castleSide struct {
	id     int32 // 1..4 (istemcide renk)
	clan   *Clan
	name   string
	entry  *castleClan
	base   int
	points int64
	throne int // tahtı tuttuğu toplam saniye (beraberlikte bakılır)
	in     int // savaş alanındaki kişi (her saniye sayılır)
}

// castlePoint: ele geçirilen yer (taht ya da kule).
type castlePoint struct {
	pos       [2]float32
	r         float32
	need      int // saniye
	owner     *castleSide
	capBy     *castleSide
	capSec    int
	contested bool
	held      bool // sahibinden biri dairede
}

type castleGate struct {
	ent    *Entity
	pos, n [2]float32 // ortası ve dışa bakan yönü
}

// castleFighter: savaşa en az bir kez girmiş karakterin kaydı (kopsa da kalır).
type castleFighter struct {
	side          *castleSide
	active        int       // kamp dışında geçen saniye
	left          time.Time // savaştan çıktığı an (içerideyse sıfır)
	kills, deaths int
}

type castleWar struct {
	sides    []*castleSide
	throne   castlePoint
	towers   []castlePoint
	gates    []*castleGate
	fighters map[int64]*castleFighter
	start    time.Time
	tickSec  int
	doubled  bool
	reserve  bool // yedek girişi duyuruldu
	test     bool // GM denemesi: kaleye, kayıtlara ve ödüllere dokunmaz
}

func (g *castleGate) open() bool { return g.ent.HP <= 0 }

// ally: a ile b dost mu. Kale Savaşı'nda klana, başka her yerde ırka bakılır.
func ally(a, b *Player) bool {
	if a.castle != nil || b.castle != nil {
		return a.castle == b.castle
	}
	return a.Faction == b.Faction
}

// updateCastle: saniyede bir (updateEvents).
func (w *World) updateCastle(ev *eventRun, now time.Time) {
	k := &ev.cfg.Kale
	w.setupCastle(ev, now)
	switch ev.phase {
	case evIdle:
		if ev.testSoon && len(w.players) > 0 {
			ev.testSoon, ev.next = false, now.Add(time.Duration(eventTestDelay())*time.Second)
		}
		if ev.next.IsZero() {
			return
		}
		if w.castle.Kesin && !w.castle.Savas.Equal(ev.next) { // savaşın saati değişti (veri ya da GM)
			w.castle.Savas = ev.next
		}
		if !w.castle.Kesin && !now.Before(w.castleRegClose(ev)) {
			w.closeCastleReg(ev, now)
			return
		}
		if w.castle.Kesin && !now.Before(ev.next.Add(-k.Dk(k.GirisDk))) {
			w.openCastle(ev, now)
		}
	case evInvite:
		w.pruneEvent(ev)
		if now.Before(ev.next) {
			w.sendCastleStates(ev, now)
			return
		}
		w.startCastle(ev, now)
	case evRunning:
		w.pruneEvent(ev)
		if w.runCastle(ev, now) || !now.Before(ev.endAt) {
			w.endCastle(ev, now)
			return
		}
		w.sendCastleStates(ev, now)
	}
}

// openCastle: giriş açıldı; kaleyi kurar ve kadroları çağırır.
func (w *World) openCastle(ev *eventRun, now time.Time) {
	var clans []*Clan
	var entries []*castleClan
	owner := -1
	for _, e := range w.castle.Kayitli {
		c := w.clans[e.Klan]
		if c == nil {
			continue
		}
		if e.Klan == w.castle.Sahip && !w.castleSeriesBreak(ev) {
			owner = len(clans)
		}
		clans, entries = append(clans, c), append(entries, e)
	}
	w.openCastleWar(ev, clans, entries, owner, false)
	inv := &pb.Envelope{Payload: &pb.Envelope_EventInvite{EventInvite: &pb.EventInvite{
		EventId: ev.cfg.Kod, Name: ev.cfg.Ad, Description: "Klanın seni bekliyor: Taht Vadisi'ne gir.", MapName: ev.cfg.Map.Ad,
		AcceptUntilMs: ev.next.UnixMilli(), DurationMin: int32(ev.cfg.SureDk)}}}
	for _, s := range ev.castle.sides {
		for _, id := range s.entry.Asil {
			if p := w.byChar[id]; p != nil && p.conn != nil && p.clientVer >= castleMinClient && p.event == nil {
				p.conn.Send(inv)
			}
		}
		w.clanNotice(s.clan, fmt.Sprintf("Kale Savaşı girişi açıldı! Savaş %s'de başlıyor (Etkinlikler → Kale Savaşı).", ev.next.In(istanbul).Format("15:04")))
	}
	w.log.Info("kale savaşı girişi açıldı", "klan", len(ev.castle.sides))
}

// openCastleWar: savaşı kurar: klanların yerleri, kapılar ve kuleler. owner: iç avluda başlayan klanın sırası (-1: yok).
func (w *World) openCastleWar(ev *eventRun, clans []*Clan, entries []*castleClan, owner int, test bool) {
	k := &ev.cfg.Kale
	cw := &castleWar{fighters: map[int64]*castleFighter{}, start: ev.next, test: test}
	camps := []int{1, 2, 3}[:len(k.Kamplar)]
	w.rng.Shuffle(len(camps), func(i, j int) { camps[i], camps[j] = camps[j], camps[i] })
	for i, c := range clans {
		s := &castleSide{id: int32(i + 1), clan: c, name: c.name, entry: entries[i]}
		if i == owner {
			s.base = castleInner
			cw.throne.owner = s
		} else {
			s.base = camps[0]
			camps = camps[1:]
		}
		cw.sides = append(cw.sides, s)
	}
	cw.throne.pos, cw.throne.r, cw.throne.need = k.Orta, k.TahtYaricap, k.TahtSn
	for _, t := range k.Kuleler {
		cw.towers = append(cw.towers, castlePoint{pos: t, r: k.KuleYaricap, need: k.KuleSn})
	}
	for i, g := range k.Kapilar {
		w.nextID++
		e := &Entity{ID: w.nextID, Kind: KindNPC, Name: "Kale Kapısı", TypeID: castleGateTypeID, X: g[0], Z: g[1],
			Yaw: 90 - k.KapiAcilari[i], HP: k.KapiCani, MaxHP: k.KapiCani, Level: 1, cell: -1}
		w.npcs[e.ID] = e
		w.grid.Add(e)
		a := float64(k.KapiAcilari[i]) * math.Pi / 180
		cw.gates = append(cw.gates, &castleGate{ent: e, pos: g, n: [2]float32{float32(math.Cos(a)), float32(math.Sin(a))}})
	}
	ev.castle = cw
	ev.phase = evInvite
	ev.inviteUntil = ev.next
	ev.endAt = ev.next.Add(k.Dk(ev.cfg.SureDk))
}

// castleEnterCheck: oyuncu şimdi savaşa giremiyorsa nedeni.
func (w *World) castleEnterCheck(p *Player, ev *eventRun, now time.Time) string {
	k := &ev.cfg.Kale
	cw := ev.castle
	if cw == nil || ev.phase == evIdle {
		return fmt.Sprintf("Giriş savaştan %d dakika önce açılır.", k.GirisDk)
	}
	s := cw.sideOf(p.char.ID)
	switch {
	case s == nil:
		return "Bu savaşın kadrosunda değilsin."
	case p.castle != nil:
		return "Zaten savaştasın."
	case w.clanOf(p) != s.clan && !cw.test:
		return "Savaşan klandan ayrıldın."
	case p.event != nil || p.duel != nil:
		return "Önce içinde olduğun etkinlikten çık."
	case p.Dead:
		return "Ölüyken giremezsin."
	case p.Level < ev.cfg.MinSeviye:
		return fmt.Sprintf("En az %d. seviye olmalısın.", ev.cfg.MinSeviye)
	}
	asil := slices.Contains(s.entry.Asil, p.char.ID)
	wait := k.Sn(k.YedekGecSn)
	if !asil && now.Before(cw.start.Add(wait)) {
		return fmt.Sprintf("Yedekler savaş başladıktan %d dakika sonra, boş kalan yerlere girer.", k.YedekGecSn/60)
	}
	n := 0
	for id, f := range cw.fighters {
		if f.side == s && id != p.char.ID && (f.left.IsZero() || (!asil && now.Sub(f.left) < wait)) {
			n++ // yeni kopan asilin yeri bir süre ona ayrılır
		}
	}
	if n >= k.Asil {
		return "Klanının yerleri dolu."
	}
	return ""
}

func (cw *castleWar) sideOf(charID int64) *castleSide {
	for _, s := range cw.sides {
		if slices.Contains(s.entry.Asil, charID) || slices.Contains(s.entry.Yedek, charID) {
			return s
		}
	}
	return nil
}

func (w *World) handleCastleEnter(p *Player) {
	ev := w.castleEvent()
	if ev == nil {
		return
	}
	now := time.Now()
	if p.clientVer < castleMinClient {
		w.sendSystem(p, "Kale Savaşı için oyunu güncellemelisin.")
		return
	}
	if why := w.castleEnterCheck(p, ev, now); why != "" {
		w.sendCastleInfo(p, why)
		return
	}
	w.enterCastle(p, ev, ev.castle.sideOf(p.char.ID), now)
}

func (w *World) enterCastle(p *Player, ev *eventRun, s *castleSide, now time.Time) {
	cw := ev.castle
	// Parti yalnız kendi klanından olabilir.
	if pt := w.partyOf(p); pt != nil {
		for _, id := range pt.members {
			if w.clanByChar[id] != s.clan && !cw.test {
				w.leaveParty(pt, p.char.ID, p.Name+" Kale Savaşı'na girdi.")
				break
			}
		}
	}
	f := cw.fighters[p.char.ID]
	if f == nil {
		f = &castleFighter{side: s}
		cw.fighters[p.char.ID] = f
	}
	f.left = time.Time{}
	x, z := w.castleSpot(ev, s)
	p.castle = s
	w.enterEvent(p, ev, x, z)
	p.Team, p.lookDirty = s.id, true
	w.sendCastleStates(ev, now) // rakipler görünmeden önce klanların adı ve rengi bilinsin
	// Kendi parşömenleri savaş boyunca kenarda durur, çıkınca kalan süresiyle geri gelir.
	p.castleFx = nil
	for _, e := range p.fx.list {
		if gamedata.BuffGroup(e.kind) != "" && now.Before(e.until) {
			p.castleFx = append(p.castleFx, castleFx{e, e.until.Sub(now)})
		}
	}
	p.fx = effects{}
	w.castleFresh(p, ev, now)
	w.sendNews(p, fmt.Sprintf("Taht Vadisi'ndesin. %s için savaşıyorsun: tahtı ve kuleleri tutun.", s.name))
}

type castleFx struct {
	e    effect
	left time.Duration
}

// castleFresh: her doğuşta herkes aynı: dolu can ve mana, aynı Can ve Defans buff'ı.
func (w *World) castleFresh(p *Player, ev *eventRun, now time.Time) {
	left := max(ev.endAt.Sub(now), time.Minute).Seconds()
	for _, t := range []string{gamedata.FxScCan, gamedata.FxScDefans} {
		p.fx.addBuff(effect{kind: t, until: now.Add(time.Duration(left * float64(time.Second))), value: w.data.Genel.Buff.Value(t), source: p.ID}, now)
	}
	syncFx(&p.Entity, &p.fx, now)
	w.recalc(p)
	p.HP, p.MP = p.MaxHP, p.dv.MaxMP
	p.hpDirty, p.stateDirty, p.lookDirty = true, true, true
}

// castleLeave: oyuncu savaştan çıktı (kopma, şehre dönme, bitiş). pruneEvent ve finishEvent'ten.
func (w *World) castleLeave(p *Player, now time.Time) {
	if p.castle == nil {
		return
	}
	if ev := w.castleEvent(); ev != nil && ev.castle != nil {
		if f := ev.castle.fighters[p.char.ID]; f != nil {
			f.left = now
		}
	}
	p.castle = nil
	p.Team, p.lookDirty = 0, true
	p.target = 0
	p.pvpFight = pvpFight{}
	p.fx = effects{}
	for _, s := range p.castleFx {
		s.e.until, s.e.paused = now.Add(s.left), time.Time{}
		p.fx.addBuff(s.e, now)
	}
	p.castleFx = nil
	syncFx(&p.Entity, &p.fx, now)
	w.recalc(p)
	if p.Dead {
		p.Dead = false
		p.HP = p.MaxHP
	}
	p.HP = min(p.HP, p.MaxHP)
	p.hpDirty, p.stateDirty, p.dirty = true, true, true
	if p.conn != nil && p.clientVer >= castleMinClient {
		p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_CastleState{CastleState: &pb.CastleState{}}})
	}
}

// ---- Yerleşim ----

// castleSpot: klanın dirildiği yer: iç avlu ya da kampı.
func (w *World) castleSpot(ev *eventRun, s *castleSide) (float32, float32) {
	k := &ev.cfg.Kale
	if s.base == castleInner {
		return k.Orta[0] + float32(w.rng.Float64()*12-6), k.Orta[1] + k.IcAvlu[3] - 6 - float32(w.rng.Float64()*5)
	}
	c := k.Kamplar[s.base-1]
	a, r := w.rng.Float64()*2*math.Pi, w.rng.Float64()*6
	return c[0] + float32(math.Cos(a)*r), c[1] + float32(math.Sin(a)*r)
}

// inBase: (x, z) base numaralı güvenli yerin içinde mi.
func inBase(k *gamedata.KaleKurali, base int, x, z float32) bool {
	if base == castleInner {
		dx, dz := x-k.Orta[0], z-k.Orta[1]
		return dx >= k.IcAvlu[0] && dz >= k.IcAvlu[1] && dx <= k.IcAvlu[2] && dz <= k.IcAvlu[3]
	}
	c := k.Kamplar[base-1]
	return within(x, z, c[0], c[1], k.KampYaricap)
}

// castleSafe: oyuncu kendi güvenli yerinde mi (orada vurmaz, vurulmaz).
func castleSafe(p *Player) bool {
	return inBase(&p.event.cfg.Kale, p.castle.base, p.X, p.Z)
}

// castleFight: savaşta a, b'ye vurabilir mi (ölü/görünmez denetimleri canHurtPlayer'da).
func castleFight(a, b *Player) bool {
	return a.castle != nil && b.castle != nil && a.castle != b.castle && a.event != nil && a.event == b.event &&
		a.event.phase == evRunning && !castleSafe(a) && !castleSafe(b)
}

// castleAllows: kapalı kapıdan geçilmez (tahtı tutan klan geçer), başka klanın kampına ve iç avlusuna girilmez,
// savaş başlamadan kendi güvenli yerinden çıkılmaz.
func (w *World) castleAllows(p *Player, nx, nz float32) bool {
	if p.castle == nil || p.event == nil || p.event.castle == nil {
		return true
	}
	ev := p.event
	k := &ev.cfg.Kale
	if ev.phase == evInvite && inBase(k, p.castle.base, p.X, p.Z) && !inBase(k, p.castle.base, nx, nz) {
		return false
	}
	for _, s := range ev.castle.sides {
		if s != p.castle && inBase(k, s.base, nx, nz) && !inBase(k, s.base, p.X, p.Z) {
			return false
		}
	}
	if ev.castle.throne.owner == p.castle {
		return true
	}
	for _, g := range ev.castle.gates {
		if !g.open() && gateCrossed(g, k.KapiYari, p.X, p.Z, nx, nz) {
			return false
		}
	}
	return true
}

func gateCrossed(g *castleGate, half, x0, z0, x1, z1 float32) bool {
	d0 := (x0-g.pos[0])*g.n[0] + (z0-g.pos[1])*g.n[1]
	d1 := (x1-g.pos[0])*g.n[0] + (z1-g.pos[1])*g.n[1]
	if (d0 >= 0) == (d1 >= 0) {
		return false
	}
	t := d0 / (d0 - d1)
	mx, mz := x0+(x1-x0)*t-g.pos[0], z0+(z1-z0)*t-g.pos[1]
	return float32(math.Abs(float64(mx*g.n[1]-mz*g.n[0]))) <= half
}

// ---- Kapılar ----

// castleGateByID: p'nin vurabileceği kapı (kapalı, tahtı tutan klandan değil, savaş sürüyor).
func (w *World) castleGateByID(p *Player, id uint32) *castleGate {
	if p.castle == nil || p.event == nil || p.event.castle == nil || p.event.phase != evRunning || p.event.castle.throne.owner == p.castle {
		return nil
	}
	for _, g := range p.event.castle.gates {
		if g.ent.ID == id && !g.open() {
			return g
		}
	}
	return nil
}

// hitGate: otomatik saldırı kapıya: sınıf ve silah fark etmez, kapi_vurus_sn'de bir 1 can.
func (w *World) hitGate(p *Player, g *castleGate, now time.Time) {
	k := &p.event.cfg.Kale
	if now.Before(p.nextAttack) || p.fx.stunned(now) || !within(p.X, p.Z, g.ent.X, g.ent.Z, k.KapiMenzili) {
		return
	}
	p.nextAttack = now.Add(time.Duration(k.KapiVurusSn * float64(time.Second)))
	p.lastCombat = now
	w.breakInvisibility(p)
	g.ent.HP--
	g.ent.hpDirty = true
	w.emitCombat(p.ID, g.ent.ID, "", 1, pb.CombatKind_HIT, g.ent.X, g.ent.Z)
	if g.open() {
		g.ent.Dead = true
		w.castleSay(p.event, fmt.Sprintf("%s bir kale kapısını kırdı!", p.castle.name))
	}
}

// ---- Akış ----

func (w *World) castleSay(ev *eventRun, text string) {
	for _, e := range ev.joined {
		w.sendNews(e.p, text)
	}
}

func (w *World) startCastle(ev *eventRun, now time.Time) {
	ev.phase = evRunning
	if !ev.castle.test {
		w.castle.Suruyor = true
		w.saveCastle(&store.MarketOp{})
	}
	names := make([]string, 0, 4)
	for _, s := range ev.castle.sides {
		names = append(names, s.name)
	}
	if text := fmt.Sprintf("Kale Savaşı başladı: %s.", joinComma(names)); ev.castle.test {
		w.castleSay(ev, text)
	} else {
		w.eventAnnounce(ev, text)
	}
	w.sendCastleStates(ev, now)
	w.log.Info("kale savaşı başladı", "klanlar", names, "oyuncu", len(ev.joined))
}

// runCastle: saniyede bir. Fark kapanamaz duruma geldiyse true.
func (w *World) runCastle(ev *eventRun, now time.Time) bool {
	k := &ev.cfg.Kale
	cw := ev.castle
	for _, s := range cw.sides {
		s.in = 0
	}
	for id, e := range ev.joined {
		p := e.p
		if p.castle == nil {
			continue
		}
		p.castle.in++
		if f := cw.fighters[id]; f != nil && !inBase(k, p.castle.base, p.X, p.Z) {
			f.active++
		}
	}
	if !cw.reserve && now.Sub(cw.start) >= k.Sn(k.YedekGecSn) {
		cw.reserve = true
		for _, s := range cw.sides {
			if s.in < k.Asil {
				w.clanNotice(s.clan, "Kale Savaşı'nda klanımızın boş yeri var; yedekler artık girebilir.")
			}
		}
	}
	prev := cw.throne.owner
	if s := w.castleCapture(ev, &cw.throne, now); s != nil {
		w.castleSay(ev, s.name+" tahtı ele geçirdi!")
		w.throneChanged(ev, prev, s, now)
	}
	if o := cw.throne.owner; o != nil {
		o.throne++
	}
	for i := range cw.towers {
		if s := w.castleCapture(ev, &cw.towers[i], now); s != nil {
			w.castleSay(ev, s.name+" bir savaş kulesini ele geçirdi.")
		}
	}
	last := !now.Before(ev.endAt.Add(-k.Dk(k.IkiKatDk)))
	if last && !cw.doubled {
		cw.doubled = true
		w.castleSay(ev, fmt.Sprintf("Son %d dakika: bütün puanlar iki kat!", k.IkiKatDk))
	}
	cw.tickSec++
	if cw.tickSec%k.PuanAralikSn == 0 {
		mul := int64(1)
		if cw.doubled {
			mul = 2
		}
		if o := cw.throne.owner; o != nil && cw.throne.held {
			o.points += k.TahtPuani * mul
		}
		for i := range cw.towers {
			if o := cw.towers[i].owner; o != nil {
				o.points += k.KulePuani * mul
			}
		}
		return w.castleDecided(ev, now)
	}
	return false
}

// castleDecided: lider artık yakalanamaz mı (kalan sürede bütün puanları en yakın rakip alsa bile).
func (w *World) castleDecided(ev *eventRun, now time.Time) bool {
	k := &ev.cfg.Kale
	r := ev.castle.ranking()
	if len(r) < 2 {
		return true
	}
	per := k.TahtPuani + k.KulePuani*int64(len(ev.castle.towers))
	left := ev.endAt.Sub(now)
	tick := k.Sn(k.PuanAralikSn)
	most := (int64(left/tick) + 1 + int64(min(left, k.Dk(k.IkiKatDk))/tick) + 1) * per
	return r[0].points-r[1].points > most
}

// castleCapture: dairede bekleyenleri sayar; yer el değiştirdiyse yeni sahibini döner.
func (w *World) castleCapture(ev *eventRun, pt *castlePoint, now time.Time) *castleSide {
	var alone *castleSide
	pt.contested, pt.held = false, false
	for _, e := range ev.joined {
		p := e.p
		if p.castle == nil || p.Dead || p.fx.has(gamedata.FxInvisible, now) || p.loading(now) || !within(p.X, p.Z, pt.pos[0], pt.pos[1], pt.r) {
			continue
		}
		if p.castle == pt.owner {
			pt.held = true
		}
		if alone != nil && alone != p.castle {
			pt.contested = true
		}
		alone = p.castle
	}
	if pt.contested {
		return nil // sayaç durur
	}
	if alone == nil || alone == pt.owner {
		pt.capBy, pt.capSec = nil, 0
		return nil
	}
	if pt.capBy != alone {
		pt.capBy, pt.capSec = alone, 0
	}
	pt.capSec++
	if pt.capSec < pt.need {
		return nil
	}
	pt.owner, pt.capBy, pt.capSec, pt.held = alone, nil, 0, true
	return alone
}

// throneChanged: yeni sahip iç avluya, eski sahip onun kampına geçer; iki yerde duranlar da taşınır.
func (w *World) throneChanged(ev *eventRun, old, s *castleSide, now time.Time) {
	k := &ev.cfg.Kale
	camp := s.base
	var move []*Player
	for _, e := range ev.joined {
		if p := e.p; p.castle != nil && !p.Dead && (p.castle == s || p.castle == old) && inBase(k, p.castle.base, p.X, p.Z) {
			move = append(move, p)
		}
	}
	s.base = castleInner
	if old != nil {
		old.base = camp
	}
	for _, p := range move {
		x, z := w.castleSpot(ev, p.castle)
		w.teleport(p, x, z)
	}
	for _, e := range ev.joined { // tahtı alan klan kendi kapısına vurmasın
		if e.p.castle == s && w.npcs[e.p.target] != nil {
			e.p.target = 0
			e.p.stateDirty = true
		}
	}
	w.log.Info("kale tahtı", "klan", s.name, "sure_sn", ev.castle.tickSec)
}

// ranking: puan, eşitse bitişte tahtı tutan, sonra tahtı en uzun tutan.
func (cw *castleWar) ranking() []*castleSide {
	r := slices.Clone(cw.sides)
	slices.SortStableFunc(r, func(a, b *castleSide) int {
		hold := func(s *castleSide) int {
			if s == cw.throne.owner {
				return 1
			}
			return 0
		}
		return cmp.Or(cmp.Compare(b.points, a.points), cmp.Compare(hold(b), hold(a)), cmp.Compare(b.throne, a.throne))
	})
	return r
}

// castleRevive: ölen, bekleme süresinden sonra klanının yerinde dolu canla doğar. Savaşta değilse false.
func (w *World) castleRevive(p *Player, now time.Time) bool {
	if p.castle == nil || p.event == nil || p.event.castle == nil {
		return false
	}
	k := &p.event.cfg.Kale
	wait := k.DirilmeSn
	if p.castle.base == castleInner {
		wait = k.DirilmeIcSn
	}
	if left := k.Sn(wait) - now.Sub(p.diedAt); left > 0 {
		w.sendSystem(p, fmt.Sprintf("%d saniye sonra dirilirsin.", int(left.Seconds())+1))
		return true
	}
	p.Dead = false
	x, z := w.castleSpot(p.event, p.castle)
	w.teleport(p, x, z)
	w.castleFresh(p, p.event, now)
	return true
}

// castleDeath: savaşta ölüm: PvP puanı yazılmaz, yalnız savaşın kendi sayımı ve öldürme satırı.
func (w *World) castleDeath(killer, v *Player) {
	ev := v.event
	if ev == nil || ev.castle == nil || killer.castle == nil {
		return
	}
	if f := ev.castle.fighters[killer.char.ID]; f != nil {
		f.kills++
	}
	if f := ev.castle.fighters[v.char.ID]; f != nil {
		f.deaths++
	}
	// Satırı yalnız iki klan görür (60 kişilik savaşta sohbet akıp gitmesin).
	// Karşı klanın oyuncuları adlarıyla değil klanlarıyla görünür.
	name := func(to, p *Player) string {
		if to.castle == p.castle {
			return p.Name
		}
		return p.castle.name
	}
	h := ev.cfg.Map
	for _, e := range ev.joined {
		if op := e.p; op.conn != nil && op.castle != nil && (op.castle == killer.castle || op.castle == v.castle) {
			a, b := name(op, killer), name(op, v)
			op.conn.Send(&pb.Envelope{Payload: &pb.Envelope_ChatMsg{ChatMsg: &pb.ChatMessage{
				Channel: pb.ChatChannel_CHAT_KILL, FromName: "Kale", Text: fmt.Sprintf("%s, %s'i yendi.", a, b),
				Kill: &pb.KillInfo{Killer: a, KillerFaction: killer.Faction, KillerLevel: killer.Level,
					Victim: b, VictimFaction: v.Faction, VictimLevel: v.Level,
					X: int32(v.X - h.OffX), Z: int32(v.Z), HasPos: true}}}})
		}
	}
}

// ---- Durum ----

func (cw *castleWar) teams() []*pb.CastleTeam {
	out := make([]*pb.CastleTeam, 0, len(cw.sides))
	for _, s := range cw.sides {
		out = append(out, &pb.CastleTeam{Id: s.id, Name: s.name, Points: int32(s.points), Players: int32(s.in), Base: int32(s.base)})
	}
	return out
}

func sideID(s *castleSide) int32 {
	if s == nil {
		return 0
	}
	return s.id
}

func (pt *castlePoint) proto() *pb.CastlePoint {
	return &pb.CastlePoint{Owner: sideID(pt.owner), CapBy: sideID(pt.capBy), CapPct: int32(pt.capSec * 100 / max(pt.need, 1)), Contested: pt.contested}
}

// castleActiveNeed: ödül için kamp dışında geçmesi gereken süre (sn).
func castleActiveNeed(ev *eventRun, played int) int {
	return int(math.Ceil(float64(played) * ev.cfg.Kale.KatilimOrani))
}

func (w *World) sendCastleStates(ev *eventRun, now time.Time) {
	cw := ev.castle
	st := pb.CastleState{Active: true, StartsMs: cw.start.UnixMilli(), EndsMs: ev.endAt.UnixMilli(), Teams: cw.teams(),
		Throne: cw.throne.proto(), DoublePoints: cw.doubled, HolderPresent: cw.throne.held}
	if ev.phase == evRunning {
		st.Phase = 1
	}
	for i := range cw.towers {
		st.Towers = append(st.Towers, cw.towers[i].proto())
	}
	for _, g := range cw.gates {
		st.Gates = append(st.Gates, &pb.CastleGateState{EntityId: g.ent.ID, Hp: max(g.ent.HP, 0), MaxHp: g.ent.MaxHP, Open: g.open()})
	}
	need := castleActiveNeed(ev, ev.cfg.SureDk*60)
	for id, e := range ev.joined {
		if e.p.conn == nil || e.p.castle == nil {
			continue
		}
		my := &pb.CastleState{Active: st.Active, Phase: st.Phase, StartsMs: st.StartsMs, EndsMs: st.EndsMs, Teams: st.Teams, Throne: st.Throne,
			Towers: st.Towers, Gates: st.Gates, DoublePoints: st.DoublePoints, HolderPresent: st.HolderPresent, MyTeam: e.p.castle.id}
		if f := cw.fighters[id]; f != nil {
			my.RewardSec = int32(max(0, need-f.active))
		}
		e.p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_CastleState{CastleState: my}})
	}
}

// ---- Bitiş ----

// endCastle: kazananı yazar, ödülleri dağıtır, herkesi geri gönderir.
func (w *World) endCastle(ev *eventRun, now time.Time) {
	c := &w.castle
	k := &ev.cfg.Kale
	cw := ev.castle
	r := cw.ranking()
	win := r[0]
	op := &store.MarketOp{}
	note := ""
	if win.points == 0 && win != cw.throne.owner { // kimse savaşmadı
		win = nil
		note = "Kimse tahtı alamadı."
	}
	need := castleActiveNeed(ev, cw.tickSec)
	reward := func(s *castleSide) ([]gamedata.ItemCount, int64) {
		if s == win {
			var items []gamedata.ItemCount
			for _, it := range ev.cfg.Odul.Kazanan {
				items = append(items, gamedata.ItemCount{Item: it, Count: 1})
			}
			return items, k.KazananPara
		}
		return []gamedata.ItemCount{{Item: ev.cfg.Odul.Herkes, Count: 1}}, k.KatilanPara
	}
	teams := make([]*pb.CastleTeam, 0, len(r))
	for _, s := range r {
		teams = append(teams, &pb.CastleTeam{Id: s.id, Name: s.name, Points: int32(s.points), Players: int32(s.in), Base: int32(s.base)})
	}
	if c.Para == nil {
		c.Para = map[int64]int64{}
	}
	var fought []int64
	for id, f := range cw.fighters {
		got := f.active >= need && need > 0
		text := ""
		if f.side == win && f.active > 0 {
			fought = append(fought, id)
		}
		p := w.byChar[id]
		if cw.test {
			got = true
			note = "Deneme savaşı: ödül verilmez, kalenin sahibi değişmez."
		} else if got && id > 0 {
			items, para := reward(f.side)
			text = fmt.Sprintf("%s, %d klan parası", describeReward(w.data, 0, items), para)
			if p != nil {
				w.clanProg(p, now).Para += para
				w.giveOrDeliver(p, items, "Kale Savaşı ödülü")
				op.Chars = append(op.Chars, w.snapshot(p))
			} else {
				c.Para[id] += para
				for _, it := range items {
					op.Deliveries = append(op.Deliveries, store.Delivery{CharacterID: id, ItemID: it.Item, Count: it.Count, Reason: "Kale Savaşı ödülü"})
				}
			}
		}
		if p != nil && p.conn != nil && p.clientVer >= castleMinClient && p.castle != nil {
			res := &pb.CastleResult{Teams: teams, MyTeam: f.side.id, Reward: text, Note: note, Kills: int32(f.kills), Deaths: int32(f.deaths)}
			if win != nil {
				res.Winner = win.id
			}
			if !got {
				res.Note = fmt.Sprintf("Ödül için savaşın en az %%%.0f'inde kampın dışında olmalıydın.", k.KatilimOrani*100)
			}
			p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_CastleResult{CastleResult: res}})
		}
	}
	if cw.test {
		w.castleSay(ev, "Deneme savaşı bitti: "+castleScores(r)+".")
		w.log.Info("kale deneme savaşı bitti", "sonuc", castleScores(r), "sure_sn", cw.tickSec)
		w.closeCastleWar(ev, now)
		w.removeTestBots(nil)
		return
	}
	for _, s := range cw.sides {
		xp := k.KatilanXP
		if s == win {
			xp = k.KazananXP
		}
		if w.clans[s.clan.id] == s.clan && s.clan.id > 0 && s.in > 0 {
			s.clan.xp += xp
			op.ClanSaves = append(op.ClanSaves, clanRow(s.clan))
			w.clanNotice(s.clan, fmt.Sprintf("Klan Kale Savaşı'ndan %d XP kazandı.", xp))
		}
	}
	if win != nil && w.clans[win.clan.id] != win.clan {
		win, note = nil, "" // savaş sürerken dağıldı
	}
	if win != nil {
		if win.clan.id == c.Sahip {
			c.Seri++
		} else {
			c.Seri = 1
			c.Kasa = 0
		}
		c.Sahip, c.Ad, c.Renk = win.clan.id, win.name, win.id
		slices.Sort(fought)
		c.Kadro = fought
		c.Son = fmt.Sprintf("%s kazandı: %s.", win.name, castleScores(r))
		titles := map[int64]string{}
		for _, id := range fought {
			titles[id] = titleCastleGuard
			if m := win.clan.members[id]; m != nil && m.role == pb.ClanRole_CLAN_LEADER {
				titles[id] = titleCastleLord
			}
		}
		w.setCastleTitles(titles)
		w.eventAnnounce(ev, fmt.Sprintf("Kale Savaşı'nı %s kazandı! %s.", win.name, castleScores(r)))
	} else {
		c.Son = "Savaşta kimse tahtı alamadı."
		w.eventAnnounce(ev, "Kale Savaşı bitti: kimse tahtı alamadı.")
	}
	c.Kayitli, c.Kesin, c.Suruyor, c.Savas = nil, false, false, time.Time{}
	w.saveCastle(op)
	w.broadcastCastleOwner()
	w.log.Info("kale savaşı bitti", "sonuc", c.Son, "sure_sn", cw.tickSec)
	w.closeCastleWar(ev, now)
}

// closeCastleWar: kapıları kaldırır, herkesi geldiği yere gönderir, sıradaki savaşın saatini kurar.
func (w *World) closeCastleWar(ev *eventRun, now time.Time) {
	for _, g := range ev.castle.gates {
		w.removeNPC(g.ent)
	}
	w.finishEvent(ev, now)
	ev.castle = nil
}

func castleScores(r []*castleSide) string {
	s := make([]string, 0, len(r))
	for _, x := range r {
		s = append(s, fmt.Sprintf("%s %d", x.name, x.points))
	}
	return joinComma(s)
}
