package store

import (
	"context"
	"time"

	"github.com/jackc/pgx/v5"
)

// Klanlar (0010_klanlar.sql). Oyun sunucusu açılışta hepsini okur; değişiklikler MarketOp ile yazılır.

// ClanRow: bir klan. Seviye XP'den hesaplanır (klanlar.yaml → seviyeler), ayrıca saklanmaz.
type ClanRow struct {
	ID        int64
	Name      string
	Faction   int16
	XP        int64
	CreatedAt time.Time
}

// ClanMemberRow: bir üyelik. Role: 0 Üye, 1 Yardımcı, 2 Lider.
type ClanMemberRow struct {
	CharacterID int64
	ClanID      int64
	Role        int16
	Donated     int64
	JoinedAt    time.Time
}

// ClanMemberInfo: açılışta okunan üyelik ve karakterin listede görünen bilgisi.
type ClanMemberInfo struct {
	ClanMemberRow
	Name       string
	Class      int16
	Level      int32
	LastPlayed *time.Time
}

// LoadClans, bütün klanları ve silinmemiş karakterlerin üyeliklerini okur. orphans: karakteri silinmiş
// üyelikler (oyun sunucusu bunları kaldırır).
func (s *Store) LoadClans(ctx context.Context) (clans []ClanRow, members []ClanMemberInfo, orphans []int64, err error) {
	rows, err := s.db.Query(ctx, `SELECT id, name, faction, xp, created_at FROM clans ORDER BY id`)
	if err != nil {
		return nil, nil, nil, err
	}
	for rows.Next() {
		var c ClanRow
		if err := rows.Scan(&c.ID, &c.Name, &c.Faction, &c.XP, &c.CreatedAt); err != nil {
			rows.Close()
			return nil, nil, nil, err
		}
		clans = append(clans, c)
	}
	rows.Close()
	if err := rows.Err(); err != nil {
		return nil, nil, nil, err
	}
	rows, err = s.db.Query(ctx, `SELECT m.character_id, m.clan_id, m.role, m.donated, m.joined_at,
			c.name, c.class, c.level, c.last_played_at, c.deleted_at IS NOT NULL
		FROM clan_members m JOIN characters c ON c.id = m.character_id ORDER BY m.joined_at, m.character_id`)
	if err != nil {
		return nil, nil, nil, err
	}
	defer rows.Close()
	for rows.Next() {
		var m ClanMemberInfo
		var deleted bool
		if err := rows.Scan(&m.CharacterID, &m.ClanID, &m.Role, &m.Donated, &m.JoinedAt,
			&m.Name, &m.Class, &m.Level, &m.LastPlayed, &deleted); err != nil {
			return nil, nil, nil, err
		}
		if deleted {
			orphans = append(orphans, m.CharacterID)
			continue
		}
		members = append(members, m)
	}
	return clans, members, orphans, rows.Err()
}

// applyClanOp: MarketOp'un klan kısmı (aynı işlemde, karakterler yazıldıktan sonra).
func applyClanOp(ctx context.Context, tx pgx.Tx, op *MarketOp) error {
	for _, c := range op.ClanSaves {
		if _, err := tx.Exec(ctx, `INSERT INTO clans (id, name, faction, xp, created_at) VALUES ($1,$2,$3,$4,$5)
			ON CONFLICT (id) DO UPDATE SET name = EXCLUDED.name, xp = EXCLUDED.xp`,
			c.ID, c.Name, c.Faction, c.XP, c.CreatedAt); err != nil {
			return err
		}
	}
	for _, id := range op.ClanMemberDeletes {
		if _, err := tx.Exec(ctx, `DELETE FROM clan_members WHERE character_id = $1`, id); err != nil {
			return err
		}
	}
	for _, m := range op.ClanMemberSaves {
		if _, err := tx.Exec(ctx, `INSERT INTO clan_members (character_id, clan_id, role, donated, joined_at)
			VALUES ($1,$2,$3,$4,$5)
			ON CONFLICT (character_id) DO UPDATE SET clan_id = EXCLUDED.clan_id, role = EXCLUDED.role,
				donated = EXCLUDED.donated, joined_at = EXCLUDED.joined_at`,
			m.CharacterID, m.ClanID, m.Role, m.Donated, m.JoinedAt); err != nil {
			return err
		}
	}
	for _, id := range op.ClanDeletes {
		if _, err := tx.Exec(ctx, `DELETE FROM clans WHERE id = $1`, id); err != nil {
			return err
		}
	}
	return nil
}
