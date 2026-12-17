package game

import (
	"strings"
	"testing"
	"time"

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
		if it.Seviye != 55 || it.Nadir || it.Unique || !it.AllowedFor(b.Class) {
			t.Fatalf("%s: 55. seviyenin normal silahı olmalı, takılı %s", b.Name, it.Kod)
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
	}
	var hurt, died, revived bool
	deadAt := map[uint32]bool{}
	deadline := time.Now().Add(15 * time.Second)
	for time.Now().Before(deadline) && !(hurt && died && revived) {
		time.Sleep(100 * time.Millisecond)
		w.doTick()
		for _, b := range w.testBots {
			if !b.Dead && b.HP < b.MaxHP {
				hurt = true
			}
			if b.Dead {
				died, deadAt[b.ID] = true, true
			} else if deadAt[b.ID] {
				revived = true
				cx, cz := w.data.Maps[0].Camp(int32(b.Faction))
				if !within(b.X, b.Z, cx, cz, 60) {
					t.Fatalf("%s kampında dirilmeliydi: (%.0f, %.0f)", b.Name, b.X, b.Z)
				}
				delete(deadAt, b.ID)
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
