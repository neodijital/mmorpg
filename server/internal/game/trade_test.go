package game

import (
	"testing"
	"time"

	"mmo/internal/pb"
)

// tradePair: iki oyuncu yan yana, çantaları boş, Gold'ları belli; A istek atar, B kabul eder.
func tradePair(t *testing.T) (*World, *Player, *Player) {
	t.Helper()
	w := testWorld()
	a, _ := join(t, w, 1, "Ayla", 100, 100)
	b, _ := joinFaction(t, w, 2, "Elif", 2, 103, 100) // başka ırk da takas yapabilir
	for _, p := range []*Player{a, b} {
		p.inv = NewInventory(len(p.inv.Slots))
		p.gold = 1000
	}
	w.handleTradeRequest(a, &pb.TradeRequest{TargetId: b.ID})
	w.handleTradeInviteReply(b, &pb.TradeInviteReply{FromName: "Ayla", Accept: true})
	if w.tradeOf(a) == nil || w.tradeOf(a) != w.tradeOf(b) {
		t.Fatal("takas açılmalı")
	}
	return w, a, b
}

func TestTradeSwap(t *testing.T) {
	w, a, b := tradePair(t)
	a.inv.Slots[3] = Slot{ID: "tepegoz_baltasi", Count: 1, Plus: 7}
	a.inv.Add(w.data, "kucuk_can_iksiri", 50)
	potSlot := 0
	b.inv.Add(w.data, "tepegoz_migferi", 1)

	w.handleTradeOffer(a, &pb.TradeSetOffer{Items: []*pb.TradeOfferItem{{Slot: 3}, {Slot: int32(potSlot), Count: 20}}, Gold: 300})
	w.handleTradeOffer(b, &pb.TradeSetOffer{Items: []*pb.TradeOfferItem{{Slot: 0}}, Gold: 50})
	w.handleTradeAccept(a, &pb.TradeAccept{Accept: true})
	if w.tradeOf(a) == nil {
		t.Fatal("tek taraf kabul edince takas bitmemeli")
	}
	w.handleTradeAccept(b, &pb.TradeAccept{Accept: true})
	if w.tradeOf(a) != nil || w.tradeOf(b) != nil {
		t.Fatal("iki taraf kabul edince takas kapanmalı")
	}
	if a.gold != 1000-300+50 || b.gold != 1000+300-50 {
		t.Fatalf("Gold yanlış: a=%d b=%d", a.gold, b.gold)
	}
	if a.inv.Count("kucuk_can_iksiri") != 30 || b.inv.Count("kucuk_can_iksiri") != 20 {
		t.Fatalf("iksirler yanlış: a=%d b=%d", a.inv.Count("kucuk_can_iksiri"), b.inv.Count("kucuk_can_iksiri"))
	}
	if a.inv.Count("tepegoz_baltasi") != 0 || a.inv.Count("tepegoz_migferi") != 1 || b.inv.Count("tepegoz_migferi") != 0 {
		t.Fatal("eşyalar yer değiştirmeli")
	}
	found := false
	for _, s := range b.inv.Slots {
		if s.ID == "tepegoz_baltasi" && s.Plus == 7 {
			found = true
		}
	}
	if !found {
		t.Fatal("+7 balta artısıyla geçmeli")
	}
}

func TestTradeOfferChangeResetsAccept(t *testing.T) {
	w, a, b := tradePair(t)
	a.inv.Add(w.data, "tepegoz_migferi", 1)
	w.handleTradeOffer(a, &pb.TradeSetOffer{Items: []*pb.TradeOfferItem{{Slot: 0}}})
	w.handleTradeAccept(b, &pb.TradeAccept{Accept: true})
	// A son anda teklifi değiştirir: B'nin kabulü düşmeli, takas olmamalı.
	w.handleTradeOffer(a, &pb.TradeSetOffer{})
	w.handleTradeAccept(a, &pb.TradeAccept{Accept: true})
	tr := w.tradeOf(a)
	if tr == nil || tr.accepted[1] {
		t.Fatal("teklif değişince karşı tarafın kabulü düşmeli")
	}
	if a.inv.Count("tepegoz_migferi") != 1 {
		t.Fatal("takas olmamalı")
	}
}

func TestTradeRejectsBadOffers(t *testing.T) {
	w, a, _ := tradePair(t)
	w.handleTradeOffer(a, &pb.TradeSetOffer{Gold: 5000})
	if w.tradeOf(a).gold[0] != 0 {
		t.Fatal("olmayan Gold konmamalı")
	}
	w.handleTradeOffer(a, &pb.TradeSetOffer{Items: []*pb.TradeOfferItem{{Slot: 5}}})
	if len(w.tradeOf(a).offers[0]) != 0 {
		t.Fatal("boş yuva konmamalı")
	}
	a.inv.Add(w.data, "tepegoz_migferi", 1)
	w.handleTradeOffer(a, &pb.TradeSetOffer{Items: []*pb.TradeOfferItem{{Slot: 0}, {Slot: 0}}})
	if len(w.tradeOf(a).offers[0]) != 0 {
		t.Fatal("aynı yuva iki kez konmamalı")
	}
}

func TestTradeItemMovedAfterOffer(t *testing.T) {
	w, a, b := tradePair(t)
	a.inv.Slots[0] = Slot{ID: "tepegoz_baltasi", Count: 1, Plus: 7}
	w.handleTradeOffer(a, &pb.TradeSetOffer{Items: []*pb.TradeOfferItem{{Slot: 0}}})
	// A, teklif ettiği +7'yi kaldırıp yerine +0 koyar.
	a.inv.Slots[0] = Slot{ID: "tepegoz_baltasi", Count: 1}
	w.handleTradeAccept(a, &pb.TradeAccept{Accept: true})
	w.handleTradeAccept(b, &pb.TradeAccept{Accept: true})
	if b.inv.Count("tepegoz_baltasi") != 0 || w.tradeOf(a) == nil {
		t.Fatal("değişen eşya ile takas olmamalı, takas açık kalmalı")
	}
}

func TestTradeInventoryFull(t *testing.T) {
	w, a, b := tradePair(t)
	a.inv.Add(w.data, "tepegoz_migferi", 1)
	for i := range b.inv.Slots {
		b.inv.Slots[i] = Slot{ID: "tepegoz_yuzugu", Count: 1}
	}
	w.handleTradeOffer(a, &pb.TradeSetOffer{Items: []*pb.TradeOfferItem{{Slot: 0}}})
	w.handleTradeAccept(a, &pb.TradeAccept{Accept: true})
	w.handleTradeAccept(b, &pb.TradeAccept{Accept: true})
	if a.inv.Count("tepegoz_migferi") != 1 || b.inv.Count("tepegoz_migferi") != 0 || w.tradeOf(a) == nil {
		t.Fatal("çanta doluyken hiçbir şey değişmemeli")
	}
	// B de bir yüzük verirse yer açılır ve takas olur.
	w.handleTradeOffer(b, &pb.TradeSetOffer{Items: []*pb.TradeOfferItem{{Slot: 4}}})
	w.handleTradeAccept(a, &pb.TradeAccept{Accept: true})
	w.handleTradeAccept(b, &pb.TradeAccept{Accept: true})
	if a.inv.Count("tepegoz_yuzugu") != 1 || b.inv.Count("tepegoz_migferi") != 1 {
		t.Fatal("yer açılınca takas olmalı")
	}
}

func TestTradeCancelsWhenFar(t *testing.T) {
	w, a, b := tradePair(t)
	b.X += 40
	w.updateTrades(time.Now())
	if w.tradeOf(a) != nil || w.tradeOf(b) != nil {
		t.Fatal("uzaklaşınca takas kapanmalı")
	}
	// Uzaktan istek atılamaz.
	w.handleTradeRequest(a, &pb.TradeRequest{TargetName: "Elif"})
	if _, ok := w.tradeInvites[b.char.ID]; ok {
		t.Fatal("uzaktaki oyuncuya istek gitmemeli")
	}
}

func TestTradeCancelOnLeave(t *testing.T) {
	w, a, b := tradePair(t)
	w.handleTradeCancel(b)
	if w.tradeOf(a) != nil {
		t.Fatal("iptal edince kapanmalı")
	}
	w.handleTradeRequest(a, &pb.TradeRequest{TargetId: b.ID})
	w.handleTradeInviteReply(b, &pb.TradeInviteReply{FromName: "Ayla", Accept: true})
	w.removePlayer(b, "test")
	if w.tradeOf(a) != nil {
		t.Fatal("oyundan çıkınca takas kapanmalı")
	}
}

func TestTradeCommand(t *testing.T) {
	if n, ok := isTradeCommand("/takas  Elif "); !ok || n != "Elif" {
		t.Fatalf("komut: %q %v", n, ok)
	}
	if _, ok := isTradeCommand("takas yapalım mı"); ok {
		t.Fatal("düz sohbet komut değil")
	}
}
