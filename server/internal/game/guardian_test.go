package game

import (
	"math/rand/v2"
	"testing"
	"time"
)

func at(h, m int) time.Time { return time.Date(2026, 12, 16, h, m, 0, 0, istanbul) }

// Kurgu 13.7: 03:12'de çıkıp 05:00'te kesilen bekçi 08-16 diliminde çıkar; 13:40'ta çıkıp 16:00'yı geçerek
// 20:00'de kesilen bekçi üçüncü dilimin hakkını da yemiştir, ertesi gün 00-08 diliminde çıkar.
func TestGuardianSlots(t *testing.T) {
	w := testWorld()
	w.rng = rand.New(rand.NewPCG(7, 8))
	in := func(got, from, to time.Time) bool { return !got.Before(from) && got.Before(to) }
	for range 200 {
		if got := w.guardianSpawnTime(at(5, 0), 1); !in(got, at(8, 0), at(16, 0)) {
			t.Fatalf("05:00'te kesilen bekçi 08-16 arasında çıkmalı: %v", got)
		}
		if got := w.guardianSpawnTime(at(20, 0), 1); !in(got, at(24, 0), at(32, 0)) {
			t.Fatalf("20:00'de kesilen bekçi ertesi gün 00-08 arasında çıkmalı: %v", got)
		}
		if got := w.guardianSpawnTime(at(10, 30), 0); !in(got, at(10, 30), at(16, 0)) {
			t.Fatalf("açılışta bekçi bu dilimin kalanında çıkmalı: %v", got)
		}
	}
}

// Bekçi açılışta doğmaz; zamanı gelince doğar, kesilince bir sonraki dilimde yeniden çıkar.
func TestGuardianSpawnAndKill(t *testing.T) {
	w := testWorld()
	w.data = loadTestData()
	w.Populate()
	var g *Monster
	for _, m := range w.monsters {
		if m.def.Kod == "haydut_reisi" {
			g = m
		}
	}
	if g == nil || !g.Dead || g.inGrid {
		t.Fatalf("bekçi açılışta doğmamalı: %+v", g)
	}
	_, end := w.guardianSlot(time.Now())
	if g.respawnAt.Before(time.Now().Add(-time.Second)) || !g.respawnAt.Before(end) {
		t.Fatalf("bekçi bu dilimde çıkmalı: %v (dilim sonu %v)", g.respawnAt, end)
	}
	w.respawnMonster(g, time.Now())
	w.killMonster(g, time.Now())
	_, nextEnd := w.guardianSlot(end.Add(time.Minute))
	if g.respawnAt.Before(end) || !g.respawnAt.Before(nextEnd) {
		t.Fatalf("kesilen bekçi sonraki dilimde çıkmalı: %v", g.respawnAt)
	}
}
