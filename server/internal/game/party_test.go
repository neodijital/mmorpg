package game

import (
	"math/rand/v2"
	"testing"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
	"mmo/internal/session"
	"mmo/internal/store"
)

func joinFaction(t *testing.T, w *World, acc int64, name string, faction int16, x, z float32) (*Player, *testClient) {
	tc := newTestClient(t)
	res := w.join(evJoin{conn: tc.conn, ticket: session.WorldTicket{AccountID: acc, CharacterID: acc},
		char: &store.Character{ID: acc, AccountID: acc, Name: name, MapID: 1, X: x, Z: z, Level: 1,
			Class: int16(pb.CharacterClass_CLASS_WARRIOR), Faction: faction, HP: 1_000_000, MP: 1_000_000}})
	if res.player == nil {
		t.Fatalf("giriş başarısız: %v", res.resp)
	}
	w.handle(evReady{player: res.player, conn: tc.conn})
	return res.player, tc
}

// makeParty: ilk oyuncu lider, diğerlerini davet eder, onlar kabul eder.
func makeParty(t *testing.T, w *World, ps ...*Player) *Party {
	t.Helper()
	for _, p := range ps[1:] {
		w.handlePartyInvite(ps[0], &pb.PartyInviteRequest{TargetName: p.Name})
		w.handlePartyInviteReply(p, &pb.PartyInviteReply{FromName: ps[0].Name, Accept: true})
	}
	pt := w.partyOf(ps[0])
	if pt == nil || len(pt.members) != len(ps) {
		t.Fatalf("parti kurulmalı: %+v", pt)
	}
	return pt
}

func TestPartyInviteRules(t *testing.T) {
	w := testWorld()
	w.cfg.MaxPlayers = 20
	lead, _ := joinFaction(t, w, 1, "Lider", 1, 100, 100)
	elf, _ := joinFaction(t, w, 2, "Elf", 2, 100, 100)

	// Başka ırk davet edilemez.
	w.handlePartyInvite(lead, &pb.PartyInviteRequest{TargetName: "Elf"})
	w.handlePartyInviteReply(elf, &pb.PartyInviteReply{FromName: "Lider", Accept: true})
	if w.partyOf(lead) != nil || w.partyOf(elf) != nil {
		t.Fatal("farklı ırktan parti kurulmamalı")
	}

	// Davetsiz kabul işe yaramaz; reddetmek parti kurmaz.
	b, _ := joinFaction(t, w, 3, "Bora", 1, 100, 100)
	w.handlePartyInviteReply(b, &pb.PartyInviteReply{FromName: "Lider", Accept: true})
	if w.partyOf(b) != nil {
		t.Fatal("davet olmadan partiye girilmemeli")
	}
	w.handlePartyInvite(lead, &pb.PartyInviteRequest{TargetId: b.ID})
	w.handlePartyInviteReply(b, &pb.PartyInviteReply{FromName: "Lider", Accept: false})
	if w.partyOf(b) != nil {
		t.Fatal("reddedince parti kurulmamalı")
	}

	// 8 kişiye kadar dolar, 9. giremez.
	ps := []*Player{lead}
	for i := range 7 {
		p, _ := joinFaction(t, w, int64(10+i), "Uye"+string(rune('A'+i)), 1, 100, 100)
		ps = append(ps, p)
	}
	pt := makeParty(t, w, ps...)
	if len(pt.members) != 8 || pt.leader != lead.char.ID {
		t.Fatalf("8 kişilik parti, lider ilk oyuncu: %d", len(pt.members))
	}
	ninth, _ := joinFaction(t, w, 30, "Dokuzuncu", 1, 100, 100)
	w.handlePartyInvite(lead, &pb.PartyInviteRequest{TargetName: "Dokuzuncu"})
	w.handlePartyInviteReply(ninth, &pb.PartyInviteReply{FromName: "Lider", Accept: true})
	if w.partyOf(ninth) != nil || len(pt.members) != 8 {
		t.Fatal("parti 8 kişiden fazla olmamalı")
	}

	// Lider olmayan davet edemez; partideki biri başka partiye davet edilemez.
	w.handlePartyInvite(ps[1], &pb.PartyInviteRequest{TargetName: "Dokuzuncu"})
	if _, ok := w.partyInvites[ninth.char.ID]; ok {
		t.Fatal("lider olmayan davet gönderememeli")
	}
	w.handlePartyInvite(ninth, &pb.PartyInviteRequest{TargetName: ps[2].Name})
	if _, ok := w.partyInvites[ps[2].char.ID]; ok {
		t.Fatal("partisi olan oyuncu davet edilememeli")
	}

	// Süresi dolan davet kabul edilemez.
	c, _ := joinFaction(t, w, 31, "Gec", 1, 100, 100)
	w.handlePartyInvite(ninth, &pb.PartyInviteRequest{TargetName: "Gec"})
	inv := w.partyInvites[c.char.ID]
	inv.expires = time.Now().Add(-time.Second)
	w.partyInvites[c.char.ID] = inv
	w.handlePartyInviteReply(c, &pb.PartyInviteReply{FromName: "Dokuzuncu", Accept: true})
	if w.partyOf(c) != nil {
		t.Fatal("süresi dolan davet kabul edilmemeli")
	}
}

func TestPartyLeaveKickLeaderAndDisband(t *testing.T) {
	w := testWorld()
	a, _ := joinFaction(t, w, 1, "Ayse", 1, 100, 100)
	b, _ := joinFaction(t, w, 2, "Bora", 1, 100, 100)
	c, _ := joinFaction(t, w, 3, "Cem", 1, 100, 100)
	pt := makeParty(t, w, a, b, c)

	// Lider olmayan atamaz.
	w.handlePartyKick(b, &pb.PartyKickRequest{CharacterId: c.char.ID})
	if len(pt.members) != 3 {
		t.Fatal("lider olmayan üye atamamalı")
	}
	// Lider ayrılınca liderlik sıradakine geçer.
	w.handlePartyLeave(a)
	if w.partyOf(a) != nil || pt.leader != b.char.ID || len(pt.members) != 2 {
		t.Fatalf("lider ayrılınca Bora lider olmalı: lider %d, üye %d", pt.leader, len(pt.members))
	}
	// Liderliği devret, sonra yeni lider Bora'yı atsın: tek kişi kalınca parti dağılır.
	w.handlePartyLeader(b, &pb.PartyLeaderRequest{CharacterId: c.char.ID})
	if pt.leader != c.char.ID {
		t.Fatal("liderlik devredilmeli")
	}
	w.handlePartyKick(c, &pb.PartyKickRequest{CharacterId: b.char.ID})
	if w.partyOf(b) != nil || w.partyOf(c) != nil || len(w.parties) != 0 {
		t.Fatal("tek kişi kalınca parti dağılmalı")
	}

	// Oyundan tamamen çıkan üye partiden düşer.
	d, _ := joinFaction(t, w, 4, "Deniz", 1, 100, 100)
	e, _ := joinFaction(t, w, 5, "Ece", 1, 100, 100)
	f, _ := joinFaction(t, w, 6, "Fikret", 1, 100, 100)
	pt = makeParty(t, w, d, e, f)
	w.removePlayer(e, "test")
	if len(pt.members) != 2 || w.partyByChar[e.char.ID] != nil {
		t.Fatal("çıkan oyuncu partiden düşmeli")
	}
}

func TestPartyChat(t *testing.T) {
	w := testWorld()
	a, ca := joinFaction(t, w, 1, "Ayse", 1, 100, 100)
	b, cb := joinFaction(t, w, 2, "Bora", 1, 900, 900)
	_, cc := joinFaction(t, w, 3, "Cem", 1, 100, 100)
	makeParty(t, w, a, b)
	ca.drain()
	cb.drain()
	cc.drain()
	w.handleChat(a, &pb.ChatSend{Channel: pb.ChatChannel_CHAT_PARTY, Text: "toplanın"})
	for _, tc := range []*testClient{ca, cb} {
		if m := tc.next(t).GetChatMsg(); m == nil || m.Channel != pb.ChatChannel_CHAT_PARTY || m.Text != "toplanın" {
			t.Fatalf("parti sohbeti üyelere (uzakta olsa da) gitmeli: %v", m)
		}
	}
	select {
	case env := <-cc.in:
		t.Fatalf("partide olmayan parti sohbetini görmemeli: %v", env)
	case <-time.After(50 * time.Millisecond):
	}
}

// Partinin kestiği canavarın ganimeti sandığa değil, sırayla yakındaki üyelerin çantasına düşer;
// XP ve Gold yakındakilere bölünür, uzaktaki üye bir şey almaz.
func TestPartyKillLootRoundRobin(t *testing.T) {
	w := testWorld()
	w.rng = rand.New(rand.NewPCG(1, 2))
	a, _ := joinFaction(t, w, 1, "Ayse", 1, 640, 640)
	b, _ := joinFaction(t, w, 2, "Bora", 1, 645, 640)
	c, _ := joinFaction(t, w, 3, "Cem", 1, 640, 645)
	far, _ := joinFaction(t, w, 4, "Uzak", 1, 100, 100)
	pt := makeParty(t, w, a, b, c, far)

	count := func(p *Player) int {
		n := 0
		for _, s := range p.inv.Slots {
			if s.ID != "" {
				n++
			}
		}
		return n
	}
	before := map[*Player]int{}
	gold0 := map[*Player]int64{}
	for _, p := range []*Player{a, b, c, far} {
		before[p] = count(p)
		gold0[p] = p.gold
	}

	// Kiklop (boss): her seferinde 3 büyük can iksiri (tek yığın), 1 parşömen ve 1-2 unique düşürür.
	m := testMonster(w, "tepegoz", 641, 640)
	w.damageMonster(m, b, m.HP, time.Now()) // son vuruşu Bora yapsa da ödül partinin
	if !m.Dead {
		t.Fatal("canavar ölmeli")
	}
	if len(w.chests) != 0 {
		t.Fatalf("partide sandık düşmemeli, ganimet çantaya girmeli: %d sandık", len(w.chests))
	}
	got := 0
	for _, p := range []*Player{a, b, c} {
		n := count(p) - before[p]
		if n < 1 {
			t.Errorf("%s sırayla en az bir eşya almalı (3-4 eşya, 3 yakın üye): %d", p.Name, n)
		}
		got += n
		if p.exp == 0 && p.Level == 1 {
			t.Errorf("%s XP almalı", p.Name)
		}
		if p.gold <= gold0[p] {
			t.Errorf("%s Gold payı almalı", p.Name)
		}
	}
	if got < 3 || got > 4 {
		t.Errorf("3-4 eşya dağıtılmalı: %d", got)
	}
	if count(far) != before[far] || far.gold != gold0[far] || far.exp != 0 {
		t.Error("uzaktaki üye ganimet, Gold ya da XP almamalı")
	}
	// Sıra kaldığı yerden devam eder (uzaktaki üye atlanır ama sırası döner).
	if pt.nextLoot < 0 || pt.nextLoot >= len(pt.members) {
		t.Fatalf("sıra geçersiz: %d", pt.nextLoot)
	}
}

// Tek tek eşyalar sırayla A, B, C, A ... diye dağılır; çantası dolu olan atlanır.
func TestPartyLootTurnOrderAndFullBag(t *testing.T) {
	w := testWorld()
	a, _ := joinFaction(t, w, 1, "Ayse", 1, 640, 640)
	b, _ := joinFaction(t, w, 2, "Bora", 1, 645, 640)
	c, _ := joinFaction(t, w, 3, "Cem", 1, 640, 645)
	pt := makeParty(t, w, a, b, c)
	m := testMonster(w, "yaban_domuzu", 641, 640)
	share := w.partyShareMembers(pt, m)
	if len(share) != 3 {
		t.Fatalf("üç üye paylaşmalı: %d", len(share))
	}
	give := func(item string) string {
		cnt := map[*Player]int{a: a.inv.Count(item), b: b.inv.Count(item), c: c.inv.Count(item)}
		left := w.giveLootInTurn(pt, share, gameItem(item, 1), "test")
		if left.Count != 0 {
			t.Fatalf("eşya dağıtılmalı: %+v", left)
		}
		for _, p := range share {
			if p.inv.Count(item) > cnt[p] {
				return p.Name
			}
		}
		return ""
	}
	order := []string{give("kucuk_can_iksiri"), give("kucuk_can_iksiri"), give("kucuk_can_iksiri"), give("kucuk_can_iksiri")}
	want := []string{"Ayse", "Bora", "Cem", "Ayse"}
	for i := range want {
		if order[i] != want[i] {
			t.Fatalf("sıra %v olmalı, %v", want, order)
		}
	}
	// Bora'nın çantası dolu (yığılmayan eşya): sırası gelince atlanır, eşya Cem'e geçer.
	for i := range b.inv.Slots {
		if b.inv.Slots[i].ID == "" {
			b.inv.Slots[i].ID, b.inv.Slots[i].Count = "egitim_kilici", 1
		}
	}
	if g := give("egitim_kilici"); g != "Cem" {
		t.Fatalf("çantası dolu Bora atlanmalı, eşya Cem'e gitmeli: %s", g)
	}
	// Herkesin çantası doluysa eşya kalır (sandığa düşer).
	for _, p := range []*Player{a, c} {
		for i := range p.inv.Slots {
			if p.inv.Slots[i].ID == "" {
				p.inv.Slots[i].ID, p.inv.Slots[i].Count = "egitim_kilici", 1
			}
		}
	}
	left := w.giveLootInTurn(pt, share, gameItem("egitim_kilici", 1), "test")
	if left.Count != 1 {
		t.Fatal("kimsede yer yoksa eşya kalmalı")
	}
}

func gameItem(id string, n int) gamedata.ItemCount { return gamedata.ItemCount{Item: id, Count: n} }

// Kurgu 12: üyeler arasındaki seviye farkı en fazla 20 (genel.yaml → parti.en_fazla_seviye_farki).
func TestPartyLevelGapLimit(t *testing.T) {
	w := testWorld()
	w.cfg.MaxPlayers = 20
	lead, _ := joinFaction(t, w, 1, "Lider", 1, 100, 100)
	mid, _ := joinFaction(t, w, 2, "Orta", 1, 100, 100)
	far, _ := joinFaction(t, w, 3, "Uzak", 1, 100, 100)
	lead.Level, mid.Level, far.Level = 30, 50, 51
	makeParty(t, w, lead, mid) // fark tam 20: girer
	w.handlePartyInvite(lead, &pb.PartyInviteRequest{TargetName: "Uzak"})
	w.handlePartyInviteReply(far, &pb.PartyInviteReply{FromName: "Lider", Accept: true})
	if w.partyOf(far) != nil {
		t.Fatal("30 ile 51 aynı partide olmamalı (fark 21)")
	}
	// Davet gittikten sonra seviye değişse de katılırken yeniden denetlenir.
	far.Level = 45
	w.handlePartyInvite(lead, &pb.PartyInviteRequest{TargetName: "Uzak"})
	far.Level = 60
	w.handlePartyInviteReply(far, &pb.PartyInviteReply{FromName: "Lider", Accept: true})
	if w.partyOf(far) != nil {
		t.Fatal("katılırken fark yeniden denetlenmeli")
	}
}
