package game

import (
	"bufio"
	"io"
	"log/slog"
	"net"
	"testing"
	"time"

	"mmo/internal/netx"
	"mmo/internal/pb"
	"mmo/internal/session"
	"mmo/internal/store"
)

func testWorld() *World {
	log := slog.New(slog.NewTextHandler(io.Discard, nil))
	return NewWorld(WorldConfig{
		MapID: 1, MinX: 0, MinZ: 0, MaxX: 1000, MaxZ: 1000, CellSize: 32, TickRate: 10,
		MoveSpeed: 6, MaxPlayers: 10, ResumeGrace: time.Second, SaveInterval: time.Hour,
		ChatCooldown: 0,
	}, NewSaver(nil, log), testStats, log)
}

var testStats = NewStats()

// testClient, sunucunun gönderdiği paketleri okuyan sahte istemcidir.
type testClient struct {
	conn *netx.Conn
	in   chan *pb.Envelope
}

func newTestClient(t *testing.T) *testClient {
	srv, cli := net.Pipe()
	tc := &testClient{conn: netx.NewConn(srv), in: make(chan *pb.Envelope, 100)}
	go func() {
		r := bufio.NewReader(cli)
		for {
			env, _, err := netx.ReadPacket(r, netx.MaxOutboundPacket, nil)
			if err != nil {
				return
			}
			tc.in <- env
		}
	}()
	t.Cleanup(tc.conn.Close)
	return tc
}

func (tc *testClient) next(t *testing.T) *pb.Envelope {
	t.Helper()
	select {
	case env := <-tc.in:
		return env
	case <-time.After(2 * time.Second):
		t.Fatal("paket gelmedi")
		return nil
	}
}

func join(t *testing.T, w *World, acc int64, name string, x, z float32) (*Player, *testClient) {
	tc := newTestClient(t)
	res := w.join(evJoin{conn: tc.conn, ticket: session.WorldTicket{AccountID: acc, CharacterID: acc},
		char: &store.Character{ID: acc, AccountID: acc, Name: name, MapID: 1, X: x, Z: z, Level: 1}})
	if res.player == nil {
		t.Fatalf("giriş başarısız: %v", res.resp)
	}
	return res.player, tc
}

func TestPlayersSeeEachOtherAndMove(t *testing.T) {
	w := testWorld()
	a, ca := join(t, w, 1, "Ayse", 100, 100)
	b, cb := join(t, w, 2, "Bora", 110, 100)
	_, cc := join(t, w, 3, "Uzak", 900, 900)

	w.doTick()
	if u := ca.next(t).GetWorldUpdate(); len(u.Spawns) != 1 || u.Spawns[0].Name != "Bora" {
		t.Fatalf("A, B'yi görmeli: %v", u)
	}
	if u := cb.next(t).GetWorldUpdate(); len(u.Spawns) != 1 || u.Spawns[0].Name != "Ayse" {
		t.Fatalf("B, A'yı görmeli: %v", u)
	}
	select {
	case env := <-cc.in:
		t.Fatalf("uzaktaki oyuncu kimseyi görmemeli: %v", env)
	case <-time.After(50 * time.Millisecond):
	}

	// Geçerli hareket: 0.1 sn'de 0.5 m.
	time.Sleep(100 * time.Millisecond)
	w.handleMove(a, &pb.MoveRequest{Position: &pb.Vec2{X: 100.5, Z: 100}, Moving: true})
	w.doTick()
	u := cb.next(t).GetWorldUpdate()
	if len(u.Moves) != 1 || u.Moves[0].EntityId != a.ID || u.Moves[0].Position.X != 100.5 {
		t.Fatalf("B, A'nın hareketini almalı: %v", u)
	}

	// Işınlanma denemesi reddedilmeli.
	w.handleMove(a, &pb.MoveRequest{Position: &pb.Vec2{X: 500, Z: 500}})
	if corr := ca.next(t).GetCorrection(); corr == nil || corr.Position.X != 100.5 {
		t.Fatalf("düzeltme gelmeli: %v", corr)
	}
	_ = b
}

func TestResumeAfterDisconnect(t *testing.T) {
	w := testWorld()
	a, ca := join(t, w, 1, "Ayse", 100, 100)
	oldToken := a.resumeToken
	w.handle(evDisconnect{player: a, conn: ca.conn})
	if a.conn != nil {
		t.Fatal("bağlantı kopmuş görünmeli")
	}

	tc := newTestClient(t)
	res := w.resume(evResume{conn: tc.conn, token: oldToken})
	if res.player != a || res.resp.GetResumeResp().GetResult() != pb.ResultCode_OK {
		t.Fatalf("devam başarısız: %v", res.resp)
	}
	if a.resumeToken == oldToken {
		t.Fatal("jeton yenilenmeli")
	}
	// Eski jeton artık geçersiz.
	if res := w.resume(evResume{conn: newTestClient(t).conn, token: oldToken}); res.player != nil {
		t.Fatal("eski jeton reddedilmeli")
	}
}

func TestLinkdeadRemovedAfterGrace(t *testing.T) {
	w := testWorld()
	a, ca := join(t, w, 1, "Ayse", 100, 100)
	w.handle(evDisconnect{player: a, conn: ca.conn})
	a.linkdeadAt = time.Now().Add(-2 * time.Second)
	w.doTick()
	if len(w.players) != 0 || w.byAccount[1] != nil {
		t.Fatal("süre dolunca oyuncu dünyadan çıkmalı")
	}
}
