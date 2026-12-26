package gamedata

// Lav gölleri, bataklık su birikintileri ve canavarların ortam kontrolü.
//
// Bataklığın su birikintileri istemcide yine zemin gölgelendiricisinde, istemcinin açılışta ürettiği gürültü
// dokusundan (Nature.Noise: FastNoiseLite, tohum 1337, 512×512, L8) okunur. Sunucu aynı dokuyu
// data/arazi/su_gurultu.l8'den okur (Godot 4.8'de aynı kodla üretilip ham bayt olarak kaydedildi;
// Nature.Noise değişirse bu dosya da yeniden üretilmeli). Su: w = nBig*0,55 + nMid*0,45 - yükseklik*0,12 > 1 - 0,3.
//
// Kül Dağları'nın lav gölleri istemcide zemin gölgelendiricisinde çizilir (client-godot/Doga/zemin_ortak.gdshaderinc,
// water_glow > 0; Nature.cs LavAlani aynısını hesaplar). Sunucu da canavarı lava koymamak (ya da ateş canavarını lav
// kıyısına koymak) için aynı formülü burada hesaplar. Gölgelendiricideki formül değişirse burayı da değiştir.
// Fark: gölgelendirici yolun kenarını küçük bir gürültüyle (doku) oynatır, burada oynatılmaz; kıyıda birkaç metrelik
// fark olabilir, bu yüzden lav kontrolünde küçük bir pay bırakılır (lavEsik).

import (
	"fmt"
	"math"
	"os"
	"path/filepath"

	"mmo/internal/terrain"
)

// OrtamLav: canavarlar.yaml → ortam: lav. Lav kıyısında doğar ve lavın içinde durabilir.
// OrtamSu: ortam: su. Su kenarında doğar ve suyun içinde durabilir.
const (
	OrtamLav = "lav"
	OrtamSu  = "su"
)

const (
	suMiktar = 0.3  // Nature.cs Bataklık teması: Water = 0.3
	suEsik   = 0.03 // sıradan canavar için pay (ıslak kıyı)
	suDosya  = "su_gurultu.l8"
	suYol    = 7.0 // yolun ve omzunun yarı genişliği (Nature.cs Bataklık: PathWidth 4,5 + omuz)
)

const (
	lavMiktar = 0.28 // Nature.cs Kul teması: Water = 0.28 (21.12.2026: 0,3 → 0,28, lav alanı yarıya indi)
	lavYol    = 6.0  // Nature.cs Kul teması: PathWidth
	lavEsik   = 0.04 // sıradan canavar için pay (kıyı şeridi + yol gürültüsü)
)

func fract(x float64) float64 { return x - math.Floor(x) }

func hash12(x, y float64) float64 {
	a, b, c := fract(x*0.1031), fract(y*0.1031), fract(x*0.1031)
	dd := a*(b+33.33) + b*(c+33.33) + c*(a+33.33)
	a, b, c = a+dd, b+dd, c+dd
	return fract((a + b) * c)
}

func pmod289(a float64) float64 { return a - 289*math.Floor(a/289) }

func vnoise(x, y float64) float64 {
	ix, iy := math.Floor(x), math.Floor(y)
	fx, fy := x-ix, y-iy
	ux, uy := fx*fx*(3-2*fx), fy*fy*(3-2*fy)
	i0x, i0y, i1x, i1y := pmod289(ix), pmod289(iy), pmod289(ix+1), pmod289(iy+1)
	mix := func(a, b, t float64) float64 { return a + (b-a)*t }
	return mix(mix(hash12(i0x, i0y), hash12(i1x, i0y), ux), mix(hash12(i0x, i1y), hash12(i1x, i1y), ux), uy)
}

func smoothstep(e0, e1, x float64) float64 {
	t := math.Max(0, math.Min(1, (x-e0)/(e1-e0)))
	return t * t * (3 - 2*t)
}

// lavDegeri: gölgelendiricideki w (dünya koordinatı wx, wz; zemin yüksekliği wy; kuzey-güney yolunun x'i roadX).
// w > 1 - lavMiktar ise lav.
func lavDegeri(wx, wz, wy, roadX float64) float64 {
	w := vnoise(wx*0.012, wz*0.012)*0.6 - math.Max(-2.5, math.Min(3, wy))*0.04
	if w+0.4 > 1-lavMiktar-0.03 {
		w += vnoise(wx*0.03+3.1, wz*0.03+3.1)*0.28 + vnoise(wx*0.11+5.3, wz*0.11+5.3)*0.12
	}
	d := math.Abs(wx - roadX)
	w -= (1 - smoothstep(lavYol*0.5+3, lavYol*0.5+12, d)) * 0.2
	return w
}

// buildLava, Lav haritasının 2 m'lik ızgarasında lav olan kareleri işaretler (yürünmeyen kareler sayılmaz).
func (h *Harita) buildLava() {
	h.lavGrid = nil
	if !h.Lav || h.Terrain == nil || h.TerrainDef == nil {
		return
	}
	if hm := h.TerrainDef.HM; hm != nil { // elle yontulan arazi: lavın yeri dosyada (yürünmez; kıyısı NearLava ile bulunur)
		h.lavGrid = maskeIzgarasi(hm, terrain.MaskeLav)
		return
	}
	if g, ok := h.memoGrid("lav"); ok {
		h.lavGrid = g
		return
	}
	defer func() { h.memoStore("lav", h.lavGrid) }()
	n := int(h.Size / terrain.CellSize)
	h.lavGrid = make([]bool, n*n)
	roadX := float64(h.OffX + h.Size/2)
	for j := 0; j < n; j++ {
		for i := 0; i < n; i++ {
			x, z := (float64(i)+0.5)*terrain.CellSize, (float64(j)+0.5)*terrain.CellSize
			if !h.Terrain.Walkable(float32(x), float32(z)) {
				continue
			}
			w := lavDegeri(x+float64(h.OffX), z, h.TerrainDef.Height(x, z), roadX)
			h.lavGrid[j*n+i] = w > 1-lavMiktar-lavEsik
		}
	}
}

// maskeIzgarasi: yükseklik haritasının maskesinde bit'i yanan kareler; hiç yoksa nil.
func maskeIzgarasi(hm *terrain.Heightmap, bit uint8) []bool {
	if !hm.Yontu {
		return nil
	}
	var g []bool
	for i, m := range hm.Mask {
		if m&bit != 0 {
			if g == nil {
				g = make([]bool, len(hm.Mask))
			}
			g[i] = true
		}
	}
	return g
}

// memoGrid, memoStore: lav ve su ızgaralarının test önbelleği (terrain.Memo; oyunda kapalı). Izgaralar yüklendikten sonra
// değişmez, kopyalanmadan paylaşılır.
func (h *Harita) memoGrid(kind string) ([]bool, bool) {
	if terrain.Memo == nil {
		return nil, false
	}
	v, ok := terrain.Memo.Load(h.memoKey(kind))
	if !ok {
		return nil, false
	}
	return v.([]bool), true
}

func (h *Harita) memoStore(kind string, g []bool) {
	if terrain.Memo != nil {
		terrain.Memo.Store(h.memoKey(kind), g)
	}
}

func (h *Harita) memoKey(kind string) string {
	return fmt.Sprintf("%s/%v/%s", kind, h.OffX, h.TerrainDef.Key())
}

// lavAt: haritanın kendi koordinatında (x, z) lav (ya da lav kıyısı) mı.
func (h *Harita) lavAt(x, z float32) bool { return gridAt(h, h.lavGrid, x, z) }

// Lava: dünya koordinatında (x, z) lav ya da lav kıyısı mı (lavsız haritalarda hep false).
func (d *Data) Lava(x, z float32) bool {
	h := d.MapAt(x, z)
	return h != nil && h.lavAt(x-h.OffX, z)
}

// NearLava: (x, z)'nin r metre çevresinde lav var mı (kabaca: merkez ve iki halkada 8'er nokta).
func (d *Data) NearLava(x, z, r float32) bool {
	h := d.MapAt(x, z)
	if h == nil || h.lavGrid == nil {
		return false
	}
	return ringAny(x-h.OffX, z, r, h.lavAt)
}

// SuitsMonster: canavar (x, z)'de doğabilir / dolaşabilir mi (ortam kuralı; yürünebilirliğe bakmaz).
// Sıradan canavar lava ve suya girmez. Lav canavarı lavda, su canavarı suda da durabilir (kıyıyı tercih etmeleri
// doğma noktası seçiminde).
func (d *Data) SuitsMonster(m *Monster, x, z float32) bool {
	h := d.MapAt(x, z)
	if h == nil {
		return true
	}
	lx := x - h.OffX
	if h.lavAt(lx, z) && (m == nil || m.Ortam != OrtamLav) {
		return false
	}
	if h.suAt(lx, z) && (m == nil || m.Ortam != OrtamSu) {
		return false
	}
	return true
}

// NearHabitat: canavarın sevdiği zemin (lav ya da su) (x, z)'nin r metre çevresinde var mı; ortamı olmayan için hep true.
func (d *Data) NearHabitat(m *Monster, x, z, r float32) bool {
	if m == nil {
		return true
	}
	switch m.Ortam {
	case OrtamLav:
		return d.NearLava(x, z, r)
	case OrtamSu:
		return d.NearWater(x, z, r)
	}
	return true
}

// Water: dünya koordinatında (x, z) su ya da ıslak kıyı mı (susuz haritalarda hep false).
func (d *Data) Water(x, z float32) bool {
	h := d.MapAt(x, z)
	return h != nil && h.suAt(x-h.OffX, z)
}

// NearWater: (x, z)'nin r metre çevresinde su var mı.
func (d *Data) NearWater(x, z, r float32) bool {
	h := d.MapAt(x, z)
	if h == nil || h.suGrid == nil {
		return false
	}
	return ringAny(x-h.OffX, z, r, h.suAt)
}

func ringAny(lx, z, r float32, at func(x, z float32) bool) bool {
	if at(lx, z) {
		return true
	}
	for _, rr := range []float32{r * 0.5, r} {
		for k := 0; k < 8; k++ {
			a := float64(k) * math.Pi / 4
			if at(lx+rr*float32(math.Cos(a)), z+rr*float32(math.Sin(a))) {
				return true
			}
		}
	}
	return false
}

func (h *Harita) suAt(x, z float32) bool { return gridAt(h, h.suGrid, x, z) }

func gridAt(h *Harita, g []bool, x, z float32) bool {
	if g == nil || x < 0 || z < 0 {
		return false
	}
	n := int(h.Size / terrain.CellSize)
	i, j := int(x/terrain.CellSize), int(z/terrain.CellSize)
	if i >= n || j >= n {
		return false
	}
	return g[j*n+i]
}

// suGurultu: istemcinin gürültü dokusu (512×512, 0..255); ilk kullanımda okunur.
var suGurultu []byte

// dokuOku: gölgelendiricinin texture(noise_tex, uv).r'si: tekrar eden, iki doğrusal ara değerli okuma.
func dokuOku(u, v float64) float64 {
	const n = 512
	x, y := u*n-0.5, v*n-0.5
	x0, y0 := math.Floor(x), math.Floor(y)
	tx, ty := x-x0, y-y0
	px := func(i, j float64) float64 {
		ii, jj := int(i)%n, int(j)%n
		if ii < 0 {
			ii += n
		}
		if jj < 0 {
			jj += n
		}
		return float64(suGurultu[jj*n+ii]) / 255
	}
	a := px(x0, y0) + (px(x0+1, y0)-px(x0, y0))*tx
	b := px(x0, y0+1) + (px(x0+1, y0+1)-px(x0, y0+1))*tx
	return a + (b-a)*ty
}

// buildSu, Su haritasının 2 m'lik ızgarasında su olan kareleri işaretler.
func (d *Data) buildSu(h *Harita, bad func(string, ...any)) {
	h.suGrid = nil
	if h.TerrainDef != nil && h.TerrainDef.HM != nil { // Kızıl Kanyon'un nehri: sığ, yürünür; sıradan canavar içinde doğmaz
		h.suGrid = maskeIzgarasi(h.TerrainDef.HM, terrain.MaskeSu)
		return
	}
	if !h.Su || h.Terrain == nil || h.TerrainDef == nil {
		return
	}
	if suGurultu == nil {
		b, err := os.ReadFile(filepath.Join(d.dir, "arazi", suDosya))
		if err != nil || len(b) != 512*512 {
			bad("haritalar.yaml: %s: su: true ama arazi/%s okunamadı (512×512 bayt olmalı): %v", h.Kod, suDosya, err)
			return
		}
		suGurultu = b
	}
	if g, ok := h.memoGrid("su"); ok {
		h.suGrid = g
		return
	}
	defer func() { h.memoStore("su", h.suGrid) }()
	n := int(h.Size / terrain.CellSize)
	h.suGrid = make([]bool, n*n)
	for j := 0; j < n; j++ {
		for i := 0; i < n; i++ {
			x, z := (float64(i)+0.5)*terrain.CellSize, (float64(j)+0.5)*terrain.CellSize
			if !h.Terrain.Walkable(float32(x), float32(z)) {
				continue
			}
			if math.Abs(x-float64(h.Size)/2) < suYol { // kuzey-güney yolu suyun üstünden geçer (gölgelendiricide yol üstte)
				continue
			}
			wx := x + float64(h.OffX)
			w := dokuOku(wx*0.0035, z*0.0035)*0.55 + dokuOku(wx*0.013+0.31, z*0.013+0.31)*0.45 -
				math.Max(-2.5, math.Min(3, h.TerrainDef.Height(x, z)))*0.12
			h.suGrid[j*n+i] = w > 1-suMiktar-suEsik
		}
	}
}

// checkOrtam: her bölgenin zemininin canavarlarına uyup uymadığını Uyarilar'a yazar (oyun yine açılır;
// "gameserver -check-data" gösterir). Kurallar: sıradan canavarın bölgesinin %25'ten fazlası lav ya da su olmamalı;
// lav (su) canavarının bölgesinde ya da 15 m çevresinde lav (su) olmalı; bölgenin en az %60'ı yürünebilir olmalı.
func (d *Data) checkOrtam(h *Harita) {
	for _, a := range d.Areas {
		if a.Harita != h.Kod || a.Yaricap < 6 {
			continue
		}
		cx := a.X - h.OffX
		var n, walk, lava, lavaNear, water, waterNear int
		for x := cx - a.Yaricap - 15; x <= cx+a.Yaricap+15; x += 2 {
			for z := a.Z - a.Yaricap - 15; z <= a.Z+a.Yaricap+15; z += 2 {
				dd := float32(math.Hypot(float64(x-cx), float64(z-a.Z)))
				if dd > a.Yaricap+15 {
					continue
				}
				l, su := h.lavAt(x, z), h.suAt(x, z)
				if l {
					lavaNear++
				}
				if su {
					waterNear++
				}
				if dd > a.Yaricap {
					continue
				}
				n++
				if h.Terrain.Walkable(x, z) {
					walk++
					if l {
						lava++
					}
					if su {
						water++
					}
				}
			}
		}
		if n == 0 {
			continue
		}
		where := fmt.Sprintf("bolgeler.yaml: %s: %s bölgesi (%.0f, %.0f)", h.Kod, a.Canavar, cx, a.Z)
		if walk*100 < n*60 {
			d.Uyarilar = append(d.Uyarilar, fmt.Sprintf("%s: yalnız %%%d'i yürünebilir (dağ/uçurum/su); bölgeyi düz bir yere kaydır", where, walk*100/n))
		}
		for _, mb := range a.Mobs() {
			m := d.Monsters[mb.Canavar]
			if m == nil {
				continue
			}
			switch {
			case m.Ortam == OrtamLav && h.Lav && lavaNear == 0:
				d.Uyarilar = append(d.Uyarilar, fmt.Sprintf("%s: %s lav canavarı ama çevresinde lav yok; lav gölünün kıyısına kaydır", where, m.Ad))
			case m.Ortam == OrtamLav && !h.Lav:
				d.Uyarilar = append(d.Uyarilar, fmt.Sprintf("%s: %s lav canavarı ama haritada lav yok (haritalar.yaml → lav)", where, m.Ad))
			case m.Ortam != OrtamLav && walk > 0 && lava*100 > walk*25:
				d.Uyarilar = append(d.Uyarilar, fmt.Sprintf("%s: %s için bölgenin %%%d'i lav; lav dışına kaydır", where, m.Ad, lava*100/walk))
			case m.Ortam == OrtamSu && h.Su && waterNear == 0:
				d.Uyarilar = append(d.Uyarilar, fmt.Sprintf("%s: %s su canavarı ama çevresinde su yok; su birikintisinin kıyısına kaydır", where, m.Ad))
			case m.Ortam == OrtamSu && !h.Su:
				d.Uyarilar = append(d.Uyarilar, fmt.Sprintf("%s: %s su canavarı ama haritada su yok (haritalar.yaml → su)", where, m.Ad))
			case m.Ortam != OrtamSu && walk > 0 && water*100 > walk*25:
				d.Uyarilar = append(d.Uyarilar, fmt.Sprintf("%s: %s için bölgenin %%%d'i su; sudan uzağa kaydır", where, m.Ad, water*100/walk))
			}
		}
	}
}
