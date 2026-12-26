package game

import (
	"math/rand/v2"
	"os"
	"testing"
	"testing/synctest"
	"time"
)

// TestHazineSim: hazine nöbetçileri dört sınıfa ne kadar zor (HAZINE_SIM=1). Oyuncu +3 takımlı bot.
func TestHazineSim(t *testing.T) {
	if os.Getenv("HAZINE_SIM") == "" {
		t.Skip("HAZINE_SIM=1 ile çalışır")
	}
	for _, sv := range []int32{10, 20, 30, 45, 60} {
		for _, tur := range []string{"savasci", "okcu", "buyucu", "saglikci"} {
			for _, kadim := range []bool{false, true} {
				yenen, sure, can := 0, 0.0, 0.0
				const n = 6
				for i := range n {
					synctest.Test(t, func(t *testing.T) {
						w := testWorld()
						w.rng = rand.New(rand.NewPCG(uint64(i), 3))
						w.monsters = map[uint32]*Monster{}
						p, tc := joinFaction(t, w, 1, "Kazici", 1, 590, 600)
						defer func() { w.removePlayer(p, "bitti"); tc.conn.Close(); tc.drain() }()
						b := hireKindOf(tur).build
						p.Class, p.Level = b.class, sv
						ai := &testBot{yol: b.yol}
						p.bot = ai
						w.outfitBot(p, sv, 3)
						ai.hpPotion, ai.mpPotion = bestPotions(w.data)
						p.inv.Add(w.data, ai.hpPotion, 200)
						p.inv.Add(w.data, ai.mpPotion, 200)
						w.recalc(p)
						p.HP, p.MP = p.MaxHP, p.dv.MaxMP
						p.bot = nil
						time.Sleep(time.Minute)
						p.loadingUntil = time.Time{}
						w.data.Hazine.DevamSans = 0
						if !w.hazineVer(p, 1, kadim, time.Now()) {
							t.Fatal("yer yok")
						}
						hazineyeKoy(w, p, p.hazineHaritasi(), 0)
						w.handleTreasureDig(p)
						basla, enAz := time.Now(), 1.0
						for p.hazineHaritasi() != nil && !p.Dead && time.Since(basla) < 200*time.Second {
							time.Sleep(hireSimTick)
							if s := p.hazine; s != nil && s.evre == hazineDovus {
								kuleAdim(w, s.mobs, p, ai, time.Now())
							}
							w.doTick()
							enAz = min(enAz, float64(p.HP)/float64(p.MaxHP))
						}
						if p.hazineHaritasi() == nil {
							yenen++
							sure += time.Since(basla).Seconds()
							can += enAz
						}
					})
				}
				ad := "sade "
				if kadim {
					ad = "kadim"
				}
				k := float64(max(1, yenen))
				t.Logf("sv %d %-9s %s: %d/%d yendi, %.0f sn, en düşük can %%%.0f", sv, tur, ad, yenen, n, sure/k, 100*can/k)
			}
		}
	}
}
