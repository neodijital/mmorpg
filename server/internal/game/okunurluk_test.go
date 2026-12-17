package game

import (
	"testing"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// Etkilerin kalan süresi (EntityInfo/PlayerState.effect_ms) ve tazelenince yeniden gönderilmesi.
func TestEffectEnds(t *testing.T) {
	now := time.Now()
	var fx effects
	fx.add(effect{kind: gamedata.FxStun, until: now.Add(2 * time.Second), source: 1})
	fx.add(effect{kind: gamedata.FxSlow, until: now.Add(5 * time.Second), source: 1})
	fx.add(effect{kind: gamedata.FxSlow, until: now.Add(7 * time.Second), source: 2})
	names := fx.names(now)
	ends := fx.ends(names, now)
	if len(ends) != len(names) {
		t.Fatalf("ends %d, names %d", len(ends), len(names))
	}
	for i, n := range names {
		want := map[string]time.Duration{gamedata.FxStun: 2 * time.Second, gamedata.FxSlow: 7 * time.Second}[n]
		if d := ends[i].Sub(now); d != want {
			t.Errorf("%s: %v, beklenen %v", n, d, want)
		}
	}
	ms := msLeft(ends)
	if len(ms) != 2 || ms[0] <= 0 || ms[1] <= 0 {
		t.Errorf("msLeft: %v", ms)
	}
	var e Entity
	syncFx(&e, &fx, now)
	if !e.lookDirty || len(e.EffectEnds) != 2 {
		t.Fatalf("ilk eşitlemede gönderilmeli")
	}
	e.lookDirty = false
	syncFx(&e, &fx, now.Add(100*time.Millisecond))
	if e.lookDirty {
		t.Errorf("değişmeyen etkiler yeniden gönderilmemeli")
	}
	fx.add(effect{kind: gamedata.FxStun, until: now.Add(4 * time.Second), source: 1}) // sersem tazelendi
	syncFx(&e, &fx, now.Add(100*time.Millisecond))
	if !e.lookDirty {
		t.Errorf("tazelenen etki yeniden gönderilmeli")
	}
}

// Dirençli büyü işareti: direnç hasarın en az direnc_gosterge_orani kadarını emerse.
func TestResistShown(t *testing.T) {
	d := &gamedata.Data{}
	d.Genel.Dovus.DirencOlcegi = 100
	d.Genel.Dovus.DirencGostergeOrani = 0.2
	for _, c := range []struct {
		res  int32
		want bool
	}{{0, false}, {20, false}, {25, true}, {80, true}} {
		if got := resistShown(d, c.res); got != c.want {
			t.Errorf("direnç %d: %v, beklenen %v", c.res, got, c.want)
		}
	}
}

// Yere atılan alan skill'i çevredeki oyunculara AreaCast olarak gider (istemci element efektini dairede çizer).
func TestAreaCastEmitted(t *testing.T) {
	w := testWorld()
	p := skillUser(t, w, 1, "Ayse", pb.CharacterClass_CLASS_MAGE, 100, 100)
	o := skillUser(t, w, 2, "Mert", pb.CharacterClass_CLASS_WARRIOR, 104, 100)
	p.pendingAreas, o.pendingAreas = nil, nil
	clear(p.cooldowns)
	p.gcdUntil = time.Time{}
	w.handleUseSkill(p, &pb.UseSkillRequest{SkillId: "meteor", Point: &pb.Vec2{X: 108, Z: 100}})
	for _, x := range []*Player{p, o} {
		if len(x.pendingAreas) != 1 {
			t.Fatalf("%s: %d alan olayı, beklenen 1", x.Name, len(x.pendingAreas))
		}
		a := x.pendingAreas[0]
		if a.SkillId != "meteor" || a.CasterId != p.ID || a.Center.X != 108 || a.Center.Z != 100 {
			t.Errorf("%s: yanlış alan olayı %v", x.Name, a)
		}
	}
	// Menzil dışı atış efekt göndermez.
	p.pendingAreas = nil
	clear(p.cooldowns)
	p.gcdUntil = time.Time{}
	w.handleUseSkill(p, &pb.UseSkillRequest{SkillId: "meteor", Point: &pb.Vec2{X: 400, Z: 100}})
	if len(p.pendingAreas) != 0 {
		t.Error("atılamayan skill efekt göndermemeli")
	}
}
