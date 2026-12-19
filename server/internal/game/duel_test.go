package game

import (
	"testing"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// duelTestWorld: sezonu elle süren dünya (kayıt açık), n oyuncu kayıtlı.
func duelTestWorld(t *testing.T, n int) (*World, []*Player) {
	w := testWorld()
	w.duel.ready, w.duel.test = true, true
	w.duel.testAt = time.Now().Add(time.Hour) // kayıt kendiliğinden kapanmasın; kura elle
	w.duel.s = &duelSeason{Week: PvPWeek(time.Now()), Phase: duelReg}
	var ps []*Player
	for i := 0; i < n; i++ {
		p, _ := join(t, w, int64(100+i), "Duellocu"+string(rune('A'+i)), 100+float32(i)*3, 100)
		p.Level = 40
		p.clientVer = duelMinClient
		w.handleDuelRegister(p)
		ps = append(ps, p)
	}
	if got := len(w.duel.s.Entrants); got != n {
		t.Fatalf("kayıtlı %d, beklenen %d", got, n)
	}
	return w, ps
}

func countItem2(p *Player, kod string) int {
	n := 0
	for _, s := range p.inv.Slots {
		if s.ID == kod {
			n += s.Count
		}
	}
	return n
}

// liveFor: oyuncunun açık maçı.
func liveFor(w *World, p *Player) *duelLive {
	for _, l := range w.duel.live {
		if l.sideOf(p) != nil {
			return l
		}
	}
	return nil
}

func TestDuelRoundTimes(t *testing.T) {
	w := testWorld()
	week := "2026-12-14" // pazartesi
	for _, c := range []struct {
		rounds int
		want   []string // her turun birinci saati
	}{
		{2, []string{"Cumartesi 22:00", "Pazar 21:00"}},
		{3, []string{"Salı 19:00", "Cumartesi 22:00", "Pazar 21:00"}},
		{7, []string{"Salı 19:00", "Salı 20:00", "Çarşamba 19:00", "Perşembe 19:00", "Cuma 19:00", "Cumartesi 22:00", "Pazar 21:00"}},
	} {
		ts := w.duelRoundTimes(week, c.rounds)
		if len(ts) != c.rounds {
			t.Fatalf("%d tur: %d saat", c.rounds, len(ts))
		}
		for i, tt := range ts {
			if got := duelDayTime(time.UnixMilli(tt[0])); got != c.want[i] {
				t.Errorf("%d tur, %d. tur: %s, beklenen %s", c.rounds, i+1, got, c.want[i])
			}
			if tt[1] <= tt[0] {
				t.Errorf("%d. turun ikinci saati birinciden önce", i+1)
			}
		}
	}
	if w.duelCapacity() != 1<<14 {
		t.Errorf("kontenjan %d, beklenen 16384 (12 akşam turu + 2)", w.duelCapacity())
	}
}

func TestDuelRegisterRules(t *testing.T) {
	w, ps := duelTestWorld(t, 1)
	w.handleDuelRegister(ps[0])
	if len(w.duel.s.Entrants) != 1 {
		t.Fatal("aynı oyuncu iki kez kayıt oldu")
	}
	low, _ := join(t, w, 300, "Dusuk", 120, 100)
	low.Level, low.clientVer = 20, duelMinClient
	if w.duelRegisterCheck(low) == "" {
		t.Fatal("35. seviyenin altı kayıt olabildi")
	}
	old, _ := join(t, w, 301, "Eski", 125, 100)
	old.Level = 50
	if w.duelRegisterCheck(old) == "" {
		t.Fatal("eski istemci kayıt olabildi")
	}
}

func TestDuelDrawByes(t *testing.T) {
	w, _ := duelTestWorld(t, 6)
	w.drawDuel(time.Now())
	s := w.duel.s
	if s.Phase != duelRun || len(s.Rounds) != 3 || len(s.Rounds[0]) != 4 {
		t.Fatalf("aşama %s, %d tur", s.Phase, len(s.Rounds))
	}
	real, byes := 0, 0
	for _, m := range s.Rounds[0] {
		switch {
		case m.A != 0 && m.B != 0:
			real++
		case m.Done && m.Winner != 0:
			byes++
		}
	}
	if real != 2 || byes != 2 {
		t.Fatalf("ilk tur: %d maç, %d tur atlayan; beklenen 2 ve 2", real, byes)
	}
	// Maçlar turun iki saatine dönüşümlü dağılır.
	for i, m := range s.Rounds[0] {
		if m.Slot != i%2 {
			t.Errorf("%d. maçın saati %d", i, m.Slot)
		}
	}
}

// TestDuelSeason: 6 kişilik bir sezon baştan sona: dövüşle kazanma, gelmeme, ikisinin de gelmemesi, süre dolması,
// 3.lük maçı, ödüller; maçta herkesin aynı değerleri ve maçtan sonra eski hâline dönme.
func TestDuelSeason(t *testing.T) {
	w, ps := duelTestWorld(t, 6)
	c := w.data.Duel
	now := time.Now()
	w.drawDuel(now)
	s := w.duel.s
	at := func(t time.Time) [2]int64 { return [2]int64{t.UnixMilli(), t.UnixMilli()} }
	s.Times = [][2]int64{at(now), at(now.Add(24 * time.Hour)), at(now.Add(48 * time.Hour))}
	byChar := map[int64]*Player{}
	for _, p := range ps {
		byChar[p.char.ID] = p
	}
	// Bir oyuncuya Can SC: maçta sayılmamalı, maçtan sonra geri gelmeli.
	first := s.Rounds[0]
	var fight *duelMatch
	for _, m := range first {
		if m.A != 0 && m.B != 0 {
			fight = m
			break
		}
	}
	a, b := byChar[fight.A], byChar[fight.B]
	a.inv.Add(w.data, "can_sc", 1)
	readScroll(t, w, a, "can_sc")
	hpBuff, xBefore := a.MaxHP, a.X

	// 1. tur: iki maç açılır.
	w.updateDuel(now)
	if len(w.duel.live) != 2 {
		t.Fatalf("1. turda %d maç açıldı, beklenen 2", len(w.duel.live))
	}
	// Dövüşülen maç: ikisi de gelir.
	w.duelAccept(a)
	w.duelAccept(b)
	l := liveFor(w, a)
	if l.phase != "geri_sayim" || a.inst == 0 || a.inst != b.inst {
		t.Fatalf("ikisi de gelince geri sayım ve aynı oda bekleniyordu: %s %d %d", l.phase, a.inst, b.inst)
	}
	want := w.duelDerived()
	if a.MaxHP != want.MaxHP || a.dv.Attack != want.Attack || b.dv != a.dv || a.fighter().Level != c.Degerler.Seviye || a.fx.has(gamedata.FxScCan, now) {
		t.Fatalf("maçta turnuva değerleri yok: can %d saldırı %d", a.MaxHP, a.dv.Attack)
	}
	if w.freePoints(a) != 0 || a.duelPots != [2]int32{c.Iksir.CanAdet, c.Iksir.ManaAdet} {
		t.Fatalf("maçta serbest puan %d, iksir %v", w.freePoints(a), a.duelPots)
	}
	alloc := a.alloc
	w.handleAddStat(a, &pb.AddStatRequest{Stat: pb.StatType_STAT_STR, Amount: 1})
	if a.alloc != alloc {
		t.Fatal("maçta puan dağıtıldı")
	}
	if w.canHurtPlayer(a, b, now) {
		t.Fatal("geri sayımda vurulabildi")
	}
	// Sınıf skill'i kullanılamaz, ortak skill dövüşte kullanılır.
	w.handleUseSkill(a, &pb.UseSkillRequest{SkillId: "guclu_darbe", TargetId: b.ID})
	if _, used := a.cooldowns["guclu_darbe"]; used {
		t.Fatal("maçta sınıf skill'i kullanıldı")
	}
	later := now.Add(time.Duration(c.HazirlikSn+1) * time.Second)
	w.updateDuel(later)
	if l.phase != "dovus" || !w.canHurtPlayer(a, b, later) {
		t.Fatalf("dövüş başlamadı: %s", l.phase)
	}
	// Maç iksiri: can eksikken içilir, sayı düşer; çantadaki iksire dokunulmaz.
	a.HP = a.MaxHP / 2
	w.handleDuelPotion(a, &pb.DuelPotionRequest{})
	if a.duelPots[0] != c.Iksir.CanAdet-1 || a.HP <= a.MaxHP/2 {
		t.Fatalf("maç iksiri içilmedi: kalan %d can %d", a.duelPots[0], a.HP)
	}
	a.X, a.Z = b.X-1, b.Z // yan yana
	w.handleUseSkill(a, &pb.UseSkillRequest{SkillId: "duello_vurus", TargetId: b.ID})
	if _, used := a.cooldowns["duello_vurus"]; !used {
		t.Fatal("ortak skill kullanılamadı")
	}
	// İyileştirme rakibe değil kendine.
	b.HP = b.MaxHP / 2
	hpB := b.HP
	w.handleUseSkill(b, &pb.UseSkillRequest{SkillId: "duello_iyilestirme", TargetId: a.ID})
	if b.HP <= hpB {
		t.Fatal("iyileştirme kendine işlemedi")
	}
	// B ölür: A kazanır, B'nin PvP puanı düşmez, ölüm cezası yok.
	w.pvpDamage(a, b, 1_000_000, later)
	if l.phase != "sonuc" || fight.Winner != a.char.ID || !fight.Played {
		t.Fatalf("A kazanmadı: %s %d", l.phase, fight.Winner)
	}
	if countItem2(a, "duello_can_sc") != 1 || countItem2(a, "duello_defans_sc") != 1 {
		t.Fatal("galibiyet ödülü gelmedi")
	}
	// Öbür maçta yalnız biri gelir.
	var walk *duelLive
	for _, x := range w.duel.live {
		if x != l {
			walk = x
		}
	}
	comer := byChar[walk.m.A]
	w.duelAccept(comer)
	w.updateDuel(later.Add(time.Duration(c.GirisSn) * time.Second))
	if !walk.m.Done || walk.m.Winner != comer.char.ID || walk.m.Played {
		t.Fatalf("gelmeyen elenmedi: kazanan %d", walk.m.Winner)
	}
	if countItem2(comer, "duello_can_sc") != 0 {
		t.Fatal("tur atlayan galibiyet ödülü aldı")
	}
	// Sonuç süresi bitince herkes eski hâline döner.
	t2 := later.Add(time.Duration(c.GirisSn+c.SonucSn+1) * time.Second)
	w.updateDuel(t2)
	if a.duel != nil || a.inst != 0 || a.Dead || b.Dead || a.X != xBefore || a.MaxHP != hpBuff || !a.fx.has(gamedata.FxScCan, time.Now()) {
		t.Fatalf("maçtan sonra eski hâline dönmedi: inst %d dead %v x %.1f/%.1f can %d/%d", a.inst, a.Dead, a.X, xBefore, a.MaxHP, hpBuff)
	}

	// Yarı final: iki maç. Birinde kimse gelmez, öbüründe süre dolar.
	semis := s.Rounds[1]
	if semis[0].A == 0 || semis[0].B == 0 || semis[1].A == 0 || semis[1].B == 0 {
		t.Fatalf("yarı final dolmadı: %+v %+v", semis[0], semis[1])
	}
	s.Times[1] = at(t2)
	w.updateDuel(t2)
	sem := map[*duelMatch]*duelLive{}
	for _, x := range w.duel.live {
		sem[x.m] = x
	}
	if len(sem) != 2 {
		t.Fatalf("yarı finalde %d maç açıldı", len(sem))
	}
	played := semis[1]
	pa, pb2 := byChar[played.A], byChar[played.B]
	w.duelAccept(pa)
	w.duelAccept(pb2)
	t3 := t2.Add(time.Duration(c.HazirlikSn+1) * time.Second)
	w.updateDuel(t3)
	pb2.HP = pb2.MaxHP - 100 // A'nın canı tam: süre dolunca A kazanır
	t4 := t3.Add(time.Duration(c.MacSn+1) * time.Second)
	w.updateDuel(t4)
	if played.Winner != pa.char.ID || !played.Played {
		t.Fatalf("süre dolunca canı çok kalan kazanmadı: %d", played.Winner)
	}
	t5 := t4.Add(time.Duration(c.GirisSn+c.SonucSn+1) * time.Second)
	w.updateDuel(t5)
	if !semis[0].Done || semis[0].Winner != 0 {
		t.Fatalf("ikisi de gelmeyen yarı final: kazanan %d", semis[0].Winner)
	}
	// Final: bir tarafı boş → yarı finali kazanan tur atlar. 3.lük: ikisi de gelmeyenlerden biri vs pb2.
	fin := s.Rounds[2][0]
	if !fin.Done || fin.Winner != pa.char.ID {
		t.Fatalf("final: kazanan %d, beklenen %d", fin.Winner, pa.char.ID)
	}
	if s.Third == nil || (s.Third.A != pb2.char.ID && s.Third.B != pb2.char.ID) {
		t.Fatalf("3.lük maçı kurulmadı: %+v", s.Third)
	}
	s.Times[2] = at(t5)
	w.updateDuel(t5)
	third := liveFor(w, pb2)
	if third == nil || !third.third {
		t.Fatal("3.lük maçı açılmadı")
	}
	w.duelAccept(pb2)
	w.updateDuel(t5.Add(time.Duration(c.GirisSn+1) * time.Second))
	if !s.Third.Done || s.Third.Winner != pb2.char.ID {
		t.Fatalf("3.lük: gelen 3. olmadı: %d", s.Third.Winner)
	}
	w.updateDuel(t5.Add(time.Duration(c.GirisSn+c.SonucSn+2) * time.Second))
	if s.Phase != duelDone || s.Podium[0] != pa.char.ID || s.Podium[2] != pb2.char.ID {
		t.Fatalf("sezon bitmedi ya da sıralama yanlış: %s %v", s.Phase, s.Podium)
	}
	if countItem2(pa, "koruma_tilsimi") != 5 || countItem2(pb2, "koruma_tilsimi") != 1 {
		t.Fatalf("Koruma Tılsımı: 1. %d (5), 3. %d (1)", countItem2(pa, "koruma_tilsimi"), countItem2(pb2, "koruma_tilsimi"))
	}
	if len(w.duel.live) != 0 {
		t.Fatalf("%d oda açık kaldı", len(w.duel.live))
	}
}

// TestDuelThirdBothAbsent: 3.lük maçına ikisi de gelmezse 3.lük ikisinden birine verilir.
func TestDuelThirdBothAbsent(t *testing.T) {
	w, _ := duelTestWorld(t, 4)
	now := time.Now()
	w.drawDuel(now)
	s := w.duel.s
	// Yarı finaller (ilk tur) dövüşle bitmiş say.
	for _, m := range s.Rounds[0] {
		w.finishDuelMatch(0, false, m, m.A, true, "test", now)
	}
	if s.Third == nil {
		t.Fatal("3.lük maçı kurulmadı")
	}
	l3 := &duelLive{m: s.Third, round: 1, third: true, phase: "bekleme", side: [2]*duelSide{{charID: s.Third.A}, {charID: s.Third.B}}}
	w.runDuelLive(l3, now)
	l3.phaseEnd = now
	w.runDuelLive(l3, now.Add(time.Second))
	if !s.Third.Done || (s.Third.Winner != s.Third.A && s.Third.Winner != s.Third.B) {
		t.Fatalf("3.lük kimseye verilmedi: %+v", s.Third)
	}
}

// TestEventListOrder: Etkinlikler penceresi: önce katıldıkların (Düello kaydı), sonra yaklaşanlar en yakından.
func TestEventListOrder(t *testing.T) {
	w, ps := duelTestWorld(t, 1)
	w.setupEvents(time.Now())
	p := ps[0]
	tc := newTestClient(t)
	p.conn = tc.conn
	w.handleEventList(p)
	var list *pb.EventList
	for list == nil {
		list = tc.next(t).GetEventList()
	}
	if len(list.Entries) < 3 {
		t.Fatalf("%d etkinlik listelendi", len(list.Entries))
	}
	if list.Entries[0].Id != duelEventID || !list.Entries[0].Joined {
		t.Fatalf("kayıtlı olunan Düello Sezonu başta değil: %s", list.Entries[0].Id)
	}
	for i := 2; i < len(list.Entries); i++ {
		a, b := list.Entries[i-1], list.Entries[i]
		if !a.Joined && !b.Joined && b.StartMs != 0 && a.StartMs > b.StartMs {
			t.Errorf("yaklaşanlar sırasız: %s (%d) > %s (%d)", a.Name, a.StartMs, b.Name, b.StartMs)
		}
	}
}
