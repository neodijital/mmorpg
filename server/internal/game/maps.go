package game

import (
	"fmt"
	"strings"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// Çoklu harita (kurgu belgesi "13. İçerik planı"): bütün haritalar tek bir dünyada, X ekseninde
// yan yana ve aralarında boşluk olacak şekilde dizilir. Görüş alanı (AOI) haritalar arası
// boşluktan çok küçük olduğu için oyuncular yalnızca kendi haritasındakileri görür.
// Haritalar arası geçiş, haritalar.yaml'daki geçit taşlarıyla olur: her haritada bir geçit (PvP haritasında her
// kampta bir), dokununca gidilebilecek haritaların listesi açılır (Yavuz kararı 16.12.2026).

const (
	gateTypeID = "gecit"
	gateUse    = 6.0 // geçit listesini açmak ve gitmek için taşa en fazla bu kadar yakın olmalı (metre)
	gateWarn   = 2.5 // liste bilmeyen eski istemci taşın bu kadar yakınına gelince güncelleme uyarısı

	// gateListMinClient: geçit listesini bilen en eski istemci (0.41.0). Eskiler taşın üstüne yürüyünce
	// "oyunu güncelle" uyarısı alır.
	gateListMinClient = 4

	// gateMinClient: geçitleri kullanabilen en eski istemci (Settings.ClientVersion). Daha eski
	// istemciler (0.4.0 ve öncesi) yalnızca ilk haritayı tanır; başka haritaya geçince yürüyemez.
	gateMinClient = 2

	// terrainMinClient: araziyi (dağlar, uçurumlar, kale surları) bilen en eski istemci. Daha eski
	// istemciler arazinin farkında olmadığından onlara yürüme sınırı uygulanmaz (yoksa geri çekilip dururlar).
	terrainMinClient = 3

	// yontuMinClient: elle yontulan arazileri (ADA2: Kızıl Kanyon, Kül Dağları) okuyan en eski istemci (0.280.0).
	// Eskiler bu haritaları eski dağlarıyla görür, görünmeyen kayalara takılırdı: geçidi geçemez, oradaysa şehirde başlar.
	yontuMinClient = 16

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

// tooOldFor: bu sürümdeki istemci (x, z)'nin haritasını bilmiyor (oraya geçemez, orada başlayamaz).
func (w *World) tooOldFor(clientVer int32, x, z float32) bool {
	h := w.data.MapAt(x, z)
	return clientVer < gateMinClient && !w.onCityMap(x, z) ||
		clientVer < yontuMinClient && h != nil && h.TerrainDef != nil && h.TerrainDef.HM != nil && h.TerrainDef.HM.Yontu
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

// playerHome, oyuncunun dönüş noktası: PvP haritasında ırkının kampı (etkinlik haritası değilse), yoksa homePoint.
func (w *World) playerHome(p *Player) (float32, float32) {
	if h := w.pvpMap(p.X, p.Z); h != nil && !w.data.IsEventMap(h) {
		return h.Camp(int32(p.Faction))
	}
	return w.homePoint(p.X, p.Z)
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
	if w.zindanOf(p) != nil { // zindandan çıkış: geldiği yere
		w.handleDungeonLeave(p)
		return
	}
	if w.kuleOf(p) != nil {
		w.handleTowerLeave(p)
		return
	}
	p.target = 0
	p.openChest = 0
	x, z := w.playerHome(p)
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
	// PvP haritasında geçidin ait olduğu ırk (haritalar.yaml'da i. geçit i. kampın; Yavuz kararı 16.12.2026):
	// öbür ırk bu geçidi kullanamaz. Başka haritalarda FACTION_NONE (herkes kullanır).
	owner pb.Faction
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
			e := &Entity{ID: w.nextID, Kind: KindNPC, Name: "Geçit", TypeID: gateTypeID,
				X: g.X, Z: g.Z, HP: 1, MaxHP: 1, Level: 1, cell: -1}
			w.npcs[e.ID] = e
			w.grid.Add(e)
			gt := gate{from: h, cfg: g}
			if h.PvP && i < len(h.Kamplar) {
				gt.owner = pb.Faction(i + 1)
			}
			w.gates = append(w.gates, gt)
		}
	}
}

// nearGate, oyuncu bir geçit taşının r metre yakınında mı.
func (w *World) nearGate(p *Player, r float32) bool {
	for _, g := range w.gates {
		if within(p.X, p.Z, g.cfg.X, g.cfg.Z, r) {
			return true
		}
	}
	return false
}

// gateBlockedFor: oyuncunun yanındaki geçit öbür ırkın kampının geçidiyse kullanamaz (mesaj döner).
func (w *World) gateBlockedFor(p *Player) string {
	for _, g := range w.gates {
		if within(p.X, p.Z, g.cfg.X, g.cfg.Z, gateUse) && g.owner != pb.Faction_FACTION_NONE && g.owner != p.Faction {
			return fmt.Sprintf("Bu geçit %s kampına ait. Kendi kampındaki geçidi kullan.", factionGenitive(g.owner))
		}
	}
	return ""
}

func factionGenitive(f pb.Faction) string {
	switch f {
	case pb.Faction_FACTION_FIRST:
		return "İnsanların"
	case pb.Faction_FACTION_SECOND:
		return "Elflerin"
	}
	return "öbür ırkın"
}

// checkGate: geçit listesini bilmeyen eski istemci taşın üstüne gelince güncelleme uyarısı alır.
func (w *World) checkGate(p *Player) {
	if p.clientVer >= gateListMinClient || !w.nearGate(p, gateWarn) {
		return
	}
	if time.Since(p.lastGateWarn) > 5*time.Second {
		p.lastGateWarn = time.Now()
		w.sendSystem(p, "Geçitleri kullanmak için oyunu güncelle (oyunu kapatıp aç, Güncelle'ye bas).")
	}
}

// gateEntries, geçit listesi: bulunulan harita dışındaki bütün haritalar (etkinlik haritaları yalnız
// Sınır Savaşı sürerken). Sıra haritalar.yaml'daki sıra.
func (w *World) gateEntries(p *Player) []*pb.GateListEntry {
	here := w.data.MapAt(p.X, p.Z)
	var out []*pb.GateListEntry
	for _, h := range w.data.Maps {
		if h == here {
			continue
		}
		e := &pb.GateListEntry{MapId: h.ID, Name: h.Ad, MinLevel: h.Seviye.Min, MaxLevel: h.Seviye.Max, Pvp: h.PvP, Available: true}
		if w.data.IsEventMap(h) {
			ev := w.borderEventFor(h)
			if ev == nil || ev.phase != evRunning {
				continue // Sınır Savaşı açık değilken listede yok
			}
			e.Event = true
			e.Note = fmt.Sprintf("%s sürüyor · en az %d. seviye", ev.cfg.Ad, ev.cfg.MinSeviye)
			if p.Level < ev.cfg.MinSeviye {
				e.Available = false
			}
		} else if h.PvP {
			e.Note = fmt.Sprintf("PvP · en az %d. seviye", w.data.Genel.PvP.MinSeviye)
			if p.Level < w.data.Genel.PvP.MinSeviye {
				e.Available = false
			}
		}
		out = append(out, e)
	}
	return out
}

// handleGateList: geçide dokunan oyuncuya liste.
func (w *World) handleGateList(p *Player, seq uint32) {
	resp := &pb.GateListResponse{}
	switch {
	case p.Dead:
		resp.Error = "Ölüyken geçit kullanılamaz."
	case !w.nearGate(p, gateUse):
		resp.Error = "Geçit taşının yanına git."
	case w.gateBlockedFor(p) != "":
		resp.Error = w.gateBlockedFor(p)
	default:
		resp.Entries = w.gateEntries(p)
	}
	if p.conn != nil {
		p.conn.Send(&pb.Envelope{Seq: seq, Payload: &pb.Envelope_GateListResp{GateListResp: resp}})
	}
}

// handleGateTravel: listeden seçilen haritaya ışınlar. PvP haritasında ve Sınır Savaşı'nda ırkının kampında çıkar.
func (w *World) handleGateTravel(p *Player, req *pb.GateTravelRequest) {
	to := w.data.MapsByID[req.MapId]
	switch {
	case p.Dead:
		w.sendSystem(p, "Ölüyken geçit kullanılamaz.")
		return
	case !w.nearGate(p, gateUse):
		w.sendSystem(p, "Geçit taşının yanına git.")
		return
	case w.gateBlockedFor(p) != "":
		w.sendSystem(p, w.gateBlockedFor(p))
		return
	case to == nil || to == w.data.MapAt(p.X, p.Z):
		return
	}
	if ex, ez := to.Entry(); w.tooOldFor(p.clientVer, ex, ez) {
		w.sendSystem(p, fmt.Sprintf("%s yenilendi. Oraya geçmek için oyunu güncelle (oyunu kapatıp aç, Güncelle'ye bas).", to.Ad))
		return
	}
	gx, gz := p.X, p.Z
	var ev *eventRun
	if w.data.IsEventMap(to) {
		ev = w.borderEventFor(to)
		if ev == nil || ev.phase != evRunning {
			w.sendSystem(p, "Bu savaş şu an açık değil.")
			return
		}
		if p.Level < ev.cfg.MinSeviye {
			w.sendSystem(p, fmt.Sprintf("%s için en az %d. seviye olmalısın.", ev.cfg.Ad, ev.cfg.MinSeviye))
			return
		}
	} else if w.pvpGateBlocked(p, to) {
		return
	}
	x, z := to.Entry()
	if to.PvP {
		x, z = to.Camp(int32(p.Faction)) // ırkının kampında çıkar
	}
	p.target = 0
	p.openChest = 0
	w.teleport(p, x+float32(w.rng.Float64()*4-2), z+float32(w.rng.Float64()*4-2))
	p.stateDirty = true
	p.lastMove = time.Now()
	if ev != nil {
		w.joinBorder(p, ev, gx, gz)
		return
	}
	w.sendSystem(p, fmt.Sprintf("%s bölgesine geçtin.", gateName(to)))
	if to.Seviye.Min > 0 && p.Level < to.Seviye.Min {
		w.sendSystem(p, fmt.Sprintf("Dikkat: buradaki canavarlar %d. seviyeden başlıyor.", to.Seviye.Min))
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
