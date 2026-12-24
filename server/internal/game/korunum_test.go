package game

import (
	"fmt"
	"math/rand/v2"
	"testing"
	"time"

	"google.golang.org/protobuf/proto"

	"mmo/internal/pb"
)

// Rastgele banka, pazar, posta, takas ve çanta işlemleri: hiçbir sırada eşya çoğalmaz ya da kaybolmaz, Gold artmaz
// (vergi ve posta ücreti azaltır).
func TestItemsAndGoldConserved(t *testing.T) {
	for seed := uint64(1); seed <= 6; seed++ {
		t.Run(fmt.Sprint(seed), func(t *testing.T) { conserveRun(t, rand.New(rand.NewPCG(seed, 7)), 6000) })
	}
}

func conserveRun(t *testing.T, r *rand.Rand, steps int) {
	w := testWorld()
	sehir := &w.data.Genel.Sehir
	sehir.Hazinedar = sehir.Bankaci // hepsi aynı yerden yapılabilsin
	bk := sehir.Bankaci
	kinds := []string{"kucuk_can_iksiri", "tepegoz_baltasi", "gulyabani_pencesi", "deri_kemer", "kucuk_mana_iksiri"}
	var ps []*Player
	for i := int64(1); i <= 4; i++ {
		p, _ := join(t, w, i, fmt.Sprintf("Oyuncu%c", 'A'+i), bk.X+float32(i)*0.5, bk.Z)
		trustTrader(p)
		p.clientVer = 200
		p.inv = NewInventory(12)
		p.gold = 200_000
		for k := 0; k < 7; k++ {
			id := kinds[r.IntN(len(kinds))]
			if w.data.Items[id].Yigin > 1 {
				p.inv.Add(w.data, id, 1+r.IntN(40))
			} else {
				p.inv.AddPlus(w.data, id, 1, r.IntN(4))
			}
		}
		ps = append(ps, p)
	}
	total := func() (map[string]int, int64) {
		m, gold := map[string]int{}, int64(0)
		add := func(id string, plus, n int) {
			if id != "" {
				m[fmt.Sprintf("%s+%d", id, plus)] += n
			}
		}
		for _, p := range ps {
			gold += p.gold
			for _, s := range p.inv.Slots {
				add(s.ID, s.Plus, s.Count)
			}
		}
		for _, b := range w.banks {
			for _, s := range b.Slots {
				add(s.ID, s.Plus, s.Count)
			}
		}
		for _, l := range w.market {
			add(l.ItemID, l.Plus, l.Count)
		}
		for _, box := range w.mail {
			for _, m := range box {
				gold += m.Gold
				for _, it := range m.Items {
					add(it.ID, it.Plus, it.Count)
				}
			}
		}
		return m, gold
	}
	want, gold := total()
	done := map[string]int{}
	slot := func() int32 { return int32(r.IntN(14)) - 1 }
	count := func() int32 { return []int32{0, 1, 2, 5, 20, 99, -3}[r.IntN(7)] }
	for i := 0; i < steps; i++ {
		p, o := ps[r.IntN(len(ps))], ps[r.IntN(len(ps))]
		var msg proto.Message
		before := w.nextListingID + w.nextMailID
		switch r.IntN(14) {
		case 0:
			m := &pb.BankDepositRequest{Slot: slot(), Count: count(), To: slot()}
			msg = m
			w.handleBankDeposit(p, m)
		case 1:
			m := &pb.BankWithdrawRequest{Slot: slot(), Count: count(), To: slot()}
			msg = m
			w.handleBankWithdraw(p, m)
		case 2:
			m := &pb.BankMoveRequest{From: slot(), To: slot()}
			msg = m
			w.handleBankMove(p, m)
		case 3:
			m := &pb.InventoryMoveRequest{From: slot(), To: slot()}
			msg = m
			w.handleInvMove(p, m)
		case 4:
			m := &pb.MarketListRequest{Slot: slot(), Count: count(), Price: int64(1 + r.IntN(5000))}
			msg = m
			w.handleMarketList(p, 1, m)
		case 5, 6:
			for id := range w.market {
				if r.IntN(2) == 0 {
					m := &pb.MarketBuyRequest{ListingId: id, Count: count()}
					msg = m
					w.handleMarketBuy(p, 1, m)
				} else {
					m := &pb.MarketCancelRequest{ListingId: id}
					msg = m
					w.handleMarketCancel(p, 1, m)
				}
				break
			}
		case 7:
			m := &pb.MailSendRequest{To: o.Name, Subject: "x", Gold: int64(r.IntN(2000)) * int64(r.IntN(2)),
				Items: []*pb.MailAttach{{Slot: slot(), Count: count()}, {Slot: slot(), Count: count()}}[:r.IntN(3)]}
			msg = m
			w.handleMailSend(p, m)
		case 8, 9:
			if box := w.mail[p.char.ID]; len(box) > 0 {
				m := &pb.MailTakeRequest{Id: box[r.IntN(len(box))].ID, Index: int32(r.IntN(3)) - 1, All: r.IntN(2) == 0}
				msg = m
				w.handleMailTake(p, m)
				if r.IntN(3) == 0 {
					w.handleMailDelete(p, &pb.MailDeleteRequest{Id: m.Id})
				}
			}
		case 10:
			if p != o {
				w.handleTradeRequest(p, &pb.TradeRequest{TargetId: o.ID})
				w.handleTradeInviteReply(o, &pb.TradeInviteReply{FromName: p.Name, Accept: true})
				msg = &pb.TradeRequest{TargetId: o.ID}
			}
		case 11:
			m := &pb.TradeSetOffer{Gold: int64(r.IntN(3000)), Items: []*pb.TradeOfferItem{{Slot: slot(), Count: count()}, {Slot: slot(), Count: count()}}[:r.IntN(3)]}
			msg = m
			w.handleTradeOffer(p, m)
		case 12:
			if tr := w.tradeOf(p); tr != nil {
				msg = &pb.TradeAccept{Accept: true}
				for _, q := range ps {
					if w.tradeOf(q) == tr {
						acceptTrade(w, q)
					}
				}
			}
		case 13:
			now := time.Now()
			switch r.IntN(20) {
			case 0:
				w.expireListings(now.Add(1000 * time.Hour))
				msg = &pb.MarketSearchRequest{}
			case 1:
				w.expireMail(now.Add(10000 * time.Hour))
				msg = &pb.MailListRequest{}
			case 2:
				w.handleTradeCancel(p)
			}
		}
		if msg == nil {
			continue
		}
		if w.nextListingID+w.nextMailID != before {
			done[string(msg.ProtoReflect().Descriptor().Name())]++
		}
		got, g := total()
		if g > gold {
			t.Fatalf("adım %d %T %v: Gold çoğaldı %d → %d", i, msg, msg, gold, g)
		}
		gold = g
		if len(got) != len(want) {
			t.Fatalf("adım %d %T %v: eşyalar değişti\n%v\n%v", i, msg, msg, want, got)
		}
		for k, n := range want {
			if got[k] != n {
				t.Fatalf("adım %d %T %v: %s %d iken %d oldu", i, msg, msg, k, n, got[k])
			}
		}
		// Hiçbir yuva boş adlı ya da sıfır adetli kalmaz.
		for _, q := range ps {
			for j, s := range q.inv.Slots {
				if (s.ID == "") != (s.Count == 0) || s.Count < 0 || s.ID != "" && s.Count > max(1, w.data.Items[s.ID].Yigin) {
					t.Fatalf("adım %d %T %v: bozuk yuva %d %+v", i, msg, msg, j, s)
				}
			}
			q.gold = max(q.gold, 0)
		}
	}
	if done["MarketListRequest"] < 20 || done["MailSendRequest"] < 20 {
		t.Fatalf("deneme çok az iş yaptı: %v", done)
	}
}
