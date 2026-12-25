package game

import (
	"encoding/json"
	"strings"
	"testing"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
	"mmo/internal/store"
)

func errorReply(t *testing.T, tc *testClient) *pb.ErrorResponse {
	t.Helper()
	for {
		if e := tc.next(t).GetError(); e != nil {
			return e
		}
	}
}

// Silah takmak eşya seviyesine değil, karakterin kendi statına (başlangıç + seviye + dağıtılan puan) bakar;
// eşyadan gelen stat sayılmaz, GM muaf.
func TestEquipWeaponNeedsOwnStat(t *testing.T) {
	w := testWorld()
	p, tc := join(t, w, 1, "Ayse", 100, 100)
	p.Level = 30 // seviye yeterli; şart 45 Güç
	own := ownStats(w.data, p).Guc
	p.alloc.Guc = 44 - own
	p.inv.Equip[pb.EquipSlot_EQUIP_RING1] = "yakut_altin_yuzuk" // +3 Güç: sayılmamalı
	w.recalc(p)
	if p.dv.Stats.Guc < 45 {
		t.Fatalf("yüzükle toplam Güç 45'i geçmeli, %d", p.dv.Stats.Guc)
	}
	p.inv.Add(w.data, "suvari_kilici", 1)
	tc.drain()
	w.handleUseItem(p, &pb.UseItemRequest{Slot: slotOf(p, "suvari_kilici")})
	if e := errorReply(t, tc); e.Result != pb.ResultCode_ERR_STAT_TOO_LOW || !strings.Contains(e.Message, "45 Güç") {
		t.Fatalf("stat yetmeyince ERR_STAT_TOO_LOW gelmeli: %v", e)
	}
	if p.inv.Equip[pb.EquipSlot_EQUIP_WEAPON] == "suvari_kilici" {
		t.Fatal("silah takılmamalı")
	}
	p.alloc.Guc++
	w.handleUseItem(p, &pb.UseItemRequest{Slot: slotOf(p, "suvari_kilici")})
	if p.inv.Equip[pb.EquipSlot_EQUIP_WEAPON] != "suvari_kilici" {
		t.Fatal("45 Güç ile takılmalı")
	}

	// Seviye 1 ama stat tutuyorsa takılır (silahta seviye şartı yok).
	q, _ := join(t, w, 2, "Bora", 110, 100)
	q.alloc.Guc = 45
	q.inv.Add(w.data, "suvari_kilici", 1)
	w.handleUseItem(q, &pb.UseItemRequest{Slot: slotOf(q, "suvari_kilici")})
	if q.inv.Equip[pb.EquipSlot_EQUIP_WEAPON] != "suvari_kilici" {
		t.Fatal("seviye 1'de stat tutunca takılmalı")
	}

	// GM her silahı takar.
	g, _ := join(t, w, 3, "Yavuz", 120, 100)
	g.gm = true
	g.inv.Add(w.data, "goksel_kilic", 1)
	w.handleUseItem(g, &pb.UseItemRequest{Slot: slotOf(g, "goksel_kilic")})
	if g.inv.Equip[pb.EquipSlot_EQUIP_WEAPON] != "goksel_kilic" {
		t.Fatal("GM stat şartına takılmamalı")
	}
}

// Takılı silahın şartı sonradan tutmazsa (puan sıfırlama) silah elde kalır ama saldırısı sayılmaz.
// Saldırıyı silahın şart statı büyütür.
func TestUnmetWeaponAttack(t *testing.T) {
	w := testWorld()
	d := w.data
	inv := NewInventory(10)
	inv.Equip[pb.EquipSlot_EQUIP_WEAPON] = "suvari_kilici"
	k := d.Genel.Dovus.AnaOzellikCarpani
	base := d.BaseStats(pb.CharacterClass_CLASS_WARRIOR, 10)
	met := computeDerived(d, pb.CharacterClass_CLASS_WARRIOR, 10, gamedata.Stats{Guc: 45}, inv, statMods{vitMul: 1})
	unmet := computeDerived(d, pb.CharacterClass_CLASS_WARRIOR, 10, gamedata.Stats{}, inv, statMods{vitMul: 1})
	gm := computeDerived(d, pb.CharacterClass_CLASS_WARRIOR, 10, gamedata.Stats{}, inv, statMods{vitMul: 1, gm: true})
	if want := int32(25 + round(float64(base.Guc+45)*k)); met.Attack != want {
		t.Errorf("şart tutunca saldırı %d, beklenen %d", met.Attack, want)
	}
	if want := int32(round(float64(base.Guc) * k)); unmet.Attack != max(1, want) {
		t.Errorf("şart tutmayınca silah saldırısı sayılmamalı: %d, beklenen %d", unmet.Attack, want)
	}
	if gm.Attack != unmet.Attack+25 {
		t.Errorf("GM'de silah sayılmalı: %d", gm.Attack)
	}

	// Şart statı sınıfın ana statından farklıysa saldırıyı o büyütür (ör. Güç şartlı topuz).
	topuz := *d.Items["kutsal_topuz"]
	topuz.Kod, topuz.Req = "deneme_topuz", gamedata.StatReq{Stat: "guc", Value: 10}
	d.Items[topuz.Kod] = &topuz
	inv.Equip[pb.EquipSlot_EQUIP_WEAPON] = topuz.Kod
	hb := d.BaseStats(pb.CharacterClass_CLASS_PRIEST, 10)
	r := computeDerived(d, pb.CharacterClass_CLASS_PRIEST, 10, gamedata.Stats{Guc: 30}, inv, statMods{vitMul: 1})
	if want := int32(topuz.Saldiri + round(float64(hb.Guc+30)*k)); r.Attack != want {
		t.Errorf("Güç şartlı topuzda saldırı %d, beklenen %d", r.Attack, want)
	}
}

func round(f float64) int32 { return int32(f + 0.5) }

// Kayıtlı kalkan silahlar yüklenirken yerine geçen silaha döner, artı korunur.
func TestRemovedWeaponsMigrate(t *testing.T) {
	w := testWorld()
	slots, _ := json.Marshal([]savedSlot{{S: 0, ID: "celik_kilic", N: 1, P: 4}, {S: 1, ID: "kucuk_can_iksiri", N: 5}})
	equip, _ := json.Marshal(map[string]string{"silah": equipValue("sert_kilic", 7, 0)})
	inv, _, dropped := LoadInventory(w.data, 10, "", slots, equip)
	if len(dropped) != 0 {
		t.Fatalf("hiçbir eşya düşmemeli: %v", dropped)
	}
	if s := inv.Slots[0]; s.ID != "egitim_kilici" || s.Plus != 4 {
		t.Errorf("çantadaki silah: %v", s)
	}
	if inv.Slots[1].ID != "kucuk_can_iksiri" || inv.Slots[1].Count != 5 {
		t.Errorf("diğer eşya değişmemeli: %v", inv.Slots[1])
	}
	if inv.Equip[pb.EquipSlot_EQUIP_WEAPON] != "suvari_kilici" || inv.EquipPlus[pb.EquipSlot_EQUIP_WEAPON] != 7 {
		t.Errorf("eldeki silah: %s +%d", inv.Equip[pb.EquipSlot_EQUIP_WEAPON], inv.EquipPlus[pb.EquipSlot_EQUIP_WEAPON])
	}

	w.LoadMarket([]store.Listing{{ID: 3, ItemID: "obsidyen_kilic", Count: 1, Plus: 2}}, 3)
	if l := w.market[3]; l.ItemID != gamedata.MigrateItemID("obsidyen_kilic") || l.Plus != 2 {
		t.Errorf("pazar ilanı: %v", l)
	}

	p, _ := join(t, w, 1, "Ayse", 100, 100)
	w.applyDeliveries(p, []store.Delivery{{ID: 1, ItemID: "celik_hancer", Count: 1, Plus: 3, Reason: "Pazar"}})
	if i := slotOf(p, "egitim_hanceri"); i < 0 || p.inv.Slots[i].Plus != 3 {
		t.Error("teslimattaki kalkan silah dönüşmüş gelmeli")
	}
}

// Kalkan nadir zırhlar (23.12.2026) taşıyan karakterin sınıfının set parçasına döner; artı ve aşınma korunur.
func TestRemovedRareArmorMigrates(t *testing.T) {
	w := testWorld()
	slots, _ := json.Marshal([]savedSlot{{S: 0, ID: "demir_eldiven", N: 1, P: 5}, {S: 1, ID: "semender_pulu_zirh", N: 1, P: 2}})
	equip, _ := json.Marshal(map[string]string{"kask": equipValue("goblin_krali_taci", 7, 12), "zirh": equipValue("sis_cubbesi", 3, 0)})
	inv, _, dropped := LoadInventory(w.data, 10, "saglikci", slots, equip)
	if len(dropped) != 0 {
		t.Fatalf("hiçbir eşya düşmemeli: %v", dropped)
	}
	if s := inv.Slots[0]; s.ID != "gumus_pullu_eldiven" || s.Plus != 5 {
		t.Errorf("ortak eldiven Sağlıkçı parçasına dönmeli: %v", s)
	}
	if s := inv.Slots[1]; s.ID != "mithril_plaka_zirh" || s.Plus != 2 {
		t.Errorf("Savaşçı zırhı Savaşçı'nın kalmalı: %v", s)
	}
	h, z := pb.EquipSlot_EQUIP_HELMET, pb.EquipSlot_EQUIP_ARMOR
	if inv.Equip[h] != "gumus_pullu_kask" || inv.EquipPlus[h] != 7 || inv.EquipWear[h] != 12 {
		t.Errorf("takılı kask: %s +%d aşınma %d", inv.Equip[h], inv.EquipPlus[h], inv.EquipWear[h])
	}
	if inv.Equip[z] != "altin_pullu_zirh" || inv.EquipPlus[z] != 3 {
		t.Errorf("takılı zırh: %s +%d", inv.Equip[z], inv.EquipPlus[z])
	}
}

// Hiçbir eşyada seviye şartı yok (26.12.2026): zırh kendi stat şartına bakar, takının şartı yoktur. Şartı sonradan
// tutmayan zırh takılı kalır, zırhı sayılmaz.
func TestArmorNeedsStatNotLevel(t *testing.T) {
	w := testWorld()
	p, tc := join(t, w, 1, "Ayse", 100, 100) // seviye 1 Savaşçı
	tak := func(kod string) pb.EquipSlot {
		p.inv.Add(w.data, kod, 1)
		tc.drain()
		w.handleUseItem(p, &pb.UseItemRequest{Slot: slotOf(p, kod)})
		return gamedata.SlotsFor(w.data.Items[kod].Slot)[0]
	}
	if s := tak("yakut_goksel_yuzuk"); p.inv.Equip[s] != "yakut_goksel_yuzuk" {
		t.Fatal("takı şartsız takılmalı")
	}
	if s := tak("altin_plaka_zirh"); p.inv.Equip[s] == "altin_plaka_zirh" {
		t.Fatal("100 Güç olmadan takılmamalı")
	}
	if e := errorReply(t, tc); e.Result != pb.ResultCode_ERR_STAT_TOO_LOW || !strings.Contains(e.Message, "100 Güç") {
		t.Fatalf("ERR_STAT_TOO_LOW gelmeli: %v", e)
	}
	p.alloc.Guc = 100 - ownStats(w.data, p).Guc
	w.handleUseItem(p, &pb.UseItemRequest{Slot: slotOf(p, "altin_plaka_zirh")})
	if p.inv.Equip[pb.EquipSlot_EQUIP_ARMOR] != "altin_plaka_zirh" {
		t.Fatal("1. seviyede 100 Güç ile takılmalı")
	}
	w.recalc(p)
	tam := p.dv.Armor
	p.alloc.Guc = 0
	w.recalc(p)
	if p.inv.Equip[pb.EquipSlot_EQUIP_ARMOR] != "altin_plaka_zirh" || p.dv.Armor >= tam {
		t.Errorf("şartı tutmayan zırh takılı kalmalı ama sayılmamalı: %d, önce %d", p.dv.Armor, tam)
	}
}
