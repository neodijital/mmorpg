package game

import (
	"context"
	"errors"
	"fmt"
	"slices"
	"strconv"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/magaza"
	"mmo/internal/pb"
	"mmo/internal/store"
)

// Mağaza ekranı (magaza.yaml; gerçek para tarafı internal/magaza). Bakiye veritabanındadır, dünya döngüsü onu beklemez:
// iş arka planda yapılır, sonucu evCall ile döner.
//
// Ürün alma: para düşer ve ürün teslimat olarak yazılır (tek işlem), sonra teslimat oyuncuya verilir. Oyuncu ya da sunucu
// arada giderse teslimat sonraki girişte verilir (applyDeliveries); ürün ne kaybolur ne iki kez gelir.

// StoreDB: mağaza parasının veritabanı tarafı (sunucuda store.Store).
type StoreDB interface {
	StoreBalance(ctx context.Context, accountID int64) (int64, error)
	SpendStore(ctx context.Context, accountID, price int64, product string, ds []store.Delivery) (int64, []store.Delivery, error)
	GrantStore(ctx context.Context, accountID, amount int64, by string) (int64, error)
}

// StorePay: Google Play ödemesini işleyen (sunucuda magaza.Service).
type StorePay interface {
	Buy(ctx context.Context, accountID, charID int64, token string) (magaza.Receipt, error)
}

func (w *World) SetStoreDB(s StoreDB)   { w.storeDB = s }
func (w *World) SetStorePay(s StorePay) { w.storePay = s }

const (
	storeTimeout = 5 * time.Second
	payTimeout   = 25 * time.Second // Google'a iki istek
)

const storeClosed = "Mağaza yakında açılıyor."

// storeOpen: oyuncu ürün alabilir mi. Kapalıyken yalnız GM dener.
func (w *World) storeOpen(p *Player) bool {
	return w.storeDB != nil && w.data.Shop != nil && (w.data.Shop.Acik || p.gm)
}

func (w *World) storePacksOpen() bool {
	return w.storePay != nil && w.storeDB != nil && w.data.Shop != nil && w.data.Shop.Acik
}

// storeAsync, work'ü arka planda, then'i sonucuyla dünya döngüsünde çalıştırır.
func storeAsync[T any](w *World, limit time.Duration, work func(ctx context.Context) (T, error), then func(T, error)) {
	if w.lookupSync {
		then(work(context.Background()))
		return
	}
	go func() {
		ctx, cancel := context.WithTimeout(context.Background(), limit)
		v, err := work(ctx)
		cancel()
		w.Post(evCall{fn: func() { then(v, err) }})
	}()
}

// storeReply, cevabı karakter hâlâ oyundaysa yollar.
func (w *World) storeReply(charID int64, seq uint32, env *pb.Envelope) {
	if q := w.byChar[charID]; q != nil {
		w.marketResp(q, seq, env)
	}
}

func (w *World) handleStoreInfo(p *Player, seq uint32) {
	st := &pb.StoreState{Enabled: w.storeOpen(p)}
	send := func(charID int64) {
		w.storeReply(charID, seq, &pb.Envelope{Payload: &pb.Envelope_StoreState{StoreState: st}})
	}
	if !st.Enabled {
		st.Message = storeClosed
		send(p.char.ID)
		return
	}
	s := w.data.Shop
	st.Currency, st.PacksEnabled, st.AccountTag = s.ParaAdi, w.storePacksOpen(), magaza.AccountTag(p.char.AccountID)
	for i := range s.Urunler {
		u := &s.Urunler[i]
		m := &pb.StoreProduct{Id: u.Kod, Name: u.Ad, Section: u.Bolum, Price: u.Fiyat, Description: u.Aciklama,
			Items: itemStacks(u.Items), Owned: w.storeOwned(p, u)}
		if u.Timed != nil {
			m.Timed = timedRewardsPB([]gamedata.TimedReward{*u.Timed})[0]
		}
		st.Products = append(st.Products, m)
	}
	for _, k := range s.Paketler {
		st.Packs = append(st.Packs, &pb.StorePack{ProductId: k.Urun, Amount: k.Miktar})
	}
	acc, charID, db := p.char.AccountID, p.char.ID, w.storeDB
	storeAsync(w, storeTimeout, func(ctx context.Context) (int64, error) { return db.StoreBalance(ctx, acc) }, func(n int64, err error) {
		if err != nil {
			w.log.Error("mağaza bakiyesi okunamadı", "hesap", acc, "hata", err)
			st.Enabled, st.PacksEnabled, st.Message = false, false, "Mağaza şu an açılamıyor, biraz sonra tekrar dene."
		}
		st.Balance = n
		send(charID)
	})
}

// storeOwned: ürünün bineği/yardımcısı karakterde kalıcı olarak var. Yine de alabilir (pazarda satmak için); ekran uyarır.
func (w *World) storeOwned(p *Player, u *gamedata.ShopProduct) bool {
	if u.Timed == nil {
		return false
	}
	_, permanent, _ := w.timedInfo(p, *u.Timed)
	return permanent
}

func (w *World) handleStoreBuy(p *Player, seq uint32, req *pb.StoreBuyRequest) {
	acc, charID := p.char.AccountID, p.char.ID
	reply := func(r *pb.StoreBuyResponse) {
		w.storeReply(charID, seq, &pb.Envelope{Payload: &pb.Envelope_StoreBuyResp{StoreBuyResp: r}})
	}
	fail := func(code pb.ResultCode, msg string) { reply(&pb.StoreBuyResponse{Result: code, Message: msg}) }
	if !w.storeOpen(p) {
		fail(pb.ResultCode_ERR_BAD_REQUEST, storeClosed)
		return
	}
	u := w.data.Shop.ByKod[req.ProductId]
	switch {
	case u == nil:
		fail(pb.ResultCode_ERR_NOT_FOUND, "Bu ürün artık satılmıyor.")
		return
	case req.Price != u.Fiyat:
		fail(pb.ResultCode_ERR_BAD_REQUEST, "Fiyat değişti. Mağazayı kapatıp yeniden aç.")
		return
	case w.storeBusy[acc]:
		fail(pb.ResultCode_ERR_COOLDOWN, "Önceki alışverişin sürüyor, biraz bekle.")
		return
	case p.duel != nil:
		fail(pb.ResultCode_ERR_BAD_REQUEST, "Düello maçında alışveriş yapılmaz.")
		return
	case !p.inv.Space(w.data, u.Items):
		fail(pb.ResultCode_ERR_INVENTORY_FULL, "Çantanda yer yok. Yer açıp tekrar dene.")
		return
	}
	reason := "Mağaza: " + describeReward(w.data, 0, u.Items)
	var ds []store.Delivery
	for _, ic := range u.Items {
		ds = append(ds, store.Delivery{CharacterID: charID, ItemID: ic.Item, Count: ic.Count, Reason: reason})
		reason = "" // çok eşyalı üründe tek satır yazılır
	}
	type result struct {
		balance int64
		ds      []store.Delivery
	}
	db := w.storeDB
	w.storeBusy[acc] = true
	storeAsync(w, storeTimeout, func(ctx context.Context) (result, error) {
		n, out, err := db.SpendStore(ctx, acc, u.Fiyat, u.Kod, ds)
		return result{n, out}, err
	}, func(r result, err error) {
		delete(w.storeBusy, acc)
		switch {
		case errors.Is(err, store.ErrStoreFunds):
			fail(pb.ResultCode_ERR_LIMIT_REACHED, w.data.Shop.ParaAdi+" yetmiyor.")
			return
		case err != nil:
			w.log.Error("mağaza alışverişi yazılamadı", "hesap", acc, "urun", u.Kod, "hata", err)
			fail(pb.ResultCode_ERR_INTERNAL, "Alışveriş sonuçlanamadı. Mağazayı yeniden açıp bakiyene bak.")
			return
		}
		w.log.Info("mağaza alışverişi", "hesap", acc, "karakter", charID, "urun", u.Kod, "fiyat", u.Fiyat, "bakiye", r.balance)
		msg := "Aldın: " + u.Ad
		if q := w.byChar[charID]; q != nil {
			w.applyDeliveries(q, r.ds)
			if !q.needInit { // girişi sürenin notları giriş bitince yazılır
				for _, n := range q.pendingNotes {
					w.sendSystem(q, n)
				}
				q.pendingNotes = nil
			}
			for _, d := range r.ds {
				if !w.delivered[d.ID] {
					msg = u.Ad + " alındı ama çantana sığmadı. Yer aç; bir sonraki girişinde gelecek."
				}
			}
		}
		reply(&pb.StoreBuyResponse{Message: msg, Balance: r.balance, BalanceKnown: true})
	})
}

func (w *World) handleStorePurchase(p *Player, seq uint32, req *pb.StorePurchaseRequest) {
	acc, charID := p.char.AccountID, p.char.ID
	reply := func(r *pb.StorePurchaseResponse) {
		w.storeReply(charID, seq, &pb.Envelope{Payload: &pb.Envelope_StorePurchaseResp{StorePurchaseResp: r}})
	}
	if !w.storePacksOpen() {
		reply(&pb.StorePurchaseResponse{Result: pb.ResultCode_ERR_BAD_REQUEST, Message: storeClosed, Retry: true})
		return
	}
	if w.storeBusy[acc] {
		reply(&pb.StorePurchaseResponse{Result: pb.ResultCode_ERR_COOLDOWN, Message: "Önceki alışverişin sürüyor, biraz bekle.", Retry: true})
		return
	}
	pay, token := w.storePay, req.Token
	w.storeBusy[acc] = true
	storeAsync(w, payTimeout, func(ctx context.Context) (magaza.Receipt, error) { return pay.Buy(ctx, acc, charID, token) }, func(r magaza.Receipt, err error) {
		delete(w.storeBusy, acc)
		out := &pb.StorePurchaseResponse{Amount: r.Amount, Balance: r.Balance}
		switch {
		case err == nil:
			out.Message = fmt.Sprintf("%s %s hesabına yüklendi.", binlik(r.Amount), w.data.Shop.ParaAdi)
			if r.Amount == 0 {
				out.Message = "Bu ödeme hesabına daha önce yüklenmiş."
			}
		case errors.Is(err, magaza.ErrPending):
			out.Result, out.Retry = pb.ResultCode_ERR_COOLDOWN, true
			out.Message = "Ödemen Google'da bekliyor. Onaylanınca yüklenecek."
		case errors.Is(err, magaza.ErrOtherAccount):
			out.Result, out.Message = pb.ResultCode_ERR_BAD_REQUEST, "Bu ödeme başka bir oyun hesabıyla yapılmış. O hesapla girince yüklenir."
		case errors.Is(err, magaza.ErrInvalid):
			w.log.Warn("geçersiz ödeme", "hesap", acc, "hata", err)
			out.Result, out.Message = pb.ResultCode_ERR_BAD_REQUEST, "Google bu ödemeyi tanımadı. Paran çekildiyse Ayarlar → Destek'ten yaz."
		default:
			w.log.Error("ödeme işlenemedi", "hesap", acc, "hata", err)
			out.Result, out.Retry = pb.ResultCode_ERR_INTERNAL, true
			out.Message = "Ödemen şu an doğrulanamadı. Kaybolmaz, birazdan yeniden denenecek."
		}
		reply(out)
	})
}

// timedInfo: süreli ürünün adı ve karakterde kalıcı olarak var mı. ok false: böyle bir binek/yardımcı yok.
func (w *World) timedInfo(p *Player, tr gamedata.TimedReward) (name string, permanent, ok bool) {
	switch tr.Kind {
	case timedMount:
		if m := w.data.Binek.ByKod[tr.ID]; m != nil {
			return m.Ad, slices.Contains(p.progress.Mounts, tr.ID), true
		}
	case timedComp:
		if c := w.data.Binek.CompByKod[tr.ID]; c != nil {
			return c.Ad, slices.Contains(p.progress.Yardimcilar, tr.ID), true
		}
	}
	return "", false, false
}

// useTimedItem: çantadaki süreli binek/yardımcı kullanıldı; süresi şimdi başlar, zaten işliyorsa üstüne eklenir.
func (w *World) useTimedItem(p *Player, slot int, it *gamedata.Item) {
	tr, now := *it.Timed, time.Now()
	name, permanent, ok := w.timedInfo(p, tr)
	if !ok {
		return
	}
	if permanent {
		if !p.gm {
			w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, name+" zaten kalıcı olarak sende. Bunu pazarda satabilirsin.")
			return
		}
		// GM'in girişte aldığı kalıcı binek/peri yerini süreliye bırakır ki süre denenebilsin; dolunca girişte geri gelir (applyGM).
		other := func(id string) bool { return id == tr.ID }
		if tr.Kind == timedMount {
			p.progress.Mounts = slices.DeleteFunc(p.progress.Mounts, other)
		} else {
			p.progress.Yardimcilar = slices.DeleteFunc(p.progress.Yardimcilar, other)
		}
	}
	p.inv.Take(slot, 1)
	p.invDirty, p.mountDirty = true, true
	if p.progress.Sureli == nil {
		p.progress.Sureli = map[string]int64{}
	}
	key := timedKey(tr.Kind, tr.ID)
	p.progress.Sureli[key] = max(p.progress.Sureli[key], now.UnixMilli()) + int64(tr.Days)*24*time.Hour.Milliseconds()
	w.sendSystem(p, fmt.Sprintf("%s %s'e kadar senin. Menü → Binek'ten çağırabilirsin.", name,
		time.UnixMilli(p.progress.Sureli[key]).In(istanbul).Format("02.01.2006 15:04")))
	w.log.Info("süreli eşya kullanıldı", "oyuncu", p.Name, "esya", it.Kod)
	w.saveAsync(p)
}

// gmStore: /elmas 1000.
func (w *World) gmStore(p *Player, args []string) {
	var n int64
	if len(args) == 1 {
		n, _ = strconv.ParseInt(args[0], 10, 64)
	}
	if n == 0 || n > 1_000_000 || n < -1_000_000 || w.storeDB == nil {
		w.sendSystem(p, "Kullanım: /elmas 1000 (en çok 1.000.000)")
		return
	}
	acc, charID, name, db := p.char.AccountID, p.char.ID, p.Name, w.storeDB
	storeAsync(w, storeTimeout, func(ctx context.Context) (int64, error) { return db.GrantStore(ctx, acc, n, name) }, func(b int64, err error) {
		q := w.byChar[charID]
		if err != nil {
			w.log.Error("GM mağaza parası yazılamadı", "hata", err)
		}
		if q == nil {
			return
		}
		if err != nil {
			w.sendSystem(q, "Yazılamadı.")
			return
		}
		w.sendSystem(q, fmt.Sprintf("Bakiye: %s %s", binlik(b), w.data.Shop.ParaAdi))
	})
}
