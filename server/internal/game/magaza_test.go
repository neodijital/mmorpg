package game

import (
	"context"
	"errors"
	"strings"
	"testing"
	"time"

	"mmo/internal/magaza"
	"mmo/internal/pb"
	"mmo/internal/store"
)

// fakeStore: veritabanı yerine tek hesabın bakiyesi.
type fakeStore struct {
	balance int64
	next    int64
	spent   int
	before  func() // para düştükten sonra, cevap dönmeden (arada olanları denemek için)
	err     error
	receipt magaza.Receipt
}

func (f *fakeStore) StoreBalance(context.Context, int64) (int64, error) { return f.balance, f.err }

func (f *fakeStore) GrantStore(_ context.Context, _, n int64, _ string) (int64, error) {
	f.balance += n
	return f.balance, f.err
}

func (f *fakeStore) SpendStore(_ context.Context, _, price int64, _ string, ds []store.Delivery) (int64, []store.Delivery, error) {
	if f.err != nil {
		return 0, nil, f.err
	}
	if f.balance < price {
		return 0, nil, store.ErrStoreFunds
	}
	f.balance -= price
	f.spent++
	for i := range ds {
		f.next++
		ds[i].ID = f.next
	}
	if f.before != nil {
		f.before()
	}
	return f.balance, ds, nil
}

func (f *fakeStore) Buy(context.Context, int64, int64, string) (magaza.Receipt, error) {
	return f.receipt, f.err
}

func storeWorld(t *testing.T, balance int64) (*World, *Player, *testClient, *fakeStore) {
	t.Helper()
	w := testWorld()
	w.lookupSync = true
	shop := *w.data.Shop
	shop.Acik = true
	w.data.Shop = &shop
	f := &fakeStore{balance: balance}
	w.SetStoreDB(f)
	p, c := join(t, w, 1, "Ayse", 512, 512)
	p.needInit = false
	return w, p, c, f
}

func buy(t *testing.T, w *World, p *Player, c *testClient, id string) *pb.StoreBuyResponse {
	t.Helper()
	c.drain()
	w.handleStoreBuy(p, 9, &pb.StoreBuyRequest{ProductId: id, Price: w.data.Shop.ByKod[id].Fiyat})
	return storePacket(t, c, (*pb.Envelope).GetStoreBuyResp)
}

func storePacket[T comparable](t *testing.T, c *testClient, get func(*pb.Envelope) T) T {
	t.Helper()
	var none T
	env := findPacket(c, func(e *pb.Envelope) bool { return get(e) != none })
	if env == nil {
		t.Fatal("cevap gelmedi")
	}
	return get(env)
}

func TestStoreBuyItemsAndTimed(t *testing.T) {
	w, p, c, f := storeWorld(t, 1000)
	if r := buy(t, w, p, c, "can_sc_10"); r.Result != pb.ResultCode_OK || !r.BalanceKnown || r.Balance != 880 || p.inv.Count("can_sc") != 10 {
		t.Fatalf("10 Can SC gelmeli, bakiye 880 olmalı: %+v, %d", r, p.inv.Count("can_sc"))
	}
	if len(p.pendingNotes) != 0 {
		t.Fatalf("not hemen yazılmalı: %v", p.pendingNotes)
	}
	use := func(id string) {
		t.Helper()
		for i := range p.inv.Slots {
			if p.inv.Slots[i].ID == id {
				w.handleUseItem(p, &pb.UseItemRequest{Slot: int32(i)})
				return
			}
		}
		t.Fatal(id + " çantada yok")
	}
	now := time.Now()
	buy(t, w, p, c, "peri_30")
	if p.inv.Count("isik_perisi_30") != 1 || w.ownsCompanion(p, "peri") {
		t.Fatal("peri çantaya gelmeli, süresi kullanınca başlamalı")
	}
	use("isik_perisi_30")
	if d := w.timedUntil(p, timedComp, "peri", now).Sub(now); d < 720*time.Hour-time.Minute || d > 720*time.Hour+time.Minute {
		t.Fatalf("peri 30 gün olmalı: %v", d)
	}
	buy(t, w, p, c, "peri_30")
	use("isik_perisi_30")
	if d := w.timedUntil(p, timedComp, "peri", now).Sub(now); p.inv.Count("isik_perisi_30") != 0 || d < 1440*time.Hour-time.Minute || d > 1440*time.Hour+time.Minute {
		t.Fatalf("ikincisi üstüne eklenmeli: %v", d)
	}
	// Aynı teslimat sonraki girişte yeniden okunsa da ikinci kez verilmez.
	w.applyDeliveries(p, []store.Delivery{{ID: f.next, ItemID: "isik_perisi_30", Count: 1}})
	if n := p.inv.Count("isik_perisi_30"); n != 0 {
		t.Fatalf("aynı teslimat iki kez verildi: %d", n)
	}
	if r := buy(t, w, p, c, "peri_30"); r.Result == pb.ResultCode_OK || r.BalanceKnown || f.balance != 280 {
		t.Fatalf("para yetmeyince alınmamalı: %+v, %d", r, f.balance)
	}
	if r := buy(t, w, p, c, "warie_kaski_30"); r.Result == pb.ResultCode_OK {
		t.Fatalf("300'lük ürün 280 ile alınmamalı: %+v", r)
	}
	f.balance = 300
	if r := buy(t, w, p, c, "warie_kaski_30"); r.Result != pb.ResultCode_OK || p.inv.Count("warie_kaski_30") != 1 {
		t.Fatalf("kostüm gelmeli: %+v", r)
	}
}

func TestStoreRefusals(t *testing.T) {
	w, p, c, f := storeWorld(t, 5000)
	c.drain()
	w.handleStoreBuy(p, 1, &pb.StoreBuyRequest{ProductId: "can_sc_10", Price: 1})
	if r := storePacket(t, c, (*pb.Envelope).GetStoreBuyResp); r.Result == pb.ResultCode_OK || !strings.Contains(r.Message, "Fiyat") {
		t.Fatalf("eski fiyatla alınmamalı: %+v", r)
	}
	p.progress.Yardimcilar = []string{"peri"}
	if r := buy(t, w, p, c, "peri_30"); r.Result != pb.ResultCode_OK || p.inv.Count("isik_perisi_30") != 1 {
		t.Fatalf("kalıcısı olan da pazarda satmak için alabilmeli: %+v", r)
	}
	f.balance, f.spent = 5000, 0
	w.storeBusy[p.char.AccountID] = true
	if r := buy(t, w, p, c, "can_sc_10"); r.Result != pb.ResultCode_ERR_COOLDOWN {
		t.Fatalf("aynı anda iki alışveriş olmamalı: %+v", r)
	}
	delete(w.storeBusy, p.char.AccountID)
	for i := range p.inv.Slots {
		p.inv.Slots[i] = Slot{ID: "tepegoz_migferi", Count: 1}
	}
	if r := buy(t, w, p, c, "can_sc_10"); r.Result != pb.ResultCode_ERR_INVENTORY_FULL {
		t.Fatalf("dolu çantada alınmamalı: %+v", r)
	}
	if f.spent != 0 || f.balance != 5000 {
		t.Fatalf("hiçbirinde para düşmemeli: %d", f.balance)
	}
	// Çanta tam o sırada dolarsa ürün kaybolmaz, sonraki girişe kalır.
	p.inv.Slots[0] = Slot{}
	f.before = func() { p.inv.Slots[0] = Slot{ID: "tepegoz_migferi", Count: 1} }
	if r := buy(t, w, p, c, "can_sc_10"); r.Result != pb.ResultCode_OK || !strings.Contains(r.Message, "sığmadı") || w.delivered[f.next] {
		t.Fatalf("teslimat bekletilmeli: %+v", r)
	}
	f.before, f.err = nil, errors.New("bağlantı koptu")
	p.inv.Slots[0] = Slot{}
	if r := buy(t, w, p, c, "can_sc_10"); r.Result != pb.ResultCode_ERR_INTERNAL || w.storeBusy[p.char.AccountID] {
		t.Fatalf("hatadan sonra yeniden denenebilmeli: %+v", r)
	}
}

func TestStoreClosedOnlyGM(t *testing.T) {
	w, p, c, f := storeWorld(t, 0)
	w.data.Shop.Acik = false
	state := func() *pb.StoreState {
		c.drain()
		w.handleStoreInfo(p, 3)
		return storePacket(t, c, (*pb.Envelope).GetStoreState)
	}
	if st := state(); st.Enabled || len(st.Products) != 0 || st.Message == "" {
		t.Fatalf("kapalı mağaza ürün göstermemeli: %+v", st)
	}
	if w.handleGMCommand(p, "/elmas 500") || f.balance != 0 {
		t.Fatal("GM olmayan para ekleyememeli")
	}
	p.gm = true
	w.handleGMCommand(p, "/elmas 500")
	st := state()
	if !st.Enabled || st.PacksEnabled || st.Balance != 500 || len(st.Products) != len(w.data.Shop.Urunler) || st.AccountTag != magaza.AccountTag(p.char.AccountID) {
		t.Fatalf("GM kapalı mağazayı denemeli, gerçek satış kapalı kalmalı: %+v", st)
	}
	// Gerçek ödeme kapalı mağazada GM'e de işlenmez; telefon anahtarı saklasın.
	w.SetStorePay(f)
	c.drain()
	w.handleStorePurchase(p, 4, &pb.StorePurchaseRequest{Token: "x"})
	if r := storePacket(t, c, (*pb.Envelope).GetStorePurchaseResp); r.Result == pb.ResultCode_OK || !r.Retry {
		t.Fatalf("kapalıyken ödeme işlenmemeli: %+v", r)
	}
}

func TestStorePurchase(t *testing.T) {
	w, p, c, f := storeWorld(t, 0)
	w.SetStorePay(f)
	do := func(err error) *pb.StorePurchaseResponse {
		c.drain()
		f.err = err
		w.handleStorePurchase(p, 4, &pb.StorePurchaseRequest{Token: "x"})
		return storePacket(t, c, (*pb.Envelope).GetStorePurchaseResp)
	}
	f.receipt = magaza.Receipt{Product: "elmas_550", Amount: 550, Balance: 600}
	if r := do(nil); r.Result != pb.ResultCode_OK || r.Amount != 550 || r.Balance != 600 || r.Retry {
		t.Fatalf("ödeme yüklenmeli: %+v", r)
	}
	f.receipt = magaza.Receipt{}
	if r := do(magaza.ErrPending); r.Result == pb.ResultCode_OK || !r.Retry {
		t.Fatalf("bekleyen ödeme yeniden denenmeli: %+v", r)
	}
	if r := do(magaza.ErrInvalid); r.Result == pb.ResultCode_OK || r.Retry {
		t.Fatalf("geçersiz ödeme yeniden denenmemeli: %+v", r)
	}
	if r := do(errors.New("zaman aşımı")); !r.Retry {
		t.Fatalf("geçici hatada yeniden denenmeli: %+v", r)
	}
}

// GM kalıcı bineğine rağmen süreliyi alıp süresini dener; süre dolunca girişte kalıcısı geri gelir. Oyuncuda kalıcısı
// varsa süreli eşya harcanmaz.
func TestTimedItemPermanentOwner(t *testing.T) {
	w, p, c, _ := storeWorld(t, 1000)
	p.progress.Mounts = []string{"at"}
	p.inv.Slots[0] = Slot{ID: "doru_at_30", Count: 1}
	w.handleUseItem(p, &pb.UseItemRequest{Slot: 0})
	if p.inv.Count("doru_at_30") != 1 || len(p.progress.Sureli) != 0 {
		t.Fatal("kalıcısı olan oyuncunun eşyası harcanmamalı")
	}
	p.inv.Slots[0] = Slot{}
	p.gm = true
	w.applyGM(p)
	if r := buy(t, w, p, c, "at_30"); r.Result != pb.ResultCode_OK || p.inv.Count("doru_at_30") != 1 {
		t.Fatalf("GM alabilmeli: %+v", r)
	}
	for i := range p.inv.Slots {
		if p.inv.Slots[i].ID == "doru_at_30" {
			w.handleUseItem(p, &pb.UseItemRequest{Slot: int32(i)})
		}
	}
	timed := func() int { return len(w.mountStateMsg(p, time.Now()).GetMountState().Timed) }
	w.applyGM(p)
	if !w.ownsMount(p, "at") || timed() != 1 || p.inv.Count("doru_at_30") != 0 {
		t.Fatal("at süreli olmalı")
	}
	p.progress.Sureli["binek:at"] = 1
	w.expireTimed(p, time.Now())
	w.applyGM(p)
	if !w.ownsMount(p, "at") || timed() != 0 {
		t.Fatal("süre dolunca kalıcısı geri gelmeli")
	}
}
