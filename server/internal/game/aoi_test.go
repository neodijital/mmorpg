package game

import "testing"

func TestGridAddMoveRemove(t *testing.T) {
	g := NewGrid(0, 0, 100, 100, 10)
	a := &Entity{ID: 1, X: 5, Z: 5, cell: -1}
	b := &Entity{ID: 2, X: 15, Z: 5, cell: -1}
	c := &Entity{ID: 3, X: 95, Z: 95, cell: -1}
	for _, e := range []*Entity{a, b, c} {
		g.Add(e)
	}

	near := func(x, z float32) map[uint32]bool {
		m := map[uint32]bool{}
		g.ForEachNear(0, x, z, 1, func(e *Entity) { m[e.ID] = true })
		return m
	}
	if got := near(5, 5); !got[1] || !got[2] || got[3] {
		t.Fatalf("yakındakiler hatalı: %v", got)
	}

	c.X, c.Z = 15, 15
	g.Moved(c)
	if got := near(5, 5); !got[3] {
		t.Fatalf("taşınan varlık görülmeli: %v", got)
	}

	g.Remove(a)
	if got := near(5, 5); got[1] || !got[2] || !got[3] {
		t.Fatalf("silme sonrası hatalı: %v", got)
	}
	g.Remove(a) // ikinci kez silmek güvenli olmalı
}

func TestGridClampEdges(t *testing.T) {
	g := NewGrid(0, 0, 100, 100, 10)
	e := &Entity{ID: 1, X: 100, Z: 100, cell: -1}
	g.Add(e) // tam sınırda olmalı, panik olmamalı
	n := 0
	g.ForEachNear(0, -50, 500, 1, func(*Entity) { n++ })
	if n != 0 {
		t.Fatalf("uzak köşede varlık görülmemeli")
	}
	x, z := g.Clamp(-5, 105)
	if x != 0 || z != 100 {
		t.Fatalf("clamp hatalı: %v %v", x, z)
	}
}
