package game

import (
	"math"
	"testing"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// Buff katmanı (Yavuz isteği 17.12.2026; genel.yaml → buff): SC'ler ve Şifacı'nın Can/Defans buff'ları.

// readScroll: çantaya SC koyup kullanır.
func readScroll(t *testing.T, w *World, p *Player, kod string) {
	t.Helper()
	if p.inv.Add(w.data, kod, 1) != 1 {
		t.Fatalf("%s çantaya konamadı", kod)
	}
	for i, s := range p.inv.Slots {
		if s.ID == kod {
			w.handleUseItem(p, &pb.UseItemRequest{Slot: int32(i)})
			return
		}
	}
}

func countItem(p *Player, kod string) int {
	n := 0
	for _, s := range p.inv.Slots {
		if s.ID == kod {
			n += s.Count
		}
	}
	return n
}

func TestBuffConfig(t *testing.T) {
	b := testWorld().data.Genel.Buff
	if b.Sure != 600 || b.AtakOrani != 0.10 || b.Can != 1800 || b.Defans != 150 {
		t.Fatalf("genel.yaml buff: 600 sn, %%10, 1800 can, 150 defans olmalı: %+v", b)
	}
	d := testWorld().data
	for kod, fx := range map[string]string{"atak_sc": gamedata.FxScAtak, "defans_sc": gamedata.FxScDefans, "can_sc": gamedata.FxScCan} {
		it := d.Items[kod]
		if it == nil || !it.IsBuffScroll() || it.Buff != fx || it.Yigin < 100 || it.Dukkanda {
			t.Fatalf("%s: tur sc, buff %s, yığılır, dükkânda yok olmalı: %+v", kod, fx, it)
		}
	}
}

func TestScrollsStackAllThreeAndExpire(t *testing.T) {
	w := detPvPWorld()
	p := fighterOf(t, w, 1, "Ali", 1, pb.CharacterClass_CLASS_WARRIOR, 100, 100)
	hp0, arm0, max0 := p.HP, p.dv.Armor, p.MaxHP
	readScroll(t, w, p, "atak_sc")
	readScroll(t, w, p, "defans_sc")
	readScroll(t, w, p, "can_sc")
	now := time.Now()
	for _, fx := range []string{gamedata.FxScAtak, gamedata.FxScDefans, gamedata.FxScCan} {
		if !p.fx.has(fx, now) {
			t.Fatalf("%s üstünde olmalı: %v", fx, p.Effects)
		}
	}
	if p.MaxHP != max0+1800 || p.HP != hp0+1800 || p.dv.Armor != arm0+150 {
		t.Fatalf("Can SC +1800 azami ve can, Defans SC +150 defans: azami %d→%d, can %d→%d, defans %d→%d",
			max0, p.MaxHP, hp0, p.HP, arm0, p.dv.Armor)
	}
	if countItem(p, "atak_sc")+countItem(p, "defans_sc")+countItem(p, "can_sc") != 0 {
		t.Fatal("kullanılan SC çantadan düşmeli")
	}
	if len(p.EffectEnds) == 0 || p.EffectEnds[0].Sub(now) < 599*time.Second || p.EffectEnds[0].Sub(now) > 600*time.Second {
		t.Fatalf("süre 10 dk olmalı (istemciye kalan süre gider): %v", p.EffectEnds)
	}
	// Aynı SC'yi tekrar okumak üst üste bindirmez, süreyi yeniler.
	readScroll(t, w, p, "can_sc")
	if p.MaxHP != max0+1800 {
		t.Fatalf("aynı SC iki kez binmemeli: azami can %d", p.MaxHP)
	}
	// Süre dolunca düşer, azami can geri iner.
	w.updatePlayerEffects(p, now.Add(601*time.Second))
	if p.fx.has(gamedata.FxScCan, now.Add(601*time.Second)) || p.MaxHP != max0 || p.HP > p.MaxHP || p.dv.Armor != arm0 {
		t.Fatalf("10 dk sonra buff'lar düşmeli: azami %d, defans %d", p.MaxHP, p.dv.Armor)
	}
}

func TestAttackScrollOnlyPhysical(t *testing.T) {
	w := detPvPWorld()
	war := fighterOf(t, w, 1, "Savas", 1, pb.CharacterClass_CLASS_WARRIOR, 100, 100)
	mage := fighterOf(t, w, 2, "Buyucu", 1, pb.CharacterClass_CLASS_MAGE, 100, 102)
	m := testMonster(w, "kara_ayi", 98.5, 100)
	m.HP, m.MaxHP = 1_000_000, 1_000_000

	phys := func() int32 {
		v, _ := rollHit(w.data, w.rng, war.fighter(), m.fighter(), 1.8, 0, "")
		return v
	}
	spell := func() int32 {
		v, _ := rollHit(w.data, w.rng, mage.fighter(), m.fighter(), 1.8, 0, gamedata.ElemFire)
		return v
	}
	p0, s0 := phys(), spell()
	readScroll(t, w, war, "atak_sc")
	readScroll(t, w, mage, "atak_sc")
	want := float64(war.dv.Attack)*1.8*1.1 - float64(m.fighter().Armor)*w.data.Genel.Dovus.ZirhEtkisi
	if got := phys(); got <= p0 || math.Abs(float64(got)-want) > 1 {
		t.Fatalf("Atak SC fiziksel vuruşu %%10 artırmalı: %d → %d (beklenen %.0f)", p0, got, want)
	}
	if got := spell(); got != s0 {
		t.Fatalf("Atak SC büyü hasarını artırmamalı: %d → %d", s0, got)
	}
}

func TestBuffsDropOnDeath(t *testing.T) {
	w := detPvPWorld()
	p := fighterOf(t, w, 1, "Ali", 1, pb.CharacterClass_CLASS_WARRIOR, 100, 100)
	max0 := p.MaxHP
	readScroll(t, w, p, "atak_sc")
	readScroll(t, w, p, "can_sc")
	readScroll(t, w, p, "defans_sc")
	w.killPlayer(p)
	if len(p.fx.list) != 0 || p.MaxHP != max0 {
		t.Fatalf("ölünce bütün buff'lar düşmeli, azami can %d olmalı: %d %v", max0, p.MaxHP, p.fx.list)
	}
	// Ölüyken SC okunmaz, harcanmaz.
	readScroll(t, w, p, "can_sc")
	if countItem(p, "can_sc") != 1 || p.fx.has(gamedata.FxScCan, time.Now()) {
		t.Fatal("ölüyken SC kullanılmamalı")
	}
}

// Aynı tip üst üste binmez: en yüksek kalır, eşitse yenisi süreyi yeniler.
func TestSameTypeBuffsDoNotStack(t *testing.T) {
	var fx effects
	now := time.Now()
	add := func(kind string, v float64, d time.Duration) bool {
		return fx.addBuff(effect{kind: kind, value: v, until: now.Add(d)}, now)
	}
	if !add(gamedata.FxScCan, 1800, time.Minute) || !add(gamedata.FxScAtak, 0.1, time.Minute) {
		t.Fatal("ilk buff'lar eklenmeli")
	}
	if !add(gamedata.FxSifaciCan, 1800, 10*time.Minute) {
		t.Fatal("eşit değerde Şifacı buff'ı SC'nin yerine geçmeli (süre yenilenir)")
	}
	if fx.has(gamedata.FxScCan, now) || fx.buffSum(gamedata.BuffCan, now) != 1800 {
		t.Fatalf("can tipinde tek buff kalmalı: %+v", fx.list)
	}
	if add(gamedata.FxScCan, 1000, time.Minute) {
		t.Fatal("daha zayıf aynı tip buff eklenmemeli")
	}
	if !add(gamedata.FxScCan, 2000, time.Minute) || fx.has(gamedata.FxSifaciCan, now) {
		t.Fatal("daha güçlüsü eskisinin yerine geçmeli")
	}
	if fx.buffSum(gamedata.BuffAtak, now) != 0.1 {
		t.Fatal("Atak SC'ye dokunulmamalı")
	}
}

func TestScrollRefusedWhenStrongerSameType(t *testing.T) {
	w := detPvPWorld()
	p := fighterOf(t, w, 1, "Ali", 1, pb.CharacterClass_CLASS_WARRIOR, 100, 100)
	p.fx.addBuff(effect{kind: gamedata.FxSifaciCan, value: 5000, until: time.Now().Add(time.Minute)}, time.Now())
	readScroll(t, w, p, "can_sc")
	if countItem(p, "can_sc") != 1 {
		t.Fatal("daha güçlü aynı tip buff varken SC harcanmamalı")
	}
}

func TestGMGivesScrolls(t *testing.T) {
	w := testWorld()
	p := skillUser(t, w, 1, "Yavuz", pb.CharacterClass_CLASS_WARRIOR, 100, 100)
	p.gm = true
	w.handleGMCommand(p, "/ver sc 50")
	for _, k := range []string{"atak_sc", "defans_sc", "can_sc"} {
		if countItem(p, k) != 50 {
			t.Fatalf("/ver sc 50: %s 50 tane olmalı, %d", k, countItem(p, k))
		}
	}
}
