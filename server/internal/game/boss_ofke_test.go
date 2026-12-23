package game

import (
	"testing"
	"time"
)

// Harita bossları gruba göredir (Yavuz 23.12.2026): hepsinin öfkesi var ve koşan oyuncudan hızlılar.
func TestWorldBossesAreGroupBosses(t *testing.T) {
	w := testWorld()
	for _, b := range w.data.Bosses {
		m := w.data.Monsters[b.Canavar]
		if m.Ofke == nil {
			t.Errorf("%s: öfkesi yok", m.Kod)
		}
		if m.Hiz <= w.cfg.MoveSpeed {
			t.Errorf("%s: hızı %.1f, oyuncunun %.1f hızını geçmeli (koşarak vurulmasın)", m.Kod, m.Hiz, w.cfg.MoveSpeed)
		}
	}
}

// Dövüş uzayınca bossun saldırısı basamak basamak artar; evine dönünce sıfırlanır.
func TestBossRage(t *testing.T) {
	w := testWorld()
	p := pvpPlayer(t, w, 1, "Ayse", 1, 60, 600, 603)
	m := testMonster(w, "tepegoz", 600, 600)
	o, now := m.def.Ofke, time.Now()
	w.damageMonster(m, p, 1, now)
	w.updateMonster(m, now, 0.1)
	if m.fightAt.IsZero() || m.fighter().Attack != m.atk {
		t.Fatalf("dövüş başladı, öfke daha olmamalı: %v, saldırı %d", m.fightAt, m.fighter().Attack)
	}
	sec := func(s float64) time.Time { return m.fightAt.Add(time.Duration(s * float64(time.Second))) }
	for _, c := range []struct{ at, want float64 }{{o.SonraSn - 1, 1}, {o.SonraSn, 1 + o.Artis}, {o.SonraSn + o.HerSn, 1 + 2*o.Artis}} {
		if got := m.rage(sec(c.at)); got != c.want {
			t.Errorf("%.0f. sn: çarpan %.2f, beklenen %.2f", c.at, got, c.want)
		}
	}
	m.state = mReturn
	w.updateMonster(m, now, 0.1)
	if !m.fightAt.IsZero() || m.HP != m.MaxHP || m.rage(sec(1e4)) != 1 {
		t.Fatal("evine dönen bossun öfkesi sıfırlanmalı, canı dolmalı")
	}
}

// Yetişilemeyen yerden vurulan boss evine döner ve canı dolar; normal canavarda bu kural yok.
func TestBossStuckReturns(t *testing.T) {
	w := testWorld()
	p := pvpPlayer(t, w, 1, "Ayse", 1, 60, 600, 610)
	for _, c := range []struct {
		kod  string
		want monsterState
	}{{"tepegoz", mReturn}, {"boz_kurt", mChase}} {
		m := testMonster(w, c.kod, 600, 600)
		now := time.Now()
		w.damageMonster(m, p, 1, now)
		w.updateMonster(m, now, 0) // dt 0: yerinden kıpırdayamıyor
		w.updateMonster(m, now.Add(bossStuckAfter-time.Second), 0)
		if m.state != mChase {
			t.Fatalf("%s: erken döndü", c.kod)
		}
		w.updateMonster(m, now.Add(bossStuckAfter+time.Second), 0)
		if m.state != c.want {
			t.Errorf("%s: durum %d, beklenen %d", c.kod, m.state, c.want)
		}
	}
}
