package game

// Yardımcılar (peri) ve süreli binekler (veri: binekler.yaml → yardimcilar, gorevler.yaml → giris_odulu).
//
// - Günlük giriş ödülü 7 günlük binek ve 7 günlük peri verebilir ("binek: at 7", "yardimci: peri 7"). Süreli
//   sahiplik Progress.Sureli'de "binek:at" / "yardimci:peri" → son aktif an (Unix ms) olarak durur. Aynısı yeniden
//   alınınca süre üst üste eklenmez, "şimdi + gün"e uzar (gün kaçırıp 1. günü tekrar almak süreyi biriktirmez).
// - Yardımcı binek gibi çağrılır (Menü → Binek ya da yetenek yuvası), aynı tuşla gönderilir. Çağrılıyken oyuncunun
//   yanında uçar ve sahibinin toplama_mesafesi içindeki sandıklarını kendiliğinden toplar (Gold + eşya; çanta doluysa
//   eşyalar sandıkta kalır). Çağrılı yardımcı kaydedilir: oyundan çıkıp girince yine yanındadır.
// - Süre dolunca (dakikada bir ve girişte bakılır) binekten inilir / peri gider ve oyuncuya yazılır.

import (
	"fmt"
	"slices"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

const (
	timedMount = "binek"
	timedComp  = "yardimci"
	// companionSweep: yardımcıların sandık toplaması kaç tick'te bir (10 tick/sn'de 0,5 sn).
	companionSweep = 5
)

func timedKey(kind, id string) string { return kind + ":" + id }

// timedUntil, süreli sahipliğin son aktif anı (yoksa ya da dolmuşsa sıfır).
func (w *World) timedUntil(p *Player, kind, id string, now time.Time) time.Time {
	if p.progress == nil {
		return time.Time{}
	}
	ms, ok := p.progress.Sureli[timedKey(kind, id)]
	if !ok || ms <= now.UnixMilli() {
		return time.Time{}
	}
	return time.UnixMilli(ms)
}

func (w *World) ownsCompanion(p *Player, id string) bool {
	if p.progress == nil || w.data.Binek.CompByKod[id] == nil {
		return false
	}
	return slices.Contains(p.progress.Yardimcilar, id) || !w.timedUntil(p, timedComp, id, time.Now()).IsZero()
}

// grantTimed, giriş ödülünün süreli binek/yardımcısını verir; oyuncuya ne zamana dek kullanabileceğini yazar.
func (w *World) grantTimed(p *Player, tr gamedata.TimedReward, now time.Time) {
	var name string
	var permanent bool
	switch tr.Kind {
	case timedMount:
		m := w.data.Binek.ByKod[tr.ID]
		if m == nil {
			return
		}
		name, permanent = m.Ad, slices.Contains(p.progress.Mounts, tr.ID)
	case timedComp:
		c := w.data.Binek.CompByKod[tr.ID]
		if c == nil {
			return
		}
		name, permanent = c.Ad, slices.Contains(p.progress.Yardimcilar, tr.ID)
	default:
		return
	}
	if permanent {
		w.sendSystem(p, fmt.Sprintf("%s zaten kalıcı olarak sende; %d günlük ödül eklenmedi.", name, tr.Days))
		return
	}
	if p.progress.Sureli == nil {
		p.progress.Sureli = map[string]int64{}
	}
	key := timedKey(tr.Kind, tr.ID)
	until := now.Add(time.Duration(tr.Days) * 24 * time.Hour).UnixMilli()
	p.progress.Sureli[key] = max(p.progress.Sureli[key], until)
	p.mountDirty = true
	where := "Menü → Binek'ten bin"
	if tr.Kind == timedComp {
		where = "Menü → Binek'ten çağır; sandıklarını senin için toplar"
	}
	w.sendSystem(p, fmt.Sprintf("%d günlük %s: %s'e kadar senin. %s.", tr.Days, name,
		time.UnixMilli(p.progress.Sureli[key]).In(istanbul).Format("02.01.2006 15:04"), where))
	w.log.Info("süreli ödül", "oyuncu", p.Name, "tur", tr.Kind, "kod", tr.ID, "gun", tr.Days)
}

// expireTimed, süresi dolan binek/yardımcıyı siler; bindiği binekse indirir, çağrılı periyse gönderir.
func (w *World) expireTimed(p *Player, now time.Time) {
	if p.progress == nil || len(p.progress.Sureli) == 0 {
		return
	}
	nowMs := now.UnixMilli()
	for key, ms := range p.progress.Sureli {
		if ms > nowMs {
			continue
		}
		delete(p.progress.Sureli, key)
		p.mountDirty = true
		var name string
		switch {
		case key == timedKey(timedMount, p.Mount) && !slices.Contains(p.progress.Mounts, p.Mount):
			name = w.data.Binek.ByKod[p.Mount].Ad
			w.dismount(p, now)
		case key == timedKey(timedComp, p.Companion) && !slices.Contains(p.progress.Yardimcilar, p.Companion):
			name = w.data.Binek.CompByKod[p.Companion].Ad
			w.setCompanion(p, "")
		}
		if name == "" {
			for _, m := range w.data.Binek.Order {
				if key == timedKey(timedMount, m.Kod) {
					name = m.Ad
				}
			}
			for _, c := range w.data.Binek.CompOrder {
				if key == timedKey(timedComp, c.Kod) {
					name = c.Ad
				}
			}
		}
		if name == "" {
			continue
		}
		text := fmt.Sprintf("%s: süresi doldu. Günlük giriş ödülünden yeniden alabilirsin.", name)
		if p.conn == nil || !p.ready { // girişte ya da bağlantı kopukken: girince yazılır
			p.pendingNotes = append(p.pendingNotes, text)
		} else {
			w.sendSystem(p, text)
		}
	}
}

// setCompanion, çağrılı yardımcıyı değiştirir (boş: gönder); görenlere yeniden gönderilir.
func (w *World) setCompanion(p *Player, id string) {
	if p.Companion == id {
		return
	}
	p.Companion = id
	if p.progress != nil {
		p.progress.Yardimci = id
	}
	p.lookDirty, p.mountDirty = true, true
}

func (w *World) handleCompanionToggle(p *Player, req *pb.CompanionToggleRequest) {
	now := time.Now()
	id := req.CompanionId
	if now.Before(p.nextCompanion) {
		w.sendError(p, pb.ResultCode_ERR_COOLDOWN, "biraz bekle")
		return
	}
	p.nextCompanion = now.Add(time.Second)
	if id == "" || id == p.Companion {
		w.setCompanion(p, "")
		return
	}
	if !w.ownsCompanion(p, id) {
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "bu yardımcı sende yok")
		return
	}
	w.setCompanion(p, id)
	w.sendSystem(p, w.data.Binek.CompByKod[id].Ad+" yanında. Sandıklarını senin için toplayacak.")
}

// updateCompanions: çağrılı yardımcısı olan oyuncuların yakındaki sandıklarını toplar.
func (w *World) updateCompanions() {
	var owners map[int64]*Player
	for _, p := range w.players {
		if p.Companion == "" || p.Dead || p.char == nil {
			continue
		}
		if owners == nil {
			owners = map[int64]*Player{}
		}
		owners[p.char.ID] = p
	}
	if owners == nil {
		return
	}
	for _, c := range w.chests {
		p := owners[c.ownerChr]
		if p == nil {
			continue
		}
		comp := w.data.Binek.CompByKod[p.Companion]
		if comp == nil || !within(p.X, p.Z, c.X, c.Z, comp.Toplama) {
			continue
		}
		w.companionLoot(p, c, comp)
	}
}

// companionLoot: yardımcı sandığı boşaltır (çantaya sığanı); tek satırda yazar, istemciye perinin uçacağı yeri yollar.
func (w *World) companionLoot(p *Player, c *Chest, comp *gamedata.Companion) {
	gold := c.gold
	var got []gamedata.ItemCount
	if gold > 0 {
		p.gold += gold
		c.gold = 0
		p.stateDirty = true
	}
	full := false
	kept := c.items[:0]
	for _, ic := range c.items {
		n := p.inv.Add(w.data, ic.Item, ic.Count)
		if n > 0 {
			got = append(got, gamedata.ItemCount{Item: ic.Item, Count: n})
			p.invDirty = true
		}
		if ic.Count -= n; ic.Count > 0 {
			full = true
			kept = append(kept, ic)
		}
	}
	c.items = kept
	if gold > 0 || len(got) > 0 {
		w.sendSystem(p, comp.Ad+" topladı: "+describeReward(w.data, gold, got))
		if p.conn != nil {
			msg := &pb.CompanionPickup{ChestId: c.ID, Position: &pb.Vec2{X: c.X, Z: c.Z}, Gold: gold}
			for i, ic := range got {
				msg.Items = append(msg.Items, &pb.ItemStack{Slot: int32(i), ItemId: ic.Item, Count: int32(ic.Count)})
			}
			p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_CompanionPickup{CompanionPickup: msg}})
		}
	}
	if full && !c.compWarned {
		c.compWarned = true
		w.sendError(p, pb.ResultCode_ERR_INVENTORY_FULL, "çantan dolu: "+comp.Ad+" sandıktaki eşyaları alamıyor")
	}
	if c.gold == 0 && len(c.items) == 0 {
		w.removeChest(c)
	} else if p.openChest == c.ID {
		w.sendChest(p, c)
	}
}

func (w *World) companionDefs() []*pb.CompanionDef {
	var out []*pb.CompanionDef
	for _, c := range w.data.Binek.CompOrder {
		out = append(out, &pb.CompanionDef{Id: c.Kod, Name: c.Ad, Model: c.Model, Color: c.Renk,
			Description: c.Aciklama, PickupRange: c.Toplama})
	}
	return out
}

func timedRewardsPB(trs []gamedata.TimedReward) []*pb.TimedReward {
	var out []*pb.TimedReward
	for _, t := range trs {
		out = append(out, &pb.TimedReward{Kind: t.Kind, Id: t.ID, Days: int32(t.Days)})
	}
	return out
}
