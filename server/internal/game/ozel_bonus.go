package game

import (
	"math"
	"time"

	"mmo/internal/gamedata"
)

// Zindan eşyalarının özel bonusları (gamedata/ozel_bonus.go). Koruma her hasara karşı işler; öbürleri PvP'de ve düelloda yok.

func zindanYaratigi(m *Monster) bool { return m.event != nil && m.event.zindan != nil }

// ozelHasar: p'nin f'ye vereceği hasar; yaratığa karşı p'nin özel bonuslarıyla, oyuncuya karşı onun korumasıyla.
func (p *Player) ozelHasar(f foe, amount int32) int32 {
	if f.p != nil {
		return f.p.ozelKoruma(amount)
	}
	if f.m == nil || amount <= 0 {
		return amount
	}
	o, m := p.dv.Ozel, f.m
	pay := float64(m.HP) / float64(max(1, m.MaxHP))
	var ek float64
	if pay < gamedata.ZayifEsik {
		ek += o.ZayifVurus
	}
	if pay > gamedata.SaglamEsik {
		ek += o.IlkVurus
	}
	if zindanYaratigi(m) {
		ek += o.MahzenHasar
	}
	if ek == 0 {
		return amount
	}
	return int32(math.Round(float64(amount) * (1 + ek/100)))
}

// ozelKoruma: p'ye gelen hasar, Koruma kadar azaltılmış.
func (p *Player) ozelKoruma(amount int32) int32 {
	k := p.dv.Ozel.Koruma
	if k == 0 || amount <= 0 {
		return amount
	}
	return max(1, int32(math.Round(float64(amount)*(1-min(k, 50)/100))))
}

// ozelVurus: p yaratığa vurur; can çalma ve öldürünce dolan can ile mana.
func (w *World) ozelVurus(p *Player, m *Monster, amount int32, now time.Time) {
	once := m.HP
	oluydu := m.Dead
	w.damageMonster(m, p, amount, now)
	o := p.dv.Ozel
	if oluydu || p.Dead || (o.CanCal == 0 && o.OlumCan == 0 && o.OlumMana == 0) {
		return
	}
	can := float64(max(0, once-m.HP)) * o.CanCal / 100
	if m.Dead {
		can += float64(p.MaxHP) * o.OlumCan / 100
		if mana := int32(math.Round(float64(p.dv.MaxMP) * o.OlumMana / 100)); mana > 0 && p.MP < p.dv.MaxMP {
			p.MP = min(p.dv.MaxMP, p.MP+mana)
			p.stateDirty = true
		}
	}
	if hp := int32(math.Round(can)); hp > 0 && p.HP < p.MaxHP {
		p.HP = min(p.MaxHP, p.HP+hp)
		p.hpDirty, p.stateDirty = true, true
	}
}

// ozelSifa: from'un t'ye verdiği iyileştirmenin çarpanı (PvP haritasında ve düelloda 1).
func (w *World) ozelSifa(from, t *Player) float64 {
	if from == nil || from.duel != nil || t.duel != nil || w.pvpMap(t.X, t.Z) != nil {
		return 1
	}
	return 1 + from.dv.Ozel.Sifa/100
}
