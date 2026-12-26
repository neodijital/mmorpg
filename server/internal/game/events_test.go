package game

import (
	"strings"
	"testing"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
	"mmo/internal/session"
	"mmo/internal/store"
)

func TestNextEventTime(t *testing.T) {
	w := testWorld()
	dalga, hazine := w.data.Events[0], w.data.Events[1]
	tue := time.Date(2026, 12, 15, 21, 0, 0, 0, istanbul) // salı
	if got := nextEventTime(hazine, tue); got.Day() != 15 || got.Hour() != 23 {
		t.Fatalf("hazine salı 23:00 olmalı: %v", got)
	}
	if got := nextEventTime(dalga, tue); got.Day() != 16 || got.Hour() != 23 {
		t.Fatalf("dalga çarşamba 23:00 olmalı: %v", got)
	}
	if got := nextEventTime(hazine, tue.Add(150*time.Minute)); got.Day() != 17 {
		t.Fatalf("salı 23:30'dan sonra hazine perşembe olmalı: %v", got)
	}
}

func TestEventWarning(t *testing.T) {
	w := testWorld()
	w.setupEvents(time.Now())
	ev := w.timedEvents[0]
	_, tc := join(t, w, 1, "Ayse", 300, 300)
	tc.drain()
	ev.next, ev.warned = time.Now().Add(9*time.Minute), false
	w.updateEvents(time.Now())
	for i := 0; i < 50; i++ {
		if n := tc.next(t).GetEventNotice(); n != nil {
			if !ev.warned || n.Text == "" {
				t.Fatal("uyarı eksik")
			}
			return
		}
	}
	t.Fatal("uyarı gelmedi")
}

func waitInvite(t *testing.T, tc *testClient) *pb.EventInvite {
	t.Helper()
	for i := 0; i < 50; i++ {
		if inv := tc.next(t).GetEventInvite(); inv != nil {
			return inv
		}
	}
	t.Fatal("davet gelmedi")
	return nil
}

func TestEventInviteJoinAndReturn(t *testing.T) {
	w := testWorld()
	w.setupEvents(time.Now())
	ev := w.timedEvents[0]
	a, ta := join(t, w, 1, "Ayse", 300, 300)
	b, _ := join(t, w, 2, "Veli", 310, 300)
	low, tl := join(t, w, 3, "Cirak", 320, 300)
	a.Level, b.Level, low.Level = 12, 12, 1
	ta.drain()
	tl.drain()

	ev.next = time.Now().Add(-time.Second)
	w.updateEvents(time.Now())
	if ev.phase != evInvite {
		t.Fatal("davet aşamasına geçmeli")
	}
	inv := waitInvite(t, ta)
	if inv.EventId != ev.cfg.Kod || inv.AcceptUntilMs <= time.Now().UnixMilli() {
		t.Fatalf("davet eksik: %+v", inv)
	}
	select {
	case env := <-tl.in:
		if env.GetEventInvite() != nil {
			t.Fatal("seviyesi düşük oyuncu davet almamalı")
		}
	case <-time.After(50 * time.Millisecond):
	}

	w.handleEventReply(a, &pb.EventReply{EventId: ev.cfg.Kod, Accept: true})
	w.handleEventReply(b, &pb.EventReply{EventId: ev.cfg.Kod, Accept: false})
	w.handleEventReply(low, &pb.EventReply{EventId: ev.cfg.Kod, Accept: true})
	if w.data.MapAt(a.X, a.Z) != ev.cfg.Map || a.event != ev {
		t.Fatal("kabul eden etkinlik haritasına gitmeli")
	}
	if w.data.MapAt(b.X, b.Z) == ev.cfg.Map || w.data.MapAt(low.X, low.Z) == ev.cfg.Map || len(ev.joined) != 1 {
		t.Fatal("reddeden ve seviyesi düşük olan gitmemeli")
	}

	// Kabul süresi biter: etkinlik başlar.
	ev.inviteUntil = time.Now().Add(-time.Second)
	w.updateEvents(time.Now())
	if ev.phase != evRunning || ev.wave != 1 || len(ev.monsters) == 0 {
		t.Fatalf("etkinlik başlamalı ve ilk dalga gelmeli: dalga %d", ev.wave)
	}
	w.handleEventReply(b, &pb.EventReply{EventId: ev.cfg.Kod, Accept: true})
	if b.event != nil {
		t.Fatal("süre dolunca katılınmamalı")
	}

	// Süre biter: geldiği yere döner.
	ev.endAt = time.Now().Add(-time.Second)
	w.updateEvents(time.Now())
	if ev.phase != evIdle || a.event != nil || len(ev.joined) != 0 {
		t.Fatal("etkinlik bitmeli")
	}
	if a.X < 290 || a.X > 310 || a.Z < 290 || a.Z > 310 {
		t.Fatalf("geldiği yere dönmeli: %v %v", a.X, a.Z)
	}
	if a.inv.Count("bronz_kutu") != 1 || a.inv.Count("altin_kutu") != 0 {
		t.Fatal("sona kalan herkese bronz kutu; puansız olan ilk sıra ödülü almamalı")
	}
	if len(w.monsters) != 0 {
		t.Fatalf("etkinlik canavarları kalkmalı: %d", len(w.monsters))
	}
	if ev.cfg.Enabled() != !ev.next.IsZero() || (!ev.next.IsZero() && !ev.next.After(time.Now())) {
		t.Fatal("sonraki saat kurulmalı (kapalıysa kurulmamalı)")
	}
}

func TestEventLeaveAndNoOne(t *testing.T) {
	w := testWorld()
	w.setupEvents(time.Now())
	ev := w.timedEvents[0]
	a, _ := join(t, w, 1, "Ayse", 300, 300)
	a.Level = 12
	ev.next = time.Now().Add(-time.Second)
	w.updateEvents(time.Now())
	w.handleEventReply(a, &pb.EventReply{EventId: ev.cfg.Kod, Accept: true})
	// Şehre dön: etkinlikten çıkar.
	w.recall(a, time.Now())
	w.updateEvents(time.Now())
	if a.event != nil || len(ev.joined) != 0 {
		t.Fatal("şehre dönen etkinlikten çıkmalı")
	}
	// Kimse kalmadan kabul süresi biterse etkinlik yapılmaz.
	ev.inviteUntil = time.Now().Add(-time.Second)
	w.updateEvents(time.Now())
	if ev.phase != evIdle {
		t.Fatal("katılan yoksa etkinlik iptal olmalı")
	}
}

func TestEventMapLoginGoesToCity(t *testing.T) {
	w := testWorld()
	h := w.data.Events[0].Map
	x, z := h.Entry()
	tc := newTestClient(t)
	res := w.join(evJoin{conn: tc.conn, ticket: session.WorldTicket{AccountID: 1, CharacterID: 1},
		char: &store.Character{ID: 1, AccountID: 1, Name: "Ayse", MapID: h.ID, X: x, Z: z, Level: 12,
			Class: int16(pb.CharacterClass_CLASS_WARRIOR), Faction: 1, HP: 1_000_000, MP: 1_000_000}})
	if res.player == nil || w.data.MapAt(res.player.X, res.player.Z) == h {
		t.Fatal("etkinlik haritasında kalmış oyuncu şehirde başlamalı")
	}
}

func startEvent(t *testing.T, w *World, ev *eventRun, ps ...*Player) {
	t.Helper()
	ev.next = time.Now().Add(-time.Second)
	ev.warned = true
	w.updateEvents(time.Now())
	for _, p := range ps {
		p.Level = 12
		w.handleEventReply(p, &pb.EventReply{EventId: ev.cfg.Kod, Accept: true})
	}
	ev.inviteUntil = time.Now().Add(-time.Second)
	w.updateEvents(time.Now())
	if ev.phase != evRunning {
		t.Fatal("etkinlik başlamalı")
	}
}

func TestEventWavesAndRewards(t *testing.T) {
	w := testWorld()
	w.setupEvents(time.Now())
	ev := w.timedEvents[0]
	a, _ := join(t, w, 1, "Ayse", 300, 300)
	b, _ := join(t, w, 2, "Veli", 300, 300)
	startEvent(t, w, ev, a, b)
	for wave := 1; wave <= len(ev.cfg.Waves); wave++ {
		if ev.wave != wave {
			t.Fatalf("dalga %d beklenirken %d", wave, ev.wave)
		}
		for _, m := range ev.monsters {
			if !m.Dead {
				m.dmg[a.ID] = 100
				m.dmg[b.ID] = 10
				w.killMonster(m, time.Now())
			}
		}
		w.updateEvents(time.Now())
	}
	if ev.phase != evIdle {
		t.Fatal("son dalga temizlenince etkinlik erken bitmeli")
	}
	// 5. ve 10. dalganın kutuları vuran herkesin; hasar sırası fark etmez.
	for _, p := range []*Player{a, b} {
		if p.inv.Count("altin_kutu") != 0 || p.inv.Count("gumus_kutu") != 2 || p.inv.Count("bronz_kutu") != 1 {
			t.Fatalf("%s: bronz + 2 gümüş almalı", p.Name)
		}
	}
	if w.data.MapAt(a.X, a.Z) == ev.cfg.Map {
		t.Fatal("bitince geri dönmeli")
	}
}

// Süre dolunca dalgalar üst üste gelir; geride kalan canavar yalnız kendi dalgasını eksik bırakır.
func TestEventWavesPartial(t *testing.T) {
	w := testWorld()
	w.setupEvents(time.Now())
	ev := w.timedEvents[0]
	a, _ := join(t, w, 1, "Ayse", 300, 300)
	b, _ := join(t, w, 2, "Veli", 300, 300)
	startEvent(t, w, ev, a, b)
	kept := ev.monsters[0] // 1. dalgadan biri hep yaşar
	for ev.wave < 6 {
		for _, m := range ev.monsters {
			if !m.Dead && m != kept {
				m.dmg[a.ID] = 100
				w.killMonster(m, time.Now())
			}
		}
		if ev.wave == 6 {
			break
		}
		ev.waveAt = time.Now().Add(-time.Hour)
		w.updateEvents(time.Now())
	}
	for _, m := range ev.monsters {
		if !m.Dead && m != kept {
			m.dmg[a.ID] = 100
			w.killMonster(m, time.Now())
		}
	}
	ev.endAt = time.Now().Add(-time.Second)
	w.updateEvents(time.Now())
	if a.inv.Count("gumus_kutu") != 1 || a.inv.Count("bronz_kutu") != 1 {
		t.Fatalf("5 dalga temizlendi, bir gümüş kutu olmalı: %d", a.inv.Count("gumus_kutu"))
	}
	if b.inv.Count("gumus_kutu") != 0 || b.inv.Count("bronz_kutu") != 1 {
		t.Fatal("hiç vurmayan yalnız bronz almalı")
	}
}

func TestEventWaveTimeout(t *testing.T) {
	w := testWorld()
	w.setupEvents(time.Now())
	ev := w.timedEvents[0]
	a, _ := join(t, w, 1, "Ayse", 300, 300)
	startEvent(t, w, ev, a)
	ev.waveAt = time.Now().Add(-time.Hour)
	w.updateEvents(time.Now())
	if ev.wave != 2 {
		t.Fatal("dalga süresi dolunca sonraki dalga gelmeli")
	}
}

func TestTreasureHunt(t *testing.T) {
	w := testWorld()
	w.setupEvents(time.Now())
	ev := w.eventByCode("hazine_avi")
	a, _ := join(t, w, 1, "Ayse", 300, 300)
	b, _ := join(t, w, 2, "Veli", 300, 300)
	startEvent(t, w, ev, a, b)
	if len(ev.chests) != ev.cfg.Hazine.Adet {
		t.Fatalf("%d sandık olmalı: %d", ev.cfg.Hazine.Adet, len(ev.chests))
	}
	for i := 0; i < 3; i++ {
		c := ev.chests[0]
		w.teleport(a, c.X, c.Z)
		w.checkTreasure(a)
	}
	if ev.score[a.char.ID] != 3 || len(ev.chests) != ev.cfg.Hazine.Adet {
		t.Fatalf("3 sandık toplanmalı, yerine yenisi çıkmalı: %d", ev.score[a.char.ID])
	}
	ev.endAt = time.Now().Add(-time.Second)
	w.updateEvents(time.Now())
	if a.inv.Count("altin_kutu") != 1 || a.inv.Count("gumus_kutu") != 1 || b.inv.Count("altin_kutu") != 0 || b.inv.Count("gumus_kutu") != 1 {
		t.Fatal("ödüller yanlış: sandık toplamayan sıra ödülü almamalı")
	}
	if len(ev.chests) != 0 {
		t.Fatal("sandıklar kalkmalı")
	}
	for _, n := range w.npcs {
		if n.TypeID == treasureTypeID {
			t.Fatal("hazine NPC'si kalmamalı")
		}
	}
}

// Etkinlik duyurusu: yeni istemci CHAT_EVENT (etkinlik kodlu, ortada pencere açan EventNotice yok), eski istemci
// CHAT_ANNOUNCE + EventNotice alır. Davet duyurudan önce gelir (istemci [Katıl]'ı buna göre ekler).
func TestEventAnnounceNewAndOldClient(t *testing.T) {
	w := testWorld()
	w.setupEvents(time.Now())
	ev := w.timedEvents[0]
	w.timedEvents = w.timedEvents[:1] // gerçek saat başka bir etkinliğin duyuru dakikasına denk gelirse karışmasın
	yeni, ty := join(t, w, 1, "Yeni", 300, 300)
	eski, te := join(t, w, 2, "Eski", 310, 300)
	yeni.clientVer, eski.clientVer = duyuruMinClient, duyuruMinClient-1
	yeni.Level, eski.Level = 12, 12
	ty.drain()
	te.drain()

	ev.next, ev.warned = time.Now().Add(9*time.Minute), false
	w.updateEvents(time.Now())
	ev.next = time.Now().Add(-time.Second)
	w.updateEvents(time.Now())

	collect := func(tc *testClient) (notices, events, announces, invites int, inviteBeforeJoinable bool) {
		for {
			select {
			case env := <-tc.in:
				if env.GetEventNotice() != nil {
					notices++
				}
				if env.GetEventInvite() != nil {
					invites++
				}
				if m := env.GetChatMsg(); m != nil {
					switch m.Channel {
					case pb.ChatChannel_CHAT_EVENT:
						if m.EventId != ev.cfg.Kod {
							t.Fatalf("duyuruda etkinlik kodu olmalı: %+v", m)
						}
						if strings.Contains(m.Text, "başvur") && invites > 0 {
							inviteBeforeJoinable = true
						}
						events++
					case pb.ChatChannel_CHAT_ANNOUNCE:
						announces++
					}
				}
			case <-time.After(50 * time.Millisecond):
				return
			}
		}
	}
	n, e, a, i, order := collect(ty)
	if n != 0 || a != 0 || e != 2 || i != 1 || !order {
		t.Fatalf("yeni istemci: notice %d, duyuru %d, eski duyuru %d, davet %d, sıra %v", n, e, a, i, order)
	}
	n, e, a, i, _ = collect(te)
	if n != 1 || e != 0 || a != 2 || i != 1 {
		t.Fatalf("eski istemci: notice %d, duyuru %d, eski duyuru %d, davet %d", n, e, a, i)
	}
}

// TestEventAcceptDuringDuel: düello maçındaki oyuncu etkinlik davetini kabul edip arenadan ışınlanamaz.
func TestEventAcceptDuringDuel(t *testing.T) {
	w := testWorld()
	w.setupEvents(time.Now())
	ev := w.timedEvents[0]
	p, _ := join(t, w, 1, "Ayse", 300, 300)
	p.Level = 30
	ev.next = time.Now().Add(-time.Second)
	w.updateEvents(time.Now())
	p.duel = &duelLive{phase: "dovus"}
	w.handleEventReply(p, &pb.EventReply{EventId: ev.cfg.Kod, Accept: true})
	if p.event != nil {
		t.Fatal("maçtaki oyuncu etkinliğe girmemeli")
	}
	p.duel = nil
	w.handleEventReply(p, &pb.EventReply{EventId: ev.cfg.Kod, Accept: true})
	if p.event != ev {
		t.Fatal("maç bitince davet hâlâ geçerliyse girebilmeli")
	}
}

// Etkinlik son canavarla biter ve oyuncu aynı anda gönderilir: açmadığı sandıklar kendisine verilir; ana dünyadaki
// sandığı ve başkasının sandığı yerinde kalır.
func TestEventEndDeliversUnopenedChests(t *testing.T) {
	w := testWorld()
	w.setupEvents(time.Now())
	ev := w.timedEvents[0]
	a, _ := join(t, w, 1, "Ayse", 300, 300)
	b, _ := join(t, w, 2, "Veli", 310, 300)
	drop := func(p *Player, gold int64, items ...gamedata.ItemCount) {
		w.dropChest(p, &Monster{Entity: Entity{X: p.X, Z: p.Z}}, gold, items)
	}
	drop(a, 7)
	startEvent(t, w, ev, a, b)
	drop(a, 50, gamedata.ItemCount{Item: "kucuk_can_iksiri", Count: 3})
	drop(a, 20)
	drop(b, 5)
	gold, potions := a.gold, a.inv.Count("kucuk_can_iksiri")
	// b etkinlik bitmeden çıktı: sandığı kendiliğinden verilmez, süresi dolunca kalkar.
	w.teleport(b, w.data.Genel.Sehir.X, w.data.Genel.Sehir.Z)
	w.finishEvent(ev, time.Now())
	if a.gold != gold+70 || a.inv.Count("kucuk_can_iksiri") != potions+3 {
		t.Fatalf("açılmayan sandıklar verilmeli: Gold +%d, iksir +%d", a.gold-gold, a.inv.Count("kucuk_can_iksiri")-potions)
	}
	if len(w.chests) != 2 {
		t.Fatalf("ana dünyadaki ve başkasının sandığı kalmalı: %d", len(w.chests))
	}
}
