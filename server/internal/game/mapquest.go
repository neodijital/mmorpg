package game

// Harita görevleri (gorevler.yaml → harita_gorevleri): her haritanın tek seferlik görev zinciri.
// Bölümün sıradaki görevi bitince ödülü (XP, bazen biraz Gold) Kâhya'ya gitmeden hemen verilir,
// sıradaki görev açılır. Görev, gereken seviyeye gelmeden ilerlemez. Yapılan görev bir daha çıkmaz.
// Kesme görevleri questKill'den, gitme/varış görevleri saniyede bir updateMapQuests'ten ilerler.

import (
	"fmt"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// MapQuestProgress, oyuncunun harita görevleri (Progress içinde, veritabanında JSON).
type MapQuestProgress struct {
	Done map[string]bool  `json:"bitti,omitempty"` // biten görevlerin kodları
	Have map[string]int32 `json:"sayi,omitempty"`  // süren kesme görevlerinin sayacı
	// Story: görülen anlatımlar (story.go): "acilis", "son" ya da bölümün kodu.
	Story []string `json:"hikaye,omitempty"`
	// Kills: Yaratık Defteri; canavar kodu → kesilen (story.go). nil: defterden önceki kayıt ya da yeni karakter.
	Kills map[string]int32 `json:"yaratik,omitempty"`
}

func (pr *Progress) mapQuests() *MapQuestProgress {
	if pr.MapQuests == nil {
		pr.MapQuests = &MapQuestProgress{}
	}
	mq := pr.MapQuests
	if mq.Done == nil {
		mq.Done = map[string]bool{}
	}
	if mq.Have == nil {
		mq.Have = map[string]int32{}
	}
	return mq
}

// currentMapQuest, bölümün sıradaki (bitmemiş ilk) görevi; bölüm bittiyse nil.
func currentMapQuest(p *Player, ch *gamedata.MapQuestChain) *gamedata.MapQuest {
	mq := p.progress.mapQuests()
	for i := range ch.Gorevler {
		if q := &ch.Gorevler[i]; !mq.Done[q.Kod] {
			return q
		}
	}
	return nil
}

// mapQuestKill, kesilen canavar sıradaki kesme görevlerinden birinin hedefiyse sayacı ilerletir.
func (w *World) mapQuestKill(p *Player, monster string) {
	for _, ch := range w.data.MapQuestChains {
		q := currentMapQuest(p, ch)
		if q == nil || q.Kind != gamedata.MapQuestKill || q.Canavar != monster || p.Level < q.Seviye {
			continue
		}
		mq := p.progress.mapQuests()
		mq.Have[q.Kod]++
		p.rewardsDirty = true
		if mq.Have[q.Kod] >= q.Adet {
			w.completeMapQuest(p, q)
		}
	}
}

// updateMapQuests, gitme ve varış görevlerini denetler (saniyede bir).
func (w *World) updateMapQuests() {
	if len(w.data.MapQuestChains) == 0 {
		return
	}
	for _, p := range w.players {
		if p.Dead || p.conn == nil || !p.ready {
			continue
		}
		h := w.data.MapAt(p.X, p.Z)
		if h == nil {
			continue
		}
		for _, ch := range w.data.MapQuestChains {
			if ch.Map != h {
				continue
			}
			q := currentMapQuest(p, ch)
			if q == nil || p.Level < q.Seviye {
				continue
			}
			switch q.Kind {
			case gamedata.MapQuestArrive:
				w.completeMapQuest(p, q)
			case gamedata.MapQuestVisit:
				if within(p.X, p.Z, q.X, q.Z, q.Radius) {
					w.completeMapQuest(p, q)
				}
			}
		}
	}
}

// completeMapQuest, görevi bitmiş sayar, ödülünü verir ve sıradakini haber verir.
func (w *World) completeMapQuest(p *Player, q *gamedata.MapQuest) {
	mq := p.progress.mapQuests()
	if mq.Done[q.Kod] {
		return
	}
	mq.Done[q.Kod] = true
	delete(mq.Have, q.Kod)
	p.rewardsDirty = true
	reward := ""
	if q.Odul.XP > 0 {
		reward = fmt.Sprintf("+%d XP", q.Odul.XP)
	}
	if q.Odul.Gold > 0 {
		if reward != "" {
			reward += ", "
		}
		reward += fmt.Sprintf("+%s Gold", binlik(q.Odul.Gold))
		p.gold += q.Odul.Gold
		p.stateDirty = true
	}
	w.sendSystem(p, fmt.Sprintf("Görev tamamlandı (%s): %s. %s", q.Chain.Bolum, q.Ad, reward))
	w.log.Info("harita görevi", "oyuncu", p.Name, "gorev", q.Kod)
	w.storyQuestDone(p, q)
	if q.Odul.XP > 0 {
		w.addXP(p, q.Odul.XP)
	}
	if next := currentMapQuest(p, q.Chain); next != nil {
		msg := "Sıradaki görev: " + next.Ad
		if p.Level < next.Seviye {
			msg += fmt.Sprintf(" (%d. seviyede açılır)", next.Seviye)
		}
		w.sendSystem(p, msg)
	} else {
		w.sendSystem(p, fmt.Sprintf("%s bölümünün bütün görevlerini bitirdin!", q.Chain.Bolum))
	}
}

// mapQuestInfos, Görevler penceresi için her bölümün o anki durumu.
func (w *World) mapQuestInfos(p *Player) []*pb.MapQuestInfo {
	out := make([]*pb.MapQuestInfo, 0, len(w.data.MapQuestChains))
	mq := p.progress.mapQuests()
	for _, ch := range w.data.MapQuestChains {
		info := &pb.MapQuestInfo{ChainId: ch.Kod, ChainName: ch.Bolum, MapId: ch.Map.ID, Steps: int32(len(ch.Gorevler))}
		q := currentMapQuest(p, ch)
		if q == nil {
			info.Done, info.Step = true, info.Steps
			out = append(out, info)
			continue
		}
		info.Step = int32(q.Index + 1)
		info.Id, info.Name, info.Description = q.Kod, q.Ad, q.Aciklama
		info.MonsterId, info.Need, info.Have = q.Canavar, q.Need(), min(mq.Have[q.Kod], q.Need())
		info.MinLevel, info.RewardXp, info.RewardGold = q.Seviye, q.Odul.XP, q.Odul.Gold
		if m := w.data.Monsters[q.Canavar]; m != nil {
			info.Guardian = m.Bekci || m.Boss
			// Boss'un bölgesi yok, haritası da bölümünkinden başka olabilir: "Git" çıktığı yere götürsün.
			if b := w.bossPlace(m); b != nil {
				if h := w.data.MapAt(b.X, b.Z); h != nil {
					info.MapId, info.HasTarget, info.Target = h.ID, true, &pb.Vec2{X: b.X, Z: b.Z}
				}
			}
		}
		if q.Kind == gamedata.MapQuestVisit {
			info.HasTarget, info.Target = true, &pb.Vec2{X: q.X, Z: q.Z}
		}
		out = append(out, info)
	}
	return out
}

// bossPlace, bosslar.yaml'daki canavarın çıktığı yer (boss değilse nil).
func (w *World) bossPlace(m *gamedata.Monster) *gamedata.Boss {
	for i := range w.data.Bosses {
		if b := &w.data.Bosses[i]; b.Canavar == m.Kod {
			return b
		}
	}
	return nil
}
