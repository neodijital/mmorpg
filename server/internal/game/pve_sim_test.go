package game

import (
	"fmt"
	"math"
	"os"
	"slices"
	"strconv"
	"strings"
	"sync"
	"testing"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// Canavar ölçümü (sınıf oyun tarzları 5. aşama, 18.12.2026): her oyun tarzı (botBuilds) kendi seviyesindeki
// normal canavarı, eliti ve bölge bekçisini kaç saniyede öldürüyor, bu sırada canının yüzde kaçını kaybediyor.
// Bot kendi seviyesinde, o seviyeye kadarki en iyi normal eşyayla (+PVE_SIM_ARTI, varsayılan 3), iksirsiz ve
// buff'sız dövüşür; Sağlıkçı canı yarının altına inince kendini iyileştirir. Canavarın yapay zekâsı gerçektir
// (karşılık verir). Saat sahtedir (sim_saat_test.go); yalnız PVE_SIM=1 ile:
//
//	PVE_SIM=1 go test -run TestPvESim -v -timeout 30m ./internal/game
//
// PVE_SIM_SEVIYE: seviyeler (virgülle; varsayılan 10,20,30,45,60), PVE_SIM_TEKRAR (varsayılan 3).
// Canavar seçimi: seviyesi en yakın, boss olmayan canavarlar; canı kurgu 13.1 formülünün (2,5L² + 10L + 40)
// 2 katından azsa normal, fazlaysa elit; bekci: true olanlar bekçi.

type pveResult struct {
	secs, lost float64 // öldürme süresi; kaybedilen can (azami canın oranı)
	died       bool
}

// pveFight: bb tarzındaki L. seviye bot, kod canavarıyla dövüşür.
func pveFight(t *testing.T, bb botBuild, lvl int32, kod string, plus int) (res pveResult) {
	simSaati(t, func(t *testing.T) { res = pveFightSim(t, bb, lvl, kod, plus) })
	return
}

func pveFightSim(t *testing.T, bb botBuild, lvl int32, kod string, plus int) pveResult {
	w := pvpWorld()
	simHazirla(w)
	w.data.Maps[0].PvP = false
	cfg := &w.data.Genel.GM.TestBotlari
	cfg.Acik, cfg.Buff, cfg.EsyaSeviyesi, cfg.Arti, cfg.Iksir, cfg.DirilmeSn = true, false, lvl, plus, 0, 1e6
	gm := simOyuncu(t, w, "Yavuz", 950, 950)
	gm.gm = true
	p := w.spawnBuildBot(gm, true, 0, bb, pb.Faction(1), lvl, 300, 300, 0, 1)
	w.testBots = nil // yapay zekâsını bu test sürer
	p.bot.noBuff = true
	m := testMonster(w, kod, 300, 306) // şehrin (güvenli bölge) dışında
	start := time.Now()
	lim := 150 * time.Second
	if os.Getenv("PVE_SIM_IZ") != "" {
		lim = 6 * time.Second
	}
	deadline := start.Add(lim)
	low := int32(math.MaxInt32)
	p.target = m.ID
	for time.Now().Before(deadline) {
		time.Sleep(100*time.Millisecond + simAdim)
		now := time.Now()
		w.pveBotStep(p, m, now)
		w.doTick()
		low = min(low, p.HP)
		if os.Getenv("PVE_SIM_IZ") != "" && int(time.Since(start).Seconds()*10)%20 == 0 {
			t.Logf("%.0f sn: bot %d/%d (%.1f, %.1f) hedef %d, canavar %d/%d (%.1f, %.1f) ölü %v", time.Since(start).Seconds(),
				p.HP, p.MaxHP, p.X, p.Z, p.target, m.HP, m.MaxHP, m.X, m.Z, m.Dead)
		}
		if m.Dead {
			return pveResult{secs: time.Since(start).Seconds(), lost: 1 - float64(low)/float64(p.MaxHP)}
		}
		if p.Dead {
			return pveResult{secs: -1, lost: 1, died: true}
		}
	}
	return pveResult{secs: -1, lost: 1 - float64(low)/float64(p.MaxHP)}
}

// pveBotStep: canavara karşı basit bot: menzilin %80'inde durur (canavar yaklaşırsa yerinde kalır), canı yarının
// altındaysa kendini iyileştirir, hazır olan en güçlü hasar skill'ini kullanır; normal saldırı sunucunun.
func (w *World) pveBotStep(p *Player, m *Monster, now time.Time) {
	if p.Dead || m.Dead {
		return
	}
	reach := float32(w.meleeRange(p))
	keep := max(reach*0.8, 1.5)
	d := float32(math.Sqrt(float64(dist2(p.X, p.Z, m.X, m.Z))))
	if d > reach { // Okçu da kaçmadan menzilinden vurur (kaçarsa canavar evine döner ve canı dolar)
		dx, dz := p.X-m.X, p.Z-m.Z
		l := max(d, 0.01)
		w.teleport(p, m.X+dx/l*keep, m.Z+dz/l*keep)
		d = keep
	}
	p.target = m.ID
	if now.Before(p.gcdUntil) {
		return
	}
	if float64(p.HP) < float64(p.MaxHP)*0.5 {
		for _, sk := range p.bot.skills {
			if sk.Tur == gamedata.SkillHeal && w.skillReady(p, sk, now) {
				w.castBot(p, sk, p.ID, nil)
				return
			}
		}
	}
	for _, sk := range p.bot.skills {
		if sk.Tur != gamedata.SkillDamage || !w.skillReady(p, sk, now) || sk.BuffBozma {
			continue
		}
		r := w.skillRange(p, sk) + float32(w.data.Genel.Dovus.MenzilPayi) + m.radius()
		if sk.Alan == gamedata.AreaAroundSelf && sk.Hareket == "" {
			r = float32(sk.Yaricap) + m.radius()
		}
		if sk.Hareket != "" || d > r {
			continue // hareketli skill'ler (Atılım, Kaçış Atışı) canavar ölçümünü bozmasın
		}
		var pt *pb.Vec2
		if sk.Alan == gamedata.AreaGround {
			pt = &pb.Vec2{X: m.X, Z: m.Z}
		}
		w.castBot(p, sk, m.ID, pt)
		return
	}
}

// pveMonsters: L seviyesine en yakın normal, elit ve bekçi canavar kodları (yoksa boş).
func pveMonsters(d *gamedata.Data, lvl int32) (normal, elite, guard string) {
	best := map[string]int32{"n": 1 << 30, "e": 1 << 30, "b": 1 << 30}
	for _, m := range d.MonsterOrder {
		if m.Boss {
			continue
		}
		role := "n"
		switch {
		case m.Bekci:
			role = "b"
		case float64(m.HP) > 2*(2.5*float64(m.Seviye.Min*m.Seviye.Min)+10*float64(m.Seviye.Min)+40):
			role = "e"
		}
		gap := m.Seviye.Min - lvl
		if gap < 0 {
			gap = -gap
		}
		if gap < best[role] {
			best[role] = gap
			switch role {
			case "n":
				normal = m.Kod
			case "e":
				elite = m.Kod
			case "b":
				guard = m.Kod
			}
		}
	}
	return
}

func TestPvESim(t *testing.T) {
	if os.Getenv("PVE_SIM") == "" {
		t.Skip("PVE_SIM=1 ile çalışır (uzun)")
	}
	d := loadTestData()
	levels := []int32{10, 20, 30, 45, 60}
	if v := os.Getenv("PVE_SIM_SEVIYE"); v != "" {
		levels = nil
		for _, s := range strings.Split(v, ",") {
			if n, err := strconv.Atoi(strings.TrimSpace(s)); err == nil {
				levels = append(levels, int32(n))
			}
		}
	}
	rep, plus := 3, 3
	if n, err := strconv.Atoi(os.Getenv("PVE_SIM_TEKRAR")); err == nil && n > 0 {
		rep = n
	}
	if n, err := strconv.Atoi(os.Getenv("PVE_SIM_ARTI")); err == nil && n >= 0 {
		plus = n
	}
	type key struct {
		b    int
		lvl  int32
		role int
	}
	res := map[key][]pveResult{}
	var mu sync.Mutex
	var wg sync.WaitGroup
	sem := make(chan struct{}, 8)
	roleNames := []string{"normal", "elit", "bekçi"}
	monsters := map[int32][3]string{}
	for _, lvl := range levels {
		n, e, g := pveMonsters(d, lvl)
		monsters[lvl] = [3]string{n, e, g}
		for bi, bb := range botBuilds {
			for ri, kod := range []string{n, e, g} {
				if kod == "" {
					continue
				}
				for range rep {
					wg.Add(1)
					go func() {
						defer wg.Done()
						sem <- struct{}{}
						defer func() { <-sem }()
						r := pveFight(t, bb, lvl, kod, plus)
						mu.Lock()
						res[key{bi, lvl, ri}] = append(res[key{bi, lvl, ri}], r)
						mu.Unlock()
					}()
				}
			}
		}
	}
	wg.Wait()
	var sb strings.Builder
	for _, lvl := range levels {
		ms := monsters[lvl]
		sb.WriteString(fmt.Sprintf("\n\nSeviye %d (eşya +%d): normal %s, elit %s, bekçi %s — öldürme sn / kaybedilen can %%", lvl, plus,
			monsterLabel(d, ms[0]), monsterLabel(d, ms[1]), monsterLabel(d, ms[2])))
		sb.WriteString("\ntarz")
		for _, rn := range roleNames {
			sb.WriteString(" | " + rn)
		}
		for bi, bb := range botBuilds {
			sb.WriteString("\n" + buildName(d, bb))
			for ri := range roleNames {
				rs := res[key{bi, lvl, ri}]
				if len(rs) == 0 {
					sb.WriteString(" | -")
					continue
				}
				var secs []float64
				lost, died := 0.0, 0
				for _, r := range rs {
					if r.died {
						died++
					} else if r.secs >= 0 {
						secs = append(secs, r.secs)
					}
					lost += r.lost
				}
				cell := "ölmedi"
				if len(secs) > 0 {
					slices.Sort(secs)
					sum := 0.0
					for _, s := range secs {
						sum += s
					}
					cell = fmt.Sprintf("%.0f sn", sum/float64(len(secs)))
				}
				cell += fmt.Sprintf(" / %.0f%%", 100*lost/float64(len(rs)))
				if died > 0 {
					cell += fmt.Sprintf(" (%d/%d öldü)", died, len(rs))
				}
				sb.WriteString(" | " + cell)
			}
		}
	}
	t.Log(sb.String())
}

func monsterLabel(d *gamedata.Data, kod string) string {
	if m := d.Monsters[kod]; m != nil {
		return fmt.Sprintf("%s (%d)", m.Ad, m.Seviye.Min)
	}
	return "-"
}
