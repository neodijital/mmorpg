package gamedata

import (
	"fmt"
	"math"
	"strings"
)

// zindan.yaml: süreli zindan (Yavuz isteği 25.12.2026). Açıklamalar dosyanın kendisinde.

// ZindanPay: o seviyede yaratık canı ve saldırısının çarpanı (aradaki seviyeler oranlanır).
type ZindanPay struct {
	Seviye  int32   `yaml:"seviye"`
	Can     float64 `yaml:"can"`
	Saldiri float64 `yaml:"saldiri"`
}

// Pay: bu seviyede yaratık canı ve saldırısı kaçla çarpılır (tablo boşsa 1).
func (z *Zindan) Pay(level int32) (hp, atk float64) {
	t := z.SeviyePay
	if len(t) == 0 {
		return 1, 1
	}
	for i, b := range t {
		if level > b.Seviye {
			continue
		}
		if i == 0 {
			return b.Can, b.Saldiri
		}
		a := t[i-1]
		k := float64(level-a.Seviye) / float64(b.Seviye-a.Seviye)
		return a.Can + (b.Can-a.Can)*k, a.Saldiri + (b.Saldiri-a.Saldiri)*k
	}
	return t[len(t)-1].Can, t[len(t)-1].Saldiri
}

// ZindanOda: bir oda; canavarlar kapısı açılınca doğar (ilk ve son odada yazılmaz: giriş salonu ve boss odası).
type ZindanOda struct {
	Ad         string     `yaml:"ad"`
	Alan       [4]float32 `yaml:"alan"` // [en küçük x, en küçük z, en büyük x, en büyük z]
	Canavarlar []string   `yaml:"canavarlar"`

	Mobs []MonsterCount `yaml:"-"`
}

// ZindanKapi: i. kapı i. ile i+1. oda arasındadır; kapalıyken z'sinin ötesine geçilmez.
type ZindanKapi struct {
	X  float32 `yaml:"x"`
	Z  float32 `yaml:"z"`
	En float32 `yaml:"en"`
}

// ZindanDekor: istemcinin çizdiği eşya; engel > 0 ise yarı kenarı bu kadar olan yürünmez kare.
type ZindanDekor struct {
	Tur   string  `yaml:"tur"`
	X     float32 `yaml:"x"`
	Z     float32 `yaml:"z"`
	Yon   float32 `yaml:"yon"`
	Boy   float32 `yaml:"boy"`
	Engel float32 `yaml:"engel"`
}

// ZindanCagri: boss'un canı Can payının altına inince doğan yardımcılar.
type ZindanCagri struct {
	Can        float64  `yaml:"can"`
	Canavarlar []string `yaml:"canavarlar"`

	Mobs []MonsterCount `yaml:"-"`
}

// ZindanGanimet: yalnız zindanda çıkan silah ve takılar. Ödül hakkı olan her bitirene ayrı zar atılır.
type ZindanGanimet struct {
	SilahSans float64        `yaml:"silah_sans"` // yüzde
	TakiSans  float64        `yaml:"taki_sans"`
	KolyeSans float64        `yaml:"kolye_sans"` // çok nadir: zindanın en değerli eşyası
	Kademeler []ZindanKademe `yaml:"kademeler"`
}

// ZindanKademe: oyuncunun seviyesi Seviye ve üstüyse (sonraki kademeye kadar) çıkan eşyalar.
type ZindanKademe struct {
	Seviye   int32    `yaml:"seviye"`
	Silahlar []string `yaml:"silahlar"`
	Takilar  []string `yaml:"takilar"`
	Kolye    string   `yaml:"kolye"`
}

// Kademe: bu seviyedeki oyuncunun kademesi (yoksa nil).
func (g *ZindanGanimet) Kademe(level int32) *ZindanKademe {
	var k *ZindanKademe
	for i := range g.Kademeler {
		if level >= g.Kademeler[i].Seviye {
			k = &g.Kademeler[i]
		}
	}
	return k
}

// Zindan, zindan.yaml'ın tamamı.
type Zindan struct {
	Acik        bool          `yaml:"acik"`
	Ad          string        `yaml:"ad"`
	Aciklama    string        `yaml:"aciklama"`
	Harita      string        `yaml:"harita"`
	MinSeviye   int32         `yaml:"min_seviye"`
	EnFazlaKisi int           `yaml:"en_fazla_kisi"`
	SureDk      int           `yaml:"sure_dk"`
	HizliDk     int           `yaml:"hizli_dk"`
	DavetSn     int           `yaml:"davet_sn"`
	HazirlikSn  int           `yaml:"hazirlik_sn"`
	ToplanmaSn  int           `yaml:"toplanma_sn"`
	GunlukOdul  int           `yaml:"gunluk_odul"`
	Odul        []string      `yaml:"odul"`
	HizliOdul   []string      `yaml:"hizli_odul"`
	Ganimet     ZindanGanimet `yaml:"ganimet"`
	KisiCan     float64       `yaml:"kisi_can"`
	BotCan      float64       `yaml:"bot_can"`
	SeviyePay   []ZindanPay   `yaml:"seviye_pay"`
	Giris       [2]float32    `yaml:"giris"`
	Odalar      []ZindanOda   `yaml:"odalar"`
	Koridorlar  [][4]float32  `yaml:"koridorlar"`
	Kapilar     []ZindanKapi  `yaml:"kapilar"`
	Boss        string        `yaml:"boss"`
	BossYeri    [2]float32    `yaml:"boss_yeri"`
	Cagri       []ZindanCagri `yaml:"cagri"`
	Dekor       []ZindanDekor `yaml:"dekor"`

	Map       *Harita     `yaml:"-"`
	BossDef   *Monster    `yaml:"-"`
	Items     []ItemCount `yaml:"-"`
	FastItems []ItemCount `yaml:"-"`
	Event     *Event      `yaml:"-"` // çalışan zindanın eventRun.cfg'si (tur: zindan)
}

var zindanDekorTurleri = map[string]bool{"sutun": true, "heykel": true, "lahit": true, "mangal": true, "kemik": true, "taht": true}

// zindanKare: duvarların oturduğu ızgara; arazinin yürünebilirlik karesiyle (terrain.CellSize) aynı.
const zindanKare = 2

// loadZindan, zindan.yaml'ı okur ve doğrular; oda ve koridorların dışını haritanın yürünmez kutularına ekler.
func (d *Data) loadZindan(bad func(string, ...any)) {
	c := &Zindan{}
	if err := readYAML(d.dir, "zindan.yaml", c); err != nil {
		bad("%v", err)
		return
	}
	if !c.Acik {
		return
	}
	f := "zindan.yaml: "
	h := d.MapsByKod[c.Harita]
	if h == nil {
		bad(f+"harita %q haritalar.yaml'da yok", c.Harita)
		return
	}
	c.Map = h
	d.Zindan = c
	if len(h.Gecitler) > 0 || h.PvP {
		bad(f + "zindan haritasında geçit olmamalı ve pvp: true yazmamalı")
	}
	if h.Giris != c.Giris {
		bad(f+"giris haritalar.yaml'daki %s girişiyle aynı olmalı", h.Kod)
	}
	if c.EnFazlaKisi < 1 || c.SureDk < 1 || c.HizliDk < 0 || c.HizliDk > c.SureDk || c.DavetSn < 5 || c.HazirlikSn < 1 || c.ToplanmaSn < 1 ||
		c.GunlukOdul < 0 || c.KisiCan < 0 || c.BotCan < 0 || c.MinSeviye < 1 {
		bad(f + "en_fazla_kisi, sure_dk ≥ 1, 0 ≤ hizli_dk ≤ sure_dk, davet_sn ≥ 5, hazirlik_sn, toplanma_sn, min_seviye ≥ 1 olmalı; paylar eksi olamaz")
	}
	for i, b := range c.SeviyePay {
		if b.Can <= 0 || b.Saldiri <= 0 || i > 0 && b.Seviye <= c.SeviyePay[i-1].Seviye {
			bad(f + "seviye_pay: seviyeler artan, can ve saldiri 0'dan büyük olmalı")
		}
	}
	c.Items, c.FastItems = d.zindanOdul(c.Odul, bad), d.zindanOdul(c.HizliOdul, bad)
	d.zindanGanimet(&c.Ganimet, bad)
	n := len(c.Odalar)
	if n < 3 || len(c.Kapilar) != n-1 {
		bad(f+"en az 3 oda ve odalardan bir eksik kapı olmalı (%d oda, %d kapı)", n, len(c.Kapilar))
		return
	}
	alanOK := func(a [4]float32) bool {
		for _, v := range a {
			if v < zindanKare || v > h.Size-zindanKare || math.Mod(float64(v), zindanKare) != 0 {
				return false
			}
		}
		return a[2] > a[0] && a[3] > a[1]
	}
	for i := range c.Odalar {
		o := &c.Odalar[i]
		if !alanOK(o.Alan) {
			bad(f+"%s: alan haritanın içinde, 2 m'nin katı ve [min x, min z, max x, max z] olmalı", o.Ad)
		}
		if i > 0 && o.Alan[1] < c.Odalar[i-1].Alan[3] {
			bad(f+"%s: odalar güneyden kuzeye sıralı olmalı", o.Ad)
		}
		o.Mobs = d.parseMonsterCounts(f+o.Ad, o.Canavarlar, bad)
		if ilkSon := i == 0 || i == n-1; ilkSon != (len(o.Mobs) == 0) {
			bad(f+"%s: canavarlar yalnız ara odalarda (ve orada mutlaka) yazılır", o.Ad)
		}
		if i > 0 {
			if k := c.Kapilar[i-1]; k.Z < c.Odalar[i-1].Alan[3] || k.Z > o.Alan[1] || k.En <= 0 {
				bad(f+"%d. kapı %s ile %s arasındaki koridorda olmalı", i, c.Odalar[i-1].Ad, o.Ad)
			}
		}
	}
	for i, k := range c.Koridorlar {
		if !alanOK(k) {
			bad(f+"%d. koridor haritanın içinde, 2 m'nin katı olmalı", i+1)
		}
	}
	if c.BossDef = d.Monsters[c.Boss]; c.BossDef == nil || !c.BossDef.Boss {
		bad(f+"boss %q canavarlar.yaml'da boss: true olan bir canavar olmalı", c.Boss)
	}
	if !icinde(c.Odalar[n-1].Alan, c.BossYeri[0], c.BossYeri[1]) || !icinde(c.Odalar[0].Alan, c.Giris[0], c.Giris[1]) {
		bad(f + "giris ilk odada, boss_yeri son odada olmalı")
	}
	for i := range c.Cagri {
		g := &c.Cagri[i]
		if g.Can <= 0 || g.Can >= 1 {
			bad(f + "cagri: can 0 ile 1 arasında olmalı")
		}
		g.Mobs = d.parseMonsterCounts(f+"cagri", g.Canavarlar, bad)
	}
	for _, k := range c.Dekor {
		if !zindanDekorTurleri[k.Tur] || k.Boy <= 0 || k.Engel < 0 || !c.acikAlan(k.X, k.Z) {
			bad(f+"dekor: %s (%.0f, %.0f): tur tanınmalı, boy 0'dan büyük olmalı ve bir odanın içinde durmalı", k.Tur, k.X, k.Z)
		}
		if k.Engel > 0 {
			h.Engeller = append(h.Engeller, [4]float32{k.X, k.Z, k.Engel, k.Engel})
		}
	}
	h.Engeller = append(h.Engeller, c.duvarKutulari(h.Size)...)
	c.Event = &Event{Kod: "zindan", Ad: c.Ad, Aciklama: c.Aciklama, Harita: c.Harita, Tur: "zindan", SureDk: c.SureDk,
		MinSeviye: c.MinSeviye, Map: h}
}

func icinde(a [4]float32, x, z float32) bool {
	return x >= a[0] && x < a[2] && z >= a[1] && z < a[3]
}

// acikAlan: (x, z) bir odanın ya da koridorun içinde mi.
func (c *Zindan) acikAlan(x, z float32) bool {
	for _, o := range c.Odalar {
		if icinde(o.Alan, x, z) {
			return true
		}
	}
	for _, k := range c.Koridorlar {
		if icinde(k, x, z) {
			return true
		}
	}
	return false
}

// duvarKutulari: oda ve koridorların dışında kalan her yer, 2 m'lik karelerin satırlarından birleştirilmiş kutular
// ([x, z, yarı en, yarı boy]; kenarları kareye biraz içeriden oturur ki komşu açık kareyi kapatmasın).
func (c *Zindan) duvarKutulari(size float32) [][4]float32 {
	type serit struct{ x0, x1, z0, z1 int }
	n := int(size) / zindanKare
	acik := map[[2]int]*serit{} // önceki satırda biten kutular: aynı x aralığı sürüyorsa uzar
	var hepsi []*serit
	for j := range n {
		yeni := map[[2]int]*serit{}
		for i := 0; i < n; {
			if c.acikAlan(float32(i*zindanKare+1), float32(j*zindanKare+1)) {
				i++
				continue
			}
			i0 := i
			for i < n && !c.acikAlan(float32(i*zindanKare+1), float32(j*zindanKare+1)) {
				i++
			}
			k := [2]int{i0, i}
			s := acik[k]
			if s == nil {
				s = &serit{x0: i0, x1: i, z0: j}
				hepsi = append(hepsi, s)
			}
			s.z1 = j + 1
			yeni[k] = s
		}
		acik = yeni
	}
	out := make([][4]float32, 0, len(hepsi))
	const pay = 0.1
	for _, s := range hepsi {
		x0, x1, z0, z1 := float32(s.x0*zindanKare), float32(s.x1*zindanKare), float32(s.z0*zindanKare), float32(s.z1*zindanKare)
		out = append(out, [4]float32{(x0 + x1) / 2, (z0 + z1) / 2, (x1-x0)/2 - pay, (z1-z0)/2 - pay})
	}
	return out
}

func (d *Data) zindanOdul(list []string, bad func(string, ...any)) []ItemCount {
	var out []ItemCount
	for _, s := range list {
		ic := ItemCount{Item: strings.TrimSpace(s), Count: 1}
		if a, b, ok := strings.Cut(ic.Item, " x"); ok {
			ic.Item = a
			if n, err := fmt.Sscanf(b, "%d", &ic.Count); err != nil || n != 1 || ic.Count < 1 {
				bad("zindan.yaml: ödül %q anlaşılmadı (örnek: gumus_kutu x2)", s)
				continue
			}
		}
		if d.Items[ic.Item] == nil {
			bad("zindan.yaml: ödül %q esyalar.yaml'da yok", ic.Item)
			continue
		}
		out = append(out, ic)
	}
	return out
}

// zindanGanimet: zindana özel eşyaları doğrular. Her "kaynak: zindan" eşya bir kademede yazılı olmalı, tersi de.
func (d *Data) zindanGanimet(g *ZindanGanimet, bad func(string, ...any)) {
	f := "zindan.yaml: ganimet: "
	if g.SilahSans < 0 || g.SilahSans > 100 || g.TakiSans < 0 || g.TakiSans > 100 || g.KolyeSans < 0 || g.KolyeSans > 100 {
		bad(f + "şanslar 0 ile 100 arasında olmalı")
	}
	yazili := map[string]bool{}
	for i, k := range g.Kademeler {
		if i > 0 && k.Seviye <= g.Kademeler[i-1].Seviye {
			bad(f + "kademeler artan seviyede olmalı")
		}
		if len(k.Silahlar) == 0 || len(k.Takilar) == 0 {
			bad(f+"%d. seviye kademesinde silah ve takı olmalı", k.Seviye)
		}
		for j, kod := range append(append(append([]string(nil), k.Silahlar...), k.Takilar...), k.Kolye) {
			it := d.Items[kod]
			if it == nil || it.Kaynak != "zindan" || (j < len(k.Silahlar)) != it.IsWeapon() || (j >= len(k.Silahlar)) != it.IsAccessory() {
				bad(f+"%q esyalar.yaml'da kaynak: zindan yazılı bir silah (silahlar) ya da takı (takilar, kolye) olmalı", kod)
				continue
			}
			yazili[kod] = true
		}
	}
	for _, it := range d.ItemOrder {
		if it.Kaynak == "zindan" && !yazili[it.Kod] {
			bad(f+"%s hiçbir kademede yazılı değil", it.Kod)
		}
	}
}
