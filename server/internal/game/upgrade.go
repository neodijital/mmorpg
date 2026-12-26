package game

import (
	"fmt"
	"math"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// Eşya yükseltme (Demirci). Kurgu belgesi "10.4 Eşya yükseltme".

func upgradeResp(r pb.ResultCode, msg string) *pb.Envelope {
	return &pb.Envelope{Payload: &pb.Envelope_UpgradeResp{UpgradeResp: &pb.UpgradeResponse{Result: r, Message: msg}}}
}

// UpgradeFee, eşyayı target artısına çıkarmanın Gold ücreti.
func UpgradeFee(d *gamedata.Data, it *gamedata.Item, target int) int64 {
	return int64(math.Round(float64(it.Fiyat) * d.Upgrade.UcretOrani * float64(target)))
}

// scrollSlot, parşömenin durduğu ilk yuva (yoksa -1).
func scrollSlot(inv *Inventory, id string) int {
	for i, s := range inv.Slots {
		if s.ID == id && s.Count > 0 {
			return i
		}
	}
	return -1
}

func (w *World) handleUpgrade(p *Player, seq uint32, req *pb.UpgradeRequest) {
	u := w.data.Upgrade
	slot := int(req.Slot)
	fail := func(r pb.ResultCode, msg string) { w.marketResp(p, seq, upgradeResp(r, msg)) }
	if p.Dead {
		fail(pb.ResultCode_ERR_DEAD, "ölüyken yükseltme yapılamaz")
		return
	}
	if !w.nearNPC(p, w.data.Genel.Sehir.Demirci) {
		fail(pb.ResultCode_ERR_OUT_OF_RANGE, "demirciye yaklaş")
		return
	}
	if slot < 0 || slot >= len(p.inv.Slots) || p.inv.Slots[slot].ID == "" {
		fail(pb.ResultCode_ERR_BAD_REQUEST, "çantada böyle bir eşya yok")
		return
	}
	s := &p.inv.Slots[slot]
	it := w.data.Items[s.ID]
	if s.Lock {
		fail(pb.ResultCode_ERR_BAD_REQUEST, lockMsg)
		return
	}
	if !w.data.Upgradable(it) {
		fail(pb.ResultCode_ERR_BAD_REQUEST, it.Ad+" yükseltilemez")
		return
	}
	if s.Plus >= u.EnYuksek {
		fail(pb.ResultCode_ERR_LIMIT_REACHED, fmt.Sprintf("%s zaten +%d", it.Ad, s.Plus))
		return
	}
	target := s.Plus + 1
	scroll := w.data.ScrollFor(it, target)
	ss := -1
	if scroll != nil {
		ss = scrollSlot(p.inv, scroll.Kod)
	}
	if ss < 0 {
		name := "Scroll"
		if scroll != nil {
			name = scroll.Ad
		}
		fail(pb.ResultCode_ERR_MISSING_ITEM, fmt.Sprintf("+%d için %s gerekli", target, name))
		return
	}
	// Koruma Tılsımı (kurgu 10.7): yalnız yanma basamaklarında işe yarar.
	cs := -1
	if req.UseCharm && target >= u.YanmaBaslangici {
		if u.KorumaTilsimi == "" {
			fail(pb.ResultCode_ERR_BAD_REQUEST, "Koruma Tılsımı kullanılamıyor")
			return
		}
		if cs = scrollSlot(p.inv, u.KorumaTilsimi); cs < 0 {
			fail(pb.ResultCode_ERR_MISSING_ITEM, w.data.Items[u.KorumaTilsimi].Ad+" çantada yok")
			return
		}
	}
	fee := UpgradeFee(w.data, it, target)
	if p.gold < fee {
		fail(pb.ResultCode_ERR_NOT_ENOUGH_GOLD, fmt.Sprintf("yeterli Gold yok (ücret %d)", fee))
		return
	}

	// Parşömen, Gold ve (kullanıldıysa) tılsım her denemede harcanır.
	p.inv.Take(ss, 1)
	if cs >= 0 {
		p.inv.Take(cs, 1)
	}
	p.gold -= fee
	p.invDirty, p.stateDirty = true, true
	resp := &pb.UpgradeResponse{Result: pb.ResultCode_OK, Slot: int32(slot)}
	chance := u.Basari[target-1]
	if target < u.YanmaBaslangici || w.rng.Float64()*100 < float64(chance) {
		s.Plus = target
		resp.Success, resp.Plus = true, int32(target)
		w.after(upgradeRevealDelay, func() { p.basarimEn(gamedata.OlcuArti, int64(target)) }) // efekt bitmeden sonucu ele vermesin
		resp.Message = fmt.Sprintf("Başarılı! %s artık +%d", it.Ad, target)
		if target >= u.DuyuruEsigi {
			text, kod := fmt.Sprintf("%s, %s eşyasını +%d yaptı!", p.Name, it.Ad, target), it.Kod
			w.after(upgradeRevealDelay, func() { w.announceItem(text, kod) })
		}
	} else if cs >= 0 {
		s.Plus = max(0, s.Plus-1)
		resp.CharmSaved, resp.Plus = true, int32(s.Plus)
		resp.Message = fmt.Sprintf("Başarısız: Koruma Tılsımı %s eşyasını kurtardı, +%d oldu", it.Ad, s.Plus)
	} else {
		resp.Burned = true
		w.after(upgradeRevealDelay, func() { p.basarimSay(gamedata.OlcuYanan, 1) })
		resp.Message = fmt.Sprintf("Başarısız: +%d %s yandı", s.Plus, it.Ad)
		*s = Slot{}
	}
	w.log.Info("yükseltme", "oyuncu", p.Name, "esya", it.Kod, "hedef", target, "basari", resp.Success, "tilsim", cs >= 0)
	// Yanan eşya ve harcanan parşömen hemen kaydedilir (sunucu kapanırsa geri gelmesin).
	w.saveAsync(p)
	w.marketResp(p, seq, &pb.Envelope{Payload: &pb.Envelope_UpgradeResp{UpgradeResp: resp}})
}
