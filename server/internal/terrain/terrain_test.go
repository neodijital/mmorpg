package terrain

import (
	"math"
	"testing"
)

func sampleDef() *Def {
	return &Def{Seed: 1013, Size: 256, Rough: 8, Mount: 40, MountWidth: 50, MaxSlope: DefMaxSlope,
		Features: []Feature{{KindHill, 80, 90, 40, 12}, {KindMount, 170, 150, 35, 45},
			{KindMesa, 120, 200, 22, 14}, {KindHollow, 60, 180, 20, 2}},
		Flats:  []Flat{{128, 30, 12, 15}},
		Roads:  []Road{{128, 0, 128, 256, 5, 20}},
		Blocks: []Box{{20, 20, 30, 22}}}
}

// Formül değişirse bu test bozulur: o zaman client-godot/Scripts/World/Terrain.cs'yi de AYNEN değiştir,
// sonra yeni değerleri buraya yaz. İstemcinin aynı sonucu verdiğini görmek için: oyun sunucusunu
// -check-data ile çalıştır ("Arazi N: parmak izi ...") ve istemcinin günlüğündeki "[Arazi] harita N: ... parmak izi" ile karşılaştır.
func TestFingerprintStable(t *testing.T) {
	g := Build(sampleDef())
	b, h := g.Fingerprint()
	t.Logf("parmak izi %d %.6f", b, h)
	if b != wantBlocked || math.Abs(h-wantHSum) > 1e-6 {
		t.Fatalf("arazi formülü değişti: %d %.6f (beklenen %d %.6f)", b, h, wantBlocked, wantHSum)
	}
}

func TestWalls(t *testing.T) {
	g := Build(sampleDef())
	if g.Walkable(25, 21) || !g.Walkable(25, 25) {
		t.Fatal("kutu yürünemez olmalı, dışı yürünür")
	}
	if !g.Walkable(128, 30) {
		t.Fatal("düzleştirilen yer yürünür olmalı")
	}
	if g.Walkable(-1, 10) || g.Walkable(10, 300) {
		t.Fatal("harita dışı yürünemez")
	}
	if x, z, ok := g.Nearest(25, 21, 10); !ok || !g.Walkable(x, z) {
		t.Fatal("en yakın yürünebilir nokta bulunmalı")
	}
}

const (
	wantBlocked = 5305
	wantHSum    = 4825.946033
)

// Köşeyi kesen düz çizgi reddedilir ama köşeden dolaşan kısa yol varsa Reachable kabul eder; duvarın ardı kabul edilmez.
func TestReachableAroundCorner(t *testing.T) {
	d := &Def{Size: 40, MaxSlope: 1, Blocks: []Box{{MinX: 10, MinZ: 10, MaxX: 13.9, MaxZ: 13.9}}}
	g := Build(d)
	// (9, 14.5) → (14.5, 9): düz çizgi kutunun köşesinden geçer.
	if g.PathWalkable(9, 14.5, 14.5, 9) {
		t.Fatal("düz çizgi köşeyi kesmeliydi")
	}
	if !g.Reachable(9, 14.5, 14.5, 9) {
		t.Fatal("köşeden dolaşılabilmeliydi")
	}
	// Kalın bir duvarın öbür yanı: kutuda yol yok.
	w := Build(&Def{Size: 40, MaxSlope: 1, Blocks: []Box{{MinX: 0, MinZ: 18, MaxX: 39.9, MaxZ: 21.9}}})
	if w.Reachable(20, 17, 20, 23) {
		t.Fatal("duvarın ardına geçilmemeli")
	}
}
