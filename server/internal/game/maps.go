package game

import (
	"fmt"
	"strings"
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

	// gateMinClient: geçitleri kullanabilen en eski istemci (Settings.ClientVersion). Daha eski
	// istemciler (0.4.0 ve öncesi) yalnızca ilk haritayı tanır; başka haritaya geçince yürüyemez.
	gateMinClient = 2

	// terrainMinClient: araziyi (dağlar, uçurumlar, kale surları) bilen en eski istemci. Daha eski
	// istemciler arazinin farkında olmadığından onlara yürüme sınırı uygulanmaz (yoksa geri çekilip dururlar).
	terrainMinClient = 3

	recallCooldown = 30 * time.Second // "Şehre dön" bekleme süresi
	recallCombat   = 10 * time.Second // son vuruştan bu kadar sonra dönülebilir
)

// onCityMap, konum şehrin bulunduğu ilk haritada mı.
func (w *World) onCityMap(x, z float32) bool {
	if len(w.data.Maps) == 0 {
		return true
	}
	return w.data.Maps[0].Contains(x, z)
}

// isRecallCommand, sohbete yazılan "şehre dön" komutu mu (/sehir, /şehir, /don, /dön).
func isRecallCommand(text string) bool {
	switch strings.ToLower(strings.TrimSpace(text)) {
	case "/sehir", "/şehir", "/don", "/dön":
		return true
	}
	return false
}

// homePoint, (x, z)'nin bulunduğu haritanın dönüş noktası: şehrin haritasında şehir meydanı, diğer
// haritalarda haritanın girişi (geçitten gelinen yer). Ölünce ve "Dönüş" tuşunda buraya gidilir;
// böylece bir bölgede uzun süre kalan oyuncu her seferinde şehirden yeniden yürümek zorunda kalmaz.
func (w *World) homePoint(x, z float32) (float32, float32) {
	if w.onCityMap(x, z) {
		return w.data.Genel.Sehir.X, w.data.Genel.Sehir.Z
	}
	h := w.data.MapAt(x, z)
	if h == nil || len(h.Gecitler) == 0 { // geçitsiz harita (etkinlik meydanı): şehre
		return w.data.Genel.Sehir.X, w.data.Genel.Sehir.Z
	}
	return h.Entry()
}

// recall, oyuncuyu bulunduğu haritanın dönüş noktasına ışınlar ("Dönüş" tuşu ya da /sehir).
func (w *World) recall(p *Player, now time.Time) {
	switch {
	case p.Dead:
		w.sendSystem(p, "Ölüyken dönemezsin; dirilince bu bölgenin girişinde başlarsın.")
		return
	case now.Sub(p.lastCombat) < recallCombat:
		left := recallCombat - now.Sub(p.lastCombat)
		w.sendSystem(p, fmt.Sprintf("Dövüşteyken dönemezsin (%d sn).", int(left.Seconds())+1))
		return
	case !p.lastRecall.IsZero() && now.Sub(p.lastRecall) < recallCooldown:
		left := recallCooldown - now.Sub(p.lastRecall)
		w.sendSystem(p, fmt.Sprintf("Dönüş %d sn sonra hazır.", int(left.Seconds())+1))
		return
	}
	p.lastRecall = now
	p.target = 0
	p.openChest = 0
	x, z := w.homePoint(p.X, p.Z)
	w.teleport(p, x+float32(w.rng.Float64()*4-2), z+float32(w.rng.Float64()*4-2))
	p.stateDirty = true
	if w.onCityMap(p.X, p.Z) {
		w.sendSystem(p, "Şehre döndün.")
	} else {
		w.sendSystem(p, fmt.Sprintf("%s girişine döndün.", w.mapAt(p.X, p.Z).Ad))
	}
}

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
		if p.clientVer < gateMinClient {
			if time.Since(p.lastGateWarn) > 5*time.Second {
				p.lastGateWarn = time.Now()
				w.sendSystem(p, "Geçitleri kullanmak için oyunu güncelle (oyunu kapatıp aç, Güncelle'ye bas).")
			}
			return
		}
		if w.pvpGateBlocked(p, to) {
			return
		}
		x, z := to.Entry()
		if to.PvP {
			x, z = to.Camp(int32(p.Faction)) // PvP haritasında ırkının kampında çıkar
		}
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

// walkable, dünya koordinatında (x, z) yürünebilir mi (dağın dik yamacı, uçurum, sur değil).
func (w *World) walkable(x, z float32) bool { return w.data.Walkable(x, z) }

// canWalk, oyuncu bulunduğu yerden (nx, nz)'ye yürüyebilir mi. Yürünemeyen bir yerde kalmışsa
// (eski kayıt, sınır payı) her yöne çıkabilsin diye serbest bırakılır.
func (w *World) canWalk(p *Player, nx, nz float32) bool {
	if p.clientVer < terrainMinClient {
		return true
	}
	h := w.data.MapAt(p.X, p.Z)
	if h == nil || h.Terrain == nil {
		return true
	}
	if !h.Terrain.Walkable(p.X-h.OffX, p.Z) {
		return true
	}
	if h.Terrain.PathWalkable(p.X-h.OffX, p.Z, nx-h.OffX, nz) {
		return true
	}
	// Düz çizgi bir köşeyi kesiyor olabilir (istemci duvar boyunca kayarak döndü): kısa bir yol varsa kabul.
	return h.Terrain.Reachable(p.X-h.OffX, p.Z, nx-h.OffX, nz)
}

// unstuck, (x, z) yürünemeyen bir yerdeyse (ör. kayıtlı konum artık bir dağın üstünde) en yakın yürünebilir
// noktayı verir; 80 m içinde yoksa şehri.
func (w *World) unstuck(x, z float32) (float32, float32) {
	h := w.data.MapAt(x, z)
	if h == nil || h.Terrain == nil {
		return x, z
	}
	if nx, nz, ok := h.Terrain.Nearest(x-h.OffX, z, 80); ok {
		return nx + h.OffX, nz
	}
	return w.data.Genel.Sehir.X, w.data.Genel.Sehir.Z
}
