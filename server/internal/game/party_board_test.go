package game

import (
	"fmt"
	"strings"
	"testing"
	"time"

	"mmo/internal/pb"
)

func TestPartyBoard(t *testing.T) {
	w := testWorld()
	w.cfg.MaxPlayers = 40
	oku := func(p *Player, tc *testClient, req *pb.PartyBoardRequest) *pb.PartyBoard {
		t.Helper()
		tc.drain()
		w.handlePartyBoard(p, req)
		for {
			if b := tc.next(t).GetPartyBoard(); b != nil {
				return b
			}
		}
	}
	liste := &pb.PartyBoardRequest{}
	koy := func(note string) *pb.PartyBoardRequest {
		return &pb.PartyBoardRequest{Action: pb.PartyBoardAction_BOARD_POST, Note: note}
	}
	katil := func(id int64) *pb.PartyBoardRequest {
		return &pb.PartyBoardRequest{Action: pb.PartyBoardAction_BOARD_JOIN, CharacterId: id}
	}
	lider, lc := joinFaction(t, w, 1, "Lider", 1, 100, 100)
	uye, uc := joinFaction(t, w, 2, "Uye", 1, 100, 100)
	yalniz, yc := joinFaction(t, w, 3, "Yalniz", 1, 100, 100)
	elf, ec := joinFaction(t, w, 4, "Elfoyuncu", 2, 100, 100)
	yuksek, hc := joinFaction(t, w, 5, "Yuksek", 1, 100, 100)
	yuksek.Level = 40

	// Reklam olmaz, küfür yıldızlanır, uzun yazı reddedilir.
	if b := oku(lider, lc, koy("ucuz gold www.site.com")); b.Posted {
		t.Fatal("reklamlı ilan konmamalı")
	}
	if b := oku(lider, lc, koy(strings.Repeat("ş", boardNoteMax+1))); b.Posted {
		t.Fatal("uzun yazı kabul edilmemeli")
	}
	if b := oku(lider, lc, koy("  siktir \n  kurt kesiyoruz ")); !b.Posted || strings.Contains(b.Note, "siktir") || !strings.Contains(b.Note, "kurt kesiyoruz") {
		t.Fatalf("ilan yıldızlanıp sadeleşmeli: %+v", b)
	}
	// Karşı ırk görmez, katılamaz; seviyesi uymayan nedenini görür.
	if b := oku(elf, ec, liste); len(b.Entries) != 0 {
		t.Fatalf("karşı ırkın ilanı görünmemeli: %v", b.Entries)
	}
	oku(elf, ec, katil(1))
	if b := oku(yuksek, hc, katil(1)); w.partyOf(yuksek) != nil || len(b.Entries) != 1 || b.Entries[0].Blocked == "" {
		t.Fatalf("seviyesi uymayan katılamamalı: %v", b)
	}
	// Tek oyuncunun ilanına dokunan davet yollar, onay ister.
	b := oku(uye, uc, liste)
	if len(b.Entries) != 1 || b.Entries[0].Members != 1 || b.Entries[0].Blocked != "" || b.Entries[0].MaxLevel != 21 {
		t.Fatalf("ilan uygun görünmeli: %v", b.Entries)
	}
	oku(uye, uc, katil(1))
	if w.partyOf(uye) != nil || w.partyInvites[1].from != 2 {
		t.Fatal("tek oyuncuya davet gitmeli, onaysız parti kurulmamalı")
	}
	delete(w.partyInvites, 1)

	// Partinin ilanına dokunan doğrudan girer, kendi ilanı düşer; üye ilan koyamaz.
	makeParty(t, w, lider, uye)
	if b := oku(uye, uc, koy("x")); b.Posted || b.PostBlocked == "" {
		t.Fatalf("üye ilan koyamamalı: %v", b)
	}
	oku(yalniz, yc, koy(""))
	oku(yalniz, yc, katil(1))
	if w.partyOf(yalniz) != w.partyOf(lider) || w.board[3] != nil {
		t.Fatal("ilana dokunan partiye girmeli, kendi ilanı düşmeli")
	}
	// Parti dolunca ilan düşer.
	for i := int64(10); w.partyOf(lider) != nil && len(w.partyOf(lider).members) < w.partyCfg().EnFazlaUye; i++ {
		p, tc := joinFaction(t, w, i, fmt.Sprintf("Ek%c", 'a'+i), 1, 100, 100)
		oku(p, tc, katil(1))
		if w.partyOf(p) != w.partyOf(lider) {
			t.Fatal("katılmalıydı")
		}
	}
	w.sweepBoard(time.Now())
	if w.board[1] != nil {
		t.Fatal("dolan partinin ilanı düşmeli")
	}
	// Süre ve çıkış.
	if b := oku(yuksek, hc, koy("boss")); !b.Posted {
		t.Fatal("ilan konmalı")
	}
	w.sweepBoard(time.Now().Add(boardTTL + time.Minute))
	if w.board[5] != nil {
		t.Fatal("süresi dolan ilan düşmeli")
	}
	oku(yuksek, hc, koy("boss"))
	if b := oku(yuksek, hc, &pb.PartyBoardRequest{Action: pb.PartyBoardAction_BOARD_REMOVE}); b.Posted {
		t.Fatal("ilan kalkmalı")
	}
	oku(yuksek, hc, koy("boss"))
	w.removePlayer(yuksek, "")
	if w.board[5] != nil {
		t.Fatal("çıkan oyuncunun ilanı düşmeli")
	}
}

// Sohbette yetkili işareti yalnız GM'de olur.
func TestChatOfficialMark(t *testing.T) {
	w := testWorld()
	a, ac := joinFaction(t, w, 1, "Ali", 1, 100, 100)
	for _, gm := range []bool{false, true} {
		a.gm = gm
		a.lastChat = time.Time{}
		ac.drain()
		w.handleChat(a, &pb.ChatSend{Channel: pb.ChatChannel_CHAT_GLOBAL, Text: fmt.Sprint("selam ", gm)})
		for {
			if m := ac.next(t).GetChatMsg(); m != nil && m.FromName == "Ali" {
				if m.Official != gm {
					t.Fatalf("yetkili işareti %v olmalı", gm)
				}
				break
			}
		}
	}
}
