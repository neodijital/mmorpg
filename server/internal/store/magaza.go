package store

import (
	"context"
	"errors"
	"time"

	"github.com/jackc/pgx/v5"
)

// Mağaza parası ve Google Play satın almaları (tablolar: 0025_magaza.sql; akış: internal/magaza).

const (
	LedgerPurchase = 1
	LedgerRefund   = 2
	LedgerSpend    = 3
	LedgerGM       = 4
)

// ErrStoreFunds: mağaza parası yetmiyor.
var ErrStoreFunds = errors.New("mağaza parası yetmiyor")

// ErrPurchaseTaken: bu ödeme başka bir hesaba verilmiş.
var ErrPurchaseTaken = errors.New("ödeme başka hesaba ait")

// Purchase: Google'ın doğruladığı bir satın alma. Amount: hesaba yüklenecek toplam mağaza parası.
type Purchase struct {
	Token       string
	AccountID   int64
	CharacterID int64
	ProductID   string
	Quantity    int
	Amount      int64
	OrderID     string
	Region      string
	Test        bool
}

// CreditPurchase, satın almayı kaydeder ve parasını hesaba yükler (tek işlemde). Ödeme bu hesaba daha önce
// yüklendiyse yeniden yüklemez, credited false döner. balance her durumda hesabın güncel parasıdır.
func (s *Store) CreditPurchase(ctx context.Context, p Purchase) (balance int64, credited bool, err error) {
	err = pgx.BeginFunc(ctx, s.db, func(tx pgx.Tx) error {
		tag, err := tx.Exec(ctx, `INSERT INTO store_purchases
			(token, account_id, character_id, product_id, quantity, amount, order_id, region, test)
			VALUES ($1,$2,$3,$4,$5,$6,$7,$8,$9) ON CONFLICT (token) DO NOTHING`,
			p.Token, p.AccountID, p.CharacterID, p.ProductID, p.Quantity, p.Amount, p.OrderID, p.Region, p.Test)
		if err != nil {
			return err
		}
		if tag.RowsAffected() == 0 {
			var owner int64
			if err := tx.QueryRow(ctx, `SELECT account_id FROM store_purchases WHERE token = $1`, p.Token).Scan(&owner); err != nil {
				return err
			}
			if owner != p.AccountID {
				return ErrPurchaseTaken
			}
			return tx.QueryRow(ctx, `SELECT store_balance FROM accounts WHERE id = $1`, p.AccountID).Scan(&balance)
		}
		credited = true
		balance, err = moveBalance(ctx, tx, p.AccountID, LedgerPurchase, p.Amount, p.Token)
		return err
	})
	return balance, credited && err == nil, err
}

// moveBalance, hesabın parasını değiştirir ve hareketi yazar; yeni bakiyeyi verir.
func moveBalance(ctx context.Context, tx pgx.Tx, accountID int64, kind int16, amount int64, ref string) (int64, error) {
	var balance int64
	if err := tx.QueryRow(ctx, `UPDATE accounts SET store_balance = store_balance + $2 WHERE id = $1 RETURNING store_balance`,
		accountID, amount).Scan(&balance); err != nil {
		return 0, err
	}
	_, err := tx.Exec(ctx, `INSERT INTO store_ledger (account_id, kind, amount, balance, ref) VALUES ($1,$2,$3,$4,$5)`,
		accountID, kind, amount, balance, ref)
	return balance, err
}

// StoreBalance, hesabın mağaza parası.
func (s *Store) StoreBalance(ctx context.Context, accountID int64) (int64, error) {
	var n int64
	err := s.db.QueryRow(ctx, `SELECT store_balance FROM accounts WHERE id = $1`, accountID).Scan(&n)
	if errors.Is(err, pgx.ErrNoRows) {
		return 0, ErrNotFound
	}
	return n, err
}

// MarkConsumed: Google teslimi kabul etti.
func (s *Store) MarkConsumed(ctx context.Context, token string) error {
	_, err := s.db.Exec(ctx, `UPDATE store_purchases SET consumed_at = now() WHERE token = $1 AND consumed_at IS NULL`, token)
	return err
}

// Unconsumed: parası yüklenmiş ama teslimi Google'a henüz bildirilememiş satın almalar (en az `age` kadar eski).
func (s *Store) Unconsumed(ctx context.Context, age time.Duration, limit int) ([]Purchase, error) {
	rows, err := s.db.Query(ctx, `SELECT token, account_id, product_id FROM store_purchases
		WHERE consumed_at IS NULL AND voided_at IS NULL AND created_at <= $1 ORDER BY created_at LIMIT $2`, time.Now().Add(-age), limit)
	if err != nil {
		return nil, err
	}
	return pgx.CollectRows(rows, func(r pgx.CollectableRow) (Purchase, error) {
		var p Purchase
		err := r.Scan(&p.Token, &p.AccountID, &p.ProductID)
		return p, err
	})
}

// VoidPurchase, parası iade edilen satın almayı geri alır: yüklenen para bakiyeden düşer (harcandıysa eksiye iner).
// Bilinmeyen ya da zaten geri alınmış ödemede false döner.
func (s *Store) VoidPurchase(ctx context.Context, token string, reason int) (p Purchase, balance int64, ok bool, err error) {
	err = pgx.BeginFunc(ctx, s.db, func(tx pgx.Tx) error {
		p = Purchase{Token: token}
		err := tx.QueryRow(ctx, `UPDATE store_purchases SET voided_at = now(), void_reason = $2
			WHERE token = $1 AND voided_at IS NULL RETURNING account_id, product_id, amount, order_id`, token, reason).
			Scan(&p.AccountID, &p.ProductID, &p.Amount, &p.OrderID)
		if errors.Is(err, pgx.ErrNoRows) {
			return nil
		}
		if err != nil {
			return err
		}
		ok = true
		balance, err = moveBalance(ctx, tx, p.AccountID, LedgerRefund, -p.Amount, token)
		return err
	})
	return p, balance, ok && err == nil, err
}

// SpendStore, hesabın mağaza parasından price düşer ve satılanları teslimat olarak yazar (tek işlemde): sunucu hemen
// ardından kapansa da oyuncu aldığını sonraki girişinde bulur. Dönen teslimatların numaraları doludur.
func (s *Store) SpendStore(ctx context.Context, accountID, price int64, product string, ds []Delivery) (balance int64, out []Delivery, err error) {
	if price <= 0 {
		return 0, nil, errors.New("mağaza fiyatı 0'dan büyük olmalı")
	}
	err = pgx.BeginFunc(ctx, s.db, func(tx pgx.Tx) error {
		var err error
		if balance, err = moveBalance(ctx, tx, accountID, LedgerSpend, -price, product); err != nil {
			return err
		}
		if balance < 0 {
			return ErrStoreFunds
		}
		for _, d := range ds {
			if err := tx.QueryRow(ctx, `INSERT INTO character_deliveries (character_id, item_id, count, reason)
				VALUES ($1,$2,$3,$4) RETURNING id`, d.CharacterID, d.ItemID, d.Count, d.Reason).Scan(&d.ID); err != nil {
				return err
			}
			out = append(out, d)
		}
		return nil
	})
	if err != nil {
		return 0, nil, err
	}
	return balance, out, nil
}

// GrantStore, GM denemesi için hesaba mağaza parası ekler (eksi sayı düşürür).
func (s *Store) GrantStore(ctx context.Context, accountID, amount int64, by string) (balance int64, err error) {
	err = pgx.BeginFunc(ctx, s.db, func(tx pgx.Tx) error {
		balance, err = moveBalance(ctx, tx, accountID, LedgerGM, amount, by)
		return err
	})
	return balance, err
}
