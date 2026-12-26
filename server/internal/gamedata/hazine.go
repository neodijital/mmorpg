package gamedata

// hazine.yaml: Hazine Haritaları (game/hazine.go).

// HazineYerli: bir haritadaki hazinelerin nöbetçileri.
type HazineYerli struct {
	Bekciler []string `yaml:"bekciler"`
	Reis     string   `yaml:"reis"`

	Mobs    []*Monster `yaml:"-"`
	ReisMob *Monster   `yaml:"-"`
}

type Hazine struct {
	Acik         bool                    `yaml:"acik"`
	Ad           string                  `yaml:"ad"`
	KadimAd      string                  `yaml:"kadim_ad"`
	MinSeviye    int32                   `yaml:"min_seviye"`
	Sans         float64                 `yaml:"sans"`
	Kesin        int                     `yaml:"kesin"`
	IlkKesim     int                     `yaml:"ilk_kesim"`
	SeviyeFarki  int32                   `yaml:"seviye_farki"`
	Gunluk       int                     `yaml:"gunluk"`
	KadimSans    float64                 `yaml:"kadim_sans"`
	DevamSans    float64                 `yaml:"devam_sans"`
	EnUzunYol    int                     `yaml:"en_uzun_yol"`
	Haritalar    []string                `yaml:"haritalar"`
	KacHarita    int                     `yaml:"kac_harita"`
	AramaYaricap float32                 `yaml:"arama_yaricap"`
	Pusula       [4]float32              `yaml:"pusula"`
	KaziSn       float64                 `yaml:"kazi_sn"`
	BekciAdet    int                     `yaml:"bekci_adet"`
	BekciCan     float64                 `yaml:"bekci_can"`
	BekciSaldiri float64                 `yaml:"bekci_saldiri"`
	ReisCan      float64                 `yaml:"reis_can"`
	ReisSaldiri  float64                 `yaml:"reis_saldiri"`
	SureSn       int                     `yaml:"sure_sn"`
	Birakma      float32                 `yaml:"birakma_mesafesi"`
	Yerliler     map[string]*HazineYerli `yaml:"yerliler"`
	Gold         float64                 `yaml:"gold"`
	XP           float64                 `yaml:"xp"`
	YolArtisi    float64                 `yaml:"yol_artisi"`
	Odul         []string                `yaml:"odul"`
	KadimKat     float64                 `yaml:"kadim_kat"`
	KadimOdul    []string                `yaml:"kadim_odul"`

	Maps       []*Harita   `yaml:"-"` // haritalar sırasıyla
	Items      []ItemCount `yaml:"-"`
	KadimItems []ItemCount `yaml:"-"`
}

func (d *Data) loadHazine(bad func(string, ...any)) {
	c := &Hazine{}
	if err := readYAML(d.dir, "hazine.yaml", c); err != nil {
		bad("%v", err)
		return
	}
	if !c.Acik {
		return
	}
	f := "hazine.yaml: "
	if d.Kule == nil {
		bad(f + "nöbetçilerin değerleri kule.yaml'dan gelir; kule kapalıyken hazine de kapalı olmalı")
		return
	}
	if c.Ad == "" || c.KadimAd == "" || c.MinSeviye < 1 || c.Sans < 0 || c.Sans > 1 || c.Kesin < 1 || c.IlkKesim < 1 || c.Gunluk < 1 || c.KadimSans < 0 || c.KadimSans > 1 ||
		c.DevamSans < 0 || c.DevamSans > 1 || c.EnUzunYol < 1 || c.KacHarita < 1 || c.AramaYaricap < 10 || c.KaziSn <= 0 || c.BekciAdet < 1 ||
		c.BekciCan <= 0 || c.BekciSaldiri <= 0 || c.ReisCan <= 0 || c.ReisSaldiri <= 0 || c.SureSn < 10 || c.Birakma < 20 ||
		c.Gold < 0 || c.XP < 0 || c.YolArtisi < 0 || c.KadimKat < 1 {
		bad(f + "adlar dolu, sayılar 0'dan büyük, şanslar 0 ile 1 arasında olmalı")
	}
	if p := c.Pusula; !(p[0] > p[1] && p[1] > p[2] && p[2] > p[3] && p[3] >= 2) {
		bad(f + "pusula: dört eşik büyükten küçüğe olmalı, sonuncusu en az 2 m")
	}
	for i, kod := range c.Haritalar {
		h := d.MapsByKod[kod]
		if h == nil || h.PvP || len(h.Gecitler) == 0 || i > 0 && len(c.Maps) > 0 && h.Seviye.Min < c.Maps[len(c.Maps)-1].Seviye.Min {
			bad(f+"harita %q haritalar.yaml'da olmalı; pvp olmamalı, geçidi olmalı, seviye sırasıyla yazılmalı", kod)
			continue
		}
		c.Maps = append(c.Maps, h)
		y := c.Yerliler[kod]
		if y == nil || len(y.Bekciler) == 0 {
			bad(f+"yerliler: %s yazılmalı", kod)
			continue
		}
		for _, k := range y.Bekciler {
			if m := d.Monsters[k]; m != nil {
				y.Mobs = append(y.Mobs, m)
			} else {
				bad(f+"yerliler: canavar %q yok", k)
			}
		}
		if y.ReisMob = d.Monsters[y.Reis]; y.ReisMob == nil || y.ReisMob.Saldirilar == nil {
			bad(f+"yerliler: %s: reis %q saldirilar.yaml'da yazılı olmalı", kod, y.Reis)
		}
	}
	if len(c.Maps) == 0 || c.Maps[0].Seviye.Min > c.MinSeviye {
		bad(f + "en az bir harita min_seviye'deki oyuncuya açık olmalı")
	}
	c.Items = d.odulListesi("hazine.yaml", c.Odul, bad)
	c.KadimItems = d.odulListesi("hazine.yaml", c.KadimOdul, bad)
	d.Hazine = c
}
