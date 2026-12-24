package gamedata

import (
	"bytes"
	"encoding/json"
	"fmt"
	"math"
	"math/rand/v2"
	"os"
	"path/filepath"

	"gopkg.in/yaml.v3"

	"mmo/internal/terrain"
)

// Arazi: haritalar.yaml'da bir haritanın engebesi (tepeler, dağlar, yaylalar). Ayrıntı: haritalar.yaml başı.
type Arazi struct {
	Tohum       uint32      `yaml:"tohum"`
	Engebe      float32     `yaml:"engebe"`       // yumuşak dalgaların yüksekliği (m)
	Dag         float32     `yaml:"dag"`          // harita kenarındaki dağların yüksekliği (m)
	DagKalinlik float32     `yaml:"dag_kalinlik"` // kenar dağlarının içeri doğru genişliği (m)
	Tepe        int         `yaml:"tepe"`         // rastgele yerleştirilen tepe sayısı (üstüne çıkılır)
	IcDag       int         `yaml:"ic_dag"`       // rastgele dağ sayısı (zirvesine çıkılmaz)
	Yayla       int         `yaml:"yayla"`        // rastgele yayla/kaya kütlesi (kenarı uçurum)
	Cukur       int         `yaml:"cukur"`        // rastgele çukur (bataklık gölcüğü)
	Ozel        []AraziOzel `yaml:"ozel"`         // elle konan tepe/dağ/yayla/çukur
	Yolsuz      bool        `yaml:"yolsuz"`       // haritanın ortasından geçen kuzey-güney yolu (düzlenen şerit) olmasın
	// Hazır yükseklik haritası (data/arazi/ içinde, ör. aurelia.ada; tools/meshy/ada_kur.py üretir). Yazılırsa
	// yukarıdakilerin hepsi yok sayılır: arazi, şehrin düzlüğü dahil, dosyadan gelir. İstemcide aynı dosya olmalı.
	YukseklikHaritasi string `yaml:"yukseklik_haritasi"`
}

// AraziOzel: elle yerleştirilen tek bir yer şekli (haritanın kendi koordinatı).
type AraziOzel struct {
	Tur       string  `yaml:"tur"` // tepe, dag, yayla, cukur, duz (düzlenen alan; istemci içine ağaç/kaya koymaz)
	X         float32 `yaml:"x"`
	Z         float32 `yaml:"z"`
	Yaricap   float32 `yaml:"yaricap"`
	Yukseklik float32 `yaml:"yukseklik"`
}

// Sur: şehrin kalesi (genel.yaml → sehir.sur). Kare; dört yönde kapı.
type Sur struct {
	Yari      float32 `yaml:"yari"`      // merkezden surlara uzaklık (m); 0 = kale yok
	Kapi      float32 `yaml:"kapi"`      // kapı açıklığı (m)
	Kalinlik  float32 `yaml:"kalinlik"`  // sur kalınlığı (m)
	Yukseklik float32 `yaml:"yukseklik"` // sur yüksekliği (m, sadece görünüş)
}

var araziTur = map[string]int32{"tepe": terrain.KindHill, "dag": terrain.KindMount, "yayla": terrain.KindMesa, "cukur": terrain.KindHollow}

// CastleBlocks, surların ve kulelerin yürünemeyen kutuları (haritanın kendi koordinatı).
func CastleBlocks(cx, cz float32, s Sur) []terrain.Box {
	if s.Yari <= 0 {
		return nil
	}
	y, g, t := s.Yari, s.Kapi/2, s.Kalinlik/2
	var out []terrain.Box
	// Dört duvar, ortalarında kapı boşluğu.
	for _, side := range [][2]float32{{0, 1}, {0, -1}, {1, 0}, {-1, 0}} {
		if side[0] == 0 { // kuzey/güney: x boyunca uzanır
			z := cz + side[1]*y
			out = append(out, terrain.Box{MinX: cx - y, MinZ: z - t, MaxX: cx - g, MaxZ: z + t},
				terrain.Box{MinX: cx + g, MinZ: z - t, MaxX: cx + y, MaxZ: z + t})
			for _, sx := range []float32{-1, 1} { // kapı kuleleri
				tx := cx + sx*(g+3)
				out = append(out, terrain.Box{MinX: tx - 3, MinZ: z - 3, MaxX: tx + 3, MaxZ: z + 3})
			}
		} else {
			x := cx + side[0]*y
			out = append(out, terrain.Box{MinX: x - t, MinZ: cz - y, MaxX: x + t, MaxZ: cz - g},
				terrain.Box{MinX: x - t, MinZ: cz + g, MaxX: x + t, MaxZ: cz + y})
			for _, sz := range []float32{-1, 1} {
				tz := cz + sz*(g+3)
				out = append(out, terrain.Box{MinX: x - 3, MinZ: tz - 3, MaxX: x + 3, MaxZ: tz + 3})
			}
		}
	}
	for _, c := range [][2]float32{{-1, -1}, {1, -1}, {-1, 1}, {1, 1}} { // köşe kuleleri
		x, z := cx+c[0]*y, cz+c[1]*y
		out = append(out, terrain.Box{MinX: x - 4, MinZ: z - 4, MaxX: x + 4, MaxZ: z + 4})
	}
	return out
}

// campBlocks, PvP kamplarının surları (haritalar.yaml → kamp_suru; haritanın kendi koordinatı).
func campBlocks(h *Harita) []terrain.Box {
	var out []terrain.Box
	for _, k := range h.Kamplar {
		out = append(out, CastleBlocks(k[0], k[1], h.KampSuru)...)
	}
	return out
}

// Şehrin içindeki yapılar (evler, çeşmeler, heykeller): istemci aynı yerlere Meshy modellerini koyar
// (client-godot/Scripts/World/CityBuildings.cs, AYNI formül). Yürünemez kutular haritanın kendi koordinatında.
//   - evler: dört surun dibinde, kapının iki yanında üçer tane (11×9 m), önü şehre bakar,
//   - iki çeşme meydanın kuzeyinde (merkezden ±22, +22), iki heykel kuzey kapısının içinde caddenin iki yanında.
type CityBuilding struct {
	Kind    string  // "ev", "cesme", "heykel"
	X, Z    float32 // merkez (haritanın kendi koordinatı)
	W, D    float32 // sura paralel genişlik, derinlik (m)
	Yaw     float32 // derece: modelin önü (+Z) şehre baksın
	Variant int
}

func CityBuildings(cx, cz float32, s Sur) []CityBuilding {
	if s.Yari < 40 {
		return nil
	}
	var out []CityBuilding
	depth := s.Yari - 6.5
	sides := []struct {
		ox, oz, ax, az, yaw float32
	}{{0, 1, 1, 0, 180}, {0, -1, 1, 0, 0}, {1, 0, 0, 1, 270}, {-1, 0, 0, 1, 90}}
	i := 0
	for _, sd := range sides {
		for _, sgn := range []float32{-1, 1} {
			for _, t := range []float32{20, 33.5, 47} {
				out = append(out, CityBuilding{Kind: "ev", X: cx + sd.ox*depth + sd.ax*sgn*t, Z: cz + sd.oz*depth + sd.az*sgn*t,
					W: 11, D: 9, Yaw: sd.yaw, Variant: (i * 2) % 5}) // komşu evler farklı çeşit
				i++
			}
		}
	}
	for _, sx := range []float32{-1, 1} {
		out = append(out, CityBuilding{Kind: "cesme", X: cx + sx*22, Z: cz + 22, W: 6, D: 6})
		out = append(out, CityBuilding{Kind: "heykel", X: cx + sx*11, Z: cz + s.Yari - 20, W: 3, D: 3, Yaw: 180})
	}
	return out
}

// CityBuildingBlocks, yapıların yürünemez kutuları (biraz içeriden: köşelerine sürtünerek geçilebilsin).
func CityBuildingBlocks(cx, cz float32, s Sur) []terrain.Box {
	var out []terrain.Box
	for _, b := range CityBuildings(cx, cz, s) {
		w, d := b.W/2-0.4, b.D/2-0.4
		if b.Yaw == 90 || b.Yaw == 270 {
			w, d = d, w
		}
		out = append(out, terrain.Box{MinX: b.X - w, MinZ: b.Z - d, MaxX: b.X + w, MaxZ: b.Z + d})
	}
	return out
}

// buildTerrain, her haritanın arazi tarifini kurar ve ızgarasını hesaplar. Rastgele yer şekilleri
// canavar bölgelerine, boss yerlerine, geçitlere, girişe ve şehre konmaz (tohum aynıysa hep aynı yere düşer).
func (d *Data) buildTerrain(bad func(string, ...any)) {
	s := d.Genel.Sehir
	for _, h := range d.Maps {
		a := h.Arazi
		def := &terrain.Def{Seed: a.Tohum, Size: h.Size, Rough: a.Engebe, Mount: a.Dag, MountWidth: a.DagKalinlik,
			MaxSlope: terrain.DefMaxSlope}
		if def.Seed == 0 {
			def.Seed = uint32(h.ID) * 1013
		}
		if a.YukseklikHaritasi != "" {
			hm, err := terrain.LoadHeightmap(filepath.Join(d.dir, "arazi", a.YukseklikHaritasi), a.YukseklikHaritasi)
			if err != nil {
				bad("haritalar.yaml: %s: yukseklik_haritasi: %v", h.Kod, err)
				continue
			}
			if float32(hm.N)*terrain.CellSize != h.Size {
				bad("haritalar.yaml: %s: yükseklik haritası %d m, harita %.0f m", h.Kod, hm.N*terrain.CellSize, h.Size)
				continue
			}
			def = &terrain.Def{Seed: def.Seed, Size: h.Size, MaxSlope: terrain.DefMaxSlope, HM: hm}
			if h.Contains(s.X, s.Z) && s.Sur.Yari > 0 {
				def.Blocks = append(CastleBlocks(s.X-h.OffX, s.Z, s.Sur), CityBuildingBlocks(s.X-h.OffX, s.Z, s.Sur)...)
			}
			def.Blocks = append(def.Blocks, campBlocks(h)...)
			def.Blocks = append(def.Blocks, engelBlocks(h)...)
			h.TerrainDef = def
			h.Terrain = terrain.Build(def)
			var cityR float32
			if h.Contains(s.X, s.Z) {
				cityR = max(s.GuvenliYaricap, s.Sur.Yari*1.42+6)
			}
			d.placeIsaretler(h, cityR, bad)
			d.checkTerrain(h, bad)
			continue
		}
		type circle struct{ x, z, r float32 }
		var keep []circle // rastgele dağ/yayla konmayacak yerler
		// Yollar ve düz alanlar.
		hasCity := h.Contains(s.X, s.Z)
		var cityR float32
		if hasCity {
			cx, cz := s.X-h.OffX, s.Z
			def.Roads = append(def.Roads,
				terrain.Road{X0: cx, Z0: 0, X1: cx, Z1: h.Size, W: 6, Blend: 22},
				terrain.Road{X0: 0, Z0: cz, X1: h.Size, Z1: cz, W: 6, Blend: 22})
			r := s.GuvenliYaricap
			if s.Sur.Yari > 0 {
				r = max(r, s.Sur.Yari*1.42+6)
				def.Blocks = append(CastleBlocks(cx, cz, s.Sur), CityBuildingBlocks(cx, cz, s.Sur)...)
			}
			def.Flats = append(def.Flats, terrain.Flat{X: cx, Z: cz, R: r, Blend: 35})
			cityR = r
			keep = append(keep, circle{cx, cz, r + 60})
		} else if !a.Yolsuz {
			def.Roads = append(def.Roads, terrain.Road{X0: h.Size / 2, Z0: 0, X1: h.Size / 2, Z1: h.Size, W: 6, Blend: 22})
		}
		def.Flats = append(def.Flats, terrain.Flat{X: h.Giris[0], Z: h.Giris[1], R: 18, Blend: 20})
		keep = append(keep, circle{h.Giris[0], h.Giris[1], 40})
		if t := h.Tuccar; t != nil {
			def.Flats = append(def.Flats, terrain.Flat{X: t.X - h.OffX, Z: t.Z, R: 6, Blend: 10})
			keep = append(keep, circle{t.X - h.OffX, t.Z, 30})
		}
		for _, g := range h.Gecitler {
			def.Flats = append(def.Flats, terrain.Flat{X: g.X - h.OffX, Z: g.Z, R: 8, Blend: 14})
			keep = append(keep, circle{g.X - h.OffX, g.Z, 30})
		}
		for _, c := range h.Kamplar { // PvP ırk kampları
			def.Flats = append(def.Flats, terrain.Flat{X: c[0], Z: c[1], R: 20, Blend: 20})
			keep = append(keep, circle{c[0], c[1], 50})
		}
		for _, ar := range d.Areas {
			if ar.Harita == h.Kod {
				keep = append(keep, circle{ar.X - h.OffX, ar.Z, ar.Yaricap + 12})
			}
		}
		for _, b := range d.Bosses {
			if b.Harita == h.Kod {
				keep = append(keep, circle{b.X - h.OffX, b.Z, 35})
			}
		}
		// İşaret yapılarının dairesi düz kalmalı (isaret.go): rastgele dağ/yayla oraya konmaz.
		for _, is := range h.Isaretler {
			if y, ok := d.IsaretYapilari[is.Yapi]; ok {
				keep = append(keep, circle{is.X, is.Z, y.Yaricap + 8})
			}
		}
		for i, o := range a.Ozel {
			if o.Tur == "duz" { // elle düzlenen yuvarlak alan (ör. Jungle arenası): engelsiz, ağaçsız
				if o.Yaricap <= 0 {
					bad("haritalar.yaml: %s: arazi.ozel %d: duz için yaricap > 0 olmalı", h.Kod, i+1)
					continue
				}
				def.Flats = append(def.Flats, terrain.Flat{X: o.X, Z: o.Z, R: o.Yaricap, Blend: 12})
				continue
			}
			k, ok := araziTur[o.Tur]
			if !ok || o.Yaricap <= 0 {
				bad("haritalar.yaml: %s: arazi.ozel %d: tur tepe/dag/yayla/cukur olmalı, yaricap > 0", h.Kod, i+1)
				continue
			}
			def.Features = append(def.Features, terrain.Feature{Kind: k, X: o.X, Z: o.Z, R: o.Yaricap, H: o.Yukseklik})
		}
		rng := rand.New(rand.NewPCG(uint64(def.Seed), 77))
		place := func(n int, kind int32, rMin, rMax, hMin, hMax float32, avoid bool) {
			lo := max(a.DagKalinlik*0.6, 30)
			for c := 0; c < n; c++ {
				for try := 0; try < 300; try++ {
					r := rMin + rng.Float32()*(rMax-rMin)
					x := lo + rng.Float32()*(h.Size-2*lo)
					z := lo + rng.Float32()*(h.Size-2*lo)
					okp := true
					if avoid {
						for _, k := range keep {
							if dist32(x, z, k.x, k.z) < k.r+r*1.15 {
								okp = false
								break
							}
						}
						for _, rd := range def.Roads {
							if segDist32(x, z, rd) < r*1.15+rd.W+8 {
								okp = false
								break
							}
						}
						for _, f := range def.Features {
							if f.Kind != terrain.KindHill && dist32(x, z, f.X, f.Z) < (r+f.R)*0.9 {
								okp = false
								break
							}
						}
					}
					if okp {
						def.Features = append(def.Features, terrain.Feature{Kind: kind, X: x, Z: z, R: r, H: hMin + rng.Float32()*(hMax-hMin)})
						break
					}
				}
			}
		}
		place(a.IcDag, terrain.KindMount, 30, 65, 30, 60, true)
		place(a.Yayla, terrain.KindMesa, 15, 40, 8, 18, true)
		place(a.Tepe, terrain.KindHill, 40, 100, 6, 18, false)
		place(a.Cukur, terrain.KindHollow, 18, 40, 1.2, 2.5, false)
		def.Blocks = append(def.Blocks, campBlocks(h)...)
		def.Blocks = append(def.Blocks, d.modelBlocks(h, bad)...)
		def.Blocks = append(def.Blocks, engelBlocks(h)...)
		h.TerrainDef = def
		h.Terrain = terrain.Build(def)
		d.placeIsaretler(h, cityR, bad)
		d.checkTerrain(h, bad)
	}
}

// engelBlocks: haritalar.yaml → engeller (elle yazılan yürünmez kutular).
func engelBlocks(h *Harita) []terrain.Box {
	out := make([]terrain.Box, 0, len(h.Engeller))
	for _, k := range h.Engeller {
		out = append(out, terrain.Box{MinX: k[0] - k[2], MinZ: k[1] - k[3], MaxX: k[0] + k[2], MaxZ: k[1] + k[3]})
	}
	return out
}

// modelBlocks: haritaya konan modelin yürünmez kutuları (haritalar.yaml → engel_dosyasi; tools/meshy/kale_savas.py üretir).
func (d *Data) modelBlocks(h *Harita, bad func(string, ...any)) []terrain.Box {
	if h.EngelDosyasi == "" {
		return nil
	}
	if h.Model == nil {
		bad("haritalar.yaml: %s: engel_dosyasi için model de yazılmalı", h.Kod)
		return nil
	}
	b, err := os.ReadFile(filepath.Join(d.dir, h.EngelDosyasi))
	if err != nil {
		bad("haritalar.yaml: %s: engel_dosyasi: %v", h.Kod, err)
		return nil
	}
	var list [][4]float32
	if err := json.Unmarshal(b, &list); err != nil {
		bad("%s: %v", h.EngelDosyasi, err)
		return nil
	}
	out := make([]terrain.Box, 0, len(list))
	for _, k := range list {
		x, z := h.Model.X+k[0], h.Model.Z+k[1]
		out = append(out, terrain.Box{MinX: x - k[2], MinZ: z - k[3], MaxX: x + k[2], MaxZ: z + k[3]})
	}
	return out
}

// checkTerrain: canavar bölgelerinin merkezi, giriş, geçitler, tüccar ve şehir yürünebilir olmalı.
func (d *Data) checkTerrain(h *Harita, bad func(string, ...any)) {
	h.buildLava()
	d.buildSu(h, bad)
	d.checkOrtam(h)
	s := d.Genel.Sehir
	chk := func(what string, x, z float32) {
		if !h.Terrain.Walkable(x, z) {
			bad("haritalar.yaml: %s: %s (%.0f, %.0f) arazide yürünemeyen bir yere (dağ/uçurum/sur) düştü", h.Kod, what, x, z)
		}
	}
	chk("giriş", h.Giris[0], h.Giris[1])
	for _, c := range h.Kamplar {
		chk("kamp", c[0], c[1])
	}
	for _, g := range h.Gecitler {
		chk("geçit", g.X-h.OffX, g.Z)
	}
	for _, ar := range d.Areas {
		if ar.Harita == h.Kod {
			chk(fmt.Sprintf("%s bölgesi", ar.Canavar), ar.X-h.OffX, ar.Z)
		}
	}
	if t := h.Tuccar; t != nil {
		chk("tuccar", t.X-h.OffX, t.Z)
	}
	if h.Contains(s.X, s.Z) {
		chk("şehir (dirilme noktası)", s.X-h.OffX, s.Z)
	}
}

func dist32(ax, az, bx, bz float32) float32 {
	dx, dz := ax-bx, az-bz
	return float32(math.Sqrt(float64(dx*dx + dz*dz)))
}

func segDist32(x, z float32, r terrain.Road) float32 {
	dx, dz := r.X1-r.X0, r.Z1-r.Z0
	l2 := dx*dx + dz*dz
	var t float32
	if l2 > 0 {
		t = min(max(((x-r.X0)*dx+(z-r.Z0)*dz)/l2, 0), 1)
	}
	return dist32(x, z, r.X0+t*dx, r.Z0+t*dz)
}

// Walkable, dünya koordinatında (x, z) yürünebilir mi (haritası/arazisi yoksa her yer yürünür).
func (d *Data) Walkable(x, z float32) bool {
	h := d.MapAt(x, z)
	if h == nil || h.Terrain == nil {
		return true
	}
	return h.Terrain.Walkable(x-h.OffX, z)
}

// GMNames, genel.yaml'daki GM karakterlerinin adları (login sunucusu bu adları korur).
func GMNames(dir string) ([]string, error) {
	var g struct {
		GM struct {
			Karakterler []string `yaml:"karakterler"`
		} `yaml:"gm"`
	}
	b, err := os.ReadFile(filepath.Join(dir, "genel.yaml"))
	if err != nil {
		return nil, err
	}
	err = yaml.Unmarshal(bytes.TrimPrefix(b, []byte("\xef\xbb\xbf")), &g)
	return g.GM.Karakterler, err
}

// CityPos, genel.yaml'daki şehrin dirilme noktası (login sunucusu yeni karakterleri burada doğurur;
// böylece şehir taşınınca config.yaml'daki start_x/start_z'yi ayrıca değiştirmek gerekmez).
// yaw, yeni oyuncunun ilk baktığı yöndür (sehir.ilk_bakis).
func CityPos(dir string) (x, z, yaw float32, ok bool) {
	var g struct {
		Sehir struct {
			X        *float32 `yaml:"x"`
			Z        *float32 `yaml:"z"`
			IlkBakis float32  `yaml:"ilk_bakis"`
		} `yaml:"sehir"`
	}
	// Dosyanın yalnız sehir.x/z'si okunur: readYAML bilinmeyen anahtarları hata sayar (dovus, olum...), burada saymamalı.
	b, err := os.ReadFile(filepath.Join(dir, "genel.yaml"))
	if err != nil {
		return 0, 0, 0, false
	}
	if err := yaml.Unmarshal(bytes.TrimPrefix(b, []byte("\xef\xbb\xbf")), &g); err != nil || g.Sehir.X == nil || g.Sehir.Z == nil {
		return 0, 0, 0, false
	}
	return *g.Sehir.X, *g.Sehir.Z, g.Sehir.IlkBakis, true
}
