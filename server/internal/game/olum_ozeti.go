package game

// Ölüm özeti: ölen oyuncuya son saniyelerde kimden, hangi vuruşla ne kadar hasar aldığı gönderilir. Yalnız bilgi.

import (
	"cmp"
	"slices"
	"time"

	"mmo/internal/pb"
)

const (
	olumOzetSure  = 10 * time.Second
	olumOzetSatir = 5   // en çok bu kadar kaynak gider
	olumOzetKayit = 128 // oyuncu başına saklanan vuruş
)

type alinanHasar struct {
	at     time.Time
	source string
	level  int32
	player bool
	skill  string
	amount int32
}

// hasarYaz, oyuncunun aldığı vuruşu özet için saklar (damagePlayer'dan önce çağrılır).
func (p *Player) hasarYaz(by *Entity, skill string, amount int32, now time.Time) {
	if p.bot != nil || p.conn == nil || p.Dead || amount <= 0 {
		return
	}
	i := 0
	for i < len(p.alinan) && (now.Sub(p.alinan[i].at) > olumOzetSure || len(p.alinan)-i >= olumOzetKayit) {
		i++
	}
	p.alinan = append(p.alinan[:0], p.alinan[i:]...)
	p.alinan = append(p.alinan, alinanHasar{at: now, source: by.Name, level: by.Level, player: by.Kind == KindPlayer, skill: skill, amount: amount})
}

// olumOzeti, saklanan vuruşlardan özeti kurar ve kaydı boşaltır (vuruş yoksa nil).
func (p *Player) olumOzeti(now time.Time) *pb.DeathRecap {
	hits := p.alinan
	p.alinan = nil
	if len(hits) == 0 {
		return nil
	}
	last := hits[len(hits)-1]
	r := &pb.DeathRecap{Killer: last.source, KillerLevel: last.level, KillerPlayer: last.player}
	type key struct{ source, skill string }
	by := map[key]*pb.DeathDamage{}
	first := now
	for _, h := range hits {
		if now.Sub(h.at) > olumOzetSure {
			continue
		}
		if h.at.Before(first) {
			first = h.at
		}
		d := by[key{h.source, h.skill}]
		if d == nil {
			d = &pb.DeathDamage{Source: h.source, Skill: h.skill}
			by[key{h.source, h.skill}] = d
			r.Damage = append(r.Damage, d)
		}
		d.Amount += h.amount
		d.Hits++
		r.Total += h.amount
	}
	r.Seconds = max(1, int32(now.Sub(first).Seconds()+0.5))
	slices.SortStableFunc(r.Damage, func(a, b *pb.DeathDamage) int { return cmp.Compare(b.Amount, a.Amount) })
	r.Damage = r.Damage[:min(len(r.Damage), olumOzetSatir)]
	return r
}
