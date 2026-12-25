package store

import (
	"context"
	"errors"
	"time"

	"github.com/jackc/pgx/v5"
)

// Destek talepleri (tiket): reports satırı ve altındaki yazışma (report_messages).

const (
	TicketWaiting  = 0 // ekibi bekliyor
	TicketAnswered = 1 // cevaplandı, söz oyuncuda
	TicketClosed   = 2

	// MaxTicketMessages: oyuncu ekip cevap vermeden bir talebe art arda en çok bu kadar yazar.
	MaxTicketMessages = 5
	// MaxOpenTickets: bir hesabın aynı anda kapanmamış talebi (oyuncu şikâyetleri dahil).
	MaxOpenTickets = 20
)

var ErrTicketFull = errors.New("ekip cevap vermeden daha fazla yazılamaz")

// Ticket: oyuncunun gördüğü hâliyle talep. Kanıt ve yetkilinin adı burada yoktur.
type Ticket struct {
	ID         int64
	Reason     int16
	TargetName string
	Note       string
	Status     int16
	Unread     bool
	CreatedAt  time.Time
	UpdatedAt  time.Time
}

type TicketMessage struct {
	Staff     bool
	Author    string // ekipten yazanın adı: yalnız ekibe gösterilir
	Body      string
	CreatedAt time.Time
}

const ticketColumns = `id, reason, target_name, note, status, unread, created_at, updated_at`

func scanTicket(row pgx.Row) (Ticket, error) {
	var t Ticket
	err := row.Scan(&t.ID, &t.Reason, &t.TargetName, &t.Note, &t.Status, &t.Unread, &t.CreatedAt, &t.UpdatedAt)
	if errors.Is(err, pgx.ErrNoRows) {
		err = ErrNotFound
	}
	return t, err
}

// TicketsFor, hesabın talepleri: önce kapanmayanlar, sonra son yazılana göre.
func (s *Store) TicketsFor(ctx context.Context, accountID int64, limit int) ([]Ticket, error) {
	rows, err := s.db.Query(ctx, `SELECT `+ticketColumns+` FROM reports WHERE reporter_account = $1
		ORDER BY (status = 2), updated_at DESC, id DESC LIMIT $2`, accountID, limit)
	if err != nil {
		return nil, err
	}
	return pgx.CollectRows(rows, func(r pgx.CollectableRow) (Ticket, error) { return scanTicket(r) })
}

// UnreadTickets: ekibin yazıp oyuncunun açmadığı talep sayısı.
func (s *Store) UnreadTickets(ctx context.Context, accountID int64) (int, error) {
	var n int
	err := s.db.QueryRow(ctx, `SELECT count(*) FROM reports WHERE reporter_account = $1 AND unread`, accountID).Scan(&n)
	return n, err
}

// OpenTicket, oyuncunun kendi talebini yazışmasıyla okur ve okundu sayar. Başkasınınki ErrNotFound.
func (s *Store) OpenTicket(ctx context.Context, accountID, id int64) (Ticket, []TicketMessage, error) {
	t, err := scanTicket(s.db.QueryRow(ctx, `UPDATE reports SET unread = FALSE WHERE id = $1 AND reporter_account = $2
		RETURNING `+ticketColumns, id, accountID))
	if err != nil {
		return t, nil, err
	}
	m, err := s.TicketMessages(ctx, id)
	return t, m, err
}

func (s *Store) TicketMessages(ctx context.Context, id int64) ([]TicketMessage, error) {
	rows, err := s.db.Query(ctx, `SELECT staff, author, body, created_at FROM report_messages WHERE report_id = $1 ORDER BY id`, id)
	if err != nil {
		return nil, err
	}
	return pgx.CollectRows(rows, pgx.RowToStructByPos[TicketMessage])
}

// ReplyTicket, oyuncunun talebine yazdığı yeni satır; talep yeniden ekibin sırasına girer. Kapanmışsa ErrNotFound,
// ekip cevap vermeden çok yazdıysa ErrTicketFull.
func (s *Store) ReplyTicket(ctx context.Context, accountID, id int64, author, body string) error {
	return pgx.BeginFunc(ctx, s.db, func(tx pgx.Tx) error {
		tag, err := tx.Exec(ctx, `UPDATE reports SET status = 0, updated_at = now(), unread = FALSE
			WHERE id = $1 AND reporter_account = $2 AND closed_at IS NULL`, id, accountID)
		if err != nil {
			return err
		}
		if tag.RowsAffected() == 0 {
			return ErrNotFound
		}
		var n int
		if err := tx.QueryRow(ctx, `SELECT count(*) FROM report_messages WHERE report_id = $1 AND NOT staff
			AND id > coalesce((SELECT max(id) FROM report_messages WHERE report_id = $1 AND staff), 0)`, id).Scan(&n); err != nil {
			return err
		}
		if n >= MaxTicketMessages {
			return ErrTicketFull
		}
		return insertTicketMessage(ctx, tx, id, false, author, body)
	})
}

func insertTicketMessage(ctx context.Context, tx pgx.Tx, id int64, staff bool, author, body string) error {
	_, err := tx.Exec(ctx, `INSERT INTO report_messages (report_id, staff, author, body) VALUES ($1, $2, $3, $4)`, id, staff, author, body)
	return err
}

// closeTicket, talebi sonucuyla kapatır; zaten kapalıysa false.
func closeTicket(ctx context.Context, tx pgx.Tx, id int64, by, resolution string) (bool, error) {
	tag, err := tx.Exec(ctx, `UPDATE reports SET closed_at = now(), closed_by = $2, resolution = $3, status = 2,
		updated_at = now(), unread = TRUE WHERE id = $1 AND closed_at IS NULL`, id, by, resolution)
	if err != nil || tag.RowsAffected() == 0 {
		return false, err
	}
	return true, insertTicketMessage(ctx, tx, id, true, by, resolution)
}

// OpenTicketCount: hesabın kapanmamış talepleri.
func (s *Store) OpenTicketCount(ctx context.Context, accountID int64) (int, error) {
	var n int
	err := s.db.QueryRow(ctx, `SELECT count(*) FROM reports WHERE reporter_account = $1 AND closed_at IS NULL`, accountID).Scan(&n)
	return n, err
}
