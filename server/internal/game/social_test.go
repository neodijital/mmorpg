package game

import (
	"context"
	"strings"
	"testing"
	"time"

	"mmo/internal/pb"
	"mmo/internal/store"
)

// socialPlayer: istemcisi arkadaş/posta bilen, güven şartını karşılayan oyuncu.
func socialPlayer(p *Player) *Player {
	p.clientVer = socialMinClient
	p.Level = 20
	p.char.PlaySeconds = 11 * 3600
	return p
}

// findPacket, kuyruktaki paketlerde koşulu tutan ilkini döndürür (yoksa nil); diğerlerini atar.
func findPacket(tc *testClient, ok func(*pb.Envelope) bool) *pb.Envelope {
	for {
		select {
		case env := <-tc.in:
			if ok(env) {
				return env
			}
		case <-time.After(60 * time.Millisecond):
			return nil
		}
	}
}

func errorText(tc *testClient) string {
	env := findPacket(tc, func(e *pb.Envelope) bool { return e.GetError() != nil })
	if env == nil {
		return ""
	}
	return env.GetError().Message
}

func sawSystem(tc *testClient, sub string) bool {
	return findPacket(tc, func(e *pb.Envelope) bool {
		c := e.GetChatMsg()
		return c != nil && c.Channel == pb.ChatChannel_CHAT_SYSTEM && strings.Contains(c.Text, sub)
	}) != nil
}

// lastOp, saver kuyruğundaki son MarketOp (test dünyasında veritabanı yok, kuyruk birikir).
func lastOp(t *testing.T, w *World) *store.MarketOp {
	t.Helper()
	w.saver.mu.Lock()
	defer w.saver.mu.Unlock()
	for i := len(w.saver.order) - 1; i >= 0; i-- {
		if op := w.saver.order[i].op; op != nil {
			return op
		}
	}
	t.Fatal("kayıt işlemi yok")
	return nil
}

func friendPair(t *testing.T) (*World, *Player, *testClient, *Player, *testClient) {
	t.Helper()
	w := testWorld()
	a, ca := join(t, w, 1, "Ayla", 100, 100)
	b, cb := join(t, w, 2, "Bora", 300, 300)
	socialPlayer(a)
	socialPlayer(b)
	ca.drain()
	cb.drain()
	return w, a, ca, b, cb
}

func TestFriendRequestAcceptAndRemove(t *testing.T) {
	w, a, ca, b, cb := friendPair(t)
	w.handleFriendAdd(a, &pb.FriendAddRequest{Name: "bora"})
	inv := findPacket(cb, func(e *pb.Envelope) bool { return e.GetFriendInvite() != nil })
	if inv == nil || inv.GetFriendInvite().FromName != "Ayla" {
		t.Fatal("Bora'ya istek gelmeli")
	}
	if fl := w.friendListMsg(b).GetFriendList(); len(fl.Requests) != 1 || fl.Requests[0] != "Ayla" {
		t.Fatalf("Bora'nın listesinde bekleyen istek görünmeli: %v", fl.Requests)
	}
	w.handleFriendInviteReply(b, &pb.FriendInviteReply{FromName: "Ayla", Accept: true})
	if a.friends[b.char.ID] == nil || b.friends[a.char.ID] == nil {
		t.Fatal("kabulden sonra ikisi de birbirinin listesinde olmalı")
	}
	op := lastOp(t, w)
	if len(op.FriendAdds) != 1 || op.FriendAdds[0] != (store.FriendPair{A: 2, B: 1}) {
		t.Fatalf("arkadaşlık kaydı yazılmalı: %+v", op.FriendAdds)
	}
	fl := w.friendListMsg(a).GetFriendList()
	if len(fl.Friends) != 1 || !fl.Friends[0].Online || fl.Friends[0].Level != 20 || fl.Friends[0].MapName == "" {
		t.Fatalf("listede çevrimiçi, seviye ve harita görünmeli: %+v", fl.Friends)
	}

	// Bağlantısı kopunca liste hemen çevrimdışı gösterir.
	ca.drain()
	w.handle(evDisconnect{player: b, conn: b.conn})
	if env := findPacket(ca, func(e *pb.Envelope) bool { return e.GetFriendList() != nil }); env == nil || env.GetFriendList().Friends[0].Online {
		t.Fatal("bağlantı kopunca arkadaş listesi çevrimdışı göstermeli")
	}
	// Bora çıkınca Ayla'ya haber gider, liste çevrimdışı gösterir.
	ca.drain()
	w.removePlayer(b, "test")
	if !sawSystem(ca, "Bora oyundan çıktı") {
		t.Fatal("arkadaş çıkınca haber gelmeli")
	}
	if fl := w.friendListMsg(a).GetFriendList(); fl.Friends[0].Online || fl.Friends[0].MapName == "" {
		t.Fatalf("çevrimdışı arkadaş son bilinen haritasıyla görünmeli: %+v", fl.Friends[0])
	}

	// Çevrimdışı arkadaşı çıkarmak iki yönü de siler.
	w.handleFriendRemove(a, &pb.FriendRemoveRequest{CharacterId: b.char.ID})
	if len(a.friends) != 0 {
		t.Fatal("arkadaş çıkarılmalı")
	}
	if op := lastOp(t, w); len(op.FriendDels) != 1 {
		t.Fatal("silme veritabanına yazılmalı")
	}
	_ = ca
}

func TestFriendRejectSameRaceAndLimit(t *testing.T) {
	w, a, ca, b, cb := friendPair(t)
	w.handleFriendAdd(a, &pb.FriendAddRequest{TargetId: b.ID})
	w.handleFriendInviteReply(b, &pb.FriendInviteReply{FromName: "Ayla", Accept: false})
	if len(a.friends) != 0 || len(b.friends) != 0 {
		t.Fatal("ret sonrası arkadaşlık olmamalı")
	}
	if !sawSystem(ca, "reddetti") {
		t.Fatal("gönderene ret bildirilmeli")
	}

	// Başka ırk eklenemez.
	c, _ := joinFaction(t, w, 3, "Cem", 2, 120, 100)
	socialPlayer(c)
	ca.drain()
	w.handleFriendAdd(a, &pb.FriendAddRequest{Name: "Cem"})
	if msg := errorText(ca); !strings.Contains(msg, "ırkından") {
		t.Fatalf("başka ırk reddedilmeli: %q", msg)
	}

	// Liste doluysa (50) istek gitmez.
	for i := int64(100); i < 100+int64(w.friendCfg().EnFazla); i++ {
		a.friends[i] = &friendInfo{name: "x"}
	}
	cb.drain()
	w.handleFriendAdd(a, &pb.FriendAddRequest{Name: "Bora"})
	if msg := errorText(ca); !strings.Contains(msg, "dolu") {
		t.Fatalf("dolu listeyle istek gitmemeli: %q", msg)
	}
	if findPacket(cb, func(e *pb.Envelope) bool { return e.GetFriendInvite() != nil }) != nil {
		t.Fatal("istek gitmemeli")
	}
}

func TestMutualRequestAccepts(t *testing.T) {
	w, a, _, b, _ := friendPair(t)
	w.handleFriendAdd(a, &pb.FriendAddRequest{Name: "Bora"})
	w.handleFriendAdd(b, &pb.FriendAddRequest{Name: "Ayla"}) // karşı istek: kabul sayılır
	if a.friends[b.char.ID] == nil || b.friends[a.char.ID] == nil {
		t.Fatal("karşılıklı istek arkadaş yapmalı")
	}
}

func TestBlockStopsWhisperInviteTradeAndFriend(t *testing.T) {
	w, a, ca, b, cb := friendPair(t)
	w.handleFriendAdd(a, &pb.FriendAddRequest{Name: "Bora"})
	w.handleFriendInviteReply(b, &pb.FriendInviteReply{FromName: "Ayla", Accept: true})

	// Bora, Ayla'yı engeller: arkadaşlık da silinir.
	w.handleBlock(b, &pb.BlockRequest{Name: "ayla"})
	if !b.blocksChar(a.char.ID) || len(a.friends) != 0 || len(b.friends) != 0 {
		t.Fatal("engel eklenmeli ve arkadaşlık silinmeli")
	}
	if op := lastOp(t, w); len(op.FriendDels) != 1 {
		t.Fatal("arkadaşlık silinmesi yazılmalı")
	}
	ca.drain()
	cb.drain()

	w.handleChat(a, &pb.ChatSend{Channel: pb.ChatChannel_CHAT_WHISPER, TargetName: "Bora", Text: "selam"})
	if msg := errorText(ca); msg != "Mesaj gönderilemedi." {
		t.Fatalf("özel mesaj kesilmeli: %q", msg)
	}
	w.handlePartyInvite(a, &pb.PartyInviteRequest{TargetName: "Bora"})
	if msg := errorText(ca); msg != "Davet gönderilemedi." {
		t.Fatalf("parti daveti kesilmeli: %q", msg)
	}
	a.gold, a.Level = 2_000_000, 30
	a.clientVer, b.clientVer = max(a.clientVer, clanMinClient), max(b.clientVer, clanMinClient)
	mustCreateClan(t, w, a, "Engelli")
	ca.drain()
	w.handleClanInvite(a, &pb.ClanInviteRequest{TargetName: "Bora"})
	if msg := errorText(ca); msg != "Davet gönderilemedi." {
		t.Fatalf("klan daveti kesilmeli: %q", msg)
	}
	b.X, b.Z = 102, 100
	w.handleTradeRequest(a, &pb.TradeRequest{TargetName: "Bora"})
	if msg := errorText(ca); msg != "Takas isteği gönderilemedi." {
		t.Fatalf("takas isteği kesilmeli: %q", msg)
	}
	w.handleFriendAdd(a, &pb.FriendAddRequest{Name: "Bora"})
	if msg := errorText(ca); msg != "Arkadaşlık isteği gönderilemedi." {
		t.Fatalf("arkadaşlık isteği kesilmeli: %q", msg)
	}
	if findPacket(cb, func(e *pb.Envelope) bool {
		return e.GetChatMsg() != nil && e.GetChatMsg().Channel == pb.ChatChannel_CHAT_WHISPER ||
			e.GetPartyInvite() != nil || e.GetClanInvite() != nil || e.GetTradeInvite() != nil || e.GetFriendInvite() != nil
	}) != nil {
		t.Fatal("engelleyene hiçbir şey gitmemeli")
	}

	// Engel kalkınca Ayla yeniden yazabilir.
	w.handleBlock(b, &pb.BlockRequest{Unblock: true, CharacterId: a.char.ID})
	if b.blocksChar(a.char.ID) {
		t.Fatal("engel kalkmalı")
	}
	w.handleChat(a, &pb.ChatSend{Channel: pb.ChatChannel_CHAT_WHISPER, TargetName: "Bora", Text: "selam"})
	if findPacket(cb, func(e *pb.Envelope) bool { return e.GetChatMsg() != nil && e.GetChatMsg().Text == "selam" }) == nil {
		t.Fatal("engel kalkınca özel mesaj gitmeli")
	}
}

// Özel mesaj: gönderene dönen kopya kime yazıldığını söyler; gitmeyen mesajın nedeni o adla döner.
func TestWhisperTargetNameAndFailure(t *testing.T) {
	w, a, ca, _, cb := friendPair(t)
	w.handleChat(a, &pb.ChatSend{Channel: pb.ChatChannel_CHAT_WHISPER, TargetName: "bora", Text: "selam"})
	for who, c := range map[string]*testClient{"gönderen": ca, "alan": cb} {
		if findPacket(c, func(e *pb.Envelope) bool { return e.GetChatMsg() != nil && e.GetChatMsg().TargetName == "Bora" }) == nil {
			t.Fatalf("%s: mesajda hedefin adı olmalı", who)
		}
	}
	ca.drain()
	w.handleChat(a, &pb.ChatSend{Channel: pb.ChatChannel_CHAT_WHISPER, TargetName: "Yok", Text: "selam"})
	if e := findPacket(ca, func(e *pb.Envelope) bool { return e.GetError() != nil }); e == nil || e.GetError().WhisperTo != "Yok" {
		t.Fatalf("gitmeyen mesajın nedeni konuşmanın adıyla dönmeli: %v", e)
	}
}

func TestBlockOfflineByName(t *testing.T) {
	w, a, _, _, _ := friendPair(t)
	w.lookupSync = true
	w.charLookup = func(_ context.Context, name string, _ int64) (*store.CharBrief, error) {
		if strings.EqualFold(name, "Uzakta") {
			return &store.CharBrief{ID: 77, Name: "Uzakta", Faction: 2}, nil
		}
		return nil, store.ErrNotFound
	}
	w.handleBlock(a, &pb.BlockRequest{Name: "uzakta"})
	if a.blocks[77] != "Uzakta" {
		t.Fatalf("çevrimdışı oyuncu adla engellenmeli: %v", a.blocks)
	}
	if op := lastOp(t, w); len(op.BlockAdds) != 1 || op.BlockAdds[0] != (store.BlockPair{Owner: 1, Blocked: 77}) {
		t.Fatalf("engel yazılmalı: %+v", op.BlockAdds)
	}
}
