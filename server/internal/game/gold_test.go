package game

import (
	"testing"
	"time"
)

// Gold 5 katına çıktı (Yavuz, 18.12.2026): 50. seviye bir canavarın düşürdüğü Gold eski değerin 5 katı olmalı.
// Eski aralıklar: kor_lordu (seviye 50) [4920, 8200], karabasan (seviye 50-52) [246, 410].
func TestLevel50MonsterGoldIsFiveTimesOld(t *testing.T) {
	eski := map[string][2]int64{"kor_lordu": {4920, 8200}, "karabasan": {246, 410}}
	for kod, old := range eski {
		w := testWorld()
		p, _ := join(t, w, 1, "Ayse", 100, 100)
		def := w.data.Monsters[kod]
		if def == nil {
			t.Fatalf("%s yok", kod)
		}
		if def.Gold[0] != old[0]*5 || def.Gold[1] != old[1]*5 {
			t.Fatalf("%s Gold aralığı eskinin 5 katı olmalı: %v, beklenen [%d %d]", kod, def.Gold, old[0]*5, old[1]*5)
		}
		lo, hi := int64(-1), int64(0)
		for i := 0; i < 300; i++ {
			m := testMonster(w, kod, 101, 100)
			for m.Level != 50 { // aralıklı seviyede 50'ye denk gelene kadar yeniden doğur
				w.respawnMonster(m, time.Now())
			}
			clear(w.chests)
			w.rewardKill(p, m)
			delete(w.monsters, m.ID)
			if len(w.chests) != 1 {
				t.Fatalf("%s: bir sandık düşmeli, %d", kod, len(w.chests))
			}
			for _, c := range w.chests {
				if lo < 0 || c.gold < lo {
					lo = c.gold
				}
				hi = max(hi, c.gold)
			}
		}
		if lo < old[0]*5 || hi > old[1]*5 {
			t.Fatalf("%s: 50. seviyede Gold [%d, %d] içinde olmalı, görülen [%d, %d]", kod, old[0]*5, old[1]*5, lo, hi)
		}
		if hi <= old[1] {
			t.Fatalf("%s: Gold eski en çok değerin (%d) üstüne çıkmalı, görülen en çok %d", kod, old[1], hi)
		}
	}
}
