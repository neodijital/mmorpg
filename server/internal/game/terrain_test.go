package game

import (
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
	// Surun içinden dışına (kuzeydoğu): geçilmez.
	walk(p, 618, 424.1, 624, 421.9)
	if p.X > 619 {
		t.Fatalf("surdan geçilmemeli: x=%.1f", p.X)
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

// Canavarlar yürünebilir yerlerde ve birbirinden aralıklı doğar.
func TestMonstersSpreadOut(t *testing.T) {
	w := testWorld()
	w.data = loadTestData() // bölgelerle birlikte
	w.Populate()
	close, total := 0, 0
	for _, m := range w.monsters {
		if m.isBoss {
			continue
		}
		total++
		if !w.walkable(m.X, m.Z) {
			t.Fatalf("%s yürünemeyen yerde doğdu (%.0f, %.0f)", m.def.Kod, m.X, m.Z)
		}
		if w.crowded(m.X, m.Z, m) {
			close++
		}
	}
	if total == 0 || close*20 > total { // en fazla %5'i sıkışık
		t.Fatalf("canavarlar sıkışık: %d/%d", close, total)
	}
	t.Logf("%d canavar, %d tanesi %d m'den yakın", total, close, monsterSpacing)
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
