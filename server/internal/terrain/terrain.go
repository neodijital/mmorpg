// Package terrain: haritaların yüksekliği (tepeler, dağlar, yaylalar/uçurumlar) ve yürünemeyen yerler.
//
// Aynı hesap istemcide de yapılır (client-godot/Scripts/World/Terrain.cs). Sunucu, haritanın arazi
// tarifini (Def) oyun verisiyle istemciye gönderir; iki taraf bu tariften birebir aynı yükseklik ve
// "yürünemez" ızgarasını üretir. Bu yüzden buradaki formülü değiştirirsen Terrain.cs'yi de AYNEN değiştir
// (sıra, sabitler, float64 hesap). Denetim: "gameserver -check-data" her haritanın parmak izini yazar,
// istemci günlüğündeki "[Arazi] harita N: ... parmak izi" aynı olmalı; terrain_test.go formül değişince bozulur.
//
// Koordinatlar haritanın KENDİ koordinatıdır (0..Size).
package terrain

import (
	"fmt"
	"math"
	"slices"
	"sync"
)

// Özellik türleri.
const (
	KindHill    = 0 // tepe: yumuşak, üstüne çıkılır
	KindMount   = 1 // dağ: dik, zirvesine çıkılmaz
	KindMesa    = 2 // yayla / kaya kütlesi: kenarı uçurum, düz tepeli
	KindHollow  = 3 // çukur: hafif çöküntü (bataklık gölcükleri)
	CellSize    = 2.0
	DefMaxSlope = 1.0 // eğim (yükselme / yatay mesafe) bunu geçerse yürünemez (45°)
)

// Feature: tek bir tepe, dağ, yayla veya çukur.
type Feature struct {
	Kind       int32
	X, Z, R, H float32
}

// Flat: düzleştirilen daire (şehir, geçit, giriş).
type Flat struct{ X, Z, R, Blend float32 }

// Road: düzleştirilen yol şeridi (iki nokta arası).
type Road struct{ X0, Z0, X1, Z1, W, Blend float32 }

// Box: yürünemeyen dikdörtgen (sur, kule). Eksene hizalı.
type Box struct{ MinX, MinZ, MaxX, MaxZ float32 }

// Def: bir haritanın arazi tarifi. Alanlar float32 (ağdan aynen gider), hesap float64.
type Def struct {
	Seed       uint32
	Size       float32
	Rough      float32 // yumuşak dalgaların yüksekliği (m)
	Mount      float32 // kenar dağlarının yüksekliği (m)
	MountWidth float32 // kenar dağlarının haritanın içine doğru genişliği (m)
	MaxSlope   float32
	Features   []Feature
	Flats      []Flat
	Roads      []Road
	Blocks     []Box
	HM         *Heightmap // varsa yükseklik buradan (heightmap.go); Features/Flats/Roads kullanılmaz
}

func hash(ix, iz int32, seed uint32) float64 {
	h := uint32(ix)*374761393 + uint32(iz)*668265263 + seed*2246822519
	h = (h ^ (h >> 13)) * 1274126177
	h ^= h >> 16
	return float64(h&0xFFFFFF) / 16777216.0
}

func noise(x, z float64, seed uint32) float64 {
	fx, fz := math.Floor(x), math.Floor(z)
	ix, iz := int32(fx), int32(fz)
	tx, tz := x-fx, z-fz
	ux := tx * tx * (3 - 2*tx)
	uz := tz * tz * (3 - 2*tz)
	a := hash(ix, iz, seed)
	b := hash(ix+1, iz, seed)
	c := hash(ix, iz+1, seed)
	d := hash(ix+1, iz+1, seed)
	ab := a + (b-a)*ux
	cd := c + (d-c)*ux
	return ab + (cd-ab)*uz
}

// fbm: 0..1 arası, oct katlı değer gürültüsü.
func fbm(x, z float64, seed uint32, oct int) float64 {
	sum, amp, norm := 0.0, 1.0, 0.0
	for i := 0; i < oct; i++ {
		sum += amp * noise(x, z, seed+uint32(i)*7919)
		norm += amp
		amp *= 0.5
		x *= 2.03
		z *= 2.03
	}
	return sum / norm
}

func smooth(e0, e1, x float64) float64 {
	t := (x - e0) / (e1 - e0)
	if t < 0 {
		t = 0
	} else if t > 1 {
		t = 1
	}
	return t * t * (3 - 2*t)
}

func segDist(px, pz, x0, z0, x1, z1 float64) float64 {
	dx, dz := x1-x0, z1-z0
	l2 := dx*dx + dz*dz
	t := 0.0
	if l2 > 0 {
		t = ((px-x0)*dx + (pz-z0)*dz) / l2
		if t < 0 {
			t = 0
		} else if t > 1 {
			t = 1
		}
	}
	ex, ez := px-(x0+t*dx), pz-(z0+t*dz)
	return math.Sqrt(ex*ex + ez*ez)
}

// Height, (x, z) noktasının yüksekliği (metre). Düzleştirilen yerlerde 0'a iner.
func (d *Def) Height(x, z float64) float64 {
	s := float64(d.Size)
	if x < 0 {
		x = 0
	} else if x > s {
		x = s
	}
	if z < 0 {
		z = 0
	} else if z > s {
		z = s
	}
	if d.HM != nil {
		return d.HM.height(x, z)
	}
	h := float64(d.Rough) * fbm(x/150, z/150, d.Seed, 3)
	if d.Mount > 0 && d.MountWidth > 0 {
		e := math.Min(math.Min(x, z), math.Min(s-x, s-z))
		k := 1 - smooth(0, float64(d.MountWidth), e)
		if k > 0 {
			r := fbm(x/60, z/60, d.Seed+101, 3)
			h += float64(d.Mount) * k * k * (0.45 + 1.1*r)
		}
	}
	for i := range d.Features {
		f := &d.Features[i]
		dx, dz := x-float64(f.X), z-float64(f.Z)
		dist := math.Sqrt(dx*dx + dz*dz)
		r := float64(f.R)
		if dist >= r*1.2 {
			continue
		}
		t := dist / r
		H := float64(f.H)
		switch f.Kind {
		case KindHill:
			if t < 1 {
				q := 1 - t*t
				h += H * q * q
			}
		case KindMount:
			if t < 1 {
				n := fbm(x/35, z/35, d.Seed+uint32(i)*31+7, 2)
				k := 1 - t
				h += H * k * k * (0.5 + n)
			}
		case KindMesa:
			// Kenarı biraz girintili çıkıntılı, 6 m'lik dik yamaç.
			n := fbm(x/28, z/28, d.Seed+uint32(i)*31+13, 2)
			rr := r * (0.85 + 0.3*n)
			h += H * (1 - smooth(rr-6, rr, dist)) * (0.92 + 0.16*n)
		case KindHollow:
			if t < 1 {
				q := 1 - t*t
				h -= H * q * q
			}
		}
	}
	// Düzleştirme (şehir, yollar, geçitler).
	flat := 0.0
	for i := range d.Flats {
		f := &d.Flats[i]
		dx, dz := x-float64(f.X), z-float64(f.Z)
		v := 1 - smooth(float64(f.R), float64(f.R)+float64(f.Blend), math.Sqrt(dx*dx+dz*dz))
		if v > flat {
			flat = v
		}
	}
	for i := range d.Roads {
		r := &d.Roads[i]
		dist := segDist(x, z, float64(r.X0), float64(r.Z0), float64(r.X1), float64(r.Z1))
		v := 1 - smooth(float64(r.W), float64(r.W)+float64(r.Blend), dist)
		if v > flat {
			flat = v
		}
	}
	return h * (1 - flat)
}

// Grid: haritanın hesaplanmış hâli: CellSize'lık karelerde yürünebilirlik.
type Grid struct {
	Def     *Def
	N       int    // bir kenardaki kare sayısı
	blocked []bool // N × N
}

// Build, tarifin ızgarasını hesaplar (bir kez; harita başına birkaç on milisaniye).
func Build(d *Def) *Grid {
	if Memo == nil {
		return build(d)
	}
	k := "ızgara" + d.Key()
	if v, ok := Memo.Load(k); ok {
		g := v.(*Grid)
		return &Grid{Def: d, N: g.N, blocked: slices.Clone(g.blocked)}
	}
	g := build(d)
	Memo.Store(k, &Grid{N: g.N, blocked: slices.Clone(g.blocked)})
	return g
}

// Memo: yalnız testlerde dolu. Testlerin her biri oyun verisini baştan yükler; aynı tarifin ızgarası (ve gamedata'da lav,
// su ızgarası) bir kez hesaplanıp kopyalanır. Test süresinin ~%95'i arazi hesabıydı. nil: her Build baştan hesaplar.
var Memo *sync.Map

// Key: tarifin içeriğini tek başına belirleyen anahtar (Memo için).
func (d *Def) Key() string {
	c := *d
	c.HM = nil
	s := fmt.Sprintf("%v", c)
	if d.HM != nil {
		s += fmt.Sprintf("%s/%08x", d.HM.Name, d.HM.CRC)
	}
	return s
}

func build(d *Def) *Grid {
	n := int(math.Ceil(float64(d.Size) / CellSize))
	v := n + 1
	hs := make([]float64, v*v)
	for j := 0; j < v; j++ {
		for i := 0; i < v; i++ {
			hs[j*v+i] = d.Height(float64(i)*CellSize, float64(j)*CellSize)
		}
	}
	ms := float64(d.MaxSlope)
	if ms <= 0 {
		ms = DefMaxSlope
	}
	lim := ms * CellSize
	g := &Grid{Def: d, N: n, blocked: make([]bool, n*n)}
	for j := 0; j < n; j++ {
		for i := 0; i < n; i++ {
			a, b := hs[j*v+i], hs[j*v+i+1]
			c, e := hs[(j+1)*v+i], hs[(j+1)*v+i+1]
			if math.Abs(a-b) > lim || math.Abs(c-e) > lim || math.Abs(a-c) > lim || math.Abs(b-e) > lim {
				g.blocked[j*n+i] = true
			}
		}
	}
	if d.HM != nil && d.HM.N == n {
		for k, m := range d.HM.Mask {
			if m&MaskeEngel != 0 {
				g.blocked[k] = true
			}
		}
	}
	g.AddBlocks(d.Blocks)
	return g
}

// AddBlocks, kutuları ızgarada yürünmez yapar. Tarifin Blocks listesine de eklenmeleri gerekir (istemci oradan kurar):
// Build sonrası Blocks'a eklenip AddBlocks ile işaretlenen ızgara, aynı tarifle baştan kurulanla aynıdır.
func (g *Grid) AddBlocks(bs []Box) {
	n := g.N
	for _, bx := range bs {
		i0, i1 := int(math.Floor(float64(bx.MinX)/CellSize)), int(math.Floor(float64(bx.MaxX)/CellSize))
		j0, j1 := int(math.Floor(float64(bx.MinZ)/CellSize)), int(math.Floor(float64(bx.MaxZ)/CellSize))
		for j := max(j0, 0); j <= min(j1, n-1); j++ {
			for i := max(i0, 0); i <= min(i1, n-1); i++ {
				g.blocked[j*n+i] = true
			}
		}
	}
}

// Walkable, haritanın kendi koordinatında (x, z) yürünebilir mi. Harita dışı yürünemez.
func (g *Grid) Walkable(x, z float32) bool {
	if x < 0 || z < 0 {
		return false
	}
	i, j := int(x/CellSize), int(z/CellSize)
	if i >= g.N || j >= g.N {
		return false
	}
	return !g.blocked[j*g.N+i]
}

// PathWalkable, (x0, z0)'dan (x1, z1)'e düz yürünebilir mi (yol üstünde her metrede bakar).
func (g *Grid) PathWalkable(x0, z0, x1, z1 float32) bool {
	dx, dz := x1-x0, z1-z0
	l := float32(math.Sqrt(float64(dx*dx + dz*dz)))
	steps := int(l) + 1
	for s := 1; s <= steps; s++ {
		t := float32(s) / float32(steps)
		if !g.Walkable(x0+dx*t, z0+dz*t) {
			return false
		}
	}
	return true
}

// Nearest, (x, z)'ye en yakın yürünebilir nokta (en fazla r metre uzakta); bulamazsa ok = false.
func (g *Grid) Nearest(x, z, r float32) (float32, float32, bool) {
	if g.Walkable(x, z) {
		return x, z, true
	}
	for rad := float32(CellSize); rad <= r; rad += CellSize {
		steps := int(rad*math.Pi/CellSize) + 8
		for s := 0; s < steps; s++ {
			a := float64(s) / float64(steps) * 2 * math.Pi
			px, pz := x+rad*float32(math.Cos(a)), z+rad*float32(math.Sin(a))
			if g.Walkable(px, pz) {
				return px, pz, true
			}
		}
	}
	return x, z, false
}

// Fingerprint: ızgaranın ve bazı yüksekliklerin özeti (istemciyle aynı mı denetimi için).
func (g *Grid) Fingerprint() (blocked int, hsum float64) {
	for _, b := range g.blocked {
		if b {
			blocked++
		}
	}
	for j := 0; j <= 16; j++ {
		for i := 0; i <= 16; i++ {
			hsum += g.Def.Height(float64(i)*float64(g.Def.Size)/16, float64(j)*float64(g.Def.Size)/16)
		}
	}
	return
}

// Reachable, (x0, z0)'dan (x1, z1)'e kısa bir yürüyüşle varılabilir mi: iki noktanın karelerini çevreleyen küçük bir
// kutuda (2 kare pay) yürünebilir karelerden bir yol arar (8 yön; çapraz adımda iki yandaki kareden biri açık olmalı,
// duvarın köşesinden çapraz sızılmaz). İstemci duvar ve bina köşesinde kayarak döner; saniyede 10 gönderilen iki konum
// arasındaki düz çizgi köşeyi kesebilir. PathWalkable bunu reddeder, oyuncu geri çekilir ("takılma"). Bu yüzden sunucu düz
// çizgi olmayınca buna da bakar. Kutu en fazla 24×24 kare (uzak sıçramalar zaten hız sınırına takılır).
func (g *Grid) Reachable(x0, z0, x1, z1 float32) bool {
	if !g.Walkable(x0, z0) || !g.Walkable(x1, z1) {
		return false
	}
	si, sj := int(x0/CellSize), int(z0/CellSize)
	ti, tj := int(x1/CellSize), int(z1/CellSize)
	if si == ti && sj == tj {
		return true
	}
	const pad = 2
	i0, i1 := max(min(si, ti)-pad, 0), min(max(si, ti)+pad, g.N-1)
	j0, j1 := max(min(sj, tj)-pad, 0), min(max(sj, tj)+pad, g.N-1)
	w, h := i1-i0+1, j1-j0+1
	if w > 24 || h > 24 {
		return false
	}
	open := func(i, j int) bool { return i >= i0 && i <= i1 && j >= j0 && j <= j1 && !g.blocked[j*g.N+i] }
	seen := make([]bool, w*h)
	queue := make([]int32, 0, w*h)
	queue = append(queue, int32((sj-j0)*w+(si-i0)))
	seen[(sj-j0)*w+(si-i0)] = true
	for k := 0; k < len(queue); k++ {
		c := int(queue[k])
		ci, cj := c%w+i0, c/w+j0
		for dj := -1; dj <= 1; dj++ {
			for di := -1; di <= 1; di++ {
				if di == 0 && dj == 0 {
					continue
				}
				ni, nj := ci+di, cj+dj
				if !open(ni, nj) {
					continue
				}
				if di != 0 && dj != 0 && !open(ci+di, cj) && !open(ci, cj+dj) {
					continue
				}
				idx := (nj-j0)*w + (ni - i0)
				if seen[idx] {
					continue
				}
				if ni == ti && nj == tj {
					return true
				}
				seen[idx] = true
				queue = append(queue, int32(idx))
			}
		}
	}
	return false
}
