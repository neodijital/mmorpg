package game

// Karakter hareketleri (selam, dans, oturma; basarimlar.yaml → hareketler): yalnız görsel. Tek seferlik hareket çevreye
// bir olay olarak gider; süren hareket (dans, oturma) ayrıca Entity.Pose'da durur ki sonradan gelen de görsün.

import (
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

const (
	hareketAra    = 1200 * time.Millisecond // iki hareket arası en az
	hareketYakin  = 15                      // metre: bu yakınlıkta başka oyuncu varsa başarıma sayılır
	hareketSayAra = 10 * time.Second        // başarım için iki sayım arası (tuşa art arda basmak saymasın)
)

func (w *World) handleEmote(p *Player, req *pb.EmoteRequest) {
	now := time.Now()
	h := w.data.Hareket(req.Id)
	if h == nil || p.Dead || p.loading(now) || p.fx.rooted(now) || now.Sub(p.lastEmote) < hareketAra {
		return
	}
	if p.duel != nil || now.Sub(p.lastCombat) < 3*time.Second {
		w.sendSystem(p, "Dövüşürken hareket yapamazsın.")
		return
	}
	if p.Mount != "" {
		w.sendSystem(p, "Önce binekten in.")
		return
	}
	p.lastEmote = now
	p.Pose = ""
	if h.Surer {
		p.Pose = h.Kod
	}
	ev := &pb.EmoteEvent{EntityId: p.ID, Id: h.Kod}
	yakin := false
	w.grid.ForEachNear(p.inst, p.X, p.Z, viewRadiusCells, func(e *Entity) {
		if e.Kind != KindPlayer {
			return
		}
		op := w.players[e.ID]
		if op == nil {
			return
		}
		if op.conn != nil {
			op.pendingEmotes = append(op.pendingEmotes, ev)
		}
		yakin = yakin || (op != p && op.bot == nil && within(p.X, p.Z, op.X, op.Z, hareketYakin))
	})
	if yakin && now.Sub(p.emoteCounted) >= hareketSayAra {
		p.emoteCounted = now
		p.basarimSay(gamedata.OlcuHareket, 1)
	}
}

// poseBitir: yürüyen, vuran ya da hasar alan oyuncunun süren hareketi biter. İstemciler bunu kendileri de keser.
func (p *Player) poseBitir() { p.Pose = "" }
