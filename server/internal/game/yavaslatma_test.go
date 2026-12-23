package game

import (
	"testing"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// Yavaşlatma oyuncuda da işler: oranı PlayerState.slow_pct ile istemciye gider, süresi dolunca sıfırlanır.
func TestSlowReachesPlayer(t *testing.T) {
	w := detPvPWorld()
	a := fighterOf(t, w, 1, "Ali", 1, pb.CharacterClass_CLASS_WARRIOR, 100, 100)
	b := fighterOf(t, w, 2, "Elif", 2, pb.CharacterClass_CLASS_MAGE, 101, 100)
	c := fighterOf(t, w, 3, "Can", 1, pb.CharacterClass_CLASS_PRIEST, 102, 100)
	pct := func() int32 { return w.playerStateMsg(b).GetPlayerState().SlowPct }
	if pct() != 0 {
		t.Fatalf("yavaşlatma yokken 0 olmalı: %d", pct())
	}
	slow := func(kod string) gamedata.SkillEffect {
		for _, e := range w.data.Skills[kod].Etkiler {
			if e.Tur == gamedata.FxSlow {
				return e
			}
		}
		t.Fatalf("%s yavaşlatmıyor", kod)
		return gamedata.SkillEffect{}
	}
	now := time.Now()
	if !w.applyEffect(c, &b.Entity, &b.fx, slow("halsizlik"), now) || pct() != 40 {
		t.Fatalf("Halsizlik %%40 yavaşlatmalı: %d", pct())
	}
	// Daha kısa ikinci yavaşlatma etki listesini değiştirmez ama durum yine de gitmeli.
	b.stateDirty = false
	if !w.applyEffect(a, &b.Entity, &b.fx, slow("yer_sarsintisi"), now) || pct() != 70 || !b.stateDirty {
		t.Fatalf("ikinci yavaşlatma bildirilmeli: %d, stateDirty %v", pct(), b.stateDirty)
	}
	b.stateDirty = false
	w.updatePlayerEffects(b, now.Add(4*time.Second))
	if pct() != 0 || !b.stateDirty {
		t.Fatalf("süre dolunca kalkmalı ve bildirilmeli: %d, stateDirty %v", pct(), b.stateDirty)
	}
}
