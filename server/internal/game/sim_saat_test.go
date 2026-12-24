package game

import (
	"math/rand/v2"
	"os"
	"testing"
	"testing/synctest"
	"time"
)

// Ölçümlerin (PVP_SIM, PVE_SIM, BOSS_SIM, PVP_TTK, DPS_OLCUM, JUNGLE_BOSS) sahte saati: fn'in içinde time.Now ve
// time.Sleep sanaldır (synctest), dakikalarca süren dövüş işlemcinin hızında biter. Aynı t ile aynı anda çağrılabilir.
func simSaati(t *testing.T, fn func(t *testing.T)) {
	synctest.Test(t, fn)
}

// simAdim: döngü adımına eklenen pay. Adım tam 100 ms olursa beklemeler hep tick sınırına denk gelir; gerçek sunucudaki
// gibi biraz uzun (hireSimTick ile aynı neden).
const simAdim = time.Millisecond

// simHazirla: sahte saat her dövüşte aynı andan başladığı için dünyanın zarını rastgele tohumlar.
func simHazirla(w *World) {
	w.rng = rand.New(rand.NewPCG(rand.Uint64(), 7))
}

// simOyuncu: pvpPlayer gibi, ama bağlantısı dövüş bitince kapanır (sahte saatte açık goroutine kalmamalı).
func simOyuncu(t *testing.T, w *World, name string, x, z float32) *Player {
	t.Helper()
	p, tc := joinFaction(t, w, 1, name, 1, x, z)
	t.Cleanup(func() { tc.conn.Close(); tc.drain() })
	p.Level = 60
	w.recalc(p)
	p.HP = p.MaxHP
	return p
}

// simVeri: oyun verisinin klasörü; SIM_VERI ile denenen bir kopya verilebilir (dosyalara dokunmadan ayar ölçmek için).
func simVeri() string {
	if d := os.Getenv("SIM_VERI"); d != "" {
		return d
	}
	return "../../data"
}
