package game

import (
	"math"
	"math/rand/v2"
	"testing"

	"mmo/internal/pb"
)

// Kurgu 3.4 örneği: saldırı 100 iken Ateş Topu (1,8×) takısız hedefe 216, her elementte 60 direnci olan
// hedefe 135; Yıldırım Çarpması (1,6×) 192 ve 120 vurur. Zırh büyüyü etkilemez.
func TestSpellDamageExample(t *testing.T) {
	d := loadTestData()
	d.Genel.Dovus.RastgeleSapma = 0
	d.Genel.Dovus.IsabetEnAz, d.Genel.Dovus.IsabetEnFazla = 1, 1
	rng := rand.New(rand.NewPCG(1, 1))
	att := fighter{Level: 30, Attack: 100}
	bare := fighter{Level: 30, Armor: 500}
	mithril := fighter{Level: 30, Armor: 500, Res: resists{Fire: 60, Ice: 60, Lightning: 60}}
	for _, c := range []struct {
		mult float64
		elem string
		def  fighter
		want int32
	}{
		{1.8, "alev", bare, 216}, {1.8, "alev", mithril, 135},
		{1.6, "yildirim", bare, 192}, {1.6, "yildirim", mithril, 120},
		{1.6, "buz", fighter{Level: 30, Res: resists{Fire: 60, Lightning: 60}}, 192}, // başka elementin direnci işlemez
	} {
		if got, kind := rollHit(d, rng, att, c.def, c.mult, 0, c.elem); got != c.want || kind != pb.CombatKind_HIT {
			t.Errorf("%s %.1f×: %d (%v), belge %d", c.elem, c.mult, got, kind, c.want)
		}
	}
	// Fiziksel vuruşa direnç değil zırh etki eder; kemerin Kılıç/Hançer Savunması yalnız o sınıfın vuruşunu azaltır.
	armored := fighter{Level: 30, Armor: 40, Res: resists{Sword: 10, Dagger: 20}}
	phys := func(class pb.CharacterClass) int32 {
		a := att
		a.Class = class
		n, _ := rollHit(d, rng, a, armored, 1.8, 0, "")
		return n
	}
	// (100 × 1,8 − 40 × 0,5) = 160
	if got := phys(pb.CharacterClass_CLASS_NONE); got != 160 {
		t.Errorf("canavar vuruşu %d, beklenen 160", got)
	}
	if got := phys(pb.CharacterClass_CLASS_WARRIOR); got != 144 {
		t.Errorf("Savaşçı vuruşu %d, beklenen 160 × 0,9 = 144", got)
	}
	if got := phys(pb.CharacterClass_CLASS_ROGUE); got != 128 {
		t.Errorf("Çevik vuruşu %d, beklenen 160 × 0,8 = 128", got)
	}
}

// Takılı takılar oyuncunun dirençlerini verir; zırh parçaları vermez.
func TestResistFromAccessories(t *testing.T) {
	w := testWorld()
	p, _ := join(t, w, 1, "Ayse", 100, 100)
	p.Level = 60
	for slot, id := range map[pb.EquipSlot]string{
		pb.EquipSlot_EQUIP_RING1: "yakut_mithril_yuzuk", pb.EquipSlot_EQUIP_RING2: "yakut_mithril_yuzuk",
		pb.EquipSlot_EQUIP_EARRING1: "yakut_mithril_kupe", pb.EquipSlot_EQUIP_EARRING2: "yakut_mithril_kupe",
		pb.EquipSlot_EQUIP_NECKLACE: "yakut_mithril_kolye", pb.EquipSlot_EQUIP_BELT: "yakut_mithril_kemer",
	} {
		p.inv.Equip[slot] = id
	}
	w.recalc(p)
	// Takı dirençleri PvP dengesi için 0,55 katı (Claude önerisi 17.12.2026): yüzük/küpe 30 → 17, kolye 60 → 33.
	// Savaşçı'nın zırhının %10'u da üç dirence eklenir (zirh_buyu_direnci, 19.12.2026).
	z := int32(math.Round(float64(p.dv.Armor) * 0.10))
	if r := p.dv.Res; z == 0 || r.Fire != 34+z || r.Ice != 34+z || r.Lightning != 33+z || r.Sword != 9 || r.Dagger != 9 {
		t.Fatalf("tam Mithril takı: alev 34, buz 34, yıldırım 33 (+ zırhın %%10'u = %d), savunma %%9 olmalı: %+v", z, r)
	}
}
