package game

// Grid, haritayı eşit karelere böler. Her oyuncu sadece kendi karesi ve çevresindeki
// karelerdeki varlıkları görür (ilgi alanı / AOI). Böylece 3.000 oyuncu olsa bile her
// oyuncuya sadece yakınındakilerin bilgisi gider.
type Grid struct {
	minX, minZ float32
	maxX, maxZ float32
	cellSize   float32
	cols, rows int
	cells      [][]*Entity
	layers     map[int32]*Grid // örnek (instance) katmanları: inst → kendi kareleri (Jungle odaları)
}

func NewGrid(minX, minZ, maxX, maxZ, cellSize float32) *Grid {
	cols := int((maxX-minX)/cellSize) + 1
	rows := int((maxZ-minZ)/cellSize) + 1
	return &Grid{
		minX: minX, minZ: minZ, maxX: maxX, maxZ: maxZ,
		cellSize: cellSize, cols: cols, rows: rows,
		cells: make([][]*Entity, cols*rows),
	}
}

func (g *Grid) InBounds(x, z float32) bool {
	return x >= g.minX && x <= g.maxX && z >= g.minZ && z <= g.maxZ
}

// Clamp, konumu harita sınırları içine çeker.
func (g *Grid) Clamp(x, z float32) (float32, float32) {
	return min(max(x, g.minX), g.maxX), min(max(z, g.minZ), g.maxZ)
}

func (g *Grid) cellXZ(x, z float32) (int, int) {
	cx := int((x - g.minX) / g.cellSize)
	cz := int((z - g.minZ) / g.cellSize)
	return min(max(cx, 0), g.cols-1), min(max(cz, 0), g.rows-1)
}

// AddLayer: inst numaralı örnek için ayrı bir katman açar (yalnız verilen sınırları kapsar). Bir katmandaki
// varlıklar yalnız aynı katmandakileri görür; ana dünya (inst 0) onları hiç görmez.
func (g *Grid) AddLayer(inst int32, minX, minZ, maxX, maxZ float32) {
	if g.layers == nil {
		g.layers = map[int32]*Grid{}
	}
	g.layers[inst] = NewGrid(minX, minZ, maxX, maxZ, g.cellSize)
}

// RemoveLayer: örneğin katmanını kaldırır (içinde varlık kalmamış olmalı).
func (g *Grid) RemoveLayer(inst int32) { delete(g.layers, inst) }

// Layers: açık örnek katmanı sayısı.
func (g *Grid) Layers() int { return len(g.layers) }

// at: inst'in katmanı (0 ya da bilinmeyen inst: ana dünya).
func (g *Grid) at(inst int32) *Grid {
	if inst != 0 {
		if l := g.layers[inst]; l != nil {
			return l
		}
	}
	return g
}

func (g *Grid) Add(e *Entity) {
	g = g.at(e.inst)
	e.cellGrid = g
	cx, cz := g.cellXZ(e.X, e.Z)
	idx := cz*g.cols + cx
	e.cell = idx
	e.cellPos = len(g.cells[idx])
	g.cells[idx] = append(g.cells[idx], e)
}

func (g *Grid) Remove(e *Entity) {
	if e.cell < 0 {
		return
	}
	if e.cellGrid != nil {
		g = e.cellGrid // eklendiği katman (sonradan kapanmış olsa da)
	}
	c := g.cells[e.cell]
	last := len(c) - 1
	moved := c[last]
	c[e.cellPos] = moved
	moved.cellPos = e.cellPos
	c[last] = nil
	g.cells[e.cell] = c[:last]
	e.cell = -1
	e.cellGrid = nil
}

// Moved, varlığın konumu değiştikten sonra çağrılır; gerekirse karesini değiştirir.
func (g *Grid) Moved(e *Entity) {
	l := g.at(e.inst)
	cx, cz := l.cellXZ(e.X, e.Z)
	if cz*l.cols+cx != e.cell || e.cellGrid != l {
		g.Remove(e)
		g.Add(e)
	}
}

// ForEachNear, inst örneğinde (0: ana dünya) (x,z) noktasının karesi ve çevresindeki radius kadar karedeki
// tüm varlıkları gezer.
func (g *Grid) ForEachNear(inst int32, x, z float32, radius int, fn func(*Entity)) {
	g = g.at(inst)
	cx, cz := g.cellXZ(x, z)
	for iz := max(cz-radius, 0); iz <= min(cz+radius, g.rows-1); iz++ {
		row := iz * g.cols
		for ix := max(cx-radius, 0); ix <= min(cx+radius, g.cols-1); ix++ {
			for _, e := range g.cells[row+ix] {
				fn(e)
			}
		}
	}
}

// instOf: varlık numarasının örneği (oyuncu, canavar ya da sandık; bulunamazsa 0, ana dünya).
func (w *World) instOf(id uint32) int32 {
	if id == 0 {
		return 0
	}
	if p := w.players[id]; p != nil {
		return p.inst
	}
	if m := w.monsters[id]; m != nil {
		return m.inst
	}
	if c := w.chests[id]; c != nil {
		return c.inst
	}
	return 0
}

// setInst: varlığı başka bir örneğe taşır (AOI'de görünürlüğü bir sonraki tick'te yenilenir).
func (w *World) setInst(e *Entity, inst int32) {
	if e.inst == inst {
		return
	}
	if e.cell >= 0 {
		w.grid.Remove(e)
		e.inst = inst
		w.grid.Add(e)
		return
	}
	e.inst = inst
}
