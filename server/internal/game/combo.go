package game

import (
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// Combo (Yavuz isteği 24.12.2026; genel.yaml → dovus.combo). Knight Online'da oyuncu skill'in vuruşu çıkınca kısa bir
// adım atarak (W-S) animasyonun kalanını keser ve sonraki skill'i daha erken basar. Burada da öyle: dururken basılan
// skill'den en_erken saniye sonra başlayan, en az adim metrelik adım animasyon kilidini keser; sonraki skill hemen
// basılır (vuruş çıksın diye skill'den en az sure saniye sonra). Adım erken başlarsa combo kaçar. Koşarken basılan
// skill'in combo'su yoktur: koşarken tuşa basılı tutan oyuncu kendiliğinden combo yapmaz. Okçu adımdan sonra durmalı,
// ama yay.durma_suresi kadar beklemez (comboDurus).

type comboDurum struct {
	bas    time.Time       // skill'in basıldığı an
	skill  *gamedata.Skill // combo'su yapılabilecek skill; nil: yok, kaçtı ya da yapıldı
	basla  bool            // adım başladı
	yol    float32         // atılan adımın uzunluğu (m)
	yapti  bool            // son skill'in combo'su yapıldı: sıradaki ana skill daha az mana harcar
	toplam int             // yapılan combo sayısı (ölçüm)
}

// comboBasla: skill basıldı (spendSkill). Koşarken basılan skill'in combo'su olmaz.
func (w *World) comboBasla(p *Player, sk *gamedata.Skill, now time.Time) {
	p.combo.bas, p.combo.basla, p.combo.yol, p.combo.skill, p.combo.yapti = now, false, 0, nil, false
	if w.data.Genel.Dovus.Combo.Acik && !p.Moving {
		p.combo.skill = sk
	}
}

// comboMana: ana skill'in bu basıştaki mana katı (combo.mana). Combo'da ana skill daha sık basıldığı için combo'dan
// sonraki basış daha az mana harcar. Yoksa mana erken bitiyor, büyük skill'lere kalmıyor, combo yapan Okçu üstünlük
// kazanamıyordu (24.12.2026 ölçümü, combo yapan - yapmayan 1'e 1: tam mana 59/128, kat 0,7 iken 32/64, 0,5 iken 49/64).
func (w *World) comboMana(p *Player, sk *gamedata.Skill) float64 {
	if !p.combo.yapti || !sk.Ana {
		return 1
	}
	return w.data.Genel.Dovus.Combo.Mana
}

// comboDurus: Okçu combo adımından sonra durdu, ok için yay.durma_suresi beklemez. Yalnız kesilen kilidin süresince.
func (w *World) comboDurus(p *Player, now time.Time) bool {
	return p.combo.yapti && !p.Moving && now.Sub(p.combo.bas).Seconds() < w.data.Genel.Dovus.OrtakBekleme
}

// comboKisalt: sürekli basılan ana skill'i olmayan (Hançer Çevik) combo'dan kilit kısalmasıyla kazanç görmez, skill'leri
// zaten beklemededir. Onun bekleyen hasar skill'leri combo.kisalma saniye erken hazır olur.
func (w *World) comboKisalt(p *Player, now time.Time) {
	k := time.Duration(w.data.Genel.Dovus.Combo.Kisalma * float64(time.Second))
	if k <= 0 || p.duel != nil || w.anaSkill(p) != nil {
		return
	}
	for _, sk := range w.data.SkillsByClass[p.Class] {
		until := p.cooldowns[sk.Kod]
		if sk.Tur != gamedata.SkillDamage || !until.After(now) || !sk.WeaponOK(w.activeWeapon(p)) {
			continue
		}
		until = until.Add(-k)
		p.cooldowns[sk.Kod] = until
		if p.conn != nil {
			p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_SkillUsed{SkillUsed: &pb.SkillUsed{
				SkillId: sk.Kod, CooldownMs: int32(max(0, until.Sub(now)).Milliseconds())}}})
		}
	}
}

// comboAdim: her hareket paketinden sonra.
func (w *World) comboAdim(p *Player, dist float32, moving bool, now time.Time) {
	c := &p.combo
	if c.skill == nil {
		return
	}
	if !now.Before(p.gcdUntil) { // kilit zaten bitti
		c.skill = nil
		return
	}
	if !c.basla {
		if dist <= 0.05 && !moving {
			return // yalnız dönüş
		}
		if now.Sub(c.bas).Seconds() < w.data.Genel.Dovus.Combo.EnErken {
			c.skill = nil // vuruş çıkmadan yürüdü: combo kaçtı
			return
		}
		c.basla = true
	}
	c.yol += dist
	yeter := float64(c.yol) >= w.data.Genel.Dovus.Combo.Adim
	if moving && (!yeter || p.duel == nil && w.activeWeapon(p).IsBow()) {
		return // adım sürüyor; Okçu durunca
	}
	sk := c.skill
	c.skill = nil
	if !yeter {
		return
	}
	end := c.bas.Add(time.Duration(w.data.Genel.Dovus.Combo.Sure * float64(time.Second)))
	if end.Before(now) {
		end = now
	}
	if !end.Before(p.gcdUntil) {
		return // kazanç yok
	}
	c.yapti = true
	c.toplam++
	p.gcdUntil = end
	w.comboKisalt(p, now) // istemci: skill beklemesi haberi kilidi yeniden başlatır, bu yüzden combo haberinden önce gider
	if p.conn != nil {
		p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_SkillUsed{SkillUsed: &pb.SkillUsed{
			SkillId: sk.Kod, CooldownMs: int32((end.Sub(now) + time.Millisecond - 1) / time.Millisecond), Combo: true}}})
	}
}
