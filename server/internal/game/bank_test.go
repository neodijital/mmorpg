package game

import (
	"testing"

	"mmo/internal/pb"
)

func TestInventoryMove(t *testing.T) {
	w := testWorld()
	p, _ := join(t, w, 1, "Duzen", 100, 100)
	p.inv = NewInventory(30)
	p.inv.Slots[0] = Slot{ID: "kucuk_can_iksiri", Count: 5}
	p.inv.Slots[1] = Slot{ID: "gulyabani_pencesi", Count: 1}

	// Boş yuvaya taşı (birinci satırdan en alta).
	w.handleInvMove(p, &pb.InventoryMoveRequest{From: 0, To: 29})
	if p.inv.Slots[0].ID != "" || p.inv.Slots[29].Count != 5 {
		t.Fatalf("eşya en alt yuvaya taşınmalı: %+v", p.inv.Slots)
	}
	// Dolu yuvaya bırakınca yer değiştirir.
	w.handleInvMove(p, &pb.InventoryMoveRequest{From: 1, To: 29})
	if p.inv.Slots[29].ID != "gulyabani_pencesi" || p.inv.Slots[1].ID != "kucuk_can_iksiri" {
		t.Fatalf("yer değiştirmeli: %+v %+v", p.inv.Slots[1], p.inv.Slots[29])
	}
	// Aynı eşyanın yığınları birleşir.
	p.inv.Slots[2] = Slot{ID: "kucuk_can_iksiri", Count: 3}
	w.handleInvMove(p, &pb.InventoryMoveRequest{From: 2, To: 1})
	if p.inv.Slots[1].Count != 8 || p.inv.Slots[2].ID != "" {
		t.Fatalf("yığınlar birleşmeli: %+v %+v", p.inv.Slots[1], p.inv.Slots[2])
	}
	// Geçersiz yuva hiçbir şeyi bozmaz.
	w.handleInvMove(p, &pb.InventoryMoveRequest{From: 99, To: 0})
	w.handleInvMove(p, &pb.InventoryMoveRequest{From: 1, To: 300})
	if p.inv.Count("kucuk_can_iksiri") != 8 || p.inv.Count("gulyabani_pencesi") != 1 {
		t.Fatal("eşya kaybolmamalı ya da çoğalmamalı")
	}
}

func TestInventoryDelete(t *testing.T) {
	w := testWorld()
	p, _ := join(t, w, 1, "Silen", 100, 100)
	p.inv = NewInventory(30)
	p.inv.Slots[0] = Slot{ID: "kucuk_can_iksiri", Count: 5}
	p.inv.Slots[1] = Slot{ID: "gulyabani_pencesi", Count: 1, Plus: 3}

	// Yığının bir kısmı.
	w.handleInvDelete(p, &pb.InventoryDeleteRequest{Slot: 0, Count: 2})
	if p.inv.Slots[0].Count != 3 {
		t.Fatalf("2 adet silinmeli: %+v", p.inv.Slots[0])
	}
	// count 0: bütün yığın.
	w.handleInvDelete(p, &pb.InventoryDeleteRequest{Slot: 0})
	if p.inv.Slots[0].ID != "" {
		t.Fatalf("yığın tümden silinmeli: %+v", p.inv.Slots[0])
	}
	// Boş ya da geçersiz yuva hiçbir şeyi bozmaz.
	w.handleInvDelete(p, &pb.InventoryDeleteRequest{Slot: 0})
	w.handleInvDelete(p, &pb.InventoryDeleteRequest{Slot: -1})
	w.handleInvDelete(p, &pb.InventoryDeleteRequest{Slot: 300})
	if p.inv.Count("gulyabani_pencesi") != 1 {
		t.Fatal("başka eşyaya dokunulmamalı")
	}
	// Takasa konmuş eşya silinmez.
	tr := &Trade{chars: [2]int64{p.char.ID, 999}}
	tr.offers[0] = []tradeOffer{{slot: 1, id: "gulyabani_pencesi", count: 1, plus: 3}}
	w.trades[p.char.ID] = tr
	w.handleInvDelete(p, &pb.InventoryDeleteRequest{Slot: 1})
	if p.inv.Count("gulyabani_pencesi") != 1 {
		t.Fatal("takastaki eşya silinmemeli")
	}
	delete(w.trades, p.char.ID)
	w.handleInvDelete(p, &pb.InventoryDeleteRequest{Slot: 1})
	if p.inv.Slots[1].ID != "" {
		t.Fatal("takas bitince silinebilmeli")
	}
}

func TestSharedBank(t *testing.T) {
	w := testWorld()
	bk := w.data.Genel.Sehir.Bankaci
	a, ca := join(t, w, 1, "Birinci", bk.X+1, bk.Z)
	a.inv = NewInventory(30)
	a.inv.Slots[3] = Slot{ID: "gulyabani_pencesi", Count: 1, Plus: 4}
	a.inv.Slots[4] = Slot{ID: "kucuk_can_iksiri", Count: 10}

	w.handleBankOpen(a)
	for ca.next(t).GetBankState() == nil {
	}
	w.handleBankDeposit(a, &pb.BankDepositRequest{Slot: 3, To: -1})
	w.handleBankDeposit(a, &pb.BankDepositRequest{Slot: 4, Count: 4, To: 10})
	b := w.banks[a.char.AccountID]
	if b == nil || b.Count("gulyabani_pencesi") != 1 || b.Slots[0].Plus != 4 || b.Slots[10].Count != 4 {
		t.Fatalf("bankaya konmalı: %+v", b)
	}
	if a.inv.Count("gulyabani_pencesi") != 0 || a.inv.Count("kucuk_can_iksiri") != 6 {
		t.Fatal("çantadan çıkmalı")
	}
	// Bankada yer değiştirme.
	w.handleBankMove(a, &pb.BankMoveRequest{From: 10, To: 59})
	if b.Slots[59].Count != 4 || b.Slots[10].ID != "" {
		t.Fatal("bankada taşınmalı")
	}

	// Aynı hesabın başka karakteri girer: aynı bankayı görür.
	tc := newTestClient(t)
	ch := a.char
	other := *ch
	other.ID, other.Name = ch.ID+100, "Ikinci"
	other.X, other.Z = bk.X-1, bk.Z
	e := evJoin{conn: tc.conn, char: &other, reply: nil}
	e.ticket.AccountID, e.ticket.CharacterID = ch.AccountID, other.ID
	res := w.join(e)
	c2 := res.player
	if c2 == nil || w.players[a.ID] != nil {
		t.Fatal("ikinci karakter girmeli, ilki çıkmalı")
	}
	c2.inv = NewInventory(30)
	w.handleBankWithdraw(c2, &pb.BankWithdrawRequest{Slot: 0, To: 7})
	if c2.inv.Slots[7].ID != "gulyabani_pencesi" || c2.inv.Slots[7].Plus != 4 || b.Count("gulyabani_pencesi") != 0 {
		t.Fatalf("diğer karakter bankadaki eşyayı artısıyla almalı: %+v", c2.inv.Slots[7])
	}

	// Bankacı'dan uzakta banka kullanılmaz.
	w.teleport(c2, bk.X+50, bk.Z)
	w.handleBankWithdraw(c2, &pb.BankWithdrawRequest{Slot: 59, To: -1})
	if b.Slots[59].Count != 4 {
		t.Fatal("uzaktan bankadan alınmamalı")
	}
}
