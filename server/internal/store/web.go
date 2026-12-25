package store

import (
	"context"
	"encoding/json"
	"errors"
	"time"

	"github.com/jackc/pgx/v5"
	"github.com/jackc/pgx/v5/pgconn"
)

// Resmî sitenin ve ekip panelinin okuyup yazdıkları (internal/login/web*.go).

// WebAccount: sitede oturum açan hesabın her istekte okunan hâli.
type WebAccount struct {
	ID           int64
	Username     string
	PasswordHash string
	Support      bool // destek yetkisi
	CreatedAt    time.Time
	DeleteAt     *time.Time
	Standing
}

func (s *Store) WebAccount(ctx context.Context, id int64) (*WebAccount, error) {
	a := &WebAccount{ID: id}
	var ban, mute *time.Time
	err := s.db.QueryRow(ctx, `SELECT username, password_hash, destek, created_at, delete_at, banned_until, ban_reason, muted_until, mute_reason
		FROM accounts WHERE id = $1`, id).Scan(&a.Username, &a.PasswordHash, &a.Support, &a.CreatedAt, &a.DeleteAt, &ban, &a.BanReason, &mute, &a.MuteReason)
	if errors.Is(err, pgx.ErrNoRows) {
		return nil, ErrNotFound
	}
	if ban != nil {
		a.BannedUntil = *ban
	}
	if mute != nil {
		a.MutedUntil = *mute
	}
	return a, err
}

// ---- Destek talepleri ----

// OpenWebTicket, siteden yeni talep açar. charID: cevabın postalanacağı karakter (yoksa 0). Hesabın çok fazla açık
// talebi varsa ErrTicketFull.
func (s *Store) OpenWebTicket(ctx context.Context, r Report) (int64, error) {
	var id int64
	err := pgx.BeginFunc(ctx, s.db, func(tx pgx.Tx) error {
		// Hesap satırı kilitlenir: birlikte gelen istekler sınırı aşamaz.
		if _, err := tx.Exec(ctx, `SELECT 1 FROM accounts WHERE id = $1 FOR UPDATE`, r.ReporterAccount); err != nil {
			return err
		}
		var n int
		if err := tx.QueryRow(ctx, `SELECT count(*) FROM reports WHERE reporter_account = $1 AND closed_at IS NULL`, r.ReporterAccount).Scan(&n); err != nil {
			return err
		}
		if n >= MaxOpenTickets {
			return ErrTicketFull
		}
		return tx.QueryRow(ctx, `INSERT INTO reports (reason, reporter_account, reporter_id, reporter_name, target_account,
			target_id, target_name, note, evidence) VALUES ($1,$2,$3,$4,$5,$6,$7,$8,'{"site": true}') RETURNING id`,
			r.Reason, r.ReporterAccount, r.ReporterID, r.ReporterName, r.TargetAccount, r.TargetID, r.TargetName, r.Note).Scan(&id)
	})
	return id, err
}

// StaffTicket: panelde görünen talep (kanıt ve kişilerle).
type StaffTicket struct {
	Report
	Status    int16
	UpdatedAt time.Time
	ClosedBy  string
}

const staffColumns = reportColumns + `, r.status, r.updated_at, r.closed_by`

func scanStaff(row pgx.Row) (StaffTicket, error) {
	var t StaffTicket
	r := &t.Report
	err := row.Scan(&r.ID, &r.Reason, &r.ReporterAccount, &r.ReporterID, &r.ReporterName, &r.TargetAccount, &r.TargetID,
		&r.TargetName, &r.Note, &r.Evidence, &r.CreatedAt, &r.TargetTotal, &t.Status, &t.UpdatedAt, &t.ClosedBy)
	if errors.Is(err, pgx.ErrNoRows) {
		err = ErrNotFound
	}
	return t, err
}

// StaffTickets, verilen durumdaki talepler. Bekleyenler en uzun bekleyenden, öbürleri en son yazılandan başlar.
func (s *Store) StaffTickets(ctx context.Context, status int16, limit, offset int) ([]StaffTicket, error) {
	order := `r.updated_at DESC, r.id DESC`
	if status == TicketWaiting {
		order = `r.updated_at, r.id`
	}
	rows, err := s.db.Query(ctx, `SELECT `+staffColumns+` FROM reports r WHERE r.status = $1 ORDER BY `+order+` LIMIT $2 OFFSET $3`, status, limit, offset)
	if err != nil {
		return nil, err
	}
	return pgx.CollectRows(rows, func(r pgx.CollectableRow) (StaffTicket, error) { return scanStaff(r) })
}

// TicketCounts: durum başına talep sayısı.
func (s *Store) TicketCounts(ctx context.Context) ([3]int, error) {
	var n [3]int
	rows, err := s.db.Query(ctx, `SELECT status, count(*) FROM reports GROUP BY status`)
	if err != nil {
		return n, err
	}
	var st int16
	var c int
	_, err = pgx.ForEachRow(rows, []any{&st, &c}, func() error {
		if st >= 0 && int(st) < len(n) {
			n[st] = c
		}
		return nil
	})
	return n, err
}

func (s *Store) StaffTicket(ctx context.Context, id int64) (StaffTicket, []TicketMessage, error) {
	t, err := scanStaff(s.db.QueryRow(ctx, `SELECT `+staffColumns+` FROM reports r WHERE r.id = $1`, id))
	if err != nil {
		return t, nil, err
	}
	m, err := s.TicketMessages(ctx, id)
	return t, m, err
}

// StaffReply, ekibin cevabını yazar; kapat ise talep onunla kapanır. mail: oyuncuya gidecek haber (nil: gitmez). Talep
// kapalıysa ErrNotFound.
func (s *Store) StaffReply(ctx context.Context, id int64, by, body string, kapat bool, mail *MailJob) error {
	return pgx.BeginFunc(ctx, s.db, func(tx pgx.Tx) error {
		if kapat {
			ok, err := closeTicket(ctx, tx, id, by, body)
			if err == nil && !ok {
				err = ErrNotFound
			}
			if err != nil {
				return err
			}
		} else {
			tag, err := tx.Exec(ctx, `UPDATE reports SET status = 1, updated_at = now(), unread = TRUE WHERE id = $1 AND closed_at IS NULL`, id)
			if err != nil {
				return err
			}
			if tag.RowsAffected() == 0 {
				return ErrNotFound
			}
			if err := insertTicketMessage(ctx, tx, id, true, by, body); err != nil {
				return err
			}
		}
		if mail == nil {
			return nil
		}
		return insertJob(ctx, tx, JobMail, mail)
	})
}

// ---- Oyun sunucusuna işler ----

const (
	JobMail     = "posta"
	JobSanction = "ceza"
)

type PanelJob struct {
	ID      int64
	Kind    string
	Payload []byte
}

// MailJob: ekipten bir karaktere posta; hesap oyundaysa Taleplerim'deki nokta da yanar.
type MailJob struct {
	Account int64  `json:"hesap"`
	Char    int64  `json:"karakter"`
	Title   string `json:"baslik"`
	Body    string `json:"yazi"`
}

// SanctionJob: panelden verilen ya da kaldırılan ceza.
type SanctionJob struct {
	Account int64     `json:"hesap"`
	Char    int64     `json:"karakter"`
	Name    string    `json:"ad"`
	Kind    string    `json:"tur"`
	Until   time.Time `json:"bitis"`
	Reason  string    `json:"sebep"`
	By      string    `json:"veren"`
}

type execer interface {
	Exec(ctx context.Context, sql string, args ...any) (pgconn.CommandTag, error)
}

func insertJob(ctx context.Context, tx execer, kind string, payload any) error {
	js, err := json.Marshal(payload)
	if err != nil {
		return err
	}
	_, err = tx.Exec(ctx, `INSERT INTO panel_jobs (kind, payload) VALUES ($1, $2)`, kind, js)
	return err
}

func (s *Store) AddSanctionJob(ctx context.Context, j SanctionJob) error {
	return insertJob(ctx, s.db, JobSanction, j)
}

func (s *Store) PanelJobs(ctx context.Context, limit int) ([]PanelJob, error) {
	rows, err := s.db.Query(ctx, `SELECT id, kind, payload FROM panel_jobs ORDER BY id LIMIT $1`, limit)
	if err != nil {
		return nil, err
	}
	return pgx.CollectRows(rows, pgx.RowToStructByPos[PanelJob])
}

// ---- Ekip ----

// SupportStaff: destek yetkisi olan hesapların kullanıcı adları.
func (s *Store) SupportStaff(ctx context.Context) ([]string, error) {
	rows, err := s.db.Query(ctx, `SELECT username FROM accounts WHERE destek ORDER BY lower(username)`)
	if err != nil {
		return nil, err
	}
	return pgx.CollectRows(rows, pgx.RowTo[string])
}

func (s *Store) SetSupport(ctx context.Context, username string, on bool) error {
	tag, err := s.db.Exec(ctx, `UPDATE accounts SET destek = $2 WHERE lower(username) = lower($1)`, username, on)
	if err == nil && tag.RowsAffected() == 0 {
		err = ErrNotFound
	}
	return err
}

// ---- Haberler ----

const (
	NewsNotice = 1
	NewsEvent  = 2
	NewsUpdate = 3
)

type News struct {
	ID          int64
	Kind        int16
	Title       string
	Summary     string
	Body        string
	Image       string
	Author      string
	PublishedAt time.Time
	Hidden      bool
}

const newsColumns = `id, kind, title, summary, body, image, author, published_at, hidden`

// ListNews: kind 0 hepsi; hidden: gizliler ve ileri tarihliler de (panel).
func (s *Store) ListNews(ctx context.Context, kind int16, hidden bool, limit, offset int) ([]News, error) {
	rows, err := s.db.Query(ctx, `SELECT `+newsColumns+` FROM news WHERE ($1 = 0 OR kind = $1)
		AND ($2 OR (NOT hidden AND published_at <= now())) ORDER BY published_at DESC, id DESC LIMIT $3 OFFSET $4`, kind, hidden, limit, offset)
	if err != nil {
		return nil, err
	}
	return pgx.CollectRows(rows, pgx.RowToStructByPos[News])
}

func (s *Store) NewsByID(ctx context.Context, id int64) (News, error) {
	rows, err := s.db.Query(ctx, `SELECT `+newsColumns+` FROM news WHERE id = $1`, id)
	if err != nil {
		return News{}, err
	}
	n, err := pgx.CollectExactlyOneRow(rows, pgx.RowToStructByPos[News])
	if errors.Is(err, pgx.ErrNoRows) {
		err = ErrNotFound
	}
	return n, err
}

// SaveNews: ID 0 ise yeni haber. Yayın tarihi yeni haberde şimdidir, düzeltmede değişmez.
func (s *Store) SaveNews(ctx context.Context, n News) (int64, error) {
	if n.ID == 0 {
		err := s.db.QueryRow(ctx, `INSERT INTO news (kind, title, summary, body, image, author, hidden) VALUES ($1,$2,$3,$4,$5,$6,$7) RETURNING id`,
			n.Kind, n.Title, n.Summary, n.Body, n.Image, n.Author, n.Hidden).Scan(&n.ID)
		return n.ID, err
	}
	tag, err := s.db.Exec(ctx, `UPDATE news SET kind = $2, title = $3, summary = $4, body = $5, image = $6, hidden = $7 WHERE id = $1`,
		n.ID, n.Kind, n.Title, n.Summary, n.Body, n.Image, n.Hidden)
	if err == nil && tag.RowsAffected() == 0 {
		err = ErrNotFound
	}
	return n.ID, err
}

// ---- Sıralama ----

// RankRow: sıralamada bir karakter. Points: seviye sıralamasında 0, PvP'de puan.
type RankRow struct {
	Name    string
	Class   int16
	Faction int16
	Level   int32
	Clan    string
	Points  int64
}

type ClanRank struct {
	Name    string
	Faction int16
	XP      int64
	Members int
	Leader  string
}

const (
	RankLevel   = "seviye"
	RankPvPWeek = "pvp"
	RankPvPAll  = "pvp-toplam"
)

// Ranking: silinen, kapalı hesaptaki ve yönetici karakterleri (haric) sıralamaya girmez. week: PvPWeek'in haftası.
func (s *Store) Ranking(ctx context.Context, tur, week string, haric []string, limit int) ([]RankRow, error) {
	points, where, order := `0::bigint`, `TRUE`, `c.level DESC, c.exp DESC, c.id`
	switch tur {
	case RankPvPWeek:
		points = `(c.progress->'pvp'->>'hafta_puan')::bigint`
		where = `c.progress->'pvp'->>'hafta' = $2 AND ` + points + ` > 0`
		order = points + ` DESC, c.id`
	case RankPvPAll:
		points = `(c.progress->'pvp'->>'toplam')::bigint`
		where = points + ` > 0`
		order = points + ` DESC, c.id`
	}
	rows, err := s.db.Query(ctx, `SELECT c.name, c.class, c.faction, c.level, coalesce(k.name, ''), `+points+`
		FROM characters c JOIN accounts a ON a.id = c.account_id
		LEFT JOIN clan_members m ON m.character_id = c.id LEFT JOIN clans k ON k.id = m.clan_id
		WHERE c.deleted_at IS NULL AND (a.banned_until IS NULL OR a.banned_until < now()) AND NOT lower(c.name) = ANY($1)
		AND $2::text IS NOT NULL AND `+where+` ORDER BY `+order+` LIMIT $3`, haric, week, limit)
	if err != nil {
		return nil, err
	}
	return pgx.CollectRows(rows, pgx.RowToStructByPos[RankRow])
}

func (s *Store) ClanRanking(ctx context.Context, limit int) ([]ClanRank, error) {
	rows, err := s.db.Query(ctx, `SELECT k.name, k.faction, k.xp, count(m.character_id)::int,
			coalesce((SELECT c.name FROM clan_members l JOIN characters c ON c.id = l.character_id WHERE l.clan_id = k.id AND l.role = 2 LIMIT 1), '')
		FROM clans k LEFT JOIN clan_members m ON m.clan_id = k.id GROUP BY k.id ORDER BY k.xp DESC, k.id LIMIT $1`, limit)
	if err != nil {
		return nil, err
	}
	return pgx.CollectRows(rows, pgx.RowToStructByPos[ClanRank])
}
