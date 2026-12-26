package game

// Yardımcılar (peri) ve süreli binekler (veri: binekler.yaml → yardimcilar, gorevler.yaml → giris_odulu).
//
// - Günlük giriş ödülü kısa bir binek ve peri denemesi verebilir ("binek: at 2", "yardimci: peri 2"). Süreli
//   sahiplik Progress.Sureli'de "binek:at" / "yardimci:peri" → son aktif an (Unix ms) olarak durur. Deneme karakter
//   başına bir kezdir (Progress.Denenen): seri başa dönse ya da gün kaçırılsa da yeniden verilmez, çünkü binek ve
//   peri mağazada satılacak ürünlerdir.
// - Yardımcı binek gibi çağrılır (Menü → Binek ya da yetenek yuvası), aynı tuşla gönderilir. Çağrılıyken oyuncunun
//   yanında uçar ve sahibinin toplama_mesafesi içindeki sandıklarını kendiliğinden toplar (Gold + eşya; çanta doluysa
//   eşyalar sandıkta kalır). Çağrılı yardımcı kaydedilir: oyundan çıkıp girince yine yanındadır.
// - Süre dolunca (dakikada bir ve girişte bakılır) binekten inilir / peri gider ve oyuncuya yazılır.

import (
	"fmt"
	"slices"
	"strings"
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

// eskiKaliciGun: kalıcı binek kalkmadan önce (0.301.0) öğrenilmiş olanların kaç güne döndüğü.
const eskiKaliciGun = 30

// surelendir: eski kayıttaki kalıcı binek ve yardımcıları süreliye çevirir (Yavuz kararı 26.12.2026: oyunda kalıcı binek yok).
func (pr *Progress) surelendir(now time.Time) {
	add := func(kind string, ids []string) {
		for _, id := range ids {
			pr.startTimed(kind, id, eskiKaliciGun, now)
		}
	}
	add(timedMount, pr.EskiBinekler)
	add(timedComp, pr.EskiYardimcilar)
	pr.EskiBinekler, pr.EskiYardimcilar = nil, nil
}

// startTimed: süreli binek/yardımcının süresini şimdi başlatır, zaten işliyorsa üstüne ekler. Bitiş anını döndürür (Unix ms).
func (pr *Progress) startTimed(kind, id string, days int, now time.Time) int64 {
	if pr.Sureli == nil {
		pr.Sureli = map[string]int64{}
	}
	key := timedKey(kind, id)
	pr.Sureli[key] = max(pr.Sureli[key], now.UnixMilli()) + int64(days)*24*time.Hour.Milliseconds()
	if kind == timedMount && !slices.Contains(pr.Binildi, id) {
		pr.Binildi = append(pr.Binildi, id)
	}
	return pr.Sureli[key]
}

// timedName: süreli ürünün adı. ok false: böyle bir binek/yardımcı yok.
func (w *World) timedName(tr gamedata.TimedReward) (name string, ok bool) {
	if m := w.data.Binek.ByKod[tr.ID]; tr.Kind == timedMount && m != nil {
		return m.Ad, true
	}
	if c := w.data.Binek.CompByKod[tr.ID]; tr.Kind == timedComp && c != nil {
		return c.Ad, true
	}
	return "", false
}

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
	return w.data.Binek.CompByKod[id] != nil && !w.timedUntil(p, timedComp, id, time.Now()).IsZero()
}

// trialUsed: bu binek/yardımcının denemesi verilmiş mi (deneme kuralından önce alınmış, hâlâ süren ödül de sayılır).
func (w *World) trialUsed(p *Player, tr gamedata.TimedReward, now time.Time) bool {
	_, used := p.progress.Denenen[timedKey(tr.Kind, tr.ID)]
	return used || !w.timedUntil(p, tr.Kind, tr.ID, now).IsZero()
}

func (p *Player) markTrial(key, day string) {
	if p.progress.Denenen == nil {
		p.progress.Denenen = map[string]string{}
	}
	p.progress.Denenen[key] = day
}

// shownTrials, giriş ödülü kartında görünecek denemeler: kullanılmamış olanlar ve bugün bu günün ödülüyle alınanlar.
func (w *World) shownTrials(p *Player, d gamedata.LoginDay, now time.Time) []gamedata.TimedReward {
	today := w.gameDay(now)
	claimedToday := p.progress.LoginDate == today && p.progress.LoginDay == d.Gun
	var out []gamedata.TimedReward
	for _, tr := range d.Timed {
		if !w.trialUsed(p, tr, now) || (claimedToday && p.progress.Denenen[timedKey(tr.Kind, tr.ID)] == today) {
			out = append(out, tr)
		}
	}
	return out
}

// grantTimed, giriş ödülünün süreli binek/yardımcısını verir; oyuncuya ne zamana dek kullanabileceğini yazar.
func (w *World) grantTimed(p *Player, tr gamedata.TimedReward, now time.Time) {
	name, ok := w.timedName(tr)
	if !ok {
		return
	}
	if p.progress.Sureli == nil {
		p.progress.Sureli = map[string]int64{}
	}
	key := timedKey(tr.Kind, tr.ID)
	until := now.Add(time.Duration(tr.Days) * 24 * time.Hour).UnixMilli()
	p.progress.Sureli[key] = max(p.progress.Sureli[key], until)
	p.markTrial(key, w.gameDay(now))
	p.mountDirty = true
	where := "Menü → Binek'ten bin"
	if tr.Kind == timedComp {
		where = "Menü → Binek'ten çağır; sandıklarını senin için toplar"
	}
	w.sendSystem(p, fmt.Sprintf("%d günlük %s denemesi: %s'e kadar senin. %s.", tr.Days, name,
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
		if _, ok := p.progress.Denenen[key]; !ok { // deneme kuralından önce alınmış
			p.markTrial(key, "")
			p.rewardsDirty = true
		}
		p.mountDirty = true
		var name string
		switch {
		case key == timedKey(timedMount, p.Mount):
			name = w.data.Binek.ByKod[p.Mount].Ad
			w.dismount(p, now)
		case key == timedKey(timedComp, p.Companion):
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
		text := name + ": süresi doldu."
		if w.storeOpen(p) && w.data.Shop.Sells(key) {
			text += " Menü → Mağaza'dan yeniden alabilirsin."
		}
		if strings.HasPrefix(key, timedMount+":") {
			text += " Kutulardan da çıkar."
		}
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
