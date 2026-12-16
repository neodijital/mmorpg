package game

import (
	"fmt"

	"mmo/internal/gamedata"
)

// Ganimet kuralları: kurgu belgesi "10. Nadir eşyalar", "10.1 Boss drop'u", "10.2 Ortak drop havuzları",
// "10.3 Seviye farkında nadir drop azalır".

// dropFactor, eşyanın düşme şansının çarpanı. Oyuncu canavardan nadir_seviye_farki ve daha fazla
// yüksek seviyeliyse nadir, unique eşya ve parşömenlerin şansı her ek seviye için azalır.
func dropFactor(d *gamedata.Data, playerLevel, monsterLevel int32, boss bool, it *gamedata.Item) float64 {
	dr := d.Genel.Drop
	if !it.LevelBound() || (boss && !dr.BosslaraUygula) {
		return 1
	}
	gap := playerLevel - monsterLevel
	if gap < dr.NadirSeviyeFarki {
		return 1
	}
	return max(0, 1-float64(gap-dr.NadirSeviyeFarki+1)*dr.NadirAzalma)
}

// pickPool, havuzdan ağırlığına göre bir eşya seçer.
func (w *World) pickPool(h *gamedata.Havuz) *gamedata.Item {
	var total float64
	for _, he := range h.Esyalar {
		total += he.Agirlik
	}
	r := w.rng.Float64() * total
	for _, he := range h.Esyalar {
		if r < he.Agirlik {
			return w.data.Items[he.Esya]
		}
		r -= he.Agirlik
	}
	return w.data.Items[h.Esyalar[len(h.Esyalar)-1].Esya]
}

// pickOne, listeden_bir seçeneklerinden ağırlığına göre birini, havuzsa havuzdan bir eşyayı seçer.
func (w *World) pickOne(lb *gamedata.ListedenBir) *gamedata.Item {
	var total float64
	for _, sc := range lb.Secenekler {
		total += sc.Agirlik
	}
	r := w.rng.Float64() * total
	chosen := lb.Secenekler[len(lb.Secenekler)-1]
	for _, sc := range lb.Secenekler {
		if r < sc.Agirlik {
			chosen = sc
			break
		}
		r -= sc.Agirlik
	}
	if chosen.Havuz != "" {
		return w.pickPool(w.data.Pools[chosen.Havuz])
	}
	return w.data.Items[chosen.Esya]
}

// rollDrops, canavar ölünce sandığa girecek eşyaları belirler:
//  1. dusenler: her satır ayrı denenir (havuz satırında havuzdan bir eşya).
//  2. kesin: boss'ta her seferinde düşenler.
//  3. listeden_bir: kesin bir eşya, bonus_sans ile bir tane daha.
//  4. kesin_nadir (eski kural): nadir düşmediyse düşenlerdeki nadirlerden biri.
func (w *World) rollDrops(p *Player, m *Monster) []gamedata.ItemCount {
	def := m.def
	var got []gamedata.ItemCount
	add := func(it *gamedata.Item, n int) {
		for i := range got {
			if got[i].Item == it.Kod && it.Yigin > 1 {
				got[i].Count += n
				return
			}
		}
		if it.Yigin > 1 {
			got = append(got, gamedata.ItemCount{Item: it.Kod, Count: n})
			return
		}
		for range n {
			got = append(got, gamedata.ItemCount{Item: it.Kod, Count: 1})
		}
	}
	rareDropped := false
	for _, dr := range def.Dusenler {
		var it *gamedata.Item
		if dr.Havuz != "" {
			it = w.pickPool(w.data.Pools[dr.Havuz])
		} else {
			it = w.data.Items[dr.Esya]
		}
		if w.rng.Float64()*100 < dr.Sans*dropFactor(w.data, p.Level, m.Level, def.Boss, it) {
			add(it, 1)
			rareDropped = rareDropped || it.Nadir
		}
	}
	for _, k := range def.Kesin {
		// Bossta kesin eşyalar her zaman düşer. Elit ve bekçide (13.7) kesin nadir ve parşömen de
		// seviye farkı kuralına (10.3) girer: fark 9 ve üstünde hiç düşmez.
		it := w.data.Items[k.Esya]
		if f := dropFactor(w.data, p.Level, m.Level, def.Boss, it); f < 1 && w.rng.Float64() >= f {
			continue
		}
		add(it, k.Adet)
	}
	if lb := def.ListedenBir; lb != nil {
		rolls := 1
		if w.rng.Float64()*100 < lb.BonusSans {
			rolls = 2
			w.sendSystem(p, "Çifte ganimet!")
		}
		for range rolls {
			it := w.pickOne(lb)
			if w.rng.Float64() < dropFactor(w.data, p.Level, m.Level, def.Boss, it) {
				add(it, 1)
			}
		}
	}
	if def.KesinNadir && !rareDropped && def.ListedenBir == nil {
		var rares []*gamedata.Item
		for _, dr := range def.Dusenler {
			if it := w.data.Items[dr.Esya]; dr.Esya != "" && it.Nadir {
				rares = append(rares, it)
			}
		}
		if len(rares) > 0 {
			add(rares[w.rng.IntN(len(rares))], 1)
		}
	}
	if len(got) > 0 {
		w.log.Debug("ganimet", "canavar", def.Kod, "oyuncu", p.Name, "esyalar", fmt.Sprint(got))
	}
	return got
}
