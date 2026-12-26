package game

// Haftalık hedefler (hedefler.yaml) ve dinlenme payı (genel.yaml → dinlenme).

import (
	"fmt"
	"math"
	"slices"
	"strings"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// HedefProgress: karakterin haftalık hedefleri (Progress içinde).
type HedefProgress struct {
	Hafta  string           `json:"hafta"`
	Sayi   map[string]int64 `json:"sayi,omitempty"`
	Alinan []string         `json:"alinan,omitempty"`
	Buyuk  bool             `json:"buyuk,omitempty"`
}

// seviyeGold: bu seviyedeki normal yaratığın Gold'unun kat katı.
func seviyeGold(kat int64, level int32) int64 {
	return int64(math.Round(float64(kat) * gamedata.CanavarGold(level)))
}

func (w *World) hedefProgress(p *Player, now time.Time) *HedefProgress {
	if p.progress.Hedef == nil {
		p.progress.Hedef = &HedefProgress{}
	}
	h := p.progress.Hedef
	if wk := PvPWeek(now); h.Hafta != wk {
		*h = HedefProgress{Hafta: wk}
	}
	if h.Sayi == nil {
		h.Sayi = map[string]int64{}
	}
	return h
}

// hedefSay: olcu'ye bakan hedefleri n ilerletir; biten hedef bildirilir.
func (w *World) hedefSay(p *Player, olcu string, n int64) {
	d := w.data.Hedef
	if d == nil || p.bot != nil || p.progress == nil || p.Level < d.MinSeviye {
		return
	}
	h := w.hedefProgress(p, time.Now())
	for i := range d.Hedefler {
		o := &d.Hedefler[i]
		if o.Olcu != olcu || h.Sayi[o.Kod] >= o.Adet {
			continue
		}
		if h.Sayi[o.Kod] = min(o.Adet, h.Sayi[o.Kod]+n); h.Sayi[o.Kod] == o.Adet {
			w.sendSystem(p, fmt.Sprintf("Haftalık hedef tamam: %s. Ödülünü Menü → Görevler → Haftalık'tan al.", o.Ad))
			w.sendHedefler(p) // rozet için
		}
	}
}

func (w *World) handleHedefAl(p *Player, req *pb.WeeklyGoalClaimRequest) {
	d := w.data.Hedef
	if d == nil || p.progress == nil {
		return
	}
	defer w.sendHedefler(p)
	h := w.hedefProgress(p, time.Now())
	if req.Id == "" {
		if h.Buyuk || len(h.Alinan) < len(d.Hedefler) {
			w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "önce bütün haftalık hedefleri bitir")
			return
		}
		if !w.give(p, 0, d.Items) {
			return
		}
		h.Buyuk = true
		w.sendSystem(p, "Haftanın bütün hedefleri tamam: "+describeReward(w.data, 0, d.Items))
		w.saveAsync(p)
		return
	}
	for i := range d.Hedefler {
		o := &d.Hedefler[i]
		if o.Kod != req.Id {
			continue
		}
		if h.Sayi[o.Kod] < o.Adet || slices.Contains(h.Alinan, o.Kod) {
			w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "bu hedef henüz bitmedi")
			return
		}
		h.Alinan = append(h.Alinan, o.Kod)
		gold, xp := seviyeGold(o.SeviyeGold, p.Level), hedefXP(o, p.Level)
		p.gold += gold
		p.stateDirty = true
		w.sendSystem(p, fmt.Sprintf("%s: +%s Gold, +%s XP", o.Ad, binlik(gold), binlik(xp)))
		w.addXP(p, xp)
		w.saveAsync(p)
		return
	}
}

func hedefXP(o *gamedata.Hedef, level int32) int64 {
	return int64(math.Round(float64(o.SeviyeXP) * gamedata.CanavarXP(level)))
}

func (w *World) sendHedefler(p *Player) {
	d := w.data.Hedef
	if d == nil || p.conn == nil || p.progress == nil {
		return
	}
	now := time.Now()
	h := w.hedefProgress(p, now)
	hafta, _ := time.ParseInLocation("2006-01-02", h.Hafta, istanbul)
	msg := &pb.WeeklyGoals{PrizeClaimed: h.Buyuk, EndsMs: hafta.AddDate(0, 0, 7).UnixMilli(), MinLevel: d.MinSeviye}
	for i := range d.Hedefler {
		o := &d.Hedefler[i]
		where := map[string]string{gamedata.HedefKule: kuleEventID, gamedata.HedefZindan: zindanEventID}[o.Olcu]
		msg.Goals = append(msg.Goals, &pb.WeeklyGoalDef{Id: o.Kod, Name: o.Ad, Description: strings.ReplaceAll(o.Aciklama, "{n}", fmt.Sprint(o.Adet)),
			Need: o.Adet, Gold: seviyeGold(o.SeviyeGold, p.Level), Xp: hedefXP(o, p.Level), Where: where})
		msg.Values = append(msg.Values, h.Sayi[o.Kod])
		msg.Claimed = append(msg.Claimed, slices.Contains(h.Alinan, o.Kod))
	}
	for _, ic := range d.Items {
		msg.Prize = append(msg.Prize, fmt.Sprintf("%s x%d", ic.Item, ic.Count))
	}
	p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_WeeklyGoals{WeeklyGoals: msg}})
}

func zindanBossu(d *gamedata.Data) string {
	if d.Zindan == nil {
		return ""
	}
	return d.Zindan.Boss
}

// ---- Dinlenme ----

// dinlen: oyuncu girdi; oyun dışında geçen süre için dinlenme payı eklenir.
func (w *World) dinlen(p *Player, now time.Time) {
	g := w.data.Genel.Dinlenme
	pr := p.progress
	son := pr.Cikis
	pr.Cikis = now.Unix()
	if !g.Acik || son == 0 || p.Level >= w.data.MaxLevel {
		return
	}
	saat := now.Sub(time.Unix(son, 0)).Hours()
	if saat*60 < g.EnAzDk {
		return
	}
	need := float64(w.data.XPNeeded(p.Level))
	yeni := min(float64(pr.Dinlenme)+need*g.SaatOrani*saat, max(need*g.EnCok, float64(pr.Dinlenme)))
	if ek := int64(yeni) - pr.Dinlenme; ek > 0 {
		pr.Dinlenme += ek
		p.pendingNotes = append(p.pendingNotes, fmt.Sprintf("Dinlenmiş döndün: ilk %s XP'yi yaratıklardan iki kat hızlı toplarsın.", binlik(pr.Dinlenme*2)))
	}
}

func (w *World) dinlenmePayi(p *Player) int64 {
	if p.progress == nil || p.Level >= w.data.MaxLevel {
		return 0
	}
	return p.progress.Dinlenme
}

// dinlenmeXP: yaratıktan gelen xp'ye eklenen dinlenme payı (paydan düşer).
func (w *World) dinlenmeXP(p *Player, xp int64) int64 {
	kalan := w.dinlenmePayi(p)
	if kalan <= 0 {
		return 0
	}
	ek := min(kalan, int64(math.Round(float64(xp)*w.data.Genel.Dinlenme.Ek)))
	p.progress.Dinlenme -= ek
	return ek
}
