package game

// Performans özeti: oyun ~50 sn'de bir kare hızı, ısınma, bellek ve (oturumda bir kez) son çökmenin özetini gönderir
// (pb.PerfSummary, istemci PerformansOzeti.cs). Dünya döngüsü yalnız satırı hazırlayıp PerfWriter'ın kuyruğuna bırakır;
// veritabanına yazma ayrı goroutine'de, 10 sn'de bir toplu (COPY) yapılır, böylece ne tick'i ne karakter kayıtlarını
// (Saver) bekletir. Kuyruk doluysa özet atılır (istatistik, kaybı önemsiz). Eskiler saatte bir silinir (Retention).

import (
	"context"
	"expvar"
	"log/slog"
	"strings"
	"time"
	"unicode/utf8"

	"mmo/internal/pb"
	"mmo/internal/store"
)

const (
	perfMinInterval = 30 * time.Second // bir oyuncudan bundan sık gelen özet yok sayılır
	perfFlushEvery  = 10 * time.Second
	perfCleanEvery  = time.Hour
	perfQueue       = 4096
	perfCrashMax    = 2000 // bayt
	perfTextMax     = 96
)

type perfStore interface {
	InsertPerf(ctx context.Context, rows []*store.PerfRow) error
	DeletePerfBefore(ctx context.Context, before time.Time) (int64, error)
}

// PerfWriter, performans özetlerini toplu yazar ve eskileri siler.
type PerfWriter struct {
	st        perfStore
	log       *slog.Logger
	retention time.Duration
	ch        chan *store.PerfRow
	done      chan struct{}
	written   *expvar.Int
	dropped   *expvar.Int
}

// NewPerfWriter: retention 0 ise 7 gün.
func NewPerfWriter(st perfStore, retention time.Duration, log *slog.Logger) *PerfWriter {
	if retention <= 0 {
		retention = 7 * 24 * time.Hour
	}
	return &PerfWriter{
		st: st, log: log, retention: retention,
		ch:      make(chan *store.PerfRow, perfQueue),
		done:    make(chan struct{}),
		written: perfVar("perf_rows"),
		dropped: perfVar("perf_dropped"),
	}
}

// perfVar: expvar aynı adı iki kez kaydedince panikler (testlerde birden çok PerfWriter olabilir).
func perfVar(name string) *expvar.Int {
	if v, ok := expvar.Get(name).(*expvar.Int); ok {
		return v
	}
	return expvar.NewInt(name)
}

// Add, satırı kuyruğa bırakır; dünya döngüsünü asla bekletmez.
func (pw *PerfWriter) Add(r *store.PerfRow) {
	select {
	case pw.ch <- r:
	default:
		pw.dropped.Add(1)
	}
}

// Run, stop kapanana kadar çalışır; kapanınca kuyrukta kalanı da yazar.
func (pw *PerfWriter) Run(stop <-chan struct{}) {
	defer close(pw.done)
	flush := time.NewTicker(perfFlushEvery)
	defer flush.Stop()
	clean := time.NewTicker(perfCleanEvery)
	defer clean.Stop()
	pw.clean() // açılışta da: sunucu uzun kapalı kaldıysa
	var batch []*store.PerfRow
	for {
		select {
		case r := <-pw.ch:
			batch = append(batch, r)
			if len(batch) >= 1000 {
				batch = pw.write(batch)
			}
		case <-flush.C:
			batch = pw.write(batch)
		case <-clean.C:
			pw.clean()
		case <-stop:
			for {
				select {
				case r := <-pw.ch:
					batch = append(batch, r)
				default:
					pw.write(batch)
					return
				}
			}
		}
	}
}

// Wait, Run bitene kadar bekler.
func (pw *PerfWriter) Wait() { <-pw.done }

func (pw *PerfWriter) write(batch []*store.PerfRow) []*store.PerfRow {
	if len(batch) == 0 {
		return batch
	}
	ctx, cancel := context.WithTimeout(context.Background(), 10*time.Second)
	err := pw.st.InsertPerf(ctx, batch)
	cancel()
	if err != nil {
		pw.log.Warn("performans özeti yazılamadı", "satir", len(batch), "hata", err)
		pw.dropped.Add(int64(len(batch)))
	} else {
		pw.written.Add(int64(len(batch)))
	}
	return batch[:0]
}

func (pw *PerfWriter) clean() {
	ctx, cancel := context.WithTimeout(context.Background(), time.Minute)
	n, err := pw.st.DeletePerfBefore(ctx, time.Now().Add(-pw.retention))
	cancel()
	if err != nil {
		pw.log.Warn("eski performans özetleri silinemedi", "hata", err)
	} else if n > 0 {
		pw.log.Info("eski performans özetleri silindi", "satir", n)
	}
}

// perfDevice: bağlantının ilk özetindeki cihaz bilgisi; sonraki özetlerde boş gelir.
type perfDevice struct {
	model, gpu, os, renderer, appVer string
	ramMB                            int32
}

// SetPerf, performans özeti yazıcısını bağlar (nil: özetler yok sayılır).
func (w *World) SetPerf(pw *PerfWriter) { w.perf = pw }

func (w *World) handlePerfSummary(p *Player, m *pb.PerfSummary) {
	if w.perf == nil || p.bot != nil || m == nil {
		return
	}
	now := time.Now()
	if !p.lastPerf.IsZero() && now.Sub(p.lastPerf) < perfMinInterval {
		return
	}
	p.lastPerf = now
	if m.DeviceModel != "" || p.perfDev == nil {
		p.perfDev = &perfDevice{
			model: perfText(m.DeviceModel, perfTextMax), gpu: perfText(m.Gpu, perfTextMax), os: perfText(m.Os, perfTextMax),
			renderer: perfText(m.Renderer, 32), appVer: perfText(m.AppVersion, 32), ramMB: m.RamMb,
		}
	}
	d := p.perfDev
	crash := ""
	if m.Crash != "" && !p.perfCrashSent { // oturumda bir kez
		p.perfCrashSent = true
		crash = perfText(m.Crash, perfCrashMax)
	}
	w.perf.Add(&store.PerfRow{
		At: now, CharacterID: p.char.ID, MapID: w.mapID(p.X, p.Z), Level: p.Level,
		DeviceModel: d.model, GPU: d.gpu, RAMMB: d.ramMB, OS: d.os, Renderer: d.renderer, AppVer: d.appVer,
		PeriodSec: clampI32(m.PeriodSec, 0, 3600), Tier: int16(clampI32(m.Tier, 0, 9)), Scale3D: clampF32(m.Scale_3D, 0, 4),
		FPSCap: int16(clampI32(m.FpsCap, 0, 1000)), ThermalLimited: m.ThermalLimited,
		AvgFPS: clampF32(m.AvgFps, 0, 1000), Low1FPS: clampF32(m.Low1Fps, 0, 1000), MaxFrameMS: clampF32(m.MaxFrameMs, 0, 600000),
		Hitches: clampI32(m.Hitches, 0, 100000), Thermal: int16(clampI32(m.Thermal, -1, 9)),
		MemMB: clampI32(m.MemMb, 0, 1<<20), VRAMMB: clampI32(m.VramMb, 0, 1<<20), Nearby: clampI32(m.Nearby, 0, 100000),
		Battery: clampF32(m.Battery, -1, 100), Charging: m.Charging, Crash: crash,
	})
}

// perfText: geçersiz UTF-8'i ve denetim karakterlerini (satır sonu hariç) atar, n bayta kısaltır.
func perfText(s string, n int) string {
	s = strings.ToValidUTF8(s, "")
	s = strings.Map(func(r rune) rune {
		if r == '\n' || r == '\t' || r >= 32 {
			return r
		}
		return -1
	}, s)
	if len(s) <= n {
		return s
	}
	s = s[:n]
	for !utf8.ValidString(s) {
		s = s[:len(s)-1]
	}
	return s
}

func clampI32(v, lo, hi int32) int32 { return max(lo, min(v, hi)) }

func clampF32(v, lo, hi float32) float32 {
	if v != v { // NaN
		return lo
	}
	return max(lo, min(v, hi))
}
