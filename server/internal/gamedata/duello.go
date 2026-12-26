package gamedata

import (
	"fmt"
	"strings"
	"time"
)

// duello.yaml: haftalık 1'e 1 Düello Sezonu (Yavuz kurgusu 17.12.2026). Açıklamalar dosyanın kendisinde.

// DuelStats: maçta herkesin aldığı aynı değerler (karakterin kendi sınıfı, seviyesi ve ekipmanı kullanılmaz).
// Özellikler (güç, çeviklik, zekâ, dayanıklılık) "seviye"deki dört sınıfın ortalama başlangıç değeri + o seviyeye
// kadar kazanılan serbest puanların dörde eşit dağıtılmışı; can, mana, saldırı, zırh ve kritik bu özelliklerden
// dört sınıfın formülleriyle hesaplanıp ortalanır (game.duelDerived), üstüne turnuva ekipmanı eklenir.
type DuelStats struct {
	Seviye  int32 `yaml:"seviye"`
	Ekipman struct {
		Can     int32 `yaml:"can"`
		Saldiri int32 `yaml:"saldiri"`
		Zirh    int32 `yaml:"zirh"`
	} `yaml:"ekipman"`
	Menzil         float64 `yaml:"menzil"`          // normal saldırının menzili (m)
	SaldiriAraligi float64 `yaml:"saldiri_araligi"` // iki normal saldırı arası (sn)
}

// DuelPotions: maçta herkese verilen iksirler (çantadakiler kullanılmaz). Maç bitince kalanı silinir.
type DuelPotions struct {
	Can      string `yaml:"can"`
	CanAdet  int32  `yaml:"can_adet"`
	Mana     string `yaml:"mana"`
	ManaAdet int32  `yaml:"mana_adet"`
}

// DuelDay: bir akşamın tur saatleri. Her tur iki saatten oluşur: maçlar ikisine eşit dağıtılır.
type DuelDay struct {
	Gun    string      `yaml:"gun"`
	Turlar [][2]string `yaml:"turlar"`

	Weekday time.Weekday `yaml:"-"`
	Times   [][2]DuelHM  `yaml:"-"`
}

// DuelHM: saat ve dakika (Türkiye saati).
type DuelHM struct{ H, M int }

// DuelFixed: yarı final ya da final günü ve iki saati.
type DuelFixed struct {
	Gun     string    `yaml:"gun"`
	Saatler [2]string `yaml:"saatler"`

	Weekday time.Weekday `yaml:"-"`
	Times   [2]DuelHM    `yaml:"-"`
}

// Duel, duello.yaml'ın tamamı.
type Duel struct {
	Acik      bool   `yaml:"acik"`
	Ad        string `yaml:"ad"`
	Harita    string `yaml:"harita"`
	MinSeviye int32  `yaml:"min_seviye"`
	Kayit     struct {
		BitisGun  string       `yaml:"bitis_gun"`
		BitisSaat string       `yaml:"bitis_saat"`
		EnAzKisi  int          `yaml:"en_az_kisi"`
		BitisDay  time.Weekday `yaml:"-"`
		BitisTime DuelHM       `yaml:"-"`
	} `yaml:"kayit"`
	Aksamlar  []DuelDay `yaml:"aksamlar"`
	YariFinal DuelFixed `yaml:"yari_final"`
	Final     DuelFixed `yaml:"final"`

	GirisSn    int `yaml:"giris_sn"`    // maç saatinden sonra arenaya girmek için süre
	HazirlikSn int `yaml:"hazirlik_sn"` // ikisi de gelince geri sayım
	MacSn      int `yaml:"mac_sn"`      // en uzun maç süresi
	SonucSn    int `yaml:"sonuc_sn"`    // maç bitince arenada kalış

	Arena struct {
		X       float32 `yaml:"x"`
		Z       float32 `yaml:"z"`
		Yaricap float32 `yaml:"yaricap"`   // yürünebilen daire
		Mesafe  float32 `yaml:"baslangic"` // iki oyuncunun merkeze uzaklığı (karşılıklı uçlar)
	} `yaml:"arena"`

	Degerler DuelStats   `yaml:"degerler"`
	Skiller  []string    `yaml:"skiller"`
	Iksir    DuelPotions `yaml:"iksir"`

	Odul struct {
		Galibiyet []string `yaml:"galibiyet"` // "kod ADET"
		Sira      []string `yaml:"sira"`      // 1., 2., 3.: "kod ADET"
	} `yaml:"odul"`

	Map       *Harita       `yaml:"-"`
	WinItems  []ItemCount   `yaml:"-"`
	RankItems [][]ItemCount `yaml:"-"`
}

func parseHM(s string) (DuelHM, bool) {
	var h, m int
	if n, err := fmt.Sscanf(strings.TrimSpace(s), "%d:%d", &h, &m); err != nil || n != 2 || h < 0 || h > 23 || m < 0 || m > 59 {
		return DuelHM{}, false
	}
	return DuelHM{h, m}, true
}

// Minutes: haftanın başından (pazartesi 00:00) dakika.
func DuelWeekMinute(wd time.Weekday, hm DuelHM) int {
	day := (int(wd) + 6) % 7 // pazartesi 0
	return day*1440 + hm.H*60 + hm.M
}

// loadDuel, duello.yaml'ı okur ve doğrular (eşyalar, skill'ler ve haritalar okunduktan sonra).
func (d *Data) loadDuel(bad func(string, ...any)) {
	c := &Duel{}
	if err := readYAML(d.dir, "duello.yaml", c); err != nil {
		bad("%v", err)
		return
	}
	d.Duel = c
	f := "duello.yaml: "
	if c.Ad == "" {
		c.Ad = "Düello Sezonu"
	}
	c.Map = d.MapsByKod[c.Harita]
	if c.Map == nil {
		bad(f+"harita %q haritalar.yaml'da yok", c.Harita)
	} else if len(c.Map.Gecitler) > 0 || c.Map.PvP {
		bad(f + "arena haritasında geçit olmamalı ve pvp: true yazmamalı")
	}
	wd, ok := weekdays[c.Kayit.BitisGun]
	hm, ok2 := parseHM(c.Kayit.BitisSaat)
	if !ok || !ok2 {
		bad(f + "kayit.bitis_gun/bitis_saat yanlış (ör. sali, \"18:00\")")
	}
	c.Kayit.BitisDay, c.Kayit.BitisTime = wd, hm
	if c.Kayit.EnAzKisi < 4 {
		c.Kayit.EnAzKisi = 4
	}
	last := DuelWeekMinute(wd, hm)
	for i := range c.Aksamlar {
		a := &c.Aksamlar[i]
		a.Weekday, ok = weekdays[a.Gun]
		if !ok {
			bad(f+"aksamlar: gün %q tanınmıyor", a.Gun)
		}
		if len(a.Turlar) == 0 {
			bad(f+"aksamlar: %s için en az bir tur yazılmalı", a.Gun)
		}
		for _, t := range a.Turlar {
			x, ok1 := parseHM(t[0])
			y, ok2 := parseHM(t[1])
			if !ok1 || !ok2 {
				bad(f+"aksamlar: %s: saat %v SS:DD olmalı", a.Gun, t)
				continue
			}
			mx, my := DuelWeekMinute(a.Weekday, x), DuelWeekMinute(a.Weekday, y)
			if mx <= last || my <= mx {
				bad(f+"aksamlar: %s %v: turlar kayıttan sonra ve sırayla olmalı; ikinci saat birinciden sonra", a.Gun, t)
			}
			last = my
			a.Times = append(a.Times, [2]DuelHM{x, y})
		}
	}
	for _, fx := range []*DuelFixed{&c.YariFinal, &c.Final} {
		fx.Weekday, ok = weekdays[fx.Gun]
		x, ok1 := parseHM(fx.Saatler[0])
		y, ok2 := parseHM(fx.Saatler[1])
		if !ok || !ok1 || !ok2 {
			bad(f + "yari_final/final: gün ya da saatler yanlış")
			continue
		}
		fx.Times = [2]DuelHM{x, y}
		mx, my := DuelWeekMinute(fx.Weekday, x), DuelWeekMinute(fx.Weekday, y)
		if mx <= last || my <= mx {
			bad(f + "yari_final/final: önceki turlardan sonra olmalı; ikinci saat birinciden sonra")
		}
		last = my
	}
	if c.GirisSn < 30 || c.HazirlikSn < 3 || c.MacSn < 30 || c.SonucSn < 3 {
		bad(f + "giris_sn ≥ 30, hazirlik_sn ≥ 3, mac_sn ≥ 30, sonuc_sn ≥ 3 olmalı")
	}
	// İki saat arası bir maçın sığacağı kadar olmalı.
	matchMin := (c.GirisSn + c.HazirlikSn + c.MacSn + c.SonucSn + 59) / 60
	for _, a := range c.Aksamlar {
		for _, t := range a.Times {
			if DuelWeekMinute(a.Weekday, t[1])-DuelWeekMinute(a.Weekday, t[0]) < matchMin {
				bad(f+"aksamlar: %s: bir turun iki saati arasında en az %d dk olmalı", a.Gun, matchMin)
			}
		}
	}
	if c.Map != nil && (c.Arena.Yaricap < 5 || c.Arena.Mesafe <= 0 || c.Arena.Mesafe >= c.Arena.Yaricap ||
		c.Arena.X-c.Arena.Yaricap < 0 || c.Arena.X+c.Arena.Yaricap > c.Map.Size || c.Arena.Z-c.Arena.Yaricap < 0 || c.Arena.Z+c.Arena.Yaricap > c.Map.Size) {
		bad(f + "arena: yaricap ≥ 5, 0 < baslangic < yaricap ve daire haritanın içinde olmalı")
	}
	s := c.Degerler
	if s.Seviye <= 0 || s.Seviye > d.MaxLevel || s.Menzil <= 0 || s.SaldiriAraligi <= 0 {
		bad(f + "degerler: seviye (1..en üst seviye), menzil, saldiri_araligi 0'dan büyük olmalı")
	}
	if s.Ekipman.Can < 0 || s.Ekipman.Saldiri < 0 || s.Ekipman.Zirh < 0 {
		bad(f + "degerler.ekipman: can, saldiri, zirh eksi olamaz")
	}
	ik := c.Iksir
	if it := d.Items[ik.Can]; ik.CanAdet > 0 && (it == nil || !it.IsPotion() || it.HP <= 0) {
		bad(f+"iksir.can: %q can dolduran bir iksir değil", ik.Can)
	}
	if it := d.Items[ik.Mana]; ik.ManaAdet > 0 && (it == nil || !it.IsPotion() || it.MP <= 0) {
		bad(f+"iksir.mana: %q mana dolduran bir iksir değil", ik.Mana)
	}
	if ik.CanAdet < 0 || ik.ManaAdet < 0 || ik.CanAdet > 99 || ik.ManaAdet > 99 {
		bad(f + "iksir: adetler 0..99 olmalı")
	}
	if len(c.Skiller) == 0 || len(c.Skiller) > 8 {
		bad(f + "skiller: 1 ile 8 arasında skill olmalı")
	}
	for _, k := range c.Skiller {
		if sk := d.Skills[k]; sk == nil || !sk.Duel {
			bad(f+"skiller: %q yetenekler.yaml'da sinif: duello olarak yok", k)
		}
	}
	parse := func(where string, list []string) []ItemCount {
		var out []ItemCount
		for _, s := range list {
			var kod string
			n := 1
			fs := strings.Fields(s)
			if len(fs) == 0 || len(fs) > 2 {
				bad(f+"%s: %q \"kod ADET\" biçiminde olmalı", where, s)
				continue
			}
			kod = fs[0]
			if len(fs) == 2 {
				if _, err := fmt.Sscanf(fs[1], "%d", &n); err != nil || n <= 0 {
					bad(f+"%s: %q adedi yanlış", where, s)
					continue
				}
			}
			if d.Items[kod] == nil {
				bad(f+"%s: eşya %q esyalar.yaml'da yok", where, kod)
				continue
			}
			out = append(out, ItemCount{Item: kod, Count: n})
		}
		return out
	}
	c.WinItems = parse("odul.galibiyet", c.Odul.Galibiyet)
	if len(c.Odul.Sira) > 3 {
		bad(f + "odul.sira en fazla 3 sıra olabilir")
	}
	for i, s := range c.Odul.Sira {
		c.RankItems = append(c.RankItems, parse(fmt.Sprintf("odul.sira %d.", i+1), []string{s}))
	}
}

// DuelSkills: Düello Sezonu'nun ortak skill'leri (duello.yaml → skiller sırasıyla).
func (d *Data) DuelSkills() []*Skill {
	if d.Duel == nil {
		return nil
	}
	out := make([]*Skill, 0, len(d.Duel.Skiller))
	for _, k := range d.Duel.Skiller {
		if sk := d.Skills[k]; sk != nil {
			out = append(out, sk)
		}
	}
	return out
}
