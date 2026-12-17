package game

import (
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

// jungleSetup: iki ırktan ikişer kişilik iki parti ve başlamak üzere olan Jungle.
func jungleSetup(t *testing.T) (*World, *eventRun, [2][]*Player) {
	t.Helper()
	w := testWorld()
	w.setupEvents(time.Now())
	ev := w.eventByCode("jungle")
	if ev == nil {
		t.Fatal("jungle yok")
	}
	var ps [2][]*Player
	acc := int64(1)
	for fi, f := range []int16{1, 2} {
		for i := 0; i < 2; i++ {
			p := pvpPlayer(t, w, acc, []string{"Ali", "Veli", "Elif", "Lale"}[acc-1], f, 40, 300+float32(acc), 300)
			p.clientVer = terrainMinClient
			acc++
			ps[fi] = append(ps[fi], p)
		}
		makeParty(t, w, ps[fi]...)
	}
	return w, ev, ps
}

func TestJungleInviteOnlyLeadersOnePartyPerRace(t *testing.T) {
	w, ev, ps := jungleSetup(t)
	// Partisiz biri ve aynı ırktan ikinci bir parti.
	solo := pvpPlayer(t, w, 10, "Tek", 1, 40, 320, 300)
	c1 := pvpPlayer(t, w, 11, "Can", 1, 40, 321, 300)
	c2 := pvpPlayer(t, w, 12, "Cem", 1, 40, 322, 300)
	makeParty(t, w, c1, c2)

	ev.next = time.Now().Add(-time.Second)
	w.updateEvents(time.Now())
	if ev.phase != evInvite || ev.jungle == nil {
		t.Fatal("davet aşamasına geçmeli ve harita kurulmalı")
	}
	if len(ev.monsters) == 0 || ev.jungle.boss == nil {
		t.Fatal("aşama yaratıkları ve boss doğmalı")
	}

	w.handleEventReply(ps[0][1], &pb.EventReply{EventId: "jungle", Accept: true}) // lider değil
	w.handleEventReply(solo, &pb.EventReply{EventId: "jungle", Accept: true})     // partisiz
	if len(ev.joined) != 0 {
		t.Fatal("yalnız parti lideri partisiyle katılabilir")
	}
	w.handleEventReply(ps[0][0], &pb.EventReply{EventId: "jungle", Accept: true})
	if len(ev.joined) != 2 || ps[0][1].event != ev {
		t.Fatalf("lider kabul edince bütün parti girmeli: %d", len(ev.joined))
	}
	w.handleEventReply(c1, &pb.EventReply{EventId: "jungle", Accept: true})
	if c1.event != nil || len(ev.joined) != 2 {
		t.Fatal("aynı ırktan ikinci parti girmemeli")
	}
	w.handleEventReply(ps[1][0], &pb.EventReply{EventId: "jungle", Accept: true})
	if len(ev.joined) != 4 {
		t.Fatal("öbür ırkın partisi girmeli")
	}
	for fi, f := range []pb.Faction{pb.Faction_FACTION_FIRST, pb.Faction_FACTION_SECOND} {
		cx, cz := ev.cfg.Map.Camp(int32(f))
		for _, p := range ps[fi] {
			if !within(p.X, p.Z, cx, cz, 4) {
				t.Fatalf("%s kendi kampında olmalı: (%v, %v) kamp (%v, %v)", p.Name, p.X, p.Z, cx, cz)
			}
		}
	}
}

func TestJungleStagesGatesAndBoss(t *testing.T) {
	w, ev, ps := jungleSetup(t)
	ev.next = time.Now().Add(-time.Second)
	w.updateEvents(time.Now())
	w.handleEventReply(ps[0][0], &pb.EventReply{EventId: "jungle", Accept: true})
	w.handleEventReply(ps[1][0], &pb.EventReply{EventId: "jungle", Accept: true})
	j := &ev.cfg.Jungle
	h := ev.cfg.Map
	a := ps[0][0]
	lane := ev.jungle.lanes[pb.Faction_FACTION_FIRST]

	// Davet sürerken kamptan çıkılmaz.
	if w.jungleAllows(a, a.X, j.Gates[0]+2) {
		t.Fatal("kapılar açılmadan 1. aşamaya geçilmemeli")
	}
	ev.inviteUntil = time.Now().Add(-time.Second)
	w.updateEvents(time.Now())
	if ev.phase != evRunning || lane.opened != 1 {
		t.Fatalf("etkinlik başlamalı ve ilk kapı açılmalı: faz %d açık %d", ev.phase, lane.opened)
	}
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

	// Aşamaları sırayla temizle: her seferinde bir sonraki kapı açılır.
	now := time.Now()
	for si := range j.Asamalar {
		if lane.opened != si+1 {
			t.Fatalf("%d. aşamada açık kapı %d olmalı, %d", si+1, si+1, lane.opened)
		}
		for _, m := range lane.stages[si] {
			w.damageMonster(m, a, m.HP, now)
		}
		w.updateEvents(now)
	}
	if lane.opened != len(j.Gates) {
		t.Fatalf("4 aşamadan sonra arena açılmalı: %d", lane.opened)
	}
	if !w.jungleAllows(a, h.OffX+j.Arena.X+20, j.Arena.Z) {
		t.Fatal("arenaya girilebilmeli")
	}
	if ev.jungle.lanes[pb.Faction_FACTION_SECOND].opened != 1 {
		t.Fatal("öbür ırkın kapıları kendi aşamalarına bağlı")
	}
	if a.inv.Count("jungle_tasi_siyah")+ps[0][1].inv.Count("jungle_tasi_siyah") == 0 &&
		a.inv.Count("jungle_tasi_mavi")+ps[0][1].inv.Count("jungle_tasi_mavi") == 0 {
		t.Log("not: bu koşuda yaratıklardan taş düşmedi (şans)")
	}

	// Boss'u kesen parti kazanır, etkinlik biter, herkes geri döner.
	b := ev.jungle.boss
	a.X, a.Z = b.X+1, b.Z
	w.damageMonster(b, a, b.HP, now)
	w.updateEvents(now)
	if ev.phase != evIdle || a.event != nil {
		t.Fatal("boss ölünce etkinlik bitmeli")
	}
	if a.inv.Count("altin_kutu") != 1 || ps[0][1].inv.Count("altin_kutu") != 1 {
		t.Fatal("kazanan partinin her üyesi kazanan ödülünü almalı")
	}
	if ps[1][0].inv.Count("altin_kutu") != 0 || ps[1][0].inv.Count("bronz_kutu") != 1 {
		t.Fatal("kaybeden parti yalnız herkes ödülünü almalı")
	}
	if w.data.MapAt(a.X, a.Z) == h {
		t.Fatal("bitince herkes geldiği yere dönmeli")
	}
	for _, e := range w.npcs {
		if e.TypeID == jungleGateTypeID {
			t.Fatal("kapılar kalkmalı")
		}
	}
	if len(w.monsters) != 0 {
		t.Fatalf("Jungle yaratıkları kalkmalı: %d", len(w.monsters))
	}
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
