package game

import (
	"bytes"
	"log/slog"
	"sort"
	"strings"
	"testing"
	"time"

	"mmo/internal/pb"
)

// trustTrader, oyuncuyu güven şartını (seviye 20, 10 saat oyun) ve istemci sürümünü karşılar hâle getirir.
func trustTrader(p *Player) {
	p.Level = 20
	p.clientVer = tradeMinClient
	p.char.PlaySeconds = 11 * 3600
}

// tradePair: iki oyuncu yan yana, çantaları boş, Gold'ları belli; A istek atar, B kabul eder.
func tradePair(t *testing.T) (*World, *Player, *Player) {
	t.Helper()
	w := testWorld()
	a, _ := join(t, w, 1, "Ayla", 100, 100)
	b, _ := joinFaction(t, w, 2, "Elif", 2, 103, 100) // başka ırk da takas yapabilir
	for _, p := range []*Player{a, b} {
		p.inv = NewInventory(len(p.inv.Slots))
		p.gold = 1000
		trustTrader(p)
	}
	w.handleTradeRequest(a, &pb.TradeRequest{TargetId: b.ID})
	w.handleTradeInviteReply(b, &pb.TradeInviteReply{FromName: "Ayla", Accept: true})
	if w.tradeOf(a) == nil || w.tradeOf(a) != w.tradeOf(b) {
		t.Fatal("takas açılmalı")
	}
	return w, a, b
}

// acceptTrade: p karşı teklife baktıktan sonra (tradeLookTime geçmiş) kabul eder.
func acceptTrade(w *World, p *Player) {
	if tr := w.tradeOf(p); tr != nil {
		tr.changed = [2]time.Time{}
	}
	w.handleTradeAccept(p, &pb.TradeAccept{Accept: true})
}

// Karşı taraf tam kabul edilirken eşyasını çekerse, eski teklife bakıp basılan kabul sayılmaz.
func TestTradeAcceptWaitsAfterChange(t *testing.T) {
	w, a, b := tradePair(t)
	a.inv.Add(w.data, "tepegoz_migferi", 1)
	w.handleTradeOffer(b, &pb.TradeSetOffer{Gold: 500})
	w.handleTradeOffer(a, &pb.TradeSetOffer{Items: []*pb.TradeOfferItem{{Slot: 0}}})
	w.tradeOf(a).changed = [2]time.Time{}
	w.handleTradeOffer(a, &pb.TradeSetOffer{}) // miğferi çeker ve hemen kabul eder
	w.handleTradeAccept(a, &pb.TradeAccept{Accept: true})
	w.handleTradeAccept(b, &pb.TradeAccept{Accept: true}) // B miğferi gördüğü için basmıştı
	if tr := w.tradeOf(b); tr == nil || tr.accepted[1] || b.gold != 1000 {
		t.Fatal("yeni değişen teklif hemen kabul edilmemeli")
	}
	acceptTrade(w, b) // baktı, yine de istiyor
	if w.tradeOf(b) != nil || b.gold != 500 {
		t.Fatal("bekleyince takas olmalı")
	}
}

func TestTradeSwap(t *testing.T) {
	w, a, b := tradePair(t)
	a.inv.Slots[3] = Slot{ID: "tepegoz_baltasi", Count: 1, Plus: 7}
	a.inv.Add(w.data, "kucuk_can_iksiri", 50)
	potSlot := 0
	b.inv.Add(w.data, "tepegoz_migferi", 1)

	w.handleTradeOffer(a, &pb.TradeSetOffer{Items: []*pb.TradeOfferItem{{Slot: 3}, {Slot: int32(potSlot), Count: 20}}, Gold: 300})
	w.handleTradeOffer(b, &pb.TradeSetOffer{Items: []*pb.TradeOfferItem{{Slot: 0}}, Gold: 50})
	acceptTrade(w, a)
	if w.tradeOf(a) == nil {
		t.Fatal("tek taraf kabul edince takas bitmemeli")
	}
	acceptTrade(w, b)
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
	acceptTrade(w, b)
	// A son anda teklifi değiştirir: B'nin kabulü düşmeli, takas olmamalı.
	w.handleTradeOffer(a, &pb.TradeSetOffer{})
	acceptTrade(w, a)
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
	acceptTrade(w, a)
	acceptTrade(w, b)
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
	acceptTrade(w, a)
	acceptTrade(w, b)
	if a.inv.Count("tepegoz_migferi") != 1 || b.inv.Count("tepegoz_migferi") != 0 || w.tradeOf(a) == nil {
		t.Fatal("çanta doluyken hiçbir şey değişmemeli")
	}
	// B de bir yüzük verirse yer açılır ve takas olur.
	w.handleTradeOffer(b, &pb.TradeSetOffer{Items: []*pb.TradeOfferItem{{Slot: 4}}})
	acceptTrade(w, a)
	acceptTrade(w, b)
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

// Telefonun ağı sessizce ölüp oyuncu geri dönünce: arada değişen teklifi görmemiştir, takas eski hâliyle sürmemeli.
func TestTradeCancelsOnReconnect(t *testing.T) {
	w, a, b := tradePair(t)
	w.handleTradeOffer(b, &pb.TradeSetOffer{Gold: 500})
	c := newTestClient(t)
	if res := w.resume(evResume{conn: c.conn, token: a.resumeToken}); res.player != a {
		t.Fatal("devam başarısız")
	}
	if w.tradeOf(a) != nil || w.tradeOf(b) != nil {
		t.Fatal("yeniden bağlanınca takas kapanmalı")
	}
	if st := c.next(t).GetTradeState(); st == nil || st.Open || st.Message == "" {
		t.Fatalf("dönen oyuncuya takasın kapandığı bildirilmeli: %v", st)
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

// ---- Güven şartı (genel.yaml → takas.guven) ----

func TestTradeConfigValues(t *testing.T) {
	cfg := testWorld().tradeCfg()
	if cfg.Guven.EnAzSeviye != 20 || cfg.Guven.EnAzOyunSaati != 10 || cfg.BuyukTakasGold != 1000000 || cfg.BuyukTakasArti != 7 {
		t.Fatalf("genel.yaml → takas değerleri beklenen değil: %+v", cfg)
	}
}

func TestTradeLevelGate(t *testing.T) {
	w := testWorld()
	a, _ := join(t, w, 1, "Ayla", 100, 100)
	b, _ := join(t, w, 2, "Elif", 103, 100)
	trustTrader(a)
	trustTrader(b)
	b.Level = 19
	// 20 altına istek gidemez.
	w.handleTradeRequest(a, &pb.TradeRequest{TargetId: b.ID})
	if _, ok := w.tradeInvites[b.char.ID]; ok {
		t.Fatal("19. seviyeye takas isteği gitmemeli")
	}
	// 20 altı istek gönderemez.
	w.handleTradeRequest(b, &pb.TradeRequest{TargetId: a.ID})
	if _, ok := w.tradeInvites[a.char.ID]; ok {
		t.Fatal("19. seviye takas isteği gönderememeli")
	}
	// İstek gittikten sonra seviyesi düşük kalan kabul edemez (ör. istek anında uygundu, sonra değişti).
	b.Level = 20
	w.handleTradeRequest(a, &pb.TradeRequest{TargetId: b.ID})
	b.Level = 19
	w.handleTradeInviteReply(b, &pb.TradeInviteReply{FromName: "Ayla", Accept: true})
	if w.tradeOf(b) != nil {
		t.Fatal("19. seviye takas penceresi açamamalı")
	}
	// 20. seviyede açılır.
	b.Level = 20
	w.handleTradeRequest(a, &pb.TradeRequest{TargetId: b.ID})
	w.handleTradeInviteReply(b, &pb.TradeInviteReply{FromName: "Ayla", Accept: true})
	if w.tradeOf(b) == nil {
		t.Fatal("20. seviyede takas açılmalı")
	}
}

func TestTradeOldClientBlocked(t *testing.T) {
	w := testWorld()
	a, _ := join(t, w, 1, "Ayla", 100, 100)
	b, _ := join(t, w, 2, "Elif", 103, 100)
	trustTrader(a)
	trustTrader(b)
	b.clientVer = tradeMinClient - 1
	w.handleTradeRequest(a, &pb.TradeRequest{TargetId: b.ID})
	if _, ok := w.tradeInvites[b.char.ID]; ok {
		t.Fatal("güncellenmemiş istemciye takas isteği gitmemeli")
	}
}

func TestTradeGoldNeedsPlayTime(t *testing.T) {
	w, a, b := tradePair(t)
	b.char.PlaySeconds = 3 * 3600 // 10 saati doldurmamış
	b.inv.Add(w.data, "tepegoz_migferi", 1)

	// Gold koyamaz, eşya koyabilir.
	w.handleTradeOffer(b, &pb.TradeSetOffer{Gold: 100})
	if w.tradeOf(b).gold[1] != 0 {
		t.Fatal("10 saati dolmamış oyuncu Gold koyamamalı")
	}
	if w.goldLock(b) == "" || !strings.Contains(w.goldLock(b), "10 saat") || !strings.Contains(w.goldLock(b), "3.0 saat") {
		t.Fatalf("pencerede neden yazmalı: %q", w.goldLock(b))
	}
	if w.goldLock(a) != "" {
		t.Fatal("şartı karşılayanın Gold kilidi olmamalı")
	}
	w.handleTradeOffer(b, &pb.TradeSetOffer{Items: []*pb.TradeOfferItem{{Slot: 0}}})
	if len(w.tradeOf(b).offers[1]) != 1 {
		t.Fatal("eşya koyabilmeli")
	}

	// Karşı taraf Gold koyarsa kabul edemez (Gold içeren takası yapamaz).
	w.handleTradeOffer(a, &pb.TradeSetOffer{Gold: 500})
	acceptTrade(w, a)
	acceptTrade(w, b)
	if w.tradeOf(b) == nil || w.tradeOf(b).accepted[1] || b.gold != 1000 || a.gold != 1000 {
		t.Fatal("Gold içeren takası kabul edememeli, hiçbir şey değişmemeli")
	}

	// Gold çıkınca eşya takası olur.
	w.handleTradeOffer(a, &pb.TradeSetOffer{})
	acceptTrade(w, a)
	acceptTrade(w, b)
	if w.tradeOf(b) != nil || a.inv.Count("tepegoz_migferi") != 1 {
		t.Fatal("Gold'suz eşya takası olmalı")
	}
}

func TestTradeGoldAfterPlayTime(t *testing.T) {
	w, a, b := tradePair(t)
	b.char.PlaySeconds = 10*3600 - 5
	b.playMark = time.Now().Add(-10 * time.Second) // bu oturumda 10 sn daha oynadı → 10 saat doldu
	if w.goldLock(b) != "" {
		t.Fatal("oturum süresi de sayılmalı")
	}
	w.handleTradeOffer(b, &pb.TradeSetOffer{Gold: 400})
	acceptTrade(w, a)
	acceptTrade(w, b)
	if a.gold != 1400 || b.gold != 600 {
		t.Fatalf("şartı karşılayan Gold verebilmeli: a=%d b=%d", a.gold, b.gold)
	}
}

func TestPlayTimeFlush(t *testing.T) {
	w := testWorld()
	p, _ := join(t, w, 1, "Ayla", 100, 100)
	p.char.PlaySeconds = 100
	p.playMark = time.Now().Add(-90*time.Second - 400*time.Millisecond)
	c := w.snapshot(p)
	if c.PlaySeconds != 190 || p.char.PlaySeconds != 190 {
		t.Fatalf("kayıtta oturum süresi eklenmeli: %d", c.PlaySeconds)
	}
	// İkinci kayıt aynı süreyi yeniden eklememeli.
	if c2 := w.snapshot(p); c2.PlaySeconds != 190 {
		t.Fatalf("süre iki kez eklenmemeli: %d", c2.PlaySeconds)
	}
}

func TestTradeStateCarriesGoldLock(t *testing.T) {
	w, _, b := tradePair(t)
	b.char.PlaySeconds = 0
	st := &pb.TradeState{GoldLock: w.goldLock(b)}
	if st.GoldLock == "" {
		t.Fatal("TradeState.gold_lock dolu gitmeli")
	}
}

// ---- Büyük takas logu ----

// plainWeapon: nadir ya da unique olmayan bir silah (artı ölçütünü tek başına denemek için).
func plainWeapon(w *World) string {
	var ids []string
	for id, it := range w.data.Items {
		if it.IsWeapon() && !it.Nadir && !it.Unique {
			ids = append(ids, id)
		}
	}
	sort.Strings(ids)
	return ids[0]
}

func captureLog(w *World) *bytes.Buffer {
	var buf bytes.Buffer
	w.log = slog.New(slog.NewTextHandler(&buf, nil))
	return &buf
}

func TestBigTradeLog(t *testing.T) {
	cases := []struct {
		name  string
		setup func(w *World, a, b *Player)
		big   bool
	}{
		{"küçük Gold", func(w *World, a, b *Player) {
			a.gold = 2000000
			w.handleTradeOffer(a, &pb.TradeSetOffer{Gold: 999999})
		}, false},
		{"eşikte Gold", func(w *World, a, b *Player) {
			a.gold = 2000000
			w.handleTradeOffer(a, &pb.TradeSetOffer{Gold: 1000000})
		}, true},
		{"+6 eşya", func(w *World, a, b *Player) {
			a.inv.Slots[0] = Slot{ID: plainWeapon(w), Count: 1, Plus: 6}
			w.handleTradeOffer(a, &pb.TradeSetOffer{Items: []*pb.TradeOfferItem{{Slot: 0}}})
		}, false},
		{"+7 eşya", func(w *World, a, b *Player) {
			b.inv.Slots[0] = Slot{ID: plainWeapon(w), Count: 1, Plus: 7}
			w.handleTradeOffer(b, &pb.TradeSetOffer{Items: []*pb.TradeOfferItem{{Slot: 0}}})
		}, true},
		{"nadir eşya", func(w *World, a, b *Player) {
			var ids []string
			for id, it := range w.data.Items {
				if it.Nadir && !it.Unique {
					ids = append(ids, id)
				}
			}
			sort.Strings(ids)
			a.inv.Slots[0] = Slot{ID: ids[0], Count: 1}
			w.handleTradeOffer(a, &pb.TradeSetOffer{Items: []*pb.TradeOfferItem{{Slot: 0}}})
		}, true},
	}
	for _, c := range cases {
		t.Run(c.name, func(t *testing.T) {
			w, a, b := tradePair(t)
			a.char.AccountCreatedAt = time.Now().Add(-49 * time.Hour)
			buf := captureLog(w)
			c.setup(w, a, b)
			acceptTrade(w, a)
			acceptTrade(w, b)
			if w.tradeOf(a) != nil {
				t.Fatal("takas tamamlanmalı")
			}
			out := buf.String()
			if got := strings.Contains(out, "BÜYÜK TAKAS"); got != c.big {
				t.Fatalf("BÜYÜK TAKAS satırı %v olmalı:\n%s", c.big, out)
			}
			if c.big && (!strings.Contains(out, "a=Ayla") || !strings.Contains(out, "b=Elif") || !strings.Contains(out, "a_hesap_yasi_gun=2")) {
				t.Fatalf("satırda iki karakter ve hesap yaşı olmalı:\n%s", out)
			}
		})
	}
}
