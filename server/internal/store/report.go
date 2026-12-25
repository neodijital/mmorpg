package store

import (
	"context"
	"errors"
	"time"

	"github.com/jackc/pgx/v5"
)

// Report: oyuncu şikâyeti ya da destek yazısı (TargetName boşsa).
type Report struct {
	ID              int64 // yazarken kullanılmaz, veritabanı verir
	Reason          int16
	ReporterAccount int64
	ReporterID      int64
	ReporterName    string
	TargetAccount   int64
	TargetID        int64
	TargetName      string
	Note            string
	Evidence        []byte // JSON
	CreatedAt       time.Time
	TargetTotal     int // okurken: bu hesabı şimdiye kadar şikâyet eden farklı hesap sayısı
}

// ReportClose: şikâyetin sonucu.
type ReportClose struct {
	ID             int64
	By, Resolution string
}

const (
	SanctionBan    = "ban"
	SanctionUnban  = "banac"
	SanctionMute   = "sustur"
	SanctionUnmute = "konustur"
)

// Sanction: hesaba verilen ya da kaldırılan ceza.
type Sanction struct {
	AccountID int64
	CharName  string
	Kind      string
	Until     time.Time // kaldırmada sıfır
	Reason    string
	By        string
	CreatedAt time.Time
}

// Standing: hesabın süren cezaları (sıfır zaman: yok).
type Standing struct {
	BannedUntil, MutedUntil time.Time
	BanReason, MuteReason   string
}

func (s *Store) StandingFor(ctx context.Context, accountID int64) (Standing, error) {
	var st Standing
	var ban, mute *time.Time
	err := s.db.QueryRow(ctx, `SELECT banned_until, ban_reason, muted_until, mute_reason FROM accounts WHERE id = $1`, accountID).
		Scan(&ban, &st.BanReason, &mute, &st.MuteReason)
	if ban != nil {
		st.BannedUntil = *ban
	}
	if mute != nil {
		st.MutedUntil = *mute
	}
	return st, err
}

const reportColumns = `r.id, r.reason, r.reporter_account, r.reporter_id, r.reporter_name, r.target_account, r.target_id,
	r.target_name, r.note, r.evidence, r.created_at,
	CASE WHEN r.target_account = 0 THEN 0 ELSE
		(SELECT count(DISTINCT o.reporter_account) FROM reports o WHERE o.target_account = r.target_account) END`

func scanReport(row pgx.Row) (*Report, error) {
	r := &Report{}
	err := row.Scan(&r.ID, &r.Reason, &r.ReporterAccount, &r.ReporterID, &r.ReporterName, &r.TargetAccount, &r.TargetID,
		&r.TargetName, &r.Note, &r.Evidence, &r.CreatedAt, &r.TargetTotal)
	if errors.Is(err, pgx.ErrNoRows) {
		return nil, ErrNotFound
	}
	return r, err
}

// OpenReports, kapanmamış kayıtların en eski limit tanesi ve toplam sayısı.
func (s *Store) OpenReports(ctx context.Context, limit int) ([]*Report, int, error) {
	var total int
	if err := s.db.QueryRow(ctx, `SELECT count(*) FROM reports WHERE closed_at IS NULL`).Scan(&total); err != nil {
		return nil, 0, err
	}
	rows, err := s.db.Query(ctx, `SELECT `+reportColumns+` FROM reports r WHERE r.closed_at IS NULL ORDER BY r.id LIMIT $1`, limit)
	if err != nil {
		return nil, 0, err
	}
	defer rows.Close()
	var out []*Report
	for rows.Next() {
		r, err := scanReport(rows)
		if err != nil {
			return nil, 0, err
		}
		out = append(out, r)
	}
	return out, total, rows.Err()
}

// OpenReport, kapanmamış bir kayıt; yoksa ErrNotFound.
func (s *Store) OpenReport(ctx context.Context, id int64) (*Report, error) {
	return scanReport(s.db.QueryRow(ctx, `SELECT `+reportColumns+` FROM reports r WHERE r.id = $1 AND r.closed_at IS NULL`, id))
}

// SanctionsFor, hesabın son cezaları (yeniden eskiye).
func (s *Store) SanctionsFor(ctx context.Context, accountID int64, limit int) ([]Sanction, error) {
	rows, err := s.db.Query(ctx, `SELECT account_id, char_name, kind, until, reason, by_name, created_at
		FROM sanctions WHERE account_id = $1 ORDER BY id DESC LIMIT $2`, accountID, limit)
	if err != nil {
		return nil, err
	}
	defer rows.Close()
	var out []Sanction
	for rows.Next() {
		var x Sanction
		var until *time.Time
		if err := rows.Scan(&x.AccountID, &x.CharName, &x.Kind, &until, &x.Reason, &x.By, &x.CreatedAt); err != nil {
			return nil, err
		}
		if until != nil {
			x.Until = *until
		}
		out = append(out, x)
	}
	return out, rows.Err()
}

// AddAppeal, kapalı hesabın itirazını yazar. Hesabın bekleyen bir itirazı varsa yazmaz ve false döner.
func (s *Store) AddAppeal(ctx context.Context, accountID int64, username, text string, reason int16) (bool, error) {
	tag, err := s.db.Exec(ctx, `INSERT INTO reports (reason, reporter_account, reporter_name, note)
		SELECT $1, $2, $3, $4 WHERE NOT EXISTS (
			SELECT 1 FROM reports WHERE reporter_account = $2 AND reason = $1 AND closed_at IS NULL)`,
		reason, accountID, username, text)
	return tag.RowsAffected() == 1, err
}

// AppealAnswer, hesabın son itirazına verilen cevap; itiraz yoksa ya da bekliyorsa "".
func (s *Store) AppealAnswer(ctx context.Context, accountID int64, reason int16) (string, error) {
	var a string
	err := s.db.QueryRow(ctx, `SELECT resolution FROM reports WHERE reporter_account = $1 AND reason = $2 AND closed_at IS NOT NULL
		ORDER BY id DESC LIMIT 1`, accountID, reason).Scan(&a)
	if errors.Is(err, pgx.ErrNoRows) {
		return "", nil
	}
	return a, err
}

func insertReport(ctx context.Context, tx pgx.Tx, r Report) error {
	ev := "{}"
	if len(r.Evidence) > 0 {
		ev = string(r.Evidence)
	}
	_, err := tx.Exec(ctx, `INSERT INTO reports (reason, reporter_account, reporter_id, reporter_name, target_account,
		target_id, target_name, note, evidence) VALUES ($1,$2,$3,$4,$5,$6,$7,$8,$9)`,
		r.Reason, r.ReporterAccount, r.ReporterID, r.ReporterName, r.TargetAccount, r.TargetID, r.TargetName, r.Note, ev)
	return err
}

// applyModeration, MarketOp'un şikâyet ve ceza kısmını işlemin içinde yazar.
func applyModeration(ctx context.Context, tx pgx.Tx, op *MarketOp) error {
	for _, r := range op.Reports {
		if err := insertReport(ctx, tx, r); err != nil {
			return err
		}
	}
	for _, c := range op.ReportCloses {
		if _, err := closeTicket(ctx, tx, c.ID, c.By, c.Resolution); err != nil {
			return err
		}
	}
	if len(op.PanelJobs) > 0 {
		if _, err := tx.Exec(ctx, `DELETE FROM panel_jobs WHERE id = ANY($1)`, op.PanelJobs); err != nil {
			return err
		}
	}
	for _, x := range op.Sanctions {
		var until any
		if !x.Until.IsZero() {
			until = x.Until
		}
		q := `UPDATE accounts SET banned_until = $2, ban_reason = $3 WHERE id = $1`
		if x.Kind == SanctionMute || x.Kind == SanctionUnmute {
			q = `UPDATE accounts SET muted_until = $2, mute_reason = $3 WHERE id = $1`
		}
		if _, err := tx.Exec(ctx, q, x.AccountID, until, x.Reason); err != nil {
			return err
		}
		if _, err := tx.Exec(ctx, `INSERT INTO sanctions (account_id, char_name, kind, until, reason, by_name)
			VALUES ($1,$2,$3,$4,$5,$6)`, x.AccountID, x.CharName, x.Kind, until, x.Reason, x.By); err != nil {
			return err
		}
	}
	return nil
}
