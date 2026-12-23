package game

import (
	"testing"

	"mmo/internal/pb"
)

// Karakter seçme ekranı: kayıttaki takılı eşyalar yuva sırasıyla, artısıyla gelir; bozuk ya da boş kayıt sorun değil.
func TestEquippedFromDB(t *testing.T) {
	inv := NewInventory(5)
	inv.Equip[pb.EquipSlot_EQUIP_ARMOR], inv.EquipPlus[pb.EquipSlot_EQUIP_ARMOR], inv.EquipWear[pb.EquipSlot_EQUIP_ARMOR] = "kumas_zirh", 3, 1200
	inv.Equip[pb.EquipSlot_EQUIP_WEAPON] = "egitim_kilici"
	_, eq := inv.MarshalDB()
	got := EquippedFromDB(eq)
	if len(got) != 2 {
		t.Fatalf("2 eşya olmalı: %v", got)
	}
	for _, e := range got {
		switch e.Slot {
		case pb.EquipSlot_EQUIP_ARMOR:
			if e.ItemId != "kumas_zirh" || e.Plus != 3 {
				t.Errorf("zırh yanlış: %v", e)
			}
		case pb.EquipSlot_EQUIP_WEAPON:
			if e.ItemId != "egitim_kilici" || e.Plus != 0 {
				t.Errorf("silah yanlış: %v", e)
			}
		default:
			t.Errorf("beklenmeyen yuva: %v", e)
		}
	}
	if EquippedFromDB(nil) != nil || EquippedFromDB([]byte("[]")) != nil {
		t.Error("boş ya da bozuk kayıtta eşya olmamalı")
	}
}
