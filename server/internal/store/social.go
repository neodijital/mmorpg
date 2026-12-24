package store

import (
	"context"
	"encoding/json"
	"errors"
	"time"

	"github.com/jackc/pgx/v5"
)

// FriendRow: arkadaş listesindeki bir karakterin girişte okunan son bilinen hâli (çevrimdışıysa bu gösterilir).
type FriendRow struct {
	ID      int64
	Name    string
	Class   int16
	Faction int16
	Level   int32
	MapID   int32
}

// BlockRow: engelleme listesindeki bir karakter.
type BlockRow struct {
	ID   int64
	Name string
}

// CharBrief: ada göre bulunan karakter (posta alıcısı, engellenecek kişi).
type CharBrief struct {
	ID          int64
	AccountID   int64
	Name        string
	Faction     int16
	Level       int32
	PlaySeconds int64
	BlocksAsker bool // bu karakter, soranı engellemiş
}

// MailItem: postadaki bir eşya yığını.
type MailItem struct {
	ID    string `json:"id"`
	Count int    `json:"n"`
	Plus  int    `json:"p,omitempty"`
}

// Mail: bir posta. Oyun sunucusu bütün postaları bellekte tutar; her değişiklik MarketOp ile yazılır.
type Mail struct {
	ID            int64
	RecipientID   int64
	RecipientName string
	SenderID      int64 // 0: sistem ya da silinmiş karakter (iade edilmez)
	SenderName    string
	Subject       string
	Body          string
	Gold          int64
	Items         []MailItem
	SentAt        time.Time
	ExpiresAt     time.Time // sıfır: süresi dolmaz (iade edilmiş posta)
	Read          bool
	Returned      bool
}

// FriendPair: a ile b arasındaki arkadaşlık (iki yönde yazılır/silinir).
type FriendPair struct{ A, B int64 }

// BlockPair: Owner, Blocked'u engelledi.
type BlockPair struct{ Owner, Blocked int64 }

// FriendsFor, karakterin arkadaşlarını (silinmemiş olanları) okur.
func (s *Store) FriendsFor(ctx context.Context, charID int64) ([]FriendRow, error) {
	rows, err := s.db.Query(ctx, `SELECT c.id, c.name, c.class, c.faction, c.level, c.map_id
		FROM character_friends f JOIN characters c ON c.id = f.friend_id
		WHERE f.character_id = $1 AND c.deleted_at IS NULL ORDER BY c.name`, charID)
	if err != nil {
		return nil, err
	}
	defer rows.Close()
	var out []FriendRow
	for rows.Next() {
		var r FriendRow
		if err := rows.Scan(&r.ID, &r.Name, &r.Class, &r.Faction, &r.Level, &r.MapID); err != nil {
			return nil, err
		}
		out = append(out, r)
	}
	return out, rows.Err()
}

// BlocksFor, karakterin engellediklerini okur.
func (s *Store) BlocksFor(ctx context.Context, charID int64) ([]BlockRow, error) {
	rows, err := s.db.Query(ctx, `SELECT c.id, c.name
		FROM character_blocks b JOIN characters c ON c.id = b.blocked_id
		WHERE b.character_id = $1 ORDER BY c.name`, charID)
	if err != nil {
		return nil, err
	}
	defer rows.Close()
	var out []BlockRow
	for rows.Next() {
		var r BlockRow
		if err := rows.Scan(&r.ID, &r.Name); err != nil {
			return nil, err
		}
		out = append(out, r)
	}
	return out, rows.Err()
}

// LookupChar, adı verilen (silinmemiş) karakteri bulur; asker'ı engelleyip engellemediğini de söyler.
func (s *Store) LookupChar(ctx context.Context, name string, asker int64) (*CharBrief, error) {
	b := &CharBrief{}
	err := s.db.QueryRow(ctx, `SELECT c.id, c.account_id, c.name, c.faction, c.level, c.play_seconds,
		EXISTS(SELECT 1 FROM character_blocks b WHERE b.character_id = c.id AND b.blocked_id = $2)
		FROM characters c WHERE lower(c.name) = lower($1) AND c.deleted_at IS NULL`, name, asker).
		Scan(&b.ID, &b.AccountID, &b.Name, &b.Faction, &b.Level, &b.PlaySeconds, &b.BlocksAsker)
	if errors.Is(err, pgx.ErrNoRows) {
		return nil, ErrNotFound
	}
	return b, err
}

// LoadMail, bütün postaları ve şimdiye kadar kullanılmış en büyük posta numarasını okur (sunucu açılışında).
func (s *Store) LoadMail(ctx context.Context) ([]Mail, int64, error) {
	rows, err := s.db.Query(ctx, `SELECT id, recipient_id, recipient_name, COALESCE(sender_id, 0), sender_name, subject, body, gold,
		items, sent_at, expires_at, is_read, returned FROM mail ORDER BY id`)
	if err != nil {
		return nil, 0, err
	}
	var out []Mail
	var maxID int64
	for rows.Next() {
		var m Mail
		var items []byte
		var exp *time.Time
		if err := rows.Scan(&m.ID, &m.RecipientID, &m.RecipientName, &m.SenderID, &m.SenderName, &m.Subject, &m.Body, &m.Gold,
			&items, &m.SentAt, &exp, &m.Read, &m.Returned); err != nil {
			rows.Close()
			return nil, 0, err
		}
		if exp != nil {
			m.ExpiresAt = *exp
		}
		if len(items) > 0 {
			if err := json.Unmarshal(items, &m.Items); err != nil {
				rows.Close()
				return nil, 0, err
			}
		}
		maxID = max(maxID, m.ID)
		out = append(out, m)
	}
	rows.Close()
	return out, maxID, rows.Err()
}

func upsertMail(ctx context.Context, tx pgx.Tx, m *Mail) error {
	items := m.Items
	if items == nil {
		items = []MailItem{}
	}
	js, err := json.Marshal(items)
	if err != nil {
		return err
	}
	var sender, exp any
	if m.SenderID != 0 {
		sender = m.SenderID
	}
	if !m.ExpiresAt.IsZero() {
		exp = m.ExpiresAt
	}
	_, err = tx.Exec(ctx, `INSERT INTO mail (id, recipient_id, sender_id, sender_name, subject, body, gold, items,
		sent_at, expires_at, is_read, returned, recipient_name) VALUES ($1,$2,$3,$4,$5,$6,$7,$8,$9,$10,$11,$12,$13)
		ON CONFLICT (id) DO UPDATE SET recipient_id = EXCLUDED.recipient_id, recipient_name = EXCLUDED.recipient_name,
		sender_id = EXCLUDED.sender_id, sender_name = EXCLUDED.sender_name, gold = EXCLUDED.gold,
		items = EXCLUDED.items, expires_at = EXCLUDED.expires_at, is_read = EXCLUDED.is_read, returned = EXCLUDED.returned`,
		m.ID, m.RecipientID, sender, m.SenderName, m.Subject, m.Body, m.Gold, string(js), m.SentAt, exp, m.Read, m.Returned, m.RecipientName)
	return err
}

// applySocial, MarketOp'un arkadaş/engel/posta kısmını işlemin içinde yazar.
func applySocial(ctx context.Context, tx pgx.Tx, op *MarketOp) error {
	for _, f := range op.FriendAdds {
		if _, err := tx.Exec(ctx, `INSERT INTO character_friends (character_id, friend_id) VALUES ($1,$2),($2,$1)
			ON CONFLICT DO NOTHING`, f.A, f.B); err != nil {
			return err
		}
	}
	for _, f := range op.FriendDels {
		if _, err := tx.Exec(ctx, `DELETE FROM character_friends
			WHERE (character_id = $1 AND friend_id = $2) OR (character_id = $2 AND friend_id = $1)`, f.A, f.B); err != nil {
			return err
		}
	}
	for _, b := range op.BlockAdds {
		if _, err := tx.Exec(ctx, `INSERT INTO character_blocks (character_id, blocked_id) VALUES ($1,$2)
			ON CONFLICT DO NOTHING`, b.Owner, b.Blocked); err != nil {
			return err
		}
	}
	for _, b := range op.BlockDels {
		if _, err := tx.Exec(ctx, `DELETE FROM character_blocks WHERE character_id = $1 AND blocked_id = $2`,
			b.Owner, b.Blocked); err != nil {
			return err
		}
	}
	for i := range op.Mails {
		if err := upsertMail(ctx, tx, &op.Mails[i]); err != nil {
			return err
		}
	}
	for _, id := range op.DeleteMails {
		if _, err := tx.Exec(ctx, `DELETE FROM mail WHERE id = $1`, id); err != nil {
			return err
		}
	}
	return nil
}
