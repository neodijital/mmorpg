package store

import (
	"context"
	"errors"

	"github.com/jackc/pgx/v5"
)

// BankSave, bir hesabın ortak bankasının güncel hâli (JSON, çantayla aynı biçim).
type BankSave struct {
	AccountID int64
	Items     []byte
}

// BankFor, hesabın ortak bankasını okur. Banka hiç kullanılmamışsa nil döner.
func (s *Store) BankFor(ctx context.Context, accountID int64) ([]byte, error) {
	var items []byte
	err := s.db.QueryRow(ctx, `SELECT items FROM account_bank WHERE account_id = $1`, accountID).Scan(&items)
	if errors.Is(err, pgx.ErrNoRows) {
		return nil, nil
	}
	return items, err
}

func saveBank(ctx context.Context, tx pgx.Tx, b BankSave) error {
	_, err := tx.Exec(ctx, `INSERT INTO account_bank (account_id, items, updated_at) VALUES ($1, $2, now())
		ON CONFLICT (account_id) DO UPDATE SET items = EXCLUDED.items, updated_at = now()`, b.AccountID, string(b.Items))
	return err
}
