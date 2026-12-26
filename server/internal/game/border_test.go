package game

import (
	"testing"
	"time"

	"mmo/internal/pb"
)

// borderWorld: Sınır Savaşı hemen başlamış bir dünya.
func borderWorld(t *testing.T) (*World, *eventRun) {
	t.Helper()
	w := testWorld()
	w.placeGates()
	now := time.Now()
	w.setupEvents(now)
	ev := w.eventByCode("sinir_savasi")
	if ev == nil {
		t.Fatal("sinir_savasi etkinliği yok")
	}
	w.startInvite(ev, now)
	if ev.phase != evRunning || len(ev.flags) != 3 {
		t.Fatalf("savaş davetsiz başlamalı ve 3 bayrak dikilmeli: faz %d, bayrak %d", ev.phase, len(ev.flags))
	}
	return w, ev
}

// cityGatePlayer: şehrin geçidinin yanında, verilen ırk ve seviyede oyuncu.
func cityGatePlayer(t *testing.T, w *World, acc int64, name string, faction int16, level int32) *Player {
	t.Helper()
	var g *gate
	for i := range w.gates {
		if w.gates[i].from.ID == 1 {
			g = &w.gates[i]
		}
	}
	p := pvpPlayer(t, w, acc, name, faction, level, g.cfg.X, g.cfg.Z-2)
	p.clientVer = gateListMinClient
	return p
}

func TestBorderWarEntryThroughGate(t *testing.T) {
	w, ev := borderWorld(t)
	wc := w.data.MapsByKod["war_camp"]
	low := cityGatePlayer(t, w, 1, "Genc", 1, 34)
	a := cityGatePlayer(t, w, 2, "Ali", 1, 40)
	found := false
	for _, e := range w.gateEntries(a) {
		if e.MapId == wc.ID {
			found = e.Event && e.Available
		}
	}
	if !found {
		t.Fatal("savaş sürerken War Camp Area geçit listesinde olmalı")
	}
	gx, gz := a.X, a.Z
	w.handleGateTravel(low, &pb.GateTravelRequest{MapId: wc.ID})
	if w.data.MapAt(low.X, low.Z) == wc {
		t.Fatal("35 altı giremez")
	}
	w.handleGateTravel(a, &pb.GateTravelRequest{MapId: wc.ID})
	cx, cz := wc.Camp(1)
	if !within(a.X, a.Z, cx, cz, 4) || a.event != ev {
		t.Fatalf("ırkının kampında başlamalı ve savaşa katılmalı: (%.0f, %.0f)", a.X, a.Z)
	}
	// Savaş bitince girdiği geçide döner, bayraklar kalkar.
	w.finishEvent(ev, time.Now())
	if !within(a.X, a.Z, gx, gz, 1) || a.event != nil || len(ev.flags) != 0 {
		t.Fatalf("savaş bitince geldiği yere dönmeli: (%.0f, %.0f)", a.X, a.Z)
	}
	for _, e := range w.gateEntries(a) {
		if e.MapId == wc.ID {
			t.Fatal("savaş bitince War Camp Area listeden kalkmalı")
		}
	}
}

func TestBorderWarFlagsAndScore(t *testing.T) {
	w, ev := borderWorld(t)
	wc := w.data.MapsByKod["war_camp"]
	a := cityGatePlayer(t, w, 1, "Ali", 1, 40)
	b := cityGatePlayer(t, w, 2, "Elif", 2, 40)
	w.handleGateTravel(a, &pb.GateTravelRequest{MapId: wc.ID})
	w.handleGateTravel(b, &pb.GateTravelRequest{MapId: wc.ID})
	f := ev.flags[1]
	now := time.Now()

	// Yalnız insan bayrağın yanında: 10 sn sonra bayrak insanların.
	w.teleport(a, f.ent.X+1, f.ent.Z)
	for i := 0; i < 9; i++ {
		w.runBorder(ev, now)
	}
	if f.owner != pb.Faction_FACTION_NONE {
		t.Fatal("10 sn dolmadan ele geçmemeli")
	}
	w.runBorder(ev, now)
	if f.owner != pb.Faction_FACTION_FIRST {
		t.Fatalf("bayrak insanların olmalı: %v", f.owner)
	}
	// Elf gelince çekişme: elf tek başına kalmadıkça bayrak el değiştirmez.
	w.teleport(b, f.ent.X-1, f.ent.Z)
	for i := 0; i < 15; i++ {
		w.runBorder(ev, now)
	}
	if f.owner != pb.Faction_FACTION_FIRST {
		t.Fatal("iki ırk da varken bayrak el değiştirmemeli")
	}
	// Dakika dolunca tutulan bayrak 100 puan.
	w.runBorder(ev, ev.nextMinute)
	if ev.raceScore[1] != 100 || ev.raceScore[2] != 0 {
		t.Fatalf("dakikada bayrak başına 100 puan: %v", ev.raceScore)
	}
	// Bitince kazanan ırk 24 saat %10 fazla XP alır.
	w.finishEvent(ev, now)
	if got := w.xpWithBonus(a, 1000, now); got != 1100 {
		t.Fatalf("kazanan ırk %%10 fazla XP: %d", got)
	}
	if got := w.xpWithBonus(b, 1000, now); got != 1000 {
		t.Fatalf("kaybeden ırka bonus yok: %d", got)
	}
	if got := w.xpWithBonus(a, 1000, now.Add(25*time.Hour)); got != 1000 {
		t.Fatalf("bonus 24 saat sürer: %d", got)
	}
}

func TestBorderWarMinorityDefense(t *testing.T) {
	w, ev := borderWorld(t)
	wc := w.data.MapsByKod["war_camp"]
	a := cityGatePlayer(t, w, 1, "Ali", 1, 40)
	b := cityGatePlayer(t, w, 2, "Elif", 2, 40)
	c := cityGatePlayer(t, w, 3, "Ece", 2, 40)
	armor := a.fighter().Armor
	for _, p := range []*Player{a, b, c} {
		w.handleGateTravel(p, &pb.GateTravelRequest{MapId: wc.ID})
	}
	if ev.minority != pb.Faction_FACTION_FIRST {
		t.Fatalf("sayıca az olan ırk insanlar: %v", ev.minority)
	}
	if got := a.fighter().Armor; got != int32(float64(armor)*1.1+0.5) {
		t.Fatalf("az olan ırk %%10 fazla savunma: %d → %d", armor, got)
	}
	if b.borderDefense() != 1 {
		t.Fatal("çok olan ırka bonus yok")
	}
}

func TestBorderWarRewards(t *testing.T) {
	w, ev := borderWorld(t)
	wc := w.data.MapsByKod["war_camp"]
	a := cityGatePlayer(t, w, 1, "Ali", 1, 40)
	b := cityGatePlayer(t, w, 2, "Elif", 2, 40)
	c := cityGatePlayer(t, w, 3, "Bora", 1, 40)
	for _, p := range []*Player{a, b, c} {
		w.handleGateTravel(p, &pb.GateTravelRequest{MapId: wc.ID})
	}
	// a ve b sahada, c kampında bekler.
	f := ev.flags[1]
	w.teleport(a, f.ent.X+1, f.ent.Z)
	w.teleport(b, f.ent.X-1, f.ent.Z)
	now := time.Now()
	for range ev.cfg.Sinir.OdulDk * 60 {
		w.runBorder(ev, now)
	}
	ev.raceScore[1] = 100
	w.finishEvent(ev, now)
	if a.inv.Count("gumus_kutu") != 1 || a.inv.Count("altin_kutu") != 1 {
		t.Fatal("kazanan ırkın savaşçısı gümüş + altın almalı")
	}
	if b.inv.Count("gumus_kutu") != 1 || b.inv.Count("altin_kutu") != 0 {
		t.Fatal("kaybeden ırkın savaşçısı gümüş almalı")
	}
	if c.inv.Count("gumus_kutu") != 0 || c.inv.Count("altin_kutu") != 0 {
		t.Fatal("kampta bekleyen kutu almamalı")
	}
}
