package game

import (
	"math/rand/v2"
	"testing"

	"mmo/internal/pb"
)

func TestScrollForTiers(t *testing.T) {
	d := loadTestData()
	light := d.Items["suvari_kilici"] // seviye 10: hafif
	mid := d.Items["alp_kilici"]      // seviye 25: orta
	for target, want := range map[int]string{1: "hafif_parsomen", 7: "hafif_parsomen", 8: "orta_parsomen", 9: "yuce_parsomen", 10: "yuce_parsomen"} {
		if got := d.ScrollFor(light, target).Kod; got != want {
			t.Errorf("hafif +%d: %s, beklenen %s", target, got, want)
		}
	}
	for target, want := range map[int]string{1: "orta_parsomen", 7: "orta_parsomen", 8: "yuksek_parsomen", 9: "yuce_parsomen"} {
		if got := d.ScrollFor(mid, target).Kod; got != want {
			t.Errorf("orta +%d: %s, beklenen %s", target, got, want)
		}
	}
	if d.Upgradable(d.Items["alp_yuzugu"]) || !d.Upgradable(d.Items["gumus_migfer"]) {
		t.Error("yüzük yükseltilemez, kask yükseltilir")
	}
	// +10 = taban × 2,2
	if atk, _ := PlusStats(d, light, 10); atk != int32(float64(light.Saldiri)*2.2+0.5) {
		t.Errorf("+10 saldırı %d", atk)
	}
	if _, arm := PlusStats(d, d.Items["gumus_plaka_zirh"], 3); arm != 31 { // 24 × 1,3 = 31,2
		t.Errorf("+3 zırh %d", arm)
	}
}

func nearSmith(t *testing.T, w *World) (*Player, *testClient) {
	dm := w.data.Genel.Sehir.Demirci
	return join(t, w, 1, "Demirci", dm.X+1, dm.Z)
}

func upgradeReply(t *testing.T, tc *testClient) *pb.UpgradeResponse {
	t.Helper()
	for {
		if r := tc.next(t).GetUpgradeResp(); r != nil {
			return r
		}
	}
}

func TestUpgradeFirstThreeAlwaysSucceed(t *testing.T) {
	w := testWorld()
	p, tc := nearSmith(t, w)
	p.inv.Add(w.data, "suvari_kilici", 1)
	p.inv.Add(w.data, "hafif_parsomen", 3)
	p.gold = 10_000
	slot := slotOf(p, "suvari_kilici")
	for i := 1; i <= 3; i++ {
		w.handleUpgrade(p, 1, &pb.UpgradeRequest{Slot: slot})
		if r := upgradeReply(t, tc); r.Result != pb.ResultCode_OK || !r.Success || r.Plus != int32(i) {
			t.Fatalf("+%d kesin başarılı olmalı: %v", i, r)
		}
	}
	// ücret: 1200 × 0,10 × (1+2+3) = 720
	if p.gold != 10_000-720 || p.inv.Count("hafif_parsomen") != 0 || p.inv.Slots[slot].Plus != 3 {
		t.Fatalf("gold %d, parşömen %d, artı %d", p.gold, p.inv.Count("hafif_parsomen"), p.inv.Slots[slot].Plus)
	}
	// parşömen yok
	w.handleUpgrade(p, 1, &pb.UpgradeRequest{Slot: slot})
	if r := upgradeReply(t, tc); r.Result != pb.ResultCode_ERR_MISSING_ITEM {
		t.Fatalf("parşömensiz yükseltme reddedilmeli: %v", r)
	}
	// giyince artı saldırıya yansır: Gladrix 25 × 1,3 = 32,5 → 33 (eğitim kılıcı 5'in yerine; 45 Güç ister)
	p.Level = 5
	p.alloc.Guc = 45
	w.recalc(p)
	before := p.dv.Attack
	w.handleUseItem(p, &pb.UseItemRequest{Slot: slot})
	if atk, _ := PlusStats(w.data, w.data.Items["suvari_kilici"], 3); p.inv.EquipPlus[pb.EquipSlot_EQUIP_WEAPON] != 3 || p.dv.Attack != before-5+atk {
		t.Fatalf("giyilen eşyanın artısı korunmalı: artı %d, saldırı %d → %d", p.inv.EquipPlus[pb.EquipSlot_EQUIP_WEAPON], before, p.dv.Attack)
	}
	// kayıt ve geri yükleme artıyı korur
	w.saveAsync(p)
	inv, _, _ := LoadInventory(w.data, 30, "", p.char.Inventory, p.char.Equipment)
	if inv.Equip[pb.EquipSlot_EQUIP_WEAPON] != "suvari_kilici" || inv.EquipPlus[pb.EquipSlot_EQUIP_WEAPON] != 3 {
		t.Fatalf("artı kaydedilmeli: %v %v", inv.Equip, inv.EquipPlus)
	}
}

func TestUpgradeBurnsFromPlusFour(t *testing.T) {
	w := testWorld()
	w.rng = rand.New(rand.NewPCG(5, 6))
	p, tc := nearSmith(t, w)
	p.gold = 10_000_000
	burned, ok := 0, 0
	for range 400 {
		p.inv = NewInventory(30)
		p.inv.AddPlus(w.data, "suvari_kilici", 1, 5) // +5 → +6: %50
		p.inv.Add(w.data, "hafif_parsomen", 1)
		w.handleUpgrade(p, 1, &pb.UpgradeRequest{Slot: slotOf(p, "suvari_kilici")})
		r := upgradeReply(t, tc)
		switch {
		case r.Success && r.Plus == 6 && p.inv.Count("suvari_kilici") == 1:
			ok++
		case r.Burned && p.inv.Count("suvari_kilici") == 0:
			burned++
		default:
			t.Fatalf("beklenmeyen sonuç: %v", r)
		}
	}
	if ok < 150 || burned < 150 {
		t.Fatalf("+6 yaklaşık yarı yarıya olmalı: %d başarı, %d yanma", ok, burned)
	}
}

func TestUpgradeRules(t *testing.T) {
	w := testWorld()
	p, tc := nearSmith(t, w)
	p.gold = 10_000_000
	p.inv.Add(w.data, "alp_yuzugu", 1)
	w.handleUpgrade(p, 1, &pb.UpgradeRequest{Slot: slotOf(p, "alp_yuzugu")})
	if r := upgradeReply(t, tc); r.Result != pb.ResultCode_ERR_BAD_REQUEST {
		t.Fatalf("yüzük yükseltilmemeli: %v", r)
	}
	p.inv.AddPlus(w.data, "suvari_kilici", 1, 10)
	w.handleUpgrade(p, 1, &pb.UpgradeRequest{Slot: slotOf(p, "suvari_kilici")})
	if r := upgradeReply(t, tc); r.Result != pb.ResultCode_ERR_LIMIT_REACHED {
		t.Fatalf("+10 üstüne çıkılmamalı: %v", r)
	}
	// uzaktan yükseltilemez
	p.X += 50
	w.handleUpgrade(p, 1, &pb.UpgradeRequest{Slot: slotOf(p, "suvari_kilici")})
	if r := upgradeReply(t, tc); r.Result != pb.ResultCode_ERR_OUT_OF_RANGE {
		t.Fatalf("uzaktan yükseltme reddedilmeli: %v", r)
	}
	// Yüce parşömen tüccara satılamaz
	p.inv.Add(w.data, "yuce_parsomen", 1)
	tc2 := w.data.Genel.Sehir.Tuccar
	p.X, p.Z = tc2.X, tc2.Z
	w.handleShopSell(p, &pb.ShopSellRequest{Slot: slotOf(p, "yuce_parsomen"), Count: 1})
	if p.inv.Count("yuce_parsomen") != 1 {
		t.Fatal("yüce parşömen tüccara satılmamalı")
	}
}

func TestMarketKeepsPlus(t *testing.T) {
	w := testWorld()
	pz := w.data.Genel.Sehir.Hazinedar
	seller, _ := join(t, w, 1, "Satici", pz.X+1, pz.Z)
	buyer, _ := join(t, w, 2, "Alici", pz.X-1, pz.Z)
	seller.inv.AddPlus(w.data, "suvari_kilici", 1, 5)
	buyer.gold = 5000
	w.handleMarketList(seller, 1, &pb.MarketListRequest{Slot: slotOf(seller, "suvari_kilici"), Count: 1, Price: 1000})
	var id int64
	for lid, l := range w.market {
		id = lid
		if l.Plus != 5 {
			t.Fatalf("ilan artıyı taşımalı: %+v", l)
		}
	}
	w.handleMarketSearch(buyer, 2, &pb.MarketSearchRequest{MinPlus: 6})
	w.handleMarketBuy(buyer, 3, &pb.MarketBuyRequest{ListingId: id})
	if s := buyer.inv.Slots[slotOf(buyer, "suvari_kilici")]; s.Plus != 5 {
		t.Fatalf("alınan eşya +5 olmalı: %+v", s)
	}
}

// Kurgu 10.7: Koruma Tılsımı başarı şansını artırır ama başarısızlıkta eşya yine yanar; parşömen ve tılsım
// her durumda harcanır. Tılsım NPC'ye satılmaz.
func TestUpgradeCharm(t *testing.T) {
	w := testWorld()
	w.rng = rand.New(rand.NewPCG(9, 10))
	p, tc := nearSmith(t, w)
	p.gold = 10_000_000
	burned, ok := 0, 0
	for range 300 {
		p.inv = NewInventory(30)
		p.inv.AddPlus(w.data, "suvari_kilici", 1, 7) // +7 → +8: %10 + tılsım 10 = %20
		p.inv.Add(w.data, "orta_parsomen", 1)
		p.inv.Add(w.data, "koruma_tilsimi", 1)
		w.handleUpgrade(p, 1, &pb.UpgradeRequest{Slot: slotOf(p, "suvari_kilici"), UseCharm: true})
		r := upgradeReply(t, tc)
		if p.inv.Count("koruma_tilsimi") != 0 || p.inv.Count("orta_parsomen") != 0 {
			t.Fatalf("parşömen ve tılsım harcanmalı: %v", r)
		}
		switch {
		case r.Success && r.Plus == 8:
			ok++
		case r.Burned && !r.CharmSaved && p.inv.Count("suvari_kilici") == 0:
			burned++
		default:
			t.Fatalf("beklenmeyen sonuç: %v", r)
		}
	}
	if burned < 210 || ok < 35 {
		t.Fatalf("+8 tılsımla yaklaşık %%20 başarılı, kalanı yanmalı: %d başarı, %d yandı", ok, burned)
	}
	// +4 ve +5 tılsımla kesin tutar (Yavuz kararı, 26.12.2026); tılsım yine harcanır.
	for range 100 {
		for plus := 3; plus <= 4; plus++ {
			p.inv = NewInventory(30)
			p.inv.AddPlus(w.data, "suvari_kilici", 1, plus)
			p.inv.Add(w.data, "hafif_parsomen", 1)
			p.inv.Add(w.data, "koruma_tilsimi", 1)
			w.handleUpgrade(p, 1, &pb.UpgradeRequest{Slot: slotOf(p, "suvari_kilici"), UseCharm: true})
			if r := upgradeReply(t, tc); !r.Success || r.Plus != int32(plus+1) || p.inv.Count("koruma_tilsimi") != 0 {
				t.Fatalf("tılsımla +%d kesin başarılı olmalı: %v", plus+1, r)
			}
		}
	}
	// Tılsım çantada yoksa istek reddedilir, hiçbir şey harcanmaz.
	p.inv = NewInventory(30)
	p.inv.AddPlus(w.data, "suvari_kilici", 1, 5)
	p.inv.Add(w.data, "hafif_parsomen", 1)
	w.handleUpgrade(p, 1, &pb.UpgradeRequest{Slot: slotOf(p, "suvari_kilici"), UseCharm: true})
	if r := upgradeReply(t, tc); r.Result != pb.ResultCode_ERR_MISSING_ITEM || p.inv.Count("hafif_parsomen") != 1 {
		t.Fatalf("tılsımsız istek reddedilmeli: %v", r)
	}
	// +1..+3 kesin başarılı basamaklarda tılsım harcanmaz.
	p.inv = NewInventory(30)
	p.inv.Add(w.data, "suvari_kilici", 1)
	p.inv.Add(w.data, "hafif_parsomen", 1)
	p.inv.Add(w.data, "koruma_tilsimi", 1)
	w.handleUpgrade(p, 1, &pb.UpgradeRequest{Slot: slotOf(p, "suvari_kilici"), UseCharm: true})
	if r := upgradeReply(t, tc); !r.Success || p.inv.Count("koruma_tilsimi") != 1 {
		t.Fatalf("kesin basamakta tılsım harcanmamalı: %v", r)
	}
	// Tüccara satılmaz.
	tcr := w.data.Genel.Sehir.Tuccar
	p.X, p.Z = tcr.X, tcr.Z
	w.handleShopSell(p, &pb.ShopSellRequest{Slot: slotOf(p, "koruma_tilsimi"), Count: 1})
	if p.inv.Count("koruma_tilsimi") != 1 {
		t.Fatal("Koruma Tılsımı tüccara satılmamalı")
	}
}
