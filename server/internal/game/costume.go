package game

// Süreli kostüm seti (veri: kostumler.yaml; Yavuz isteği 23.12.2026, Knight Online'daki Valkyrie seti gibi).
//
// Çantadaki kostüm eşyası takılırken oyuncu tek bonus seçer; eşya harcanır, parça karaktere süreli yazılır
// (Progress.Kostum: yer → parça). Kostüm gerçek zırhın üstüne giyilir, ayrı iki yuvası vardır (InventoryState.costumes).
// Görünüşü EntityInfo.gear'de EQUIP_COSTUME_* yuvalarıyla gider; gizlenen kostümün bonusu yine çalışır.
// Oyuncu kostümü istediği an çıkarıp çantasına koyar (handleCostumeRemove): baştan seçtiği bonus ve son aktif an eşyada
// kalır (Slot.Bonus, Slot.Until), süre işlemeye devam eder; yeniden giyerken bonus sorulmaz (Yavuz kararı 23.12.2026).
// Süre dakikada bir ve girişte denetlenir (expireCostumes): üstünde, çantada ve bankada.

import (
	"fmt"
	"math"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// CostumeOwn: karakterin üstündeki bir kostüm parçası.
type CostumeOwn struct {
	Item   string `json:"esya"`
	Bonus  string `json:"bonus"`
	Until  int64  `json:"bitis"` // son aktif an (Unix ms)
	Hidden bool   `json:"gizli,omitempty"`
}

// costumePlaces: kostüm yerleri ve görünüş yuvaları (gönderilen sırayla).
var costumePlaces = []struct {
	place string
	slot  pb.EquipSlot
}{
	{gamedata.CostumeHead, pb.EquipSlot_EQUIP_COSTUME_HELMET},
	{gamedata.CostumeBody, pb.EquipSlot_EQUIP_COSTUME_ARMOR},
}

// costumeOf: yerdeki süresi dolmamış kostüm ve verisi (yoksa nil).
func (w *World) costumeOf(p *Player, place string, now time.Time) (*CostumeOwn, *gamedata.CostumeItem) {
	if p.progress == nil {
		return nil, nil
	}
	o := p.progress.Kostum[place]
	if o == nil || o.Until <= now.UnixMilli() {
		return nil, nil
	}
	ci := w.data.Costume.ByItem[o.Item]
	if ci == nil {
		return nil, nil
	}
	return o, ci
}

// addCostumeMods, giyilen kostümlerin seçilen bonuslarını dövüş değerlerinin girdisine ekler.
func (w *World) addCostumeMods(p *Player, mods *statMods, now time.Time) {
	for _, cp := range costumePlaces {
		o, ci := w.costumeOf(p, cp.place, now)
		if o == nil {
			continue
		}
		switch o.Bonus {
		case gamedata.CostumeHP:
			mods.hpAdd += ci.Piece.Can
		case gamedata.CostumeArmor:
			mods.armorAdd += ci.Piece.Defans
		case gamedata.CostumeAttack:
			mods.atkRate += ci.Piece.Atak
		}
	}
}

// costumeLook: görünen kostümler (gizlenenler hariç), görünüş listesine eklenmek üzere.
func (w *World) costumeLook(p *Player, now time.Time) []*pb.EquippedItem {
	var out []*pb.EquippedItem
	for _, cp := range costumePlaces {
		if o, _ := w.costumeOf(p, cp.place, now); o != nil && !o.Hidden {
			out = append(out, &pb.EquippedItem{Slot: cp.slot, ItemId: o.Item})
		}
	}
	return out
}

func (w *World) inventoryMsg(p *Player, now time.Time) *pb.Envelope {
	st := p.inv.toPB()
	for _, cp := range costumePlaces {
		if o, _ := w.costumeOf(p, cp.place, now); o != nil {
			st.Costumes = append(st.Costumes, &pb.CostumeState{Slot: cp.slot, ItemId: o.Item, Bonus: o.Bonus,
				ExpiresMs: o.Until, Hidden: o.Hidden})
		}
	}
	return &pb.Envelope{Payload: &pb.Envelope_Inventory{Inventory: st}}
}

// useCostume: çantadaki kostüm eşyası takıldı. bonus: oyuncunun seçtiği bonus; parça zaten üstündeyse bakılmaz.
func (w *World) useCostume(p *Player, slot int, it *gamedata.Item, bonus string) {
	ci := w.data.Costume.ByItem[it.Kod]
	if ci == nil || p.progress == nil {
		return
	}
	if p.Dead {
		w.sendError(p, pb.ResultCode_ERR_DEAD, "ölüyken kostüm takılamaz")
		return
	}
	now := time.Now()
	if p.inv.Slots[slot].Until > 0 {
		w.wearStoredCostume(p, slot, ci, now)
		return
	}
	add := time.Duration(ci.Gun) * 24 * time.Hour
	cur, _ := w.costumeOf(p, ci.Piece.Yer, now)
	var text string
	if cur != nil {
		if w.data.Costume.ByItem[cur.Item].Piece != ci.Piece {
			w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "önce üstündeki kostümü çıkar")
			return
		}
		cur.Until = time.UnixMilli(cur.Until).Add(add).UnixMilli()
		text = fmt.Sprintf("%s süresi %d gün uzadı", costumeName(ci.Piece), ci.Gun)
	} else {
		if !gamedata.ValidCostumeBonus(bonus) {
			w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "önce bir bonus seç (oyunun güncel değilse güncelle)")
			return
		}
		if p.progress.Kostum == nil {
			p.progress.Kostum = map[string]*CostumeOwn{}
		}
		cur = &CostumeOwn{Item: it.Kod, Bonus: bonus, Until: now.Add(add).UnixMilli()}
		p.progress.Kostum[ci.Piece.Yer] = cur
		text = costumeName(ci.Piece) + " takıldı"
	}
	p.inv.Take(slot, 1)
	p.invDirty = true
	w.buffStatsChanged(p) // azami can artarsa can da artar; görünüş de burada yenilenir
	w.sendSystem(p, fmt.Sprintf("%s. Son aktif: %s.", text, time.UnixMilli(cur.Until).In(istanbul).Format("02.01.2006 15:04")))
	w.log.Info("kostüm", "oyuncu", p.Name, "esya", it.Kod, "bonus", cur.Bonus, "bitis", cur.Until)
	w.saveAsync(p)
}

// wearStoredCostume: çıkarılmış kostüm yeniden giyildi; bonusu ve bitişi eskisi gibi. Üstünde aynı yerin kostümü varsa
// onunla yer değiştirir. Tak çıkar can doldurmasın diye can artmaz (buffStatsChanged değil recalc).
func (w *World) wearStoredCostume(p *Player, slot int, ci *gamedata.CostumeItem, now time.Time) {
	s := p.inv.Slots[slot]
	if s.Until <= now.UnixMilli() {
		w.expireCostumes(p, now)
		return
	}
	cur, _ := w.costumeOf(p, ci.Piece.Yer, now)
	p.inv.Slots[slot] = Slot{}
	if cur != nil {
		p.inv.Slots[slot] = cur.slot()
	}
	if p.progress.Kostum == nil {
		p.progress.Kostum = map[string]*CostumeOwn{}
	}
	p.progress.Kostum[ci.Piece.Yer] = &CostumeOwn{Item: s.ID, Bonus: s.Bonus, Until: s.Until}
	w.costumeMoved(p)
}

// slot: kostümün çantadaki hâli.
func (o *CostumeOwn) slot() Slot { return Slot{ID: o.Item, Count: 1, Bonus: o.Bonus, Until: o.Until} }

func (w *World) costumeMoved(p *Player) {
	p.invDirty = true
	p.stateDirty = true
	w.recalc(p)
	w.saveAsync(p)
}

// handleCostumeRemove: kostümü çıkarıp çantaya koyar.
func (w *World) handleCostumeRemove(p *Player, req *pb.CostumeRemoveRequest) {
	for _, cp := range costumePlaces {
		if cp.slot != req.Slot {
			continue
		}
		o, _ := w.costumeOf(p, cp.place, time.Now())
		if o == nil {
			return
		}
		free := p.inv.FreeSlot()
		if free < 0 {
			w.sendError(p, pb.ResultCode_ERR_INVENTORY_FULL, "envanterin dolu")
			return
		}
		p.inv.Slots[free] = o.slot()
		delete(p.progress.Kostum, cp.place)
		w.costumeMoved(p)
	}
}

func costumeName(c *gamedata.CostumePiece) string {
	if c.Yer == gamedata.CostumeHead {
		return c.Set + " Kaskı"
	}
	return c.Set + " Zırhı"
}

// handleCostumeHide: kostümü gizle ya da göster (bonus değişmez).
func (w *World) handleCostumeHide(p *Player, req *pb.CostumeHideRequest) {
	for _, cp := range costumePlaces {
		if cp.slot != req.Slot {
			continue
		}
		if o, _ := w.costumeOf(p, cp.place, time.Now()); o != nil && o.Hidden != req.Hidden {
			o.Hidden = req.Hidden
			p.invDirty = true
			w.recalc(p)
		}
	}
}

// expireCostumes, süresi dolan (ya da veriden kalkan) kostümleri kaldırır: üstünden, çantasından ve bankasından.
func (w *World) expireCostumes(p *Player, now time.Time) {
	if p.progress == nil {
		return
	}
	changed := false
	note := func(id string) {
		ci := w.data.Costume.ByItem[id]
		if ci == nil {
			return
		}
		text := costumeName(ci.Piece) + ": süresi doldu, bonusu kalktı."
		if p.conn == nil || !p.ready { // girişte ya da bağlantı kopukken: girince yazılır
			p.pendingNotes = append(p.pendingNotes, text)
		} else {
			w.sendSystem(p, text)
		}
	}
	for place, o := range p.progress.Kostum {
		if o != nil && o.Until > now.UnixMilli() {
			continue
		}
		delete(p.progress.Kostum, place)
		changed = true
		if o != nil {
			note(o.Item)
		}
	}
	dropExpired := func(inv *Inventory) bool {
		dropped := false
		for i, s := range inv.Slots {
			if s.Until > 0 && s.Until <= now.UnixMilli() {
				inv.Slots[i] = Slot{}
				dropped = true
				note(s.ID)
			}
		}
		return dropped
	}
	if dropExpired(p.inv) {
		p.invDirty = true
	}
	if p.char != nil {
		if b := w.banks[p.char.AccountID]; b != nil && dropExpired(b) {
			w.bankChanged(p, b)
		}
	}
	if changed {
		p.invDirty = true
		w.recalc(p)
	}
}

func costumeDef(d *gamedata.Data, it *gamedata.Item) *pb.CostumeDef {
	ci := d.Costume.ByItem[it.Kod]
	if ci == nil {
		return nil
	}
	slot := pb.EquipSlot_EQUIP_COSTUME_ARMOR
	if ci.Piece.Yer == gamedata.CostumeHead {
		slot = pb.EquipSlot_EQUIP_COSTUME_HELMET
	}
	return &pb.CostumeDef{Slot: slot, Days: int32(ci.Gun), Hp: ci.Piece.Can, Armor: ci.Piece.Defans,
		AttackPermille: int32(math.Round(ci.Piece.Atak * 1000))}
}

// boundMsg: karaktere bağlı eşya takasa, pazara ya da postaya konunca.
const boundMsg = "Bu eşya karakterine bağlı: takas edilemez, satılamaz, postalanamaz."

// bound: eşya karakterden çıkamaz mı. Süresi başlamış kostüm, eşyası bağlı olmasa da bağlıdır (el değiştirirse süresi sıfırlanırdı).
func (w *World) bound(s Slot) bool {
	it := w.data.Items[s.ID]
	return s.Until > 0 || it != nil && it.Bagli
}
