package gamedata

import (
	"math"
	"strings"
)

// kule.yaml: Nöbet Kulesi. Açıklamalar dosyanın kendisinde.

// Lütufların türleri (game/lutuf.go).
const (
	LutufHasar    = "hasar"
	LutufKritik   = "kritik"
	LutufBekci    = "bekci"
	LutufInfaz    = "infaz"
	LutufOfke     = "ofke"
	LutufCam      = "cam"
	LutufCan      = "can"
	LutufKoruma   = "koruma"
	LutufCanCal   = "can_cal"
	LutufPinar    = "pinar"
	LutufKalkan   = "kalkan"
	LutufDiken    = "diken"
	LutufSonNefes = "son_nefes"
	LutufBekleme  = "bekleme"
	LutufHiz      = "hiz"
	LutufDans     = "dans"
	LutufPatlama  = "patlama"
	LutufZincir   = "zincir"
	LutufGunes    = "gunes"
)

var lutufTurleri = map[string]bool{LutufHasar: true, LutufKritik: true, LutufBekci: true, LutufInfaz: true, LutufOfke: true, LutufCam: true,
	LutufCan: true, LutufKoruma: true, LutufCanCal: true, LutufPinar: true, LutufKalkan: true, LutufDiken: true, LutufSonNefes: true,
	LutufBekleme: true, LutufHiz: true, LutufDans: true, LutufPatlama: true, LutufZincir: true, LutufGunes: true}

// Lütfun nadirliği, istemciye giden sayısıyla.
var LutufNadirlikleri = []string{"siradan", "nadir", "efsane"}

type Lutuf struct {
	Kod      string  `yaml:"kod"`
	Ad       string  `yaml:"ad"`
	Aciklama string  `yaml:"aciklama"`
	Tur      string  `yaml:"tur"`
	Deger    float64 `yaml:"deger"`
	EnCok    int     `yaml:"en_cok"`
	Nadirlik string  `yaml:"nadirlik"`
	Aile     string  `yaml:"aile"`

	Seviye int `yaml:"-"` // nadirliğin sırası
}

// Haftanın lanetinin türleri.
const (
	LanetYagmur = "yagmur"
	LanetHiz    = "hiz"
	LanetZirh   = "zirh"
	LanetIksir  = "iksir"
)

type KuleLanet struct {
	Ad       string  `yaml:"ad"`
	Aciklama string  `yaml:"aciklama"`
	Tur      string  `yaml:"tur"`
	Deger    float64 `yaml:"deger"`
	Ara      float64 `yaml:"ara"`
}

// KuleKusagi: beş katlık bölüm.
type KuleKusagi struct {
	Ad         string   `yaml:"ad"`
	Gok        string   `yaml:"gok"`
	Canavarlar []string `yaml:"canavarlar"`
	Bekci      string   `yaml:"bekci"`

	Mobs  []*Monster `yaml:"-"`
	Bekli *Monster   `yaml:"-"`
}

type KuleOdul struct {
	Kat        int      `yaml:"kat"`
	SeviyeGold int64    `yaml:"seviye_gold"`
	Odul       []string `yaml:"odul"`

	Items []ItemCount `yaml:"-"`
}

type KuleSayfa struct {
	Kat  int    `yaml:"kat"`
	Yazi string `yaml:"yazi"`
}

// KuleKusakKat: bir kuşağın kat sayısı; sonuncusu bekçi katıdır.
const KuleKusakKat = 5

type Kule struct {
	Acik          bool               `yaml:"acik"`
	Ad            string             `yaml:"ad"`
	Aciklama      string             `yaml:"aciklama"`
	Harita        string             `yaml:"harita"`
	MinSeviye     int32              `yaml:"min_seviye"`
	Yaricap       float32            `yaml:"yaricap"`
	HazirlikSn    int                `yaml:"hazirlik_sn"`
	KatSn         int                `yaml:"kat_sn"`
	BekciSn       int                `yaml:"bekci_sn"`
	SecimSn       int                `yaml:"secim_sn"`
	AraSn         int                `yaml:"ara_sn"`
	Yenileme      int                `yaml:"yenileme"`
	KatSifa       float64            `yaml:"kat_sifa"`
	KatXP         float64            `yaml:"kat_xp"`
	BekciXP       float64            `yaml:"bekci_xp"`
	KatGold       float64            `yaml:"kat_gold"`
	BekciGold     float64            `yaml:"bekci_gold"`
	TekrarPay     float64            `yaml:"tekrar_pay"`
	KopmaSn       int                `yaml:"kopma_sn"`
	SinifSaldiri  map[string]float64 `yaml:"sinif_saldiri"`
	CanArtis      float64            `yaml:"can_artis"`
	SaldiriArtis  float64            `yaml:"saldiri_artis"`
	SeviyePay     []ZindanPay        `yaml:"seviye_pay"`
	BekciCan      float64            `yaml:"bekci_can"`
	BekciSaldiri  float64            `yaml:"bekci_saldiri"`
	Adet          KuleAdet           `yaml:"adet"`
	Kusaklar      []KuleKusagi
	Lanetler      []KuleLanet
	NadirlikSans  map[string]float64 `yaml:"nadirlik_sans"`
	Lutuflar      []Lutuf
	Gunluk        []KuleOdul
	Ilk           []KuleOdul
	Haftalik      KuleHaftalik
	GunlukSayfasi []KuleSayfa `yaml:"gunluk_sayfalari"`

	Map        *Harita           `yaml:"-"`
	Event      *Event            `yaml:"-"`
	LutufByKod map[string]*Lutuf `yaml:"-"`
}

type KuleAdet struct {
	Taban     int `yaml:"taban"`
	KatBasina int `yaml:"kat_basina"`
	EnCok     int `yaml:"en_cok"`
}

type KuleHaftalik struct {
	EnAzKat    int        `yaml:"en_az_kat"`
	Unvan      string     `yaml:"unvan"`
	Odul       [][]string `yaml:"odul"`
	Gosterilen int        `yaml:"gosterilen"`

	Items [][]ItemCount `yaml:"-"`
}

// Kusak: kat (1'den) hangi kuşakta ve bekçi katı mı.
func (k *Kule) Kusak(kat int) (*KuleKusagi, bool) {
	return &k.Kusaklar[(kat-1)/KuleKusakKat%len(k.Kusaklar)], kat%KuleKusakKat == 0
}

// Pay: 1. kattaki yaratığın can ve saldırı çarpanı.
func (k *Kule) Pay(level int32) (can, saldiri float64) { return seviyePayi(k.SeviyePay, level) }

func (d *Data) loadKule(bad func(string, ...any)) {
	k := &Kule{}
	if err := readYAML(d.dir, "kule.yaml", k); err != nil {
		bad("%v", err)
		return
	}
	if !k.Acik {
		return
	}
	f := "kule.yaml: "
	h := d.MapsByKod[k.Harita]
	if h == nil || len(h.Gecitler) > 0 || h.PvP {
		bad(f+"harita %q haritalar.yaml'da olmalı; geçidi olmamalı, pvp olmamalı", k.Harita)
		return
	}
	k.Map, d.Kule = h, k
	if k.Yaricap < 10 || k.Yaricap > h.Size/2-4 || k.MinSeviye < 1 || k.HazirlikSn < 1 || k.KatSn < 10 || k.BekciSn < 10 || k.SecimSn < 5 || k.AraSn < 1 ||
		k.Yenileme < 0 || k.KatXP < 0 || k.BekciXP < 0 || k.KatGold < 0 || k.BekciGold < 0 || k.TekrarPay <= 0 || k.TekrarPay > 1 || k.KopmaSn < 0 || k.CanArtis < 0 || k.SaldiriArtis < 0 || k.BekciCan <= 0 || k.BekciSaldiri <= 0 ||
		k.Adet.Taban < 1 || k.Adet.KatBasina < 1 || k.Adet.EnCok < k.Adet.Taban {
		bad(f + "yaricap haritaya sığmalı, süreler ve sayılar 0'dan büyük olmalı")
	}
	for i, b := range k.SeviyePay {
		if b.Can <= 0 || b.Saldiri <= 0 || i > 0 && b.Seviye <= k.SeviyePay[i-1].Seviye {
			bad(f + "seviye_pay: seviyeler artan, can ve saldiri 0'dan büyük olmalı")
		}
	}
	for _, c := range d.Classes {
		if k.SinifSaldiri[c.Kod] <= 0 {
			bad(f+"sinif_saldiri: %s 0'dan büyük olmalı", c.Kod)
		}
	}
	if len(k.Kusaklar) == 0 || len(k.Lanetler) == 0 {
		bad(f + "kusaklar ve lanetler boş olamaz")
	}
	for i := range k.Kusaklar {
		s := &k.Kusaklar[i]
		for _, kod := range s.Canavarlar {
			if m := d.Monsters[kod]; m != nil {
				s.Mobs = append(s.Mobs, m)
			} else {
				bad(f+"%s: canavar %q yok", s.Ad, kod)
			}
		}
		s.Bekli = d.Monsters[s.Bekci]
		if s.Bekli == nil || s.Bekli.Saldirilar == nil || len(s.Mobs) == 0 {
			bad(f+"%s: canavarlar dolu olmalı; bekçi %q saldirilar.yaml'da yazılı olmalı", s.Ad, s.Bekci)
		}
	}
	for _, l := range k.Lanetler {
		switch l.Tur {
		case LanetYagmur:
			if l.Ara <= 0 || l.Deger <= 0 {
				bad(f+"lanet %s: ara ve deger 0'dan büyük olmalı", l.Ad)
			}
		case LanetHiz, LanetZirh, LanetIksir:
			if l.Deger <= 0 {
				bad(f+"lanet %s: deger 0'dan büyük olmalı", l.Ad)
			}
		default:
			bad(f+"lanet %s: tur %q tanınmıyor", l.Ad, l.Tur)
		}
	}
	k.LutufByKod = map[string]*Lutuf{}
	say := map[int]int{}
	for i := range k.Lutuflar {
		l := &k.Lutuflar[i]
		l.Seviye = -1
		for j, n := range LutufNadirlikleri {
			if n == l.Nadirlik {
				l.Seviye = j
			}
		}
		if l.Kod == "" || k.LutufByKod[l.Kod] != nil || !lutufTurleri[l.Tur] || l.Seviye < 0 || l.Deger <= 0 || l.EnCok < 1 {
			bad(f+"lütuf %q: kod tek, tur ve nadirlik tanınır, deger ve en_cok 0'dan büyük olmalı", l.Ad)
		}
		k.LutufByKod[l.Kod] = l
		say[l.Seviye]++
	}
	for j, n := range LutufNadirlikleri {
		if say[j] < 3 || k.NadirlikSans[n] <= 0 {
			bad(f+"%s nadirlikte en az 3 lütuf ve 0'dan büyük nadirlik_sans olmalı", n)
		}
	}
	odul := func(list []KuleOdul) {
		for i := range list {
			o := &list[i]
			o.Items = d.odulListesi("kule.yaml", o.Odul, bad)
			if o.Kat < 1 || i > 0 && o.Kat <= list[i-1].Kat || o.SeviyeGold < 0 {
				bad(f + "ödül basamakları artan kat sırasıyla olmalı")
			}
		}
	}
	odul(k.Gunluk)
	odul(k.Ilk)
	for _, o := range k.Haftalik.Odul {
		k.Haftalik.Items = append(k.Haftalik.Items, d.odulListesi("kule.yaml", o, bad))
	}
	if k.Haftalik.Gosterilen < 1 || k.Haftalik.EnAzKat < 1 {
		bad(f + "haftalik: gosterilen ve en_az_kat en az 1 olmalı")
	}
	for i, s := range k.GunlukSayfasi {
		if s.Yazi == "" || s.Kat < 1 || i > 0 && s.Kat <= k.GunlukSayfasi[i-1].Kat {
			bad(f + "gunluk_sayfalari artan kat sırasıyla olmalı, yazısı boş olamaz")
		}
	}
	orta := h.Size / 2
	h.Engeller = append(h.Engeller, duvarKutulari(h.Size, func(x, z float32) bool { return math.Hypot(float64(x-orta), float64(z-orta)) < float64(k.Yaricap) })...)
	k.Event = &Event{Kod: "kule", Ad: k.Ad, Aciklama: strings.TrimSpace(k.Aciklama), Harita: k.Harita, Tur: "kule", SureDk: 60, MinSeviye: k.MinSeviye, Map: h}
}
