package login

import (
	"strings"

	"mmo/internal/gamedata"
)

// Sitenin Hazine Haritaları bölümü (/dunya#hazine): kurallar ve her haritadaki nöbetçiler. Sayılar ve adlar hazine.yaml'dan gelir.

type siteHazineYeri struct{ Harita, Bekciler, Reis string }

type siteHazine struct {
	*gamedata.Hazine
	Yerler             []siteHazineYeri
	Sandik, KadimSandi string
}

func siteHazinesi(d *gamedata.Data) *siteHazine {
	c := d.Hazine
	if c == nil {
		return nil
	}
	h := &siteHazine{Hazine: c, Sandik: esyaYazi(d, c.Items), KadimSandi: esyaYazi(d, c.KadimItems)}
	for _, m := range c.Maps {
		y := c.Yerliler[m.Kod]
		var kim []string
		for _, b := range y.Bekciler {
			kim = append(kim, d.Monsters[b].Ad)
		}
		h.Yerler = append(h.Yerler, siteHazineYeri{m.Ad, strings.Join(kim, ", "), d.Monsters[y.Reis].Ad})
	}
	return h
}
