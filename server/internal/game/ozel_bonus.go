package game

import (
	"math"
	"time"

	"mmo/internal/gamedata"
)

// Zindan eşyalarının özel bonusları (gamedata/ozel_bonus.go): yaratığa da oyuncuya da karşı işler, Düello Sezonu maçında yok.

func zindanYaratigi(m *Monster) bool { return m.event != nil && m.event.zindan != nil }

// ozelHasar: p'nin f'ye vereceği hasar; p'nin özel bonuslarıyla, oyuncuya karşı ayrıca onun korumasıyla.
func (p *Player) ozelHasar(f foe, amount int32) int32 {
	if amount <= 0 || f.m == nil && f.p == nil {
		return amount
	}
	o := p.dv.Ozel
	var pay, ek float64
	if f.m != nil {
		ek = p.lutufHasar(f.m, time.Now())
	}
	if f.p != nil {
		pay = float64(f.p.HP) / float64(max(1, f.p.MaxHP))
	} else {
		pay = float64(f.m.HP) / float64(max(1, f.m.MaxHP))
		if zindanYaratigi(f.m) {
			ek += o.MahzenHasar
		}
	}
	if pay < gamedata.ZayifEsik {
		ek += o.ZayifVurus
	}
	if pay > gamedata.SaglamEsik {
		ek += o.IlkVurus
	}
	if ek != 0 {
		amount = int32(math.Round(float64(amount) * (1 + ek/100)))
	}
	if f.p != nil {
		return f.p.ozelKoruma(amount)
	}
	return amount
}

// ozelKoruma: p'ye gelen hasar, Koruma kadar azaltılmış.
func (p *Player) ozelKoruma(amount int32) int32 {
	k := p.dv.Ozel.Koruma
	if g := p.lutfu(); g != nil {
		k += g.d(gamedata.LutufKoruma)
	}
	if k == 0 || amount <= 0 {
		return amount
	}
	return max(1, int32(math.Round(float64(amount)*(1-min(k, 50)/100))))
}

// ozelVurus: p yaratığa vurur; bonuslar doldurur.
func (w *World) ozelVurus(p *Player, m *Monster, amount int32, now time.Time) {
	once := m.HP
	oluydu := m.Dead
	w.damageMonster(m, p, amount, now)
	if !oluydu {
		p.ozelDolum(once-m.HP, m.Dead)
		w.lutufVurdu(p, m, once-m.HP, now)
	}
}

// ozelDolum: p'nin verdiği hasardan can çalma; hedef öldüyse dolan can ile mana.
func (p *Player) ozelDolum(verilen int32, oldu bool) {
	o := p.dv.Ozel
	if g := p.lutfu(); g != nil {
		o.CanCal += g.d(gamedata.LutufCanCal)
	}
	if p.Dead || (o.CanCal == 0 && o.OlumCan == 0 && o.OlumMana == 0) {
		return
	}
	can := float64(max(0, verilen)) * o.CanCal / 100
	if oldu {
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

// ozelSifa: from'un verdiği iyileştirmenin çarpanı; PvP dahil her yerde (Yavuz, 26.12.2026). Düello Sezonu maçında
// değerler eşittir (duelDerived), eşya bonusu yoktur.
func ozelSifa(from *Player) float64 {
	if from == nil {
		return 1
	}
	return 1 + from.dv.Ozel.Sifa/100
}
