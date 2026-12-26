package game

// Etkinlikler penceresi (Yavuz isteği 18.12.2026): menü → Etkinlikler. Bütün etkinlikler tek listede: önce oyuncunun
// katıldığı (içinde olduğu ya da Düello Sezonu'na kayıtlı olduğu) etkinlikler, sonra yaklaşanlar en yakından itibaren.

import (
	"fmt"
	"sort"
	"strings"
	"time"

	"mmo/internal/pb"
)

var shortDays = []string{"Paz", "Pzt", "Sal", "Çar", "Per", "Cum", "Cmt"}

// eventDaysText: "Her gün" ya da "Pzt, Çar, Cum".
func eventDaysText(days map[time.Weekday]bool) string {
	if len(days) == 0 || len(days) == 7 {
		return "Her gün"
	}
	var out []string
	for i := 1; i <= 7; i++ { // pazartesiden pazara
		if wd := time.Weekday(i % 7); days[wd] {
			out = append(out, shortDays[wd])
		}
	}
	return strings.Join(out, ", ")
}

func (w *World) handleEventList(p *Player) {
	if p.conn == nil {
		return
	}
	now := time.Now()
	var list []*pb.EventListEntry
	for _, ev := range w.timedEvents {
		c := ev.cfg
		if !c.Enabled() && ev.phase == evIdle {
			continue
		}
		e := &pb.EventListEntry{Id: c.Kod, Name: c.Ad, Description: c.Aciklama, MapName: c.Map.Ad, MinLevel: c.MinSeviye,
			Days: eventDaysText(c.Days)}
		if c.Tur == "jungle" {
			e.MaxLevel = c.Jungle.EnFazlaSeviye
		}
		times := make([]string, 0, len(c.Times))
		for _, t := range c.Times {
			times = append(times, fmt.Sprintf("%02d:%02d", t[0], t[1]))
		}
		e.Days += " · " + strings.Join(times, ", ")
		switch {
		case ev.phase != evIdle:
			e.Running = true
			e.StartMs = ev.endAt.Add(-time.Duration(c.SureDk) * time.Minute).UnixMilli()
			e.EndMs = ev.endAt.UnixMilli()
			e.Info = "Şu an sürüyor"
			if ev.phase == evInvite {
				e.Info = "Başvuru açık"
			}
		case c.Tur == "kale" && w.castle.Kesin:
			e.StartMs = ev.next.UnixMilli()
			e.Info = "Kadrolar belli oldu"
		case !ev.next.IsZero():
			e.StartMs = ev.next.UnixMilli()
		}
		if p.event == ev {
			e.Joined = true
			e.Info = "Şu an içindesin"
			if ev.phase == evRunning {
				if s := w.eventInfo(p, ev); s != "" {
					e.Info += " · " + s
				}
			}
		}
		list = append(list, e)
	}
	if d := w.duelListEntry(p, now); d != nil {
		list = append(list, d)
	}
	if e := w.kuleListEntry(p, now); e != nil {
		list = append(list, e)
	}
	if e := w.zindanListEntry(p); e != nil {
		list = append(list, e)
	}
	sort.SliceStable(list, func(i, j int) bool {
		a, b := list[i], list[j]
		if a.Joined != b.Joined {
			return a.Joined
		}
		if a.Running != b.Running {
			return a.Running
		}
		if z := a.Id == zindanEventID || a.Id == kuleEventID; z != (b.Id == zindanEventID || b.Id == kuleEventID) { // saati yok, her an girilir: yaklaşanların önünde
			return z
		}
		switch {
		case a.StartMs == 0:
			return false
		case b.StartMs == 0:
			return true
		}
		return a.StartMs < b.StartMs
	})
	p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_EventList{EventList: &pb.EventList{Entries: list}}})
}

// duelListEntry: Düello Sezonu satırı. Kayıtlıysa "katıldığın" sayılır; saati sıradaki maçı (yoksa kayıt kapanışı
// ya da sonraki sezon).
func (w *World) duelListEntry(p *Player, now time.Time) *pb.EventListEntry {
	c := w.data.Duel
	s := w.duel.s
	if c == nil || s == nil {
		return nil
	}
	e := &pb.EventListEntry{Id: duelEventID, Name: c.Ad, MapName: c.Map.Ad, MinLevel: c.MinSeviye, Days: "Haftalık",
		Description: "Haftalık 1'e 1 eleme turnuvası. Herkes aynı değerlerle ve aynı skill'lerle dövüşür."}
	e.Joined = w.duelEntrant(p.char.ID) != nil && (s.Phase == duelReg || s.Phase == duelRun)
	if p.duel != nil {
		e.Joined, e.Running = true, true
		e.Info = "Şu an maçtasın"
		return e
	}
	next := duelWeekStart(s.Week).AddDate(0, 0, 7)
	switch s.Phase {
	case duelReg:
		e.StartMs = w.duelRegClose(s).UnixMilli()
		e.Info = fmt.Sprintf("Kayıt açık (%d kişi), kura %s", len(s.Entrants), duelDayTime(w.duelRegClose(s)))
		if e.Joined {
			e.Info = "Kayıtlısın · kura " + duelDayTime(w.duelRegClose(s))
		}
	case duelRun:
		e.Running = true
		r, m, third := w.duelNextMatch(p.char.ID)
		switch {
		case m != nil && m.A != 0 && m.B != 0:
			opp := m.A
			if opp == p.char.ID {
				opp = m.B
			}
			at := w.duelMatchTime(r, m)
			e.StartMs = at.UnixMilli()
			e.Info = fmt.Sprintf("%s maçın %s, rakibin %s", w.duelRoundName(r, third), duelDayTime(at), w.duelName(opp))
		case m != nil:
			e.StartMs = w.duelMatchTime(r, m).UnixMilli()
			e.Info = fmt.Sprintf("%s maçın %s; rakibin önceki maçtan belli olacak", w.duelRoundName(r, third), duelDayTime(w.duelMatchTime(r, m)))
		default:
			e.Joined, e.Running = false, false
			e.StartMs = s.Times[len(s.Times)-1][0]
			e.Info = "Turnuva sürüyor · final " + duelDayTime(time.UnixMilli(s.Times[len(s.Times)-1][0]))
			if w.duelEntrant(p.char.ID) != nil {
				e.Info = "Elendin · final " + duelDayTime(time.UnixMilli(s.Times[len(s.Times)-1][0]))
			}
		}
	default:
		e.StartMs = next.UnixMilli()
		e.Info = "Yeni sezonun kaydı " + duelDayTime(next) + " açılır"
	}
	return e
}
