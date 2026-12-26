package game

import (
	"math"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

const (
	KindNPC     = 2
	KindMonster = 3
)

type monsterState int

const (
	mIdle monsterState = iota
	mChase
	mReturn
	mDead
)

// Monster, haritadaki bir canavar. Yapay zekâsı dünya döngüsünde her tick çalışır.
type Monster struct {
	Entity
	def  *gamedata.Monster
	area *gamedata.Area

	homeX, homeZ float32 // doğduğu nokta
	atk, armor   int32
	dex          int32
	xp           int64
	goldMul      float64

	state      monsterState
	target     uint32 // kovaladığı oyuncu
	nextAttack time.Time
	nextScan   time.Time
	wanderAt   time.Time
	wanderX    float32
	wanderZ    float32
	wandering  bool
	despawnAt  time.Time
	respawnAt  time.Time
	inGrid     bool

	dmg     map[uint32]int64 // oyuncu → verdiği hasar (ödül için)
	lastHit uint32
	fx      effects    // süreli etkiler (effects.go)
	isBoss  bool       // zamanlamayı boss.go yapar; kendiliğinden yeniden doğmaz
	reachAt time.Time  // boss: dövüşte hedefine en son yetiştiği an (sıfır = dövüşmüyor)
	fightAt time.Time  // boss: bu dövüşte ilk vurulduğu an (öfke süresi buradan sayılır; sıfır = dövüşmüyor)
	ofkeli  bool       // öfkelendiği duyuruldu
	buyuk   buyukDurum // önceden görünen büyük saldırı (uyari.go)
	hazine  *hazineIs  // hazine nöbetçisi (hazine.go): ödülü yoktur, sahibi bırakınca toprağa döner
	hizMul  float32    // yürüme hızının katı (0: 1)
	event   *eventRun  // etkinlik canavarı: yeniden doğmaz, ölünce dünyadan silinir
	wave    int        // Canavar Dalgaları: geldiği dalga
}

func (m *Monster) fighter() fighter {
	now := time.Now()
	return fighter{Level: m.Level, Dex: m.dex, Crit: 0,
		Attack:   int32(math.Round(float64(m.atk) * m.fx.mul(gamedata.FxAttack, now))),
		Armor:    int32(math.Round(float64(m.armor) * m.fx.mul(gamedata.FxArmor, now))),
		Miss:     m.fx.sum(gamedata.FxBlind, now),
		SpellMul: m.fx.mul(gamedata.FxSpell, now)}
}

// bossStuckAfter: boss bu kadar süre hiçbir hedefine yetişemezse (kayanın üstünden vurulmak gibi) evine döner, canı dolar.
const bossStuckAfter = 10 * time.Second

// bossStuck: boss bossStuckAfter boyunca kimseye yetişemedi mi (evine dönmeli).
func (m *Monster) bossStuck(now time.Time) bool {
	if m.reachAt.IsZero() {
		m.reachAt = now
	}
	return now.Sub(m.reachAt) >= bossStuckAfter
}

// bossOfke: uzayan dövüşte dünya bossunun saldırı çarpanı (bosslar.yaml → ofke): yeterli hasarı olmayan tek oyuncu,
// kendini iyileştire iyileştire bossu kesemesin. Etkinlik bosslarında (Jungle) yok.
func (w *World) bossOfke(m *Monster, now time.Time) float64 {
	if !m.def.Boss || m.event != nil || m.fightAt.IsZero() {
		return 1
	}
	k := w.data.BossOfke.Carpan(now.Sub(m.fightAt))
	if k > 1 && !m.ofkeli {
		m.ofkeli = true
		for id := range m.dmg {
			if p := w.players[id]; p != nil {
				w.sendNews(p, m.Name+" öfkelendi! Vuruşları her dakika daha da ağırlaşacak.")
			}
		}
	}
	return k
}

// radius, canavarın gövde yarıçapı: menzil hesabında eklenir (büyük canavara uzaktan vurulabilir).
func (m *Monster) radius() float32 { return 0.5 * m.def.Boyut }

func (w *World) spawnMonsters() {
	for i := range w.data.Areas {
		a := &w.data.Areas[i]
		// Karışık bölgede türler sırayla doğar (goblin, okçu, goblin, ...) ki paket karışık dursun.
		var defs []*gamedata.Monster
		mobs := a.Mobs()
		for left := true; left; {
			left = false
			for k := range mobs {
				if mobs[k].Adet > 0 {
					defs = append(defs, w.data.Monsters[mobs[k].Canavar])
					mobs[k].Adet--
					left = true
				}
			}
		}
		for _, def := range defs {
			w.nextID++
			m := &Monster{
				Entity: Entity{ID: w.nextID, Kind: KindMonster, Name: def.Ad, TypeID: def.Kod, cell: -1},
				def:    def, area: a,
				dmg: map[uint32]int64{},
			}
			w.monsters[m.ID] = m
			if def.Bekci {
				// Bölge bekçisi açılışta hemen doğmaz: bu dilimin kalanında rastgele bir anda çıkar.
				m.state, m.Dead = mDead, true
				m.X, m.Z = a.X, a.Z
				m.respawnAt = w.guardianSpawnTime(time.Now(), 0)
				continue
			}
			w.respawnMonster(m, time.Now())
		}
	}
	w.log.Info("canavarlar doğdu", "adet", len(w.monsters))
}

// monsterSpacing: canavarlar doğarken ve dolaşırken birbirine bundan fazla yaklaşmaz (metre); bölgenin
// aralik'ı yazılmışsa o (sıkı paketler için 3-4 m).
// wanderRadius: dolaşırken doğduğu yerden en fazla bu kadar uzağa gider (küçük bölgede bölgenin yarıçapı kadar).
const (
	monsterSpacing = 7
	wanderRadius   = 14
)

// spacingOf: bölgenin canavarları arasındaki en az uzaklık.
func spacingOf(a *gamedata.Area) float32 {
	if a != nil && a.Aralik > 0 {
		return a.Aralik
	}
	return monsterSpacing
}

// wanderOf: bölgedeki canavarın doğduğu yerden en fazla ne kadar uzağa dolaştığı. Küçük (paket) bölgede
// paket dağılmasın diye bölgenin yarıçapı kadar.
func wanderOf(a *gamedata.Area) float32 {
	if a != nil && a.Yaricap < wanderRadius {
		return max(a.Yaricap, 4)
	}
	return wanderRadius
}

// randomPointIn, bölgede yürünebilir ve başka canavarlara monsterSpacing'den uzak rastgele bir nokta.
func (w *World) randomPointIn(a *gamedata.Area, self *Monster) (float32, float32) {
	return w.randomPointAround(a.X, a.Z, a.Yaricap, self, a)
}

// randomPointAround, (cx, cz) çevresinde r yarıçap içinde (ve varsa bölgenin içinde) uygun bir nokta.
func (w *World) randomPointAround(cx, cz, r float32, self *Monster, a *gamedata.Area) (float32, float32) {
	var fx, fz float32
	found := false
	var def *gamedata.Monster
	if self != nil {
		def = self.def
	}
	habitat := def != nil && def.Ortam != ""
	// Kıyı arayan canavar daha çok dener: 18 denemede su canavarının beşte biri kıyı bulamıyordu.
	kiyi, dene := 0, 30
	if habitat {
		kiyi, dene = 60, 72
	}
	for try := range dene {
		ang := w.rng.Float64() * 2 * math.Pi
		rr := float32(math.Sqrt(w.rng.Float64())) * r
		x := cx + rr*float32(math.Cos(ang))
		z := cz + rr*float32(math.Sin(ang))
		x, z = w.grid.Clamp(x, z)
		if w.inSafeZone(x, z) || !w.walkable(x, z) || !w.data.SuitsMonster(def, x, z) {
			continue
		}
		if a != nil && !within(x, z, a.X, a.Z, a.Yaricap+2) {
			continue
		}
		// Lav (su) canavarı önce kıyıyı dener (12 m içinde lav/su), bulamazsa bölgenin herhangi bir yerinde doğar.
		if try < kiyi && !w.data.NearHabitat(def, x, z, 12) {
			continue
		}
		if !found {
			fx, fz, found = x, z, true
		}
		// Son denemelerde aralık şartından vazgeç (bölge çok doluysa yine de doğsun).
		if try >= dene-6 || !w.crowded(x, z, self, spacingOf(a)) {
			return x, z
		}
	}
	if found {
		return fx, fz
	}
	return w.grid.Clamp(cx, cz)
}

// crowded, (x, z)'ye spacing metreden yakın başka (canlı) bir canavar var mı.
func (w *World) crowded(x, z float32, self *Monster, spacing float32) bool {
	near := false
	inst := int32(0)
	if self != nil {
		inst = self.inst
	}
	w.grid.ForEachNear(inst, x, z, 1, func(e *Entity) {
		if near || e.Kind != KindMonster || e.Dead || (self != nil && e.ID == self.ID) {
			return
		}
		if within(x, z, e.X, e.Z, spacing) {
			near = true
		}
	})
	return near
}

func (w *World) inSafeZone(x, z float32) bool {
	s := w.data.Genel.Sehir
	return within(x, z, s.X, s.Z, s.GuvenliYaricap)
}

func (w *World) respawnMonster(m *Monster, now time.Time) {
	def := m.def
	lvl := def.Seviye.Min
	if def.Seviye.Max > def.Seviye.Min {
		lvl += int32(w.rng.IntN(int(def.Seviye.Max - def.Seviye.Min + 1)))
	}
	f := 1 + w.data.SeviyeArtisi*float64(lvl-def.Seviye.Min)
	m.Level = lvl
	m.MaxHP = max(1, int32(math.Round(float64(def.HP)*f)))
	m.HP = m.MaxHP
	m.atk = int32(math.Round(float64(def.Saldiri) * f))
	m.armor = int32(math.Round(float64(def.Zirh) * f))
	m.dex = int32(math.Round(float64(lvl) * w.data.Genel.Dovus.CanavarCeviklik))
	m.xp = int64(math.Round(float64(def.XP) * f))
	m.goldMul = f
	m.Dead = false
	m.fx = effects{}
	m.Effects, m.EffectEnds, m.EffectPaused = nil, nil, nil
	m.state = mIdle
	m.target = 0
	m.Moving = false
	m.wandering = false
	clear(m.dmg)
	m.reachAt = time.Time{}
	m.fightAt, m.ofkeli = time.Time{}, false
	m.lastHit = 0
	m.buyuk = buyukDurum{}
	m.X, m.Z = w.randomPointIn(m.area, m)
	m.homeX, m.homeZ = m.X, m.Z
	m.Yaw = float32(w.rng.Float64() * 360) // yön derece: 0 = +Z, 90 = +X
	m.wanderAt = now.Add(time.Duration(3+w.rng.IntN(10)) * time.Second)
	if !m.inGrid {
		w.grid.Add(&m.Entity)
		m.inGrid = true
	} else {
		w.grid.Moved(&m.Entity)
	}
	m.dirty = true
	m.hpDirty = true
}

// moveToward, canavarı (tx, tz)'ye doğru en fazla step metre yürütür; vardıysa true.
func (w *World) moveToward(m *Monster, tx, tz, step, stopAt float32) bool {
	dx, dz := tx-m.X, tz-m.Z
	d := float32(math.Sqrt(float64(dx*dx + dz*dz)))
	if d <= stopAt+0.01 {
		if m.Moving {
			m.Moving = false
			m.dirty = true
		}
		return true
	}
	mv := min(step, d-stopAt)
	nx, nz := m.X+dx/d*mv, m.Z+dz/d*mv
	if !w.walkable(nx, nz) && w.walkable(m.X, m.Z) {
		// Dik yamaç / uçurum: yalnız bir eksende kayarak geçmeyi dene.
		switch {
		case w.walkable(nx, m.Z):
			nz = m.Z
		case w.walkable(m.X, nz):
			nx = m.X
		default:
			nx, nz = m.X, m.Z
		}
		if nx == m.X && nz == m.Z {
			if m.Moving {
				m.Moving = false
				m.dirty = true
			}
			return false
		}
	}
	if w.inSafeZone(nx, nz) { // canavarlar şehre girmez
		if m.Moving {
			m.Moving = false
			m.dirty = true
		}
		return false
	}
	m.X, m.Z = w.grid.Clamp(nx, nz)
	m.Yaw = yawDeg(dx, dz)
	m.Moving = true
	m.dirty = true
	w.grid.Moved(&m.Entity)
	return false
}

func (w *World) faceToward(m *Monster, tx, tz float32) {
	yaw := yawDeg(tx-m.X, tz-m.Z)
	if yaw != m.Yaw || m.Moving {
		m.Yaw, m.Moving, m.dirty = yaw, false, true
	}
}

// kovalama: canavarın evinden en çok ne kadar uzağa gittiği. Kırmızı alandan kaçılan dövüş yer değiştirir: büyük saldırısı
// olanın payı daha geniştir ki dövüşün ortasında evine dönüp canını doldurmasın.
func (w *World) kovalama(m *Monster) float32 {
	r := w.data.KovalamaMesafesi + m.area.Yaricap
	if m.def.Saldirilar != nil {
		r += 12
		if m.event != nil && m.event.zindan != nil {
			r += 20 // boss odasının her yeri
		}
	}
	return r
}

func (w *World) validMonsterTarget(m *Monster, p *Player) bool {
	return p != nil && p.inst == m.inst && !p.Dead && !p.loading(time.Now()) && !w.inSafeZone(p.X, p.Z) && !p.fx.has(gamedata.FxInvisible, time.Now()) &&
		within(p.X, p.Z, m.homeX, m.homeZ, w.kovalama(m)+m.def.Menzil+5)
}

func (w *World) updateMonster(m *Monster, now time.Time, dt float32) {
	if m.event != nil && m.event.kule != nil && m.state != mDead && m.event.kule.durdu(now) {
		return // oyuncunun bağlantısı koptu: kule bekler
	}
	if m.hizMul > 0 {
		dt *= m.hizMul
	}
	if len(m.fx.list) > 0 {
		w.updateMonsterEffects(m, now)
		if !m.Dead && m.fx.stunned(now) {
			return // sersemleyen ya da donan canavar hiçbir şey yapamaz
		}
		if slow := m.fx.mul(gamedata.FxSlow, now); slow < 1 {
			dt *= float32(slow)
		}
	}
	switch m.state {
	case mDead:
		if m.inGrid && now.After(m.despawnAt) {
			w.grid.Remove(&m.Entity)
			m.inGrid = false
		}
		if m.event != nil || m.hazine != nil {
			if !m.inGrid {
				delete(w.monsters, m.ID)
			}
			return
		}
		if !m.isBoss && now.After(m.respawnAt) {
			w.respawnMonster(m, now)
		}
		return

	case mIdle:
		if m.def.Saldirgan && now.After(m.nextScan) {
			m.nextScan = now.Add(500 * time.Millisecond)
			var best *Player
			bestD := m.def.Gorus * m.def.Gorus
			w.grid.ForEachNear(m.inst, m.X, m.Z, 1, func(e *Entity) {
				if e.Kind != KindPlayer {
					return
				}
				p := w.players[e.ID]
				if p == nil || p.Dead || p.conn == nil || p.loading(now) || w.inSafeZone(p.X, p.Z) || p.fx.has(gamedata.FxInvisible, now) {
					return
				}
				if d := dist2(m.X, m.Z, p.X, p.Z); d <= bestD {
					best, bestD = p, d
				}
			})
			if best != nil {
				m.state, m.target, m.wandering = mChase, best.ID, false
				return
			}
		}
		// Arada bir bölgesinde dolaşır.
		if !m.wandering && now.After(m.wanderAt) {
			// Doğduğu yerin yakınında kısa bir gezinti (bölgenin bir ucundan öbürüne yürüyüp
			// başkalarıyla üst üste binmesinler).
			m.wanderX, m.wanderZ = w.randomPointAround(m.homeX, m.homeZ, wanderOf(m.area), m, m.area)
			m.wandering = true
		}
		if m.wandering {
			ox, oz := m.X, m.Z
			if w.moveToward(m, m.wanderX, m.wanderZ, m.def.Hiz*0.5*dt, 0) || (ox == m.X && oz == m.Z) {
				m.wandering = false
				m.wanderAt = now.Add(time.Duration(5+w.rng.IntN(12)) * time.Second)
			}
		}

	case mChase:
		p := w.players[m.target]
		leash := w.kovalama(m)
		if !w.validMonsterTarget(m, p) || !within(m.X, m.Z, m.homeX, m.homeZ, leash) {
			// Başka biri vurduysa ona dön; yoksa evine.
			if next := w.nextAttacker(m); next != nil && within(m.X, m.Z, m.homeX, m.homeZ, leash) {
				m.target = next.ID
				return
			}
			m.state, m.target = mReturn, 0
			return
		}
		if m.def.Boss && m.bossStuck(now) {
			m.state, m.target = mReturn, 0
			return
		}
		if w.buyukSaldiri(m, p, now) {
			return
		}
		reach := m.def.Menzil + 0.4
		if !within(m.X, m.Z, p.X, p.Z, reach) {
			if m.fx.rooted(now) {
				return // kafesteki canavar yerinden kıpırdayamaz
			}
			w.moveToward(m, p.X, p.Z, m.def.Hiz*dt, m.def.Menzil*0.8)
			return
		}
		m.reachAt = now
		w.faceToward(m, p.X, p.Z)
		if now.After(m.nextAttack) {
			m.nextAttack = now.Add(time.Duration(m.def.SaldiriAraligi * float64(time.Second)))
			amount, kind := rollHit(w.data, w.rng, m.fighter(), p.fighter(), w.bossOfke(m, now), 0, "")
			amount = p.ozelKoruma(amount)
			w.emitCombat(m.ID, p.ID, "", amount, kind, p.X, p.Z)
			p.lastCombat = now
			if kind != pb.CombatKind_MISS {
				p.hasarYaz(&m.Entity, "", amount, now)
				w.damagePlayer(p, amount, now)
				w.lutufDiken(p, m, amount, now)
			}
		}

	case mReturn:
		m.buyuk = buyukDurum{}
		m.reachAt = time.Time{}
		m.fightAt, m.ofkeli = time.Time{}, false
		ox, oz := m.X, m.Z
		arrived := w.moveToward(m, m.homeX, m.homeZ, m.def.Hiz*1.5*dt, 0)
		if !arrived && ox == m.X && oz == m.Z {
			// Yolu bir yamaç/uçurum kesiyor: evine dön (ışınlanır).
			m.X, m.Z = m.homeX, m.homeZ
			m.dirty = true
			w.grid.Moved(&m.Entity)
			arrived = true
		}
		if arrived {
			m.state = mIdle
			m.wanderAt = now.Add(time.Duration(3+w.rng.IntN(8)) * time.Second)
		}
		// Dönerken canı dolar ve kimin vurduğu unutulur (kaçırılan canavar ödül vermez).
		if m.HP != m.MaxHP {
			m.HP = m.MaxHP
			m.hpDirty = true
		}
		clear(m.dmg)
	}
}

// nextAttacker, canavara hasar vermiş ve hâlâ geçerli hedef olan oyunculardan en çok vuranı.
func (w *World) nextAttacker(m *Monster) *Player {
	var best *Player
	var bestDmg int64
	for id, dmg := range m.dmg {
		p := w.players[id]
		if w.validMonsterTarget(m, p) && dmg > bestDmg {
			best, bestDmg = p, dmg
		}
	}
	return best
}

// damageMonster, oyuncunun canavara verdiği hasarı uygular; ölürse ödülleri dağıtır.
func (w *World) damageMonster(m *Monster, p *Player, amount int32, now time.Time) {
	if m.Dead || m.state == mReturn {
		return
	}
	amount = min(amount, m.HP)
	m.HP -= amount
	m.hpDirty = true
	m.dmg[p.ID] += int64(amount)
	m.lastHit = p.ID
	if m.fightAt.IsZero() {
		m.fightAt = now
	}
	if m.state == mIdle {
		m.state, m.target, m.wandering = mChase, p.ID, false
	}
	if m.HP <= 0 {
		w.killMonster(m, now)
	}
}

func (w *World) killMonster(m *Monster, now time.Time) {
	m.Dead = true
	m.HP = 0
	m.Moving = false
	m.dirty = true
	m.hpDirty = true
	m.state = mDead
	m.target = 0
	// Etkiler ölümle biter: cesette sürüp sonradan bitseydi görünüş yeniden gider, 0.187.1'den eski istemci
	// modeli baştan kurup cesedi ayağa kaldırırdı.
	m.fx = effects{}
	syncFx(&m.Entity, &m.fx, now)
	m.despawnAt = now.Add(3 * time.Second) // ölüm hâli istemcide biraz görünsün
	m.respawnAt = now.Add(time.Duration(m.def.YenidenDogma * float64(time.Second)))
	if m.def.Bekci {
		m.respawnAt = w.guardianSpawnTime(now, 1)
	}

	if m.hazine != nil {
		clear(m.dmg)
		return // ödül sandıktadır
	}
	if m.event != nil && m.event.kule != nil {
		clear(m.dmg)
		w.kuleKill(m, now)
		return
	}
	// Ödül kime: partideki oyuncuların hasarı partide toplanır (parti tek kişi gibi sayılır).
	var winner *Player
	var winParty *Party
	if w.data.Genel.Dovus.OdulKime == "son_vurus" {
		winner = hirer(w.players[m.lastHit])
		winParty = w.partyOf(winner)
	} else {
		var best int64
		partyDmg := map[*Party]int64{}
		partyTop := map[*Party]*Player{}
		// Kiralık botun hasarı kiralayanındır: oyuncu tek başına kesmiş gibi ödül alır.
		byPlayer := map[*Player]int64{}
		for id, dmg := range m.dmg {
			if p := hirer(w.players[id]); p != nil {
				byPlayer[p] += dmg
			}
		}
		for p, dmg := range byPlayer {
			if pt := w.partyOf(p); pt != nil {
				partyDmg[pt] += dmg
				if t := partyTop[pt]; t == nil || byPlayer[t] < dmg {
					partyTop[pt] = p
				}
				continue
			}
			if dmg > best {
				winner, winParty, best = p, nil, dmg
			}
		}
		for pt, dmg := range partyDmg {
			if dmg > best {
				winner, winParty, best = partyTop[pt], pt, dmg
			}
		}
	}
	if m.event != nil {
		w.eventKill(m, winner)
	}
	clear(m.dmg)
	if winner == nil {
		return
	}
	if winParty != nil {
		w.rewardPartyKill(winParty, winner, m)
		return
	}
	if winner.Dead {
		return
	}
	w.rewardKill(winner, m)
}

// yawDeg, (dx, dz) yönünü dereceye çevirir (0 = +Z, 90 = +X; istemciyle aynı kural).
func yawDeg(dx, dz float32) float32 {
	d := float32(math.Atan2(float64(dx), float64(dz)) * 180 / math.Pi)
	if d < 0 {
		d += 360
	}
	return d
}
