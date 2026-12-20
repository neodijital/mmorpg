package gamedata

import (
	"math"
	"os"
	"path/filepath"
	"strings"
	"testing"

	"mmo/internal/terrain"
)

// Modeli yazılmış her işaret yapısının OBJ'si istemcide olmalı (yoksa sunucu yürünmez daire koyar, istemci çizmez:
// görünmez duvar kalır).
func TestIsaretModelleriIstemcide(t *testing.T) {
	d, err := Load("../../data")
	if err != nil {
		t.Fatal(err)
	}
	for k, y := range d.IsaretYapilari {
		if y.Model == "" {
			continue
		}
		p := filepath.Join("..", "..", "..", "client-godot", "Doga", "Bitki", y.Model+".obj")
		if _, err := os.Stat(p); err != nil {
			t.Errorf("isaret_yapilari: %s: model %s istemcide yok (%s)", k, y.Model, p)
		}
	}
}

// haritalar.yaml'daki bütün işaret yerleri kurala uymalı: modeller gelince hiçbiri atlanmasın.
// Modeli olmayan çeşitlere geçici model adı verip araziyi yeniden kurar.
func TestIsaretYerleriKurala(t *testing.T) {
	d, err := Load("../../data")
	if err != nil {
		t.Fatal(err)
	}
	for k, y := range d.IsaretYapilari {
		if y.Model == "" {
			y.Model = "deneme"
			d.IsaretYapilari[k] = y
		}
	}
	d.Uyarilar = nil
	var errs []string
	d.buildTerrain(func(f string, a ...any) { errs = append(errs, f) })
	if len(errs) > 0 {
		t.Fatalf("arazi kurulamadı: %v", errs)
	}
	for _, u := range d.Uyarilar {
		t.Errorf("%s", u)
	}
	toplam := 0
	for _, h := range d.Maps {
		if len(h.IsaretYerleri) != len(h.Isaretler) {
			t.Errorf("%s: %d işaretten %d'i kondu", h.Kod, len(h.Isaretler), len(h.IsaretYerleri))
		}
		toplam += len(h.IsaretYerleri)
		// Izgara, blokları eklenmiş tariften baştan kurulanla aynı olmalı (istemci tariften kurar).
		b1, h1 := h.Terrain.Fingerprint()
		b2, h2 := terrain.Build(h.TerrainDef).Fingerprint()
		if b1 != b2 || h1 != h2 {
			t.Errorf("%s: işaretli ızgara tariften kurulanla aynı değil (%d/%d)", h.Kod, b1, b2)
		}
		for _, l := range h.IsaretYerleri {
			y := d.IsaretYapilari[l.Yapi]
			if len(y.Ayaklar) > 0 {
				// Ayaklı yapı: her ayağın ortası yürünmez (dönüş sunucudaki gibi).
				sn, cs := math.Sincos(float64(l.Yon) * math.Pi / 180)
				for _, a := range y.Ayaklar {
					ax := l.X + a[0]*float32(cs) + a[1]*float32(sn)
					az := l.Z - a[0]*float32(sn) + a[1]*float32(cs)
					if h.Terrain.Walkable(ax, az) {
						t.Errorf("%s: %s ayağı (%.0f, %.0f) yürünmez olmalı", h.Kod, l.Yapi, ax, az)
					}
				}
			} else if h.Terrain.Walkable(l.X, l.Z) {
				t.Errorf("%s: %s (%.0f, %.0f) yürünmez olmalı", h.Kod, l.Yapi, l.X, l.Z)
			}
		}
	}
	if toplam < 10 {
		t.Errorf("bölgelere toplam %d işaret yapısı kondu, en az 10 bekleniyordu", toplam)
	}
}

// Kurala uymayan yer (girişin üstü, yol) atlanır ve uyarı yazılır; oyun yine açılır.
func TestIsaretKuralDisiAtlanir(t *testing.T) {
	d, err := Load("../../data")
	if err != nil {
		t.Fatal(err)
	}
	var h *Harita
	for _, m := range d.Maps {
		if m.Kod == "orman" {
			h = m
		}
	}
	if h == nil {
		t.Fatal("orman yok")
	}
	var ax, az float32 // ormandaki ilk canavar bölgesi
	for _, a := range d.Areas {
		if a.Harita == "orman" {
			ax, az = a.X-h.OffX, a.Z
			break
		}
	}
	h.Isaretler = []Isaret{
		{Yapi: "devasa_agac", X: h.Giris[0], Z: h.Giris[1] + 10}, // girişin dibi
		{Yapi: "devasa_agac", X: h.Size / 2, Z: 600},             // yolun üstü
		{Yapi: "yikik_katedral", X: ax, Z: az},                   // canavar bölgesinin üstü
	}
	d.Uyarilar = nil
	d.buildTerrain(func(f string, a ...any) { t.Errorf(f, a...) })
	if len(h.IsaretYerleri) != 0 {
		t.Errorf("kural dışı %d yer kondu", len(h.IsaretYerleri))
	}
	n := 0
	for _, u := range d.Uyarilar {
		if strings.Contains(u, " orman:") {
			n++
		}
	}
	if n != 3 {
		t.Errorf("ormanda 3 uyarı bekleniyordu, %d: %v", n, d.Uyarilar)
	}
}
