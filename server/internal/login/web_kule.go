package login

import (
	"fmt"
	"strings"

	"mmo/internal/gamedata"
)

// Sitenin Nöbet Kulesi sayfası (/kule): kuşaklar ve bekçileri, lütuflar, haftanın lanetleri, sandıklar. Sayıların ve
// adların hepsi kule.yaml'dan gelir; oyun değişince sayfa kendiliğinden değişir.

type siteKusak struct {
	Ad    string
	Kat   string // "1-5"
	Kim   string // "Boz Kurt, Haydut Çırağı"
	Bekci siteYaratik
}

type siteLutuf struct{ Ad, Yazi, Nadirlik string }

type siteLutufAilesi struct {
	Ad, Yazi string
	Lutuflar []siteLutuf
}

type siteBasamak struct{ Ad, Odul string }

type siteKule struct {
	*gamedata.Kule
	Bolumler []siteKusak
	Aileler  []siteLutufAilesi
	Sandik   []siteBasamak // günlük
	Rekor    []siteBasamak // ömürde bir kez
	Derece   []siteBasamak // haftalık sıralama
	Lutuf    int           // lütuf sayısı
}

var lutufAileleri = []struct{ kod, ad, yazi string }{
	{"aurelian", "Aurelian'ın lütufları", "Saldırı. Daha sert vurmak isteyene."},
	{"sylvara", "Sylvara'nın lütufları", "Dayanma. Daha yukarıya sağ çıkmak isteyene."},
	{"daidalos", "Daidalos'un lütufları", "Hüner. Dövüşün şeklini değiştirenler."},
}

var nadirlikAdlari = map[string]string{"siradan": "", "nadir": "Nadir", "efsane": "Efsane"}

func siteKulesi(d *gamedata.Data, yaratik func(*gamedata.Monster) siteYaratik) *siteKule {
	c := d.Kule
	if c == nil {
		return nil
	}
	k := &siteKule{Kule: c, Lutuf: len(c.Lutuflar)}
	for i, x := range c.Kusaklar {
		n := gamedata.KuleKusakKat
		b := siteKusak{Ad: x.Ad, Kat: fmt.Sprintf("%d-%d", i*n+1, (i+1)*n), Bekci: yaratik(d.Monsters[x.Bekci])}
		var kim []string
		for _, m := range x.Canavarlar {
			kim = append(kim, d.Monsters[m].Ad)
		}
		b.Kim = strings.Join(kim, ", ")
		k.Bolumler = append(k.Bolumler, b)
	}
	for _, a := range lutufAileleri {
		s := siteLutufAilesi{Ad: a.ad, Yazi: a.yazi}
		for _, l := range c.Lutuflar {
			if l.Aile == a.kod {
				s.Lutuflar = append(s.Lutuflar, siteLutuf{l.Ad, strings.ReplaceAll(l.Aciklama, "{d}", fmt.Sprintf("%g", l.Deger)), nadirlikAdlari[l.Nadirlik]})
			}
		}
		k.Aileler = append(k.Aileler, s)
	}
	basamak := func(l []gamedata.KuleOdul) []siteBasamak {
		var out []siteBasamak
		for _, o := range l {
			s := siteBasamak{Ad: fmt.Sprintf("%d. kat", o.Kat), Odul: esyaYazi(d, o.Items)}
			if o.SeviyeGold > 0 {
				s.Odul = strings.TrimSuffix("Gold, "+s.Odul, ", ")
			}
			out = append(out, s)
		}
		return out
	}
	k.Sandik, k.Rekor = basamak(c.Gunluk), basamak(c.Ilk)
	for i, o := range c.Haftalik.Items {
		s := siteBasamak{Ad: fmt.Sprintf("%d.", i+1), Odul: esyaYazi(d, o)}
		if i == 0 && c.Haftalik.Unvan != "" {
			s.Odul += fmt.Sprintf(" ve bir hafta \"%s\" unvanı", c.Haftalik.Unvan)
		}
		k.Derece = append(k.Derece, s)
	}
	return k
}
