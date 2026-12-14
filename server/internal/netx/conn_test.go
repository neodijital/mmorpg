package netx

import (
	"bytes"
	"encoding/binary"
	"errors"
	"testing"

	"mmo/internal/pb"
)

func TestPacketRoundTrip(t *testing.T) {
	var buf []byte
	var err error
	for i := uint32(1); i <= 3; i++ {
		buf, err = AppendPacket(buf, &pb.Envelope{Seq: i, Payload: &pb.Envelope_ChatSend{ChatSend: &pb.ChatSend{Text: "selam çğüşıö"}}})
		if err != nil {
			t.Fatal(err)
		}
	}
	r := bytes.NewReader(buf)
	for i := uint32(1); i <= 3; i++ {
		env, _, err := ReadPacket(r, MaxInboundPacket, nil)
		if err != nil {
			t.Fatal(err)
		}
		if env.Seq != i || env.GetChatSend().GetText() != "selam çğüşıö" {
			t.Fatalf("paket bozuk: %v", env)
		}
	}
}

func TestPacketTooLarge(t *testing.T) {
	var hdr [4]byte
	binary.BigEndian.PutUint32(hdr[:], MaxInboundPacket+1)
	_, _, err := ReadPacket(bytes.NewReader(hdr[:]), MaxInboundPacket, nil)
	if !errors.Is(err, ErrPacketTooLarge) {
		t.Fatalf("büyük paket reddedilmeli, hata: %v", err)
	}
}
