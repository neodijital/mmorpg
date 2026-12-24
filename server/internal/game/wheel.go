package game

import (
	"fmt"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// Şans Çarkı (cark.yaml; Yavuz kararı 19.12.2026). Menüden, her yerden çevrilir. Günde bedava_gunluk bedava hak;
// o bitince gold_ucret Gold'la günde en çok gold_gunluk_en_fazla kez. Haklar oyun gününe bağlıdır (gorevler.yaml →
// sifirlama_saati). Çantaya çarkın her ödülü sığmıyorsa çevrilmez (hak ve Gold harcanmaz).

// wheelSpinDelay: istemcideki çark dönüşü (~4,5 sn) + pay. Sonucu ele veren sohbet satırı ve duyuru bundan sonra gider.
const wheelSpinDelay = 5 * time.Second

// WheelProgress: karakterin o günkü çark hakları (Progress içinde saklanır).
type WheelProgress struct {
	Date string `json:"tarih"`  // sayaçların ait olduğu oyun günü
	Free int    `json:"bedava"` // bugün kullanılan bedava hak
	Gold int    `json:"gold"`   // bugün Gold'la çevirme sayısı
}

// wheelUsed: bugün kullanılan bedava ve Gold'lu çevirmeler (gün değiştiyse sıfır).
func (w *World) wheelUsed(p *Player, now time.Time) (free, gold int) {
	c := p.progress.Cark
	if c == nil || c.Date != w.gameDay(now) {
		return 0, 0
	}
	return c.Free, c.Gold
}

func (w *World) wheelState(p *Player, now time.Time) *pb.WheelState {
	c := w.data.Wheel
	if c == nil {
		return &pb.WheelState{}
	}
	free, gold := w.wheelUsed(p, now)
	st := &pb.WheelState{
		Enabled: c.Acik, MinLevel: c.MinSeviye, GoldCost: c.GoldUcret,
		FreeDaily: int32(c.BedavaGunluk), GoldDaily: int32(c.GoldGunlukEnFazla),
		FreeLeft: int32(max(c.BedavaGunluk-free, 0)), GoldLeft: int32(max(c.GoldGunlukEnFazla-gold, 0)),
		NextResetMs: w.nextReset(now).UnixMilli(),
	}
	for _, s := range c.Dilimler {
		// Şanslar oyuncuya gösterilmez ve gönderilmez (Yavuz kararı 19.12.2026).
		st.Slices = append(st.Slices, &pb.WheelSlice{Gold: s.Gold, Items: itemStacks(s.Choices)})
	}
	return st
}

func (w *World) handleWheelInfo(p *Player, seq uint32) {
	w.marketResp(p, seq, &pb.Envelope{Payload: &pb.Envelope_WheelState{WheelState: w.wheelState(p, time.Now())}})
}

func (w *World) handleWheelSpin(p *Player, seq uint32, req *pb.WheelSpinRequest) {
	now := time.Now()
	fail := func(r pb.ResultCode, msg string) {
		w.marketResp(p, seq, &pb.Envelope{Payload: &pb.Envelope_WheelSpinResp{WheelSpinResp: &pb.WheelSpinResponse{
			Result: r, Message: msg, State: w.wheelState(p, now)}}})
	}
	c := w.data.Wheel
	switch {
	case c == nil || !c.Acik || len(c.Dilimler) == 0:
		fail(pb.ResultCode_ERR_BAD_REQUEST, "Şans Çarkı kapalı")
		return
	case p.Level < c.MinSeviye:
		fail(pb.ResultCode_ERR_LEVEL_TOO_LOW, fmt.Sprintf("Şans Çarkı %d. seviyede açılır", c.MinSeviye))
		return
	case p.duel != nil:
		fail(pb.ResultCode_ERR_BAD_REQUEST, "düello maçında çark çevrilmez")
		return
	}
	free, gold := w.wheelUsed(p, now)
	paid := free >= c.BedavaGunluk
	if paid {
		switch {
		case gold >= c.GoldGunlukEnFazla:
			fail(pb.ResultCode_ERR_LIMIT_REACHED, "bugünkü çevirme hakların bitti, yarın yine gel")
			return
		case !req.UseGold:
			fail(pb.ResultCode_ERR_BAD_REQUEST, "bedava hakkın bitti")
			return
		case p.gold < c.GoldUcret:
			fail(pb.ResultCode_ERR_NOT_ENOUGH_GOLD, fmt.Sprintf("çevirmek için %s Gold gerekli", binlik(c.GoldUcret)))
			return
		}
	}

	// Çantaya her dilimin her eşyası sığmalı: sonuca göre geri çevirmek, istenmeyen sonuçları elemeye yol açardı.
	for _, s := range c.Dilimler {
		for _, ic := range s.Choices {
			if !p.inv.Space(w.data, []gamedata.ItemCount{ic}) {
				fail(pb.ResultCode_ERR_INVENTORY_FULL, "çevirmek için çantanda yer aç")
				return
			}
		}
	}
	idx := c.Pick(w.rng.Float64() * c.Total)
	s := c.Dilimler[idx]
	var got []gamedata.ItemCount
	if n := len(s.Choices); n > 0 {
		got = []gamedata.ItemCount{s.Choices[w.rng.IntN(n)]}
	}
	if paid {
		p.gold -= c.GoldUcret
	}
	w.give(p, s.Gold, got)

	if p.progress.Cark == nil || p.progress.Cark.Date != w.gameDay(now) {
		p.progress.Cark = &WheelProgress{Date: w.gameDay(now)}
	}
	if paid {
		p.progress.Cark.Gold++
	} else {
		p.progress.Cark.Free++
	}
	p.stateDirty = true
	w.saveAsync(p)

	resp := &pb.WheelSpinResponse{Result: pb.ResultCode_OK, Slice: int32(idx), Gold: s.Gold, Items: itemStacks(got),
		State: w.wheelState(p, now)}
	w.marketResp(p, seq, &pb.Envelope{Payload: &pb.Envelope_WheelSpinResp{WheelSpinResp: resp}})

	how := "bedava"
	if paid {
		how = fmt.Sprintf("%s Gold", binlik(c.GoldUcret))
	}
	w.log.Info("şans çarkı", "oyuncu", p.Name, "odeme", how, "dilim", idx, "gold", s.Gold, "esya", got)
	line := "Şans Çarkı: " + describeReward(w.data, s.Gold, got)
	w.after(wheelSpinDelay, func() { w.sendSystem(p, line) })
	for _, ic := range got {
		if x := w.data.Items[ic.Item]; x.Unique || x.Nadir {
			text := fmt.Sprintf("%s, Şans Çarkı'ndan %s kazandı!", p.Name, x.Ad)
			w.after(wheelSpinDelay, func() { w.announceItem(text, x.Kod) })
		}
	}
}
