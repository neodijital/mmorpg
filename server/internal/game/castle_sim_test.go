package game

import (
	"fmt"
	"io"
	"log/slog"
	"os"
	"strconv"
	"testing"
	"testing/synctest"
	"time"
)

func castleWorld(tb testing.TB) (*World, *eventRun) {
	log := slog.New(slog.NewTextHandler(io.Discard, nil))
	if os.Getenv("KALE_LOG") != "" {
		log = slog.New(slog.NewTextHandler(os.Stderr, nil))
	}
	d := loadTestData()
	d.Areas, d.Bosses = nil, nil
	mx, mz := d.WorldMax()
	w := NewWorld(WorldConfig{MapID: 1, MinX: 0, MinZ: 0, MaxX: mx, MaxZ: mz, CellSize: 32, TickRate: 10,
		MoveSpeed: 6, MaxPlayers: 500, ResumeGrace: time.Second, SaveInterval: time.Hour, Data: d}, NewSaver(nil, log), testStats, log)
	w.setupEvents(time.Now())
	ev := w.castleEvent()
	if ev == nil {
		tb.Fatal("kale etkinliği yok")
	}
	return w, ev
}

// castleBotWar: her klanda 15 bot; owner iç avluda başlar (-1: taht boş).
func castleBotWar(w *World, ev *eventRun, clans, owner int) {
	now := time.Now()
	ev.next = now.Add(5 * time.Second)
	var cs []*Clan
	var es []*castleClan
	for i := range clans {
		cs = append(cs, &Clan{id: int64(-10 - i), name: fmt.Sprintf("K%d", i+1)})
		es = append(es, &castleClan{Klan: int64(-10 - i)})
	}
	w.openCastleWar(ev, cs, es, owner, true)
	gm := &Player{}
	for _, s := range ev.castle.sides {
		w.castleBots(gm, ev, s, ev.cfg.Kale.Asil, now)
	}
}

// TestCastleSim: dört eşit bot klanın savaşları (sanal saatle, hızlandırılmış). İsteğe bağlı:
//
//	KALE_SIM=8 go test -run TestCastleSim -v -timeout 30m ./internal/game     (savaş sayısı)
//
// Kalenin sahibi sırayla değişir; sonuçta her klanın ve sahibin kaç savaş kazandığı yazar. Kabul: sahip de rakipler de
// kabaca %15-35.
func TestCastleSim(t *testing.T) {
	n, _ := strconv.Atoi(os.Getenv("KALE_SIM"))
	if n <= 0 {
		t.Skip("KALE_SIM=savaş sayısı ile çalışır")
	}
	wins := map[string]int{}
	for i := range n {
		synctest.Test(t, func(t *testing.T) {
			w, ev := castleWorld(t)
			owner := i % 4
			castleBotWar(w, ev, 4, owner)
			cw := ev.castle
			for ev.castle != nil {
				// Botlar sırayla düşünür; sıra sabit kalsaydı ilk klan hep önce vururdu.
				w.rng.Shuffle(len(w.testBots), func(i, j int) { w.testBots[i], w.testBots[j] = w.testBots[j], w.testBots[i] })
				w.doTick()
				time.Sleep(100 * time.Millisecond)
			}
			r := cw.ranking()
			if r[0].id == int32(owner+1) {
				wins["sahip"]++
			}
			wins[r[0].name]++
			line := fmt.Sprintf("savaş %d (%d sn, sahip K%d): ", i+1, cw.tickSec, owner+1)
			for _, s := range r {
				line += fmt.Sprintf("%s %d puan taht %d sn · ", s.name, s.points, s.throne)
			}
			t.Log(line)
		})
	}
	t.Log("kazanan:", wins)
}
