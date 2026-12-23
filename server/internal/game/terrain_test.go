package game

import (
	"math"
	"testing"
	"time"

	"mmo/internal/pb"
)

// Yeni istemci kale surundan geçemez, kapıdan geçer; eski istemciye sınır uygulanmaz.
// Kale haritanın modelinde (tools/meshy/vadi.json): doğu kapısı kalenin ortasının (542, 452) 96 m doğusunda,
// sur (kapı dışında) kuzeydoğuda; ikisi de vadi.ada'nın yükseklik haritasından yürünemez/yürünür.
func TestWallsBlockNewClient(t *testing.T) {
	w := testWorld()
	real := loadTestData().Maps[0] // testWorld şehrin haritasını düzler; burada gerçek arazi (vadi.ada)
	w.data.Maps[0].TerrainDef, w.data.Maps[0].Terrain = real.TerrainDef, real.Terrain
	walk := func(p *Player, fx, fz, tx, tz float32) {
		w.teleport(p, fx, fz)
		p.lastMove = time.Now().Add(-time.Second) // 1 sn yürümüş gibi (hız sınırı engel olmasın)
		w.handleMove(p, &pb.MoveRequest{Position: &pb.Vec2{X: tx, Z: tz}, Moving: true})
	}
	p, c := join(t, w, 1, "Duvarci", 618, 424.1)
	p.clientVer = terrainMinClient
	c.drain()
	// Surun içinden dışına (kuzeydoğu): geçilmez. Sur burada iki kat (arası dar bir koridor); dışı 637'de.
	// Köşeden dolaşan kısa yol da (Reachable) surun ardına çıkmaz. Hız sınırı karışmasın diye doğrudan canWalk.
	w.teleport(p, 618, 424.1)
	if w.canWalk(p, 637, 424.1) {
		t.Fatal("surdan geçilmemeli")
	}
	// Doğu kapısından geçilir.
	walk(p, 634, 452, 640, 452)
	if p.X < 639 {
		t.Fatalf("kapıdan geçilmeli: x=%.1f", p.X)
	}
	// Eski istemci (arazi bilmiyor) geri çekilmez.
	p.clientVer = gateMinClient
	walk(p, 618, 424.1, 624, 421.9)
	if p.X < 623 {
		t.Fatalf("eski istemci geri çekilmemeli: x=%.1f", p.X)
	}
}

// Güney kapısının önündeki dev at heykellerinin kaidesi yürünmez, aralarından kapıya yürünür (haritalar.yaml → engeller).
func TestDevAtKaideleri(t *testing.T) {
	g := loadTestData().Maps[0].Terrain
	for _, x := range []float32{514.5, 555.5} {
		if g.Walkable(x, 573) {
			t.Errorf("heykel kaidesi yürünür: x=%.1f", x)
		}
	}
	for z := float32(545); z <= 600; z += 2 {
		if !g.Walkable(535, z) {
			t.Errorf("kapı yolu kapalı: z=%.0f", z)
		}
	}
}

// Canavarlar yürünebilir yerlerde ve birbirinden aralıklı doğar.
func TestMonstersSpreadOut(t *testing.T) {
	w := testWorld()
	w.data = loadTestData() // bölgelerle birlikte
	w.Populate()
	close, total := 0, 0
	for _, m := range w.monsters {
		if m.isBoss || m.def.Bekci {
			continue // bekçi açılışta doğmaz, dilimin içinde rastgele bir anda çıkar
		}
		total++
		if !w.walkable(m.X, m.Z) {
			t.Fatalf("%s yürünemeyen yerde doğdu (%.0f, %.0f)", m.def.Kod, m.X, m.Z)
		}
		if w.crowded(m.X, m.Z, m, spacingOf(m.area)) {
			close++
		}
	}
	if total == 0 || close*20 > total { // en fazla %5'i sıkışık
		t.Fatalf("canavarlar sıkışık: %d/%d", close, total)
	}
	t.Logf("%d canavar, %d tanesi bölge aralığından yakın", total, close)
}

// Kayıtlı konumu dağın üstüne düşen oyuncu en yakın yürünebilir yerde başlar.
func TestJoinOnMountainIsMovedOff(t *testing.T) {
	w := testWorld()
	h := w.data.Maps[0]
	var bx, bz float32 = -1, -1
	for z := float32(10); z < h.Size && bx < 0; z += 4 {
		for x := float32(10); x < h.Size; x += 4 {
			if !h.Terrain.Walkable(x, z) {
				bx, bz = x, z
				break
			}
		}
	}
	p, _ := join(t, w, 1, "Dagci", bx, bz)
	if !w.walkable(p.X, p.Z) {
		t.Fatalf("oyuncu yürünemeyen yerde başladı (%.0f, %.0f)", p.X, p.Z)
	}
}

// Nehrin üstündeki köprüler yürünür, yanındaki su yürünmez; köprünün iki ucu birbirine yürünerek bağlı
// (tools/meshy/vadi.json → kopruler, vadi.ada).
func TestBridgesCrossRiver(t *testing.T) {
	g := loadTestData().Maps[0].Terrain
	// Kuzey köprüsü: (216.5, 450.3) → (157.4, 493.2).
	ax, az, bx, bz := float32(216.5), float32(450.3), float32(157.4), float32(493.2)
	mx, mz := (ax+bx)/2, (az+bz)/2
	if !g.Walkable(mx, mz) {
		t.Fatal("köprünün ortası yürünmeli")
	}
	// Köprüye dik 8 m: nehir.
	dx, dz := bx-ax, bz-az
	l := float32(math.Sqrt(float64(dx*dx + dz*dz)))
	sx, sz := -dz/l, dx/l
	if g.Walkable(mx+sx*8, mz+sz*8) || g.Walkable(mx-sx*8, mz-sz*8) {
		t.Fatal("köprünün yanındaki su yürünmemeli")
	}
	// Köprü boyunca adım adım yürünür.
	for k := 0; k < 40; k++ {
		x0, z0 := ax+dx*float32(k)/40, az+dz*float32(k)/40
		x1, z1 := ax+dx*float32(k+1)/40, az+dz*float32(k+1)/40
		if !g.PathWalkable(x0, z0, x1, z1) {
			t.Fatalf("köprüde %d. adımda takıldı (%.1f, %.1f)", k, x1, z1)
		}
	}
}
