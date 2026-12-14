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
	isBoss  bool // zamanlamayı boss.go yapar; kendiliğinden yeniden doğmaz
}

func (m *Monster) fighter() fighter {
	return fighter{Level: m.Level, Attack: m.atk, Armor: m.armor, Dex: m.dex, Crit: 0}
}

// radius, canavarın gövde yarıçapı: menzil hesabında eklenir (büyük canavara uzaktan vurulabilir).
func (m *Monster) radius() float32 { return 0.5 * m.def.Boyut }

func (w *World) spawnMonsters() {
	for i := range w.data.Areas {
		a := &w.data.Areas[i]
		def := w.data.Monsters[a.Canavar]
		for j := 0; j < a.Adet; j++ {
			w.nextID++
			m := &Monster{
				Entity: Entity{ID: w.nextID, Kind: KindMonster, Name: def.Ad, TypeID: def.Kod, cell: -1},
				def:    def, area: a,
				dmg: map[uint32]int64{},
			}
			w.monsters[m.ID] = m
			w.respawnMonster(m, time.Now())
		}
	}
	w.log.Info("canavarlar doğdu", "adet", len(w.monsters))
}

func (w *World) randomPointIn(a *gamedata.Area) (float32, float32) {
	for range 20 {
		ang := w.rng.Float64() * 2 * math.Pi
		r := float32(math.Sqrt(w.rng.Float64())) * a.Yaricap
		x := a.X + r*float32(math.Cos(ang))
		z := a.Z + r*float32(math.Sin(ang))
		x, z = w.grid.Clamp(x, z)
		if !w.inSafeZone(x, z) {
			return x, z
		}
	}
	return w.grid.Clamp(a.X, a.Z)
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
	m.state = mIdle
	m.target = 0
	m.Moving = false
	m.wandering = false
	clear(m.dmg)
	m.lastHit = 0
	m.X, m.Z = w.randomPointIn(m.area)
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

func (w *World) validMonsterTarget(m *Monster, p *Player) bool {
	return p != nil && !p.Dead && !w.inSafeZone(p.X, p.Z) &&
		within(p.X, p.Z, m.homeX, m.homeZ, w.data.KovalamaMesafesi+m.area.Yaricap+m.def.Menzil+5)
}

func (w *World) updateMonster(m *Monster, now time.Time, dt float32) {
	switch m.state {
	case mDead:
		if m.inGrid && now.After(m.despawnAt) {
			w.grid.Remove(&m.Entity)
			m.inGrid = false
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
			w.grid.ForEachNear(m.X, m.Z, 1, func(e *Entity) {
				if e.Kind != KindPlayer {
					return
				}
				p := w.players[e.ID]
				if p == nil || p.Dead || p.conn == nil || w.inSafeZone(p.X, p.Z) {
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
			m.wanderX, m.wanderZ = w.randomPointIn(m.area)
			m.wandering = true
		}
		if m.wandering {
			if w.moveToward(m, m.wanderX, m.wanderZ, m.def.Hiz*0.5*dt, 0) {
				m.wandering = false
				m.wanderAt = now.Add(time.Duration(5+w.rng.IntN(12)) * time.Second)
			}
		}

	case mChase:
		p := w.players[m.target]
		leash := w.data.KovalamaMesafesi + m.area.Yaricap
		if !w.validMonsterTarget(m, p) || !within(m.X, m.Z, m.homeX, m.homeZ, leash) {
			// Başka biri vurduysa ona dön; yoksa evine.
			if next := w.nextAttacker(m); next != nil && within(m.X, m.Z, m.homeX, m.homeZ, leash) {
				m.target = next.ID
				return
			}
			m.state, m.target = mReturn, 0
			return
		}
		reach := m.def.Menzil + 0.4
		if !within(m.X, m.Z, p.X, p.Z, reach) {
			w.moveToward(m, p.X, p.Z, m.def.Hiz*dt, m.def.Menzil*0.8)
			return
		}
		w.faceToward(m, p.X, p.Z)
		if now.After(m.nextAttack) {
			m.nextAttack = now.Add(time.Duration(m.def.SaldiriAraligi * float64(time.Second)))
			amount, kind := rollHit(w.data, w.rng, m.fighter(), p.fighter(), 1, 0)
			w.emitCombat(m.ID, p.ID, "", amount, kind, p.X, p.Z)
			p.lastCombat = now
			if kind != pb.CombatKind_MISS {
				w.damagePlayer(p, amount, now)
			}
		}

	case mReturn:
		if w.moveToward(m, m.homeX, m.homeZ, m.def.Hiz*1.5*dt, 0) {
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
	m.despawnAt = now.Add(3 * time.Second) // ölüm hâli istemcide biraz görünsün
	m.respawnAt = now.Add(time.Duration(m.def.YenidenDogma * float64(time.Second)))

	var winner *Player
	if w.data.Genel.Dovus.OdulKime == "son_vurus" {
		winner = w.players[m.lastHit]
	} else {
		var best int64
		for id, dmg := range m.dmg {
			if p := w.players[id]; p != nil && dmg > best {
				winner, best = p, dmg
			}
		}
	}
	clear(m.dmg)
	if winner == nil || winner.Dead {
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
