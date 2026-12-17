package terrain

import (
	"container/heap"
	"math"
)

// FindPath, haritanın kendi koordinatında (x0, z0)'dan (x1, z1)'e yürünebilir karelerden bir yol arar (A*, 8 yön;
// çapraz adımda iki yandaki kare de açık olmalı, duvarın köşesinden sızılmaz). Varış yürünemiyorsa 12 m içindeki en
// yakın yürünebilir noktaya gidilir. Dönen noktalar düzleştirilmiştir: aralarında düz yürünür (PathWalkable),
// ilki başlangıç değil ilk dönemeçtir, sonuncusu varış. maxNodes açılan kare sınırıdır (0 = 80 000); yol bulunamazsa
// ok = false. Sunucudaki test botları (game/testbots.go) kaya yığınlarını ve kamp surlarını dolaşmak için kullanır.
func (g *Grid) FindPath(x0, z0, x1, z1 float32, maxNodes int) ([][2]float32, bool) {
	if !g.Walkable(x0, z0) {
		var ok bool
		if x0, z0, ok = g.Nearest(x0, z0, 6); !ok {
			return nil, false
		}
	}
	if !g.Walkable(x1, z1) {
		var ok bool
		if x1, z1, ok = g.Nearest(x1, z1, 12); !ok {
			return nil, false
		}
	}
	if g.PathWalkable(x0, z0, x1, z1) {
		return [][2]float32{{x1, z1}}, true
	}
	if maxNodes <= 0 {
		maxNodes = 80000
	}
	n := g.N
	si, sj := int(x0/CellSize), int(z0/CellSize)
	ti, tj := int(x1/CellSize), int(z1/CellSize)
	start, goal := sj*n+si, tj*n+ti
	open := func(i, j int) bool { return i >= 0 && j >= 0 && i < n && j < n && !g.blocked[j*n+i] }
	h := func(c int) float64 {
		dx, dz := math.Abs(float64(c%n-ti)), math.Abs(float64(c/n-tj))
		return math.Max(dx, dz) + (math.Sqrt2-1)*math.Min(dx, dz)
	}
	cost := map[int]float64{start: 0}
	from := map[int]int{}
	pq := &nodeHeap{{c: start, f: h(start)}}
	closed := map[int]bool{}
	found := false
	for pq.Len() > 0 && len(closed) < maxNodes {
		cur := heap.Pop(pq).(node)
		if closed[cur.c] {
			continue
		}
		if cur.c == goal {
			found = true
			break
		}
		closed[cur.c] = true
		ci, cj := cur.c%n, cur.c/n
		for dj := -1; dj <= 1; dj++ {
			for di := -1; di <= 1; di++ {
				if di == 0 && dj == 0 {
					continue
				}
				ni, nj := ci+di, cj+dj
				if !open(ni, nj) || (di != 0 && dj != 0 && (!open(ci+di, cj) || !open(ci, cj+dj))) {
					continue
				}
				nc := nj*n + ni
				if closed[nc] {
					continue
				}
				step := 1.0
				if di != 0 && dj != 0 {
					step = math.Sqrt2
				}
				if c, seen := cost[nc]; !seen || cost[cur.c]+step < c {
					cost[nc] = cost[cur.c] + step
					from[nc] = cur.c
					heap.Push(pq, node{c: nc, f: cost[nc] + h(nc)})
				}
			}
		}
	}
	if !found {
		return nil, false
	}
	// Kare merkezlerinden geriye doğru yol; ilk ve son nokta gerçek başlangıç ve varış.
	var cells [][2]float32
	for c := goal; c != start; c = from[c] {
		cells = append(cells, [2]float32{(float32(c%n) + 0.5) * CellSize, (float32(c/n) + 0.5) * CellSize})
	}
	pts := make([][2]float32, 0, len(cells)+1)
	for k := len(cells) - 1; k >= 1; k-- { // goal karesinin merkezi yerine gerçek varış
		pts = append(pts, cells[k])
	}
	pts = append(pts, [2]float32{x1, z1})
	// Düzleştir: bulunduğun noktadan düz görülebilen en uzak noktaya atla.
	out := make([][2]float32, 0, 8)
	ax, az := x0, z0
	for k := 0; k < len(pts); {
		far := k
		for m := k + 1; m < len(pts); m++ {
			if g.PathWalkable(ax, az, pts[m][0], pts[m][1]) {
				far = m
			} else if m-far > 12 { // çok ileride görünür nokta aramayı kes
				break
			}
		}
		out = append(out, pts[far])
		ax, az = pts[far][0], pts[far][1]
		k = far + 1
	}
	return out, true
}

type node struct {
	c int
	f float64
}

type nodeHeap []node

func (h nodeHeap) Len() int           { return len(h) }
func (h nodeHeap) Less(i, j int) bool { return h[i].f < h[j].f }
func (h nodeHeap) Swap(i, j int)      { h[i], h[j] = h[j], h[i] }
func (h *nodeHeap) Push(x any)        { *h = append(*h, x.(node)) }
func (h *nodeHeap) Pop() any {
	old := *h
	x := old[len(old)-1]
	*h = old[:len(old)-1]
	return x
}
