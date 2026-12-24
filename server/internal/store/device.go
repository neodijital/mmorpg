package store

import (
	"context"
	"crypto/sha256"
	"errors"
	"time"

	"github.com/jackc/pgx/v5"
)

// Cihaz anahtarları ("bu cihazda açık kal"): anahtarın yalnız özeti saklanır; veritabanı sızsa bile kullanılamaz.

const (
	// DeviceTokenTTL, kullanılmayan anahtarın ömrü; her girişte yeniden başlar.
	DeviceTokenTTL = 60 * 24 * time.Hour
	// MaxDevices, bir hesabın aynı anda açık kalabileceği cihaz sayısı; aşılınca en uzun süre kullanılmayan düşer.
	MaxDevices = 5
)

func deviceHash(token string) []byte {
	h := sha256.Sum256([]byte(token))
	return h[:]
}

// AddDevice, hesaba yeni cihaz anahtarı ekler.
func (s *Store) AddDevice(ctx context.Context, accountID int64, token string) error {
	return pgx.BeginFunc(ctx, s.db, func(tx pgx.Tx) error {
		if _, err := tx.Exec(ctx,
			`INSERT INTO account_devices (token_hash, account_id, expires_at) VALUES ($1, $2, $3)`,
			deviceHash(token), accountID, time.Now().Add(DeviceTokenTTL)); err != nil {
			return err
		}
		_, err := tx.Exec(ctx,
			`DELETE FROM account_devices WHERE account_id = $1 AND (expires_at < now() OR token_hash NOT IN (
			   SELECT token_hash FROM account_devices WHERE account_id = $1 ORDER BY last_used_at DESC, created_at DESC LIMIT $2))`,
			accountID, MaxDevices)
		return err
	})
}

// AccountByDevice, geçerli cihaz anahtarının hesabını verir ve anahtarın süresini yeniler; yoksa ErrNotFound.
func (s *Store) AccountByDevice(ctx context.Context, token string) (*Account, error) {
	a := &Account{}
	err := s.db.QueryRow(ctx,
		`UPDATE account_devices d SET last_used_at = now(), expires_at = $2
		   FROM accounts a WHERE d.token_hash = $1 AND d.expires_at > now() AND a.id = d.account_id
		 RETURNING a.id, a.username, a.password_hash, a.is_gm, a.banned_until, a.ban_reason`,
		deviceHash(token), time.Now().Add(DeviceTokenTTL)).
		Scan(&a.ID, &a.Username, &a.PasswordHash, &a.IsGM, &a.BannedUntil, &a.BanReason)
	if errors.Is(err, pgx.ErrNoRows) {
		return nil, ErrNotFound
	}
	return a, err
}

// RemoveDevice, anahtarı iptal eder (çıkış yapıldı). Olmayan anahtar hata değildir.
func (s *Store) RemoveDevice(ctx context.Context, token string) error {
	_, err := s.db.Exec(ctx, `DELETE FROM account_devices WHERE token_hash = $1`, deviceHash(token))
	return err
}
