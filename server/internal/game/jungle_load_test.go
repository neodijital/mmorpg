package game

import (
	"io"
	"net"
	"os"
	"runtime"
	"slices"
	"strconv"
	"testing"
	"time"

	"mmo/internal/netx"
	"mmo/internal/pb"
	"mmo/internal/session"
	"mmo/internal/store"
)

// TestJungleLoad: Jungle odalarının sunucuya yükü (Claude ölçümü 17.12.2026). İsteğe bağlı, gerçek zamanlı:
//
//	JUNGLE_YUK=20 go test -run TestJungleLoad -v ./internal/game      (oda sayısı; JUNGLE_YUK_SN süre, varsayılan 20)
//
// Her odaya 8+8 gerçek bağlantılı (paketleri kodlanıp gönderilen) 55. seviye oyuncu girer; herkes 1. aşamanın
// yaratıklarına otomatik saldırı ve skill'le vurur, yaratıklar kovalar ve vurur. Odalar açılmadan önce ve
// sonra bellek, dövüş sırasında tick süresi ölçülür.
func TestJungleLoad(t *testing.T) {
	rooms, _ := strconv.Atoi(os.Getenv("JUNGLE_YUK"))
	if rooms <= 0 {
		t.Skip("JUNGLE_YUK=oda_sayısı ile çalışır")
	}
	secs := 20
	if v, err := strconv.Atoi(os.Getenv("JUNGLE_YUK_SN")); err == nil && v > 0 {
		secs = v
	}
	w := testWorld()
	w.cfg.MaxPlayers = rooms*16 + 10
	ev := jungleEvent(t, w)
	ev.cfg.Jungle.EnFazlaOda = 0
	ev.endAt = time.Now().Add(time.Hour)
	s := w.data.Genel.Sehir
	classes := botClassOrder
	var ps []*Player
	for i := range rooms * 16 {
		srv, cli := net.Pipe()
		go func() { _, _ = io.Copy(io.Discard, cli) }()
		conn := netx.NewConn(srv)
		t.Cleanup(conn.Close)
		acc := int64(i + 1)
		f := int16(1 + i%2)
		res := w.join(evJoin{conn: conn, ticket: session.WorldTicket{AccountID: acc, CharacterID: acc},
			char: &store.Character{ID: acc, AccountID: acc, Name: "Yuk" + strconv.Itoa(i), MapID: 1, X: s.X + float32(i%20), Z: s.Z + float32(i/20%20),
				Level: 55, Class: int16(classes[(i/2)%len(classes)]), Faction: f, HP: 1, MP: 1}})
		p := res.player
		w.handle(evReady{player: p, conn: conn})
		p.Level = 55
		w.equipBotGear(p, 55, 3, "")
		w.recalc(p)
		p.HP, p.MP = p.MaxHP, p.dv.MaxMP
		ps = append(ps, p)
	}
	w.doTick() // ilk görünürlük paketleri
	heap := func() uint64 {
		runtime.GC()
		var m runtime.MemStats
		runtime.ReadMemStats(&m)
		return m.HeapAlloc
	}
	before := heap()
	now := time.Now()
	startJungleInvite(t, w, ev, now)
	applyAll(w, ps)
	closeJungleInvite(w, ev, now)
	if len(ev.jungle.rooms) != rooms {
		t.Fatalf("%d oda açılmalı: %d", rooms, len(ev.jungle.rooms))
	}
	after := heap()
	nMon := 0
	for _, r := range ev.jungle.rooms {
		nMon += len(r.monsters)
	}

	// Herkes kendi koridorunun 1. aşamasındaki bir yaratığın yanına gider ve saldırır.
	type fighter struct {
		p    *Player
		lane *jungleLane
	}
	var fs []fighter
	for _, r := range ev.jungle.rooms {
		for _, l := range r.lanes[1:] {
			for k, id := range l.party.members {
				fs = append(fs, fighter{w.byChar[id], l})
				_ = k
			}
		}
	}
	retarget := func(f fighter, k int) {
		p := f.p
		if p.Dead {
			w.handleRevive(p)
			return
		}
		if m := w.monsters[p.target]; m != nil && !m.Dead {
			return
		}
		st := f.lane.stages[max(f.lane.opened-1, 0)%len(f.lane.stages)]
		alive := slices.DeleteFunc(slices.Clone(st), func(m *Monster) bool { return m.Dead })
		if len(alive) == 0 {
			return
		}
		m := alive[k%len(alive)]
		w.teleport(p, m.X+1.5, m.Z)
		w.handleAttack(p, &pb.AttackRequest{TargetId: m.ID})
	}
	var took []time.Duration
	tick := time.NewTicker(100 * time.Millisecond)
	defer tick.Stop()
	for n := 0; n < secs*10; n++ {
		<-tick.C
		for k, f := range fs {
			retarget(f, k)
			if f.p.target != 0 && n%5 == k%5 { // yarım saniyede bir skill dener
				for _, sk := range w.data.SkillOrder {
					if sk.Class == f.p.Class && sk.Seviye <= f.p.Level && w.skillReady(f.p, sk, time.Now()) && sk.TargetKind() == "dusman" {
						w.handleUseSkill(f.p, &pb.UseSkillRequest{SkillId: sk.Kod, TargetId: f.p.target})
						break
					}
				}
			}
			f.p.MP = f.p.dv.MaxMP
		}
		st := time.Now()
		w.doTick()
		took = append(took, time.Since(st))
	}
	slices.Sort(took)
	var sum time.Duration
	for _, d := range took {
		sum += d
	}
	avg := sum / time.Duration(len(took))
	dead := 0
	for _, r := range ev.jungle.rooms {
		for _, m := range r.monsters {
			if m.Dead {
				dead++
			}
		}
	}
	t.Logf("oda %d · oyuncu %d · yaratık %d (öldürülen %d) · süre %d sn", rooms, len(ps), nMon, dead, secs)
	t.Logf("odaların belleği: %.1f MB (oda başına %.0f KB)", float64(after-before)/1e6, float64(after-before)/1e3/float64(rooms))
	t.Logf("tick süresi (bütçe 100 ms): ortalama %.2f ms · p95 %.2f ms · en kötü %.2f ms · CPU kullanımı ~%%%.1f (tek çekirdek)",
		ms(avg), ms(took[len(took)*95/100]), ms(took[len(took)-1]), ms(avg)/100*100)
	t.Logf("çekirdek sayısı %d, %s", runtime.NumCPU(), runtime.GOARCH)
}

func ms(d time.Duration) float64 { return float64(d.Microseconds()) / 1000 }
