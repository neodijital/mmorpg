package game

// Hikâye (hikaye.yaml). Sunucu yazıları girişte gönderir ve hangi anlatımların görüldüğünü karakterle birlikte saklar;
// neyin ne zaman söyleneceğine istemci, görev ilerlemesine bakarak karar verir.

import (
	"fmt"
	"slices"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

func (w *World) handleStorySeen(p *Player, req *pb.StorySeenRequest) {
	mq := p.progress.mapQuests()
	if !w.data.Story.Known(req.Id) || slices.Contains(mq.Story, req.Id) {
		return
	}
	mq.Story = append(mq.Story, req.Id)
	p.rewardsDirty = true
}

// shardCount, oyuncunun topladığı Güneş Mührü parçaları ve hepsinin sayısı.
func (w *World) shardCount(p *Player) (have, all int) {
	shards := w.data.Story.For(p.Faction).ShardQuests
	for _, kod := range shards {
		if p.progress.mapQuests().Done[kod] {
			have++
		}
	}
	return have, len(shards)
}

// storyQuestDone, Mühür parçası veren görev bitince oyuncuya, son parçada bütün sunucuya haber verir.
func (w *World) storyQuestDone(p *Player, q *gamedata.MapQuest) {
	if !slices.Contains(w.data.Story.For(p.Faction).ShardQuests, q.Kod) {
		return
	}
	have, all := w.shardCount(p)
	w.sendSystem(p, fmt.Sprintf("Güneş Mührü: %d/%d parça", have, all))
	if have == all {
		w.announce(fmt.Sprintf("%s Güneş Mührü'nün sekiz parçasını bir araya getirdi!", p.Name))
	}
}

// beasts, oyuncunun Yaratık Defteri: canavar kodu → kesilen. Defterden önce oynamış karakterde bitmiş kesme
// görevlerinin sayılarıyla başlar.
func (w *World) beasts(p *Player) map[string]int32 {
	mq := p.progress.mapQuests()
	if mq.Kills == nil {
		mq.Kills = map[string]int32{}
		for kod := range mq.Done {
			if q := w.data.MapQuests[kod]; q != nil && q.Kind == gamedata.MapQuestKill {
				mq.Kills[q.Canavar] += q.Adet
			}
		}
	}
	return mq.Kills
}

// beastKill, kesilen canavarı deftere yazar; ilk kesişte haber verir.
func (w *World) beastKill(p *Player, monster string) {
	kills := w.beasts(p)
	kills[monster]++
	if m := w.data.Monsters[monster]; m != nil && kills[monster] == 1 {
		w.sendSystem(p, fmt.Sprintf("Yaratık Defteri: %s (%d/%d)", m.Ad, len(kills), len(w.data.Monsters)))
	}
}
