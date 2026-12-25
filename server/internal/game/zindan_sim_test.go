package game

import (
	"fmt"
	"math"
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

// Zindan ölçümü: oyuncuları test sürer (yürür, en yakın yaratığa saldırır, skill ve iksir kullanır), kiralık botları
// oyunun kendi yapay zekâsı. Saat sahtedir (synctest).
//
//	ZINDAN_SIM=1 go test -run TestZindanSim -v -timeout 30m ./internal/game
//
// ZINDAN_SIM_TEKRAR (varsayılan 2), ZINDAN_SIM_SEVIYE: seviyeler (virgülle; varsayılan 10,30,60).

type zindanSonuc struct {
	won    bool
	secs   float64
	deaths int
	odalar []float64 // her kapının açıldığı saniye
	left   float64   // kazanılamadıysa boss'un kalan canı
}

func zindanKos(t *testing.T, lvl int32, plus int, builds []botBuild, hires []string, tohum uint64) (r zindanSonuc) {
	synctest.Test(t, func(t *testing.T) {
		w := testWorld()
		w.rng = rand.New(rand.NewPCG(tohum, 11))
		c := w.data.Zindan
		var ps []*Player
		ai := map[*Player]*testBot{}
		for i, b := range builds {
			p, tc := joinFaction(t, w, int64(i+1), fmt.Sprintf("Oyuncu%d", i), 1, 590, 600)
			defer func() { w.removePlayer(p, "bitti"); tc.conn.Close(); tc.drain() }()
			p.Class, p.Level = b.class, lvl
			p.bot = &testBot{yol: b.yol}
			ai[p] = p.bot
			w.outfitBot(p, lvl, plus)
			p.bot.hpPotion, p.bot.mpPotion = bestPotions(w.data)
			p.inv.Add(w.data, p.bot.hpPotion, 2000)
			p.inv.Add(w.data, p.bot.mpPotion, 2000)
			w.recalc(p)
			p.HP, p.MP = p.MaxHP, p.dv.MaxMP
			p.bot = nil
			p.gold = 1 << 40
			ps = append(ps, p)
		}
		if len(ps) > 1 {
			makeParty(t, w, ps...)
		}
		for _, k := range hires {
			w.handleHire(ps[0], &pb.HireRequest{Kind: k})
		}
		w.handleDungeonEnter(ps[0])
		z := w.zindanOf(ps[0])
		for _, p := range ps[1:] {
			w.handleEventReply(p, &pb.EventReply{EventId: zindanEventID, Accept: true})
		}
		dead := map[*Player]bool{}
		opened := 0
		for !z.closed && !z.won {
			time.Sleep(hireSimTick)
			now := time.Now()
			for _, p := range ps {
				if p.Dead != dead[p] {
					if dead[p] = p.Dead; p.Dead {
						r.deaths++
					}
				}
				if p.Dead {
					if now.Sub(p.diedAt) > 5*time.Second {
						w.handleRevive(p)
					}
					continue
				}
				if w.zindanOf(p) != z || z.opened == 0 {
					continue
				}
				zindanAdim(w, z, p, ai[p], ps, now)
			}
			w.doTick()
			if z.opened != opened {
				opened = z.opened
				r.odalar = append(r.odalar, now.Sub(z.started).Seconds())
			}
		}
		r.won, r.secs = z.won, time.Since(z.started).Seconds()
		if !z.won {
			r.left = 1
			if z.boss != nil {
				r.left = float64(z.boss.HP) / float64(z.boss.MaxHP)
			}
		}
		_ = c
	})
	return
}

// zindanAdim: oyuncunun bir adımı: en yakın yaratığa yürür (yolu bularak), vurur, iksir ve skill kullanır.
func zindanAdim(w *World, z *zindanRun, p *Player, ai *testBot, team []*Player, now time.Time) {
	var m *Monster
	best := math.MaxFloat64
	for _, q := range z.ev.monsters {
		if q.Dead || q.state == mReturn {
			continue
		}
		d := math.Sqrt(float64(dist2(p.X, p.Z, q.X, q.Z)))
		if q.target == p.ID {
			d -= 8 // üstündekini bırakmaz
		}
		if q.ID == p.target {
			d -= 6
		}
		if d < best {
			m, best = q, d
		}
	}
	p.bot = ai
	defer func() { p.bot = nil }()
	if m == nil {
		p.target = 0
		return
	}
	reach := float32(w.meleeRange(p)) + m.radius()
	if d := float32(math.Sqrt(float64(dist2(p.X, p.Z, m.X, m.Z)))); d > reach*0.95 {
		ai.goal = &[2]float32{m.X, m.Z}
	} else {
		ai.goal = nil
	}
	w.botPotions(p, now)
	if ai.goal == nil || p.target == m.ID {
		if p.target != m.ID {
			w.handleAttack(p, &pb.AttackRequest{TargetId: m.ID})
		}
		w.bossBotCast(p, team, m, now)
	}
	w.botMove(p, now, 0.1)
}

func TestZindanSim(t *testing.T) {
	if os.Getenv("ZINDAN_SIM") == "" {
		t.Skip("ZINDAN_SIM=1 ile çalışır (uzun)")
	}
	rep := 2
	if n, err := strconv.Atoi(os.Getenv("ZINDAN_SIM_TEKRAR")); err == nil && n > 0 {
		rep = n
	}
	levels := []int32{10, 30, 60}
	if v := os.Getenv("ZINDAN_SIM_SEVIYE"); v != "" {
		levels = nil
		for _, s := range strings.Split(v, ",") {
			n, _ := strconv.Atoi(s)
			levels = append(levels, int32(n))
		}
	}
	sav, buy, okc, sif := hireKindOf("savasci").build, hireKindOf("buyucu").build, hireKindOf("okcu").build, hireKindOf("saglikci").build
	groups := []struct {
		ad     string
		builds []botBuild
		hires  []string
	}{
		{"tek Savaşçı", []botBuild{sav}, nil},
		{"tek Büyücü", []botBuild{buy}, nil},
		{"tek Okçu", []botBuild{okc}, nil},
		{"Savaşçı + 3 bot", []botBuild{sav}, []string{"savasci", "buyucu", "saglikci"}},
		{"Büyücü + 3 bot", []botBuild{buy}, []string{"savasci", "okcu", "saglikci"}},
		{"2 kişi", []botBuild{sav, buy}, nil},
		{"4 kişi", []botBuild{sav, buy, okc, sif}, nil},
	}
	var wg sync.WaitGroup
	var mu sync.Mutex
	sem := make(chan struct{}, 4)
	out := map[string][]zindanSonuc{}
	for _, lvl := range levels {
		for _, g := range groups {
			for i := range rep {
				wg.Add(1)
				go func() {
					defer wg.Done()
					sem <- struct{}{}
					defer func() { <-sem }()
					r := zindanKos(t, lvl, 3, g.builds, g.hires, uint64(i+1))
					mu.Lock()
					k := fmt.Sprint(lvl, g.ad)
					out[k] = append(out[k], r)
					mu.Unlock()
				}()
			}
		}
	}
	wg.Wait()
	for _, lvl := range levels {
		var sb strings.Builder
		fmt.Fprintf(&sb, "\nsv %d (+3 dükkân eşyası)", lvl)
		for _, g := range groups {
			fmt.Fprintf(&sb, "\n  %-16s", g.ad)
			for _, r := range out[fmt.Sprint(lvl, g.ad)] {
				if r.won {
					fmt.Fprintf(&sb, " | %4.1f dk", r.secs/60)
				} else {
					fmt.Fprintf(&sb, " | OLMADI boss %%%.0f", 100*r.left)
				}
				fmt.Fprintf(&sb, " ölüm %d (kapılar", r.deaths)
				for _, o := range r.odalar {
					fmt.Fprintf(&sb, " %.1f", o/60)
				}
				sb.WriteString(")")
			}
		}
		t.Log(sb.String())
	}
}
