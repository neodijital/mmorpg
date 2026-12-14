package game

import (
	"fmt"
	"time"

	"mmo/internal/gamedata"
)

// Çoklu harita (kurgu belgesi "13. İçerik planı"): bütün haritalar tek bir dünyada, X ekseninde
// yan yana ve aralarında boşluk olacak şekilde dizilir. Görüş alanı (AOI) haritalar arası
// boşluktan çok küçük olduğu için oyuncular yalnızca kendi haritasındakileri görür.
// Haritalar arası geçiş, haritalar.yaml'daki geçit taşlarıyla olur.

const (
	gateTypeID  = "gecit"
	gateTrigger = 2.5 // geçit taşına bu kadar yaklaşan ışınlanır (metre)
)

// gate, haritadaki bir geçit taşı (görünür bir NPC olarak da eklenir).
type gate struct {
	from *gamedata.Harita
	cfg  *gamedata.Gecit
}

// mapAt, konumun haritası; boşluktaysa şehrin haritası (eski kayıtlar için güvenli varsayılan).
func (w *World) mapAt(x, z float32) *gamedata.Harita {
	if h := w.data.MapAt(x, z); h != nil {
		return h
	}
	if len(w.data.Maps) > 0 {
		return w.data.Maps[0]
	}
	return nil
}

// mapID, kayıt ve istemci için harita numarası.
func (w *World) mapID(x, z float32) int32 {
	if h := w.data.MapAt(x, z); h != nil {
		return h.ID
	}
	return w.cfg.MapID
}

// mapBounds, konumun bulunduğu haritanın sınırları (haritası yoksa bütün dünya).
func (w *World) mapBounds(x, z float32) (minX, minZ, maxX, maxZ float32) {
	if h := w.data.MapAt(x, z); h != nil {
		return h.OffX, 0, h.OffX + h.Size, h.Size
	}
	return w.grid.minX, w.grid.minZ, w.grid.maxX, w.grid.maxZ
}

// sameMap, oyuncu (ax, az)'den (bx, bz)'ye yürüyerek gidebilir mi (aynı haritanın içinde mi).
func (w *World) sameMap(ax, az, bx, bz float32) bool {
	if len(w.data.Maps) == 0 {
		return w.grid.InBounds(bx, bz)
	}
	h := w.data.MapAt(ax, az)
	return h != nil && h.Contains(bx, bz)
}

func gateName(h *gamedata.Harita) string {
	if h.Seviye.Min > 0 {
		return fmt.Sprintf("%s (%d-%d)", h.Ad, h.Seviye.Min, h.Seviye.Max)
	}
	return h.Ad
}

// placeGates, geçit taşlarını haritaya koyar (Populate içinde).
func (w *World) placeGates() {
	for _, h := range w.data.Maps {
		for i := range h.Gecitler {
			g := &h.Gecitler[i]
			w.nextID++
			e := &Entity{ID: w.nextID, Kind: KindNPC, Name: "Geçit: " + gateName(g.To), TypeID: gateTypeID,
				X: g.X, Z: g.Z, HP: 1, MaxHP: 1, Level: 1, cell: -1}
			w.npcs[e.ID] = e
			w.grid.Add(e)
			w.gates = append(w.gates, gate{from: h, cfg: g})
		}
	}
}

// checkGate, oyuncu bir geçit taşının üstüne geldiyse hedef haritanın girişine ışınlar.
func (w *World) checkGate(p *Player) {
	for _, g := range w.gates {
		if !within(p.X, p.Z, g.cfg.X, g.cfg.Z, gateTrigger) {
			continue
		}
		to := g.cfg.To
		x, z := to.Entry()
		p.target = 0
		p.openChest = 0
		w.teleport(p, x+float32(w.rng.Float64()*4-2), z+float32(w.rng.Float64()*4-2))
		p.stateDirty = true
		w.sendSystem(p, fmt.Sprintf("%s bölgesine geçtin.", gateName(to)))
		if to.Seviye.Min > 0 && p.Level < to.Seviye.Min {
			w.sendSystem(p, fmt.Sprintf("Dikkat: buradaki canavarlar %d. seviyeden başlıyor.", to.Seviye.Min))
		}
		p.lastMove = time.Now()
		return
	}
}
