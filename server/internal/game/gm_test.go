package game

import (
	"slices"
	"testing"

	"mmo/internal/pb"
)

func TestGMCharacter(t *testing.T) {
	w := testWorld()
	p, _ := join(t, w, 1, "yavuz", 100, 100) // genel.yaml → gm.karakterler: [Yavuz]
	if !p.gm || p.Level != w.data.MaxLevel {
		t.Fatalf("GM en üst seviyede girmeli: gm=%v seviye=%d", p.gm, p.Level)
	}
	for _, m := range w.data.Binek.Order {
		if w.ownsMount(p, m.Kod) {
			t.Fatalf("GM'in de kalıcı bineği olmamalı: %s", m.Kod)
		}
	}
	// Bütün silahlar: çanta dolana kadar, sonra /temizle ile sıradakiler.
	w.handleGMCommand(p, "/temizle")
	total := 0
	for _, it := range w.data.ItemOrder {
		if it.Tur == "silah" {
			total++
		}
	}
	seen := map[string]bool{}
	for range 10 {
		w.handleGMCommand(p, "/ver silah")
		for _, s := range p.inv.Slots {
			if s.ID != "" {
				seen[s.ID] = true
			}
		}
		w.handleGMCommand(p, "/temizle")
	}
	if len(seen) != total {
		t.Fatalf("bütün silahlar verilemedi: %d/%d", len(seen), total)
	}
	// Başka sınıfın unique silahı takılabilmeli.
	w.handleGMCommand(p, "/ver unique asa")
	slot := slices.IndexFunc(p.inv.Slots, func(s Slot) bool { return s.ID != "" })
	if slot < 0 {
		t.Fatal("unique asa bulunamadı")
	}
	id := p.inv.Slots[slot].ID
	w.handleUseItem(p, &pb.UseItemRequest{Slot: int32(slot)})
	if p.inv.Equip[pb.EquipSlot_EQUIP_WEAPON] != id {
		t.Fatalf("GM savaşçı %s takamadı", id)
	}
	// Türkçe harfsiz arama ve adet.
	w.handleGMCommand(p, "/ver kucuk can iksiri 50")
	if p.inv.Count("kucuk_can_iksiri") != 50 {
		t.Fatalf("iksir adedi: %d", p.inv.Count("kucuk_can_iksiri"))
	}
	w.handleGMCommand(p, "/gold 5000")
	if p.gold != 5000 {
		t.Fatal("gold ayarlanmadı")
	}

	// GM olmayan biri: seviye değişmez, komut sohbet sayılır, başka sınıfın silahını takamaz.
	q, _ := join(t, w, 2, "Ayse", 100, 100)
	if q.gm || q.Level != 1 || w.handleGMCommand(q, "/ver silah") {
		t.Fatal("GM olmayan GM gibi davranmamalı")
	}
	q.inv.Slots[0] = Slot{ID: id, Count: 1}
	w.handleUseItem(q, &pb.UseItemRequest{Slot: 0})
	if q.inv.Equip[pb.EquipSlot_EQUIP_WEAPON] == id {
		t.Fatal("GM olmayan sınırı aşmamalı")
	}
}

// Benzer yazılan ad GM olmamalı: "Yavüz" veritabanında ayrı bir ad, herkes alabilir.
func TestGMNameLookalike(t *testing.T) {
	w := testWorld()
	w.data.Genel.GM.Karakterler = []string{"Yavuz"}
	for name, want := range map[string]bool{"Yavuz": true, "yavuz": true, "YAVUZ": true, "Yavüz": false, "Yâvuz": false, "Yavuz1": false} {
		if got := w.isGMName(name); got != want {
			t.Errorf("isGMName(%q) = %v, beklenen %v", name, got, want)
		}
	}
}
