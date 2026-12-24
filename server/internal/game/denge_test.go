package game

import (
	"testing"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// Denge denetimi 25.12.2026: öbür ırktan oyuncuya büyü vuran kısa süre yavaşlar; canavara vuran yavaşlamaz.
func TestCastSlow(t *testing.T) {
	w := pvpWorld()
	p := skillUser(t, w, 1, "Buyucu", pb.CharacterClass_CLASS_MAGE, 300, 300)
	op := skillUser(t, w, 2, "Hedef", pb.CharacterClass_CLASS_WARRIOR, 310, 300)
	now := time.Now()
	c := w.data.Genel.PvP
	ates := w.data.Skills["ates_topu"]
	full := w.speedMul(p, now)

	w.castSlow(p, ates, foe{m: testMonster(w, "boz_kurt", 305, 300)}, now)
	if got := w.speedMul(p, now); got != full {
		t.Fatalf("canavara büyü atan yavaşlamamalı: %v → %v", full, got)
	}
	w.castSlow(p, w.data.Skills["guclu_darbe"], foe{p: op}, now)
	if got := w.speedMul(p, now); got != full {
		t.Fatalf("fiziksel skill yavaşlatmamalı: %v → %v", full, got)
	}
	w.castSlow(p, ates, foe{p: op}, now)
	w.castSlow(p, ates, foe{p: op}, now) // arka arkaya büyü üst üste binmez, süreyi yeniler
	if got, want := w.speedMul(p, now), full*float32(1-c.BuyuYavaslama); got < want-0.01 || got > want+0.01 {
		t.Fatalf("oyuncuya büyü atanın hızı %v, beklenen %v", got, want)
	}
	if got := w.speedMul(p, now.Add(time.Duration(c.BuyuYavaslamaSn*float64(time.Second))+time.Millisecond)); got != full {
		t.Fatalf("süre bitince hız geri gelmeli: %v", got)
	}
}

// Boss öfkesi: bosslar.yaml → ofke. Dövüş uzadıkça saldırı artar, boss evine dönünce sıfırlanır.
func TestBossOfke(t *testing.T) {
	w := testWorld()
	p := skillUser(t, w, 1, "Avci", pb.CharacterClass_CLASS_WARRIOR, 600, 600)
	m := testMonster(w, "tepegoz", 601, 600)
	now := time.Now()
	o := w.data.BossOfke
	limit := time.Duration(o.BaslangicDk * float64(time.Minute))
	w.damageMonster(m, p, 10, now)
	if k := w.bossOfke(m, now.Add(limit-time.Second)); k != 1 {
		t.Fatalf("öfke süresi dolmadan çarpan 1 olmalı: %v", k)
	}
	if k := w.bossOfke(m, now.Add(limit)); k != 1+o.DakikaBasina {
		t.Fatalf("öfkenin başında çarpan %v olmalı: %v", 1+o.DakikaBasina, k)
	}
	if k := w.bossOfke(m, now.Add(limit+time.Minute)); k != 1+2*o.DakikaBasina {
		t.Fatalf("bir dakika sonra çarpan %v olmalı: %v", 1+2*o.DakikaBasina, k)
	}
	m.state = mReturn
	w.updateMonster(m, now, 0.1)
	if !m.fightAt.IsZero() {
		t.Fatal("boss evine dönerken öfke süresi sıfırlanmalı")
	}
	n := testMonster(w, "boz_kurt", 601, 601)
	w.damageMonster(n, p, 1, now)
	if k := w.bossOfke(n, now.Add(time.Hour)); k != 1 {
		t.Fatalf("normal canavar öfkelenmez: %v", k)
	}
}

// Kutu ve giriş ödülü Gold'u seviyeyle büyür.
func TestSeviyeGold(t *testing.T) {
	w := testWorld()
	for _, d := range w.data.LoginDays {
		if lo, hi := d.GoldFor(10), d.GoldFor(60); lo < d.Gold || hi <= lo {
			t.Errorf("%d. gün: 10. seviye %d, 60. seviye %d Gold", d.Gun, lo, hi)
		}
	}
	p := skillUser(t, w, 1, "Zengin", pb.CharacterClass_CLASS_WARRIOR, w.data.Genel.Sehir.Hazinedar.X, w.data.Genel.Sehir.Hazinedar.Z)
	for _, lvl := range []int32{10, 60} {
		p.Level = lvl
		box := w.data.Boxes["altin_kutu"]
		slot := -1
		p.inv.Add(w.data, "altin_kutu", 1)
		for i := range p.inv.Slots {
			if p.inv.Slots[i].ID == "altin_kutu" {
				slot = i
			}
		}
		before := p.gold
		w.openBox(p, slot, w.data.Items["altin_kutu"])
		one := gamedata.CanavarGold(lvl)
		lo, hi := box.Gold[0]+int64(box.SeviyeGold[0]*one), box.Gold[1]+int64(box.SeviyeGold[1]*one)+1
		if got := p.gold - before; got < lo || got > hi {
			t.Errorf("%d. seviyede Altın Kutu %d Gold verdi, beklenen %d-%d", lvl, got, lo, hi)
		}
	}
}

// Haftalık PvP ödülü: tam_odul_puani'nın altında kalan oranla alır, unvan yine verilir.
func TestPvPWeeklyPartialPrize(t *testing.T) {
	w := pvpWorld()
	p := pvpPlayer(t, w, 1, "Ali", 1, 40, 100, 100)
	c := w.data.Genel.PvP
	before := p.gold
	w.awardPvPWeek("2026-12-07", []*pvpRankEntry{{charID: p.char.ID, name: "Ali", points: 10}}, time.Now())
	if got, want := p.gold-before, c.HaftalikOdul[0]*10/c.TamOdulPuani; got != want || p.Title == "" {
		t.Fatalf("10 puanla birinci %d Gold ve unvan almalı: %d %q", want, got, p.Title)
	}
}

// Hançer Çevik'in ana skill'i yok: combo'su bekleyen hasar skill'lerini kısaltır; ana skill'i olanınkini kısaltmaz.
func TestComboKisaltma(t *testing.T) {
	w := testWorld()
	now := time.Now()
	k := time.Duration(w.data.Genel.Dovus.Combo.Kisalma * float64(time.Second))
	for _, c := range []struct {
		silah string
		want  time.Duration
	}{{"goksel_hancer", 5*time.Second - k}, {"goksel_yay", 5 * time.Second}} {
		p := skillUser(t, w, 1, "Cevik"+c.silah, pb.CharacterClass_CLASS_ROGUE, 300, 300)
		equipWeapon(w, p, c.silah)
		for _, sk := range w.data.SkillsByClass[p.Class] {
			p.cooldowns[sk.Kod] = now.Add(5 * time.Second)
		}
		w.comboKisalt(p, now)
		kod := "golge_vurusu"
		if c.silah == "goksel_yay" {
			kod = "nisanci_atisi"
		}
		if got := p.cooldowns[kod].Sub(now); got != c.want {
			t.Errorf("%s: %s beklemesi %v, beklenen %v", c.silah, kod, got, c.want)
		}
		if got := p.cooldowns["golgeye_karis"].Sub(now); got != 5*time.Second {
			t.Errorf("hasarsız skill kısalmamalı: %v", got)
		}
	}
}

// Büyücü'nün oyunculara büyüsü düşük seviyede zayıflar; en üst seviyede, canavara ve Sağlıkçı'da değişmez.
func TestPvPSpellScale(t *testing.T) {
	w := pvpWorld()
	p := skillUser(t, w, 1, "Buyucu", pb.CharacterClass_CLASS_MAGE, 300, 300)
	op := skillUser(t, w, 2, "Hedef", pb.CharacterClass_CLASS_WARRIOR, 310, 300)
	ates := w.data.Skills["ates_topu"]
	p.Level = w.data.MaxLevel
	if got := w.pvpSpellScale(p, ates, foe{p: op}, 1000); got != 1000 {
		t.Errorf("en üst seviyede azalmamalı: %d", got)
	}
	p.Level = w.data.MaxLevel - 20
	if got, want := w.pvpSpellScale(p, ates, foe{p: op}, 1000), int32(1000-20000*w.data.Genel.PvP.BuyuSeviyeAzalma); got != want || got >= 1000 {
		t.Errorf("20 seviye altta %d, beklenen %d", got, want)
	}
	if got := w.pvpSpellScale(p, ates, foe{m: testMonster(w, "boz_kurt", 305, 300)}, 1000); got != 1000 {
		t.Errorf("canavara azalmamalı: %d", got)
	}
	p.Class = pb.CharacterClass_CLASS_PRIEST
	if got := w.pvpSpellScale(p, w.data.Skills["kutsal_isik"], foe{p: op}, 1000); got != 1000 {
		t.Errorf("Sağlıkçı'nın büyüsü azalmamalı: %d", got)
	}
	p.Class = pb.CharacterClass_CLASS_ROGUE
	ok := w.data.Skills["tekli_ok"]
	if got, want := w.pvpSpellScale(p, ok, foe{p: op}, 1000), int32(1000+20000*w.data.Genel.PvP.YaySeviyeArtis); got != want || got <= 1000 {
		t.Errorf("yay skill'i 20 seviye altta %d, beklenen %d", got, want)
	}
	p.Level = w.data.MaxLevel
	if got := w.pvpSpellScale(p, ok, foe{p: op}, 1000); got != 1000 {
		t.Errorf("yay skill'i en üst seviyede artmamalı: %d", got)
	}
}
