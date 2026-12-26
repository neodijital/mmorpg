package gamedata

import (
	"fmt"
	"regexp"
)

// magaza.yaml: gerçek parayla satılan paketler ve mağaza parasıyla alınan ürünler. Açıklamalar dosyanın kendisinde.

// ShopPack: Google Play'de satılan bir paket.
type ShopPack struct {
	Urun   string `yaml:"urun"` // Play Console'daki ürün kimliği
	Miktar int64  `yaml:"miktar"`
}

// ShopProduct: mağaza parasıyla alınan ürün. Items ya da Timed doludur.
type ShopProduct struct {
	Kod      string       `yaml:"kod"`
	Bolum    string       `yaml:"bolum"`
	Ad       string       `yaml:"ad"`
	Fiyat    int64        `yaml:"fiyat"`
	Aciklama string       `yaml:"aciklama"`
	Esyalar  []string     `yaml:"esyalar"`
	Binek    string       `yaml:"binek"`
	Yardimci string       `yaml:"yardimci"`
	Items    []ItemCount  `yaml:"-"`
	Timed    *TimedReward `yaml:"-"`
}

type Shop struct {
	Acik     bool                    `yaml:"acik"`
	ParaAdi  string                  `yaml:"para_adi"`
	Paketler []ShopPack              `yaml:"paketler"`
	Urunler  []ShopProduct           `yaml:"urunler"`
	ByUrun   map[string]*ShopPack    `yaml:"-"`
	ByKod    map[string]*ShopProduct `yaml:"-"`
}

// Sells: bu süreli binek/yardımcı ("binek:at") mağazada var mı.
func (s *Shop) Sells(key string) bool {
	if s != nil {
		for _, u := range s.Urunler {
			if u.Timed != nil && u.Timed.Kind+":"+u.Timed.ID == key {
				return true
			}
		}
	}
	return false
}

// playProductID: Google'ın ürün kimliği kuralı (küçük harf ya da rakamla başlar).
var playProductID = regexp.MustCompile(`^[a-z0-9][a-z0-9_.]*$`)

func (d *Data) loadShop(bad func(string, ...any)) {
	s := &Shop{ByUrun: map[string]*ShopPack{}, ByKod: map[string]*ShopProduct{}}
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
	sold := map[string]bool{}
	for i := range s.Urunler {
		u := &s.Urunler[i]
		if u.Kod == "" || u.Ad == "" || u.Bolum == "" {
			bad(f+"%d. ürünün kod, ad ya da bolum alanı boş", i+1)
		}
		if s.ByKod[u.Kod] != nil {
			bad(f+"%s ürünü iki kez yazılmış", u.Kod)
		}
		s.ByKod[u.Kod] = u
		if u.Fiyat < 1 || u.Fiyat > 1_000_000 {
			bad(f+"%s: fiyat 1 ile 1.000.000 arasında olmalı", u.Kod)
		}
		kinds := 0
		if len(u.Esyalar) > 0 {
			kinds++
		}
		for _, e := range u.Esyalar {
			var ic ItemCount
			if n, _ := fmt.Sscanf(e, "%s %d", &ic.Item, &ic.Count); n != 2 || ic.Count < 1 || ic.Count > 1000 {
				bad(f+"%s: %q \"kod ADET\" biçiminde olmalı (ör. \"can_sc 10\")", u.Kod, e)
				continue
			}
			it := d.Items[ic.Item]
			if it == nil {
				bad(f+"%s: %q diye bir eşya yok", u.Kod, ic.Item)
				continue
			}
			if it.Tur == "kutu" {
				bad(f+"%s: kutu parayla satılamaz (şans oranı göstermek gerekir)", u.Kod)
			}
			sold[ic.Item] = true
			u.Items = append(u.Items, ic)
		}
		for _, t := range [][2]string{{"binek", u.Binek}, {"yardimci", u.Yardimci}} {
			if t[1] == "" {
				continue
			}
			kinds++
			tr, err := d.Binek.parseTimed(t[0], t[1])
			if err != nil {
				bad(f+"%s: %v", u.Kod, err)
				continue
			}
			u.Timed = &tr
		}
		if kinds != 1 {
			bad(f+"%s: esyalar, binek ya da yardimci'dan tam biri yazılmalı", u.Kod)
		}
	}
	for _, it := range d.ItemOrder {
		if it.Kaynak == "magaza" && !sold[it.Kod] {
			bad(f+"%s kaynak: magaza ama hiçbir üründe yok", it.Kod)
		}
	}
}
