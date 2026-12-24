package game

import (
	"testing"
	"time"
)

func TestLinkLostDeathNoPenalty(t *testing.T) {
	now := time.Now()
	for _, c := range []struct {
		ad       string
		kapali   bool
		sessiz   time.Duration
		can      float64
		kayipVar bool
	}{
		{"bağlı ve oynuyor", false, time.Second, 1, true},
		{"sinyal gitti", false, linkSilence + 2*time.Second, 0.9, false},
		{"bağlantı kapandı", true, time.Second, 0.9, false},
		{"ölürken uygulamayı kapattı", true, time.Second, 0.2, true},
		{"canı azken sinyal gitti", false, time.Minute, 0.4, true},
	} {
		w := testWorld()
		p, tc := join(t, w, 1, "Ali", 545, 393)
		p.Level = w.data.Genel.Olum.CezaBaslangicSeviyes + 10
		p.exp = w.data.XPNeeded(p.Level) / 2
		p.link = linkState{read: now.Add(-c.sessiz), hp: c.can}
		if c.kapali {
			w.handle(evDisconnect{player: p, conn: tc.conn})
		}
		exp := p.exp
		w.damagePlayer(p, p.HP*100+100000, now)
		if !p.Dead {
			t.Fatalf("%s: ölmeliydi", c.ad)
		}
		if (p.exp < exp) != c.kayipVar {
			t.Errorf("%s: XP kaybı %v olmalı (%d → %d)", c.ad, c.kayipVar, exp, p.exp)
		}
		if (len(p.pendingNotes) > 0) == c.kayipVar {
			t.Errorf("%s: dönüş bildirimi yanlış: %v", c.ad, p.pendingNotes)
		}
	}
}
