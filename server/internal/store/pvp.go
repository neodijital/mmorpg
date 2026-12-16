package store

import "context"

// PvPEntry, haftalık PvP sıralamasında bir karakter (kurgu 16.3). Puanlar karakterin progress JSON'unda
// ("pvp": {"hafta", "hafta_puan", "toplam"}) saklanır; ayrı tablo yoktur.
type PvPEntry struct {
	CharID  int64
	Name    string
	Class   int16
	Faction int16
	Level   int32
	Points  int64
}

// PvPWeek, verilen haftada (pazartesi, YYYY-AA-GG) PvP puanı olan karakterleri okur (açılışta, Run'dan önce).
func (s *Store) PvPWeek(ctx context.Context, week string) ([]PvPEntry, error) {
	rows, err := s.db.Query(ctx, `SELECT id, name, class, faction, level, (progress->'pvp'->>'hafta_puan')::bigint
		FROM characters
		WHERE deleted_at IS NULL AND progress->'pvp'->>'hafta' = $1 AND (progress->'pvp'->>'hafta_puan')::bigint > 0`, week)
	if err != nil {
		return nil, err
	}
	defer rows.Close()
	var out []PvPEntry
	for rows.Next() {
		var e PvPEntry
		if err := rows.Scan(&e.CharID, &e.Name, &e.Class, &e.Faction, &e.Level, &e.Points); err != nil {
			return nil, err
		}
		out = append(out, e)
	}
	return out, rows.Err()
}
