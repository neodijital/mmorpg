package terrain

import (
	"encoding/binary"
	"fmt"
	"hash/crc32"
	"math"
	"os"
)

// Heightmap: hazır yükseklik haritası (Meshy adası gibi modelden çıkarılmış; tools/meshy/ada_kur.py üretir).
// Bir haritada varsa yükseklik formülden değil buradan gelir (tepe/dağ/düzleştirme/yol kullanılmaz; şehrin
// düzlüğü dosyanın içinde). İstemci aynı dosyayı kendi içinde taşır (client-godot/Harita/), Name ve CRC ile
// aynı dosya olduğunu denetler.
//
// Dosya (.ada): "ADA1", uint32 N (bir kenardaki kare), float32 kare boyu (CellSize olmalı),
// (N+1)² uint16 yükseklik (yükseklik = ham/50 - 200 m; 0 = ada dışı boşluk), N² bayt (1 = ulaşılamaz/boşluk).
type Heightmap struct {
	Name string
	CRC  uint32
	N    int
	Raw  []uint16
	Mask []uint8
}

// LoadHeightmap, .ada dosyasını okur.
func LoadHeightmap(path, name string) (*Heightmap, error) {
	b, err := os.ReadFile(path)
	if err != nil {
		return nil, err
	}
	if len(b) < 12 || string(b[:4]) != "ADA1" {
		return nil, fmt.Errorf("%s: yükseklik haritası değil (ADA1 başlığı yok)", path)
	}
	n := int(binary.LittleEndian.Uint32(b[4:8]))
	cell := math.Float32frombits(binary.LittleEndian.Uint32(b[8:12]))
	v := n + 1
	if cell != CellSize || len(b) != 12+v*v*2+n*n {
		return nil, fmt.Errorf("%s: boyut uyuşmuyor (N=%d, kare %.1f m, %d bayt)", path, n, cell, len(b))
	}
	hm := &Heightmap{Name: name, CRC: crc32.ChecksumIEEE(b), N: n, Raw: make([]uint16, v*v), Mask: b[12+v*v*2:]}
	for i := range hm.Raw {
		hm.Raw[i] = binary.LittleEndian.Uint16(b[12+i*2:])
	}
	return hm, nil
}

func (hm *Heightmap) at(i, j int) float64 { return float64(hm.Raw[j*(hm.N+1)+i])/50.0 - 200.0 }

// height: (x, z)'de iki doğrusal ara değer (istemcide aynı hesap).
func (hm *Heightmap) height(x, z float64) float64 {
	gx, gz := x/CellSize, z/CellSize
	i, j := int(math.Floor(gx)), int(math.Floor(gz))
	if i < 0 {
		i = 0
	} else if i > hm.N-1 {
		i = hm.N - 1
	}
	if j < 0 {
		j = 0
	} else if j > hm.N-1 {
		j = hm.N - 1
	}
	fx, fz := gx-float64(i), gz-float64(j)
	a, b := hm.at(i, j), hm.at(i+1, j)
	c, d := hm.at(i, j+1), hm.at(i+1, j+1)
	ab := a + (b-a)*fx
	cd := c + (d-c)*fx
	return ab + (cd-ab)*fz
}
