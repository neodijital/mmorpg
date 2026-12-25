package game

import (
	"testing"
	"time"

	"mmo/internal/pb"
	"mmo/internal/store"
)

func lockWorld(t *testing.T) (*World, *Player, *testClient) {
	t.Helper()
	w := testWorld()
	w.data = loadTestData()
	s := w.data.Genel.Sehir
	p, c := join(t, w, 1, "Ayla", s.Tuccar.X, s.Tuccar.Z)
	socialPlayer(p)
	p.X, p.Z = s.Tuccar.X, s.Tuccar.Z
	p.inv = NewInventory(20)
	p.gold = 1_000_000
	c.drain()
	return w, p, c
}

func TestLockedItemCannotBeLost(t *testing.T) {
	w, p, c := lockWorld(t)
	p.inv.Slots[3] = Slot{ID: "suvari_kilici", Count: 1, Plus: 5, Wear: 10}
	p.inv.Slots[4] = Slot{ID: "kucuk_can_iksiri", Count: 5}
	w.handleItemLock(p, &pb.ItemLockRequest{Slot: 4, Locked: true})
	if p.inv.Slots[4].Lock {
		t.Error("iksir kilitlendi")
	}
	w.handleItemLock(p, &pb.ItemLockRequest{Slot: 3, Locked: true})
	w.handleShopSell(p, &pb.ShopSellRequest{Slot: 3, Count: 1})
	w.handleInvDelete(p, &pb.InventoryDeleteRequest{Slot: 3})
	if p.inv.Slots[3].ID == "" || p.gold != 1_000_000 {
		t.Fatal("kilitli eşya satıldı ya da silindi")
	}
	p.inv.Slots[3].Wear = 0
	w.handleMarketList(p, 1, &pb.MarketListRequest{Slot: 3, Count: 1, Price: 100})
	if len(w.market) != 0 {
		t.Error("kilitli eşya pazara kondu")
	}
	if msg := w.checkMail(p, &pb.MailSendRequest{To: "Bora", Subject: "x", Items: []*pb.MailAttach{{Slot: 3, Count: 1}}}); msg != lockMsg {
		t.Errorf("kilitli eşya postaya kondu: %q", msg)
	}
	d := w.data.Genel.Sehir.Demirci
	p.X, p.Z = d.X, d.Z
	c.drain()
	w.handleUpgrade(p, 1, &pb.UpgradeRequest{Slot: 3})
	if env := findPacket(c, func(e *pb.Envelope) bool { return e.GetUpgradeResp() != nil }); env == nil || env.GetUpgradeResp().Message != lockMsg {
		t.Error("kilitli eşya demirciye kondu")
	}
	// Bankaya koyup alınca ve kaydedip yükleyince kilit kalır.
	b := NewInventory(10)
	if msg := w.transfer(p.inv, 3, b, -1, 0); msg != "" || !b.Slots[0].Lock || b.Slots[0].Plus != 5 {
		t.Fatalf("bankada kilit düştü: %s %+v", msg, b.Slots[0])
	}
	p.inv.Slots[3] = b.Slots[0]
	p.gm = true
	w.equip(p, 3, w.data.Items["suvari_kilici"], "")
	if !p.inv.EquipLock[pb.EquipSlot_EQUIP_WEAPON] {
		t.Error("takınca kilit düştü")
	}
	slots, equip := p.inv.MarshalDB()
	inv, _, dropped := LoadInventory(w.data, 20, "savasci", slots, equip)
	if len(dropped) > 0 || !inv.EquipLock[pb.EquipSlot_EQUIP_WEAPON] || inv.EquipPlus[pb.EquipSlot_EQUIP_WEAPON] != 5 {
		t.Errorf("kayıtta kilit düştü: %s", equip)
	}
	w.handleUnequip(p, &pb.UnequipRequest{EquipSlot: pb.EquipSlot_EQUIP_WEAPON})
	if i := p.inv.FreeSlot(); i != 1 || !p.inv.Slots[0].Lock || p.inv.EquipLock[pb.EquipSlot_EQUIP_WEAPON] {
		t.Errorf("çıkarınca kilit düştü: %+v", p.inv.Slots[:3])
	}
}

func TestShopBuyback(t *testing.T) {
	w, p, _ := lockWorld(t)
	p.inv.Slots[0] = Slot{ID: "suvari_kilici", Count: 1, Plus: 5, Wear: 10}
	p.inv.Slots[1] = Slot{ID: "kucuk_can_iksiri", Count: 9}
	w.handleShopSell(p, &pb.ShopSellRequest{Slot: 0, Count: 1})
	w.handleShopSell(p, &pb.ShopSellRequest{Slot: 1, Count: 4})
	if len(p.sold) != 2 || p.gold <= 1_000_000 {
		t.Fatalf("satış kaydı yok: %+v", p.sold)
	}
	id := p.sold[0].id
	w.handleShopBuyback(p, &pb.ShopBuybackRequest{Id: p.sold[1].id})
	w.handleShopBuyback(p, &pb.ShopBuybackRequest{Id: id})
	w.handleShopBuyback(p, &pb.ShopBuybackRequest{Id: id}) // ikinci kez verilmez
	if s := p.inv.Slots[0]; s.ID != "suvari_kilici" || s.Plus != 5 || s.Wear != 10 {
		t.Errorf("eşya aynen dönmedi: %+v", s)
	}
	if n := p.inv.Count("kucuk_can_iksiri"); n != 9 || p.gold != 1_000_000 || p.inv.Count("suvari_kilici") != 1 {
		t.Errorf("iksir %d, gold %d", n, p.gold)
	}
	for range soldListMax + 5 {
		p.inv.Slots[5] = Slot{ID: "suvari_kilici", Count: 1}
		w.handleShopSell(p, &pb.ShopSellRequest{Slot: 5, Count: 1})
	}
	if len(p.sold) != soldListMax {
		t.Errorf("liste sınırı: %d", len(p.sold))
	}
}

func TestDeletedBuyback(t *testing.T) {
	w, p, _ := lockWorld(t)
	p.inv.Slots[0] = Slot{ID: "suvari_kilici", Count: 1, Plus: 5, Wear: 10}
	p.inv.Slots[1] = Slot{ID: "atak_sc", Count: 3}
	w.handleInvDelete(p, &pb.InventoryDeleteRequest{Slot: 0})
	w.handleInvDelete(p, &pb.InventoryDeleteRequest{Slot: 1, Count: 2})
	sell := itemSellPrice(w.data, w.data.Items["suvari_kilici"], 5)
	if len(p.sold) != 2 || !p.sold[0].deleted || p.sold[0].price != 10*sell || p.sold[1].price != 2*deletedNoPrice {
		t.Fatalf("silinen kaydı yanlış: %+v", p.sold)
	}
	id := p.sold[0].id
	for range soldListMax + 3 { // toplu satış silineni listeden düşürmez
		p.inv.Slots[5] = Slot{ID: "suvari_kilici", Count: 1}
		w.handleShopSell(p, &pb.ShopSellRequest{Slot: 5, Count: 1})
	}
	if len(p.sold) != soldListMax+2 {
		t.Fatalf("liste: %d", len(p.sold))
	}
	p.gold = 10*sell - 1
	w.handleShopBuyback(p, &pb.ShopBuybackRequest{Id: id})
	if p.inv.Slots[0].ID != "" {
		t.Fatal("Gold yetmeden geri verildi")
	}
	p.gold = 10 * sell
	w.handleShopBuyback(p, &pb.ShopBuybackRequest{Id: id})
	w.handleShopBuyback(p, &pb.ShopBuybackRequest{Id: id}) // ikinci kez verilmez
	if s := p.inv.Slots[0]; s.ID != "suvari_kilici" || s.Plus != 5 || s.Wear != 10 || p.gold != 0 || p.inv.Count("suvari_kilici") != 1 {
		t.Errorf("silinen aynen dönmedi: %+v gold %d", s, p.gold)
	}
}

func TestTypicalPrice(t *testing.T) {
	w, p, c := lockWorld(t)
	for range 10 { // iki hesap arasında şişirme bir kez sayılır
		w.addSale("suvari_kilici", 0, salePrice{8, 9, 1_000_000})
	}
	if v := w.typicalPrice("suvari_kilici", 0); v != 0 {
		t.Errorf("tek çiftten fiyat çıktı: %d", v)
	}
	w.LoadSales([]store.Sale{{SellerCharID: 2, BuyerCharID: 3, ItemID: "suvari_kilici", Count: 2, Price: 200}, {SellerCharID: 4, BuyerCharID: 3, ItemID: "suvari_kilici", Count: 1, Price: 110},
		{SellerCharID: 5, BuyerCharID: 3, ItemID: "suvari_kilici", Count: 1, Price: 90}})
	if v := w.typicalPrice("suvari_kilici", 0); v != 110 {
		t.Errorf("tipik fiyat %d", v)
	}
	w.market[1] = &store.Listing{ID: 1, SellerCharID: 7, ItemID: "suvari_kilici", Count: 1, Price: 5000, ExpiresAt: time.Now().Add(time.Hour)}
	w.handleMarketPrice(p, 5, &pb.MarketPriceRequest{ItemId: "suvari_kilici"})
	env := findPacket(c, func(e *pb.Envelope) bool { return e.GetMarketPriceInfo() != nil })
	if i := env.GetMarketPriceInfo(); i.GetTypical() != 110 || i.GetLowest() != 5000 || i.GetListings() != 1 {
		t.Errorf("bilgi yanlış: %v", i)
	}
}
