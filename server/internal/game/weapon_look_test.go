package game

import (
	"testing"

	"mmo/internal/pb"
)

// Silah değişince yakındakiler o oyuncuyu yeni silah koduyla yeniden alır (elindeki model değişsin diye).
func TestWeaponLookBroadcast(t *testing.T) {
	w := testWorld()
	a, _ := join(t, w, 1, "Ayse", 100, 100)
	_, cb := join(t, w, 2, "Bora", 110, 100)
	w.doTick()
	u := cb.nextUpdate(t)
	if len(u.Spawns) != 1 || u.Spawns[0].Weapon != a.inv.Equip[pb.EquipSlot_EQUIP_WEAPON] {
		t.Fatalf("ilk görüşte silah gelmeli: %v", u.Spawns)
	}
	a.Level = 20
	a.alloc.Guc = 80 // Ruby Drake 80 Güç ister
	a.inv.Add(w.data, "yakut_ejder_kilici", 1)
	slot := slotOf(a, "yakut_ejder_kilici")
	w.handleUseItem(a, &pb.UseItemRequest{Slot: slot})
	if a.inv.Equip[pb.EquipSlot_EQUIP_WEAPON] != "yakut_ejder_kilici" {
		t.Fatalf("silah takılmadı: %v", a.inv.Equip)
	}
	w.doTick()
	u = cb.nextUpdate(t)
	if len(u.Spawns) != 1 || u.Spawns[0].EntityId != a.ID || u.Spawns[0].Weapon != "yakut_ejder_kilici" {
		t.Fatalf("yeni silah yakındakilere gitmeli: %v", u.Spawns)
	}
	// Değişiklik yoksa tekrar gönderilmez.
	w.doTick()
	for len(cb.in) > 0 {
		if env := <-cb.in; env.GetWorldUpdate() != nil && len(env.GetWorldUpdate().Spawns) > 0 {
			t.Fatal("silah değişmeden yeniden gönderilmemeli")
		}
	}
}
