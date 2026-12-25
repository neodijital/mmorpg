package login

import (
	"fmt"
	"slices"
	"strings"
	"unicode"
	"unicode/utf8"

	"mmo/internal/gamedata"
)

// Sitenin zindan sayfası (/zindan): odalar, yaratıklar, yalnız orada çıkan eşyalar ve ödül kutuları. Sayıların ve adların
// hepsi zindan.yaml, esyalar.yaml ve kutular.yaml'dan gelir; oyun değişince sayfa kendiliğinden değişir.

type siteOda struct {
	Ad   string
	Kim  string // "11 Mahzen Zombisi, 5 Mahzen Hortlağı"
	Boss bool
}

type siteBonus struct{ Ad, Yazi string }

// siteGanimet: zindan eşyasının kartı.
type siteGanimet struct {
	Ad, Resim string
	Tur       string // "Çift hançer", "Yüzük"
	Sinif     string // silahı kullanan sınıf
	Sart      string // takmak için gereken
	Bonus     []siteBonus
}

type siteKutu struct {
	Ad, Resim string
	Icerik    []string
}

type siteZindan struct {
	*gamedata.Zindan
	Odalar      []siteOda
	Yaratiklar  []siteYaratik
	Kral        siteYaratik
	Silahlar    []siteGanimet
	Takilar     []siteGanimet
	Kolye       []siteGanimet // en nadir eşya: ayrı zar
	Parsomenler []string      // yaratıklardan düşen Upgrade Scroll'lar
	Ortak       []siteBonus   // bütün silahlarda aynı olan bonus: her kartta yinelenmez
	Bitiren     string
	Hizli       string
}

var takiAdlari = map[string]string{"yuzuk": "Yüzük", "kupe": "Küpe", "kolye": "Kolye", "kemer": "Kemer"}

var dereceAdlari = map[string]string{"gumus": "Gümüş", "altin": "Altın Kakmalı", "mithril": "Mithril"}

func siteZindani(d *gamedata.Data, yaratik func(*gamedata.Monster) siteYaratik) *siteZindan {
	c := d.Zindan
	if c == nil {
		return nil
	}
	z := &siteZindan{Zindan: c, Kral: yaratik(c.BossDef), Bitiren: esyaYazi(d, c.Items), Hizli: esyaYazi(d, c.FastItems)}
	gorulen := map[string]bool{}
	for i, o := range c.Odalar {
		s := siteOda{Ad: o.Ad, Boss: i == len(c.Odalar)-1}
		var kim []string
		for _, m := range o.Mobs {
			t := d.Monsters[m.Monster]
			kim = append(kim, fmt.Sprintf("%d %s", m.Count, t.Ad))
			if !gorulen[m.Monster] {
				gorulen[m.Monster] = true
				z.Yaratiklar = append(z.Yaratiklar, yaratik(t))
				for _, x := range t.Dusenler {
					if it := d.Items[x.Esya]; it != nil && it.Tur == "parsomen" && !slices.Contains(z.Parsomenler, it.Ad) {
						z.Parsomenler = append(z.Parsomenler, it.Ad)
					}
				}
			}
		}
		s.Kim = strings.Join(kim, ", ")
		z.Odalar = append(z.Odalar, s)
	}
	z.Silahlar = ganimetler(d, c.Ad, c.Ganimet.Silahlar)
	z.Takilar = ganimetler(d, c.Ad, c.Ganimet.Takilar)
	z.Kolye = ganimetler(d, c.Ad, []string{c.Ganimet.Kolye})
	if len(z.Silahlar) > 1 {
		for _, b := range z.Silahlar[0].Bonus {
			if !slices.ContainsFunc(z.Silahlar, func(s siteGanimet) bool { return !slices.Contains(s.Bonus, b) }) {
				z.Ortak = append(z.Ortak, b)
			}
		}
		for i := range z.Silahlar {
			z.Silahlar[i].Bonus = slices.DeleteFunc(z.Silahlar[i].Bonus, func(b siteBonus) bool { return slices.Contains(z.Ortak, b) })
		}
	}
	return z
}

func ganimetler(d *gamedata.Data, zindan string, kodlar []string) []siteGanimet {
	var out []siteGanimet
	for _, kod := range kodlar {
		it := d.Items[kod]
		g := siteGanimet{Ad: it.Ad, Tur: takiAdlari[it.Tur], Sart: fmt.Sprintf("%d. seviye", it.Seviye)}
		if it.IsWeapon() && len(it.Classes) > 0 {
			s := d.Classes[it.Classes[0]]
			g.Tur, g.Sinif, g.Sart = sinifYazi[s.Kod][2], s.Ad, it.StatReqText()
			if s.Kod == "cevik" {
				if g.Tur = "Çift hançer"; it.IsBow() {
					g.Tur = "Yay"
				}
			}
		}
		if r := "e_" + kod; resimVar(r) {
			g.Resim = r
		}
		for _, b := range it.Ozel.Yazilar(zindan) {
			ad, yazi, _ := strings.Cut(b, ": ")
			g.Bonus = append(g.Bonus, siteBonus{ad, ilkBuyuk(yazi)})
		}
		out = append(out, g)
	}
	return out
}

func ilkBuyuk(s string) string {
	r, n := utf8.DecodeRuneInString(s)
	return string(unicode.TurkishCase.ToUpper(r)) + s[n:]
}

func esyaYazi(d *gamedata.Data, l []gamedata.ItemCount) string {
	var s []string
	for _, x := range l {
		ad := d.Items[x.Item].Ad
		if x.Count > 1 {
			ad = fmt.Sprintf("%d %s", x.Count, ad)
		}
		s = append(s, ad)
	}
	return strings.Join(s, ", ")
}

// siteKutulari: Bronz, Gümüş ve Altın Kutu'dan çıkabilenler. Oyunda gösterilmeyen yüzdeler burada da yazılmaz.
func siteKutulari(d *gamedata.Data) []siteKutu {
	var out []siteKutu
	for _, kod := range []string{"bronz_kutu", "gumus_kutu", "altin_kutu"} {
		b, it := d.Boxes[kod], d.Items[kod]
		if b == nil || it == nil {
			continue
		}
		k := siteKutu{Ad: it.Ad, Icerik: []string{"Gold, seviyen arttıkça çoğalır"}}
		if r := "e_" + kod; resimVar(r) {
			k.Resim = r
		}
		var silah []string
		silahYeri := 0
		for _, z := range b.Icerik {
			ilk := d.Items[z.Items[0].Item]
			switch {
			case len(z.Esyalar) == 0:
				k.Icerik = append(k.Icerik, esyaYazi(d, z.Items))
			case ilk.Derece != "":
				k.Icerik = append(k.Icerik, dereceAdlari[ilk.Derece]+" set parçası")
			case ilk.IsWeapon():
				if silah = append(silah, fmt.Sprint(ilk.Seviye)); len(silah) == 1 {
					silahYeri = len(k.Icerik)
					k.Icerik = append(k.Icerik, "")
				}
			}
		}
		if len(silah) > 0 {
			k.Icerik[silahYeri] = strings.Join(silah, " ya da ") + ". seviye unique silah"
		}
		out = append(out, k)
	}
	return out
}
