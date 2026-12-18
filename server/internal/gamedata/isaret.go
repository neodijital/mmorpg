package gamedata

import (
	"fmt"
	"math"
	"sort"

	"mmo/internal/terrain"
)

// İşaret yapıları: her bölgede uzaktan görünen 2-3 büyük model (yıkık katedral, çökmüş kule, taş kemer, devasa ağaç,
// kül kaplı tapınak). Çeşitler haritalar.yaml → isaret_yapilari, yerleri her haritanın isaretler listesinde.
//
// Kurallar (sunucunun yürünebilir alanıyla aynı):
//   - Yapının oturduğu daire (yaricap) baştan sona yürünebilir zeminde olmalı (dağ, uçurum, sur, nehir yok) ve
//     çok eğimli olmamalı; yol, giriş, geçit, tüccar, kamp, şehir, canavar bölgesi ve boss yerine değmemeli.
//   - Uyan yapının dairesi yürünmez olur (sekizgen, üç kutu: TerrainDef.blocks). İstemci aynı kutuları alır,
//     karakter yapının içinden geçmez.
//   - Modeli henüz yazılmamış çeşit (model: "") ya da kurala uymayan yer atlanır: oyun açılır, Uyarilar'a yazılır
//     (gameserver açılışta günlüğe, --check-data ekrana döker). Böylece modelsiz yapı görünmez duvar bırakmaz.

// IsaretYapi: bir işaret yapısı çeşidi (haritalar.yaml → isaret_yapilari).
type IsaretYapi struct {
	Ad      string  `yaml:"ad"`
	Model   string  `yaml:"model"`   // client-godot/Doga/Bitki/<model>.obj (dokulu, Kit_ ile başlar); boşsa model yok
	Olcek   float32 `yaml:"olcek"`   // modelin en büyük boyu (m); OBJ'ler en büyük boyu 1 olacak şekilde kaydedilir
	Yaricap float32 `yaml:"yaricap"` // yürünmez yapılan dairenin yarıçapı (m)
	Gom     float32 `yaml:"gom"`     // modelin zemine gömülen kısmı (m; yamaçta tabanı havada kalmasın)
	// Ayaklar: yazılırsa bütün daire değil yalnız bu ayaklar yürünmez (taş kemerin altından geçilir).
	// [x, z] m, yapının ortasına göre, dönmeden önce (yon ile birlikte döner); her ayak ayak_yaricap'lık daire.
	Ayaklar     [][2]float32 `yaml:"ayaklar"`
	AyakYaricap float32      `yaml:"ayak_yaricap"`
}

// Isaret: haritadaki bir işaret yapısı (haritanın kendi koordinatı). yon: derece, modelin dönüşü (Y ekseni).
type Isaret struct {
	Yapi string  `yaml:"yapi"`
	X    float32 `yaml:"x"`
	Z    float32 `yaml:"z"`
	Yon  float32 `yaml:"yon"`
}

// IsaretYeri: kurallara uyan, modeli olan ve haritaya konan işaret (istemciye de gider).
type IsaretYeri struct {
	Yapi, Model                    string
	X, Z, Yon, Olcek, Yaricap, Gom float32
}

// isaretBlocks: dairenin yürünmez kutuları (iç teğet sekizgen: iki dikdörtgen ve bir kare, biraz içeriden).
func isaretBlocks(x, z, r float32) []terrain.Box {
	r -= 0.4
	a := r * 0.414 // sekizgenin kenarının yarısı
	k := r * 0.707
	return []terrain.Box{
		{MinX: x - r, MinZ: z - a, MaxX: x + r, MaxZ: z + a},
		{MinX: x - a, MinZ: z - r, MaxX: x + a, MaxZ: z + r},
		{MinX: x - k, MinZ: z - k, MaxX: x + k, MaxZ: z + k},
	}
}

// placeIsaretler, haritanın işaret yapılarını denetler; uyanları haritaya koyar (yürünmez kutular def.Blocks'a ve
// ızgaraya eklenir), uymayanları Uyarilar'a yazar. Izgara (h.Terrain) işaretler olmadan kurulmuş olmalı.
// cityR: şehir bu haritadaysa güvenli alanın yarıçapı (0: şehir yok).
func (d *Data) placeIsaretler(h *Harita, cityR float32, bad func(string, ...any)) {
	if len(h.Isaretler) == 0 || h.Terrain == nil {
		return
	}
	s := d.Genel.Sehir
	def := h.TerrainDef
	type circle struct {
		x, z, r float32
		what    string
	}
	var keep []circle
	keep = append(keep, circle{h.Giris[0], h.Giris[1], 25, "giriş"})
	for _, g := range h.Gecitler {
		keep = append(keep, circle{g.X - h.OffX, g.Z, 25, "geçit"})
	}
	if t := h.Tuccar; t != nil {
		keep = append(keep, circle{t.X - h.OffX, t.Z, 25, "tüccar"})
	}
	for _, c := range h.Kamplar {
		r := float32(50)
		if h.KampSuru.Yari > 0 {
			r = max(r, h.KampSuru.Yari*1.42+10)
		}
		keep = append(keep, circle{c[0], c[1], r, "kamp"})
	}
	if cityR > 0 {
		keep = append(keep, circle{s.X - h.OffX, s.Z, cityR + 10, "şehir"})
	}
	for _, ar := range d.Areas {
		if ar.Harita == h.Kod {
			keep = append(keep, circle{ar.X - h.OffX, ar.Z, ar.Yaricap + 5, ar.Canavar + " bölgesi"})
		}
	}
	for _, b := range d.Bosses {
		if b.Harita == h.Kod {
			keep = append(keep, circle{b.X - h.OffX, b.Z, 35, "boss yeri"})
		}
	}
	uyar := func(i int, is Isaret, format string, a ...any) {
		d.Uyarilar = append(d.Uyarilar, fmt.Sprintf("haritalar.yaml: %s: isaretler %d (%s, %.0f, %.0f): ",
			h.Kod, i+1, is.Yapi, is.X, is.Z)+fmt.Sprintf(format, a...))
	}
	var placed []IsaretYeri
	var blocks []terrain.Box
	for i, is := range h.Isaretler {
		y, ok := d.IsaretYapilari[is.Yapi]
		if !ok {
			bad("haritalar.yaml: %s: isaretler %d: yapi %q isaret_yapilari'nda yok", h.Kod, i+1, is.Yapi)
			continue
		}
		if y.Model == "" {
			uyar(i, is, "modeli henüz yok, atlandı")
			continue
		}
		r := y.Yaricap
		if is.X < r || is.Z < r || is.X > h.Size-r || is.Z > h.Size-r {
			uyar(i, is, "harita dışına taşıyor, atlandı")
			continue
		}
		// Daire baştan sona yürünebilir olmalı (yapı dağa, uçuruma, nehre, sura binmesin).
		ok = true
		lo, hi := math.Inf(1), math.Inf(-1)
		for _, rr := range []float32{0, r * 0.5, r} {
			n := 1
			if rr > 0 {
				n = 16
			}
			for k := 0; k < n; k++ {
				a := float64(k) / float64(n) * 2 * math.Pi
				px, pz := is.X+rr*float32(math.Cos(a)), is.Z+rr*float32(math.Sin(a))
				if !h.Terrain.Walkable(px, pz) {
					ok = false
				}
				hv := def.Height(float64(px), float64(pz))
				lo, hi = math.Min(lo, hv), math.Max(hi, hv)
			}
		}
		if !ok {
			uyar(i, is, "yürünemeyen yere (dağ, uçurum, su, sur) değiyor, atlandı")
			continue
		}
		if fark := float32(hi - lo); fark > max(3, r*0.6) {
			uyar(i, is, "zemin çok eğimli (%.1f m fark), atlandı", fark)
			continue
		}
		for _, k := range keep {
			if dist32(is.X, is.Z, k.x, k.z) < k.r+r {
				uyar(i, is, "%s alanına değiyor, atlandı", k.what)
				ok = false
				break
			}
		}
		if !ok {
			continue
		}
		for _, rd := range def.Roads {
			if segDist32(is.X, is.Z, rd) < r+rd.W+6 {
				uyar(i, is, "yola değiyor, atlandı")
				ok = false
				break
			}
		}
		if !ok {
			continue
		}
		for _, p := range placed {
			if dist32(is.X, is.Z, p.X, p.Z) < r+p.Yaricap+10 {
				uyar(i, is, "başka bir işaret yapısına çok yakın, atlandı")
				ok = false
				break
			}
		}
		if !ok {
			continue
		}
		placed = append(placed, IsaretYeri{Yapi: is.Yapi, Model: y.Model, X: is.X, Z: is.Z, Yon: is.Yon,
			Olcek: y.Olcek, Yaricap: r, Gom: y.Gom})
		if len(y.Ayaklar) > 0 {
			sn, cs := math.Sincos(float64(is.Yon) * math.Pi / 180)
			for _, a := range y.Ayaklar {
				// Godot'daki Y dönüşüyle aynı: x' = x cos + z sin, z' = -x sin + z cos.
				ax := a[0]*float32(cs) + a[1]*float32(sn)
				az := -a[0]*float32(sn) + a[1]*float32(cs)
				blocks = append(blocks, isaretBlocks(is.X+ax, is.Z+az, y.AyakYaricap)...)
			}
		} else {
			blocks = append(blocks, isaretBlocks(is.X, is.Z, r)...)
		}
	}
	h.IsaretYerleri = placed
	if len(blocks) > 0 {
		def.Blocks = append(def.Blocks, blocks...)
		h.Terrain.AddBlocks(blocks)
	}
}

// loadIsaretYapilari: haritalar.yaml → isaret_yapilari denetimi.
func (d *Data) loadIsaretYapilari(m map[string]IsaretYapi, bad func(string, ...any)) {
	d.IsaretYapilari = map[string]IsaretYapi{}
	keys := make([]string, 0, len(m))
	for k := range m {
		keys = append(keys, k)
	}
	sort.Strings(keys)
	for _, k := range keys {
		y := m[k]
		if y.Yaricap <= 0 || y.Olcek <= 0 {
			bad("haritalar.yaml: isaret_yapilari: %s: olcek ve yaricap 0'dan büyük olmalı", k)
			continue
		}
		if len(y.Ayaklar) > 0 && y.AyakYaricap <= 0 {
			bad("haritalar.yaml: isaret_yapilari: %s: ayaklar yazılınca ayak_yaricap 0'dan büyük olmalı", k)
			continue
		}
		if y.Gom < 0 {
			y.Gom = 0
		}
		d.IsaretYapilari[k] = y
	}
}
