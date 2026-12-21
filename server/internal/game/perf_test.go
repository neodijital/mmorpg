package game

import (
	"context"
	"io"
	"log/slog"
	"strings"
	"sync"
	"testing"
	"time"

	"mmo/internal/pb"
	"mmo/internal/store"
)

type fakePerfStore struct {
	mu     sync.Mutex
	rows   []*store.PerfRow
	before time.Time
}

func (f *fakePerfStore) InsertPerf(_ context.Context, rows []*store.PerfRow) error {
	f.mu.Lock()
	defer f.mu.Unlock()
	f.rows = append(f.rows, rows...)
	return nil
}

func (f *fakePerfStore) DeletePerfBefore(_ context.Context, before time.Time) (int64, error) {
	f.mu.Lock()
	defer f.mu.Unlock()
	f.before = before
	return 0, nil
}

func TestPerfSummary(t *testing.T) {
	w := testWorld()
	fs := &fakePerfStore{}
	pw := NewPerfWriter(fs, 0, slog.New(slog.NewTextHandler(io.Discard, nil)))
	w.SetPerf(pw)
	stop := make(chan struct{})
	go pw.Run(stop)

	p := &Player{Entity: Entity{X: 100, Z: 100, Level: 12}, char: &store.Character{ID: 42}}
	first := &pb.PerfSummary{
		DeviceModel: "TECNO KI5k", Gpu: "Mali-G57 MC2", RamMb: 3800, Os: "Android 13", Renderer: "mobile",
		AppVersion: "0.110.0 (133)", PeriodSec: 50, Tier: 0, Scale_3D: 0.67, FpsCap: 30,
		AvgFps: 29.5, Low1Fps: 18, MaxFrameMs: 140, Hitches: 2, Thermal: 1, MemMb: 900, VramMb: 300,
		Nearby: 14, Battery: 77, Crash: "C# hatası\x00 " + strings.Repeat("ş", 2000),
	}
	w.handlePerfSummary(p, first)
	// 30 sn dolmadan gelen ikinci özet yok sayılır
	w.handlePerfSummary(p, &pb.PerfSummary{PeriodSec: 50, AvgFps: 10})
	// 30 sn geçmiş gibi: cihaz alanları boş gelir, öncekiler yazılır; çökme oturumda bir kez
	p.lastPerf = p.lastPerf.Add(-time.Minute)
	w.handlePerfSummary(p, &pb.PerfSummary{PeriodSec: 50, AvgFps: 60, Crash: "yine", Thermal: 99, Battery: -5})
	// testte bot olan oyuncunun özeti yazılmaz
	w.handlePerfSummary(&Player{bot: &testBot{}, char: &store.Character{ID: 7}}, first)

	close(stop)
	pw.Wait()

	if len(fs.rows) != 2 {
		t.Fatalf("satır sayısı %d, 2 bekleniyordu", len(fs.rows))
	}
	a, b := fs.rows[0], fs.rows[1]
	if a.CharacterID != 42 || a.Level != 12 || a.DeviceModel != "TECNO KI5k" || a.AvgFPS != 29.5 || a.Tier != 0 {
		t.Errorf("ilk satır yanlış: %+v", a)
	}
	if strings.ContainsRune(a.Crash, 0) || len(a.Crash) > perfCrashMax || !strings.HasPrefix(a.Crash, "C# hatası") {
		t.Errorf("çökme metni temizlenip %d bayta kısaltılmalıydı: %d bayt", perfCrashMax, len(a.Crash))
	}
	if b.DeviceModel != "TECNO KI5k" || b.GPU != "Mali-G57 MC2" || b.RAMMB != 3800 {
		t.Errorf("ikinci satır cihaz bilgisini öncekinden almalıydı: %+v", b)
	}
	if b.Crash != "" {
		t.Errorf("çökme oturumda bir kez yazılmalı, ikinci satırda %q", b.Crash)
	}
	if b.Thermal != 9 || b.Battery != -1 {
		t.Errorf("değerler sınırlanmalı: termal %d pil %v", b.Thermal, b.Battery)
	}
	if d := time.Since(fs.before); d < 7*24*time.Hour-time.Minute || d > 7*24*time.Hour+time.Minute {
		t.Errorf("silme sınırı 7 gün önce olmalı, %v", d)
	}
}
