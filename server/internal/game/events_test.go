package game

import (
	"testing"
	"time"

	"mmo/internal/pb"
	"mmo/internal/session"
	"mmo/internal/store"
)

func TestNextEventTime(t *testing.T) {
	w := testWorld()
	cfg := w.data.Events[0]
	now := time.Date(2026, 12, 15, 21, 0, 0, 0, istanbul)
	if got := nextEventTime(cfg, now); got.Hour() != 22 || got.Day() != 15 {
		t.Fatalf("21:00'dan sonra 22:00 olmalı: %v", got)
	}
	now = time.Date(2026, 12, 15, 23, 0, 0, 0, istanbul)
	if got := nextEventTime(cfg, now); got.Hour() != 20 || got.Day() != 16 {
		t.Fatalf("23:00'dan sonra ertesi gün 20:00 olmalı: %v", got)
	}
}

func waitInvite(t *testing.T, tc *testClient) *pb.EventInvite {
	t.Helper()
	for i := 0; i < 50; i++ {
		if inv := tc.next(t).GetEventInvite(); inv != nil {
			return inv
		}
	}
	t.Fatal("davet gelmedi")
	return nil
}

func TestEventInviteJoinAndReturn(t *testing.T) {
	w := testWorld()
	w.setupEvents(time.Now())
	ev := w.timedEvents[0]
	a, ta := join(t, w, 1, "Ayse", 300, 300)
	b, _ := join(t, w, 2, "Veli", 310, 300)
	low, tl := join(t, w, 3, "Cirak", 320, 300)
	a.Level, b.Level, low.Level = 12, 12, 1
	ta.drain()
	tl.drain()

	ev.next = time.Now().Add(-time.Second)
	w.updateEvents(time.Now())
	if ev.phase != evInvite {
		t.Fatal("davet aşamasına geçmeli")
	}
	inv := waitInvite(t, ta)
	if inv.EventId != ev.cfg.Kod || inv.AcceptUntilMs <= time.Now().UnixMilli() {
		t.Fatalf("davet eksik: %+v", inv)
	}
	select {
	case env := <-tl.in:
		if env.GetEventInvite() != nil {
			t.Fatal("seviyesi düşük oyuncu davet almamalı")
		}
	case <-time.After(50 * time.Millisecond):
	}

	w.handleEventReply(a, &pb.EventReply{EventId: ev.cfg.Kod, Accept: true})
	w.handleEventReply(b, &pb.EventReply{EventId: ev.cfg.Kod, Accept: false})
	w.handleEventReply(low, &pb.EventReply{EventId: ev.cfg.Kod, Accept: true})
	if w.data.MapAt(a.X, a.Z) != ev.cfg.Map || a.event != ev {
		t.Fatal("kabul eden etkinlik haritasına gitmeli")
	}
	if w.data.MapAt(b.X, b.Z) == ev.cfg.Map || w.data.MapAt(low.X, low.Z) == ev.cfg.Map || len(ev.joined) != 1 {
		t.Fatal("reddeden ve seviyesi düşük olan gitmemeli")
	}

	// Kabul süresi biter: etkinlik başlar.
	ev.inviteUntil = time.Now().Add(-time.Second)
	w.updateEvents(time.Now())
	if ev.phase != evRunning {
		t.Fatal("etkinlik başlamalı")
	}
	w.handleEventReply(b, &pb.EventReply{EventId: ev.cfg.Kod, Accept: true})
	if b.event != nil {
		t.Fatal("süre dolunca katılınmamalı")
	}

	// Süre biter: geldiği yere döner.
	ev.endAt = time.Now().Add(-time.Second)
	w.updateEvents(time.Now())
	if ev.phase != evIdle || a.event != nil || len(ev.joined) != 0 {
		t.Fatal("etkinlik bitmeli")
	}
	if a.X < 290 || a.X > 310 || a.Z < 290 || a.Z > 310 {
		t.Fatalf("geldiği yere dönmeli: %v %v", a.X, a.Z)
	}
	if ev.cfg.Enabled() != !ev.next.IsZero() || (!ev.next.IsZero() && !ev.next.After(time.Now())) {
		t.Fatal("sonraki saat kurulmalı (kapalıysa kurulmamalı)")
	}
}

func TestEventLeaveAndNoOne(t *testing.T) {
	w := testWorld()
	w.setupEvents(time.Now())
	ev := w.timedEvents[0]
	a, _ := join(t, w, 1, "Ayse", 300, 300)
	a.Level = 12
	ev.next = time.Now().Add(-time.Second)
	w.updateEvents(time.Now())
	w.handleEventReply(a, &pb.EventReply{EventId: ev.cfg.Kod, Accept: true})
	// Şehre dön: etkinlikten çıkar.
	w.recall(a, time.Now())
	w.updateEvents(time.Now())
	if a.event != nil || len(ev.joined) != 0 {
		t.Fatal("şehre dönen etkinlikten çıkmalı")
	}
	// Kimse kalmadan kabul süresi biterse etkinlik yapılmaz.
	ev.inviteUntil = time.Now().Add(-time.Second)
	w.updateEvents(time.Now())
	if ev.phase != evIdle {
		t.Fatal("katılan yoksa etkinlik iptal olmalı")
	}
}

func TestEventMapLoginGoesToCity(t *testing.T) {
	w := testWorld()
	h := w.data.Events[0].Map
	x, z := h.Entry()
	tc := newTestClient(t)
	res := w.join(evJoin{conn: tc.conn, ticket: session.WorldTicket{AccountID: 1, CharacterID: 1},
		char: &store.Character{ID: 1, AccountID: 1, Name: "Ayse", MapID: h.ID, X: x, Z: z, Level: 12,
			Class: int16(pb.CharacterClass_CLASS_WARRIOR), Faction: 1, HP: 1_000_000, MP: 1_000_000}})
	if res.player == nil || w.data.MapAt(res.player.X, res.player.Z) == h {
		t.Fatal("etkinlik haritasında kalmış oyuncu şehirde başlamalı")
	}
}
