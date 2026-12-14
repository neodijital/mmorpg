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

func (g *Grid) Add(e *Entity) {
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
	c := g.cells[e.cell]
	last := len(c) - 1
	moved := c[last]
	c[e.cellPos] = moved
	moved.cellPos = e.cellPos
	c[last] = nil
	g.cells[e.cell] = c[:last]
	e.cell = -1
}

// Moved, varlığın konumu değiştikten sonra çağrılır; gerekirse karesini değiştirir.
func (g *Grid) Moved(e *Entity) {
	cx, cz := g.cellXZ(e.X, e.Z)
	if cz*g.cols+cx != e.cell {
		g.Remove(e)
		g.Add(e)
	}
}

// ForEachNear, (x,z) noktasının karesi ve çevresindeki radius kadar karedeki tüm varlıkları gezer.
func (g *Grid) ForEachNear(x, z float32, radius int, fn func(*Entity)) {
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
