package game

// Haftanın PvP ödülleri (kurgu 16.4, Yavuz kararı 16.12.2026; değerler genel.yaml → pvp.haftalik_odul ve unvanlar).
// Hafta bitince (pazartesi 00:00, Türkiye saati) sıralamanın ilk 10'u Gold alır (çevrimdışıysa teslimat kutusuna)
// ve bir hafta adının altında görünen bir unvan taşır. Sunucu o an kapalıysa açılışta geçen haftanın ödülü verilir.

import (
	"encoding/json"
	"fmt"
	"sort"
	"time"

	"mmo/internal/store"
)

const worldKeyPvPAwards = "pvp_unvanlar"

// pvpAwards: son ödül verilen hafta ve o haftanın unvanları (world_state'te saklanır).
type pvpAwards struct {
	Week   string           `json:"hafta"` // ödülü verilen hafta (pazartesi)
	Until  time.Time        `json:"bitis"` // unvanlar bu ana kadar görünür
	Titles map[int64]string `json:"unvanlar"`
}

func (w *World) loadPvPAwards(kv map[string][]byte) {
	if v := kv[worldKeyPvPAwards]; len(v) > 0 {
		_ = json.Unmarshal(v, &w.pvpAwards)
	}
}

// PvPAwardedWeek: son ödülü verilmiş hafta (açılışta geçen haftanın ödülü verildi mi diye bakılır).
func (w *World) PvPAwardedWeek() string { return w.pvpAwards.Week }

// pvpTitle, rank. sıraya (1'den) verilen unvan.
func (w *World) pvpTitle(rank int) string {
	ts := w.data.Genel.PvP.Unvanlar
	if len(ts) == 0 {
		return ""
	}
	return ts[min(rank, len(ts))-1]
}

// AwardPvPWeek, week haftasının ilk 10'una Gold ve unvan verir (bir hafta için bir kez).
func (w *World) AwardPvPWeek(week string, entries []store.PvPEntry, now time.Time) {
	list := make([]*pvpRankEntry, 0, len(entries))
	for _, e := range entries {
		list = append(list, &pvpRankEntry{charID: e.CharID, name: e.Name, level: e.Level, points: e.Points})
	}
	w.awardPvPWeek(week, list, now)
}

func (w *World) awardPvPWeek(week string, list []*pvpRankEntry, now time.Time) {
	if week == "" || week == w.pvpAwards.Week {
		return
	}
	sort.Slice(list, func(i, j int) bool {
		if list[i].points != list[j].points {
			return list[i].points > list[j].points
		}
		return list[i].name < list[j].name
	})
	gold := w.data.Genel.PvP.HaftalikOdul
	// Eski unvanlar düşer.
	for id := range w.pvpAwards.Titles {
		defer w.refreshTitle(id)
	}
	aw := pvpAwards{Week: week, Until: now.Add(7 * 24 * time.Hour), Titles: map[int64]string{}}
	op := &store.MarketOp{}
	var names []string
	for i, e := range list {
		if i >= len(gold) || e.points <= 0 {
			break
		}
		rank := i + 1
		title := w.pvpTitle(rank)
		if title != "" {
			aw.Titles[e.charID] = title
		}
		prize := gold[i]
		if full := w.data.Genel.PvP.TamOdulPuani; e.points < full {
			prize = prize * e.points / full // birkaç öldürmeyle (ya da anlaşmalı) bütün ödül alınamasın
		}
		reason := fmt.Sprintf("Haftanın PvP %d.si ödülü", rank)
		if p := w.byChar[e.charID]; p != nil {
			p.gold += prize
			p.stateDirty = true
			p.Title, p.lookDirty = title, true
			w.sendSystem(p, fmt.Sprintf("%s: %s Gold. Unvanın bir hafta boyunca \"%s\".", reason, binlik(prize), title))
			op.Chars = append(op.Chars, w.snapshot(p))
		} else {
			op.Deliveries = append(op.Deliveries, store.Delivery{CharacterID: e.charID, Gold: prize, Reason: reason})
		}
		names = append(names, fmt.Sprintf("%d. %s (%d)", rank, e.name, e.points))
	}
	w.pvpAwards = aw
	v, _ := json.Marshal(aw)
	op.WorldState = append(op.WorldState, store.WorldKV{Key: worldKeyPvPAwards, Value: v})
	w.saver.Market(op)
	if len(names) > 0 {
		w.announce(fmt.Sprintf("Haftanın PvP sıralaması (%s): %s", week, joinComma(names)))
	}
	w.log.Info("haftalık PvP ödülü", "hafta", week, "oyuncu", len(names))
}

func joinComma(s []string) string {
	out := ""
	for i, x := range s {
		if i > 0 {
			out += ", "
		}
		out += x
	}
	return out
}

// rollPvPWeek: hafta değiştiyse biten haftanın ödülünü verir ve sıralamayı sıfırlar. Süresi dolan unvanları düşürür.
func (w *World) rollPvPWeek(now time.Time) {
	if wk := PvPWeek(now); w.pvpRankWeek != wk {
		if w.pvpRankWeek != "" {
			list := make([]*pvpRankEntry, 0, len(w.pvpRank))
			for _, e := range w.pvpRank {
				list = append(list, e)
			}
			w.awardPvPWeek(w.pvpRankWeek, list, now)
		}
		w.pvpRankWeek = wk
		clear(w.pvpRank)
	}
	if len(w.pvpAwards.Titles) > 0 && !now.Before(w.pvpAwards.Until) {
		old := w.pvpAwards.Titles
		w.pvpAwards.Titles = nil
		for id := range old {
			w.refreshTitle(id)
		}
	}
}

// applyPvPTitle: girişte unvanı (PvP, kale ya da seçtiği başarım unvanı) varsa ad altında görünsün.
func (w *World) applyPvPTitle(p *Player, now time.Time) {
	if p.char != nil {
		p.Title = w.shownTitle(p, now)
	}
}
