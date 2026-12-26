package game

import (
	"math"
	"os"
	"strconv"
	"testing"
	"time"

	"mmo/internal/pb"
)

func TestWaveLevelUp(t *testing.T) {
	w := testWorld()
	w.setupEvents(time.Now())
	ev := w.timedEvents[0]
	a, _ := join(t, w, 1, "Ayse", 300, 300)
	b, _ := join(t, w, 2, "Veli", 300, 300)
	startEvent(t, w, ev, a, b) // 12. seviye: canavarlar kendi hâlinde
	for _, m := range ev.monsters {
		if m.Level > m.def.Seviye.Max || m.goldMul > 1.5 {
			t.Fatalf("düşük seviyede güçlenmemeli: %d", m.Level)
		}
	}
	a.Level, b.Level = 60, 50 // ortalama 55, taban 18
	n := len(ev.monsters)
	w.nextWave(ev, time.Now())
	for _, m := range ev.monsters[n:] {
		if up := m.Level - 37; up < m.def.Seviye.Min || up > m.def.Seviye.Max {
			t.Fatalf("37 seviye almalı: %s %d", m.Name, m.Level)
		}
		l := float64(m.Level)
		if want := 2.5*l*l + 10*l + 40; math.Abs(float64(m.MaxHP)-want) > want*0.05 || m.HP != m.MaxHP {
			t.Fatalf("can o seviyenin sıradan canavarı kadar olmalı: %d, beklenen %.0f", m.MaxHP, want)
		}
		if m.goldMul < 5 || m.atk <= m.def.Saldiri*2 {
			t.Fatalf("saldırı ve Gold da artmalı: %d %.1f", m.atk, m.goldMul)
		}
	}
}

// TestDalgaSim: Canavar Dalgaları'nı botlarla baştan sona oynatır. DALGA_SIM=1 go test ./internal/game -run TestDalgaSim -v
func TestDalgaSim(t *testing.T) {
	if os.Getenv("DALGA_SIM") == "" {
		t.Skip("ölçüm: DALGA_SIM=1")
	}
	for _, taban := range []int32{0, 18} {
		for _, lvl := range []int32{12, 20, 35, 60} {
			for _, n := range []int{1, 3, 6} {
				simSaati(t, func(t *testing.T) { dalgaSim(t, taban, lvl, n) })
			}
		}
	}
}

func dalgaSim(t *testing.T, taban, lvl int32, n int) {
	w := testWorld()
	simHazirla(w)
	w.cfg.MaxPlayers = 50
	plus := 5
	if s := os.Getenv("DALGA_ARTI"); s != "" {
		plus, _ = strconv.Atoi(s)
	}
	cfg := &w.data.Genel.GM.TestBotlari
	cfg.Acik, cfg.Buff, cfg.EsyaSeviyesi, cfg.Arti, cfg.Iksir, cfg.DirilmeSn = true, false, lvl, plus, 1000, 1e6
	w.setupEvents(time.Now())
	ev := w.timedEvents[0]
	c := *ev.cfg
	c.SeviyeTaban = taban
	ev.cfg = &c
	cx, cz := c.Map.Entry()
	gm := simOyuncu(t, w, "GM", 300, 300)
	order := []int{0, 4, 3, 1, 2, 0}
	var ps []*Player
	for i := range n {
		p := w.spawnBuildBot(gm, true, i, botBuilds[order[i]], pb.Faction_FACTION_FIRST, lvl, cx, cz+float32(i), i, n)
		ps = append(ps, p)
	}
	w.testBots = nil
	for _, p := range ps {
		ev.joined[p.char.ID] = &eventEntry{p: p}
		p.event = ev
	}
	start := time.Now()
	deaths, lastHit := 0, map[uint32]time.Time{}
	w.nextWave(ev, start)
	xp0 := ps[0].gold
	for step := 0; time.Since(start) < 10*time.Minute; step++ {
		time.Sleep(100*time.Millisecond + simAdim)
		now := time.Now()
		alive := 0
		for _, m := range ev.monsters {
			if !m.Dead {
				alive++
			}
		}
		if alive == 0 && ev.wave >= len(c.Waves) {
			break
		}
		if ev.wave < len(c.Waves) && (alive == 0 || now.Sub(ev.waveAt) > 60*time.Second) {
			w.nextWave(ev, now)
		}
		for _, p := range ps {
			if p.Dead {
				if at, ok := lastHit[p.ID]; !ok {
					lastHit[p.ID] = now
					deaths++
				} else if now.Sub(at) > 10*time.Second {
					delete(lastHit, p.ID)
					p.Dead, p.HP = false, p.MaxHP
				}
				continue
			}
			var tg *Monster
			best := float32(math.MaxFloat32)
			for _, m := range ev.monsters {
				if d := dist2(p.X, p.Z, m.X, m.Z); !m.Dead && d < best {
					best, tg = d, m
				}
			}
			if tg == nil {
				continue
			}
			if r := max(1.5, float32(w.meleeRange(p))*0.8); !within(p.X, p.Z, tg.X, tg.Z, r+0.5) {
				d := float32(math.Sqrt(float64(best)))
				st := min(w.cfg.MoveSpeed*0.1, d-r*0.9)
				w.teleport(p, p.X+(tg.X-p.X)/d*st, p.Z+(tg.Z-p.Z)/d*st)
			}
			if p.target != tg.ID {
				w.handleAttack(p, &pb.AttackRequest{TargetId: tg.ID})
			}
			w.botPotions(p, now)
			w.bossBotCast(p, ps, tg, now)
		}
		w.doTick()
	}
	kalan := 0
	ev.countCleared()
	for _, m := range ev.monsters {
		if !m.Dead {
			kalan++
		}
	}
	t.Logf("taban %2d  sv %d  %d kişi: %3.0f sn, dalga %d, temizlenen %d, kalan canavar %d, ölüm %d, ilk oyuncu Gold %d",
		taban, lvl, n, time.Since(start).Seconds(), ev.wave, ev.cleared, kalan, deaths, ps[0].gold-xp0)
}
