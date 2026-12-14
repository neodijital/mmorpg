package game

import (
	"math/rand/v2"
	"testing"
)

func TestDropFactorLevelGap(t *testing.T) {
	d := loadTestData()
	rare := d.Items["domuz_derisi_eldiven"]
	potion := d.Items["kucuk_can_iksiri"]
	scroll := d.Items["hafif_parsomen"]
	cases := []struct {
		player int32
		want   float64
	}{{3, 1}, {6, 1}, {7, 0.8}, {8, 0.6}, {10, 0.2}, {11, 0}, {30, 0}}
	for _, c := range cases {
		// canavar 2. seviye: fark = oyuncu − 2
		if got := dropFactor(d, c.player, 2, false, rare); got < c.want-1e-9 || got > c.want+1e-9 {
			t.Errorf("oyuncu %d: nadir çarpan %.2f, beklenen %.2f", c.player, got, c.want)
		}
		if got := dropFactor(d, c.player, 2, false, scroll); got < c.want-1e-9 || got > c.want+1e-9 {
			t.Errorf("oyuncu %d: parşömen çarpan %.2f, beklenen %.2f", c.player, got, c.want)
		}
	}
	if dropFactor(d, 30, 2, false, potion) != 1 {
		t.Error("iksir seviye farkından etkilenmemeli")
	}
	if dropFactor(d, 60, 12, true, rare) != 1 {
		t.Error("bosslar seviye farkı kuralına girmemeli")
	}
}

// Boss her ölümde kesin eşyaları, listeden 1 (bonusla 2) unique eşyayı düşürür.
func TestBossDrops(t *testing.T) {
	w := testWorld()
	w.rng = rand.New(rand.NewPCG(1, 2))
	p, _ := join(t, w, 1, "Ayse", 640, 640)
	p.Level = 60 // yüksek seviye bile olsa boss'ta seviye farkı kuralı yok
	m := testMonster(w, "tepegoz", 641, 640)
	tiers := map[string]int{}
	for _, pool := range []string{"unique_k1", "unique_k2", "unique_k3"} {
		for _, he := range w.data.Pools[pool].Esyalar {
			tiers[he.Esya] = int(pool[len(pool)-1] - '0')
		}
	}
	const n = 2000
	byTier := map[int]int{}
	doubles := 0
	for range n {
		got := w.rollDrops(p, m)
		uniques, potions, scrolls := 0, 0, 0
		for _, ic := range got {
			it := w.data.Items[ic.Item]
			switch {
			case it.Unique:
				uniques++
				byTier[tiers[it.Kod]]++
			case ic.Item == "buyuk_can_iksiri":
				potions += ic.Count
			case ic.Item == "yuksek_parsomen":
				scrolls += ic.Count
			}
		}
		if potions != 3 || scrolls != 1 {
			t.Fatalf("kesin eşyalar eksik: %v", got)
		}
		if uniques < 1 || uniques > 2 {
			t.Fatalf("1 ya da 2 unique düşmeli: %v", got)
		}
		if uniques == 2 {
			doubles++
		}
	}
	// Tepegöz: 3. kademe %67, 2. kademe %33, 1. kademe hiç; bonus %10.
	if byTier[1] != 0 || byTier[3] < byTier[2] || byTier[2] == 0 {
		t.Errorf("kademe dağılımı yanlış: %v", byTier)
	}
	if doubles < n*6/100 || doubles > n*14/100 {
		t.Errorf("çifte ganimet oranı %%10 civarı olmalı: %d/%d", doubles, n)
	}
}

// Yüksek seviyeli oyuncu düşük canavardan parşömen ve nadir eşya alamaz, iksir alır.
func TestHighLevelNoRareFromLowMonster(t *testing.T) {
	w := testWorld()
	w.rng = rand.New(rand.NewPCG(3, 4))
	p, _ := join(t, w, 1, "Ayse", 100, 100)
	p.Level = 30
	m := testMonster(w, "yaban_domuzu", 101, 100)
	potions := 0
	for range 3000 {
		for _, ic := range w.rollDrops(p, m) {
			it := w.data.Items[ic.Item]
			if it.LevelBound() {
				t.Fatalf("%s düşmemeli", it.Kod)
			}
			potions++
		}
	}
	if potions == 0 {
		t.Fatal("iksir düşmeye devam etmeli")
	}
}
