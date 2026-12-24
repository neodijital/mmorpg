package game

import (
	"bytes"
	"fmt"
	"log/slog"
	"math"
	"math/rand/v2"
	"slices"
	"strings"
	"testing"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

func botWorld(t *testing.T) (*World, *Player) {
	t.Helper()
	w := pvpWorld()
	cfg := &w.data.Genel.GM.TestBotlari
	cfg.Acik, cfg.DostHerSiniftan, cfg.DusmanHerSiniftan, cfg.DusmanUzaklik = true, 1, 2, 10
	gm := pvpPlayer(t, w, 1, "Yavuz", 1, 60, 100, 100)
	gm.gm = true
	return w, gm
}

func TestBotsSpawnWithGearAndLeaveNoTrace(t *testing.T) {
	w, gm := botWorld(t)
	w.handleBotCommand(gm, nil)
	if len(w.testBots) != 12 {
		t.Fatalf("4 dost + 8 düşman bot gelmeli, gelen %d", len(w.testBots))
	}
	var friends, foes int
	classes := map[pb.CharacterClass]int{}
	for _, b := range w.testBots {
		if b.Level != 60 || b.HP != b.MaxHP || b.HP <= 0 {
			t.Fatalf("%s: 60. seviye ve canı dolu olmalı (seviye %d, can %d/%d)", b.Name, b.Level, b.HP, b.MaxHP)
		}
		if b.inv.Equip[pb.EquipSlot_EQUIP_WEAPON] == "" || b.inv.Equip[pb.EquipSlot_EQUIP_RING2] == "" ||
			b.inv.EquipPlus[pb.EquipSlot_EQUIP_ARMOR] != 5 {
			t.Fatalf("%s: silah, iki yüzük ve +5 zırh takılı olmalı: %v %v", b.Name, b.inv.Equip, b.inv.EquipPlus)
		}
		it := w.data.Items[b.inv.Equip[pb.EquipSlot_EQUIP_WEAPON]]
		// 55. kademe silah yok (18.12.2026): 55'i aşmayan en yüksek kademe 50.
		if it.Seviye != 50 || it.Nadir || it.Unique || !it.AllowedFor(b.Class) || !it.MeetsStatReq(ownStats(w.data, b)) {
			t.Fatalf("%s: 50. kademenin normal silahı olmalı, takılı %s", b.Name, it.Kod)
		}
		if b.Faction == gm.Faction {
			friends++
		} else {
			foes++
			classes[b.Class]++
		}
	}
	if friends != 4 || foes != 8 || len(classes) != 4 {
		t.Fatalf("dost %d, düşman %d, düşman sınıfları %v", friends, foes, classes)
	}
	if w.byName[strings.ToLower("Düşman Büyücü 2")] == nil || w.byName[strings.ToLower("Dost Sağlıkçı")] == nil {
		t.Fatal("bot adları beklenen gibi değil")
	}
	// Bot öldürmek puan vermez.
	foe := w.byName[strings.ToLower("Düşman Savaşçı 1")]
	w.pvpDamage(gm, foe, foe.HP, time.Now())
	if !foe.Dead || (gm.progress.PvP != nil && gm.progress.PvP.Total != 0) || len(w.pvpRank) != 0 {
		t.Fatal("test botu ölmeli ama PvP puanı yazılmamalı")
	}
	// Linkdead süresi geçse de botlar kalır; /bot sil hepsini kaldırır.
	time.Sleep(1100 * time.Millisecond)
	w.doTick()
	if len(w.testBots) != 12 || w.players[foe.ID] != foe {
		t.Fatal("botlar bağlantısız diye atılmamalı")
	}
	w.handleBotCommand(gm, []string{"sil"})
	if len(w.testBots) != 0 || len(w.players) != 1 || w.byName[strings.ToLower("Dost Savaşçı")] != nil {
		t.Fatalf("/bot sil hepsini kaldırmalı: %d bot, %d oyuncu", len(w.testBots), len(w.players))
	}
	// GM çıkınca botları da gider; PvP haritası dışında çağrılmaz.
	w.handleBotCommand(gm, nil)
	w.removePlayer(gm, "test")
	if len(w.testBots) != 0 || len(w.players) != 0 {
		t.Fatal("GM çıkınca botları kalkmalı")
	}
	w2 := testWorld()
	g2 := pvpPlayer(t, w2, 1, "Yavuz", 1, 60, 100, 100)
	g2.gm = true
	w2.handleBotCommand(g2, nil)
	if len(w2.testBots) != 0 {
		t.Fatal("PvP haritası değilken bot gelmemeli")
	}
	w2.data.Genel.GM.TestBotlari.Acik = false
	w3, g3 := botWorld(t)
	w3.data.Genel.GM.TestBotlari.Acik = false
	w3.handleBotCommand(g3, nil)
	if len(w3.testBots) != 0 {
		t.Fatal("acik: false iken bot gelmemeli")
	}
}

// Botlar gerçek zamanda birbirini bulur, yürür, vurur; sağlıkçı dostunu iyileştirir; ölen kampında dirilir.
func TestBotsFight(t *testing.T) {
	if testing.Short() {
		t.Skip("gerçek zamanlı")
	}
	w, gm := botWorld(t)
	w.data.Genel.GM.TestBotlari.DirilmeSn = 0.5
	gm.Faction = pb.Faction_FACTION_FIRST
	w.handleBotCommand(gm, nil)
	gm.pvpSafeUntil = time.Now().Add(time.Hour) // GM'e vurulmasın; botlar birbiriyle dövüşsün
	start := map[uint32][2]float32{}
	for _, b := range w.testBots {
		start[b.ID] = [2]float32{b.X, b.Z}
		// Öbür Sağlıkçı ölen dostunu olduğu yerde diriltmesin: burada kampta dirilme denenir.
		b.bot.skills = slices.DeleteFunc(b.bot.skills, func(sk *gamedata.Skill) bool { return sk.Tur == gamedata.SkillRevive })
	}
	var hurt, died, revived bool
	deadAt := map[uint32][2]float32{}
	deadline := time.Now().Add(15 * time.Second)
	for time.Now().Before(deadline) && !(hurt && died && revived) {
		time.Sleep(100 * time.Millisecond)
		w.doTick()
		for _, b := range w.testBots {
			if !b.Dead && b.HP < b.MaxHP {
				hurt = true
			}
			if b.Dead {
				died, deadAt[b.ID] = true, [2]float32{b.X, b.Z}
			} else if at, ok := deadAt[b.ID]; ok {
				delete(deadAt, b.ID)
				if within(b.X, b.Z, at[0], at[1], 5) {
					continue // kampını beklemeden Sağlıkçı dostu diriltti (Diriltme skilli)
				}
				revived = true
				cx, cz := w.data.Maps[0].Camp(int32(b.Faction))
				if !within(b.X, b.Z, cx, cz, 60) {
					t.Fatalf("%s kampında dirilmeliydi: (%.0f, %.0f)", b.Name, b.X, b.Z)
				}
			}
		}
	}
	moved := 0
	for _, b := range w.testBots {
		if !within(b.X, b.Z, start[b.ID][0], start[b.ID][1], 1) {
			moved++
		}
	}
	if !hurt || !died || !revived || moved == 0 {
		t.Fatalf("botlar dövüşmeli: yaralanan %v, ölen %v, dirilen %v, yürüyen %d", hurt, died, revived, moved)
	}
	t.Log(w.botStatus())
}

// Botlara vurulan ve botların vurduğu hasara pvp.hasar_carpani uygulanır (otomatik saldırı ve skill aynı yoldan).
func TestBotDamageUsesPvPMultiplier(t *testing.T) {
	hit := func(k float64, botAttacks, skill bool) int32 {
		w, gm := botWorld(t)
		w.data.Genel.PvP.HasarCarpani = k
		w.data.Genel.GM.TestBotlari.DusmanHerSiniftan = 1
		w.handleBotCommand(gm, nil)
		foe := w.byName[strings.ToLower("Düşman Savaşçı")]
		foe.bot.owner = nil
		w.teleport(foe, gm.X+1, gm.Z)
		att, vic := gm, foe
		if botAttacks {
			att, vic = foe, gm
		}
		att.Class = pb.CharacterClass_CLASS_WARRIOR
		w.rng = rand.New(rand.NewPCG(1, 2))
		vic.HP, vic.MaxHP = 1_000_000, 1_000_000 // tam vuruş hedefin canından büyük olup kırpılmasın
		hp := vic.HP
		if skill {
			w.handleUseSkill(att, &pb.UseSkillRequest{SkillId: "guclu_darbe", TargetId: vic.ID})
		} else {
			w.handleAttack(att, &pb.AttackRequest{TargetId: vic.ID})
			att.nextAttack = time.Time{}
			w.updatePlayerCombat(att, time.Now())
		}
		return hp - vic.HP
	}
	for _, c := range []struct{ bot, skill bool }{{false, false}, {false, true}, {true, false}, {true, true}} {
		full, scaled := hit(1, c.bot, c.skill), hit(0.35, c.bot, c.skill)
		if full <= 0 {
			t.Fatalf("%+v: vuruş isabet etmeli (%d)", c, full)
		}
		if want := int32(math.Round(float64(full) * 0.35)); scaled != want {
			t.Fatalf("%+v: çarpan uygulanmalı: tam %d, çarpanlı %d, beklenen %d", c, full, scaled, want)
		}
	}
}

// PvP ölümü sunucu loguna yazılır: öldüren, ölen, süre, toplam hasar.
func TestPvPDeathLog(t *testing.T) {
	w := pvpWorld()
	var buf bytes.Buffer
	w.log = slog.New(slog.NewTextHandler(&buf, nil))
	a := pvpPlayer(t, w, 1, "Ali", 1, 60, 100, 100)
	b := pvpPlayer(t, w, 2, "Elif", 2, 60, 101, 100)
	c := pvpPlayer(t, w, 3, "Can", 1, 60, 102, 100)
	now := time.Now()
	w.pvpDamage(c, b, 100, now)
	hp := b.HP
	w.healPlayer(b, b, 40, "")
	healed := b.HP - hp
	w.pvpDamage(a, b, b.HP, now.Add(1500*time.Millisecond))
	out := buf.String()
	for _, want := range []string{`msg="PvP ölüm"`, "olduren=Ali", "olen=Elif", "sure_sn=1.5", "vurus=2",
		fmt.Sprintf("iyilestirme=%d", healed), fmt.Sprintf("candan_giden=%d", b.MaxHP+healed), `vuranlar="Ali:`} {
		if !strings.Contains(out, want) {
			t.Fatalf("logda %q yok: %s", want, out)
		}
	}
	if b.pvpFight.hits != 0 {
		t.Fatal("ölünce dövüş özeti sıfırlanmalı")
	}
}
