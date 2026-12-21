package store

import (
	"context"
	"time"

	"github.com/jackc/pgx/v5"
)

// PerfRow, performans_ozetleri tablosunun bir satırı (migrations/0013_performans_ozeti.sql).
type PerfRow struct {
	At                                     time.Time
	CharacterID                            int64
	MapID, Level                           int32
	DeviceModel, GPU, OS, Renderer, AppVer string
	RAMMB, PeriodSec                       int32
	Tier, FPSCap, Thermal                  int16
	Scale3D, AvgFPS, Low1FPS, MaxFrameMS   float32
	ThermalLimited, Charging               bool
	Hitches, MemMB, VRAMMB, Nearby         int32
	Battery                                float32
	Crash                                  string
}

var perfColumns = []string{
	"at", "character_id", "map_id", "level", "device_model", "gpu", "ram_mb", "os", "renderer", "app_version",
	"period_sec", "tier", "scale_3d", "fps_cap", "thermal_limited", "avg_fps", "low1_fps", "max_frame_ms",
	"hitches", "thermal", "mem_mb", "vram_mb", "nearby", "battery", "charging", "crash",
}

// InsertPerf, özetleri tek seferde (COPY) yazar.
func (s *Store) InsertPerf(ctx context.Context, rows []*PerfRow) error {
	if len(rows) == 0 {
		return nil
	}
	_, err := s.db.CopyFrom(ctx, pgx.Identifier{"performans_ozetleri"}, perfColumns,
		pgx.CopyFromSlice(len(rows), func(i int) ([]any, error) {
			r := rows[i]
			return []any{r.At, r.CharacterID, r.MapID, r.Level, r.DeviceModel, r.GPU, r.RAMMB, r.OS, r.Renderer, r.AppVer,
				r.PeriodSec, r.Tier, r.Scale3D, r.FPSCap, r.ThermalLimited, r.AvgFPS, r.Low1FPS, r.MaxFrameMS,
				r.Hitches, r.Thermal, r.MemMB, r.VRAMMB, r.Nearby, r.Battery, r.Charging, r.Crash}, nil
		}))
	return err
}

// DeletePerfBefore, verilen andan eski özetleri siler; silinen satır sayısını döner.
func (s *Store) DeletePerfBefore(ctx context.Context, before time.Time) (int64, error) {
	tag, err := s.db.Exec(ctx, `DELETE FROM performans_ozetleri WHERE at < $1`, before)
	return tag.RowsAffected(), err
}
