// Package store, hesap ve karakter verisinin PostgreSQL'deki okuma/yazma işlemleridir.
package store

import (
	"context"
	"errors"
	"time"

	"github.com/jackc/pgx/v5"
	"github.com/jackc/pgx/v5/pgconn"
	"github.com/jackc/pgx/v5/pgxpool"
)

var (
	ErrNotFound  = errors.New("bulunamadı")
	ErrDuplicate = errors.New("zaten var")
)

type Store struct {
	db *pgxpool.Pool
}

func New(db *pgxpool.Pool) *Store { return &Store{db: db} }

type Account struct {
	ID           int64
	Username     string
	PasswordHash string
	IsGM         bool
	BannedUntil  *time.Time
	BanReason    string
	LastIP       string // son girişin adresi (yalnız AccountByUsername doldurur)
}

type Character struct {
	ID        int64
	AccountID int64
	Name      string
	Class     int16
	Faction   int16
	Level     int32
	Exp       int64
	Gold      int64
	HP        int32
	MP        int32
	MapID     int32
	X, Z, Yaw float32
	// Dağıtılmış serbest puanlar (Güç, Çeviklik, Zekâ, Dayanıklılık)
	StatStr, StatDex, StatInt, StatVit int32
	// JSON; nil ise karakter oyuna hiç girmemiş (başlangıç eşyaları verilir)
	Inventory []byte
	Equipment []byte
	// JSON: giriş ödülü serisi ve günlük görevler (oyun sunucusu yorumlar)
	Progress []byte
	// Toplam oyun süresi (saniye; oyun sunucusu her kayıtta oturum süresini ekler)
	PlaySeconds int64
	// Hesabın açıldığı an (yalnız okunur; büyük takas kaydında hesap yaşı için)
	AccountCreatedAt time.Time
}

func isUniqueViolation(err error) bool {
	var pgErr *pgconn.PgError
	return errors.As(err, &pgErr) && pgErr.Code == "23505"
}

func (s *Store) CreateAccount(ctx context.Context, username, passwordHash string) (int64, error) {
	var id int64
	err := s.db.QueryRow(ctx,
		`INSERT INTO accounts (username, password_hash) VALUES ($1, $2) RETURNING id`,
		username, passwordHash).Scan(&id)
	if isUniqueViolation(err) {
		return 0, ErrDuplicate
	}
	return id, err
}

func (s *Store) AccountByUsername(ctx context.Context, username string) (*Account, error) {
	a := &Account{}
	err := s.db.QueryRow(ctx,
		`SELECT id, username, password_hash, is_gm, banned_until, ban_reason, coalesce(last_login_ip, '')
		   FROM accounts WHERE lower(username) = lower($1)`, username).
		Scan(&a.ID, &a.Username, &a.PasswordHash, &a.IsGM, &a.BannedUntil, &a.BanReason, &a.LastIP)
	if errors.Is(err, pgx.ErrNoRows) {
		return nil, ErrNotFound
	}
	return a, err
}

func (s *Store) TouchLogin(ctx context.Context, accountID int64, ip string) error {
	_, err := s.db.Exec(ctx,
		`UPDATE accounts SET last_login_at = now(), last_login_ip = $2 WHERE id = $1`, accountID, ip)
	return err
}

const charColumns = `id, account_id, name, class, faction, level, exp, gold, hp, mp, map_id, pos_x, pos_z, yaw,
	stat_str, stat_dex, stat_int, stat_vit, inventory, equipment, progress, play_seconds,
	(SELECT a.created_at FROM accounts a WHERE a.id = characters.account_id)`

func scanChar(row pgx.Row) (*Character, error) {
	c := &Character{}
	err := row.Scan(&c.ID, &c.AccountID, &c.Name, &c.Class, &c.Faction, &c.Level, &c.Exp,
		&c.Gold, &c.HP, &c.MP, &c.MapID, &c.X, &c.Z, &c.Yaw,
		&c.StatStr, &c.StatDex, &c.StatInt, &c.StatVit, &c.Inventory, &c.Equipment, &c.Progress,
		&c.PlaySeconds, &c.AccountCreatedAt)
	if errors.Is(err, pgx.ErrNoRows) {
		return nil, ErrNotFound
	}
	return c, err
}

func (s *Store) CharactersByAccount(ctx context.Context, accountID int64) ([]*Character, error) {
	rows, err := s.db.Query(ctx,
		`SELECT `+charColumns+` FROM characters
		  WHERE account_id = $1 AND deleted_at IS NULL ORDER BY id`, accountID)
	if err != nil {
		return nil, err
	}
	defer rows.Close()
	var out []*Character
	for rows.Next() {
		c, err := scanChar(rows)
		if err != nil {
			return nil, err
		}
		out = append(out, c)
	}
	return out, rows.Err()
}

// CharacterForAccount karakteri sadece o hesaba aitse döndürür.
func (s *Store) CharacterForAccount(ctx context.Context, accountID, charID int64) (*Character, error) {
	return scanChar(s.db.QueryRow(ctx,
		`SELECT `+charColumns+` FROM characters
		  WHERE id = $1 AND account_id = $2 AND deleted_at IS NULL`, charID, accountID))
}

// FirstNameOwner, bu adı (büyük/küçük harf farkı olmadan) ilk alan karakterin hesabı; silinmiş karakterler de sayılır.
// Ad hiç kullanılmadıysa 0.
func (s *Store) FirstNameOwner(ctx context.Context, name string) (int64, error) {
	var id int64
	err := s.db.QueryRow(ctx, `SELECT account_id FROM characters WHERE lower(name) = lower($1) ORDER BY id LIMIT 1`, name).Scan(&id)
	if errors.Is(err, pgx.ErrNoRows) {
		return 0, nil
	}
	return id, err
}

// CreateCharacter, hesabın karakter sayısı sınırın altındaysa karakteri oluşturur.
// Sayım ve ekleme tek işlemde, hesap satırı kilitlenerek yapılır (eşzamanlı isteklere karşı).
func (s *Store) CreateCharacter(ctx context.Context, c *Character, maxPerAccount int) (bool, error) {
	created := false
	err := pgx.BeginFunc(ctx, s.db, func(tx pgx.Tx) error {
		if _, err := tx.Exec(ctx, `SELECT 1 FROM accounts WHERE id = $1 FOR UPDATE`, c.AccountID); err != nil {
			return err
		}
		var n int
		if err := tx.QueryRow(ctx,
			`SELECT count(*) FROM characters WHERE account_id = $1 AND deleted_at IS NULL`, c.AccountID).Scan(&n); err != nil {
			return err
		}
		if n >= maxPerAccount {
			return nil
		}
		// Silinen karakterin adı geri alma süresince başka hesaba verilmez.
		var ayrilmis bool
		if err := tx.QueryRow(ctx, `SELECT EXISTS (SELECT 1 FROM characters
			  WHERE lower(name) = lower($1) AND deleted_at > $2 AND account_id <> $3)`,
			c.Name, time.Now().Add(-RestoreWindow), c.AccountID).Scan(&ayrilmis); err != nil {
			return err
		}
		if ayrilmis {
			return ErrDuplicate
		}
		err := tx.QueryRow(ctx,
			`INSERT INTO characters (account_id, name, class, faction, level, hp, mp, map_id, pos_x, pos_z, yaw)
			 VALUES ($1,$2,$3,$4,$5,$6,$7,$8,$9,$10,$11) RETURNING id`,
			c.AccountID, c.Name, c.Class, c.Faction, c.Level, c.HP, c.MP, c.MapID, c.X, c.Z, c.Yaw).Scan(&c.ID)
		if err != nil {
			return err
		}
		created = true
		return nil
	})
	if isUniqueViolation(err) {
		return false, ErrDuplicate
	}
	return created, err
}

// SaveCharacterState oyun sunucusunun değiştirdiği alanları yazar.
func (s *Store) SaveCharacterState(ctx context.Context, c *Character) error {
	_, err := s.db.Exec(ctx, saveCharSQL, saveCharArgs(c)...)
	return err
}

const saveCharSQL = `UPDATE characters SET level=$2, exp=$3, gold=$4, hp=$5, mp=$6, map_id=$7,
        pos_x=$8, pos_z=$9, yaw=$10, stat_str=$11, stat_dex=$12, stat_int=$13, stat_vit=$14,
        inventory=$15, equipment=$16, progress=$17, play_seconds=$18, last_played_at=now()
  WHERE id = $1`

func saveCharArgs(c *Character) []any {
	return []any{c.ID, c.Level, c.Exp, c.Gold, c.HP, c.MP, c.MapID, c.X, c.Z, c.Yaw,
		c.StatStr, c.StatDex, c.StatInt, c.StatVit, jsonArg(c.Inventory), jsonArg(c.Equipment), jsonArg(c.Progress), c.PlaySeconds}
}

// jsonArg: boş JSON'u NULL olarak yazar.
func jsonArg(b []byte) any {
	if b == nil {
		return nil
	}
	return string(b)
}
