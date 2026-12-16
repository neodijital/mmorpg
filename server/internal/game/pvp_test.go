package game

import (
	"testing"
	"time"

	"mmo/internal/pb"
)

// pvpWorld: şehrin haritası testte PvP haritası yapılır (gerçek veride henüz PvP haritası yok).
func pvpWorld() *World {
	w := testWorld()
	h := w.data.Maps[0]
	h.PvP = true
	h.Kamplar = [][2]float32{{200, 200}, {800, 800}}
	return w
}

// pvpPlayer: verilen ırkta ve seviyede, canı bol bir oyuncu.
func pvpPlayer(t *testing.T, w *World, acc int64, name string, faction int16, level int32, x, z float32) *Player {
	t.Helper()
	p, _ := joinFaction(t, w, acc, name, faction, x, z)
	p.Level = level
	w.recalc(p)
	p.HP = p.MaxHP
	return p
}

func pvpKill(w *World, a, b *Player, now time.Time) {
	w.pvpDamage(a, b, b.HP, now)
}

func TestPvPOnlyOnPvPMapAgainstOtherRace(t *testing.T) {
	w := testWorld()
	a := pvpPlayer(t, w, 1, "Ali", 1, 40, 100, 100)
	b := pvpPlayer(t, w, 2, "Elif", 2, 40, 101, 100)
	now := time.Now()
	if w.canHurtPlayer(a, b, now) {
		t.Fatal("PvP haritası değilken öbür ırka saldırılmamalı (bölgeler güvenli)")
	}
	w.handleAttack(a, &pb.AttackRequest{TargetId: b.ID})
	if a.target != 0 {
		t.Fatal("güvenli haritada oyuncu hedef alınmamalı")
	}

	w = pvpWorld()
	a = pvpPlayer(t, w, 1, "Ali", 1, 40, 100, 100)
	b = pvpPlayer(t, w, 2, "Elif", 2, 40, 101, 100)
	c := pvpPlayer(t, w, 3, "Can", 1, 40, 102, 100)
	low := pvpPlayer(t, w, 4, "Ece", 2, 34, 103, 100)
	if !w.canHurtPlayer(a, b, now) {
		t.Fatal("PvP haritasında öbür ırka saldırılabilmeli")
	}
	if w.canHurtPlayer(a, c, now) {
		t.Fatal("aynı ırk PvP haritasında da saldıramaz")
	}
	if w.canHurtPlayer(a, low, now) || w.canHurtPlayer(low, a, now) {
		t.Fatal("35. seviyenin altı PvP yapamaz")
	}
	w.handleAttack(a, &pb.AttackRequest{TargetId: b.ID})
	if a.target != b.ID {
		t.Fatal("öbür ırktan oyuncu hedef alınmalı")
	}
	hp := b.HP
	a.nextAttack = time.Time{}
	for i := 0; i < 20 && b.HP == hp; i++ {
		a.nextAttack = time.Time{}
		w.updatePlayerCombat(a, time.Now())
	}
	if b.HP >= hp {
		t.Fatal("otomatik saldırı öbür ırktan oyuncuya vurmalı")
	}
}

func TestPvPKillPointsAndNoLoss(t *testing.T) {
	w := pvpWorld()
	a := pvpPlayer(t, w, 1, "Ali", 1, 40, 100, 100)
	b := pvpPlayer(t, w, 2, "Elif", 2, 40, 101, 100)
	b.exp, b.gold = 5000, 7000
	now := time.Now()
	pvpKill(w, a, b, now)
	if !b.Dead {
		t.Fatal("ölmeli")
	}
	if b.exp != 5000 || b.gold != 7000 {
		t.Fatalf("PvP ölümünde XP/Gold kaybı olmamalı: xp %d gold %d", b.exp, b.gold)
	}
	if pv := w.pvpOf(a, now); pv.WeekPoints != 10 || pv.Total != 10 {
		t.Fatalf("öldüren 10 puan almalı: %+v", pv)
	}
	if pv := w.pvpOf(b, now); pv.WeekPoints != 0 || pv.Total != 0 {
		t.Fatalf("puan 0'ın altına düşmemeli: %+v", pv)
	}

	// Ölen 5 puan kaybeder.
	w.handleRevive(b)
	b.pvpSafeUntil = time.Time{}
	pvpKill(w, b, a, now)
	if pv := w.pvpOf(a, now); pv.WeekPoints != 5 || pv.Total != 5 {
		t.Fatalf("ölen 5 puan kaybetmeli: %+v", pv)
	}
}

func TestPvPLevelGapPoints(t *testing.T) {
	c := loadTestData().Genel.PvP
	cases := []struct {
		killer, victim int32
		want           int64
	}{{40, 40, 10}, {40, 35, 10}, {41, 35, 5}, {35, 40, 10}, {35, 41, 15}}
	for _, tc := range cases {
		if got := pvpKillPoints(c, tc.killer, tc.victim); got != tc.want {
			t.Errorf("%d → %d: %d puan, belge %d", tc.killer, tc.victim, got, tc.want)
		}
	}
}

func TestPvPSameTargetLimit(t *testing.T) {
	w := pvpWorld()
	a := pvpPlayer(t, w, 1, "Ali", 1, 40, 100, 100)
	b := pvpPlayer(t, w, 2, "Elif", 2, 40, 101, 100)
	now := time.Now()
	for i := 0; i < 4; i++ {
		b.Dead, b.HP = false, b.MaxHP
		pvpKill(w, a, b, now)
	}
	if pv := w.pvpOf(a, now); pv.WeekPoints != 30 {
		t.Fatalf("10 dakikada aynı oyuncudan en fazla 3 kez puan: %d", pv.WeekPoints)
	}
	for i := range a.pvpKills[b.char.ID] { // 10 dakika geçmiş say
		a.pvpKills[b.char.ID][i] = a.pvpKills[b.char.ID][i].Add(-10 * time.Minute)
	}
	b.Dead, b.HP = false, b.MaxHP
	pvpKill(w, a, b, now)
	if pv := w.pvpOf(a, now); pv.WeekPoints != 40 {
		t.Fatalf("10 dakika geçince yine puan vermeli: %d", pv.WeekPoints)
	}
}

func TestPvPReviveAtCampWithProtection(t *testing.T) {
	w := pvpWorld()
	a := pvpPlayer(t, w, 1, "Ali", 1, 40, 500, 500)
	b := pvpPlayer(t, w, 2, "Elif", 2, 40, 501, 500)
	pvpKill(w, a, b, time.Now())
	w.handleRevive(b)
	cx, cz := w.data.Maps[0].Camp(2)
	if !within(b.X, b.Z, cx, cz, 4) {
		t.Fatalf("ırkının kampında doğmalı: (%.0f, %.0f), kamp (%.0f, %.0f)", b.X, b.Z, cx, cz)
	}
	a.X, a.Z = b.X+1, b.Z
	now := time.Now()
	if w.canHurtPlayer(a, b, now) {
		t.Fatal("doğunca 10 sn korunmalı")
	}
	if !w.canHurtPlayer(a, b, now.Add(11*time.Second)) {
		t.Fatal("koruma 10 sn sonra bitmeli")
	}
}

func TestPvPMonsterDeathStillCostsXP(t *testing.T) {
	w := pvpWorld()
	b := pvpPlayer(t, w, 2, "Elif", 2, 40, 101, 100)
	b.exp = 1_000_000
	w.damagePlayer(b, b.HP, time.Now())
	if b.exp == 1_000_000 {
		t.Fatal("canavara ölünce XP kaybı sürmeli")
	}
}

func TestPvPWeek(t *testing.T) {
	cases := map[string]string{
		"2026-12-14T00:30:00+03:00": "2026-12-14", // pazartesi
		"2026-12-20T23:59:00+03:00": "2026-12-14", // pazar
		"2026-12-21T00:00:00+03:00": "2026-12-21",
		"2026-12-20T21:30:00Z":      "2026-12-21", // UTC pazar akşamı = İstanbul pazartesi
	}
	for in, want := range cases {
		tm, _ := time.Parse(time.RFC3339, in)
		if got := PvPWeek(tm); got != want {
			t.Errorf("%s: %s, beklenen %s", in, got, want)
		}
	}
	w := pvpWorld()
	a := pvpPlayer(t, w, 1, "Ali", 1, 40, 100, 100)
	a.progress.PvP = &PvPProgress{Week: "2026-12-07", WeekPoints: 50, Total: 80}
	if pv := w.pvpOf(a, time.Now()); pv.WeekPoints != 0 || pv.Total != 80 {
		t.Fatalf("yeni haftada haftalık puan sıfırlanmalı, toplam kalmalı: %+v", pv)
	}
}

func TestPvPRanking(t *testing.T) {
	w := pvpWorld()
	a := pvpPlayer(t, w, 1, "Ali", 1, 40, 100, 100)
	b := pvpPlayer(t, w, 2, "Elif", 2, 40, 101, 100)
	c := pvpPlayer(t, w, 3, "Can", 1, 40, 102, 100)
	now := time.Now()
	pvpKill(w, a, b, now)
	b.Dead, b.HP = false, b.MaxHP
	pvpKill(w, a, b, now)
	b.Dead, b.HP = false, b.MaxHP
	pvpKill(w, c, b, now)
	viewer, tc := joinFaction(t, w, 9, "Bakan", 1, 300, 300)
	w.handlePvpRanking(viewer, 7)
	var resp *pb.PvpRankingResponse
	deadline := time.After(2 * time.Second)
	for resp == nil {
		select {
		case env := <-tc.in:
			resp = env.GetPvpRankingResp()
		case <-deadline:
			t.Fatal("sıralama yanıtı gelmedi")
		}
	}
	if len(resp.Top) != 2 || resp.Top[0].Name != "Ali" || resp.Top[0].Points != 20 || resp.Top[1].Name != "Can" {
		t.Fatalf("sıralama yanlış: %+v", resp.Top)
	}
	if resp.MyRank != 0 || resp.Week != PvPWeek(now) {
		t.Fatalf("puanı olmayan sıralamada değil: %+v", resp)
	}
}

func TestPvPGateLevel(t *testing.T) {
	w := pvpWorld()
	low := pvpPlayer(t, w, 1, "Ali", 1, 34, 100, 100)
	ok := pvpPlayer(t, w, 2, "Can", 1, 35, 100, 100)
	h := w.data.Maps[0]
	if !w.pvpGateBlocked(low, h) || w.pvpGateBlocked(ok, h) {
		t.Fatal("PvP haritasına giriş en az 35. seviye")
	}
	if w.pvpGateBlocked(low, w.data.Maps[1]) {
		t.Fatal("PvP olmayan haritada seviye engeli yok")
	}
}

// Alan skill'i öbür ırktan oyuncuya vurur, aynı ırka vurmaz.
func TestPvPAreaSkill(t *testing.T) {
	w := pvpWorld()
	w.data.Genel.Dovus.IsabetEnAz, w.data.Genel.Dovus.IsabetEnFazla = 1, 1
	var area string
	var class pb.CharacterClass
	for _, s := range w.data.SkillOrder {
		if s.Alan == "kendi_cevresi" && s.Tur == "hasar" && s.Carpan > 0 {
			area, class = s.Kod, s.Class
			break
		}
	}
	if area == "" {
		t.Fatal("kendi çevresine vuran skill yok")
	}
	mage := pvpPlayer(t, w, 1, "Ali", 1, 60, 100, 100)
	mage.Class = class
	w.recalc(mage)
	mage.MP = 100_000
	enemy := pvpPlayer(t, w, 2, "Elif", 2, 60, 102, 100)
	friend := pvpPlayer(t, w, 3, "Can", 1, 60, 101, 101)
	eh, fh := enemy.HP, friend.HP
	cast(w, mage, area, 0)
	if enemy.HP >= eh {
		t.Fatalf("%s öbür ırka vurmalı", area)
	}
	if friend.HP != fh {
		t.Fatal("aynı ırka vurmamalı")
	}
}
