package gamedata

import (
	"image"
	"image/color"
	"image/png"
	"math"
	"os"
	"path/filepath"
	"testing"
	"time"
)

// Haritaların arazisi: şehir, giriş, geçitler ve canavar bölgelerinin çoğu yürünebilir olmalı;
// her haritada gerçekten engebe (yüksek yerler ve yürünemeyen dik yamaçlar) olmalı.
func TestTerrainOfRepoData(t *testing.T) {
	t0 := time.Now()
	d, err := Load("../../data")
	if err != nil {
		t.Fatal(err)
	}
	t.Logf("yükleme (arazi dahil) %v", time.Since(t0))
	for _, h := range d.Maps {
		g := h.Terrain
		if g == nil {
			t.Fatalf("%s: arazi yok", h.Kod)
		}
		if h.Kod == d.Zindan.Harita || h.Kod == d.Kule.Harita { // kapalı alan: düz zemin, dışı duvar (zindan_test.go ve kule_test.go bakar)
			continue
		}
		blocked, _ := g.Fingerprint()
		var top float64
		for z := float64(0); z <= float64(h.Size); z += 8 {
			for x := float64(0); x <= float64(h.Size); x += 8 {
				top = math.Max(top, h.TerrainDef.Height(x, z))
			}
		}
		share := float64(blocked) / float64(g.N*g.N)
		t.Logf("%s: %d yer şekli, en yüksek %.0f m, yürünemeyen %%%.1f", h.Kod, len(h.TerrainDef.Features), top, share*100)
		maxShare := 0.45
		if h.TerrainDef.HM != nil {
			maxShare = 0.75 // uçan ada: dışındaki boşluk ve dağ da yürünemez
		}
		if top < 20 || share < 0.01 || share > maxShare {
			t.Errorf("%s: arazi beklenmedik (yükseklik %.0f, yürünemeyen %%%.1f)", h.Kod, top, share*100)
		}
		for _, a := range d.Areas {
			if a.Harita != h.Kod {
				continue
			}
			ok, n := 0, 0
			for r := float32(0); r <= a.Yaricap; r += 4 {
				for k := 0; k < 16; k++ {
					ang := float64(k) / 16 * 2 * math.Pi
					n++
					if g.Walkable(a.X-h.OffX+r*float32(math.Cos(ang)), a.Z+r*float32(math.Sin(ang))) {
						ok++
					}
				}
			}
			if float64(ok) < 0.6*float64(n) {
				t.Errorf("%s: %s bölgesinin çoğu yürünemez (%d/%d)", h.Kod, a.Canavar, ok, n)
			}
		}
		if dir := os.Getenv("ARAZI_PNG"); dir != "" {
			writeTerrainPNG(t, filepath.Join(dir, h.Kod+".png"), d, h)
		}
	}
	// Kale: surun üstü yürünemez, kapı yürünür.
	s := d.Genel.Sehir
	if s.Sur.Yari <= 0 {
		// Kale haritanın modelinde (vadi_kale.glb): dirilme noktası ve çevresi (kalenin ortasındaki meydan) yürünür,
		// kuzeye giden yol 120 m içinde surlara çarpar.
		for _, o := range [][2]float32{{0, 0}, {20, 0}, {0, 20}, {0, -20}, {40, 15}} {
			if !d.Walkable(s.X+o[0], s.Z+o[1]) {
				t.Errorf("şehrin ortasındaki meydan yürünebilir olmalı (%.0f, %.0f)", s.X+o[0], s.Z+o[1])
			}
		}
		wall := false
		for r := float32(60); r <= 120; r += 2 {
			if !d.Walkable(s.X, s.Z-r) {
				wall = true
			}
		}
		if !wall {
			t.Error("kuzey suru yürünebilir olmamalı")
		}
		return
	}
	if d.Walkable(s.X+s.Sur.Yari, s.Z+20) {
		t.Error("doğu suru yürünebilir olmamalı")
	}
	if !d.Walkable(s.X+s.Sur.Yari, s.Z) || !d.Walkable(s.X, s.Z-s.Sur.Yari) {
		t.Error("kale kapıları yürünebilir olmalı")
	}
}

// writeTerrainPNG: haritanın yükseklik görüntüsü (yürünemeyen yerler kırmızı, canavar bölgeleri mavi).
func writeTerrainPNG(t *testing.T, path string, d *Data, h *Harita) {
	n := h.Terrain.N
	img := image.NewRGBA(image.Rect(0, 0, n, n))
	for j := 0; j < n; j++ {
		for i := 0; i < n; i++ {
			x, z := float32(i)*2+1, float32(j)*2+1
			v := h.TerrainDef.Height(float64(x), float64(z))
			c := uint8(math.Max(0, math.Min(255, 40+v*3.5)))
			col := color.RGBA{c, c, c, 255}
			if !h.Terrain.Walkable(x, z) {
				col = color.RGBA{200, 40, 40, 255}
			}
			img.Set(i, n-1-j, col)
		}
	}
	for _, a := range d.Areas {
		if a.Harita != h.Kod {
			continue
		}
		for k := 0; k < 64; k++ {
			ang := float64(k) / 64 * 2 * math.Pi
			x := (a.X - h.OffX + a.Yaricap*float32(math.Cos(ang))) / 2
			z := (a.Z + a.Yaricap*float32(math.Sin(ang))) / 2
			img.Set(int(x), n-1-int(z), color.RGBA{60, 120, 255, 255})
		}
	}
	f, err := os.Create(path)
	if err != nil {
		t.Fatal(err)
	}
	defer f.Close()
	png.Encode(f, img)
}

// Login sunucusu yeni karakteri genel.yaml'daki şehirde doğurur (dosyanın geri kalanı okunmasa da).
func TestCityPosReadsGenel(t *testing.T) {
	x, z, yaw, ok := CityPos("../../data")
	if !ok || x == 0 || z == 0 {
		t.Fatalf("şehir okunamadı: %v %v %v", x, z, ok)
	}
	d, err := Load("../../data")
	if err != nil {
		t.Fatal(err)
	}
	if yaw != d.Genel.Sehir.IlkBakis {
		t.Fatalf("ilk bakış yönü okunamadı: %v, %v olmalı", yaw, d.Genel.Sehir.IlkBakis)
	}
}

// Dört av haritası 820 m, öbürleri 1024 (Yavuz kararı 24.12.2026); normal yaratıklar en az dörtlü çıkar, yol devriyeleri
// ikili, elitler ve bekçiler tek kalır.
func TestAvHaritalariBoyutVeGruplar(t *testing.T) {
	d, err := Load("../../data")
	if err != nil {
		t.Fatal(err)
	}
	av := map[string]bool{"orman": true, "bataklik": true, "kanyon": true, "kul": true}
	for _, h := range d.Maps {
		want := float32(1024)
		if av[h.Kod] {
			want = 820
		} else if h.Kod == d.Zindan.Harita || h.Kod == d.Kule.Harita {
			want = 256
		}
		if h.Size != want || h.TerrainDef.Size != want {
			t.Errorf("%s: boyut %.0f, tarif %.0f; %.0f olmalı", h.Kod, h.Size, h.TerrainDef.Size, want)
		}
	}
	for _, a := range d.Areas {
		n := 0
		for _, m := range a.Mobs() {
			n += m.Adet
		}
		if n == 3 {
			t.Errorf("%s: %s bölgesi (%.0f, %.0f) üçlü; en az dörtlü olmalı", a.Harita, a.Canavar, a.X, a.Z)
		}
	}
}
