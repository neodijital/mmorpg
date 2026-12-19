package game

import (
	"fmt"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// Tamir (genel.yaml → tamir; Yavuz kararı 19.12.2026). Giyilen silah ve zırhlar (yükseltilebilen türler: silah, zırh,
// kask, eldiven, çizme) ödül alınan her canavar kesiminde ve canavara ölünce aşınır. Aşınma on bindedir
// (0 sağlam, gamedata.MaxWear kırık) ve eşyayla birlikte taşınır (çantaya inince de kalır). Kırık eşyanın saldırısı
// ve zırhı sayılmaz. Aşınmış eşya pazara, takasa, postaya ve bankaya konamaz; Tüccar'a satılabilir.
// Demirci'nin yanında hepsi birden tamir edilir.

// wearMsg: aşınmış eşya oyuncudan çıkarken gösterilen uyarı.
const wearMsg = "Aşınmış eşya verilemez; önce Demirci'de tamir ettir."

// wears: bu eşya aşınır mı (tamir açık ve tür yükseltilebilen türlerden)?
func (w *World) wears(it *gamedata.Item) bool {
	return w.data.Genel.Tamir.Acik && it != nil && w.data.Upgradable(it)
}

// wearGear: p'nin giydiği aşınan eşyalara amount (on binde) aşınma ekler. Uyarı eşiğini ya da kırılmayı ilk geçişte
// oyuncuya bildirir. Test botları ve düello maçı aşınmaz.
func (w *World) wearGear(p *Player, amount int) {
	if amount <= 0 || p == nil || p.inv == nil || p.bot != nil || p.duel != nil || !w.data.Genel.Tamir.Acik {
		return
	}
	warn := w.data.Genel.Tamir.UyariEsigi
	broke, warned := "", false
	for slot := 1; slot < len(p.inv.Equip); slot++ {
		it := w.data.Items[p.inv.Equip[slot]]
		if !w.wears(it) {
			continue
		}
		old := p.inv.EquipWear[slot]
		if old >= gamedata.MaxWear {
			continue
		}
		now := min(old+amount, gamedata.MaxWear)
		p.inv.EquipWear[slot] = now
		p.invDirty = true
		switch {
		case now >= gamedata.MaxWear:
			broke = it.Ad
		case warn > 0 && old < warn && now >= warn:
			warned = true
		}
	}
	if broke != "" {
		w.recalc(p) // kırık eşyanın saldırısı/zırhı düşer
		w.sendSystem(p, fmt.Sprintf("%s kırıldı! Saldırısı ve zırhı sayılmıyor; Demirci'de tamir ettir.", broke))
	} else if warned {
		w.sendSystem(p, "Eşyaların çok aşındı. Kırılmadan Demirci'de tamir ettir.")
	}
}

// repairQuote: giyilen ve çantadaki bütün aşınmış eşyaların toplam tamir ücreti ve sayısı.
func (w *World) repairQuote(p *Player) (cost int64, n int) {
	t := w.data.Genel.Tamir
	for slot := 1; slot < len(p.inv.Equip); slot++ {
		if wr := p.inv.EquipWear[slot]; wr > 0 && p.inv.Equip[slot] != "" {
			cost += t.RepairFee(w.data.Items[p.inv.Equip[slot]], p.inv.EquipPlus[slot], wr)
			n++
		}
	}
	for _, s := range p.inv.Slots {
		if s.ID != "" && s.Wear > 0 {
			cost += t.RepairFee(w.data.Items[s.ID], s.Plus, s.Wear)
			n++
		}
	}
	return cost, n
}

func repairResp(r pb.ResultCode, msg string) *pb.Envelope {
	return &pb.Envelope{Payload: &pb.Envelope_RepairResp{RepairResp: &pb.RepairResponse{Result: r, Message: msg}}}
}

// handleRepair: Demirci'nin yanında bütün aşınmış eşyalar tamir edilir; Gold yetmiyorsa hiçbiri edilmez.
func (w *World) handleRepair(p *Player, seq uint32) {
	fail := func(r pb.ResultCode, msg string) { w.marketResp(p, seq, repairResp(r, msg)) }
	switch {
	case !w.data.Genel.Tamir.Acik:
		fail(pb.ResultCode_ERR_BAD_REQUEST, "tamir kapalı")
		return
	case p.Dead:
		fail(pb.ResultCode_ERR_DEAD, "ölüyken tamir yapılamaz")
		return
	case !w.nearNPC(p, w.data.Genel.Sehir.Demirci):
		fail(pb.ResultCode_ERR_OUT_OF_RANGE, "demirciye yaklaş")
		return
	}
	cost, n := w.repairQuote(p)
	if n == 0 {
		fail(pb.ResultCode_ERR_BAD_REQUEST, "tamir edilecek eşya yok")
		return
	}
	if p.gold < cost {
		fail(pb.ResultCode_ERR_NOT_ENOUGH_GOLD, fmt.Sprintf("tamir için %d Gold gerekli", cost))
		return
	}
	p.gold -= cost
	for slot := range p.inv.EquipWear {
		p.inv.EquipWear[slot] = 0
	}
	for i := range p.inv.Slots {
		p.inv.Slots[i].Wear = 0
	}
	p.invDirty, p.stateDirty = true, true
	w.recalc(p)
	w.saveAsync(p)
	msg := fmt.Sprintf("%d eşya tamir edildi (-%d Gold)", n, cost)
	w.marketResp(p, seq, &pb.Envelope{Payload: &pb.Envelope_RepairResp{RepairResp: &pb.RepairResponse{
		Result: pb.ResultCode_OK, Message: msg, Cost: cost, Repaired: int32(n)}}})
}
