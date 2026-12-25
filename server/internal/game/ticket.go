package game

import (
	"context"
	"errors"
	"fmt"
	"time"
	"unicode/utf8"

	"mmo/internal/pb"
	"mmo/internal/store"
)

// Destek talepleri (tiket): oyuncunun Ayarlar → Destek → Taleplerim ekranı. Talep handleReport'ta açılır; yazışma
// veritabanındadır, dünya döngüsü yalnız isteği ve cevabı taşır.

const (
	ticketListMax  = 30
	ticketReplyMax = 500
	ticketReplyMin = 2
)

// TicketStore: taleplerin okunması ve oyuncunun yazması (sunucuda store.Store).
type TicketStore interface {
	TicketsFor(ctx context.Context, accountID int64, limit int) ([]store.Ticket, error)
	OpenTicket(ctx context.Context, accountID, id int64) (store.Ticket, []store.TicketMessage, error)
	ReplyTicket(ctx context.Context, accountID, id int64, author, body string) error
	UnreadTickets(ctx context.Context, accountID int64) (int, error)
}

// ticketAsync, işi veritabanında arka planda yapar, sonucu dünya döngüsünde oyuncuya yollar (nil: yollanmaz).
func (w *World) ticketAsync(p *Player, work func(ctx context.Context) (*pb.TicketState, error)) {
	if w.mod == nil {
		return
	}
	charID := p.char.ID
	done := func(st *pb.TicketState, err error) {
		if err != nil {
			w.log.Error("destek talebi okunamadı", "hata", err)
			st = &pb.TicketState{Message: "Talebin şu an açılamıyor, biraz sonra tekrar dene."}
		}
		if q := w.byChar[charID]; st != nil && q != nil && q.conn != nil {
			q.conn.Send(&pb.Envelope{Payload: &pb.Envelope_TicketState{TicketState: st}})
		}
	}
	if w.lookupSync {
		done(work(context.Background()))
		return
	}
	go func() {
		ctx, cancel := context.WithTimeout(context.Background(), 5*time.Second)
		st, err := work(ctx)
		cancel()
		w.Post(evCall{fn: func() { done(st, err) }})
	}()
}

func (w *World) handleTicket(p *Player, req *pb.TicketRequest) {
	acc, name, mod := p.char.AccountID, p.Name, w.mod
	if req.Id == 0 {
		w.ticketAsync(p, func(ctx context.Context) (*pb.TicketState, error) {
			l, err := mod.TicketsFor(ctx, acc, ticketListMax)
			if err != nil {
				return nil, err
			}
			st := &pb.TicketState{List: true}
			for _, t := range l {
				st.Tickets = append(st.Tickets, ticketMsg(t, nil))
				if t.Unread {
					st.Unread++
				}
			}
			return st, nil
		})
		return
	}
	reply := cleanText(req.Reply, true)
	id := req.Id
	if req.Reply != "" {
		if n := utf8.RuneCountInString(reply); n < ticketReplyMin || n > ticketReplyMax {
			w.ticketAsync(p, func(context.Context) (*pb.TicketState, error) {
				return &pb.TicketState{Message: fmt.Sprintf("Yazın en fazla %d harf olabilir.", ticketReplyMax)}, nil
			})
			return
		}
	}
	w.ticketAsync(p, func(ctx context.Context) (*pb.TicketState, error) {
		st := &pb.TicketState{}
		if reply != "" {
			switch err := mod.ReplyTicket(ctx, acc, id, name, reply); {
			case errors.Is(err, store.ErrTicketFull):
				st.Message = "Ekibimiz cevap verene kadar bu talebe daha fazla yazamazsın."
			case errors.Is(err, store.ErrNotFound):
				st.Message = "Bu talep kapanmış. Gerekirse yenisini aç."
			case err != nil:
				return nil, err
			}
		}
		t, msgs, err := mod.OpenTicket(ctx, acc, id)
		if errors.Is(err, store.ErrNotFound) {
			return &pb.TicketState{Message: "Böyle bir talebin yok."}, nil
		}
		if err != nil {
			return nil, err
		}
		st.Open = ticketMsg(t, msgs)
		n, err := mod.UnreadTickets(ctx, acc)
		st.Unread = int32(n)
		return st, err
	})
}

// ticketBadge, girişte okunmamış ekip cevabı varsa haber verir.
func (w *World) ticketBadge(p *Player) {
	acc, mod := p.char.AccountID, w.mod
	w.ticketAsync(p, func(ctx context.Context) (*pb.TicketState, error) {
		n, err := mod.UnreadTickets(ctx, acc)
		if err != nil {
			w.log.Error("okunmamış talepler okunamadı", "hata", err)
			return nil, nil
		}
		if n == 0 {
			return nil, nil
		}
		return &pb.TicketState{Unread: int32(n)}, nil
	})
}

func ticketMsg(t store.Ticket, msgs []store.TicketMessage) *pb.Ticket {
	m := &pb.Ticket{Id: t.ID, Reason: pb.ReportReason(t.Reason), TargetName: t.TargetName, Note: t.Note, Status: int32(t.Status),
		Unread: t.Unread, CreatedMs: t.CreatedAt.UnixMilli(), UpdatedMs: t.UpdatedAt.UnixMilli()}
	for _, x := range msgs {
		m.Messages = append(m.Messages, &pb.TicketMessage{Staff: x.Staff, Body: x.Body, AtMs: x.CreatedAt.UnixMilli()})
	}
	return m
}
