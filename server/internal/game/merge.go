package game

import (
	"fmt"
	"math"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// Takı birleştirme (Demirci; birlestirme.yaml, Yavuz isteği 18.12.2026): çantadaki aynı kodlu ve aynı artılı
// nadir ya da unique takılar + 1 Accessory Scroll bir üst artılı takı olur. Başarı %100, takı yanmaz.

func mergeResp(r pb.ResultCode, msg string) *pb.Envelope {
	return &pb.Envelope{Payload: &pb.Envelope_MergeResp{MergeResp: &pb.MergeResponse{Result: r, Message: msg}}}
}

// itemSellPrice: NPC'ye satış fiyatı. Birleştirilmiş (artılı) takıda değer × satis_carpani^artı × satış oranı;
// diğer eşyalarda artı fiyatı değiştirmez.
func itemSellPrice(d *gamedata.Data, it *gamedata.Item, plus int) int64 {
	v := it.Fiyat
	if plus > 0 && d.Mergeable(it) {
		for range plus {
			v *= d.Merge.SatisCarpani
		}
	}
	return int64(math.Floor(float64(v) * d.Genel.Envanter.NPCSatisOrani))
}

// mergeCheck: birleştirme isteğini denetler; geçerliyse takı, artısı ve Scroll'un yuvası döner.
func (w *World) mergeCheck(p *Player, slots []int32) (it *gamedata.Item, plus, scroll int, code pb.ResultCode, msg string) {
	d := w.data
	m := &d.Merge
	if len(slots) != m.Adet {
		return nil, 0, -1, pb.ResultCode_ERR_BAD_REQUEST, fmt.Sprintf("birleştirmek için %d takı gerekli", m.Adet)
	}
	seen := map[int]bool{}
	for k, s32 := range slots {
		s := int(s32)
		if s < 0 || s >= len(p.inv.Slots) || p.inv.Slots[s].ID == "" || seen[s] {
			return nil, 0, -1, pb.ResultCode_ERR_BAD_REQUEST, "takılar çantada olmalı (giyili takı birleşmez)"
		}
		seen[s] = true
		sl := p.inv.Slots[s]
		cur := d.Items[sl.ID]
		if sl.Lock {
			return nil, 0, -1, pb.ResultCode_ERR_BAD_REQUEST, lockMsg
		}
		if k == 0 {
			it, plus = cur, sl.Plus
			if !d.Mergeable(it) {
				return nil, 0, -1, pb.ResultCode_ERR_BAD_REQUEST, it.Ad + " birleştirilemez (yalnız nadir ve unique takılar)"
			}
			continue
		}
		if sl.ID != it.Kod || sl.Plus != plus {
			return nil, 0, -1, pb.ResultCode_ERR_BAD_REQUEST, "yalnız aynı takının aynı artılıları birleşir"
		}
	}
	if mx := d.MergeMax(it); plus >= mx {
		return nil, 0, -1, pb.ResultCode_ERR_LIMIT_REACHED, fmt.Sprintf("%s en fazla +%d olur", it.Ad, mx)
	}
	if scroll = scrollSlot(p.inv, m.Parsomen); scroll < 0 {
		return nil, 0, -1, pb.ResultCode_ERR_MISSING_ITEM, d.Items[m.Parsomen].Ad + " gerekli"
	}
	return it, plus, scroll, pb.ResultCode_OK, ""
}

func (w *World) handleMerge(p *Player, seq uint32, req *pb.MergeRequest) {
	fail := func(r pb.ResultCode, msg string) { w.marketResp(p, seq, mergeResp(r, msg)) }
	if p.Dead {
		fail(pb.ResultCode_ERR_DEAD, "ölüyken birleştirme yapılamaz")
		return
	}
	if !w.nearNPC(p, w.data.Genel.Sehir.Demirci) {
		fail(pb.ResultCode_ERR_OUT_OF_RANGE, "demirciye yaklaş")
		return
	}
	it, plus, ss, code, msg := w.mergeCheck(p, req.Slots)
	if code != pb.ResultCode_OK {
		fail(code, msg)
		return
	}
	target := plus + 1
	fee := UpgradeFee(w.data, it, target)
	if p.gold < fee {
		fail(pb.ResultCode_ERR_NOT_ENOUGH_GOLD, fmt.Sprintf("yeterli Gold yok (ücret %d)", fee))
		return
	}
	// Scroll, Gold ve takılar harcanır; ilk takının yuvasına bir üst artılısı gelir.
	p.inv.Take(ss, 1)
	p.gold -= fee
	for _, s := range req.Slots[1:] {
		p.inv.Slots[s] = Slot{}
	}
	out := int(req.Slots[0])
	p.inv.Slots[out] = Slot{ID: it.Kod, Count: 1, Plus: target}
	p.invDirty, p.stateDirty = true, true
	resp := &pb.MergeResponse{Result: pb.ResultCode_OK, Slot: int32(out), ItemId: it.Kod, Plus: int32(target),
		Message: fmt.Sprintf("Başarılı! %s oldu", plusName(it.Ad, target))}
	if it.Unique && w.data.Merge.UniqueDuyuruArtisi > 0 && target >= w.data.Merge.UniqueDuyuruArtisi {
		text, kod := fmt.Sprintf("%s, %s takısını birleştirdi!", p.Name, plusName(it.Ad, target)), it.Kod
		w.after(upgradeRevealDelay, func() { w.announceItem(text, kod) })
	}
	w.log.Info("birleştirme", "oyuncu", p.Name, "esya", it.Kod, "hedef", target, "ucret", fee)
	w.saveAsync(p)
	w.marketResp(p, seq, &pb.Envelope{Payload: &pb.Envelope_MergeResp{MergeResp: resp}})
}
