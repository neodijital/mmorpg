package gamedata

import (
	"math"
	"strconv"
	"strings"
)

// cark.yaml: Şans Çarkı (Yavuz kararı 19.12.2026). Açıklamalar dosyanın kendisinde.

// WheelSlice: çarkın bir dilimi. Gold ya da eşya verir; Choices birden çoksa biri rastgele verilir.
type WheelSlice struct {
	Esya    string      `yaml:"esya"`
	Secenek []string    `yaml:"secenek"`
	Gold    int64       `yaml:"gold"`
	Sans    float64     `yaml:"sans"`
	Choices []ItemCount `yaml:"-"`
}

// Wheel: cark.yaml'ın tamamı.
type Wheel struct {
	Acik              bool         `yaml:"acik"`
	MinSeviye         int32        `yaml:"min_seviye"`
	BedavaGunluk      int          `yaml:"bedava_gunluk"`
	GoldUcret         int64        `yaml:"gold_ucret"`
	GoldGunlukEnFazla int          `yaml:"gold_gunluk_en_fazla"`
	Dilimler          []WheelSlice `yaml:"dilimler"`
	Total             float64      `yaml:"-"` // şansların toplamı (100)
}

// loadWheel, cark.yaml'ı okur ve doğrular (eşyalar okunduktan sonra). Dosya yoksa çark kapalıdır.
func (d *Data) loadWheel(bad func(string, ...any)) {
	c := &Wheel{}
	if err := readYAML(d.dir, "cark.yaml", c); err != nil {
		bad("%v", err)
		return
	}
	d.Wheel = c
	f := "cark.yaml: "
	if c.MinSeviye < 1 {
		c.MinSeviye = 1
	}
	if c.BedavaGunluk < 0 || c.GoldUcret < 0 || c.GoldGunlukEnFazla < 0 {
		bad(f + "bedava_gunluk, gold_ucret ve gold_gunluk_en_fazla eksi olamaz")
	}
	parse := func(where, s string) (ItemCount, bool) {
		s = strings.TrimSpace(s)
		ic := ItemCount{Item: s, Count: 1}
		if a, b, ok := strings.Cut(s, " x"); ok {
			n, err := strconv.Atoi(strings.TrimSpace(b))
			if err != nil || n < 1 {
				bad(f+"%s: %q anlaşılmadı (örnek: can_sc x10)", where, s)
				return ic, false
			}
			ic = ItemCount{Item: strings.TrimSpace(a), Count: n}
		}
		if d.Items[ic.Item] == nil {
			bad(f+"%s: %q esyalar.yaml'da yok", where, ic.Item)
			return ic, false
		}
		return ic, true
	}
	onWheel := map[string]bool{}
	c.Total = 0
	for i := range c.Dilimler {
		s := &c.Dilimler[i]
		where := strconv.Itoa(i+1) + ". dilim"
		kinds := 0
		if s.Gold > 0 {
			kinds++
		}
		if s.Esya != "" {
			kinds++
			if ic, ok := parse(where, s.Esya); ok {
				s.Choices = []ItemCount{ic}
			}
		}
		if len(s.Secenek) > 0 {
			kinds++
			for _, k := range s.Secenek {
				if ic, ok := parse(where, k); ok {
					s.Choices = append(s.Choices, ic)
				}
			}
		}
		if kinds != 1 || s.Gold < 0 {
			bad(f+"%s: gold, esya ya da secenek'ten tam biri yazılmalı", where)
		}
		if s.Sans <= 0 || s.Sans > 100 {
			bad(f+"%s: sans 0'dan büyük, en çok 100 olmalı (yüzde)", where)
		}
		for _, ic := range s.Choices {
			onWheel[ic.Item] = true
		}
		c.Total += s.Sans
	}
	if len(c.Dilimler) < 2 {
		bad(f + "en az iki dilim olmalı")
	} else if math.Abs(c.Total-100) > 0.001 {
		bad(f+"dilimlerin şansları toplamı 100 olmalı (şimdi %.3f)", c.Total)
	}
	for _, it := range d.ItemOrder {
		if it.Kaynak == "cark" && !onWheel[it.Kod] {
			bad(f+"%s kaynak: cark ama hiçbir dilimde yok", it.Kod)
		}
	}
}

// Pick: x ∈ [0, Total) için gelen dilimin sırası.
func (c *Wheel) Pick(x float64) int {
	for i, s := range c.Dilimler {
		if x < s.Sans {
			return i
		}
		x -= s.Sans
	}
	return len(c.Dilimler) - 1
}
