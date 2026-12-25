package game

import (
	"testing"
	"time"

	"mmo/internal/pb"
	"mmo/internal/session"
	"mmo/internal/store"
)

// Hız hilesi: saniyede 50 paket yollayan istemci paket başına verilen küçük paylarla daha hızlı gidemez.
func TestSpeedHackManyPackets(t *testing.T) {
	w := testWorld()
	p, c := join(t, w, 1, "Hizli", 420, 440)
	c.drain()
	p.conn = nil // yanıtlar beklenmesin, test hızlı bitsin
	p.moveSpare = 0
	x0 := p.X
	const sn = 6
	for i := 0; i < 50*sn; i++ { // her pakette 20 ms geçmiş gibi
		p.lastMove = time.Now().Add(-20 * time.Millisecond)
		for _, d := range []float32{0.6, 0.3, 0.125} { // geçen en uzun adımı dener
			x := p.X
			w.handleMove(p, &pb.MoveRequest{Position: &pb.Vec2{X: x + d, Z: p.Z}, Moving: true})
			if p.X > x {
				break
			}
			p.lastMove = time.Now()
		}
	}
	yol, hak := p.X-x0, float32(w.cfg.MoveSpeed)*sn
	if yol > hak*1.08+moveSlack {
		t.Fatalf("%d saniyede en çok %.1f m gidilebilir, %.1f m gitti", sn, hak*1.05+moveSlack, yol)
	}
	if yol < hak*0.9 {
		t.Fatalf("dürüst hız kabul edilmeli: %.1f m", yol)
	}
}

// Dürüst oyuncu: 10 paket/sn, her pakette ±60 ms oynayan gecikmeyle bir dakika koşar, hiç geri çekilmez.
func TestHonestRunJitter(t *testing.T) {
	w := testWorld()
	p, c := join(t, w, 1, "Durust", 420, 440)
	c.drain()
	p.conn = nil    // yanıtlar beklenmesin, test hızlı bitsin
	p.moveSpare = 0 // en kötü başlangıç: hiç pay birikmemiş
	once := w.stats.Corrections.Value()
	yon := float32(1)
	for i := range 600 {
		gecen := 100 * time.Millisecond
		if i%2 == 0 {
			gecen += 60 * time.Millisecond
		} else {
			gecen -= 60 * time.Millisecond
		}
		if p.X > 480 || p.X < 415 {
			yon = -yon
		}
		p.lastMove = time.Now().Add(-gecen)
		w.handleMove(p, &pb.MoveRequest{Position: &pb.Vec2{X: p.X + yon*0.6, Z: p.Z}, Moving: true})
	}
	if n := w.stats.Corrections.Value() - once; n != 0 {
		t.Fatalf("dürüst oyuncu geri çekilmemeli: %d kez", n)
	}
}

// Yükleme koruması hileye açık olmamalı: "yürümüyorum" deyip kayan oyuncunun koruması biter, dövüşte çıkıp giren korunmaz.
func TestLoadingNotAbusable(t *testing.T) {
	w := testWorld()
	p, c := join(t, w, 1, "Kacan", 520, 440)
	c.drain()
	p.clientVer = loadingMinClient
	p.lastMove = time.Now().Add(-time.Second)
	w.startLoading(p, time.Now())
	w.handleMove(p, &pb.MoveRequest{Position: &pb.Vec2{X: p.X + 1, Z: p.Z}})
	if p.loading(time.Now()) {
		t.Fatal("yer değiştiren oyuncunun koruması bitmeli")
	}
	p.loadingUntil = time.Time{}
	girince := func(sonVurus time.Time) bool { // aynı karakterle yeni oturum
		p.loadingUntil, p.lastCombat, p.target = time.Time{}, sonVurus, 99
		if res := w.join(evJoin{conn: newTestClient(t).conn, ticket: session.WorldTicket{AccountID: 1, CharacterID: 1},
			char: &store.Character{ID: 1, AccountID: 1, Name: "Kacan"}, clientVer: loadingMinClient}); res.player != p {
			t.Fatal("aynı karakterle devam edilmeli")
		}
		if p.target != 0 {
			t.Fatal("yeni oturumda hedef kalmamalı")
		}
		return p.loading(time.Now())
	}
	if girince(time.Now()) {
		t.Fatal("dövüşün ortasında çıkıp giren korunmamalı")
	}
	if !girince(time.Now().Add(-time.Minute)) {
		t.Fatal("dövüşte olmayan yüklerken korunmalı")
	}
}

// Davet ve sorgu yağmuru işlenmez; dövüş ve hareket etkilenmez, hak zamanla geri gelir.
func TestRequestLimit(t *testing.T) {
	w := testWorld()
	p, c := join(t, w, 1, "Yagmur", 520, 440)
	c.drain()
	now := time.Now()
	say := func(payload any, n int, at time.Time) (ok int) {
		for range n {
			if w.istekHakki(p, payload, at) {
				ok++
			}
		}
		return
	}
	if n := say(&pb.Envelope_TradeReq{}, 50, now); n != 8 {
		t.Fatalf("davet yağmuru kesilmeli: %d geçti", n)
	}
	if n := say(&pb.Envelope_MarketSearchReq{}, 100, now); n != 30 {
		t.Fatalf("sorgu yağmuru kesilmeli: %d geçti", n)
	}
	// Parti Ara'dan katılma karşıdakine davet penceresi açar: listeyi okumak gibi değil, davet gibi sayılır.
	if n := say(&pb.Envelope_PartyBoardReq{PartyBoardReq: &pb.PartyBoardRequest{Action: pb.PartyBoardAction_BOARD_JOIN}}, 50, now); n != 0 {
		t.Fatalf("davet hakkı bitince ilana katılma da kesilmeli: %d geçti", n)
	}
	if n := say(&pb.Envelope_UseSkillReq{}, 100, now); n != 100 {
		t.Fatal("dövüş istekleri sınırlanmamalı")
	}
	if n := say(&pb.Envelope_TradeReq{}, 50, now.Add(4*time.Second)); n != 2 {
		t.Fatalf("hak zamanla dolmalı: %d", n)
	}
}
