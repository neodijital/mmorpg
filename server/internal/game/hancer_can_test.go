package game

import (
	"testing"

	"mmo/internal/pb"
)

// Hançer takılı Çevik'in canı seviye başına 31, yay takılıyken ve silahsızken 19 artar (Yavuz kararı 23.12.2026).
func TestDaggerRogueHP(t *testing.T) {
	d := loadTestData()
	rogue := pb.CharacterClass_CLASS_ROGUE
	alloc := d.BaseStats(rogue, 60)
	alloc.Guc, alloc.Zeka, alloc.Day = 0, 0, 0
	alloc.Cev = 200
	hp := func(kod string) int32 {
		inv := &Inventory{}
		inv.Equip[pb.EquipSlot_EQUIP_WEAPON] = kod
		return computeDerived(d, rogue, 60, alloc, inv, statMods{vitMul: 1}).MaxHP
	}
	bare, dagger, bow := hp(""), hp("egitim_hanceri"), hp("egitim_yayi")
	if bow != bare {
		t.Errorf("yaylı Çevik'in canı değişmemeli: yay %d, silahsız %d", bow, bare)
	}
	if dagger != bare+59*12 {
		t.Errorf("hançerli Çevik'in canı 59×12 fazla olmalı: %d, silahsız %d", dagger, bare)
	}
}
