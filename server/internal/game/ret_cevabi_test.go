package game

import (
	"context"
	"net"
	"testing"
	"time"

	"mmo/internal/netx"
	"mmo/internal/pb"
)

// Reddedilen giriş ve geri dönüşün cevabı istemciye ulaşmalı. Önceden bağlantı cevap yazılmadan kapanıyordu: uygulamaya
// uzun aradan sonra dönen oyuncu "jeton geçersiz" cevabını almadığı için 30 sn boşuna yeniden deniyordu.
func TestRejectedJoinGetsReply(t *testing.T) {
	w := testWorld()
	ctx, cancel := context.WithCancel(context.Background())
	defer cancel()
	go w.Run(ctx)
	ln, err := net.Listen("tcp", "127.0.0.1:0")
	if err != nil {
		t.Fatal(err)
	}
	s := &Server{World: w, Log: w.log, Stats: w.stats, IdleTimeout: 5 * time.Second, MinVersion: 5}
	go func() { _ = s.Serve(ctx, ln) }()

	ask := func(req *pb.Envelope) *pb.Envelope {
		nc, err := net.Dial("tcp", ln.Addr().String())
		if err != nil {
			t.Fatal(err)
		}
		defer nc.Close()
		req.Seq = 7
		b, _ := netx.AppendPacket(nil, req)
		if _, err := nc.Write(b); err != nil {
			t.Fatal(err)
		}
		_ = nc.SetReadDeadline(time.Now().Add(3 * time.Second))
		env, _, err := netx.ReadPacket(nc, 1<<16, nil)
		if err != nil {
			t.Fatalf("cevap gelmedi: %v", err)
		}
		// Cevaptan sonra sunucu bağlantıyı kendisi kapatır.
		if _, _, err := netx.ReadPacket(nc, 1<<16, nil); err == nil || isTimeout(err) {
			t.Fatalf("bağlantı kapanmadı: %v", err)
		}
		return env
	}
	for range 4 {
		r := ask(&pb.Envelope{Payload: &pb.Envelope_ResumeReq{ResumeReq: &pb.ResumeRequest{ResumeToken: "yok"}}})
		if r.Seq != 7 || r.GetResumeResp().GetResult() != pb.ResultCode_ERR_INVALID_TOKEN {
			t.Fatalf("beklenmeyen cevap: %v", r)
		}
	}
	r := ask(&pb.Envelope{Payload: &pb.Envelope_EnterWorldReq{EnterWorldReq: &pb.EnterWorldRequest{ClientVersion: 1}}})
	if r.GetEnterWorldResp().GetResult() != pb.ResultCode_ERR_VERSION_MISMATCH {
		t.Fatalf("beklenmeyen cevap: %v", r)
	}
	// Protokolü yeten ama uygulaması sunulan APK'dan eski olan da giremez.
	w.sonUygulama.Store(300)
	r = ask(&pb.Envelope{Payload: &pb.Envelope_EnterWorldReq{EnterWorldReq: &pb.EnterWorldRequest{ClientVersion: 9, AppCode: 299}}})
	if r.GetEnterWorldResp().GetResult() != pb.ResultCode_ERR_VERSION_MISMATCH {
		t.Fatalf("eski uygulama girememeli: %v", r)
	}
}

func isTimeout(err error) bool {
	ne, ok := err.(net.Error)
	return ok && ne.Timeout()
}
