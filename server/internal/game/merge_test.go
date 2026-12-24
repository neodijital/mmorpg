package game

import (
	"testing"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// Takı birleştirme ve set bonusu (Yavuz isteği 18.12.2026).

func mergeReply(t *testing.T, tc *testClient) *pb.MergeResponse {
	t.Helper()
	for {
		if r := tc.next(t).GetMergeResp(); r != nil {
			return r
		}
	}
}

// slotsOf: çantada id'li eşyaların yuvaları (en fazla n tane).
func slotsOf(p *Player, id string, n int) []int32 {
	var out []int32
	for i, s := range p.inv.Slots {
		if s.ID == id && len(out) < n {
			out = append(out, int32(i))
		}
	}
	return out
}

func addN(w *World, p *Player, id string, n, plus int) {
	for range n {
		p.inv.AddPlus(w.data, id, 1, plus)
	}
}

func TestMergeScaleRounding(t *testing.T) {
	d := loadTestData()
	m := &d.Merge
	cases := []struct {
		name string
		v    int32
		pcts []int32
		want [3]int32
	}{
		{"direnç 50", 50, m.ElementDirenci, [3]int32{53, 55, 58}},
		{"direnç 30", 30, m.ElementDirenci, [3]int32{32, 33, 35}},
		{"savunma 15", 15, m.KilicHancerSavunmasi, [3]int32{17, 18, 20}},
		{"stat 1", 1, m.StatSaldiriZirh, [3]int32{2, 3, 4}},
		{"direnç 1", 1, m.ElementDirenci, [3]int32{2, 3, 4}},
		{"stat 50", 50, m.StatSaldiriZirh, [3]int32{58, 65, 75}},
	}
	for _, c := range cases {
		for i := range 3 {
			if got := gamedata.MergeScale(c.v, c.pcts, i+1); got != c.want[i] {
				t.Errorf("%s +%d: %d, beklenen %d", c.name, i+1, got, c.want[i])
			}
		}
	}
	if gamedata.MergeScale(0, m.StatSaldiriZirh, 3) != 0 {
		t.Error("0 artıyla değişmemeli")
	}
}

func TestMergeRules(t *testing.T) {
	w := testWorld()
	p, tc := nearSmith(t, w)
	d := w.data
	scroll := d.Merge.Parsomen
	try := func(slots []int32) *pb.MergeResponse {
		w.handleMerge(p, 1, &pb.MergeRequest{Slots: slots})
		return mergeReply(t, tc)
	}
	reset := func() {
		p.inv = NewInventory(30)
		p.gold = 10_000_000
	}

	// Dükkân takısı (nadir ve unique değil) birleşmez.
	reset()
	addN(w, p, "bakir_yuzuk", 3, 0)
	p.inv.Add(d, scroll, 5)
	if r := try(slotsOf(p, "bakir_yuzuk", 3)); r.Result == pb.ResultCode_OK {
		t.Fatalf("dükkân takısı birleşmemeli: %v", r)
	}

	// Farklı kod reddedilir.
	reset()
	addN(w, p, "alp_yuzugu", 2, 0)
	addN(w, p, "akinci_yuzugu", 1, 0)
	p.inv.Add(d, scroll, 5)
	if r := try(append(slotsOf(p, "alp_yuzugu", 2), slotsOf(p, "akinci_yuzugu", 1)...)); r.Result == pb.ResultCode_OK {
		t.Fatalf("farklı kodlar birleşmemeli: %v", r)
	}

	// Farklı artı reddedilir.
	reset()
	addN(w, p, "alp_yuzugu", 2, 0)
	addN(w, p, "alp_yuzugu", 1, 1)
	p.inv.Add(d, scroll, 5)
	if r := try(slotsOf(p, "alp_yuzugu", 3)); r.Result == pb.ResultCode_OK {
		t.Fatalf("farklı artılar birleşmemeli: %v", r)
	}

	// Accessory Scroll olmadan reddedilir.
	reset()
	addN(w, p, "alp_yuzugu", 3, 0)
	if r := try(slotsOf(p, "alp_yuzugu", 3)); r.Result != pb.ResultCode_ERR_MISSING_ITEM {
		t.Fatalf("Scroll'suz birleştirme reddedilmeli: %v", r)
	}

	// Giyili takı birleşmez: yuvalar çantada olmalı (giyili olan çantada yok, aynı yuva iki kez de verilemez).
	reset()
	addN(w, p, "alp_yuzugu", 3, 0)
	p.inv.Add(d, scroll, 5)
	p.Level = 20
	s := slotsOf(p, "alp_yuzugu", 3)
	w.handleUseItem(p, &pb.UseItemRequest{Slot: s[2]})
	if p.inv.Equip[pb.EquipSlot_EQUIP_RING1] != "alp_yuzugu" {
		t.Fatalf("yüzük giyilmeli: %v", p.inv.Equip)
	}
	if r := try(s); r.Result == pb.ResultCode_OK {
		t.Fatalf("giyili takı birleşmemeli: %v", r)
	}
	if r := try([]int32{s[0], s[1], s[1]}); r.Result == pb.ResultCode_OK {
		t.Fatalf("aynı yuva iki kez sayılmamalı: %v", r)
	}

	// Nadir takı +2'den +3'e çıkamaz.
	reset()
	addN(w, p, "kor_kalbi_kolye", 3, 2)
	p.inv.Add(d, scroll, 5)
	if r := try(slotsOf(p, "kor_kalbi_kolye", 3)); r.Result != pb.ResultCode_ERR_LIMIT_REACHED {
		t.Fatalf("nadir takı +3 olmamalı: %v", r)
	}

	// Unique takı +3'ün üstüne çıkamaz.
	reset()
	addN(w, p, "alp_yuzugu", 3, 3)
	p.inv.Add(d, scroll, 5)
	if r := try(slotsOf(p, "alp_yuzugu", 3)); r.Result != pb.ResultCode_ERR_LIMIT_REACHED {
		t.Fatalf("unique takı +4 olmamalı: %v", r)
	}
}

func TestMergeConsumesScrollAndGold(t *testing.T) {
	w := testWorld()
	p, tc := nearSmith(t, w)
	d := w.data
	p.gold = 1_000_000
	addN(w, p, "alp_yuzugu", 3, 2)
	addN(w, p, "kor_kalbi_kolye", 3, 0)
	p.inv.Add(d, d.Merge.Parsomen, 2)

	// Unique +2 → +3: ücret 12.000 × 0,10 × 3 = 3.600
	w.handleMerge(p, 1, &pb.MergeRequest{Slots: slotsOf(p, "alp_yuzugu", 3)})
	r := mergeReply(t, tc)
	if r.Result != pb.ResultCode_OK || r.Plus != 3 || r.ItemId != "alp_yuzugu" {
		t.Fatalf("birleştirme başarılı olmalı: %v", r)
	}
	if p.gold != 1_000_000-3_600 || p.inv.Count(d.Merge.Parsomen) != 1 || p.inv.Count("alp_yuzugu") != 1 ||
		p.inv.Slots[r.Slot].Plus != 3 {
		t.Fatalf("gold %d, Scroll %d, yüzük %d, artı %d", p.gold, p.inv.Count(d.Merge.Parsomen),
			p.inv.Count("alp_yuzugu"), p.inv.Slots[r.Slot].Plus)
	}
	// Nadir +0 → +1: ücret 90.000 × 0,10 × 1 = 9.000
	w.handleMerge(p, 1, &pb.MergeRequest{Slots: slotsOf(p, "kor_kalbi_kolye", 3)})
	if r := mergeReply(t, tc); r.Result != pb.ResultCode_OK || r.Plus != 1 {
		t.Fatalf("nadir +1 başarılı olmalı: %v", r)
	}
	if p.gold != 1_000_000-3_600-9_000 || p.inv.Count(d.Merge.Parsomen) != 0 {
		t.Fatalf("gold %d, Scroll %d", p.gold, p.inv.Count(d.Merge.Parsomen))
	}
	// Gold yetmezse reddedilir, hiçbir şey harcanmaz.
	addN(w, p, "kor_kalbi_kolye", 2, 1)
	p.inv.Add(d, d.Merge.Parsomen, 1)
	p.gold = 100
	w.handleMerge(p, 1, &pb.MergeRequest{Slots: slotsOf(p, "kor_kalbi_kolye", 3)})
	if r := mergeReply(t, tc); r.Result != pb.ResultCode_ERR_NOT_ENOUGH_GOLD || p.inv.Count("kor_kalbi_kolye") != 3 ||
		p.inv.Count(d.Merge.Parsomen) != 1 {
		t.Fatalf("Gold yetmezse reddedilmeli: %v", r)
	}
	// NPC satış fiyatı: değer × 3^artı × %25. +3 Şövalye Yüzüğü: 12.000 × 27 × 0,25 = 81.000
	if got := itemSellPrice(d, d.Items["alp_yuzugu"], 3); got != 81_000 {
		t.Fatalf("+3 yüzük satış fiyatı %d", got)
	}
	// Silahın artısı satış fiyatını değiştirmez.
	if itemSellPrice(d, d.Items["suvari_kilici"], 5) != itemSellPrice(d, d.Items["suvari_kilici"], 0) {
		t.Fatal("silah fiyatı artıyla değişmemeli")
	}
}

func TestMergedAccessoryStats(t *testing.T) {
	d := loadTestData()
	// Kor Kalbi Kolye: güç/çev/zekâ 9, yıldırım direnci 59. +2: 9 × 1,3 = 11,7 → 12; 59 × 1,10 = 64,9 → 65.
	a := d.AccessoryPlus(d.Items["kor_kalbi_kolye"], 2)
	if a.Bonus.Guc != 12 || a.Bonus.Cev != 12 || a.Yildirim != 65 {
		t.Fatalf("+2 Kor Kalbi Kolye: %+v", a)
	}
	// Dükkân takısına artı işlemez.
	if b := d.AccessoryPlus(d.Items["bakir_yuzuk"], 2); b.Saldiri != d.Items["bakir_yuzuk"].Saldiri {
		t.Fatalf("dükkân takısı artıdan etkilenmemeli: %+v", b)
	}
	// Volkan Kemeri kılıç savunması 15, +2: 15 × 1,2 = 18.
	if v := d.AccessoryPlus(d.Items["volkan_kemeri"], 2); v.Kilic != 18 || v.Hancer != 18 {
		t.Fatalf("+2 Volkan Kemeri savunması: %+v", v)
	}
}

func TestSetCounting(t *testing.T) {
	d := loadTestData()
	set := d.SetOf["efsane_alp_kupesi"]
	if set == nil || set.Ad != "Dragonlord Şövalye Seti" {
		t.Fatalf("Efsane Şövalye küpesi sette olmalı: %+v", set)
	}
	// İki aynı küpe 1 sayılır.
	if n := set.Count([]string{"efsane_alp_kupesi", "efsane_alp_kupesi"}); n != 1 {
		t.Fatalf("iki aynı küpe 1 sayılmalı: %d", n)
	}
	b := d.SetBonuses([]string{"efsane_alp_kupesi", "efsane_alp_kupesi"}, "guc")
	if b != (gamedata.SetBonus{}) {
		t.Fatalf("1 parça bonus vermemeli: %+v", b)
	}
	// Başka setin parçası sayılmaz: Kahraman kemeri Efsane'ye eklenmez.
	b = d.SetBonuses([]string{"efsane_alp_kupesi", "kahraman_alp_kemeri"}, "guc")
	if b != (gamedata.SetBonus{}) {
		t.Fatalf("farklı setlerin parçaları birleşmemeli: %+v", b)
	}
	// 2 parça: Day +8.
	b = d.SetBonuses([]string{"efsane_alp_kupesi", "efsane_alp_kemeri"}, "guc")
	if b.Stats.Day != 8 || b.Stats.Guc != 0 || b.Saldiri != 0 {
		t.Fatalf("2 parça Efsane: %+v", b)
	}
	// 5 parça en yüksek basamağı verir (6'nın 5'i yeter); basamaklar birikir.
	five := []string{"efsane_alp_kupesi", "efsane_alp_kemeri", "efsane_alp_yuzugu", "efsane_alp_gerdanligi", "efsane_alp_silahi"}
	b = d.SetBonuses(five, "guc")
	want := gamedata.SetBonus{Stats: gamedata.Stats{Guc: 9, Day: 8}, Direnc: 8, Saldiri: 24, Savunma: 4}
	if b != want {
		t.Fatalf("5 parça Efsane: %+v, beklenen %+v", b, want)
	}
	if six := d.SetBonuses(append(five, "efsane_alp_zirhi"), "guc"); six != want {
		t.Fatalf("6 parça 5 parçayla aynı olmalı: %+v", six)
	}
	// Temel 5 parça, Zekâ ana statlı sınıf.
	tb := d.SetBonuses([]string{"kam_kemeri", "kam_kupesi", "kam_yuzugu", "kam_gerdanligi", "kam_asasi"}, "zeka")
	if tb != (gamedata.SetBonus{Stats: gamedata.Stats{Zeka: 3, Day: 3}, Direnc: 3, Saldiri: 8, Savunma: 2}) {
		t.Fatalf("Temel 5 parça: %+v", tb)
	}
}

func TestSetBonusInDerived(t *testing.T) {
	w := testWorld()
	p, _ := nearSmith(t, w)
	d := w.data
	p.Level = 60
	p.inv = NewInventory(30)
	base := computeDerived(d, p.Class, p.Level, p.alloc, p.inv, statMods{vitMul: 1, gm: true})
	pre := map[pb.CharacterClass]string{pb.CharacterClass_CLASS_WARRIOR: "alp", pb.CharacterClass_CLASS_ROGUE: "akinci",
		pb.CharacterClass_CLASS_MAGE: "kam", pb.CharacterClass_CLASS_PRIEST: "otaci"}[p.Class]
	e := "efsane_" + pre + "_"
	p.inv.Equip[pb.EquipSlot_EQUIP_EARRING1] = e + "kupesi"
	p.inv.Equip[pb.EquipSlot_EQUIP_EARRING2] = e + "kupesi"
	p.inv.Equip[pb.EquipSlot_EQUIP_BELT] = e + "kemeri"
	dv := computeDerived(d, p.Class, p.Level, p.alloc, p.inv, statMods{vitMul: 1, gm: true})
	ear, belt := d.Items[e+"kupesi"], d.Items[e+"kemeri"]
	// 2 farklı parça: Day +8 (iki küpe tek sayılır).
	if dv.Stats.Day != base.Stats.Day+2*ear.Day+belt.Day+8 {
		t.Fatalf("2 parça Day: %d, taban %d", dv.Stats.Day, base.Stats.Day)
	}
	// Savunma tavanı 90 aynı kalır: dövüşte min(savunma, 90).
	if dv.Res.Sword != belt.KilicSavunmasi {
		t.Fatalf("2 parçada savunma bonusu olmamalı: %d", dv.Res.Sword)
	}
}

// Yüzükte istemcinin seçtiği yuva değişir; seçilmezse eskisi gibi ilk yuva. Tek yuvalı eşyada seçim etkisizdir.
func TestEquipChosenRingSlot(t *testing.T) {
	w := testWorld()
	p, _ := nearSmith(t, w)
	p.Level = 30
	r1, r2 := pb.EquipSlot_EQUIP_RING1, pb.EquipSlot_EQUIP_RING2
	wear := func(code, option string) {
		addN(w, p, code, 1, 0)
		w.handleUseItem(p, &pb.UseItemRequest{Slot: slotOf(p, code), Option: option})
	}
	check := func(a, b string) {
		t.Helper()
		if p.inv.Equip[r1] != a || p.inv.Equip[r2] != b {
			t.Fatalf("yuvalar %q, %q olmalı: %q, %q", a, b, p.inv.Equip[r1], p.inv.Equip[r2])
		}
	}
	wear("yakut_platin_yuzuk", "")
	wear("bakir_yuzuk", "")
	check("yakut_platin_yuzuk", "bakir_yuzuk")
	wear("gumus_yuzuk", "2")
	check("yakut_platin_yuzuk", "gumus_yuzuk")
	if p.inv.Count("bakir_yuzuk") != 1 {
		t.Fatal("çıkan yüzük çantaya dönmeli")
	}
	wear("alp_yuzugu", "1")
	check("alp_yuzugu", "gumus_yuzuk")
	wear("yakut_altin_yuzuk", "x")
	check("yakut_altin_yuzuk", "gumus_yuzuk")
}
