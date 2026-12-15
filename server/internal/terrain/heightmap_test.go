package terrain

import (
	"encoding/binary"
	"math"
	"os"
	"path/filepath"
	"testing"
)

// Küçük bir .ada dosyası: 4×4 kare (8 m), ortası 10 m'lik kule (yürünemez), bir köşe boşluk.
func TestHeightmap(t *testing.T) {
	n, v := 4, 5
	b := []byte("ADA1")
	b = binary.LittleEndian.AppendUint32(b, uint32(n))
	b = binary.LittleEndian.AppendUint32(b, math.Float32bits(CellSize))
	for j := 0; j < v; j++ {
		for i := 0; i < v; i++ {
			h := 1.0
			if i == 2 && j == 2 {
				h = 10
			}
			raw := uint16((h + 200) * 50)
			if i == 4 && j == 4 {
				raw = 0
			}
			b = binary.LittleEndian.AppendUint16(b, raw)
		}
	}
	mask := make([]byte, n*n)
	mask[3*n+3] = 1
	b = append(b, mask...)
	p := filepath.Join(t.TempDir(), "t.ada")
	if err := os.WriteFile(p, b, 0o644); err != nil {
		t.Fatal(err)
	}
	hm, err := LoadHeightmap(p, "t.ada")
	if err != nil {
		t.Fatal(err)
	}
	g := Build(&Def{Size: 8, MaxSlope: DefMaxSlope, HM: hm, Flats: []Flat{{4, 4, 10, 1}}})
	if h := g.Def.Height(1, 1); math.Abs(h-1) > 1e-9 {
		t.Fatalf("yükseklik %f, 1 olmalı (düzleştirme yok sayılmalı)", h)
	}
	if h := g.Def.Height(3, 4); math.Abs(h-5.5) > 1e-9 {
		t.Fatalf("ara değer %f, 5.5 olmalı", h)
	}
	if !g.Walkable(1, 1) || g.Walkable(3, 3) || g.Walkable(7, 7) {
		t.Fatal("düz yer yürünür, kule dibi ve maskeli kare yürünemez olmalı")
	}
}
