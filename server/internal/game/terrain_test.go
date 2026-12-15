package game

import (
	"testing"
	"time"

	"mmo/internal/pb"
)

// Yeni istemci kale surundan geçemez, kapıdan geçer; eski istemciye sınır uygulanmaz.
func TestWallsBlockNewClient(t *testing.T) {
	w := testWorld()
	s := w.data.Genel.Sehir
	y := s.Sur.Yari
	p, c := join(t, w, 1, "Duvarci", s.X+y-4, s.Z+20)
	p.clientVer = terrainMinClient
	c.drain()

	p.lastMove = time.Now().Add(-time.Second) // 1 sn yürümüş gibi (hız sınırı engel olmasın)
	w.handleMove(p, &pb.MoveRequest{Position: &pb.Vec2{X: s.X + y + 1, Z: s.Z + 20}, Moving: true})
	if p.X > s.X+y-3 {
		t.Fatalf("surdan geçilmemeli: x=%.1f", p.X)
	}
	// Kapıdan (z = merkez) geçilir.
	w.teleport(p, s.X+y-4, s.Z)
	c.drain()
	p.lastMove = time.Now().Add(-time.Second) // 1 sn yürümüş gibi (hız sınırı engel olmasın)
	w.handleMove(p, &pb.MoveRequest{Position: &pb.Vec2{X: s.X + y + 1, Z: s.Z}, Moving: true})
	if p.X < s.X+y {
		t.Fatalf("kapıdan geçilmeli: x=%.1f", p.X)
	}
	// Eski istemci (arazi bilmiyor) geri çekilmez.
	p.clientVer = gateMinClient
	w.teleport(p, s.X+y-4, s.Z+20)
	c.drain()
	p.lastMove = time.Now().Add(-time.Second) // 1 sn yürümüş gibi (hız sınırı engel olmasın)
	w.handleMove(p, &pb.MoveRequest{Position: &pb.Vec2{X: s.X + y + 1, Z: s.Z + 20}, Moving: true})
	if p.X < s.X+y {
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
