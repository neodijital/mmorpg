package terrain

import "testing"

// Bir duvarın arkasına giden yol duvarın ucundan dolaşır; her parça düz yürünebilir.
func TestFindPathAroundWall(t *testing.T) {
	d := &Def{Size: 100, MaxSlope: 1, Blocks: []Box{{MinX: 48, MinZ: 0, MaxX: 52, MaxZ: 80}}}
	g := Build(d)
	path, ok := g.FindPath(20, 20, 80, 20, 0)
	if !ok || len(path) < 2 {
		t.Fatalf("duvarın ucundan dolaşan yol bulunmalı: %v %v", ok, path)
	}
	x, z := float32(20), float32(20)
	for _, p := range path {
		if !g.PathWalkable(x, z, p[0], p[1]) {
			t.Fatalf("yolun parçası duvardan geçiyor: (%.1f,%.1f) → %v", x, z, p)
		}
		x, z = p[0], p[1]
	}
	if last := path[len(path)-1]; last != [2]float32{80, 20} {
		t.Fatalf("yol varışta bitmeli: %v", last)
	}
	// Kapalı kutunun içine yol yok.
	d2 := &Def{Size: 60, MaxSlope: 1, Blocks: []Box{{10, 10, 50, 12}, {10, 48, 50, 50}, {10, 10, 12, 50}, {48, 10, 50, 50}}}
	if _, ok := Build(d2).FindPath(5, 5, 30, 30, 0); ok {
		t.Fatal("kapalı alanın içine yol bulunmamalı")
	}
}
