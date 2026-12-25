package store

import (
	"context"
	"os"
	"testing"
	"time"

	"github.com/jackc/pgx/v5/pgxpool"

	"mmo/internal/db"
)

// Şikâyet → GM listesi → kapatma, ceza → hesabın durumu ve geçmişi, itiraz tek (MMO_TEST_DB ister).
func TestReportsAndSanctions(t *testing.T) {
	url := os.Getenv("MMO_TEST_DB")
	if url == "" {
		t.Skip("MMO_TEST_DB verilmedi")
	}
	ctx := context.Background()
	pool, err := pgxpool.New(ctx, url)
	if err != nil {
		t.Fatal(err)
	}
	defer pool.Close()
	if err := db.Migrate(ctx, pool); err != nil {
		t.Fatal(err)
	}
	s := &Store{db: pool}
	for _, q := range []string{`DELETE FROM accounts WHERE username IN ('sikayet_a','sikayet_b')`,
		`INSERT INTO accounts (username, password_hash) VALUES ('sikayet_a','x'),('sikayet_b','x')`} {
		if _, err := pool.Exec(ctx, q); err != nil {
			t.Fatal(err)
		}
	}
	a, _ := s.AccountByUsername(ctx, "sikayet_a")
	b, err := s.AccountByUsername(ctx, "sikayet_b")
	if err != nil {
		t.Fatal(err)
	}
	until := time.Now().Add(time.Hour).Truncate(time.Second)
	op := &MarketOp{
		Reports:   []Report{{Reason: 2, ReporterAccount: a.ID, ReporterName: "Ayla", TargetAccount: b.ID, TargetName: "Bora", Note: "bot", Evidence: []byte(`{"x":1}`)}},
		Sanctions: []Sanction{{AccountID: b.ID, CharName: "Bora", Kind: SanctionMute, Until: until, Reason: "küfür", By: "GM"}},
	}
	if err := s.ApplyMarketOp(ctx, op); err != nil {
		t.Fatal(err)
	}
	st, err := s.StandingFor(ctx, b.ID)
	if err != nil || !st.MutedUntil.Equal(until) || st.MuteReason != "küfür" || !st.BannedUntil.IsZero() {
		t.Fatalf("durum yanlış: %+v %v", st, err)
	}
	list, total, err := s.OpenReports(ctx, 100)
	if err != nil || total < 1 {
		t.Fatalf("liste boş: %v", err)
	}
	r := list[len(list)-1]
	if r.TargetName != "Bora" || r.TargetTotal != 1 {
		t.Fatalf("kayıt yanlış: %+v", r)
	}
	if ok, err := s.AddAppeal(ctx, b.ID, "sikayet_b", "bir yanlışlık var", 11); !ok || err != nil {
		t.Fatalf("itiraz yazılmadı: %v", err)
	}
	if ok, _ := s.AddAppeal(ctx, b.ID, "sikayet_b", "bir daha", 11); ok {
		t.Error("bekleyen itiraz varken ikincisi alındı")
	}
	list, _, _ = s.OpenReports(ctx, 100)
	appeal := list[len(list)-1]
	if err := s.ApplyMarketOp(ctx, &MarketOp{
		ReportCloses: []ReportClose{{ID: r.ID, By: "GM", Resolution: "bakıldı"}, {ID: appeal.ID, By: "GM", Resolution: "haklısın"}},
		Sanctions:    []Sanction{{AccountID: b.ID, CharName: "Bora", Kind: SanctionUnmute, By: "GM"}},
	}); err != nil {
		t.Fatal(err)
	}
	// Tiket: açan görür, başkası göremez; kapanana yazılmaz; ekip cevap vermeden sınırsız yazılmaz.
	if tk, m, err := s.OpenTicket(ctx, a.ID, r.ID); err != nil || tk.Status != TicketClosed || !(len(m) == 1 && m[0].Staff && m[0].Body == "bakıldı") {
		t.Errorf("kapanan talep: %+v %+v %v", tk, m, err)
	}
	if _, _, err := s.OpenTicket(ctx, b.ID, r.ID); err != ErrNotFound {
		t.Errorf("başkasının talebi okundu: %v", err)
	}
	if err := s.ReplyTicket(ctx, a.ID, r.ID, "Ayla", "peki"); err != ErrNotFound {
		t.Errorf("kapanan talebe yazıldı: %v", err)
	}
	if n, err := s.UnreadTickets(ctx, b.ID); n != 1 || err != nil {
		t.Errorf("okunmamış %d %v", n, err)
	}
	if err := s.ApplyMarketOp(ctx, &MarketOp{Reports: []Report{{Reason: 10, ReporterAccount: a.ID, ReporterName: "Ayla", Note: "kapı açılmıyor"}}}); err != nil {
		t.Fatal(err)
	}
	tl, err := s.TicketsFor(ctx, a.ID, 10)
	if err != nil || len(tl) != 2 || tl[0].Status != TicketWaiting {
		t.Fatalf("talepler: %+v %v", tl, err)
	}
	for i := range MaxTicketMessages + 1 {
		if err := s.ReplyTicket(ctx, a.ID, tl[0].ID, "Ayla", "bir daha"); (err == ErrTicketFull) != (i == MaxTicketMessages) {
			t.Errorf("%d. yazı: %v", i+1, err)
		}
	}
	if _, err := s.OpenReport(ctx, r.ID); err != ErrNotFound {
		t.Errorf("kapanan kayıt açık görünüyor: %v", err)
	}
	if ans, err := s.AppealAnswer(ctx, b.ID, 11); ans != "haklısın" || err != nil {
		t.Errorf("itiraz cevabı %q %v", ans, err)
	}
	if st, _ := s.StandingFor(ctx, b.ID); time.Now().Before(st.MutedUntil) {
		t.Error("ceza kalkmadı")
	}
	if l, err := s.SanctionsFor(ctx, b.ID, 10); err != nil || len(l) != 2 || l[0].Kind != SanctionUnmute {
		t.Errorf("geçmiş yanlış: %+v %v", l, err)
	}
}
