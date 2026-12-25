package game

import (
	"fmt"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// Yanlışlıkla kayba karşı iki önlem:
//   - Eşya kilidi: oyuncunun kilitlediği silah, zırh ya da takı satılmaz, silinmez, verilmez, Demirci'ye konmaz.
//     Kilit takarken, çıkarırken ve bankaya koyarken eşyayla gider.
//   - Geri alma: tüccara satılan son eşyalar aynı Gold'a, çöp kutusunda silinenler satış fiyatının 10 katına (Yavuz
//     kararı 25.12.2026) tüccardan geri alınır. Liste yalnız bellektedir, oyundan çıkınca biter;
//     eşya ve Gold aynı karakterin kaydında olduğu için sunucu kapansa da ikisi birlikte eski hâline döner.

const (
	lockMsg     = "Bu eşya kilitli. Önce çantanda kilidini aç."
	soldListMax = 12 // satılan ve silinen ayrı ayrı sayılır: toplu satış silineni listeden düşürmez

	// İstemci silme onayında bu iki sayıyı yazar (InventoryWindow.AskDelete); değişirlerse orası da değişir.
	deletedPriceMul = 10
	// Tüccarın almadığı eşyanın (SC, kutu, mühür, kostüm, Yüce Parşömen) satış fiyatı yoktur: tanesi bu ücrete döner.
	deletedNoPrice = 100_000
)

type soldItem struct {
	id      int64
	slot    Slot
	price   int64
	deleted bool // satılmadı, silindi
}

func (w *World) handleItemLock(p *Player, req *pb.ItemLockRequest) {
	if es := req.Equip; es != pb.EquipSlot_EQUIP_NONE {
		if es < 0 || int(es) >= len(p.inv.Equip) || p.inv.Equip[es] == "" {
			return
		}
		p.inv.EquipLock[es] = req.Locked
		p.invDirty = true
		return
	}
	i := int(req.Slot)
	if i < 0 || i >= len(p.inv.Slots) || p.inv.Slots[i].ID == "" {
		return
	}
	s := &p.inv.Slots[i]
	it := w.data.Items[s.ID]
	if it == nil || it.Slot == pb.EquipSlot_EQUIP_NONE {
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "Yalnız silah, zırh ve takı kilitlenir.")
		return
	}
	if tr := w.tradeOf(p); tr != nil && req.Locked {
		for _, o := range tr.offers[tr.side(p.char.ID)] {
			if o.slot == i {
				w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "Takasa koyduğun eşya kilitlenemez.")
				return
			}
		}
	}
	s.Lock = req.Locked
	p.invDirty = true
}

func (w *World) rememberSold(p *Player, s Slot, price int64) {
	w.remember(p, soldItem{slot: s, price: price})
}

// rememberDeleted, silinen eşyayı geri alınabilsin diye saklar ve geri alma ücretini döndürür.
func (w *World) rememberDeleted(p *Player, s Slot) int64 {
	unit := int64(deletedNoPrice)
	if v := itemSellPrice(w.data, w.data.Items[s.ID], s.Plus); v > 0 {
		unit = v * deletedPriceMul
	}
	price := unit * int64(s.Count)
	w.remember(p, soldItem{slot: s, price: price, deleted: true})
	return price
}

func (w *World) remember(p *Player, x soldItem) {
	p.soldID++
	x.id = p.soldID
	p.sold = append(p.sold, x)
	n, oldest := 0, -1
	for i, y := range p.sold {
		if y.deleted == x.deleted {
			if n++; oldest < 0 {
				oldest = i
			}
		}
	}
	if n > soldListMax {
		p.sold = append(p.sold[:oldest:oldest], p.sold[oldest+1:]...)
	}
	w.sendSold(p)
}

func (w *World) sendSold(p *Player) {
	if p.conn == nil {
		return
	}
	msg := &pb.SoldList{}
	for i := len(p.sold) - 1; i >= 0; i-- {
		x := p.sold[i]
		msg.Items = append(msg.Items, &pb.SoldItem{Id: x.id, Price: x.price, Deleted: x.deleted,
			Item: &pb.ItemStack{ItemId: x.slot.ID, Count: int32(x.slot.Count), Plus: int32(x.slot.Plus), Wear: int32(x.slot.Wear)}})
	}
	p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_SoldList{SoldList: msg}})
}

func (w *World) handleShopBuyback(p *Player, req *pb.ShopBuybackRequest) {
	i := -1
	for k, x := range p.sold {
		if x.id == req.Id {
			i = k
		}
	}
	if i < 0 {
		w.sendError(p, pb.ResultCode_ERR_NOT_FOUND, "Bu eşya artık geri alınamıyor.")
		w.sendSold(p)
		return
	}
	x := p.sold[i]
	switch {
	case w.nearShop(p) == nil:
		w.sendError(p, pb.ResultCode_ERR_OUT_OF_RANGE, "tüccara yaklaş")
		return
	case p.gold < x.price:
		w.sendError(p, pb.ResultCode_ERR_NOT_ENOUGH_GOLD, "yeterli Gold yok")
		return
	}
	it := w.data.Items[x.slot.ID]
	if it.Yigin > 1 && x.slot.Plus == 0 {
		if !p.inv.Space(w.data, []gamedata.ItemCount{{Item: it.Kod, Count: x.slot.Count}}) {
			w.sendError(p, pb.ResultCode_ERR_INVENTORY_FULL, "envanterinde yer yok")
			return
		}
		p.inv.Add(w.data, it.Kod, x.slot.Count)
	} else {
		free := p.inv.FreeSlot() // artısı, aşınması ve bonusu aynen dönsün
		if free < 0 {
			w.sendError(p, pb.ResultCode_ERR_INVENTORY_FULL, "envanterinde yer yok")
			return
		}
		p.inv.Slots[free] = x.slot
	}
	p.sold = append(p.sold[:i:i], p.sold[i+1:]...)
	p.gold -= x.price
	p.invDirty, p.stateDirty = true, true
	w.sendSold(p)
	w.sendSystem(p, fmt.Sprintf("%d × %s geri aldın (−%s Gold)", x.slot.Count, plusName(it.Ad, x.slot.Plus), groupDigits(x.price)))
}
