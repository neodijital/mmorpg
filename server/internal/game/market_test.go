package game

import (
	"fmt"
	"math"
	"strings"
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
	pz := w.data.Genel.Sehir.Hazinedar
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
	for q, want := range map[string]int{"GHOUL": 1, "ghoulfang": 1, "Fang": 1, "kılıç": 0} {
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
	if seller.gold != 950 { // %5 vergi; ilan verirken ücret kesilmez (satıcı 0 Gold'la ilan açabildi)
		t.Fatalf("satıcı %d almalı, %d aldı", 950, seller.gold)
	}
	w.handleMarketBuy(buyer, 1, &pb.MarketBuyRequest{ListingId: id})
	if buyer.gold != 4000 {
		t.Fatal("aynı ilan iki kez satılmamalı")
	}
}

func TestMarketOfflineSellerAndExpiry(t *testing.T) {
	w := testWorld()
	pz := w.data.Genel.Sehir.Hazinedar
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
	if op == nil || len(op.Deliveries) != 1 || op.Deliveries[0].Gold != 95 || op.Deliveries[0].CharacterID != 99 {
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
	p, _ := join(t, w, 1, "Satici", 100, 100) // şehirden uzak: pazar menüden her yerden açılır
	p.inv.Add(w.data, "kucuk_can_iksiri", 100)
	for i := 0; i < 12; i++ {
		w.handleMarketList(p, 1, &pb.MarketListRequest{Slot: slotOf(p, "kucuk_can_iksiri"), Count: 1, Price: 10})
	}
	if len(w.market) != w.data.Genel.Pazar.EnFazlaIlan {
		t.Fatalf("ilan sınırı: %d", len(w.market))
	}
}

func TestStallsInBazaar(t *testing.T) {
	w := testWorld()
	pa := w.data.Genel.Pazar.Alan
	seller, cs := join(t, w, 1, "Satıcı", 100, 100)
	buyer, _ := join(t, w, 2, "Alıcı", pa.X, pa.Z)
	buyer.gold = 10000
	seller.inv.Add(w.data, "kucuk_can_iksiri", 20)
	for i := 0; i < 2; i++ {
		w.handleMarketList(seller, 1, &pb.MarketListRequest{Slot: slotOf(seller, "kucuk_can_iksiri"), Count: 5, Price: 50})
	}
	st := w.stalls[seller.char.ID]
	if st == nil || st.HP != 2 || st.Kind != KindStall || st.Name != "Satıcı" {
		t.Fatalf("satıcının meydanda 2 ilanlı tezgâhı olmalı: %+v", st)
	}
	if !pa.Contains(st.X, st.Z) {
		t.Fatalf("tezgâh meydanın içinde olmalı: %.0f,%.0f", st.X, st.Z)
	}
	// Tabela
	w.handleStallTitle(seller, 3, &pb.StallTitleRequest{Title: "Ucuz iksir!"})
	if w.stalls[seller.char.ID].Title != "Ucuz iksir!" {
		t.Fatal("tabela tezgâhta görünmeli")
	}
	for {
		if r := cs.next(t).GetStallTitleResp(); r != nil {
			if r.Result != pb.ResultCode_OK || r.Title != "Ucuz iksir!" {
				t.Fatalf("tabela yanıtı: %v", r)
			}
			break
		}
	}
	// Satıcı oyundan çıksa da tezgâh durur.
	w.removePlayer(seller, "test")
	if w.stalls[1] == nil {
		t.Fatal("satıcı çıkınca tezgâh kalmalı")
	}
	// Tezgâha göre arama
	w.handleMarketSearch(buyer, 1, &pb.MarketSearchRequest{SellerName: "SATICI"})
	// Hepsini alınca tezgâh kalkar.
	for id := range w.market {
		w.handleMarketBuy(buyer, 1, &pb.MarketBuyRequest{ListingId: id})
	}
	if len(w.market) != 0 || w.stalls[1] != nil {
		t.Fatal("malı biten tezgâh kalkmalı")
	}
}

func TestStallSlots(t *testing.T) {
	w := testWorld()
	pa := w.data.Genel.Pazar.Alan
	slots := pa.Slots()
	if len(slots) < 20 {
		t.Fatalf("meydanda en az 20 tezgâh yeri olmalı, %d var", len(slots))
	}
	seen := map[[2]float32]bool{}
	for _, s := range slots {
		if !pa.Contains(s.X, s.Z) {
			t.Fatalf("yer meydanın dışında: %+v", s)
		}
		if d := s.X - pa.X; d > -pa.Yol/2 && d < pa.Yol/2 {
			t.Fatalf("yolun üstüne tezgâh konmamalı: %+v", s)
		}
		k := [2]float32{s.X, s.Z}
		if seen[k] {
			t.Fatalf("aynı yere iki tezgâh: %+v", s)
		}
		seen[k] = true
	}
	// Meydan dolarsa fazlası beklemeye alınır, yer açılınca gelir.
	now := time.Now()
	for i := 0; i <= len(slots); i++ {
		id := int64(1000 + i)
		w.market[id] = &store.Listing{ID: id, SellerCharID: id, SellerName: "S", ItemID: "kucuk_can_iksiri", Count: 1,
			Price: 10, CreatedAt: now, ExpiresAt: now.Add(time.Hour)}
	}
	w.syncAllStalls()
	if len(w.stalls) != len(slots) {
		t.Fatalf("tezgâh sayısı yer sayısını geçmemeli: %d", len(w.stalls))
	}
	var first int64 = -1
	for id := range w.stalls {
		first = id
		break
	}
	for lid, l := range w.market {
		if l.SellerCharID == first {
			delete(w.market, lid)
		}
	}
	w.syncStall(first)
	if len(w.stalls) != len(slots) {
		t.Fatal("boşalan yere bekleyen satıcı gelmeli")
	}
	// Tellal konuşur.
	for i := 0; i < 4; i++ {
		if w.tellalLine(now) == "" {
			t.Fatal("tellal boş konuşmamalı")
		}
	}
}

// Tezgâhın vitrini: en eski ilk 4 ilan gider, ilan değişince güncellenir.
func TestStallWares(t *testing.T) {
	w := testWorld()
	now := time.Now()
	items := []string{"kucuk_can_iksiri", "kucuk_mana_iksiri", "koruma_tilsimi", "kucuk_can_iksiri", "kucuk_mana_iksiri"}
	for i, it := range items {
		id := int64(10 + i)
		w.market[id] = &store.Listing{ID: id, SellerCharID: 7, SellerName: "S", ItemID: it, Count: i + 1, Plus: 0,
			Price: 10, CreatedAt: now, ExpiresAt: now.Add(time.Hour)}
	}
	w.syncStall(7)
	st := w.stalls[7]
	if st == nil {
		t.Fatal("tezgâh kurulmalı")
	}
	wares := st.info().StallWares
	if len(wares) != 4 || wares[0].ItemId != "kucuk_can_iksiri" || wares[2].ItemId != "koruma_tilsimi" || wares[3].Count != 4 {
		t.Fatalf("vitrin ilk 4 ilan olmalı: %v", wares)
	}
	oldID := st.ID
	delete(w.market, 10)
	w.syncStall(7)
	if st.ID == oldID || st.info().StallWares[0].ItemId != "kucuk_mana_iksiri" {
		t.Fatalf("ilan satılınca vitrin güncellenmeli: %v", st.info().StallWares)
	}
}

// Tabela, tezgâhın koordinatıyla Pazar sohbetinde duyurulur: yazılınca hemen, sonra aralıkla.
func TestStallAds(t *testing.T) {
	w := testWorld()
	w.data.Genel.Pazar.TabelaDuyuruDk = 5
	seller, cs := join(t, w, 1, "Satıcı", 100, 100)
	seller.inv.Add(w.data, "kucuk_can_iksiri", 5)
	w.handleMarketList(seller, 1, &pb.MarketListRequest{Slot: slotOf(seller, "kucuk_can_iksiri"), Count: 5, Price: 50})
	w.handleStallTitle(seller, 2, &pb.StallTitleRequest{Title: "Ucuz iksir!"})
	st := w.stalls[seller.char.ID]
	now := time.Now()
	ads := func(at time.Time) (out []string) {
		w.stallAds(at)
		for {
			var env *pb.Envelope
			select {
			case env = <-cs.in:
			case <-time.After(50 * time.Millisecond):
				return
			}
			if m := env.GetChatMsg(); m != nil && m.Channel == pb.ChatChannel_CHAT_TRADE && strings.Contains(m.Text, "tezgâhı:") {
				out = append(out, m.Text)
			}
		}
	}
	got := ads(now)
	want := fmt.Sprintf("Satıcı tezgâhı: \"Ucuz iksir!\" · %s (%d, %d)", w.data.Genel.Pazar.Alan.Ad, int(math.Round(float64(st.X))), int(math.Round(float64(st.Z))))
	if len(got) != 1 || got[0] != want {
		t.Fatalf("tabela hemen duyurulmalı: %q, beklenen %q", got, want)
	}
	if got := ads(now.Add(4 * time.Minute)); len(got) != 0 {
		t.Fatalf("5 dakika dolmadan tekrar duyurulmamalı: %q", got)
	}
	if got := ads(now.Add(5*time.Minute + time.Second)); len(got) != 1 {
		t.Fatalf("5 dakikada bir duyurulmalı: %q", got)
	}
}

// Satış vergisi genel.yaml'dan gelir (%5, 19.12.2026) ve aşağı yuvarlanır; ilan verirken ücret kesilmez.
func TestMarketTax(t *testing.T) {
	w := testWorld()
	pz := w.data.Genel.Pazar
	if pz.VergiYuzde != 5 {
		t.Fatalf("pazar vergisi %%5 olmalı, %d", pz.VergiYuzde)
	}
	for price, want := range map[int64]int64{1: 0, 19: 0, 20: 1, 100: 5, 1999: 99, 1_000_000: 50_000} {
		if got := marketTax(pz, price); got != want {
			t.Fatalf("%d Gold'luk satışta vergi %d olmalı, %d", price, want, got)
		}
	}
}

// Kısmi alım (0.113.0, Yavuz isteği 21.12.2026): 10 tanelik ilandan 3 tane; kalan 7 aynı tane fiyatıyla ilanda kalır.
// Fiyatı adede bölünmeyen eski ilan yalnız toptan satılır; 0 adet = hepsi (eski istemci).
func TestMarketPartialBuy(t *testing.T) {
	w := testWorld()
	pz := w.data.Genel.Sehir.Hazinedar
	buyer, _ := join(t, w, 2, "Alici", pz.X, pz.Z+1)
	buyer.gold = 1000
	have := buyer.inv.Count("kucuk_can_iksiri") // başlangıç çantası
	now := time.Now()
	w.market[5] = &store.Listing{ID: 5, SellerCharID: 99, SellerName: "Yok", ItemID: "kucuk_can_iksiri", Count: 10,
		Price: 120, CreatedAt: now, ExpiresAt: now.Add(time.Hour)}
	w.market[6] = &store.Listing{ID: 6, SellerCharID: 99, SellerName: "Yok", ItemID: "kucuk_mana_iksiri", Count: 3,
		Price: 100, CreatedAt: now, ExpiresAt: now.Add(time.Hour)}

	w.handleMarketBuy(buyer, 1, &pb.MarketBuyRequest{ListingId: 5, Count: 3})
	l := w.market[5]
	if buyer.gold != 964 || buyer.inv.Count("kucuk_can_iksiri") != have+3 || l == nil || l.Count != 7 || l.Price != 84 {
		t.Fatalf("3 tane 36 Gold'a alınmalı, 7 tane 84 Gold'a kalmalı: gold %d, ilan %+v", buyer.gold, l)
	}
	op := lastOp(t, w)
	if len(op.UpdateListings) != 1 || op.UpdateListings[0] != (store.ListingQty{ID: 5, Count: 7, Price: 84}) ||
		len(op.DeleteListings) != 0 || len(op.Sales) != 1 || op.Sales[0].Count != 3 || op.Sales[0].Price != 36 ||
		op.Sales[0].Tax != 1 || len(op.Deliveries) != 1 || op.Deliveries[0].Gold != 35 {
		t.Fatalf("kayıt: %+v", op)
	}
	w.handleMarketBuy(buyer, 1, &pb.MarketBuyRequest{ListingId: 5, Count: 8})
	if w.market[5].Count != 7 || buyer.gold != 964 {
		t.Fatal("ilandakinden çok alınamamalı")
	}
	w.handleMarketBuy(buyer, 1, &pb.MarketBuyRequest{ListingId: 6, Count: 1})
	if w.market[6] == nil || buyer.gold != 964 {
		t.Fatal("fiyatı adede bölünmeyen ilan parça parça satılmamalı")
	}
	w.handleMarketBuy(buyer, 1, &pb.MarketBuyRequest{ListingId: 6})
	if w.market[6] != nil || buyer.gold != 864 {
		t.Fatal("adetsiz istek ilanın hepsini almalı")
	}
	w.handleMarketBuy(buyer, 1, &pb.MarketBuyRequest{ListingId: 5, Count: 7})
	if w.market[5] != nil || buyer.gold != 780 || buyer.inv.Count("kucuk_can_iksiri") != have+10 {
		t.Fatalf("kalan 7 tane 84 Gold'a alınmalı ve ilan kapanmalı: gold %d", buyer.gold)
	}
}

// chatTexts, bağlantıya gelen sohbet satırlarını (verilen kanal) boşaltıp döndürür.
func chatTexts(c *testClient, ch pb.ChatChannel) (out []string) {
	for {
		select {
		case env := <-c.in:
			if m := env.GetChatMsg(); m != nil && m.Channel == ch {
				out = append(out, m.Text)
			}
		case <-time.After(50 * time.Millisecond):
			return
		}
	}
}

// Tabela eskiyince silinir: adı geçen mal satıştan kalkınca ya da son ilan bitince (Yavuz bildirimi, 22.12.2026).
func TestStallTitleCleared(t *testing.T) {
	setup := func(title string) (*World, *Player) {
		w := testWorld()
		p, _ := join(t, w, 1, "Satıcı", 100, 100)
		now := time.Now()
		for id, it := range map[int64]string{10: "gumus_pullu_cizme", 11: "kucuk_can_iksiri"} {
			w.market[id] = &store.Listing{ID: id, SellerCharID: p.char.ID, SellerName: "Satıcı", ItemID: it, Count: 1,
				Price: 10, CreatedAt: now, ExpiresAt: now.Add(time.Hour)}
		}
		w.handleStallTitle(p, 1, &pb.StallTitleRequest{Title: title})
		return w, p
	}
	// Adı geçen mal (kademesi yazılmadan) kalkınca silinir, veritabanına da yazılır.
	w, p := setup("Pullu Çizme Satışta")
	w.handleMarketCancel(p, 2, &pb.MarketCancelRequest{ListingId: 10})
	if st := w.stalls[p.char.ID]; st == nil || st.title != "" {
		t.Fatalf("tezgâh kalmalı, tabelası silinmeli: %+v", st)
	}
	if op := lastOp(t, w); len(op.StallTitles) != 1 || op.StallTitles[0].Title != "" {
		t.Fatalf("silinen tabela kaydedilmeli: %+v", op)
	}
	// Başka mal kalkınca durur; son ilan da bitince silinir, yeni tezgâhta eski yazı çıkmaz.
	w, p = setup("Pullu Çizme Satışta")
	w.handleMarketCancel(p, 2, &pb.MarketCancelRequest{ListingId: 11})
	if w.stalls[p.char.ID].title == "" {
		t.Fatal("adı geçen mal satıştayken tabela durmalı")
	}
	w, p = setup("Ucuz mallar!")
	w.handleMarketCancel(p, 2, &pb.MarketCancelRequest{ListingId: 10})
	if w.stalls[p.char.ID].title == "" {
		t.Fatal("mal adı geçmeyen tabela ilan kaldıkça durmalı")
	}
	w.market[11].ExpiresAt = time.Now().Add(-time.Second)
	w.expireListings(time.Now())
	if w.stalls[p.char.ID] != nil || w.sellerInfo[p.char.ID].Title != "" {
		t.Fatal("son ilan bitince tezgâh ve tabela kalkmalı")
	}
}

// Pazar kanalını yalnız pazarın haritasındakiler okur ve yazar.
func TestTradeChatOnlyMarketMap(t *testing.T) {
	w := testWorld()
	a := w.data.Genel.Pazar.Alan
	var ox, oz float32
	for _, h := range w.data.Maps {
		if h != w.marketMap() {
			ox, oz = h.Entry()
			break
		}
	}
	in, ci := join(t, w, 1, "Icerde", a.X, a.Z)
	out, co := join(t, w, 2, "Disarda", a.X, a.Z)
	out.X, out.Z = ox, oz
	if w.onMarketMap(out) {
		t.Fatal("deneme oyuncusu başka haritada olmalı")
	}
	w.handleChat(in, &pb.ChatSend{Channel: pb.ChatChannel_CHAT_TRADE, Text: "SAT kılıç"})
	w.tradeChat(a.Ad, "duyuru", "")
	if got := chatTexts(ci, pb.ChatChannel_CHAT_TRADE); len(got) != 2 {
		t.Fatalf("pazarın haritasında iki satır görünmeli: %q", got)
	}
	if got := chatTexts(co, pb.ChatChannel_CHAT_TRADE); len(got) != 0 {
		t.Fatalf("başka haritada görünmemeli: %q", got)
	}
	w.handleChat(out, &pb.ChatSend{Channel: pb.ChatChannel_CHAT_TRADE, Text: "AL iksir"})
	if got := chatTexts(co, pb.ChatChannel_CHAT_SYSTEM); len(got) != 1 {
		t.Fatalf("yazan uyarılmalı: %q", got)
	}
	if got := chatTexts(ci, pb.ChatChannel_CHAT_TRADE); len(got) != 0 {
		t.Fatalf("başka haritadan yazılan iletilmemeli: %q", got)
	}
}

// Mağazadan alınan süreli binek kullanılmadan pazara konur (Yavuz, 26.12.2026).
func TestMarketTimedItem(t *testing.T) {
	w := testWorld()
	pz := w.data.Genel.Sehir.Hazinedar
	seller, _ := join(t, w, 1, "Satici", pz.X+1, pz.Z)
	seller.inv.Add(w.data, "doru_at_30", 1)
	w.handleMarketList(seller, 7, &pb.MarketListRequest{Slot: slotOf(seller, "doru_at_30"), Count: 1, Price: 1000})
	if len(w.market) != 1 || seller.inv.Count("doru_at_30") != 0 {
		t.Fatal("süreli binek pazara konabilmeli")
	}
}
