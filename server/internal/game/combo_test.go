package game

import (
	"sync"
	"testing"
	"time"

	"mmo/internal/pb"
)

// Seri basma ve combo (Yavuz isteği 24.12.2026; genel.yaml → dovus.combo, combo.go).

// botCombo: bot, kilit sürerken vuruşu çıkan skill'den sonra yana kısa bir adım atıp durur (sim ve ölçümlerde).
func botCombo(w *World, p *Player) {
	c := &p.combo
	if p.Dead || c.skill == nil || time.Since(c.bas).Seconds() < w.data.Genel.Dovus.Combo.EnErken+0.05 {
		return
	}
	if !c.basla {
		d := float32(0.35)
		if c.toplam%2 == 1 {
			d = -d
		}
		w.handleMove(p, &pb.MoveRequest{Position: &pb.Vec2{X: p.X + d, Z: p.Z}, Yaw: p.Yaw, Moving: true})
		return
	}
	w.handleMove(p, &pb.MoveRequest{Position: &pb.Vec2{X: p.X, Z: p.Z}, Yaw: p.Yaw})
}

type seriTarz struct {
	ad, silah, skill string
	sinif            pb.CharacterClass
}

var seriTarzlar = []seriTarz{
	{"Savaşçı", "", "guclu_darbe", pb.CharacterClass_CLASS_WARRIOR},
	{"Okçu", "egitim_yayi", "tekli_ok", pb.CharacterClass_CLASS_ROGUE},
	{"Büyücü", "", "ates_topu", pb.CharacterClass_CLASS_MAGE},
	{"Sağlıkçı", "", "kutsal_isik", pb.CharacterClass_CLASS_PRIEST},
}

// seriBas: secs saniye boyunca 20 ms'de bir skill'e basar; sunucunun kabul ettiği basışların aralıklarını döndürür.
func seriBas(t *testing.T, s seriTarz, secs float64, combo bool) []float64 {
	w := detPvPWorld()
	p := fighterOf(t, w, 1, "Seri", 1, s.sinif, 100, 100)
	if s.silah != "" {
		equipWeapon(w, p, s.silah)
	}
	m := testMonster(w, "kara_ayi", 101.5, 100)
	m.HP, m.MaxHP = 1<<30, 1<<30
	var gaps []float64
	var last time.Time
	for start := time.Now(); time.Since(start).Seconds() < secs; time.Sleep(20 * time.Millisecond) {
		p.MP = p.dv.MaxMP
		w.handleUseSkill(p, &pb.UseSkillRequest{SkillId: s.skill, TargetId: m.ID})
		if at := p.combo.bas; !at.Equal(last) {
			if !last.IsZero() {
				gaps = append(gaps, at.Sub(last).Seconds())
			}
			last = at
		}
		if combo {
			botCombo(w, p)
		}
	}
	return gaps
}

// Tuşa ne kadar seri basılırsa basılsın iki skill arası animasyon kilidinden (1 sn) kısa olmaz; combo adımıyla
// 0,7 sn'ye iner (Okçu durduktan sonra 0,3 sn beklediği için biraz daha uzun), daha aşağı inmez.
func TestSeriBasmaVeCombo(t *testing.T) {
	d := loadTestData().Genel.Dovus
	var wg sync.WaitGroup
	for _, s := range seriTarzlar {
		for _, combo := range []bool{false, true} {
			wg.Add(1)
			go func() {
				defer wg.Done()
				lo, hi := d.OrtakBekleme, d.OrtakBekleme+0.15
				if combo {
					lo, hi = d.Combo.Sure, d.Combo.Sure+0.2
				}
				gaps := seriBas(t, s, 4.5, combo)
				t.Logf("%s combo=%v: %.2f", s.ad, combo, gaps)
				if len(gaps) < 3 {
					t.Errorf("%s combo=%v: yalnız %d aralık", s.ad, combo, len(gaps))
				}
				for _, g := range gaps {
					if g < lo-0.001 || g > hi {
						t.Errorf("%s combo=%v: aralık %.3f sn, %.2f-%.2f olmalı", s.ad, combo, g, lo, hi)
					}
				}
			}()
		}
	}
	wg.Wait()
}

// Combo şartları: erken adım, kısa adım, durmadan koşma ve koşarken basılan skill kilidi kısaltmaz; doğru adım kısaltır.
func TestComboSartlari(t *testing.T) {
	type adim struct {
		at, dx float64 // skill'den kaç sn sonra, kaç m
		moving bool
	}
	for _, c := range []struct {
		ad       string
		kosarken bool
		adimlar  []adim
		want     bool
	}{
		{"doğru adım", false, []adim{{0.4, 0.2, true}, {0.5, 0.2, false}}, true},
		{"erken adım", false, []adim{{0.1, 0.2, true}, {0.5, 0.4, false}}, false},
		{"kısa adım", false, []adim{{0.4, 0.1, true}, {0.5, 0.1, false}}, false},
		{"durmadı", false, []adim{{0.4, 0.3, true}, {0.5, 0.3, true}}, false},
		{"koşarken basıldı", true, []adim{{0.4, 0.3, true}, {0.5, 0.3, false}}, false},
		{"yalnız döndü", false, []adim{{0.4, 0, false}}, false},
	} {
		w := detPvPWorld()
		p := fighterOf(t, w, 1, "Combo", 1, pb.CharacterClass_CLASS_WARRIOR, 100, 100)
		sk := w.data.Skills["guclu_darbe"]
		bas := time.Now()
		p.Moving = c.kosarken
		w.spendSkill(p, sk, bas, 0)
		for _, a := range c.adimlar {
			w.comboAdim(p, float32(a.dx), a.moving, bas.Add(time.Duration(a.at*float64(time.Second))))
		}
		got := p.gcdUntil.Sub(bas).Seconds()
		want := w.data.Genel.Dovus.OrtakBekleme
		if c.want {
			want = w.data.Genel.Dovus.Combo.Sure
		}
		if got < want-0.001 || got > want+0.001 || p.cooldowns[sk.Kod].Sub(bas) != p.gcdUntil.Sub(bas) {
			t.Errorf("%s: kilit %.3f sn, %.2f olmalı", c.ad, got, want)
		}
		// Combo'dan sonraki ana skill combo.mana katı kadar harcar; ondan sonraki yine tam.
		oran := w.data.Genel.Dovus.Combo.Mana
		if !c.want {
			oran = 1
		}
		tam := float64(p.dv.MaxMP) * sk.MPYuzde / 100
		for i, k := range []float64{oran, 1} {
			mp := p.MP
			w.spendSkill(p, sk, bas.Add(time.Duration(i+2)*time.Second), 0)
			if h := float64(mp - p.MP); h < tam*k-1 || h > tam*k+1 {
				t.Errorf("%s: %d. sonraki basış %.0f mana harcadı, %.1f olmalı", c.ad, i+1, h, tam*k)
			}
		}
	}
}
