package game

import (
	"context"
	"encoding/json"
	"time"

	"mmo/internal/store"
)

// Ekip panelinden (site, login/web_ekip.go) gelen işler. Oyuncunun postası ve cezası dünya döngüsünün belleğinde durur;
// panel bu yüzden veritabanına doğrudan yazmaz, panel_jobs'a iş bırakır.

const (
	panelEvery = 3 * time.Second
	panelBatch = 50
)

// PanelStore: panel işlerinin okunması (sunucuda store.Store). Biten iş, sonucunu yazan MarketOp ile silinir.
type PanelStore interface {
	PanelJobs(ctx context.Context, limit int) ([]store.PanelJob, error)
}

// PanelIzle, işleri birkaç saniyede bir okuyup dünya döngüsüne verir.
func (w *World) PanelIzle(ctx context.Context, s PanelStore) {
	go func() {
		t := time.NewTicker(panelEvery)
		defer t.Stop()
		for {
			c, cancel := context.WithTimeout(ctx, 5*time.Second)
			jobs, err := s.PanelJobs(c, panelBatch)
			cancel()
			if err != nil && ctx.Err() == nil {
				w.log.Error("panel işleri okunamadı", "hata", err)
			}
			// Boş liste de gider: yazılıp silinmiş işlerin numarası bellekten düşsün.
			if err == nil {
				w.Post(evCall{fn: func() { w.panelJobs(jobs, time.Now()) }})
			}
			select {
			case <-ctx.Done():
				return
			case <-t.C:
			}
		}
	}()
}

// panelJobs: kayıt sırada beklerken aynı iş yeniden okunabilir; yapılmış olanlar (panelDone) atlanır.
func (w *World) panelJobs(jobs []store.PanelJob, now time.Time) {
	done := make(map[int64]bool, len(jobs))
	for _, j := range jobs {
		done[j.ID] = true
		if w.panelDone[j.ID] {
			continue
		}
		op := &store.MarketOp{PanelJobs: []int64{j.ID}}
		if err := w.panelJob(op, j, now); err != nil {
			w.log.Error("panel işi yapılamadı", "is", j.ID, "tur", j.Kind, "hata", err)
			w.saver.Market(&store.MarketOp{PanelJobs: []int64{j.ID}}) // bozuk iş her turda yeniden denenmesin
		}
	}
	w.panelDone = done
}

func (w *World) panelJob(op *store.MarketOp, j store.PanelJob, now time.Time) error {
	switch j.Kind {
	case store.JobMail:
		var m store.MailJob
		if err := json.Unmarshal(j.Payload, &m); err != nil {
			return err
		}
		w.systemMail(op, m.Char, "Elvoras Online Ekibi", m.Title, m.Body, 0, now)
		w.saver.Market(op)
		if p := w.byAccount[m.Account]; p != nil {
			w.ticketBadge(p)
		}
	case store.JobSanction:
		var s store.SanctionJob
		if err := json.Unmarshal(j.Payload, &s); err != nil {
			return err
		}
		w.applySanction(op, s.Char, store.Sanction{AccountID: s.Account, CharName: s.Name, Kind: s.Kind, Until: s.Until, Reason: s.Reason, By: s.By}, now)
	default:
		w.log.Warn("bilinmeyen panel işi", "tur", j.Kind)
		w.saver.Market(op)
	}
	return nil
}
