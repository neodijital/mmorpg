package game

import (
	"strings"
	"testing"
	"time"

	"mmo/internal/gamedata"
)

func hazineci(t *testing.T, seviye int32, durak int, kadim bool) (*World, *Player, *HazineHarita, time.Time) {
	w := testWorld()
	p := zindanPlayer(t, w, 1, "Kazici", seviye)
	now := time.Now()
	if !w.hazineVer(p, durak, kadim, now) {
		t.Fatal("harita verilemedi")
	}
	return w, p, p.hazineHaritasi(), now
}

// hazineyeKoy: oyuncuyu hazineden uzak kadar yana koyar; doğusu haritanın dışında kalıyorsa batısına.
func hazineyeKoy(w *World, p *Player, y *HazineHarita, uzak float32) {
	p.X, p.Z = y.X+w.data.MapsByKod[y.Harita].OffX+uzak, y.Z
	if _, burada := w.hazineUzaklik(p, y); !burada {
		p.X -= 2 * uzak
	}
	w.grid.Moved(&p.Entity)
}

// TestHazineYerleri: her seviyede yer bulunur; yer çemberin içinde, haritası oyuncunun seviyesine açık, ipucu dolu.
func TestHazineYerleri(t *testing.T) {
	w := testWorld()
	w.data.Areas = loadTestData().Areas // ipucu ve tehlikeli sürüler için
	c := w.data.Hazine
	for _, sv := range []int32{10, 18, 26, 40, 60} {
		p := zindanPlayer(t, w, int64(sv), "Gezgin", sv)
		say := map[string]int{}
		var y *HazineHarita
		for range 60 {
			if y = w.hazineYeri(p, y); y == nil {
				t.Fatalf("seviye %d: yer yok", sv)
			}
			h := w.data.MapsByKod[y.Harita]
			say[y.Harita]++
			if h.Seviye.Min > sv || !within(y.X, y.Z, y.CX, y.CZ, c.AramaYaricap) || !w.walkable(y.X+h.OffX, y.Z) || y.Yer == "" || !strings.HasPrefix(y.Yol, "Oradan ") {
				t.Fatalf("seviye %d: uygunsuz yer %+v", sv, y)
			}
			if _, ok := h.Terrain.FindPath(h.Giris[0], h.Giris[1], y.X, y.Z, h.Terrain.N*h.Terrain.N); !ok { // sınırı bütün harita: kanyonun batısı dolambaçlı
				t.Errorf("seviye %d: %s (%.0f, %.0f) girişten yürünmüyor", sv, y.Harita, y.X, y.Z)
			}
		}
		t.Logf("seviye %d: %v, örnek: %s. %s", sv, say, y.Yer, y.Yol)
	}
}

func TestHazineIpucu(t *testing.T) {
	w := testWorld()
	h := &gamedata.Harita{Ad: "Deneme", Gecitler: []gamedata.Gecit{{X: 100, Z: 100}}}
	for _, d := range []struct {
		x, z float32
		yol  string
	}{{180, 100, "doğuya, yaklaşık 80 adım"}, {100, 20, "kuzeye, yaklaşık 80 adım"}, {100, 163, "güneye, yaklaşık 60 adım"}, {60, 60, "kuzeybatıya, yaklaşık 60 adım"}} {
		if yer, yol := w.hazineIpucu(h, d.x, d.z); yer != "Geçit Taşı" || yol != "Oradan "+d.yol {
			t.Errorf("(%v, %v): %s, %s", d.x, d.z, yer, yol)
		}
	}
}

// TestHazineBulma: ilk harita ilk_kesim'de; günlük sınır; gri yaratık ve haritası olan oyuncu saymaz.
func TestHazineBulma(t *testing.T) {
	w := testWorld()
	c := w.data.Hazine
	c.Sans = 0
	p := zindanPlayer(t, w, 1, "Avci", 20)
	now := time.Now()
	m := &Monster{Entity: Entity{Level: 20}}
	for range c.IlkKesim - 1 {
		w.hazineKesim(p, m, now)
	}
	w.hazineKesim(p, &Monster{Entity: Entity{Level: 20 - c.SeviyeFarki - 1}}, now)
	if p.hazineHaritasi() != nil {
		t.Fatal("harita erken çıktı")
	}
	w.hazineKesim(p, m, now)
	if p.hazineHaritasi() == nil {
		t.Fatal("ilk harita çıkmalı")
	}
	for i := 1; i < c.Gunluk; i++ {
		p.progress.Hazine.Harita = nil
		for range c.Kesin {
			w.hazineKesim(p, m, now)
		}
		if p.hazineHaritasi() == nil {
			t.Fatalf("%d. harita kesin'inci yaratıkta çıkmalı", i+1)
		}
	}
	p.progress.Hazine.Harita = nil
	for range 3 * c.Kesin {
		w.hazineKesim(p, m, now)
	}
	if p.hazineHaritasi() != nil {
		t.Fatal("günlük sınır aşıldı")
	}
	for range c.Kesin {
		w.hazineKesim(p, m, now.Add(24*time.Hour))
	}
	if p.hazineHaritasi() == nil {
		t.Fatal("ertesi gün yine çıkmalı")
	}
}

func TestHazineAkisi(t *testing.T) {
	w, p, y, now := hazineci(t, 30, 1, true)
	c := w.data.Hazine
	c.DevamSans = 1
	adim := func(sn float64) {
		now = now.Add(time.Duration(sn * float64(time.Second)))
		w.updateHazineler(now)
	}
	// Pusula uzaktan yakına ısınır; uzakta kazılamaz.
	for i, uz := range []float32{c.Pusula[0] + 10, c.Pusula[0] - 1, c.Pusula[1] - 1, c.Pusula[2] - 1, c.Pusula[3] - 1} {
		hazineyeKoy(w, p, y, uz)
		adim(0.5)
		if p.hazine.isi != i {
			t.Fatalf("%.0f m: pusula %d, beklenen %d", uz, p.hazine.isi, i)
		}
		if i == pusulaSicak {
			if w.handleTreasureDig(p); p.hazine.evre != hazineArama {
				t.Fatal("uzaktan kazılmamalı")
			}
		}
	}
	// Kıpırdayan kazıyı bozar.
	w.handleTreasureDig(p)
	p.X += 2
	now = time.Now()
	if w.updateHazineler(now); p.hazine.evre != hazineArama {
		t.Fatal("yürüyünce kazı kesilmeli")
	}
	hazineyeKoy(w, p, y, 0)
	w.handleTreasureDig(p)
	now = time.Now()
	adim(c.KaziSn + 0.1)
	s := p.hazine
	if s.evre != hazineDovus || len(s.mobs) != c.BekciAdet || s.mobs[0].def.Saldirilar == nil || s.mobs[0].Level != 30 {
		t.Fatalf("nöbetçiler gelmeli: %+v", s)
	}
	// Uzaklaşınca nöbetçiler kalkar, harita kalır.
	ilk := s.mobs[0]
	hazineyeKoy(w, p, y, c.Birakma+5)
	adim(0.1)
	if w.monsters[ilk.ID] != nil || p.hazineHaritasi() != y {
		t.Fatal("bırakınca nöbetçiler kalkmalı, harita kalmalı")
	}
	hazineyeKoy(w, p, y, 0)
	w.handleTreasureDig(p)
	now = time.Now()
	adim(c.KaziSn + 0.1)
	gold, exp := p.gold, p.exp
	for _, m := range p.hazine.mobs {
		w.damageMonster(m, p, m.HP, now)
	}
	if p.gold != gold || p.exp != exp || len(w.chests) != 0 {
		t.Fatal("nöbetçinin kendisi ödül vermemeli")
	}
	adim(0.1)
	yeni := p.hazineHaritasi()
	if p.gold <= gold || p.progress.Hazine.Toplam != 1 || p.inv.Count(c.KadimItems[0].Item) != c.KadimItems[0].Count {
		t.Fatalf("ödül verilmeli: gold %d, %+v", p.gold-gold, p.progress.Hazine)
	}
	if yeni == nil || yeni == y || yeni.Durak != 2 {
		t.Fatalf("yol sürmeli: %+v", yeni)
	}
	// Son durak Kadim'dir ve yolu bitirir.
	w.hazineVer(p, c.EnUzunYol, true, now)
	w.hazineAcildi(p, p.hazineHaritasi(), now)
	if p.hazineHaritasi() != nil || p.progress.Hazine.Toplam != 2 {
		t.Fatal("yol en_uzun_yol'da bitmeli")
	}
}

// TestHazineKayit: çıkan oyuncunun nöbetçileri kalkar; harita kayıttan geri gelir; yeri bozulan harita yenilenir.
func TestHazineKayit(t *testing.T) {
	w, p, y, now := hazineci(t, 30, 2, false)
	hazineyeKoy(w, p, y, 0)
	w.handleTreasureDig(p)
	w.updateHazineler(now.Add(sn(w.data.Hazine.KaziSn) + time.Second))
	m := p.hazine.mobs[0]
	b := p.progress.marshal()
	w.removePlayer(p, "deneme")
	if w.monsters[m.ID] != nil {
		t.Error("nöbetçi ortada kaldı")
	}
	p2 := zindanPlayer(t, w, 2, "Donen", 30)
	p2.progress = loadProgress(b)
	z := p2.hazineHaritasi()
	if z == nil || *z != *y {
		t.Fatalf("harita geri gelmeli: %+v", z)
	}
	z.Harita = "yok_boyle_harita"
	w.hazineInit(p2, now)
	if z = p2.hazineHaritasi(); z == nil || z.Harita == "yok_boyle_harita" || z.Durak != 2 {
		t.Fatalf("bozuk harita yenilenmeli: %+v", z)
	}
}
