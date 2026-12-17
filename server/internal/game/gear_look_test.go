package game

import (
	"testing"

	"mmo/internal/pb"
)

// Silah dışındaki takılı eşyalar görünüş listesine girer; değişmeyen liste "aynı" sayılır.
func TestGearLook(t *testing.T) {
	inv := &Inventory{}
	if g := gearLook(inv); g != nil {
		t.Fatalf("boş ekipman: %v", g)
	}
	inv.Equip[pb.EquipSlot_EQUIP_WEAPON] = "kilic"
	inv.Equip[pb.EquipSlot_EQUIP_HELMET] = "kask"
	inv.EquipPlus[pb.EquipSlot_EQUIP_HELMET] = 3
	inv.Equip[pb.EquipSlot_EQUIP_RING2] = "yuzuk"
	g := gearLook(inv)
	if len(g) != 2 || g[0].Slot != pb.EquipSlot_EQUIP_HELMET || g[0].Plus != 3 || g[1].ItemId != "yuzuk" {
		t.Fatalf("beklenmeyen liste: %v", g)
	}
	if !sameGear(g, gearLook(inv)) {
		t.Fatal("aynı ekipman farklı sayıldı")
	}
	inv.EquipPlus[pb.EquipSlot_EQUIP_HELMET] = 4
	if sameGear(g, gearLook(inv)) {
		t.Fatal("artı değişince fark görülmedi")
	}
}
