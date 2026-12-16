package game

// Binekler (veri: binekler.yaml). Mühür çantada kullanılınca binek karaktere öğrenilir (Progress.Mounts, kalıcı);
// Menü → Binek'ten ya da yetenek yuvasından binilir/inilir. Binekteyken yürüme hızı bineğin "hiz" katıdır.
// Saldırınca, skill kullanınca, hasar alınca ya da ölünce binekten inilir.

import (
	"fmt"
	"slices"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// mountGrace: inince hız sınırı bu kadar süre binekli hızda kalır (yoldaki paketler düzeltme yemesin).
const mountGrace = 1500 * time.Millisecond

// speedMul, hareket denetiminde kullanılan hız katı.
func (w *World) speedMul(p *Player, now time.Time) float32 {
	mul := float32(1)
	if m := w.data.Binek.ByKod[p.Mount]; m != nil {
		mul = m.Hiz
	}
	if now.Before(p.fastUntil) {
		mul = max(mul, p.fastMul)
	}
	// Yavaşlatma (Yer Sarsıntısı, Halsizlik): oran eksi yazılır.
	return mul * float32(p.fx.mul(gamedata.FxSlow, now))
}

func (w *World) ownsMount(p *Player, id string) bool {
	return p.progress != nil && slices.Contains(p.progress.Mounts, id)
}

// learnMount: çantadaki mühür kullanıldı.
func (w *World) learnMount(p *Player, slot int, it *gamedata.Item) {
	m := w.data.Binek.BySeal[it.Kod]
	if m == nil {
		return
	}
	if w.ownsMount(p, m.Kod) {
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, m.Ad+" zaten sende (Menü → Binek)")
		return
	}
	p.inv.Take(slot, 1)
	p.invDirty = true
	p.progress.Mounts = append(p.progress.Mounts, m.Kod)
	p.mountDirty = true
	w.sendSystem(p, fmt.Sprintf("Yeni binek: %s! Menü → Binek'ten binebilir ya da yetenek yuvasına koyabilirsin.", m.Ad))
	w.log.Info("binek öğrenildi", "oyuncu", p.Name, "binek", m.Kod)
	w.saveAsync(p)
}

func (w *World) handleMountToggle(p *Player, req *pb.MountToggleRequest) {
	now := time.Now()
	id := req.MountId
	if id == "" || id == p.Mount {
		if p.Mount != "" {
			if now.Before(p.nextMount) {
				w.sendError(p, pb.ResultCode_ERR_COOLDOWN, "biraz bekle")
				return
			}
			w.dismount(p, now)
		}
		return
	}
	m := w.data.Binek.ByKod[id]
	rules := w.data.Binek
	switch {
	case m == nil || !w.ownsMount(p, id):
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "bu binek sende yok")
		return
	case p.Dead:
		w.sendError(p, pb.ResultCode_ERR_DEAD, "ölüyken binilmez")
		return
	case now.Before(p.nextMount):
		w.sendError(p, pb.ResultCode_ERR_COOLDOWN, "biraz bekle")
		return
	case now.Sub(p.lastCombat).Seconds() < rules.DovusSonrasi:
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "dövüşteyken bineğe binilmez")
		return
	}
	p.Mount = id
	p.target = 0
	p.dirty, p.stateDirty, p.mountDirty = true, true, true
	p.nextMount = now.Add(time.Duration(rules.BinmeBekleme * float64(time.Second)))
}

// dismount, oyuncuyu bineğinden indirir (binekte değilse bir şey yapmaz).
func (w *World) dismount(p *Player, now time.Time) {
	if p.Mount == "" {
		return
	}
	if m := w.data.Binek.ByKod[p.Mount]; m != nil {
		p.fastMul, p.fastUntil = m.Hiz, now.Add(mountGrace)
	}
	p.Mount = ""
	p.dirty, p.mountDirty = true, true
	p.nextMount = now.Add(time.Duration(w.data.Binek.BinmeBekleme * float64(time.Second)))
}

func (w *World) mountStateMsg(p *Player, now time.Time) *pb.Envelope {
	st := &pb.MountState{Active: p.Mount}
	if p.progress != nil {
		st.Owned = append(st.Owned, p.progress.Mounts...)
	}
	if d := p.nextMount.Sub(now); d > 0 {
		st.CooldownMs = int32(d.Milliseconds())
	}
	return &pb.Envelope{Payload: &pb.Envelope_MountState{MountState: st}}
}

func (w *World) mountDefs() []*pb.MountDef {
	var out []*pb.MountDef
	for _, m := range w.data.Binek.Order {
		out = append(out, &pb.MountDef{Id: m.Kod, Name: m.Ad, ItemId: m.Esya, Speed: m.Hiz, Model: m.Model,
			Color: m.Renk, Description: m.Aciklama})
	}
	return out
}
