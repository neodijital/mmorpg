package game

import (
	"fmt"
	"log/slog"
	"math/rand/v2"
	"strings"
	"testing"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// TestJungleMapLayout: iki koridor kamptan arenaya yürünebilir, arena düz ve engelsiz.
func TestJungleMapLayout(t *testing.T) {
	d := loadTestData()
	var ev *gamedata.Event
	for _, e := range d.Events {
		if e.Tur == "jungle" {
			ev = e
		}
	}
	if ev == nil {
		t.Fatal("jungle etkinliği yok")
	}
	if len(ev.Times) != 2 || ev.Times[0] != [2]int{14, 0} || ev.Times[1] != [2]int{1, 0} {
		t.Fatalf("Jungle 14.00 ve 01.00'de olmalı: %v", ev.Times)
	}
	j := &ev.Jungle
	if len(j.Asamalar) != 4 || len(j.Gates) != 5 {
		t.Fatalf("4 aşama ve 5 kapı olmalı: %d %d", len(j.Asamalar), len(j.Gates))
	}
	h := ev.Map
	g := h.Terrain
	for _, f := range []pb.Faction{pb.Faction_FACTION_FIRST, pb.Faction_FACTION_SECOND} {
		cx, cz := h.Camp(int32(f))
		ax, az := j.Arena.X, j.Arena.Z
		if !g.PathWalkable(cx-h.OffX, cz, ax, jungleZ(j, f, j.Gates[0])) {
			t.Fatalf("%v: kamptan 1. aşamaya yürünemiyor", f)
		}
		// Koridorun ortası boyunca, her aşamanın içi ve kapılar yürünebilir olmalı.
		for z := j.Gates[0]; z <= j.Gates[len(j.Gates)-1]; z += 2 {
			for _, dx := range []float32{-25, 0, 25} {
				if !g.Walkable(ax+dx, jungleZ(j, f, z)) {
					t.Fatalf("%v: koridorda (%v, %v) yürünemiyor", f, ax+dx, jungleZ(j, f, z))
				}
			}
		}
		if !g.PathWalkable(ax, jungleZ(j, f, j.Gates[len(j.Gates)-1]), ax, az) {
			t.Fatalf("%v: son kapıdan arenaya yürünemiyor", f)
		}
	}
	// Dağlar koridorları ve arenayı kapatır: kamptan yürüyerek koridorun ve arenanın dışına çıkılmaz.
	n := g.N
	seen := make([]bool, n*n)
	cx, cz := h.Camp(1)
	start := int(cz/2)*n + int((cx-h.OffX)/2)
	seen[start] = true
	queue := []int{start}
	hw := j.KoridorGenislik/2 + 25 // dağ eteğine biraz tırmanılabilir
	for k := 0; k < len(queue); k++ {
		i, jj := queue[k]%n, queue[k]/n
		x, z := float32(i*2+1), float32(jj*2+1)
		inLane := x >= j.Arena.X-hw && x <= j.Arena.X+hw
		inArena := within(x, z, j.Arena.X, j.Arena.Z, j.Arena.Yaricap+30)
		if !inLane && !inArena {
			t.Fatalf("kamptan koridorun dışına yürünebiliyor: (%v, %v)", x, z)
		}
		for _, dd := range [][2]int{{1, 0}, {-1, 0}, {0, 1}, {0, -1}} {
			ni, nj := i+dd[0], jj+dd[1]
			if ni < 0 || nj < 0 || ni >= n || nj >= n || seen[nj*n+ni] || !g.Walkable(float32(ni*2+1), float32(nj*2+1)) {
				continue
			}
			seen[nj*n+ni] = true
			queue = append(queue, nj*n+ni)
		}
	}
	// Arena engelsiz: içindeki her nokta yürünebilir ve düz.
	for x := -j.Arena.Yaricap + 2; x <= j.Arena.Yaricap-2; x += 3 {
		for z := -j.Arena.Yaricap + 2; z <= j.Arena.Yaricap-2; z += 3 {
			if x*x+z*z > (j.Arena.Yaricap-2)*(j.Arena.Yaricap-2) {
				continue
			}
			px, pz := j.Arena.X+x, j.Arena.Z+z
			if !g.Walkable(px, pz) {
				t.Fatalf("arenada (%v, %v) yürünemiyor", px, pz)
			}
			if hgt := h.TerrainDef.Height(float64(px), float64(pz)); hgt > 0.5 || hgt < -0.5 {
				t.Fatalf("arena düz olmalı: (%v, %v) yükseklik %.2f", px, pz, hgt)
			}
		}
	}
}

// tWriter: dünyanın günlüğünü (slog) test çıktısına yazar.
type tWriter struct{ t *testing.T }

func (tw tWriter) Write(b []byte) (int, error) {
	tw.t.Log(strings.TrimRight(string(b), "\n"))
	return len(b), nil
}

// jungleBots: şehirde, bağlantısız (test botu gibi) n oyuncu; seviyeleri lv(i).
func jungleBots(t *testing.T, w *World, owner *Player, faction pb.Faction, n int, lv func(i int) int32) []*Player {
	t.Helper()
	classes := botClassOrder
	s := w.data.Genel.Sehir
	prefix := map[pb.Faction]string{pb.Faction_FACTION_FIRST: "Insan", pb.Faction_FACTION_SECOND: "Elf"}[faction]
	var out []*Player
	for i := range n {
		p := w.spawnTestBot(owner, true, i, classes[i%len(classes)], faction, lv(i), s.X+float32(i%10), s.Z+float32(i/10), i, n)
		delete(w.byName, strings.ToLower(p.Name))
		p.Name = fmt.Sprintf("%s%02d", prefix, i+1)
		p.char.Name = p.Name
		w.byName[strings.ToLower(p.Name)] = p
		out = append(out, p)
	}
	return out
}

func jungleEvent(t *testing.T, w *World) *eventRun {
	t.Helper()
	w.setupEvents(time.Now())
	ev := w.eventByCode("jungle")
	if ev == nil {
		t.Fatal("jungle yok")
	}
	return ev
}

// startJungleInvite: daveti başlatır.
func startJungleInvite(t *testing.T, w *World, ev *eventRun, now time.Time) {
	t.Helper()
	ev.next = now.Add(-time.Second)
	w.updateEvents(now)
	if ev.phase != evInvite || ev.jungle == nil {
		t.Fatal("davet aşamasına geçmeli")
	}
}

// closeJungleInvite: başvuruyu kapatıp eşleştirir.
func closeJungleInvite(w *World, ev *eventRun, now time.Time) {
	ev.inviteUntil = now.Add(-time.Second)
	w.updateEvents(now)
}

func applyAll(w *World, ps ...[]*Player) {
	for _, list := range ps {
		for _, p := range list {
			w.handleEventReply(p, &pb.EventReply{EventId: "jungle", Accept: true})
		}
	}
}

func TestJungleMatchPlan(t *testing.T) {
	rng := rand.New(rand.NewPCG(7, 7))
	mk := func(f pb.Faction, n int) []*Player {
		var out []*Player
		for i := range n {
			out = append(out, &Player{Entity: Entity{ID: uint32(int(f)*1000 + i), Faction: f, Level: 50 + int32(rng.IntN(11))}})
		}
		return out
	}
	var apps [3][]*Player
	apps[pb.Faction_FACTION_FIRST] = mk(pb.Faction_FACTION_FIRST, 50)
	apps[pb.Faction_FACTION_SECOND] = mk(pb.Faction_FACTION_SECOND, 48)
	lastTwo := apps[pb.Faction_FACTION_FIRST][48:]
	pairs, left := jungleMatchPlan(apps, 8, 0)
	if len(pairs) != 6 || len(left) != 2 {
		t.Fatalf("50 insan + 48 elf: 6 oda ve 2 artan olmalı: %d oda, %d artan", len(pairs), len(left))
	}
	if left[0] != lastTwo[0] || left[1] != lastTwo[1] {
		t.Fatal("artanlar sona başvuranlar olmalı")
	}
	for i, pr := range pairs {
		for k, g := range pr {
			if len(g.members) != 8 || g.faction != []pb.Faction{pb.Faction_FACTION_FIRST, pb.Faction_FACTION_SECOND}[k] {
				t.Fatalf("oda %d: 8 kişilik %v partisi olmalı", i+1, g.faction)
			}
		}
		if i > 0 {
			for k := range 2 {
				// Seviyeye göre art arda dilimler: partiler birbirine karışmaz.
				if pairs[i-1][k].hi > pr[k].lo || pairs[i-1][k].avg > pr[k].avg {
					t.Fatalf("partiler seviyeye göre sıralı dilimler olmalı: %+v / %+v", pairs[i-1][k], pr[k])
				}
			}
		}
		t.Logf("oda %d: insan ort %.1f (%d–%d) · elf ort %.1f (%d–%d)", i+1, pr[0].avg, pr[0].lo, pr[0].hi, pr[1].avg, pr[1].lo, pr[1].hi)
	}
	// Oda sınırı: fazlası artan olur.
	pairs, left = jungleMatchPlan(apps, 8, 4)
	if len(pairs) != 4 || len(left) != 2+16+16 {
		t.Fatalf("en_fazla_oda 4: 4 oda, 34 artan olmalı: %d %d", len(pairs), len(left))
	}
	// Bir ırktan parti çıkmazsa oda yok.
	var few [3][]*Player
	few[pb.Faction_FACTION_FIRST] = mk(pb.Faction_FACTION_FIRST, 20)
	few[pb.Faction_FACTION_SECOND] = mk(pb.Faction_FACTION_SECOND, 7)
	if pairs, left := jungleMatchPlan(few, 8, 0); len(pairs) != 0 || len(left) != 27 {
		t.Fatal("elf partisi çıkmazsa oda açılmamalı, herkes artan")
	}
}

// TestJungleSixRoomsBotScenario: 50 insan + 48 elf bot başvurur → 6 oda açılır, artan 2 insan mesaj alır ve
// öncelik kazanır, odalar birbirini görmez, her oda kendi boss'u kesilince ayrı biter. Günlük: go test -run
// TestJungleSixRoomsBotScenario -v ./internal/game
func TestJungleSixRoomsBotScenario(t *testing.T) {
	w := testWorld()
	w.cfg.MaxPlayers = 500
	w.log = slog.New(slog.NewTextHandler(tWriter{t}, &slog.HandlerOptions{
		ReplaceAttr: func(_ []string, a slog.Attr) slog.Attr {
			if a.Key == slog.TimeKey {
				return slog.Attr{}
			}
			return a
		}}))
	ev := jungleEvent(t, w)
	gm := pvpPlayer(t, w, 1, "GM", 1, 60, 300, 300)
	rng := rand.New(rand.NewPCG(17, 12))
	lv := func(int) int32 { return 50 + int32(rng.IntN(11)) }
	now := time.Now()
	startJungleInvite(t, w, ev, now)

	humans := jungleBots(t, w, gm, pb.Faction_FACTION_FIRST, 50, lv)
	elves := jungleBots(t, w, gm, pb.Faction_FACTION_SECOND, 48, lv)
	// Kurulu bir parti başvurmaz: üyeler tek tek başvurur, eşleşmede eski partiden çıkar.
	w.nextPartyID++
	old := &Party{id: w.nextPartyID, leader: humans[0].char.ID, members: []int64{humans[0].char.ID, humans[1].char.ID}}
	w.parties[old.id], w.partyByChar[humans[0].char.ID], w.partyByChar[humans[1].char.ID] = old, old, old
	// Seviyesi uymayan başvuramaz.
	low := jungleBots(t, w, gm, pb.Faction_FACTION_FIRST, 1, func(int) int32 { return 49 })[0]
	high := jungleBots(t, w, gm, pb.Faction_FACTION_SECOND, 1, func(int) int32 { return 61 })[0]
	applyAll(w, humans, elves, []*Player{low, high})
	if n := len(ev.jungle.applied); n != 98 {
		t.Fatalf("98 başvuru olmalı (49 ve 61. seviye giremez): %d", n)
	}
	if len(ev.joined) != 0 {
		t.Fatal("başvuru süresince kimse ışınlanmamalı")
	}

	closeJungleInvite(w, ev, now)
	rooms := ev.jungle.rooms
	if ev.phase != evRunning || len(rooms) != 6 || len(ev.joined) != 96 {
		t.Fatalf("6 oda, 96 oyuncu olmalı: faz %d oda %d oyuncu %d", ev.phase, len(rooms), len(ev.joined))
	}
	if w.grid.Layers() != 6 {
		t.Fatalf("6 ayrı örnek katmanı açılmalı: %d", w.grid.Layers())
	}
	var leftover []*Player
	for _, p := range humans {
		if p.event == nil {
			leftover = append(leftover, p)
		}
	}
	if len(leftover) != 2 {
		t.Fatalf("2 insan artmalı: %d", len(leftover))
	}
	for _, p := range leftover {
		if !w.junglePrio[p.char.ID] || p.inst != 0 || w.data.IsEventMap(w.data.MapAt(p.X, p.Z)) {
			t.Fatalf("%s: öncelikli olmalı ve şehirde kalmalı", p.Name)
		}
		t.Logf("artan: %s (seviye %d) → %q", p.Name, p.Level, jungleNoMatchMsg)
	}
	for _, p := range elves {
		if p.event != ev {
			t.Fatalf("%s girmeli (48 elf = 6 parti)", p.Name)
		}
	}
	if pt := w.partyOf(humans[0]); pt == old || (pt != nil && len(pt.members) != 8) {
		t.Fatal("eski partiden çıkıp 8 kişilik Jungle partisine girmeli")
	}

	// Her odada 8+8 oyuncu, kendi kapıları, yaratıkları ve boss'u; oyuncular ırkının kampında.
	insts := map[int32]bool{}
	for _, r := range rooms {
		insts[r.inst] = true
		for _, f := range []pb.Faction{pb.Faction_FACTION_FIRST, pb.Faction_FACTION_SECOND} {
			l := r.lanes[f]
			n := 0
			for _, id := range l.party.members {
				p := w.byChar[id]
				if p.inst != r.inst || p.Faction != f {
					t.Fatalf("oda %d: %s yanlış örnekte", r.no, p.Name)
				}
				cx, cz := ev.cfg.Map.Camp(int32(f))
				if !within(p.X, p.Z, cx, cz, 4) {
					t.Fatalf("%s kampında olmalı", p.Name)
				}
				n++
			}
			if n != 8 || l.opened != 1 || l.hi-l.lo > 10 {
				t.Fatalf("oda %d %v: 8 kişi ve ilk kapı açık olmalı", r.no, f)
			}
		}
		if r.boss == nil || r.boss.inst != r.inst {
			t.Fatal("her odanın kendi boss'u olmalı")
		}
	}
	if len(insts) != 6 {
		t.Fatal("odaların örnek numaraları ayrı olmalı")
	}

	// Odalar birbirini görmez, birbirine vuramaz.
	r1, r2 := rooms[0], rooms[1]
	a := w.byChar[r1.lanes[pb.Faction_FACTION_FIRST].party.members[0]]
	b := w.byChar[r2.lanes[pb.Faction_FACTION_SECOND].party.members[0]]
	c := w.byChar[r1.lanes[pb.Faction_FACTION_SECOND].party.members[0]]
	arena := ev.cfg.Map.OffX + ev.cfg.Jungle.Arena.X
	for i, p := range []*Player{a, b, c} {
		p.X, p.Z = arena+float32(i), ev.cfg.Jungle.Arena.Z
		w.grid.Moved(&p.Entity)
	}
	seen := map[uint32]bool{}
	w.grid.ForEachNear(a.inst, a.X, a.Z, viewRadiusCells, func(e *Entity) { seen[e.ID] = true })
	if seen[b.ID] || seen[r2.boss.ID] || !seen[c.ID] || !seen[r1.boss.ID] {
		t.Fatal("oyuncu yalnız kendi odasındakileri görmeli")
	}
	if w.canHurtPlayer(a, b, now) || !w.canHurtPlayer(a, c, now) {
		t.Fatal("başka odadaki rakibe vurulmamalı, kendi odasındakine vurulabilmeli")
	}
	if f := w.foeByID(a, r2.boss.ID, now); f.m != nil {
		t.Fatal("başka odanın boss'u hedef alınmamalı")
	}

	// Odalar ayrı ayrı biter: sırayla 3, 1, 5, 2, 6, 4. odanın boss'u kesilir (kazanan sırayla insan, elf...).
	order := []int{3, 1, 5, 2, 6, 4}
	for k, no := range order {
		r := rooms[no-1]
		win := []pb.Faction{pb.Faction_FACTION_FIRST, pb.Faction_FACTION_SECOND}[k%2]
		lane := r.lanes[win]
		killer := w.byChar[lane.party.members[0]]
		at := now.Add(time.Duration(6+3*k) * time.Minute)
		for _, stage := range lane.stages {
			for _, m := range stage {
				w.damageMonster(m, killer, m.HP, at)
			}
			w.updateEvents(at)
		}
		if lane.opened != len(ev.cfg.Jungle.Gates) {
			t.Fatalf("oda %d: arena açılmalı", no)
		}
		killer.X, killer.Z = r.boss.X+1, r.boss.Z
		w.damageMonster(r.boss, killer, r.boss.HP, at)
		w.updateEvents(at)
		if !r.done || r.winner != win {
			t.Fatalf("oda %d bitmeli, kazanan %v", no, win)
		}
		for _, l := range r.lanes[1:] {
			for _, id := range l.party.members {
				p := w.byChar[id]
				if p.event != nil || p.inst != 0 || w.data.MapAt(p.X, p.Z) == ev.cfg.Map {
					t.Fatalf("oda %d bitince %s geldiği yere dönmeli", no, p.Name)
				}
				want := 0
				if p.Faction == win {
					want = 1
				}
				if p.inv.Count("altin_kutu") != want || p.inv.Count("bronz_kutu") != 1 {
					t.Fatalf("%s: ödül yanlış", p.Name)
				}
			}
		}
		open := 0
		for _, o := range rooms {
			if !o.done {
				open++
			}
		}
		if k < len(order)-1 && (ev.phase != evRunning || open != len(order)-k-1 || len(ev.joined) != 16*open) {
			t.Fatalf("öbür odalar sürmeli: faz %d açık %d oyuncu %d", ev.phase, open, len(ev.joined))
		}
	}
	if ev.phase != evIdle || ev.jungle != nil || w.grid.Layers() != 0 {
		t.Fatal("bütün odalar bitince etkinlik bitmeli ve örnekler kapanmalı")
	}
	for _, m := range w.monsters {
		if m.event != nil {
			t.Fatal("Jungle yaratıkları kalkmalı")
		}
	}
	for _, e := range w.npcs {
		if e.TypeID == jungleGateTypeID {
			t.Fatal("kapılar kalkmalı")
		}
	}
	if w.partyOf(a) != nil {
		t.Fatal("Jungle partisi oda bitince dağılmalı")
	}
}

// TestJunglePriorityNextRound: artan oyuncu bir sonraki Jungle'da en son başvursa da partiye ilk yerleşir.
func TestJunglePriorityNextRound(t *testing.T) {
	w := testWorld()
	w.cfg.MaxPlayers = 100
	ev := jungleEvent(t, w)
	gm := pvpPlayer(t, w, 1, "GM", 1, 60, 300, 300)
	now := time.Now()
	humans := jungleBots(t, w, gm, pb.Faction_FACTION_FIRST, 9, func(i int) int32 { return 51 + int32(i) })
	elves := jungleBots(t, w, gm, pb.Faction_FACTION_SECOND, 8, func(i int) int32 { return 52 })

	startJungleInvite(t, w, ev, now)
	applyAll(w, humans, elves)
	closeJungleInvite(w, ev, now)
	last := humans[8]
	if len(ev.jungle.rooms) != 1 || last.event != nil || !w.junglePrio[last.char.ID] {
		t.Fatal("1 oda açılmalı, son başvuran insan artmalı ve öncelik kazanmalı")
	}
	// Süre dolar: oda boss kesilmeden kapanır, herkes yalnız "herkes" ödülünü alır.
	ev.endAt = now.Add(-time.Second)
	w.updateEvents(now)
	if ev.phase != evIdle || w.grid.Layers() != 0 || humans[0].inst != 0 || humans[0].inv.Count("bronz_kutu") != 1 {
		t.Fatal("süre dolunca oda kapanmalı")
	}

	// İkinci tur: öncelikli oyuncu en son başvurur ama girer; ilk turda giren biri artar.
	startJungleInvite(t, w, ev, now)
	applyAll(w, humans[:8], elves, []*Player{last})
	closeJungleInvite(w, ev, now)
	if last.event != ev || w.junglePrio[last.char.ID] {
		t.Fatal("öncelikli oyuncu partiye ilk yerleşmeli ve önceliği düşmeli")
	}
	if humans[7].event != nil || !w.junglePrio[humans[7].char.ID] {
		t.Fatal("bu kez sıradaki son başvuran artmalı")
	}
}

// TestJungleStagesGatesAndBoss: kapılar aşama aşama açılır, koridordan ve öbür koridora geçilmez, şehre dönen
// oyuncu ana dünyaya (inst 0) döner, boss'u kesen parti kazanır.
func TestJungleStagesGatesAndBoss(t *testing.T) {
	w := testWorld()
	w.cfg.MaxPlayers = 100
	ev := jungleEvent(t, w)
	gm := pvpPlayer(t, w, 1, "GM", 1, 60, 300, 300)
	now := time.Now()
	humans := jungleBots(t, w, gm, pb.Faction_FACTION_FIRST, 8, func(int) int32 { return 55 })
	elves := jungleBots(t, w, gm, pb.Faction_FACTION_SECOND, 8, func(int) int32 { return 55 })
	startJungleInvite(t, w, ev, now)
	applyAll(w, humans, elves)
	closeJungleInvite(w, ev, now)
	j := &ev.cfg.Jungle
	h := ev.cfg.Map
	room := ev.jungle.rooms[0]
	lane := room.lanes[pb.Faction_FACTION_FIRST]
	a := humans[0]

	if !w.jungleAllows(a, h.OffX+j.Arena.X, j.Gates[0]+5) {
		t.Fatal("1. aşamaya girilebilmeli")
	}
	if w.jungleAllows(a, h.OffX+j.Arena.X, j.Gates[1]+2) {
		t.Fatal("1. aşama temizlenmeden 2. aşamaya geçilmemeli")
	}
	if w.jungleAllows(a, h.OffX+j.Arena.X+j.KoridorGenislik, j.Gates[0]+5) {
		t.Fatal("koridorun dışına çıkılmamalı")
	}
	if w.jungleAllows(a, h.OffX+j.Arena.X, jungleZ(j, pb.Faction_FACTION_SECOND, j.Gates[0]+5)) {
		t.Fatal("öbür ırkın koridoruna geçilmemeli")
	}
	for si := range j.Asamalar {
		if lane.opened != si+1 {
			t.Fatalf("%d. aşamada açık kapı %d olmalı, %d", si+1, si+1, lane.opened)
		}
		for _, m := range lane.stages[si] {
			if m.Level < 45 || m.Level > 59 {
				t.Fatalf("%s seviyesi 45–59 arasında olmalı: %d", m.def.Kod, m.Level)
			}
			w.damageMonster(m, a, m.HP, now)
		}
		w.updateEvents(now)
	}
	if lane.opened != len(j.Gates) || !w.jungleAllows(a, h.OffX+j.Arena.X+20, j.Arena.Z) {
		t.Fatal("4 aşamadan sonra arena açılmalı")
	}
	if room.lanes[pb.Faction_FACTION_SECOND].opened != 1 {
		t.Fatal("öbür ırkın kapıları kendi aşamalarına bağlı")
	}

	// Şehre dönen ana dünyaya döner ve etkinlikten çıkar.
	quit := humans[7]
	w.teleport(quit, w.data.Genel.Sehir.X, w.data.Genel.Sehir.Z)
	if quit.inst != 0 {
		t.Fatal("Jungle haritasından çıkan ana dünyaya dönmeli")
	}
	w.updateEvents(now)
	if quit.event != nil {
		t.Fatal("şehre dönen etkinlikten çıkmalı")
	}

	b := room.boss
	a.X, a.Z = b.X+1, b.Z
	w.damageMonster(b, a, b.HP, now)
	w.updateEvents(now)
	if ev.phase != evIdle || a.event != nil {
		t.Fatal("tek oda bitince etkinlik bitmeli")
	}
	if a.inv.Count("altin_kutu") != 1 || humans[1].inv.Count("altin_kutu") != 1 || quit.inv.Count("altin_kutu") != 0 {
		t.Fatal("kazanan partide sona kalanlar kazanan ödülünü almalı")
	}
	if elves[0].inv.Count("altin_kutu") != 0 || elves[0].inv.Count("bronz_kutu") != 1 {
		t.Fatal("kaybeden parti yalnız herkes ödülünü almalı")
	}
	if w.data.MapAt(a.X, a.Z) == h {
		t.Fatal("bitince herkes geldiği yere dönmeli")
	}
}

// TestJungleBossBlocksOtherInstance: canavar başka odadaki oyuncuyu kovalamaz; ölen oyuncunun sandığı odasında kalır.
func TestJungleMonsterIgnoresOtherInstance(t *testing.T) {
	w := testWorld()
	m := testMonster(w, "kara_ayi", 100, 100)
	p := pvpPlayer(t, w, 1, "Ali", 1, 40, 101, 100)
	if !w.validMonsterTarget(m, p) {
		t.Fatal("aynı örnekte hedef alınabilmeli")
	}
	w.grid.AddLayer(5, 0, 0, 1000, 1000)
	w.setInst(&p.Entity, 5)
	if w.validMonsterTarget(m, p) {
		t.Fatal("başka örnekteki oyuncu hedef alınmamalı")
	}
	seen := false
	w.grid.ForEachNear(0, 100, 100, 1, func(e *Entity) { seen = seen || e.ID == p.ID })
	if seen {
		t.Fatal("örnekteki oyuncu ana dünyada görünmemeli")
	}
	w.setInst(&p.Entity, 0)
	w.grid.RemoveLayer(5)
}

func TestJungleStoneGivesOneWeaponOrAccessory(t *testing.T) {
	w := testWorld()
	p, _ := joinFaction(t, w, 1, "Ali", 1, 300, 300)
	hz := w.data.Genel.Sehir.Hazinedar
	p.X, p.Z = hz.X, hz.Z+1
	allowed := map[string]bool{"silah": true, "yuzuk": true, "kupe": true, "kolye": true, "kemer": true}
	for _, kod := range []string{"jungle_tasi_siyah", "jungle_tasi_mavi", "jungle_tasi_kirmizi", "jungle_tasi_silver"} {
		box := w.data.Boxes[kod]
		if box == nil || box.Rastgele == nil {
			t.Fatalf("%s rastgele taş olmalı", kod)
		}
		for range 30 {
			p.inv = NewInventory(len(p.inv.Slots))
			p.inv.Add(w.data, kod, 1)
			w.openBox(p, 0, w.data.Items[kod])
			if p.inv.Count(kod) != 0 {
				t.Fatalf("%s kırılmalı", kod)
			}
			if used(p.inv) != 1 {
				t.Fatalf("%s'ndan kesin bir eşya çıkmalı", kod)
			}
			for _, it := range w.data.ItemOrder {
				if it.Kaynak == "boss" && p.inv.Count(it.Kod) > 0 {
					t.Fatalf("taştan boss eşyası çıkmamalı: %s", it.Kod)
				}
			}
		}
		for _, it := range box.Rastgele.Items {
			if !allowed[it.Tur] {
				t.Fatalf("taşta silah/takı dışı eşya: %s", it.Kod)
			}
		}
	}
	// Taş ne kadar değerliyse yüksek seviyeli eşya şansı o kadar yüksek; her taşta yüksek seviye düşük seviyeden az.
	hi := func(kod string) float64 {
		r := w.data.Boxes[kod].Rastgele
		var s float64
		for i, it := range r.Items {
			if it.Seviye >= 40 {
				s += r.Weights[i] / r.Total
			}
		}
		return s
	}
	if !(hi("jungle_tasi_siyah") < hi("jungle_tasi_mavi") && hi("jungle_tasi_mavi") < hi("jungle_tasi_kirmizi") &&
		hi("jungle_tasi_kirmizi") < hi("jungle_tasi_silver") && hi("jungle_tasi_silver") < 0.5) {
		t.Fatal("taşların yüksek seviye şansı siyah < mavi < kırmızı < silver olmalı ve yarıdan az")
	}
}

// TestJungleStoneDropOrder: düşme sıklığı siyah > mavi > kırmızı > silver.
func TestJungleStoneDropOrder(t *testing.T) {
	d := loadTestData()
	for _, ev := range d.Events {
		if ev.Tur != "jungle" {
			continue
		}
		for _, a := range ev.Jungle.Asamalar {
			for _, mc := range a.Mobs {
				ch := map[string]float64{}
				for _, dr := range d.Monsters[mc.Monster].Dusenler {
					ch[dr.Esya] = dr.Sans
				}
				if !(ch["jungle_tasi_siyah"] > ch["jungle_tasi_mavi"] && ch["jungle_tasi_mavi"] > ch["jungle_tasi_kirmizi"] &&
					ch["jungle_tasi_kirmizi"] > ch["jungle_tasi_silver"] && ch["jungle_tasi_silver"] > 0) {
					t.Fatalf("%s: taş sıklığı siyah > mavi > kırmızı > silver olmalı: %v", mc.Monster, ch)
				}
			}
		}
	}
}

func used(inv *Inventory) int {
	n := 0
	for _, s := range inv.Slots {
		if s.ID != "" {
			n++
		}
	}
	return n
}
