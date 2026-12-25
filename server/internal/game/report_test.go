package game

import (
	"context"
	"strings"
	"testing"
	"time"

	"mmo/internal/pb"
	"mmo/internal/session"
	"mmo/internal/store"
)

// fakeMod: veritabanı yerine tek açık kayıt.
type fakeMod struct {
	r       *store.Report
	replies []string
}

func (f *fakeMod) TicketsFor(context.Context, int64, int) ([]store.Ticket, error) {
	return []store.Ticket{{ID: f.r.ID, Reason: f.r.Reason, Note: f.r.Note, Status: store.TicketAnswered, Unread: true}}, nil
}
func (f *fakeMod) UnreadTickets(context.Context, int64) (int, error) { return 0, nil }
func (f *fakeMod) OpenTicket(_ context.Context, acc, id int64) (store.Ticket, []store.TicketMessage, error) {
	if acc != f.r.ReporterAccount || id != f.r.ID {
		return store.Ticket{}, nil, store.ErrNotFound
	}
	msgs := []store.TicketMessage{{Staff: true, Author: "Yavuz", Body: "bakıyoruz"}}
	for _, r := range f.replies {
		msgs = append(msgs, store.TicketMessage{Body: r})
	}
	return store.Ticket{ID: id, Note: f.r.Note}, msgs, nil
}
func (f *fakeMod) ReplyTicket(_ context.Context, acc, id int64, _, body string) error {
	if acc != f.r.ReporterAccount || id != f.r.ID {
		return store.ErrNotFound
	}
	if len(f.replies) >= store.MaxTicketMessages {
		return store.ErrTicketFull
	}
	f.replies = append(f.replies, body)
	return nil
}

func TestTicketScreen(t *testing.T) {
	w, a, ca, _, _ := friendPair(t)
	w.lookupSync = true
	f := &fakeMod{r: &store.Report{ID: 7, Reason: 10, ReporterAccount: a.char.AccountID, Note: "kapı açılmıyor"}}
	w.SetModStore(f)
	ask := func(req *pb.TicketRequest) *pb.TicketState {
		ca.drain()
		w.handleTicket(a, req)
		env := findPacket(ca, func(e *pb.Envelope) bool { return e.GetTicketState() != nil })
		if env == nil {
			t.Fatal("cevap yok")
		}
		return env.GetTicketState()
	}
	if s := ask(&pb.TicketRequest{}); !s.List || len(s.Tickets) != 1 || s.Tickets[0].Id != 7 || s.Unread != 1 {
		t.Errorf("liste yanlış: %v", s)
	}
	if s := ask(&pb.TicketRequest{Id: 7, Reply: " hâlâ açılmıyor "}); s.Open == nil || len(s.Open.Messages) != 2 || s.Open.Messages[1].Body != "hâlâ açılmıyor" {
		t.Errorf("yazışma yanlış: %v", s)
	}
	if s := ask(&pb.TicketRequest{Id: 7, Reply: strings.Repeat("a", ticketReplyMax+1)}); s.Message == "" || len(f.replies) != 1 {
		t.Errorf("uzun yazı alındı: %v", s)
	}
	for range store.MaxTicketMessages {
		ask(&pb.TicketRequest{Id: 7, Reply: "bir daha"})
	}
	if s := ask(&pb.TicketRequest{Id: 7, Reply: "bir daha"}); s.Message == "" || s.Open == nil {
		t.Errorf("sınır söylenmedi: %v", s)
	}
	if s := ask(&pb.TicketRequest{Id: 8}); s.Open != nil || s.Message == "" {
		t.Errorf("başkasının talebi açıldı: %v", s)
	}
}

func (f *fakeMod) OpenReports(context.Context, int) ([]*store.Report, int, error) {
	return []*store.Report{f.r}, 1, nil
}
func (f *fakeMod) OpenReport(_ context.Context, id int64) (*store.Report, error) {
	if id != f.r.ID {
		return nil, store.ErrNotFound
	}
	return f.r, nil
}
func (f *fakeMod) SanctionsFor(context.Context, int64, int) ([]store.Sanction, error) {
	return nil, nil
}

func reportAnswer(tc *testClient) *pb.ReportResult {
	env := findPacket(tc, func(e *pb.Envelope) bool { return e.GetReportResult() != nil })
	if env == nil {
		return nil
	}
	return env.GetReportResult()
}

func say(w *World, p *Player, ch pb.ChatChannel, to, text string) {
	p.lastChat = time.Time{}
	w.handleChat(p, &pb.ChatSend{Channel: ch, TargetName: to, Text: text})
}

func chatText(tc *testClient, ch pb.ChatChannel) string {
	env := findPacket(tc, func(e *pb.Envelope) bool { return e.GetChatMsg() != nil && e.GetChatMsg().Channel == ch })
	if env == nil {
		return ""
	}
	return env.GetChatMsg().Text
}

func TestReportCollectsEvidenceAndLimits(t *testing.T) {
	w, a, ca, b, cb := friendPair(t)
	c, _ := join(t, w, 3, "Cem", 100, 100)
	say(w, b, pb.ChatChannel_CHAT_GLOBAL, "", "genelde yazdım")
	say(w, b, pb.ChatChannel_CHAT_WHISPER, "Ayla", "sana özel")
	say(w, b, pb.ChatChannel_CHAT_WHISPER, "Cem", "gizli konuşma")
	req := &pb.ReportRequest{Reason: pb.ReportReason_REPORT_ABUSE, TargetName: "bora", Note: "küfür etti"}
	w.handleReport(a, req)
	if r := reportAnswer(ca); r == nil || !r.Ok {
		t.Fatalf("şikâyet kabul edilmedi: %v", r)
	}
	op := lastOp(t, w)
	if len(op.Reports) != 1 || op.Reports[0].TargetID != b.char.ID || op.Reports[0].Note != "küfür etti" {
		t.Fatalf("kayıt yanlış: %+v", op.Reports)
	}
	ev := string(op.Reports[0].Evidence)
	if !strings.Contains(ev, "genelde yazdım") || !strings.Contains(ev, "sana özel") {
		t.Errorf("kanıtta sohbet yok: %s", ev)
	}
	if strings.Contains(ev, "gizli konuşma") {
		t.Error("başkasına yazılan fısıltı kanıta girdi")
	}
	if findPacket(cb, func(e *pb.Envelope) bool { return e.GetReportResult() != nil }) != nil {
		t.Error("şikâyet edilen haberdar oldu")
	}
	// Aynı kişi aynı sebeple bir kez.
	w.handleReport(a, req)
	if r := reportAnswer(ca); r == nil || r.Ok {
		t.Error("aynı şikâyet ikinci kez alındı")
	}
	w.handleReport(a, &pb.ReportRequest{Reason: pb.ReportReason_REPORT_ABUSE, TargetId: a.ID})
	if r := reportAnswer(ca); r == nil || r.Ok {
		t.Error("kendini şikâyet edebildi")
	}
	for range reportsPerHour {
		w.handleReport(c, &pb.ReportRequest{Reason: pb.ReportReason_REPORT_BUG, Note: "duvardan geçemiyorum"})
	}
	n := len(w.reportLog[c.char.AccountID])
	w.handleReport(c, &pb.ReportRequest{Reason: pb.ReportReason_REPORT_BUG, Note: "duvardan geçemiyorum"})
	if n != reportsPerHour || len(w.reportLog[c.char.AccountID]) != reportsPerHour {
		t.Errorf("saatlik sınır işlemedi: %d", n)
	}
}

func TestMuteStopsPublicChatOnly(t *testing.T) {
	w, a, ca, b, cb := friendPair(t)
	gm, cg := join(t, w, 3, "Gm", 100, 100)
	gm.gm = true
	w.handleGMCommand(gm, "/sustur Bora 30 Küfür ve Hakaret")
	if !sawSystem(cb, "Küfür ve Hakaret") {
		t.Fatal("susturulana sebep söylenmedi")
	}
	op := lastOp(t, w)
	if len(op.Sanctions) != 1 || op.Sanctions[0].Kind != store.SanctionMute || op.Sanctions[0].Reason != "Küfür ve Hakaret" || len(op.Mails) != 1 {
		t.Fatalf("ceza kaydı yanlış: %+v", op)
	}
	ca.drain()
	say(w, b, pb.ChatChannel_CHAT_GLOBAL, "", "merhaba")
	if !strings.Contains(errorText(cb), "Küfür ve Hakaret") {
		t.Error("cezalıya sebep gösterilmedi")
	}
	if chatText(ca, pb.ChatChannel_CHAT_GLOBAL) != "" {
		t.Error("cezalının mesajı gitti")
	}
	// Yeniden girince veritabanı henüz yazılmamış olsa da ceza sürer.
	w.removePlayer(b, "test")
	b, cb = join(t, w, 2, "Bora", 300, 300)
	if b.muteText(time.Now()) == "" {
		t.Error("ceza yeniden girişte kalktı")
	}
	w.handleGMCommand(gm, "/konustur bora")
	say(w, b, pb.ChatChannel_CHAT_GLOBAL, "", "merhaba")
	if chatText(ca, pb.ChatChannel_CHAT_GLOBAL) != "merhaba" {
		t.Error("ceza kalkınca mesaj gitmedi")
	}
	cg.drain()
	w.handleGMCommand(gm, "/sustur Bora 30")
	if !sawSystem(cg, "Kullanım") {
		t.Error("sebepsiz ceza verilebildi")
	}
	_ = a
}

func TestBanRemovesAndBlocksRejoin(t *testing.T) {
	w, _, _, b, _ := friendPair(t)
	gm, _ := join(t, w, 3, "Gm", 100, 100)
	gm.gm = true
	w.handleGMCommand(gm, "/ban Bora 3 Hile programı")
	if w.byAccount[b.char.AccountID] != nil {
		t.Fatal("cezalı oyunda kaldı")
	}
	r := w.join(evJoin{ticket: session.WorldTicket{AccountID: b.char.AccountID, CharacterID: b.char.ID}, char: b.char})
	if r.resp.GetEnterWorldResp().GetResult() != pb.ResultCode_ERR_ACCOUNT_BANNED {
		t.Fatalf("cezalı yeniden girdi: %v", r.resp)
	}
	w.handleGMCommand(gm, "/ban Gm 3 kendim")
	if w.byAccount[gm.char.AccountID] == nil {
		t.Error("GM kendini attı")
	}
}

func TestChatFilterAndBlock(t *testing.T) {
	w, a, ca, b, cb := friendPair(t)
	say(w, b, pb.ChatChannel_CHAT_GLOBAL, "", "ucuz gold www.goldsatis.com")
	if errorText(cb) == "" || chatText(ca, pb.ChatChannel_CHAT_GLOBAL) != "" {
		t.Error("reklam geçti")
	}
	say(w, b, pb.ChatChannel_CHAT_GLOBAL, "", "parti arıyorum")
	say(w, b, pb.ChatChannel_CHAT_GLOBAL, "", "parti arıyorum")
	if chatText(ca, pb.ChatChannel_CHAT_GLOBAL) == "" || chatText(ca, pb.ChatChannel_CHAT_GLOBAL) != "" {
		t.Error("aynı mesaj bir kez gitmeliydi")
	}
	a.blocks[b.char.ID] = b.Name
	say(w, b, pb.ChatChannel_CHAT_GLOBAL, "", "beni duyuyor musun")
	if chatText(ca, pb.ChatChannel_CHAT_GLOBAL) != "" {
		t.Error("engellenenin mesajı göründü")
	}
	if chatText(cb, pb.ChatChannel_CHAT_GLOBAL) == "" {
		t.Error("yazan kendi mesajını görmedi")
	}
}

func TestCloseReportMailsReporter(t *testing.T) {
	w, a, _, b, _ := friendPair(t)
	gm, cg := join(t, w, 3, "Gm", 100, 100)
	gm.gm = true
	w.lookupSync = true
	w.SetModStore(&fakeMod{r: &store.Report{ID: 12, Reason: 2, ReporterID: a.char.ID, ReporterName: a.Name, TargetName: b.Name, TargetTotal: 1, Evidence: []byte("{}")}})
	cg.drain()
	w.handleGMCommand(gm, "/sikayetler")
	if !sawSystem(cg, "#12 hile/bot") {
		t.Error("liste görünmedi")
	}
	w.handleGMCommand(gm, "/kapat 12 İncelendi, hile bulunmadı.")
	op := lastOp(t, w)
	if len(op.ReportCloses) != 1 || op.ReportCloses[0].ID != 12 || len(op.Mails) != 1 || op.Mails[0].RecipientID != a.char.ID {
		t.Fatalf("kapatma yanlış: %+v", op)
	}
}
