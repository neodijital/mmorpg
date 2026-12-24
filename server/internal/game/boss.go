package game

import (
	"encoding/json"
	"fmt"
	"math"
	"sort"
	"time"
	_ "time/tzdata" // Windows'ta da Türkiye saat dilimi bulunsun

	"mmo/internal/gamedata"
	"mmo/internal/store"
)

// Bosslar her gün "gunde" kez, saat aralığında rastgele saatlerde çıkar (kurgu: Yavuz, 4B).
// "haftada" yazılan bosslar ise haftanın (Pazartesi başlar) rastgele, ayrı günlerinde birer kez çıkar.

var istanbul = func() *time.Location {
	if loc, err := time.LoadLocation("Europe/Istanbul"); err == nil {
		return loc
	}
	return time.FixedZone("TRT", 3*3600)
}()

type bossState struct {
	cfg      gamedata.Boss
	monster  *Monster
	times    []time.Time // bugünün (ve gerekirse yarının) kalan çıkış saatleri
	dayKey   string      // times hangi gün (haftalıkta hafta) için üretildi; o dönem bir daha planlanmaz
	expireAt time.Time
	alive    bool
}

func (w *World) setupBosses(now time.Time) {
	for _, b := range w.data.Bosses {
		def := w.data.Monsters[b.Canavar]
		area := &gamedata.Area{Canavar: b.Canavar, X: b.X, Z: b.Z, Yaricap: 3, Adet: 1}
		w.nextID++
		m := &Monster{
			Entity: Entity{ID: w.nextID, Kind: KindMonster, Name: def.Ad, TypeID: def.Kod, cell: -1},
			def:    def, area: area, dmg: map[uint32]int64{}, isBoss: true,
		}
		m.state, m.Dead = mDead, true
		m.respawnAt = time.Time{}
		w.monsters[m.ID] = m
		bs := &bossState{cfg: b, monster: m}
		w.planBossDay(bs, now)
		w.bosses = append(w.bosses, bs)
		w.log.Info("boss zamanlandı", "boss", def.Ad, "saatler", fmtTimes(bs.times))
	}
}

func fmtTimes(ts []time.Time) string {
	s := ""
	for i, t := range ts {
		if i > 0 {
			s += ", "
		}
		s += t.In(istanbul).Format("02.01 15:04")
	}
	return s
}

const worldKeyBossPlan = "boss_saatleri"

// bossPlan: bir bossun kalıcı planı. Sunucu her güncellemede yeniden açılır; plan saklanmasa saatler her açılışta
// yeniden atılır, o gün kesilen boss yine çıkabilirdi.
type bossPlan struct {
	Day   string      `json:"donem"`
	Times []time.Time `json:"saatler"`
	Until time.Time   `json:"kalma"` // boss haritadaysa kaybolacağı an (yoksa sıfır)
}

func (w *World) saveBossPlans() {
	plans := make(map[string]bossPlan, len(w.bosses))
	for _, bs := range w.bosses {
		p := bossPlan{Day: bs.dayKey, Times: bs.times}
		if bs.alive {
			p.Until = bs.expireAt
		}
		plans[bs.cfg.Canavar] = p
	}
	v, _ := json.Marshal(plans)
	w.saver.Market(&store.MarketOp{WorldState: []store.WorldKV{{Key: worldKeyBossPlan, Value: v}}})
}

// loadBossPlans: açılışta saklanan plan bugün (haftalıkta bu hafta) ya da sonrası içinse yeni atılan saatlerin yerine
// geçer. Sunucu kapanırken haritada olan ya da saati kapalıyken gelen boss hemen çıkar.
func (w *World) loadBossPlans(kv map[string][]byte, now time.Time) {
	var plans map[string]bossPlan
	if v := kv[worldKeyBossPlan]; len(v) > 0 {
		_ = json.Unmarshal(v, &plans)
	}
	for _, bs := range w.bosses {
		p, ok := plans[bs.cfg.Canavar]
		if !ok || p.Day < bs.periodKey(now) {
			continue
		}
		bs.dayKey, bs.times = p.Day, p.Times
		stay := time.Duration(bs.cfg.KalmaSuresiDk * float64(time.Minute))
		missed := false
		for len(bs.times) > 0 && !bs.times[0].After(now) {
			missed = missed || now.Sub(bs.times[0]) < stay
			bs.times = bs.times[1:]
		}
		if missed || now.Before(p.Until) {
			bs.times = append([]time.Time{now}, bs.times...)
		}
		if len(bs.times) == 0 {
			w.planBossDay(bs, now)
		}
		w.log.Info("boss planı yüklendi", "boss", bs.monster.def.Ad, "saatler", fmtTimes(bs.times))
	}
	if len(w.bosses) > 0 {
		w.saveBossPlans()
	}
}

// periodKey, now'ın dönemi: gün, haftalık bossta hafta (dayKey ile aynı biçim, sıralanabilir).
func (bs *bossState) periodKey(now time.Time) string {
	if bs.cfg.Haftada > 0 {
		return "hafta " + PvPWeek(now)
	}
	return now.In(istanbul).Format("2006-01-02")
}

// planBossDay, bugünün kalan çıkış saatlerini üretir; bugün kalmadıysa ya da bugün zaten planlandıysa yarınınkini.
func (w *World) planBossDay(bs *bossState, now time.Time) {
	local := now.In(istanbul)
	if bs.cfg.Haftada > 0 {
		w.planBossWeek(bs, local, now)
		return
	}
	for dayOffset := 0; dayOffset < 2; dayOffset++ {
		day := time.Date(local.Year(), local.Month(), local.Day()+dayOffset, 0, 0, 0, 0, istanbul)
		key := day.Format("2006-01-02")
		if key <= bs.dayKey {
			continue // bu günün hakkı kullanıldı: yeniden atılsa boss günde "gunde"den çok çıkardı
		}
		times := w.rollBossTimes(day, bs.cfg.Gunde)
		var future []time.Time
		for _, t := range times {
			if t.After(now) {
				future = append(future, t)
			}
		}
		bs.dayKey = key
		if len(future) > 0 {
			bs.times = future
			return
		}
	}
	bs.times = nil
}

// planBossWeek, bu haftanın kalan çıkış saatlerini üretir; bu hafta kalmadıysa gelecek haftanınkini.
func (w *World) planBossWeek(bs *bossState, local, now time.Time) {
	monday := time.Date(local.Year(), local.Month(), local.Day()-(int(local.Weekday())+6)%7, 0, 0, 0, 0, istanbul)
	for weekOffset := 0; weekOffset < 2; weekOffset++ {
		start := monday.AddDate(0, 0, 7*weekOffset)
		key := "hafta " + start.Format("2006-01-02")
		if key <= bs.dayKey {
			continue
		}
		var future []time.Time
		for _, t := range w.rollBossWeek(start, bs.cfg.Haftada) {
			if t.After(now) {
				future = append(future, t)
			}
		}
		bs.dayKey = key
		if len(future) > 0 {
			bs.times = future
			return
		}
	}
	bs.times = nil
}

// rollBossWeek, haftanın n ayrı gününe birer rastgele saat koyar. Günler arasında
// mümkünse en az bir boş gün bırakır (haftada 2: örneğin Salı ve Cuma).
func (w *World) rollBossWeek(monday time.Time, n int) []time.Time {
	n = min(max(n, 1), 7)
	var days []int
	for range 200 {
		perm := w.rng.Perm(7)[:n]
		sort.Ints(perm)
		ok := true
		for i := 1; i < n && 2*n <= 7; i++ {
			ok = ok && perm[i]-perm[i-1] >= 2
		}
		if ok {
			days = perm
			break
		}
	}
	if days == nil {
		days = w.rng.Perm(7)[:n]
		sort.Ints(days)
	}
	ts := make([]time.Time, 0, n)
	for _, d := range days {
		ts = append(ts, w.rollBossTimes(monday.AddDate(0, 0, d), 1)...)
	}
	return ts
}

// rollBossTimes, gün içinde saat aralığına n rastgele saat dağıtır (aralarında en az en_az_ara_dk).
func (w *World) rollBossTimes(day time.Time, n int) []time.Time {
	start := day.Add(time.Duration(w.data.BossHours[0]) * time.Hour)
	span := time.Duration(w.data.BossHours[1]-w.data.BossHours[0]) * time.Hour
	gap := time.Duration(w.data.BossMinGap) * time.Minute
	for range 200 {
		ts := make([]time.Time, n)
		for i := range ts {
			ts[i] = start.Add(time.Duration(w.rng.Int64N(int64(span/time.Minute))) * time.Minute)
		}
		sort.Slice(ts, func(i, j int) bool { return ts[i].Before(ts[j]) })
		ok := true
		for i := 1; i < n; i++ {
			ok = ok && ts[i].Sub(ts[i-1]) >= gap
		}
		if ok {
			return ts
		}
	}
	// Aralık dar ise eşit aralıklarla dağıt.
	ts := make([]time.Time, n)
	for i := range ts {
		ts[i] = start.Add(span * time.Duration(2*i+1) / time.Duration(2*n))
	}
	return ts
}

func direction(dx, dz float32) string {
	if dx*dx+dz*dz < 30*30 {
		return "şehrin yanında"
	}
	// Harita: +Z kuzey, +X doğu kabul edilir.
	ang := math.Atan2(float64(dx), float64(dz)) * 180 / math.Pi
	names := []string{"kuzeyinde", "kuzeydoğusunda", "doğusunda", "güneydoğusunda", "güneyinde", "güneybatısında", "batısında", "kuzeybatısında"}
	idx := int(math.Mod(ang+360+22.5, 360) / 45)
	return "şehrin " + names[idx]
}

func (w *World) updateBosses(now time.Time) {
	for _, bs := range w.bosses {
		m := bs.monster
		if bs.alive {
			if m.Dead {
				bs.alive = false // öldürüldü (ödül killMonster'da verildi)
				w.saveBossPlans()
				continue
			}
			if now.After(bs.expireAt) && m.state != mChase {
				w.despawnBoss(bs)
				w.saveBossPlans()
				w.announceBoss(fmt.Sprintf("%s kimse onu yenemeden ortadan kayboldu.", m.def.Ad), w.data.Story.Bosses[m.def.Kod].Gitti)
			}
			continue
		}
		if len(bs.times) == 0 {
			w.planBossDay(bs, now)
		}
		if len(bs.times) > 0 && !now.Before(bs.times[0]) {
			bs.times = bs.times[1:]
			if len(bs.times) == 0 {
				w.planBossDay(bs, now)
			}
			if !m.inGrid || m.Dead {
				w.respawnMonster(m, now)
				bs.alive = true
				bs.expireAt = now.Add(time.Duration(bs.cfg.KalmaSuresiDk * float64(time.Minute)))
				if h := w.data.MapAt(m.X, m.Z); h != nil && h != w.data.Maps[0] {
					w.announceBoss(fmt.Sprintf("%s belirdi! Yer: %s (%d. seviye).", m.def.Ad, h.Ad, m.Level), w.data.Story.Bosses[m.def.Kod].Geldi)
				} else {
					w.announceBoss(fmt.Sprintf("%s %s belirdi! (%d. seviye)", m.def.Ad,
						direction(m.X-w.data.Genel.Sehir.X, m.Z-w.data.Genel.Sehir.Z), m.Level), w.data.Story.Bosses[m.def.Kod].Geldi)
				}
				w.log.Info("boss çıktı", "boss", m.def.Ad, "sonraki", fmtTimes(bs.times))
			}
			w.saveBossPlans()
		}
	}
}

func (w *World) despawnBoss(bs *bossState) {
	m := bs.monster
	m.Dead, m.state, m.target = true, mDead, 0
	clear(m.dmg)
	if m.inGrid {
		w.grid.Remove(&m.Entity)
		m.inGrid = false
	}
	bs.alive = false
}
