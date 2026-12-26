package game

import (
	"math"
	"testing"
	"time"

	"mmo/internal/pb"
)

// zindanSilahli: bu seviyede, elinde bu silah ve üstünde bu takılar olan oyuncu; zindanın ilk odası açık.
func zindanSilahli(t *testing.T, class pb.CharacterClass, lvl int32, silah string, taki ...string) (*World, *Player, *zindanRun, time.Time) {
	t.Helper()
	w := testWorld()
	p := zindanPlayer(t, w, 1, "Ozel", lvl)
	p.Class = class
	giy := func(slot pb.EquipSlot, kod string) {
		if w.data.Items[kod] == nil {
			t.Fatalf("%s yok", kod)
		}
		p.inv.Equip[slot] = kod
	}
	if silah != "" {
		giy(pb.EquipSlot_EQUIP_WEAPON, silah)
	}
	for _, k := range taki {
		giy(w.data.Items[k].Slot, k)
	}
	p.gm = true // stat şartına takılmasın
	w.recalc(p)
	p.HP, p.MP = p.MaxHP, p.dv.MaxMP
	w.handleDungeonEnter(p)
	z := w.zindanOf(p)
	if z == nil {
		t.Fatal("zindana girmeli")
	}
	now := zindanSn(w, time.Now(), w.data.Zindan.HazirlikSn+1)
	if len(z.mobs) == 0 {
		t.Fatal("ilk oda açılmalı")
	}
	return w, p, z, now
}

func TestOzelBonusHasar(t *testing.T) {
	w, p, z, _ := zindanSilahli(t, pb.CharacterClass_CLASS_ROGUE, 20, "mezar_krali_hanceri", "mezar_krali_kolyesi")
	m := z.mobs[0]
	for _, c := range []struct {
		pay  float64
		want int32
	}{{1, 1080}, {0.5, 1080}, {0.3, 1130}} {
		m.HP = int32(float64(m.MaxHP) * c.pay)
		if got := p.ozelHasar(foe{m: m}, 1000); got != c.want {
			t.Errorf("can payı %.1f: hasar %d, beklenen %d", c.pay, got, c.want)
		}
	}
	m.event = nil // zindan dışındaki yaratık: Mezar Avcısı işlemez, Kral Koruması işler
	m.HP = m.MaxHP
	if a, b := p.ozelHasar(foe{m: m}, 1000), p.ozelKoruma(1000); a != 1000 || b != 900 {
		t.Errorf("zindan dışında hasar %d (beklenen 1000), gelen %d (beklenen 900)", a, b)
	}
	if got := p.ozelHasar(foe{p: p}, 1000); got != 900 {
		t.Errorf("oyuncunun vuruşunu yalnız kolye azaltmalı: %d, beklenen 900", got)
	}
	p.inv.Equip[pb.EquipSlot_EQUIP_WEAPON] = "mezar_krali_yayi"
	w.recalc(p)
	m.HP = m.MaxHP
	if got := p.ozelHasar(foe{m: m}, 1000); got != 1050 {
		t.Errorf("İlk Ok: %d, beklenen 1050", got)
	}
	// Oyuncuya karşı da aynı (Yavuz, 26.12.2026): +%5, sonra kolyenin %10 koruması. Mezar Avcısı oyuncuya işlemez.
	p.HP = p.MaxHP
	if got := p.ozelHasar(foe{p: p}, 1000); got != 945 {
		t.Errorf("PvP'de İlk Ok: %d, beklenen 945", got)
	}
	p.HP = p.MaxHP / 2
	if got := p.ozelHasar(foe{p: p}, 1000); got != 900 {
		t.Errorf("canı yarıya inmiş oyuncuya İlk Ok işlememeli: %d, beklenen 900", got)
	}
	p.inv.Equip[pb.EquipSlot_EQUIP_WEAPON] = "mezar_krali_hanceri"
	w.recalc(p)
	p.HP = p.MaxHP / 4
	if got := p.ozelHasar(foe{p: p}, 1000); got != 945 {
		t.Errorf("PvP'de Son Darbe: %d, beklenen 945", got)
	}
}

func TestOzelBonusDolum(t *testing.T) {
	w, p, z, now := zindanSilahli(t, pb.CharacterClass_CLASS_WARRIOR, 20, "mezar_krali_kilici")
	m := z.mobs[0]
	p.HP = 1
	w.strike(p, foe{m: m}, "", 200, now)
	if p.HP != 4 {
		t.Errorf("Can Çalma: can %d, beklenen 1+3", p.HP)
	}
	w, p, z, now = zindanSilahli(t, pb.CharacterClass_CLASS_MAGE, 20, "mezar_krali_asasi", "mezar_krali_yuzugu")
	m = z.mobs[0]
	p.HP, p.MP = 1, 0
	w.strike(p, foe{m: m}, "", m.HP/2, now)
	if p.HP != 1 || p.MP != 0 {
		t.Errorf("ölmeyen yaratık doldurmamalı: can %d mana %d", p.HP, p.MP)
	}
	w.strike(p, foe{m: m}, "", m.HP, now)
	can, mana := int32(math.Round(float64(p.MaxHP)*0.01)), int32(math.Round(float64(p.dv.MaxMP)*0.02))
	if p.HP != 1+can || p.MP != mana {
		t.Errorf("öldürünce can %d (beklenen %d), mana %d (beklenen %d)", p.HP, 1+can, p.MP, mana)
	}
	w, p, _, _ = zindanSilahli(t, pb.CharacterClass_CLASS_PRIEST, 20, "mezar_krali_topuzu")
	if k := ozelSifa(p); math.Abs(k-1.05) > 1e-9 {
		t.Errorf("Şifa Bereketi %.3f, beklenen 1.05", k)
	}
	// Düello Sezonu maçında herkesin değeri eşit: eşya bonusu sayılmaz.
	p.duel = &duelLive{phase: "dovus"}
	w.recalc(p)
	if k := ozelSifa(p); k != 1 {
		t.Errorf("düello maçında Şifa Bereketi %.3f, beklenen 1", k)
	}
	p.duel = nil
}

// Zindan silahı aynı seviyedeki nadir ve unique silahların en güçlüsü olmamalı (Yavuz, 25.12.2026).
func TestZindanSilahiEnGucluDegil(t *testing.T) {
	w := testWorld()
	for _, it := range w.data.ItemOrder {
		if it.Kaynak != "zindan" || !it.IsWeapon() {
			continue
		}
		daha := false
		for _, o := range w.data.ItemOrder {
			if o.IsWeapon() && o.Kaynak != "zindan" && o.Classes[0] == it.Classes[0] && o.IsBow() == it.IsBow() &&
				o.Seviye <= it.Seviye+5 && o.Saldiri > it.Saldiri {
				daha = true
			}
		}
		if !daha {
			t.Errorf("%s (%d saldırı) bu seviyenin en güçlü silahı olmuş", it.Ad, it.Saldiri)
		}
	}
}

func TestZindanGanimet(t *testing.T) {
	w := testWorld()
	g := &w.data.Zindan.Ganimet
	silahSans, takiSans, kolyeSans := g.SilahSans, g.TakiSans, g.KolyeSans
	defer func() { g.SilahSans, g.TakiSans, g.KolyeSans = silahSans, takiSans, kolyeSans }()
	p := zindanPlayer(t, w, 1, "Ganimet", 10)
	p.gm = true
	g.SilahSans, g.TakiSans, g.KolyeSans = 100, 100, 100
	for _, c := range []struct {
		class pb.CharacterClass
		lvl   int32
		elde  string
		want  string
	}{
		{pb.CharacterClass_CLASS_WARRIOR, 10, "", "mezar_krali_kilici"},
		{pb.CharacterClass_CLASS_WARRIOR, 29, "", "mezar_krali_kilici"},
		{pb.CharacterClass_CLASS_MAGE, 30, "", "mezar_krali_asasi"},
		{pb.CharacterClass_CLASS_PRIEST, 60, "", "mezar_krali_topuzu"},
		{pb.CharacterClass_CLASS_ROGUE, 50, "egitim_hanceri", "mezar_krali_hanceri"},
		{pb.CharacterClass_CLASS_ROGUE, 50, "egitim_yayi", "mezar_krali_yayi"},
	} {
		p.Class, p.Level = c.class, c.lvl
		p.inv.Equip[pb.EquipSlot_EQUIP_WEAPON] = c.elde
		got := w.zindanGanimet(p)
		if len(got) != 3 || got[0].Kod != c.want || got[1].Slot != pb.EquipSlot_EQUIP_RING1 || got[2].Ozel.Koruma == 0 {
			t.Errorf("sınıf %v sv %d: %v, beklenen %s, yüzük ve kolye", c.class, c.lvl, got, c.want)
		}
	}
	g.SilahSans, g.TakiSans, g.KolyeSans = silahSans, takiSans, kolyeSans
	var silah, taki, kolye int
	const n = 20000
	for range n {
		for _, it := range w.zindanGanimet(p) {
			if it.IsWeapon() {
				silah++
			} else if it.Ozel.Koruma > 0 {
				kolye++
			} else {
				taki++
			}
		}
	}
	if k := float64(kolye) * 100 / n; math.Abs(k-kolyeSans) > 0.4 {
		t.Errorf("kolye %%%.2f, beklenen %.1f", k, kolyeSans)
	}
	if s, k := float64(silah)*100/n, float64(taki)*100/n; math.Abs(s-silahSans) > 1.5 || math.Abs(k-takiSans) > 1.5 {
		t.Errorf("silah %%%.1f (beklenen %.0f), takı %%%.1f (beklenen %.0f)", s, silahSans, k, takiSans)
	}
}
