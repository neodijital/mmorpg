package game

import (
	"fmt"
	"os"
	"strconv"
	"strings"
	"sync"
	"testing"
	"time"

	"mmo/internal/pb"
)

// Saniye başı hasar ölçümü (Yavuz isteği 20.12.2026, ana skill + animasyon kilidi): her oyun tarzı, karşılık vermeyen
// ve ölmeyen bir kuklaya (kendi seviyesindeki normal canavar) DPS_OLCUM_SN saniye (varsayılan 60) vurur; TestPvESim'in
// botu (hazır olan en güçlü hasar skill'i, ana skill en son) ve sunucunun normal saldırısı. Saniyedeki hasar ve MP
// eski ve yeni kuralla karşılaştırılır. DPS_OLCUM_TEKRAR: tekrar sayısı (ortalaması yazılır). Saat sahtedir (sim_saat_test.go); yalnız DPS_OLCUM=1 ile:
//
//	DPS_OLCUM=1 go test -run TestDPSOlcum -v -timeout 30m ./internal/game
func TestDPSOlcum(t *testing.T) {
	if os.Getenv("DPS_OLCUM") == "" {
		t.Skip("DPS_OLCUM=1 ile çalışır")
	}
	secs := 60.0
	if v, err := strconv.ParseFloat(os.Getenv("DPS_OLCUM_SN"), 64); err == nil && v > 0 {
		secs = v
	}
	rep := 1
	if n, err := strconv.Atoi(os.Getenv("DPS_OLCUM_TEKRAR")); err == nil && n > 0 {
		rep = n
	}
	levels := []int32{10, 30, 60}
	d := loadTestData()
	type res struct{ dps, mps float64 }
	out := map[[2]int][]res{}
	var mu sync.Mutex
	var wg sync.WaitGroup
	sem := make(chan struct{}, 8)
	for li, lvl := range levels {
		kod, _, _ := pveMonsters(d, lvl)
		for bi, bb := range botBuilds {
			for range rep {
				wg.Add(1)
				go func() {
					defer wg.Done()
					sem <- struct{}{}
					defer func() { <-sem }()
					simSaati(t, func(t *testing.T) {
						w := pvpWorld()
						simHazirla(w)
						w.data.Maps[0].PvP = false
						cfg := &w.data.Genel.GM.TestBotlari
						cfg.Acik, cfg.Buff, cfg.EsyaSeviyesi, cfg.Arti, cfg.Iksir, cfg.DirilmeSn = true, false, lvl, 3, 0, 1e6
						gm := simOyuncu(t, w, "Yavuz", 950, 950)
						gm.gm = true
						p := w.spawnBuildBot(gm, true, 0, bb, pb.Faction(1), lvl, 300, 300, 0, 1)
						w.testBots = nil
						p.bot.noBuff = true
						m := testMonster(w, kod, 300, 306)
						m.HP, m.MaxHP = 1<<30, 1<<30
						spent := int64(0)
						start := time.Now()
						for time.Since(start).Seconds() < secs {
							time.Sleep(50*time.Millisecond + simAdim)
							now := time.Now()
							m.nextAttack = now.Add(time.Hour) // kukla: karşılık vermez
							p.MP = p.dv.MaxMP                 // MP bitmesin; harcananı say
							before := p.MP
							w.pveBotStep(p, m, now)
							if os.Getenv("DPS_OLCUM_KOMBO") != "" { // her skill'den sonra combo adımı
								botCombo(w, p)
							}
							spent += int64(before - p.MP)
							p.MP = p.dv.MaxMP
							w.doTick()
						}
						el := time.Since(start).Seconds()
						mu.Lock()
						out[[2]int{li, bi}] = append(out[[2]int{li, bi}], res{float64(m.MaxHP-m.HP) / el, float64(spent) / el})
						mu.Unlock()
					})
				}()
			}
		}
	}
	wg.Wait()
	var sb strings.Builder
	for li, lvl := range levels {
		sb.WriteString(fmt.Sprintf("\nSeviye %d: tarz | hasar/sn | MP/sn", lvl))
		for bi, bb := range botBuilds {
			var dps, mps float64
			rs := out[[2]int{li, bi}]
			for _, r := range rs {
				dps += r.dps / float64(len(rs))
				mps += r.mps / float64(len(rs))
			}
			sb.WriteString(fmt.Sprintf("\n  %s | %.0f | %.2f", buildName(d, bb), dps, mps))
		}
	}
	t.Log(sb.String())
}
