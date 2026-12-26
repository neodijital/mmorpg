package store

import (
	"context"
	"crypto/sha256"
	"errors"
	"time"

	"github.com/jackc/pgx/v5"
)

// Hesap işlemleri: şifre, kurtarma kodu, karakter ve hesap silme (login/account.go).

const (
	// RestoreWindow, silinen karakterin geri alınabildiği süre; adı da bu sürede başkasına verilmez.
	RestoreWindow = 7 * 24 * time.Hour
	// MaxDeletesPerWindow: bu sürede en çok bu kadar karakter silinebilir. Banka hesaba ait olduğu için, sınır olmasa
	// karakter açıp silerek başlangıç eşyası biriktirilebilirdi.
	MaxDeletesPerWindow = 3
	// AccountDeleteWait: hesap silme isteğinden hesabın kapanmasına kadar geçen süre.
	AccountDeleteWait = 30 * 24 * time.Hour
)

var (
	ErrClanLeader  = errors.New("klan lideri")
	ErrDeleteLimit = errors.New("silme sınırı")
	ErrSlotsFull   = errors.New("karakter sınırı")
)

// SetPassword, şifreyi değiştirir; bütün cihaz anahtarlarını ve kurtarma kodunu düşürür.
func (s *Store) SetPassword(ctx context.Context, accountID int64, hash string) error {
	return pgx.BeginFunc(ctx, s.db, func(tx pgx.Tx) error {
		if _, err := tx.Exec(ctx, `UPDATE accounts SET password_hash = $2, recovery_hash = NULL WHERE id = $1`, accountID, hash); err != nil {
			return err
		}
		_, err := tx.Exec(ctx, `DELETE FROM account_devices WHERE account_id = $1`, accountID)
		return err
	})
}

// LoginValid: şifre özeti girişteki gibi duruyor ve hesap silinmeyi beklemiyor mu.
func (s *Store) LoginValid(ctx context.Context, accountID int64, hash string) (bool, error) {
	var ok bool
	err := s.db.QueryRow(ctx, `SELECT EXISTS (SELECT 1 FROM accounts WHERE id = $1 AND password_hash = $2 AND delete_at IS NULL)`,
		accountID, hash).Scan(&ok)
	return ok, err
}

func recoveryHash(code string) []byte {
	h := sha256.Sum256([]byte(code))
	return h[:]
}

// SetRecovery, hesabın kurtarma kodunu yeniler (yalnız özeti saklanır).
func (s *Store) SetRecovery(ctx context.Context, accountID int64, code string) error {
	_, err := s.db.Exec(ctx, `UPDATE accounts SET recovery_hash = $2 WHERE id = $1`, accountID, recoveryHash(code))
	return err
}

// HasRecovery: hesabın kurtarma kodu var mı.
func (s *Store) HasRecovery(ctx context.Context, accountID int64) (bool, error) {
	var ok bool
	err := s.db.QueryRow(ctx, `SELECT recovery_hash IS NOT NULL FROM accounts WHERE id = $1`, accountID).Scan(&ok)
	return ok, err
}

// AccountByRecovery, kullanıcı adı ve kurtarma kodu birlikte doğruysa hesabın numarası; değilse ErrNotFound.
func (s *Store) AccountByRecovery(ctx context.Context, username, code string) (int64, error) {
	var id int64
	err := s.db.QueryRow(ctx, `SELECT id FROM accounts WHERE lower(username) = lower($1) AND recovery_hash = $2`,
		username, recoveryHash(code)).Scan(&id)
	if errors.Is(err, pgx.ErrNoRows) {
		return 0, ErrNotFound
	}
	return id, err
}

// DeletedChar: geri alınabilen silinmiş karakter.
type DeletedChar struct {
	ID        int64
	Name      string
	Class     int16
	Level     int32
	DeletedAt time.Time
}

// RestorableChars, hesabın geri alma süresi dolmamış silinmiş karakterleri, yeniden eskiye.
func (s *Store) RestorableChars(ctx context.Context, accountID int64) ([]DeletedChar, error) {
	rows, err := s.db.Query(ctx, `SELECT id, name, class, level, deleted_at FROM characters
		WHERE account_id = $1 AND deleted_at > $2 ORDER BY deleted_at DESC`, accountID, time.Now().Add(-RestoreWindow))
	if err != nil {
		return nil, err
	}
	return pgx.CollectRows(rows, pgx.RowToStructByPos[DeletedChar])
}

// DeleteCharacter, karakteri siler: satırı kalır, yalnız deleted_at yazılır (geri alınabilir, adın ilk sahibi bilinir).
// ErrNotFound, ErrClanLeader, ErrDeleteLimit.
func (s *Store) DeleteCharacter(ctx context.Context, accountID, charID int64) error {
	return pgx.BeginFunc(ctx, s.db, func(tx pgx.Tx) error {
		if _, err := tx.Exec(ctx, `SELECT 1 FROM accounts WHERE id = $1 FOR UPDATE`, accountID); err != nil {
			return err
		}
		var n int
		if err := tx.QueryRow(ctx, `SELECT count(*) FROM characters WHERE account_id = $1 AND deleted_at > $2`,
			accountID, time.Now().Add(-RestoreWindow)).Scan(&n); err != nil {
			return err
		}
		if n >= MaxDeletesPerWindow {
			return ErrDeleteLimit
		}
		var leader bool // game.proto → ClanRole: 2 lider
		if err := tx.QueryRow(ctx, `SELECT EXISTS (SELECT 1 FROM clan_members WHERE character_id = $1 AND role = 2)`, charID).Scan(&leader); err != nil {
			return err
		}
		if leader {
			return ErrClanLeader
		}
		tag, err := tx.Exec(ctx, `UPDATE characters SET deleted_at = now()
			WHERE id = $1 AND account_id = $2 AND deleted_at IS NULL`, charID, accountID)
		if err == nil && tag.RowsAffected() == 0 {
			return ErrNotFound
		}
		return err
	})
}

// RestoreCharacter, silinen karakteri geri getirir. ErrNotFound (süresi dolmuş), ErrSlotsFull, ErrDuplicate (oyuncu aynı
// adla yeni karakter açmış).
func (s *Store) RestoreCharacter(ctx context.Context, accountID, charID int64, maxPerAccount int) error {
	err := pgx.BeginFunc(ctx, s.db, func(tx pgx.Tx) error {
		if _, err := tx.Exec(ctx, `SELECT 1 FROM accounts WHERE id = $1 FOR UPDATE`, accountID); err != nil {
			return err
		}
		var n int
		if err := tx.QueryRow(ctx, `SELECT count(*) FROM characters WHERE account_id = $1 AND deleted_at IS NULL`, accountID).Scan(&n); err != nil {
			return err
		}
		if n >= maxPerAccount {
			return ErrSlotsFull
		}
		tag, err := tx.Exec(ctx, `UPDATE characters SET deleted_at = NULL WHERE id = $1 AND account_id = $2 AND deleted_at > $3`,
			charID, accountID, time.Now().Add(-RestoreWindow))
		if err == nil && tag.RowsAffected() == 0 {
			return ErrNotFound
		}
		return err
	})
	if isUniqueViolation(err) {
		return ErrDuplicate
	}
	return err
}

// RequestDeletion, hesabı AccountDeleteWait sonra kapanacak diye işaretler ve cihaz anahtarlarını düşürür: açık kalan
// bir telefon kendiliğinden girip silmeyi iptal etmesin.
func (s *Store) RequestDeletion(ctx context.Context, accountID int64) (time.Time, error) {
	at := time.Now().Add(AccountDeleteWait)
	return at, pgx.BeginFunc(ctx, s.db, func(tx pgx.Tx) error {
		if _, err := tx.Exec(ctx, `UPDATE accounts SET delete_at = $2 WHERE id = $1`, accountID, at); err != nil {
			return err
		}
		_, err := tx.Exec(ctx, `DELETE FROM account_devices WHERE account_id = $1`, accountID)
		return err
	})
}

// CancelDeletion, bekleyen hesap silmeyi iptal eder; bekleyen yoksa false.
func (s *Store) CancelDeletion(ctx context.Context, accountID int64) (bool, error) {
	tag, err := s.db.Exec(ctx, `UPDATE accounts SET delete_at = NULL WHERE id = $1 AND delete_at IS NOT NULL`, accountID)
	return err == nil && tag.RowsAffected() > 0, err
}

// PurgeAccounts, süresi dolan hesapları kapatır: kullanıcı adı, şifre, kurtarma kodu ve giriş adresi silinir, karakterler
// kaldırılır. Satır kalır, çünkü karakter adlarının ilk sahibi ve ceza kayıtları ona bağlıdır; '#' kayıtta alınamaz.
func (s *Store) PurgeAccounts(ctx context.Context) (int, error) {
	n := 0
	err := pgx.BeginFunc(ctx, s.db, func(tx pgx.Tx) error {
		rows, err := tx.Query(ctx, `UPDATE accounts SET username = '#' || id, password_hash = '!', recovery_hash = NULL,
			last_login_ip = NULL, delete_at = NULL, destek = FALSE WHERE delete_at <= now() RETURNING id`)
		if err != nil {
			return err
		}
		ids, err := pgx.CollectRows(rows, pgx.RowTo[int64])
		if err != nil || len(ids) == 0 {
			return err
		}
		n = len(ids)
		if _, err := tx.Exec(ctx, `UPDATE characters SET deleted_at = now() WHERE account_id = ANY($1) AND deleted_at IS NULL`, ids); err != nil {
			return err
		}
		// Destek kayıtları kalır, ama kullanıcı adı taşıyanlardan (karaktersiz talep, siteden yazılan satır) ad silinir.
		if _, err := tx.Exec(ctx, `UPDATE reports SET reporter_name = '(silinen hesap)' WHERE reporter_account = ANY($1) AND reporter_id = 0`, ids); err != nil {
			return err
		}
		if _, err := tx.Exec(ctx, `UPDATE report_messages m SET author = '(silinen hesap)' FROM reports r
			WHERE r.id = m.report_id AND r.reporter_account = ANY($1) AND NOT m.staff`, ids); err != nil {
			return err
		}
		_, err = tx.Exec(ctx, `DELETE FROM account_devices WHERE account_id = ANY($1)`, ids)
		return err
	})
	return n, err
}
