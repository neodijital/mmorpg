package game

// Saatli etkinlikler (veri: etkinlikler.yaml). Saati gelince uygun oyunculara Kabul / Reddet daveti gider.
// Kabul eden etkinliğin kendi haritasına ışınlanır; etkinlik bitince geldiği yere geri döner.
// Etkinliğin kendi kuralları (dalgalar, ödüller) eventRules içinde tanımlanır.

import (
	"fmt"
	"os"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

const (
	evIdle = iota
	evInvite
	evRunning
)

type eventEntry struct {
	p            *Player
	backX, backZ float32 // etkinlik bitince döneceği yer
}

type eventRun struct {
	cfg         *gamedata.Event
	phase       int
	next        time.Time // sıradaki başlangıç
	inviteUntil time.Time
	endAt       time.Time
	joined      map[int64]*eventEntry // karakter id → katılımcı
	dirty       bool                  // katılımcılara durum gönderilecek
	info        string
	testSoon    bool // deneme: ilk oyuncu girince 20 sn sonra başla
}

// setupEvents, etkinliklerin ilk saatlerini hesaplar. Ortam değişkeni DIYARLAR_ETKINLIK_TEST=kod verilirse
// o etkinlik ilk oyuncu girdikten 20 saniye sonra, seviye sınırı olmadan başlar (deneme için).
func (w *World) setupEvents(now time.Time) {
	test := os.Getenv("DIYARLAR_ETKINLIK_TEST")
	for _, cfg := range w.data.Events {
		ev := &eventRun{cfg: cfg, joined: map[int64]*eventEntry{}}
		if cfg.Enabled() {
			ev.next = nextEventTime(cfg, now)
		}
		if test == cfg.Kod {
			ev.testSoon, ev.next = true, time.Time{}
			cfg.MinSeviye = 1
			w.log.Warn("DENEME: etkinlik ilk oyuncu girdikten 20 sn sonra başlayacak, seviye sınırı yok", "etkinlik", cfg.Ad)
		}
		w.timedEvents = append(w.timedEvents, ev)
		if ev.next.IsZero() {
			w.log.Info("etkinlik kapalı", "etkinlik", cfg.Ad)
		} else {
			w.log.Info("etkinlik zamanlandı", "etkinlik", cfg.Ad, "ilk", ev.next.In(istanbul).Format("02.01 15:04"))
		}
	}
}

// nextEventTime, now'dan sonraki ilk başlangıç saati (Türkiye saati).
func nextEventTime(cfg *gamedata.Event, now time.Time) time.Time {
	l := now.In(istanbul)
	var best time.Time
	for dayOff := 0; dayOff < 2 && best.IsZero(); dayOff++ {
		for _, t := range cfg.Times {
			c := time.Date(l.Year(), l.Month(), l.Day()+dayOff, t[0], t[1], 0, 0, istanbul)
			if c.After(now) && (best.IsZero() || c.Before(best)) {
				best = c
			}
		}
	}
	return best
}

func (w *World) eventByCode(kod string) *eventRun {
	for _, ev := range w.timedEvents {
		if ev.cfg.Kod == kod {
			return ev
		}
	}
	return nil
}

// updateEvents saniyede bir çağrılır.
func (w *World) updateEvents(now time.Time) {
	for _, ev := range w.timedEvents {
		switch ev.phase {
		case evIdle:
			if ev.testSoon && len(w.players) > 0 {
				ev.testSoon, ev.next = false, now.Add(20*time.Second)
			}
			if !ev.next.IsZero() && !now.Before(ev.next) {
				w.startInvite(ev, now)
			}
			continue
		case evInvite:
			if !now.Before(ev.inviteUntil) {
				if len(ev.joined) == 0 {
					w.announce(ev.cfg.Ad + " katılan olmadığı için yapılmadı.")
					w.finishEvent(ev, now)
					continue
				}
				ev.phase = evRunning
				ev.dirty = true
				w.announce(fmt.Sprintf("%s başladı! %d kahraman %s'nda.", ev.cfg.Ad, len(ev.joined), ev.cfg.Map.Ad))
			}
		}
		w.pruneEvent(ev)
		if !now.Before(ev.endAt) {
			w.announce(ev.cfg.Ad + " sona erdi.")
			w.finishEvent(ev, now)
			continue
		}
		if ev.dirty {
			ev.dirty = false
			for _, e := range ev.joined {
				w.sendEventStatus(e.p, ev, true)
			}
		}
	}
}

func (w *World) startInvite(ev *eventRun, now time.Time) {
	ev.phase = evInvite
	ev.inviteUntil = now.Add(time.Duration(w.data.EventAccept) * time.Second)
	ev.endAt = now.Add(time.Duration(ev.cfg.SureDk) * time.Minute)
	ev.info = ""
	inv := &pb.EventInvite{
		EventId: ev.cfg.Kod, Name: ev.cfg.Ad, Description: ev.cfg.Aciklama, MapName: ev.cfg.Map.Ad,
		AcceptUntilMs: ev.inviteUntil.UnixMilli(), DurationMin: int32(ev.cfg.SureDk),
	}
	n := 0
	for _, p := range w.players {
		if p.conn == nil || !p.ready || p.Level < ev.cfg.MinSeviye || p.event != nil {
			continue
		}
		p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_EventInvite{EventInvite: inv}})
		n++
	}
	w.announce(fmt.Sprintf("%s başlıyor! Katılmak için %d saniye içinde daveti kabul et (en az %d. seviye).",
		ev.cfg.Ad, w.data.EventAccept, ev.cfg.MinSeviye))
	w.log.Info("etkinlik daveti", "etkinlik", ev.cfg.Ad, "davet", n)
}

// handleEventReply: davete Kabul / Reddet.
func (w *World) handleEventReply(p *Player, req *pb.EventReply) {
	if !req.Accept {
		return
	}
	ev := w.eventByCode(req.EventId)
	now := time.Now()
	switch {
	case ev == nil || ev.phase != evInvite || !now.Before(ev.inviteUntil):
		w.sendSystem(p, "Bu etkinliğe katılma süresi doldu.")
		return
	case p.event != nil:
		return
	case p.Level < ev.cfg.MinSeviye:
		w.sendSystem(p, fmt.Sprintf("%s için en az %d. seviye olmalısın.", ev.cfg.Ad, ev.cfg.MinSeviye))
		return
	case p.Dead:
		w.sendSystem(p, "Ölüyken etkinliğe katılamazsın.")
		return
	}
	ev.joined[p.char.ID] = &eventEntry{p: p, backX: p.X, backZ: p.Z}
	p.event = ev
	p.target = 0
	p.openChest = 0
	x, z := ev.cfg.Map.Entry()
	w.teleport(p, x+float32(w.rng.Float64()*12-6), z+float32(w.rng.Float64()*12-6))
	p.stateDirty = true
	ev.dirty = true
	w.sendSystem(p, fmt.Sprintf("%s'na geldin. Etkinlik bitince geldiğin yere döneceksin.", ev.cfg.Map.Ad))
}

// pruneEvent, oyundan çıkan, ölüp şehre dönen ya da "Şehre dön" diyen katılımcıları etkinlikten çıkarır.
func (w *World) pruneEvent(ev *eventRun) {
	for id, e := range ev.joined {
		p := e.p
		inWorld := w.players[p.ID] == p
		if inWorld && w.data.MapAt(p.X, p.Z) == ev.cfg.Map {
			continue
		}
		delete(ev.joined, id)
		p.event = nil
		ev.dirty = true
		if inWorld {
			w.sendEventStatus(p, ev, false)
			w.sendSystem(p, ev.cfg.Ad+" etkinliğinden ayrıldın.")
		}
	}
}

// finishEvent, herkesi geldiği yere geri gönderir ve bir sonraki saati kurar.
func (w *World) finishEvent(ev *eventRun, now time.Time) {
	for id, e := range ev.joined {
		p := e.p
		delete(ev.joined, id)
		p.event = nil
		if w.players[p.ID] != p {
			continue
		}
		w.sendEventStatus(p, ev, false)
		if w.data.MapAt(p.X, p.Z) == ev.cfg.Map {
			p.target = 0
			p.openChest = 0
			x, z := w.unstuck(e.backX, e.backZ)
			if w.data.MapAt(x, z) == nil || w.data.IsEventMap(w.data.MapAt(x, z)) {
				x, z = w.data.Genel.Sehir.X, w.data.Genel.Sehir.Z
			}
			w.teleport(p, x, z)
			p.stateDirty = true
		}
	}
	ev.phase = evIdle
	ev.next = time.Time{}
	if ev.cfg.Enabled() {
		ev.next = nextEventTime(ev.cfg, now.Add(time.Minute))
	}
}

func (w *World) sendEventStatus(p *Player, ev *eventRun, active bool) {
	if p.conn == nil {
		return
	}
	p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_EventStatus{EventStatus: &pb.EventStatus{
		EventId: ev.cfg.Kod, Name: ev.cfg.Ad, Active: active, EndsMs: ev.endAt.UnixMilli(),
		Players: int32(len(ev.joined)), Info: ev.info,
	}}})
}
