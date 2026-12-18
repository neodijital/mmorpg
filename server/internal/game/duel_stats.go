package game

import (
	"math"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// Düello Sezonu maç değerleri ve maç iksirleri (Yavuz kurgusu 18.12.2026).

// duelClasses: maç değerlerinin ortalandığı dört oyuncu sınıfı.
var duelClasses = []pb.CharacterClass{pb.CharacterClass_CLASS_WARRIOR, pb.CharacterClass_CLASS_ROGUE,
	pb.CharacterClass_CLASS_MAGE, pb.CharacterClass_CLASS_PRIEST}

// duelDerived: herkesin maçtaki değerleri. Özellikler: duello.yaml → degerler.seviye'de dört sınıfın ortalama
// özellikleri + o seviyeye kadar kazanılan serbest puanların dörde eşit dağıtılmışı. Can, mana, saldırı, zırh
// her sınıfın kendi formülüyle bu özelliklerden hesaplanıp ortalanır; kritik çeviklikten. Üstüne turnuva
// ekipmanı (degerler.ekipman). Karakterin sınıfı, seviyesi, puanları ve eşyaları hiç sayılmaz.
func (w *World) duelDerived() derived {
	if w.duel.dv == nil {
		dv := computeDuelDerived(w.data)
		w.duel.dv = &dv
	}
	return *w.duel.dv
}

func computeDuelDerived(d *gamedata.Data) derived {
	s := d.Duel.Degerler
	n := int32(0)
	var sum gamedata.Stats
	for _, c := range duelClasses {
		if d.Classes[c] == nil {
			continue
		}
		sum = sum.Add(d.BaseStats(c, s.Seviye))
		n++
	}
	if n == 0 {
		return derived{MaxHP: 1, Attack: 1}
	}
	avg := func(v int32) int32 { return int32(math.Round(float64(v) / float64(n))) }
	pts := d.FreePointsTotal(s.Seviye)
	q := pts / 4
	st := gamedata.Stats{Guc: avg(sum.Guc) + q, Cev: avg(sum.Cev) + q, Zeka: avg(sum.Zeka) + q, Day: avg(sum.Day) + pts - 3*q}

	var hp, mp, atk, arm float64
	for _, c := range duelClasses {
		if d.Classes[c] == nil {
			continue
		}
		// Sınıfın kendi başlangıç özellikleri üstüne "alloc" = hedef özellikler - sınıfınki: sonuç herkes için st.
		base := d.BaseStats(c, s.Seviye)
		alloc := gamedata.Stats{Guc: st.Guc - base.Guc, Cev: st.Cev - base.Cev, Zeka: st.Zeka - base.Zeka, Day: st.Day - base.Day}
		r := computeDerived(d, c, s.Seviye, alloc, &Inventory{}, statMods{vitMul: 1})
		hp += float64(r.MaxHP)
		mp += float64(r.MaxMP)
		atk += float64(r.Attack)
		arm += float64(r.Armor)
	}
	f := float64(n)
	dv := d.Genel.Dovus
	attack := int32(math.Round(atk/f)) + s.Ekipman.Saldiri
	return derived{
		Stats:     st,
		MaxHP:     int32(math.Round(hp/f)) + s.Ekipman.Can,
		MaxMP:     int32(math.Round(mp / f)),
		Attack:    attack,
		HealPower: attack, // maçta herkes aynı: iyileştirme saldırıyla
		Armor:     int32(math.Round(arm/f)) + s.Ekipman.Zirh,
		Crit:      min(dv.KritikTaban+float64(st.Cev)*dv.KritikCeviklikBasina, dv.KritikEnFazla),
	}
}

// handleDuelPotion: maçta verilen iksirden biri içilir (çantadaki iksirler maçta kullanılmaz).
func (w *World) handleDuelPotion(p *Player, req *pb.DuelPotionRequest) {
	l := p.duel
	if l == nil {
		return
	}
	if l.phase != "dovus" {
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "iksir dövüş başlayınca içilir")
		return
	}
	i, kod := 0, w.data.Duel.Iksir.Can
	if req.Mp {
		i, kod = 1, w.data.Duel.Iksir.Mana
	}
	it := w.data.Items[kod]
	if it == nil || p.duelPots[i] <= 0 {
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "maç iksirin kalmadı")
		return
	}
	if !w.applyPotion(p, it, time.Now()) {
		return
	}
	p.duelPots[i]--
	w.sendDuelState(l)
}
