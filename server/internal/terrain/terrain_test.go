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

// Formül değişirse bu test bozulur: o zaman client-godot/Scripts/Game/Terrain.cs'yi de AYNEN değiştir,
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
