package game

import (
	"context"
	"errors"
	"math"
	"testing"
	"time"

	"github.com/jackc/pgx/v5/pgconn"

	"mmo/internal/pb"
	"mmo/internal/store"
)

// Mobil ağ takılınca biriken konum paketleri birlikte gelir: dürüst oyuncu geri çekilmez.
func TestMoveBurstAfterStall(t *testing.T) {
	w := testWorld()
	p, c := join(t, w, 1, "Takilan", 520, 440)
	c.drain()
	const step = 6 * 0.95 * 0.1 // istemcinin 0,1 saniyelik adımı
	p.lastMove = time.Now().Add(-1500 * time.Millisecond)
	x0 := p.X
	for i := 1; i <= 15; i++ {
		w.handleMove(p, &pb.MoveRequest{Position: &pb.Vec2{X: x0 + float32(i)*step, Z: p.Z}, Moving: true})
	}
	if got := p.X - x0; got < 15*step-0.01 {
		t.Fatalf("1,5 sn'lik yürüyüşün tamamı kabul edilmeli: %.2f m", got)
	}
	// Pay bitti: ardından gelen büyük sıçrama reddedilir.
	x1 := p.X
	w.handleMove(p, &pb.MoveRequest{Position: &pb.Vec2{X: x1 + 3, Z: p.Z}, Moving: true})
	if p.X != x1 {
		t.Fatalf("süre geçmeden 3 m daha gidilmemeli: %.2f", p.X-x1)
	}
}

// Uzun bekleyenin payı sınırsız birikmez.
func TestMoveSpareIsCapped(t *testing.T) {
	w := testWorld()
	p, c := join(t, w, 1, "Bekleyen", 520, 440)
	c.drain()
	p.lastMove = time.Now().Add(-time.Hour)
	x0 := p.X
	w.handleMove(p, &pb.MoveRequest{Position: &pb.Vec2{X: x0 + 13, Z: p.Z}, Moving: true})
	if p.X != x0 {
		t.Fatalf("2 saniyelik yoldan uzağa sıçranmamalı: %.2f", p.X-x0)
	}
}

// Çıkıp hemen giren oyuncu, kaydı henüz yazılmamışsa eski veritabanı satırıyla geri dönmez.
func TestRejoinUsesLatestState(t *testing.T) {
	w := testWorld()
	p, _ := join(t, w, 1, "Donen", 520, 440)
	p.gold = 777
	w.removePlayer(p, "deneme")
	p2, _ := join(t, w, 1, "Donen", 520, 440) // eski satır: Gold 0
	if p2 == p || p2.gold != 777 {
		t.Fatalf("son hâl kullanılmalı: gold=%d", p2.gold)
	}
	if len(w.recentLeft) != 0 {
		t.Fatal("kullanılan son hâl silinmeli")
	}
}

// Verilen teslimat, silinmesi veritabanına yazılmadan yeniden girişte ikinci kez gelirse verilmez.
func TestDeliveryNotGivenTwice(t *testing.T) {
	w := testWorld()
	w.saver = NewSaver(nil, w.log)
	ds := []store.Delivery{{ID: 9, CharacterID: 1, Gold: 50, Reason: "deneme"}}
	p, _ := join(t, w, 1, "Alan", 520, 440)
	w.applyDeliveries(p, ds)
	want := p.gold
	w.removePlayer(p, "deneme")
	p2, _ := join(t, w, 1, "Alan", 520, 440)
	w.applyDeliveries(p2, ds)
	if p2.gold != want {
		t.Fatalf("teslimat bir kez verilmeli: gold=%d, beklenen %d", p2.gold, want)
	}
}

// Bir olayın paniği dünyayı durdurmaz; girişi bekleyen bağlantı yanıt alır.
func TestPanicDoesNotStopWorld(t *testing.T) {
	w := testWorld()
	if w.safely("olay", func() { panic("deneme") }, nil) {
		t.Fatal("panik bildirilmeli")
	}
	reply := make(chan joinResult, 1)
	ev := evJoin{reply: reply} // karakteri yok: join panik yapar
	w.safely("olay", func() { w.handle(ev) }, ev)
	select {
	case r := <-reply:
		if r.resp.GetEnterWorldResp().GetResult() != pb.ResultCode_ERR_INTERNAL {
			t.Fatalf("yanlış yanıt: %v", r.resp)
		}
	default:
		t.Fatal("giriş yanıtsız kaldı")
	}
}

// Veritabanına ulaşılamazken kayıt 5 denemede bırakılmaz; veritabanının reddettiği istek bırakılır.
func TestSaverKeepsTryingDuringOutage(t *testing.T) {
	run := func(fail error, failures int) int {
		s := NewSaver(nil, testWorld().log)
		n := 0
		s.retry("deneme", func(context.Context) error {
			if n++; n <= failures {
				return fail
			}
			return nil
		})
		return n
	}
	done := make(chan [2]int, 1)
	go func() {
		a := run(errors.New("bağlantı reddedildi"), 6)
		done <- [2]int{a, run(&pgconn.PgError{Code: "57P03"}, 6)}
	}()
	if n := run(&pgconn.PgError{Code: "23505"}, 100); n != 5 {
		t.Fatalf("reddedilen istek 5 denemede bırakılmalı: %d", n)
	}
	if got := <-done; got != [2]int{7, 7} {
		t.Fatalf("kesintide yazılana kadar denenmeli: %v", got)
	}
}

// Kuyruk birikmişken: kayıt, pazar işlemi, yeni kayıt. Yeni kayıt en son yazılmalı, yoksa işlemin taşıdığı eski hâl
// üstüne yazılır.
func TestSaverKeepsOrderAroundMarketOp(t *testing.T) {
	s := NewSaver(nil, testWorld().log)
	s.Save(&store.Character{ID: 1, Gold: 1})
	s.Market(&store.MarketOp{Chars: []*store.Character{{ID: 1, Gold: 2}}})
	s.Save(&store.Character{ID: 1, Gold: 3})
	var got []int64
	for {
		c, op, ok := s.next()
		if !ok {
			break
		}
		if op != nil {
			c = op.Chars[0]
		}
		got = append(got, c.Gold)
	}
	if len(got) != 2 || got[0] != 2 || got[1] != 3 {
		t.Fatalf("yazma sırası bozuk: %v", got)
	}
}

// Dev bir tutara ücret eklenince toplam taşıp eksiye dönmemeli: posta gitmez, kimsenin Gold'u değişmez.
func TestMailGoldOverflow(t *testing.T) {
	w := testWorld()
	a, _ := join(t, w, 1, "Gonderen", 520, 440)
	b, _ := join(t, w, 2, "Alici", 520, 440)
	a.Level, b.Level = 60, 60
	a.char.PlaySeconds, b.char.PlaySeconds = 360000, 360000
	a.gold = 1000
	for _, g := range []int64{math.MaxInt64, math.MaxInt64 - 1, 1 << 62, 1001} {
		w.handleMailSend(a, &pb.MailSendRequest{To: "Alici", Subject: "x", Gold: g})
		if a.gold != 1000 || len(w.mail[2]) != 0 {
			t.Fatalf("%d Gold'luk posta gitmemeli: gold=%d posta=%d", g, a.gold, len(w.mail[2]))
		}
	}
	w.handleMailSend(a, &pb.MailSendRequest{To: "Alici", Subject: "x", Gold: 500})
	if a.gold != 1000-500-w.mailFee(500) || len(w.mail[2]) != 1 {
		t.Fatalf("yeterli Gold varken posta gitmeli: gold=%d posta=%d", a.gold, len(w.mail[2]))
	}
}
