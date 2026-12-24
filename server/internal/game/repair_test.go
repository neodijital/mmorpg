package game

import (
	"testing"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// Tamir (genel.yaml → tamir; Yavuz kararı 19.12.2026): kesimde ve canavara ölünce aşınma, kırık eşya, ücret, tamir.
func TestWearAndRepair(t *testing.T) {
	w := testWorld()
	tm := w.data.Genel.Tamir
	if !tm.Acik || tm.KesimAsinma != 17 || tm.OlumAsinma != 1000 || tm.UcretOrani != 0.5 || tm.ArtiCarpani != 0.2 {
		t.Fatalf("tamir ayarları: %+v", tm)
	}
	p := skillUser(t, w, 1, "Ayse", pb.CharacterClass_CLASS_WARRIOR, 100, 100)
	equipWeapon(w, p, "goksel_kilic")
	p.inv.EquipPlus[pb.EquipSlot_EQUIP_WEAPON] = 7
	p.inv.Equip[pb.EquipSlot_EQUIP_RING1] = "yakut_mithril_yuzuk" // takı aşınmaz
	w.recalc(p)
	full := p.dv.Attack

	// Kesim: silah 17 aşınır, takı aşınmaz.
	m := testMonster(w, "kara_ayi", 101, 100)
	w.rewardKill(p, m)
	if got := p.inv.EquipWear[pb.EquipSlot_EQUIP_WEAPON]; got != 17 {
		t.Fatalf("kesimden sonra silah aşınması 17 olmalı: %d", got)
	}
	if got := p.inv.EquipWear[pb.EquipSlot_EQUIP_RING1]; got != 0 {
		t.Fatalf("takı aşınmamalı: %d", got)
	}
	// Canavara ölüm: +1000.
	w.killPlayer(p)
	if got := p.inv.EquipWear[pb.EquipSlot_EQUIP_WEAPON]; got != 1017 {
		t.Fatalf("ölümden sonra silah aşınması 1017 olmalı: %d", got)
	}
	p.Dead = false
	p.HP = p.MaxHP

	// Ücret: 43200 × 0,5 × (1 + 0,2 × 7) × 1017 / 10000 = 5272,128 → 5273.
	it := w.data.Items["goksel_kilic"]
	if fee := tm.RepairFee(it, 7, 1017); fee != 5273 {
		t.Fatalf("tamir ücreti 5273 olmalı: %d", fee)
	}

	// Kırık silahın saldırısı sayılmaz; aşınma tavanı geçmez.
	w.wearGear(p, 2*gamedata.MaxWear)
	if got := p.inv.EquipWear[pb.EquipSlot_EQUIP_WEAPON]; got != gamedata.MaxWear {
		t.Fatalf("aşınma tavanı %d olmalı: %d", gamedata.MaxWear, got)
	}
	if p.dv.Attack >= full {
		t.Fatalf("kırık silahın saldırısı sayılmamalı: %d → %d", full, p.dv.Attack)
	}

	// Aşınma çantaya inince de kalır; kayıtta korunur.
	w.handleUnequip(p, &pb.UnequipRequest{EquipSlot: pb.EquipSlot_EQUIP_WEAPON})
	bag := -1
	for i, s := range p.inv.Slots {
		if s.ID == "goksel_kilic" {
			bag = i
		}
	}
	if bag < 0 || p.inv.Slots[bag].Wear != gamedata.MaxWear || p.inv.Slots[bag].Plus != 7 {
		t.Fatalf("çantaya inen silah aşınmasını ve artısını korumalı: %+v", p.inv.Slots)
	}
	sl, eq := p.inv.MarshalDB()
	inv2, _, _ := LoadInventory(w.data, len(p.inv.Slots), "", sl, eq)
	if inv2.Slots[bag].Wear != gamedata.MaxWear {
		t.Fatalf("kayıttan dönen çanta eşyası aşınmasını korumalı: %+v", inv2.Slots[bag])
	}
	// Aşınmış eşya bankaya konamaz.
	if msg := w.transfer(p.inv, bag, NewInventory(10), -1, 1); msg == "" {
		t.Fatal("aşınmış eşya bankaya konamamalı")
	}
	// Bankadaki eşyayı onun üstüne bırakınca da (yer değiştirme) bankaya geçmez.
	bank := NewInventory(10)
	bank.Slots[0] = Slot{ID: "tepegoz_migferi", Count: 1}
	if msg := w.transfer(bank, 0, p.inv, bag, 0); msg == "" || bank.Slots[0].Wear != 0 || p.inv.Slots[bag].ID != "goksel_kilic" {
		t.Fatal("aşınmış eşya yer değiştirerek de bankaya geçmemeli")
	}
	w.equip(p, bag, it, "")
	sl, eq = p.inv.MarshalDB()
	inv2, _, _ = LoadInventory(w.data, len(p.inv.Slots), "", sl, eq)
	if inv2.EquipWear[pb.EquipSlot_EQUIP_WEAPON] != gamedata.MaxWear || inv2.EquipPlus[pb.EquipSlot_EQUIP_WEAPON] != 7 {
		t.Fatalf("kayıttan dönen giyili eşya aşınmasını ve artısını korumalı: %d / +%d",
			inv2.EquipWear[pb.EquipSlot_EQUIP_WEAPON], inv2.EquipPlus[pb.EquipSlot_EQUIP_WEAPON])
	}

	// Tamir: Gold yetmezken olmaz; yetince aşınma sıfırlanır, ücret düşer.
	cost, n := w.repairQuote(p)
	// Başlangıç zırhı da giyili ve aşınmış: toplam, kılıcın 51840'ı + zırhın ücreti.
	if want := tm.RepairFee(it, 7, gamedata.MaxWear); want != 51840 || n < 1 || cost < want {
		t.Fatalf("tam aşınmış +7 Göksel kılıç 51840 Gold olmalı: %d eşya, toplam %d Gold (kılıç %d)", n, cost, want)
	}
	// Oyuncu Demirci'nin yanında değil: tamir her yerde yapılır (Yavuz kararı 19.12.2026).
	p.gold = cost - 1
	w.handleRepair(p, 0)
	if p.inv.EquipWear[pb.EquipSlot_EQUIP_WEAPON] == 0 || p.gold != cost-1 {
		t.Fatal("Gold yetmezken tamir olmamalı")
	}
	p.gold = cost + 5
	w.handleRepair(p, 0)
	if p.inv.EquipWear[pb.EquipSlot_EQUIP_WEAPON] != 0 || p.gold != 5 {
		t.Fatalf("tamirden sonra aşınma 0, Gold 5 olmalı: %d / %d", p.inv.EquipWear[pb.EquipSlot_EQUIP_WEAPON], p.gold)
	}
	if p.dv.Attack != full {
		t.Fatalf("tamirden sonra saldırı eski haline dönmeli: %d → %d", full, p.dv.Attack)
	}
}
