package gamedata

// hedefler.yaml: haftalık hedefler; genel.yaml → dinlenme. Açıklamalar dosyaların kendisinde.

const (
	HedefKesim  = "kesim"
	HedefGorev  = "gorev"
	HedefZindan = "zindan"
	HedefKule   = "kule"
	HedefBekci  = "bekci"
)

type Hedef struct {
	Kod        string `yaml:"kod"`
	Ad         string `yaml:"ad"`
	Aciklama   string `yaml:"aciklama"`
	Olcu       string `yaml:"olcu"`
	Adet       int64  `yaml:"adet"`
	SeviyeGold int64  `yaml:"seviye_gold"`
	SeviyeXP   int64  `yaml:"seviye_xp"`
}

type Hedefler struct {
	MinSeviye int32    `yaml:"min_seviye"`
	Hedefler  []Hedef  `yaml:"hedefler"`
	BuyukOdul []string `yaml:"buyuk_odul"`

	Items []ItemCount `yaml:"-"`
}

// Dinlenme: oyun dışında geçen sürede biriken XP payı.
type Dinlenme struct {
	Acik      bool    `yaml:"acik"`
	SaatOrani float64 `yaml:"saat_orani"`
	EnCok     float64 `yaml:"en_cok"`
	Ek        float64 `yaml:"ek"`
	EnAzDk    float64 `yaml:"en_az_dk"`
}

// CanavarXP: normal canavarın seviye başına XP eğrisi (scripts/icerik_uret.py → base).
func CanavarXP(level int32) float64 {
	l := float64(level)
	return 0.9*l*l + 8*l + 20
}

func (d *Data) loadHedefler(bad func(string, ...any)) {
	h := &Hedefler{}
	if err := readYAML(d.dir, "hedefler.yaml", h); err != nil {
		bad("%v", err)
		return
	}
	olcu := map[string]bool{HedefKesim: true, HedefGorev: true, HedefZindan: d.Zindan != nil, HedefKule: d.Kule != nil, HedefBekci: true}
	kodlar := map[string]bool{}
	acik := h.Hedefler[:0]
	for _, o := range h.Hedefler {
		var_, bilinen := olcu[o.Olcu]
		if !bilinen {
			bad("hedefler.yaml: %s: olcu %q tanınmıyor", o.Kod, o.Olcu)
		} else if !var_ {
			continue // zindan ya da kule kapalı: hedefi de yok
		}
		if o.Kod == "" || kodlar[o.Kod] || o.Ad == "" || o.Adet < 1 || o.SeviyeGold < 0 || o.SeviyeXP < 0 {
			bad("hedefler.yaml: %q: kod tek, ad dolu, adet en az 1 olmalı", o.Kod)
		}
		kodlar[o.Kod] = true
		acik = append(acik, o)
	}
	h.Hedefler = acik
	h.Items = d.odulListesi("hedefler.yaml", h.BuyukOdul, bad)
	if g := d.Genel.Dinlenme; g.Acik && (g.SaatOrani <= 0 || g.EnCok <= 0 || g.Ek <= 0 || g.EnAzDk < 0) {
		bad("genel.yaml: dinlenme: oranlar 0'dan büyük olmalı")
	}
	d.Hedef = h
}
