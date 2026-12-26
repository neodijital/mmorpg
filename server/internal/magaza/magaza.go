// Package magaza, gerçek parayla satın almayı yürütür: telefonun getirdiği ödemeyi Google'dan doğrular, mağaza parasını
// hesaba yükler, teslimi Google'a bildirir ve iadeleri geri alır.
//
// Sıra önemlidir: önce doğrula, sonra yükle (ödemenin anahtarıyla, bir kez), en son Google'a bildir. Arada sunucu
// kapanırsa Sweep kalanı bildirir; ödeme ne kaybolur ne iki kez yüklenir.
package magaza

import (
	"context"
	"crypto/sha256"
	"encoding/hex"
	"errors"
	"fmt"
	"log/slog"
	"strconv"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/store"
)

var (
	// ErrClosed: mağaza kapalı (magaza.yaml → acik ya da sunucuda Google anahtarı yok).
	ErrClosed = errors.New("mağaza kapalı")
	// ErrOtherAccount: ödeme başka bir oyun hesabıyla yapılmış.
	ErrOtherAccount = errors.New("ödeme başka hesaba ait")
)

const (
	sweepEvery = 30 * time.Minute
	// consumeAge: bildirimi yeni denenen satın alma bu kadar beklenir, Buy ile Sweep aynı anda uğraşmasın.
	consumeAge = 2 * time.Minute
	sweepBatch = 200
	maxToken   = 1500 // bundan uzun anahtar Google'a hiç sorulmaz
)

// Service: Google nil ise mağaza kapalıdır.
type Service struct {
	Google *Google
	Store  *store.Store
	Shop   *gamedata.Shop
	Log    *slog.Logger
}

// AccountTag: telefonun satın almaya yazdığı hesap özeti (Google hesap adını ya da numarasını görmesin).
func AccountTag(accountID int64) string {
	h := sha256.Sum256([]byte("elvoras-magaza:" + strconv.FormatInt(accountID, 10)))
	return hex.EncodeToString(h[:])
}

// Receipt: Buy'ın sonucu. Amount bu çağrıda yüklenen para (ödeme daha önce yüklendiyse 0).
type Receipt struct {
	Product string
	Amount  int64
	Balance int64
}

// Buy, telefondan gelen ödeme anahtarını işler. Aynı anahtarla yeniden çağrılabilir. Veritabanı ve Google'ı bekler:
// dünya döngüsünden çağırma. ErrPending ve geçici hatalarda telefon sonra yeniden dener.
func (s *Service) Buy(ctx context.Context, accountID, charID int64, token string) (Receipt, error) {
	if s == nil || s.Google == nil || s.Shop == nil || !s.Shop.Acik {
		return Receipt{}, ErrClosed
	}
	if token == "" || len(token) > maxToken {
		return Receipt{}, ErrInvalid
	}
	o, err := s.Google.Verify(ctx, token)
	if err != nil {
		return Receipt{}, err
	}
	if o.Account != "" && o.Account != AccountTag(accountID) {
		return Receipt{}, ErrOtherAccount
	}
	pack := s.Shop.ByUrun[o.ProductID]
	if pack == nil {
		return Receipt{}, fmt.Errorf("%w: %q magaza.yaml'da yok", ErrInvalid, o.ProductID)
	}
	p := store.Purchase{Token: token, AccountID: accountID, CharacterID: charID, ProductID: o.ProductID, Quantity: o.Quantity,
		Amount: pack.Miktar * int64(o.Quantity), OrderID: o.OrderID, Region: o.Region, Test: o.Test}
	balance, credited, err := s.Store.CreditPurchase(ctx, p)
	if errors.Is(err, store.ErrPurchaseTaken) {
		return Receipt{}, ErrOtherAccount
	}
	if err != nil {
		return Receipt{}, err
	}
	r := Receipt{Product: o.ProductID, Balance: balance}
	if credited {
		r.Amount = p.Amount
		s.Log.Info("satın alma yüklendi", "hesap", accountID, "urun", o.ProductID, "adet", o.Quantity, "miktar", p.Amount,
			"siparis", o.OrderID, "deneme", o.Test)
	}
	// Bildirilemezse oyuncu beklemez: parası yüklendi, Sweep yeniden dener.
	if err := s.consume(ctx, o.ProductID, token, o.Consumed); err != nil {
		s.Log.Warn("satın alma Google'a bildirilemedi, yeniden denenecek", "siparis", o.OrderID, "hata", err)
	}
	return r, nil
}

func (s *Service) consume(ctx context.Context, product, token string, already bool) error {
	if !already {
		if err := s.Google.Consume(ctx, product, token); err != nil {
			return err
		}
	}
	return s.Store.MarkConsumed(ctx, token)
}

// Sweep, bildirilememiş teslimleri yeniden dener ve iadeleri geri alır. Mağaza yeni satışa kapalıyken de çalışır.
func (s *Service) Sweep(ctx context.Context) error {
	open, err := s.Store.Unconsumed(ctx, consumeAge, sweepBatch)
	if err != nil {
		return err
	}
	var errs []error
	for _, p := range open {
		// Önce durumu sorulur: iade edilmiş ya da zaten bildirilmiş ödeme her turda hata vermesin.
		o, err := s.Google.Verify(ctx, p.Token)
		if errors.Is(err, ErrInvalid) {
			continue // iadesi aşağıdaki listeden gelir
		}
		if err == nil {
			err = s.consume(ctx, p.ProductID, p.Token, o.Consumed)
		}
		if err != nil {
			errs = append(errs, err)
		}
	}
	voids, err := s.Google.Voided(ctx)
	if err != nil {
		return errors.Join(append(errs, err)...)
	}
	for _, v := range voids {
		p, balance, ok, err := s.Store.VoidPurchase(ctx, v.Token, v.Reason)
		if err != nil {
			errs = append(errs, err)
		} else if ok {
			s.Log.Warn("satın alma iade edildi", "hesap", p.AccountID, "urun", p.ProductID, "miktar", p.Amount,
				"kalan", balance, "sebep", v.Reason, "siparis", p.OrderID)
		}
	}
	return errors.Join(errs...)
}

// Run, ctx kapanana kadar düzenli aralıklarla Sweep yapar.
func (s *Service) Run(ctx context.Context) {
	t := time.NewTicker(sweepEvery)
	defer t.Stop()
	for {
		if err := s.Sweep(ctx); err != nil && ctx.Err() == nil {
			s.Log.Error("mağaza denetimi", "hata", err)
		}
		select {
		case <-ctx.Done():
			return
		case <-t.C:
		}
	}
}
