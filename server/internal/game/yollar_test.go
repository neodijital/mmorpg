package game

import (
	"math"
	"strings"
	"testing"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// Oyun tarzlı test botları (sınıf oyun tarzları 5. aşama): /bot yollar, Atak Sağlıkçı ve Okçu Çevik.

func TestBuildBotsGear(t *testing.T) {
	w, gm := botWorld(t)
	w.data.Genel.GM.TestBotlari.EsyaSeviyesi = 60
	gm.Faction = pb.Faction_FACTION_FIRST
	w.handleBotCommand(gm, []string{"yollar"})
	if len(w.testBots) != 2*len(botBuilds) {
		t.Fatalf("%d bot, beklenen %d (her taraftan altı tarz)", len(w.testBots), 2*len(botBuilds))
	}
	for _, name := range []string{"Dost Okçu Çevik", "Düşman Atak Sağlıkçı", "Dost Hançer Çevik", "Düşman Şifa Sağlıkçı"} {
		if w.byName[strings.ToLower(name)] == nil {
			t.Fatalf("%q adlı bot yok", name)
		}
	}
	for _, b := range w.testBots {
		wp := w.activeWeapon(b)
		if wp == nil {
			t.Fatalf("%s: şartını tutan silahı olmalı (%v)", b.Name, b.inv.Equip[pb.EquipSlot_EQUIP_WEAPON])
		}
		switch b.bot.yol {
		case botOkcu:
			if !wp.IsBow() || w.meleeRange(b) != 12 {
				t.Fatalf("%s: yay takmalı ve 12 m'den vurmalı (%s)", b.Name, wp.Kod)
			}
		case botAtak:
			if wp.Req.Stat != "guc" || w.meleeRange(b) != 2.5 || ownStats(w.data, b).Guc < wp.Req.Value {
				t.Fatalf("%s: Güç topuzu takmalı ve yakın dövüşmeli (%s)", b.Name, wp.Kod)
			}
		default:
			if wp.IsBow() || (b.Class == pb.CharacterClass_CLASS_PRIEST && wp.Req.Stat != "zeka") {
				t.Fatalf("%s: sınıfın olağan silahı olmalı (%s)", b.Name, wp.Kod)
			}
		}
	}
}

// buildDuel: a tarzındaki bot, karşılık vermeyen b tarzındaki bota vurur; dist metre arayla başlar.
func buildDuel(t *testing.T, a, b botBuild, dist float32) (w *World, att, tg *Player) {
	w = pvpWorld()
	cfg := &w.data.Genel.GM.TestBotlari
	cfg.Acik, cfg.Buff, cfg.EsyaSeviyesi, cfg.Arti, cfg.Iksir, cfg.DirilmeSn = true, false, 60, 7, 0, 1e6
	gm := pvpPlayer(t, w, 1, "Yavuz", 1, 60, 950, 950)
	gm.gm = true
	gm.pvpSafeUntil = time.Now().Add(time.Hour)
	att = w.spawnBuildBot(gm, false, 0, a, pb.Faction(2), 60, 500, 500, 0, 1)
	tg = w.spawnBuildBot(gm, true, 0, b, pb.Faction(1), 60, 500, 500+dist, 0, 1)
	w.testBots = w.testBots[:1] // hedef pasif
	tg.HP, tg.MaxHP = 1_000_000, 1_000_000
	return
}

func TestArcherBotKitesAndShoots(t *testing.T) {
	if testing.Short() {
		t.Skip("gerçek zamanlı")
	}
	w, a, tg := buildDuel(t, botBuild{pb.CharacterClass_CLASS_ROGUE, botOkcu}, botBuild{class: pb.CharacterClass_CLASS_WARRIOR}, 10)
	used := map[string]bool{}
	deadline := time.Now().Add(20 * time.Second)
	for time.Now().Before(deadline) {
		time.Sleep(100 * time.Millisecond)
		w.doTick()
		for k := range a.cooldowns {
			used[k] = true
		}
		if used["nisanci_atisi"] && used["uclu_ok"] && used["besli_ok"] {
			break
		}
	}
	if tg.HP == tg.MaxHP {
		t.Fatal("Okçu botu 10 m'den vurmalı")
	}
	if !within(a.X, a.Z, tg.X, tg.Z, 12.6) || within(a.X, a.Z, tg.X, tg.Z, 3) {
		t.Fatalf("Okçu botu uzaktan dövüşmeli, aradaki mesafe %.1f m", float32Dist(a, tg))
	}
	for _, kod := range []string{"nisanci_atisi", "uclu_ok", "besli_ok"} {
		if !used[kod] {
			t.Errorf("Okçu botu %s kullanmalı (kullandıkları: %v)", kod, used)
		}
	}
	for _, kod := range []string{"golge_vurusu", "zehirli_hancer", "kacis_atisi"} {
		if used[kod] {
			t.Errorf("Okçu botu 10 m'deki hedefe %s kullanmamalı", kod)
		}
	}

	// Düşman yaklaşınca Kaçış Atışı ile uzaklaşır.
	clear(a.cooldowns)
	a.gcdUntil = time.Time{}
	w.teleport(tg, a.X, a.Z+2)
	deadline = time.Now().Add(5 * time.Second)
	for time.Now().Before(deadline) && a.cooldowns["kacis_atisi"].IsZero() {
		time.Sleep(100 * time.Millisecond)
		w.doTick()
	}
	if a.cooldowns["kacis_atisi"].IsZero() {
		t.Fatal("yaklaşan düşmana Kaçış Atışı kullanmalı")
	}
	if within(a.X, a.Z, tg.X, tg.Z, 5) {
		t.Fatalf("Kaçış Atışı'ndan sonra uzaklaşmalı, mesafe %.1f m", float32Dist(a, tg))
	}
}

func TestStrPriestBotMelees(t *testing.T) {
	if testing.Short() {
		t.Skip("gerçek zamanlı")
	}
	w, a, tg := buildDuel(t, botBuild{pb.CharacterClass_CLASS_PRIEST, botAtak}, botBuild{class: pb.CharacterClass_CLASS_WARRIOR}, 8)
	deadline := time.Now().Add(15 * time.Second)
	for time.Now().Before(deadline) && (a.cooldowns["kutsal_darbe"].IsZero() || a.cooldowns["arindiran_vurus"].IsZero()) {
		time.Sleep(100 * time.Millisecond)
		w.doTick()
	}
	if a.cooldowns["kutsal_darbe"].IsZero() || a.cooldowns["arindiran_vurus"].IsZero() {
		t.Fatalf("Atak Sağlıkçı botu Kutsal Darbe ve Arındıran Vuruş kullanmalı (%v)", a.cooldowns)
	}
	if tg.HP == tg.MaxHP || !within(a.X, a.Z, tg.X, tg.Z, 3.5) {
		t.Fatalf("Atak Sağlıkçı yakına girip vurmalı (mesafe %.1f m)", float32Dist(a, tg))
	}
}

func float32Dist(a, b *Player) float32 {
	return float32(math.Sqrt(float64(dist2(a.X, a.Z, b.X, b.Z))))
}

// Büyü Bozma ile etkisiz kalan SC, sahibi o sırada ölürse geri gelmez (ölünce bütün buff'lar düşer). SC'nin
// donup kaldığı yerden sürmesi ve etkisizken yeni SC okunamaması TestSpellbreakPausesBuffs'ta.
func TestSpellbreakPausedScrollDropsOnDeath(t *testing.T) {
	w := detPvPWorld()
	pr := fighterOf(t, w, 1, "Rahip", 1, pb.CharacterClass_CLASS_PRIEST, 100, 100)
	foe := fighterOf(t, w, 2, "Elif", 2, pb.CharacterClass_CLASS_WARRIOR, 105, 100)
	w.applyEffect(nil, &foe.Entity, &foe.fx, gamedata.SkillEffect{Tur: gamedata.FxScCan, Sure: 3600}, time.Now())
	w.recalc(foe)
	cast(w, pr, "buyu_bozma", foe.ID)
	if foe.fx.pausedLeft(gamedata.FxScCan, time.Now()) <= 0 {
		t.Fatal("Büyü Bozma Can SC'yi etkisiz bırakmalı")
	}
	w.killPlayer(foe)
	later := time.Now().Add(2 * time.Minute)
	if foe.fx.has(gamedata.FxScCan, later) || foe.fx.pausedLeft(gamedata.FxScCan, time.Now()) > 0 || foe.EffectPaused != nil {
		t.Fatal("etkisiz SC ölünce düşmeli, Büyü Bozma bitince geri gelmemeli")
	}
}
