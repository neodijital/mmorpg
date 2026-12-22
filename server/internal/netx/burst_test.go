package netx

import (
	"net"
	"testing"
	"time"

	"mmo/internal/pb"
)

// Takılan bağlantının birikmiş paketleri oyuncuyu attırmaz; sürekli taşıran istemci yine atılır.
func TestReadLoopAllowsBurst(t *testing.T) {
	srv, cli := net.Pipe()
	c := NewConn(srv)
	got := 0
	done := make(chan struct{})
	go func() {
		_ = c.ReadLoop(5*time.Second, 50, func(*pb.Envelope) error { got++; return nil })
		close(done)
	}()
	pkt, err := AppendPacket(nil, &pb.Envelope{Payload: &pb.Envelope_Ping{Ping: &pb.Ping{ClientTimeMs: 1}}})
	if err != nil {
		t.Fatal(err)
	}
	for i := 0; i < 5000; i++ {
		if _, err := cli.Write(pkt); err != nil {
			break
		}
	}
	cli.Close()
	<-done
	if got < 200 || got > 1000 {
		t.Fatalf("en az 200 paketlik birikme geçmeli, taşkın kesilmeli: %d", got)
	}
}
