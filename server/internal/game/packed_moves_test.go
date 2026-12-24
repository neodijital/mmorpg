package game

import (
	"math"
	"testing"
	"time"

	"google.golang.org/protobuf/proto"

	"mmo/internal/pb"
)

// Yeni istemci hareketi sıkışık alır, eskisi EntityMove olarak; binekli oyuncu ikisinde de EntityMove ile gelir.
func TestPackedMoves(t *testing.T) {
	w := testWorld()
	a, _ := join(t, w, 1, "Ayse", 100, 100)
	yeni, cYeni := join(t, w, 2, "Bora", 110, 100)
	_, cEski := join(t, w, 3, "Cem", 105, 100)
	yeni.clientVer = packedMovesMinClient
	w.doTick()
	cYeni.drain()
	cEski.drain()

	time.Sleep(100 * time.Millisecond)
	w.handleMove(a, &pb.MoveRequest{Position: &pb.Vec2{X: 100.5, Z: 100.25}, Yaw: 270, Moving: true})
	w.doTick()
	u := cYeni.nextUpdate(t)
	m := u.PackedMoves
	if len(u.Moves) != 0 || m == nil || len(m.EntityIds) != 1 || m.EntityIds[0] != a.ID ||
		m.Xs[0] != 10050 || m.Zs[0] != 10025 || m.Yaws[0] != 768<<1|1 {
		t.Fatalf("yeni istemci sıkışık hareket almalı: %v", u)
	}
	if u := cEski.nextUpdate(t); len(u.Moves) != 1 || u.PackedMoves != nil {
		t.Fatalf("eski istemci EntityMove almalı: %v", u)
	}

	a.Mount = "at"
	a.dirty = true
	w.doTick()
	if u := cYeni.nextUpdate(t); len(u.Moves) != 1 || u.Moves[0].Mount != "at" || u.PackedMoves != nil {
		t.Fatalf("binekli oyuncu EntityMove ile gelmeli: %v", u)
	}
}

func TestPackMoveLimitsAndSize(t *testing.T) {
	for _, e := range []Entity{{X: -1}, {Z: 2e6}, {X: float32(math.NaN())}, {Yaw: float32(math.Inf(1))}, {Mount: "at"}} {
		if u := (&pb.WorldUpdate{}); packMove(u, &e) || u.PackedMoves != nil {
			t.Fatalf("sığmayan hareket sıkıştırılmamalı: %+v", e)
		}
	}
	for yaw, want := range map[float32]uint32{0: 0, 360: 0, -90: 768, 359.99: 0, 180: 512, 720 + 90: 256} {
		u := &pb.WorldUpdate{}
		if !packMove(u, &Entity{Yaw: yaw}) || u.PackedMoves.Yaws[0]>>1 != want {
			t.Fatalf("yön %v: %v, beklenen %d", yaw, u.PackedMoves, want)
		}
	}
	dar, genis := &pb.WorldUpdate{}, &pb.WorldUpdate{}
	for i := range uint32(100) {
		e := Entity{ID: 5000 + i, X: 520 + float32(i), Z: 440, Yaw: 123, Moving: true}
		packMove(dar, &e)
		genis.Moves = append(genis.Moves, &pb.EntityMove{EntityId: e.ID, Position: &pb.Vec2{X: e.X, Z: e.Z}, Yaw: e.Yaw, Moving: true})
	}
	if d, g := proto.Size(dar), proto.Size(genis); d*2 > g {
		t.Fatalf("sıkışık biçim en az yarı yarıya küçük olmalı: %d / %d bayt", d, g)
	} else {
		t.Logf("100 hareket: %d → %d bayt", g, d)
	}
}
