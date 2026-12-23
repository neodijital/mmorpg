package game

import (
	"testing"
	"time"
)

// Harita bossları (Yavuz 23.12.2026): 25. seviye ve üstü gruba göre, koşan oyuncudan hızlı; altındakiler eski can,
// saldırı ve zırhlarının 2 katı.
func TestWorldBossStrength(t *testing.T) {
	w := testWorld()
	low := map[string][3]int32{"demir_tulpar": {12000, 140, 60}, "sahmeran": {20000, 220, 90}}
	for _, b := range w.data.Bosses {
		m := w.data.Monsters[b.Canavar]
		if v, ok := low[m.Kod]; ok {
			if got := [3]int32{m.HP, m.Saldiri, m.Zirh}; got != v {
				t.Errorf("%s: can/saldırı/zırh %v, beklenen %v", m.Kod, got, v)
			}
		} else if m.Seviye.Min < 25 || m.Hiz <= w.cfg.MoveSpeed {
			t.Errorf("%s: sv %d, hız %.1f; oyuncunun %.1f hızını geçmeli (koşarak vurulmasın)", m.Kod, m.Seviye.Min, m.Hiz, w.cfg.MoveSpeed)
		}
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
