package game

import (
	"math"
	"testing"

	"mmo/internal/gamedata"
)

// Canavarlar ortamına göre doğar: sıradan canavar lavda doğmaz; karışık bölgede bütün türler doğar;
// sıkı paketlerin canavarları birbirine yakın durur.
func TestYerlesimOrtamVePaket(t *testing.T) {
	w := testWorld()
	w.data = loadTestData()
	w.Populate()
	kinds := map[*gamedata.Area]map[string]int{}
	var packN int
	var packNear float64
	for _, m := range w.monsters {
		if m.isBoss || m.def.Bekci || m.area == nil {
			continue
		}
		if m.def.Ortam != gamedata.OrtamLav && w.data.Lava(m.X, m.Z) {
			t.Errorf("%s lavın içinde doğdu (%.0f, %.0f)", m.def.Kod, m.X, m.Z)
		}
		if !within(m.X, m.Z, m.area.X, m.area.Z, m.area.Yaricap+2) {
			t.Errorf("%s bölgesinin dışında doğdu", m.def.Kod)
		}
		if kinds[m.area] == nil {
			kinds[m.area] = map[string]int{}
		}
		kinds[m.area][m.def.Kod]++
		if m.area.Aralik > 0 {
			best := math.Inf(1)
			for _, o := range w.monsters {
				if o != m && o.area == m.area && !o.Dead {
					best = math.Min(best, math.Hypot(float64(o.X-m.X), float64(o.Z-m.Z)))
				}
			}
			if !math.IsInf(best, 1) {
				packN++
				packNear += best
			}
		}
	}
	mixed := 0
	for a, k := range kinds {
		for _, mb := range a.Mobs() {
			if k[mb.Canavar] != mb.Adet {
				t.Errorf("%s bölgesinde %s %d tane doğmalıydı, %d", a.Canavar, mb.Canavar, mb.Adet, k[mb.Canavar])
			}
		}
		if len(a.Karisik) > 0 {
			mixed++
		}
	}
	if mixed == 0 || packN == 0 {
		t.Fatalf("karışık (%d) ya da paketli (%d) bölge yok", mixed, packN)
	}
	if avg := packNear / float64(packN); avg > 7 {
		t.Fatalf("paketteki canavarlar dağınık: en yakın komşu ortalaması %.1f m", avg)
	} else {
		t.Logf("%d karışık bölge; paketlerde en yakın komşu ortalaması %.1f m", mixed, avg)
	}
}

// Lav canavarı lav kıyısını tercih eder.
func TestLavCanavariKiyida(t *testing.T) {
	w := testWorld()
	w.data = loadTestData()
	w.Populate()
	n, near := 0, 0
	for _, m := range w.monsters {
		if m.isBoss || m.def.Bekci || m.def.Ortam != gamedata.OrtamLav {
			continue
		}
		n++
		if w.data.NearLava(m.X, m.Z, 12) {
			near++
		}
	}
	if n == 0 || near*2 < n {
		t.Fatalf("lav canavarlarının çoğu lav kıyısında olmalı: %d/%d", near, n)
	}
	t.Logf("%d lav canavarının %d'i lav kıyısında", n, near)
}
