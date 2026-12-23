package game

import (
	"fmt"
	"math/rand/v2"
	"os"
	"strconv"
	"strings"
	"sync"
	"testing"
	"testing/synctest"
	"time"

	"mmo/internal/pb"
)

// Kiralık bot ölçümü (Yavuz isteği 23.12.2026: "bunlarla birlikte bosslara saldırırsa kesebiliyor mu?"). Oyuncuyu test
// sürer (Saldır'a basar, skill ve iksir kullanır), botları oyunun kendi yapay zekâsı. Saat sahtedir (synctest):
// dakikalarca süren dövüş işlemcinin hızında biter.
//
//	KIRALIK_SIM=1 go test -run TestHireSim -v -timeout 30m ./internal/game
//
// KIRALIK_SIM_BOSS: boss kodları (virgülle; varsayılan hepsi), KIRALIK_SIM_TEKRAR (varsayılan 4),
// KIRALIK_SIM_SEVIYE: oyuncunun seviyesi, KIRALIK_SIM_GERI=1: bossu botlar karşılar, KIRALIK_SIM_YALNIZ: "boss" ya da "canavar".
// KIRALIK_SIM_CARPAN: "saldırı,can,şifa" çarpanlarını dosyadakinin yerine dener.

// hireSimTick: tam 100 ms olursa beklemeler hep tick sınırına denk gelir ve canavar bir tick geç vurur; gerçek sunucudaki
// gibi biraz uzun.
const hireSimTick = 101 * time.Millisecond

type hireOwner struct {
	build botBuild
	lvl   int32
	plus  int
	buff  bool   // üç SC'yi de okur
	geri  bool   // Saldır'a basıp 3 sn uzakta durur: bossu botlar karşılar
	tohum uint64 // sahte saat hep aynı anda başladığı için zarlar elle tohumlanır
}

func hireSimWorld(t *testing.T, o hireOwner, kinds []string) (*World, *Player, *testBot, func()) {
	w := testWorld()
	w.rng = rand.New(rand.NewPCG(o.tohum, 7))
	w.data.Genel.Kiralik.EnFazlaSeviye = 0 // sınırın üstünü de ölçebilelim
	if v := strings.Split(os.Getenv("KIRALIK_SIM_CARPAN"), ","); len(v) == 3 {
		k := &w.data.Genel.Kiralik
		k.SaldiriCarpani, _ = strconv.ParseFloat(v[0], 64)
		k.CanCarpani, _ = strconv.ParseFloat(v[1], 64)
		k.SifaCarpani, _ = strconv.ParseFloat(v[2], 64)
	}
	p, tc := joinFaction(t, w, 1, "Oyuncu", 1, 590, 600)
	p.Class, p.Level = o.build.class, o.lvl
	ai := &testBot{yol: o.build.yol}
	p.bot = ai
	w.outfitBot(p, o.lvl, o.plus)
	ai.hpPotion, ai.mpPotion = bestPotions(w.data)
	p.inv.Add(w.data, ai.hpPotion, 1000)
	p.inv.Add(w.data, ai.mpPotion, 1000)
	if o.buff {
		for _, it := range w.data.ItemOrder {
			if it.IsBuffScroll() {
				p.inv.Add(w.data, it.Kod, 20)
			}
		}
	}
	w.recalc(p)
	p.HP, p.MP = p.MaxHP, p.dv.MaxMP
	w.botScrolls(p)
	p.HP = p.MaxHP
	p.bot = nil
	p.gold = 1 << 40
	for _, k := range kinds {
		w.handleHire(p, &pb.HireRequest{Kind: k})
	}
	if len(p.progress.Kiralik) != len(kinds) {
		t.Fatalf("botlar kiralanamadı: %d", len(p.progress.Kiralik))
	}
	return w, p, ai, func() { w.removePlayer(p, "bitti"); tc.conn.Close(); tc.drain() }
}

// hireOwnerStep: oyuncunun bir adımı: menziline girer, Saldır'a basar, iksir içer, skill basar.
func hireOwnerStep(w *World, p *Player, ai *testBot, m *Monster, now time.Time) {
	if p.Dead {
		return
	}
	p.bot = ai
	defer func() { p.bot = nil }()
	r := float32(w.meleeRange(p))
	if !within(p.X, p.Z, m.X, m.Z, r+0.5) {
		w.teleport(p, m.X-r*0.8, m.Z)
	}
	if p.target != m.ID {
		w.handleAttack(p, &pb.AttackRequest{TargetId: m.ID})
	}
	w.botPotions(p, now)
	w.bossBotCast(p, []*Player{p}, m, now)
}

func hireBossFight(t *testing.T, kod string, o hireOwner, kinds []string) (r bossSimResult) {
	synctest.Test(t, func(t *testing.T) {
		w, p, ai, done := hireSimWorld(t, o, kinds)
		defer done()
		if o.geri {
			w.teleport(p, 570, 600)
		}
		boss := testMonster(w, kod, 600, 600)
		start := time.Now()
		r = bossSimResult{secs: -1, hpLeft: 1}
		pot := p.inv.Count(ai.hpPotion)
		dead := map[uint32]bool{}
		for time.Since(start) < 20*time.Minute && !p.Dead && !boss.Dead {
			time.Sleep(hireSimTick)
			if o.geri && time.Since(start) < 3*time.Second {
				p.target = boss.ID // Saldır'a bastı ama daha menzilde değil
			} else {
				hireOwnerStep(w, p, ai, boss, time.Now())
			}
			w.doTick()
			for _, c := range p.progress.Kiralik {
				if c.bot != nil && c.bot.Dead != dead[c.bot.ID] {
					if dead[c.bot.ID] = c.bot.Dead; c.bot.Dead {
						r.dead++
					}
				}
			}
			if boss.state == mChase {
				r.hpLeft = float64(boss.HP) / float64(boss.MaxHP)
			}
		}
		r.el = time.Since(start).Seconds()
		r.potions = int(pot - p.inv.Count(ai.hpPotion))
		if boss.Dead {
			r.secs = r.el
		}
	})
	return
}

// hireGrind: oyuncu 5 dakika boyunca kendi seviyesindeki normal canavarları art arda keser; dakikada kaç canavar.
func hireGrind(t *testing.T, kod string, o hireOwner, kinds []string) (perMin float64, died bool) {
	synctest.Test(t, func(t *testing.T) {
		w, p, ai, done := hireSimWorld(t, o, kinds)
		defer done()
		start, n := time.Now(), 0
		for time.Since(start) < 5*time.Minute && !p.Dead {
			m := testMonster(w, kod, p.X+12, p.Z) // sıradaki canavar 12 m ötede: oyuncu 2 sn yürür
			for range 20 {
				time.Sleep(hireSimTick)
				w.doTick()
			}
			for !m.Dead && !p.Dead && time.Since(start) < 5*time.Minute {
				time.Sleep(hireSimTick)
				hireOwnerStep(w, p, ai, m, time.Now())
				w.doTick()
			}
			if m.Dead {
				n++
				delete(w.monsters, m.ID)
				w.grid.Remove(&m.Entity)
			}
			if p.X > 850 {
				w.teleport(p, 590, 600)
			}
		}
		perMin, died = float64(n)/time.Since(start).Minutes(), p.Dead
	})
	return
}

func TestHireSim(t *testing.T) {
	if os.Getenv("KIRALIK_SIM") == "" {
		t.Skip("KIRALIK_SIM=1 ile çalışır (uzun)")
	}
	d := loadTestData()
	rep := 4
	if n, err := strconv.Atoi(os.Getenv("KIRALIK_SIM_TEKRAR")); err == nil && n > 0 {
		rep = n
	}
	kods := []string{"demir_tulpar", "sahmeran", "tepegoz", "kara_cam_kolosu", "lav_titani", "kul_ejderi"}
	if v := os.Getenv("KIRALIK_SIM_BOSS"); v != "" {
		kods = strings.Split(v, ",")
	}
	teams := [][]string{nil, {"savasci"}, {"savasci", "saglikci"}, {"savasci", "buyucu", "saglikci"}, {"savasci", "hancer", "okcu"}}
	var mu sync.Mutex
	var wg sync.WaitGroup
	sem := make(chan struct{}, 4)
	run := func(fn func()) {
		wg.Add(1)
		go func() {
			defer wg.Done()
			sem <- struct{}{}
			defer func() { <-sem }()
			fn()
		}()
	}
	only := os.Getenv("KIRALIK_SIM_YALNIZ")
	if only == "canavar" {
		kods = nil
	}
	bosses := map[string][]bossSimResult{}
	grind := map[string][]float64{}
	deaths := map[string]int{}
	key := func(kod string, strong bool, bi, ti int) string { return fmt.Sprint(kod, strong, bi, ti) }
	for _, kod := range kods {
		for _, strong := range []bool{false, true} {
			for bi, bb := range botBuilds {
				for ti, team := range teams {
					o := hireOwner{build: bb, lvl: min(d.Monsters[kod].Seviye.Min+3, d.MaxLevel), plus: 3}
					if strong {
						o.lvl, o.plus, o.buff = bossSoloLevel(d, kod), 5, true
					}
					if v, err := strconv.Atoi(os.Getenv("KIRALIK_SIM_SEVIYE")); err == nil {
						o.lvl = int32(v)
					}
					o.geri = os.Getenv("KIRALIK_SIM_GERI") != ""
					for i := range rep {
						o := o
						o.tohum = uint64(i + 1)
						run(func() {
							r := hireBossFight(t, kod, o, team)
							mu.Lock()
							bosses[key(kod, strong, bi, ti)] = append(bosses[key(kod, strong, bi, ti)], r)
							mu.Unlock()
						})
					}
				}
			}
		}
	}
	levels := []int32{5, 10, 20, 30, 45, 60}
	if only == "boss" {
		levels = nil
	}
	for _, lvl := range levels {
		n, _, _ := pveMonsters(d, lvl)
		for _, bb := range botBuilds {
			for ti, team := range teams {
				run(func() {
					g, died := hireGrind(t, n, hireOwner{build: bb, lvl: lvl, plus: 3, tohum: 1}, team)
					mu.Lock()
					grind[key(n, false, int(lvl), ti)] = append(grind[key(n, false, int(lvl), ti)], g)
					if died {
						deaths[key(n, false, int(lvl), ti)]++
					}
					mu.Unlock()
				})
			}
		}
	}
	wg.Wait()
	name := func(team []string) string {
		if len(team) == 0 {
			return "botsuz"
		}
		return strings.Join(team, "+")
	}
	for _, kod := range kods {
		m := d.Monsters[kod]
		var sb strings.Builder
		fmt.Fprintf(&sb, "\n%s: sv %d, can %d, saldırı %d", m.Ad, m.Seviye.Min, m.HP, m.Saldiri)
		for _, strong := range []bool{false, true} {
			what := "olağan (+3, SC'siz)"
			if strong {
				what = "güçlü (+5, SC'li, haritanın üst seviyesi)"
			}
			for ti, team := range teams {
				fmt.Fprintf(&sb, "\n  %s · %-28s", what, name(team))
				for bi, bb := range botBuilds {
					win, secs, left, dead := 0, 0.0, 0.0, 0
					for _, r := range bosses[key(kod, strong, bi, ti)] {
						dead += r.dead
						if r.secs >= 0 {
							win++
							secs += r.secs
						} else {
							left += r.hpLeft
						}
					}
					fmt.Fprintf(&sb, " | %s %d/%d", buildName(d, bb), win, rep)
					if win > 0 {
						fmt.Fprintf(&sb, " %.0fsn", secs/float64(win))
					}
					if win < rep {
						fmt.Fprintf(&sb, " kalan%%%.0f", 100*left/float64(rep-win))
					}
					fmt.Fprintf(&sb, " ölen%.1f", float64(dead)/float64(rep))
				}
			}
		}
		t.Log(sb.String())
	}
	var sb strings.Builder
	sb.WriteString("\nNormal canavar, dakikada kesilen (altı oyun tarzının ortalaması) ve kazanç")
	for _, lvl := range levels {
		n, _, _ := pveMonsters(d, lvl)
		m := d.Monsters[n]
		gold := float64(m.Gold[0]+m.Gold[1]) / 2
		fmt.Fprintf(&sb, "\n  sv %d (%s, %.0f Gold, bot fiyatı %d):", lvl, monsterLabel(d, n), gold, d.Genel.Kiralik.Price(lvl, d.MaxLevel))
		for ti, team := range teams {
			k, sum := key(n, false, int(lvl), ti), 0.0
			for _, g := range grind[k] {
				sum += g
			}
			avg := sum / float64(len(grind[k]))
			fmt.Fprintf(&sb, " | %s %.1f (%.0f Gold/sa, ölen %d)", name(team), avg, avg*60*gold, deaths[k])
		}
	}
	t.Log(sb.String())
}
