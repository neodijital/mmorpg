package gamedata

import "regexp"

// magaza.yaml: gerçek parayla satılan paketler. Açıklamalar dosyanın kendisinde.

// ShopPack: Google Play'de satılan bir paket.
type ShopPack struct {
	Urun   string `yaml:"urun"` // Play Console'daki ürün kimliği
	Miktar int64  `yaml:"miktar"`
}

type Shop struct {
	Acik     bool                 `yaml:"acik"`
	ParaAdi  string               `yaml:"para_adi"`
	Paketler []ShopPack           `yaml:"paketler"`
	ByUrun   map[string]*ShopPack `yaml:"-"`
}

// playProductID: Google'ın ürün kimliği kuralı (küçük harf ya da rakamla başlar).
var playProductID = regexp.MustCompile(`^[a-z0-9][a-z0-9_.]*$`)

func (d *Data) loadShop(bad func(string, ...any)) {
	s := &Shop{ByUrun: map[string]*ShopPack{}}
	if err := readYAML(d.dir, "magaza.yaml", s); err != nil {
		bad("%v", err)
		return
	}
	d.Shop = s
	f := "magaza.yaml: "
	if s.ParaAdi == "" {
		bad(f + "para_adi boş")
	}
	if s.Acik && len(s.Paketler) == 0 {
		bad(f + "mağaza açık ama paket yok")
	}
	for i := range s.Paketler {
		p := &s.Paketler[i]
		if !playProductID.MatchString(p.Urun) {
			bad(f+"%q ürün kimliği olamaz (küçük harf, rakam, alt çizgi ve nokta)", p.Urun)
		}
		if p.Miktar < 1 || p.Miktar > 1_000_000 {
			bad(f+"%s: miktar 1 ile 1.000.000 arasında olmalı", p.Urun)
		}
		if s.ByUrun[p.Urun] != nil {
			bad(f+"%s iki kez yazılmış", p.Urun)
		}
		s.ByUrun[p.Urun] = p
	}
}
