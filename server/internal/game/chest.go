package game

import (
	"fmt"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

const KindChest = 4

// Chest, ölen canavarın yerine düşen sandık. Sadece sahibi (canavarı kesen) açabilir.
type Chest struct {
	Entity
	owner    uint32 // oyuncu varlık numarası
	ownerChr int64  // karakter numarası (bağlantı kopup geri gelirse varlık numarası değişebilir)
	gold     int64
	items    []gamedata.ItemCount
	expireAt time.Time
	// compWarned: yardımcı "çantan dolu" uyarısını bu sandık için bir kez yazdı (companion.go).
	compWarned bool
}

func (w *World) dropChest(p *Player, m *Monster, gold int64, items []gamedata.ItemCount) {
	if gold <= 0 && len(items) == 0 {
		return
	}
	w.nextID++
	c := &Chest{
		Entity: Entity{ID: w.nextID, Kind: KindChest, Name: "Sandık", TypeID: "sandik",
			X: m.X, Z: m.Z, Yaw: m.Yaw, HP: 1, MaxHP: 1, Level: 1, Owner: p.ID, cell: -1},
		owner: p.ID, ownerChr: p.char.ID, gold: gold,
		expireAt: time.Now().Add(time.Duration(w.data.Genel.Sandik.Sure * float64(time.Second))),
	}
	for _, ic := range items {
		c.items = append(c.items, ic)
		if it := w.data.Items[ic.Item]; it.Nadir || it.Unique {
			c.TypeID = "nadir_sandik" // istemci parlak gösterir
		}
	}
	c.inst = m.inst
	w.chests[c.ID] = c
	w.grid.Add(&c.Entity)
}

func (w *World) removeChest(c *Chest) {
	w.grid.Remove(&c.Entity)
	delete(w.chests, c.ID)
	if p := w.players[c.owner]; p != nil && p.conn != nil && p.openChest == c.ID {
		p.openChest = 0
		p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_ChestContents{ChestContents: &pb.ChestContents{
			ChestId: c.ID, Closed: true}}})
	}
}

func (w *World) updateChests(now time.Time) {
	for _, c := range w.chests {
		if now.After(c.expireAt) {
			w.removeChest(c)
		}
	}
}

func (w *World) chestFor(p *Player, id uint32) *Chest {
	c := w.chests[id]
	switch {
	case c == nil:
		w.sendError(p, pb.ResultCode_ERR_NOT_FOUND, "sandık kayboldu")
	case c.ownerChr != p.char.ID:
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, "bu sandık senin değil")
	case p.Dead:
		w.sendError(p, pb.ResultCode_ERR_DEAD, "ölüyken sandık açılamaz")
	case !within(p.X, p.Z, c.X, c.Z, w.data.Genel.Sandik.AcmaMesafesi+float32(w.data.Genel.Dovus.MenzilPayi)):
		w.sendError(p, pb.ResultCode_ERR_OUT_OF_RANGE, "sandığa yaklaş")
	default:
		c.owner = p.ID
		c.Owner = p.ID
		return c
	}
	return nil
}

func (w *World) sendChest(p *Player, c *Chest) {
	cc := &pb.ChestContents{ChestId: c.ID, Gold: c.gold}
	for i, ic := range c.items {
		cc.Items = append(cc.Items, &pb.ItemStack{Slot: int32(i), ItemId: ic.Item, Count: int32(ic.Count)})
	}
	if p.conn != nil {
		p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_ChestContents{ChestContents: cc}})
	}
}

func (w *World) handleOpenChest(p *Player, req *pb.OpenChestRequest) {
	if c := w.chestFor(p, req.ChestId); c != nil {
		p.openChest = c.ID
		w.sendChest(p, c)
	}
}

func (w *World) handleTakeChest(p *Player, req *pb.TakeChestRequest) {
	c := w.chestFor(p, req.ChestId)
	if c == nil {
		return
	}
	takeGold := req.TakeGold || req.Index == -1
	if takeGold && c.gold > 0 {
		p.gold += c.gold
		w.sendSystem(p, fmt.Sprintf("+%s Gold", binlik(c.gold)))
		c.gold = 0
		p.stateDirty = true
	}
	take := func(i int) bool {
		ic := c.items[i]
		it := w.data.Items[ic.Item]
		n := p.inv.Add(w.data, ic.Item, ic.Count)
		if n > 0 {
			p.invDirty = true
			w.sendSystem(p, "Eşya: "+it.Ad)
		}
		c.items[i].Count -= n
		return c.items[i].Count == 0
	}
	full := false
	switch {
	case req.Index == -1:
		for i := range c.items {
			if !take(i) {
				full = true
			}
		}
	case req.Index >= 0 && int(req.Index) < len(c.items):
		full = !take(int(req.Index))
	}
	kept := c.items[:0]
	for _, ic := range c.items {
		if ic.Count > 0 {
			kept = append(kept, ic)
		}
	}
	c.items = kept
	if full {
		w.sendError(p, pb.ResultCode_ERR_INVENTORY_FULL, "envanterin dolu")
	}
	if c.gold == 0 && len(c.items) == 0 {
		w.removeChest(c)
		return
	}
	w.sendChest(p, c)
}
