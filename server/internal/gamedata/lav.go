package gamedata

// Lav gölleri ve canavarların ortam kontrolü.
//
// Kül Dağları'nın lav gölleri istemcide zemin gölgelendiricisinde çizilir (client-godot/Doga/zemin_ortak.gdshaderinc,
// water_glow > 0; Nature.cs LavAlani aynısını hesaplar). Sunucu da canavarı lava koymamak (ya da ateş canavarını lav
// kıyısına koymak) için aynı formülü burada hesaplar. Gölgelendiricideki formül değişirse burayı da değiştir.
// Fark: gölgelendirici yolun kenarını küçük bir gürültüyle (doku) oynatır, burada oynatılmaz; kıyıda birkaç metrelik
// fark olabilir, bu yüzden lav kontrolünde küçük bir pay bırakılır (lavEsik).

import (
	"fmt"
	"math"

	"mmo/internal/terrain"
)

// OrtamLav: canavarlar.yaml → ortam: lav. Lav kıyısında doğar ve lavın içinde durabilir.
const OrtamLav = "lav"

const (
	lavMiktar = 0.3  // Nature.cs Kul teması: Water = 0.3
	lavYol    = 6.0  // Nature.cs Kul teması: PathWidth
	lavEsik   = 0.04 // sıradan canavar için pay (kıyı şeridi + yol gürültüsü)
)

func fract(x float64) float64 { return x - math.Floor(x) }

func hash12(x, y float64) float64 {
	a, b, c := fract(x*0.1031), fract(y*0.1031), fract(x*0.1031)
	dd := a*(b+33.33) + b*(c+33.33) + c*(a+33.33)
	a, b, c = a+dd, b+dd, c+dd
	return fract((a + b) * c)
}

func pmod289(a float64) float64 { return a - 289*math.Floor(a/289) }

func vnoise(x, y float64) float64 {
	ix, iy := math.Floor(x), math.Floor(y)
	fx, fy := x-ix, y-iy
	ux, uy := fx*fx*(3-2*fx), fy*fy*(3-2*fy)
	i0x, i0y, i1x, i1y := pmod289(ix), pmod289(iy), pmod289(ix+1), pmod289(iy+1)
	mix := func(a, b, t float64) float64 { return a + (b-a)*t }
	return mix(mix(hash12(i0x, i0y), hash12(i1x, i0y), ux), mix(hash12(i0x, i1y), hash12(i1x, i1y), ux), uy)
}

func smoothstep(e0, e1, x float64) float64 {
	t := math.Max(0, math.Min(1, (x-e0)/(e1-e0)))
	return t * t * (3 - 2*t)
}

// lavDegeri: gölgelendiricideki w (dünya koordinatı wx, wz; zemin yüksekliği wy; kuzey-güney yolunun x'i roadX).
// w > 1 - lavMiktar ise lav.
func lavDegeri(wx, wz, wy, roadX float64) float64 {
	w := vnoise(wx*0.012, wz*0.012)*0.6 - math.Max(-2.5, math.Min(3, wy))*0.04
	if w+0.4 > 1-lavMiktar-0.03 {
		w += vnoise(wx*0.03+3.1, wz*0.03+3.1)*0.28 + vnoise(wx*0.11+5.3, wz*0.11+5.3)*0.12
	}
	d := math.Abs(wx - roadX)
	w -= (1 - smoothstep(lavYol*0.5+3, lavYol*0.5+12, d)) * 0.2
	return w
}

// buildLava, Lav haritasının 2 m'lik ızgarasında lav olan kareleri işaretler (yürünmeyen kareler sayılmaz).
func (h *Harita) buildLava() {
	h.lavGrid = nil
	if !h.Lav || h.Terrain == nil || h.TerrainDef == nil {
		return
	}
	n := int(h.Size / terrain.CellSize)
	h.lavGrid = make([]bool, n*n)
	roadX := float64(h.OffX + h.Size/2)
	for j := 0; j < n; j++ {
		for i := 0; i < n; i++ {
			x, z := (float64(i)+0.5)*terrain.CellSize, (float64(j)+0.5)*terrain.CellSize
			if !h.Terrain.Walkable(float32(x), float32(z)) {
				continue
			}
			w := lavDegeri(x+float64(h.OffX), z, h.TerrainDef.Height(x, z), roadX)
			h.lavGrid[j*n+i] = w > 1-lavMiktar-lavEsik
		}
	}
}

// lavAt: haritanın kendi koordinatında (x, z) lav (ya da lav kıyısı) mı.
func (h *Harita) lavAt(x, z float32) bool {
	if h.lavGrid == nil || x < 0 || z < 0 {
		return false
	}
	n := int(h.Size / terrain.CellSize)
	i, j := int(x/terrain.CellSize), int(z/terrain.CellSize)
	if i >= n || j >= n {
		return false
	}
	return h.lavGrid[j*n+i]
}

// Lava: dünya koordinatında (x, z) lav ya da lav kıyısı mı (lavsız haritalarda hep false).
func (d *Data) Lava(x, z float32) bool {
	h := d.MapAt(x, z)
	return h != nil && h.lavAt(x-h.OffX, z)
}

// NearLava: (x, z)'nin r metre çevresinde lav var mı (kabaca: merkez ve iki halkada 8'er nokta).
func (d *Data) NearLava(x, z, r float32) bool {
	h := d.MapAt(x, z)
	if h == nil || h.lavGrid == nil {
		return false
	}
	lx := x - h.OffX
	if h.lavAt(lx, z) {
		return true
	}
	for _, rr := range []float32{r * 0.5, r} {
		for k := 0; k < 8; k++ {
			a := float64(k) * math.Pi / 4
			if h.lavAt(lx+rr*float32(math.Cos(a)), z+rr*float32(math.Sin(a))) {
				return true
			}
		}
	}
	return false
}

// SuitsMonster: canavar (x, z)'de doğabilir / dolaşabilir mi (ortam kuralı; yürünebilirliğe bakmaz).
// Sıradan canavar lava girmez. Lav canavarı her yerde durabilir (kıyıyı tercih etmesi doğma noktası seçiminde).
func (d *Data) SuitsMonster(m *Monster, x, z float32) bool {
	if m != nil && m.Ortam == OrtamLav {
		return true
	}
	return !d.Lava(x, z)
}

// checkOrtam: her bölgenin zemininin canavarlarına uyup uymadığını Uyarilar'a yazar (oyun yine açılır;
// "gameserver -check-data" gösterir). Kurallar: sıradan canavarın bölgesinin %25'ten fazlası lav olmamalı;
// lav canavarının bölgesinde ya da 15 m çevresinde lav olmalı; bölgenin en az %60'ı yürünebilir olmalı.
func (d *Data) checkOrtam(h *Harita) {
	for _, a := range d.Areas {
		if a.Harita != h.Kod || a.Yaricap < 6 {
			continue
		}
		cx := a.X - h.OffX
		var n, walk, lava, lavaNear int
		for x := cx - a.Yaricap - 15; x <= cx+a.Yaricap+15; x += 2 {
			for z := a.Z - a.Yaricap - 15; z <= a.Z+a.Yaricap+15; z += 2 {
				dd := float32(math.Hypot(float64(x-cx), float64(z-a.Z)))
				if dd > a.Yaricap+15 {
					continue
				}
				l := h.lavAt(x, z)
				if l {
					lavaNear++
				}
				if dd > a.Yaricap {
					continue
				}
				n++
				if h.Terrain.Walkable(x, z) {
					walk++
					if l {
						lava++
					}
				}
			}
		}
		if n == 0 {
			continue
		}
		where := fmt.Sprintf("bolgeler.yaml: %s: %s bölgesi (%.0f, %.0f)", h.Kod, a.Canavar, cx, a.Z)
		if walk*100 < n*60 {
			d.Uyarilar = append(d.Uyarilar, fmt.Sprintf("%s: yalnız %%%d'i yürünebilir (dağ/uçurum/su); bölgeyi düz bir yere kaydır", where, walk*100/n))
		}
		for _, mb := range a.Mobs() {
			m := d.Monsters[mb.Canavar]
			if m == nil {
				continue
			}
			switch {
			case m.Ortam == OrtamLav && h.Lav && lavaNear == 0:
				d.Uyarilar = append(d.Uyarilar, fmt.Sprintf("%s: %s lav canavarı ama çevresinde lav yok; lav gölünün kıyısına kaydır", where, m.Ad))
			case m.Ortam == OrtamLav && !h.Lav:
				d.Uyarilar = append(d.Uyarilar, fmt.Sprintf("%s: %s lav canavarı ama haritada lav yok (haritalar.yaml → lav)", where, m.Ad))
			case m.Ortam != OrtamLav && walk > 0 && lava*100 > walk*25:
				d.Uyarilar = append(d.Uyarilar, fmt.Sprintf("%s: %s için bölgenin %%%d'i lav; lav dışına kaydır", where, m.Ad, lava*100/walk))
			}
		}
	}
}
