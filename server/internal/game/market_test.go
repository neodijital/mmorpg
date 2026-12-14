package game

import (
	"testing"
	"time"

	"mmo/internal/pb"
	"mmo/internal/store"
)

func slotOf(p *Player, id string) int32 {
	for i, s := range p.inv.Slots {
		if s.ID == id {
			return int32(i)
		}
	}
	return -1
}

func TestMarketFlow(t *testing.T) {
	w := testWorld()
	pz := w.data.Genel.Sehir.Pazarci
	seller, cs := join(t, w, 1, "Satici", pz.X+1, pz.Z)
	buyer, cb := join(t, w, 2, "Alici", pz.X-1, pz.Z)
	seller.inv.Add(w.data, "gulyabani_pencesi", 1)
	buyer.gold = 5000
	seller.gold = 0

	w.handleMarketList(seller, 7, &pb.MarketListRequest{Slot: slotOf(seller, "gulyabani_pencesi"), Count: 1, Price: 1000})
	if len(w.market) != 1 || seller.inv.Count("gulyabani_pencesi") != 0 {
		t.Fatal("ilan açılmalı ve eşya envanterden çıkmalı")
	}
	for {
		env := cs.next(t)
		if r := env.GetMarketListResp(); r != nil {
			if r.Result != pb.ResultCode_OK || env.Seq != 7 {
				t.Fatalf("ilan yanıtı: %v", env)
			}
			break
		}
	}

	// Arama: Türkçe büyük/küçük harf.
	var id int64
	for _, l := range w.market {
		id = l.ID
	}
	for q, want := range map[string]int{"PENÇE": 1, "pençe": 1, "gulyabani": 1, "kılıç": 0} {
		w.handleMarketSearch(buyer, 1, &pb.MarketSearchRequest{Query: q})
		for {
			if r := cb.next(t).GetMarketSearchResp(); r != nil {
				if len(r.Listings) != want {
					t.Fatalf("%q araması %d sonuç verdi", q, len(r.Listings))
				}
				break
			}
		}
	}

	w.handleMarketBuy(seller, 1, &pb.MarketBuyRequest{ListingId: id})
	if len(w.market) != 1 {
		t.Fatal("kendi ilanını alamamalı")
	}
	w.handleMarketBuy(buyer, 1, &pb.MarketBuyRequest{ListingId: id})
	if len(w.market) != 0 || buyer.gold != 4000 || buyer.inv.Count("gulyabani_pencesi") != 1 {
		t.Fatalf("satın alma: gold %d", buyer.gold)
	}
	if seller.gold != 980 { // %2 vergi
		t.Fatalf("satıcı %d almalı, %d aldı", 980, seller.gold)
	}
	w.handleMarketBuy(buyer, 1, &pb.MarketBuyRequest{ListingId: id})
	if buyer.gold != 4000 {
		t.Fatal("aynı ilan iki kez satılmamalı")
	}
}

func TestMarketOfflineSellerAndExpiry(t *testing.T) {
	w := testWorld()
	pz := w.data.Genel.Sehir.Pazarci
	buyer, _ := join(t, w, 2, "Alici", pz.X, pz.Z+1)
	buyer.gold = 500
	now := time.Now()
	w.market[5] = &store.Listing{ID: 5, SellerCharID: 99, SellerName: "Yok", ItemID: "kucuk_can_iksiri", Count: 10,
		Price: 100, CreatedAt: now, ExpiresAt: now.Add(time.Hour)}
	w.market[6] = &store.Listing{ID: 6, SellerCharID: 2, SellerName: "Alici", ItemID: "bakir_yuzuk", Count: 1,
		Price: 100, CreatedAt: now, ExpiresAt: now.Add(-time.Minute)}
	w.handleMarketBuy(buyer, 1, &pb.MarketBuyRequest{ListingId: 5})
	if buyer.gold != 400 || len(w.saver.order) == 0 {
		t.Fatal("çevrimdışı satıcıdan alınabilmeli")
	}
	op := w.saver.order[len(w.saver.order)-1].op
	if op == nil || len(op.Deliveries) != 1 || op.Deliveries[0].Gold != 98 || op.Deliveries[0].CharacterID != 99 {
		t.Fatalf("satıcıya teslimat yazılmalı: %+v", op)
	}
	w.expireListings(now)
	if len(w.market) != 0 || buyer.inv.Count("bakir_yuzuk") != 1 {
		t.Fatal("süresi dolan ilan sahibine dönmeli")
	}

	// Girişte teslimat.
	w.applyDeliveries(buyer, []store.Delivery{{ID: 1, CharacterID: 2, Gold: 50, Reason: "test"},
		{ID: 2, CharacterID: 2, ItemID: "deri_kemer", Count: 1, Reason: "test"}})
	if buyer.gold != 450 || buyer.inv.Count("deri_kemer") != 1 {
		t.Fatal("teslimatlar verilmeli")
	}
}

func TestMarketLimits(t *testing.T) {
	w := testWorld()
	p, _ := join(t, w, 1, "Satici", 100, 100) // pazardan uzak
	p.inv.Add(w.data, "bakir_yuzuk", 1)
	w.handleMarketList(p, 1, &pb.MarketListRequest{Slot: slotOf(p, "bakir_yuzuk"), Count: 1, Price: 10})
	if len(w.market) != 0 {
		t.Fatal("pazarcıdan uzakken ilan açılmamalı")
	}
	pz := w.data.Genel.Sehir.Pazarci
	w.teleport(p, pz.X, pz.Z)
	p.inv.Add(w.data, "kucuk_can_iksiri", 100)
	for i := 0; i < 12; i++ {
		w.handleMarketList(p, 1, &pb.MarketListRequest{Slot: slotOf(p, "kucuk_can_iksiri"), Count: 1, Price: 10})
	}
	if len(w.market) != w.data.Genel.Pazar.EnFazlaIlan {
		t.Fatalf("ilan sınırı: %d", len(w.market))
	}
}
