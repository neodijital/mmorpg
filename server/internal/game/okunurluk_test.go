package game

import (
	"testing"
	"time"

	"mmo/internal/gamedata"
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
