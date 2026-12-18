package gamedata

import (
	"slices"

	"gopkg.in/yaml.v3"

	"mmo/internal/pb"
)

// birlestirme.yaml (takı birleştirme) ve setler.yaml (set bonusu). Yavuz isteği 18.12.2026; açıklamalar dosyalarda.

// Merge: birlestirme.yaml'ın tamamı.
type Merge struct {
	Parsomen       string   `yaml:"parsomen"`
	Adet           int      `yaml:"adet"`
	Turler         []string `yaml:"turler"`
	UniqueEnYuksek int      `yaml:"unique_en_yuksek"`
	NadirEnYuksek  int      `yaml:"nadir_en_yuksek"`
	// Yüzdeler, [i] = +(i+1) (toplam, birikimli değil).
	StatSaldiriZirh      []int32 `yaml:"stat_saldiri_zirh"`
	ElementDirenci       []int32 `yaml:"element_direnci"`
	KilicHancerSavunmasi []int32 `yaml:"kilic_hancer_savunmasi"`
	SatisCarpani         int64   `yaml:"satis_carpani"`
	UniqueDuyuruArtisi   int     `yaml:"unique_duyuru_artisi"`
}

// SetTier: set bonusunun bir basamağı (parca kadar farklı parça giyilince kazanılır; basamaklar birikir).
type SetTier struct {
	Parca   int   `yaml:"parca"`
	Day     int32 `yaml:"day"`
	AnaStat int32 `yaml:"ana_stat"`
	Direnc  int32 `yaml:"direnc"`
	Saldiri int32 `yaml:"saldiri"`
	Savunma int32 `yaml:"savunma"`
}

// ItemSet: bir sınıfın bir seti (ör. Efsane Şövalye Seti).
type ItemSet struct {
	Kod        string // setin kodu ve sınıf: efsane_savasci
	Kademe     string // temel, kahraman, efsane
	Ad         string
	Parcalar   []string   // bütün kodlar (alternatifler dahil; istemciye giden liste)
	Yuvalar    [][]string // parça yuvaları: her yuva bir parça sayılır, içindeki kodlar birbirinin alternatifi
	Basamaklar []SetTier
}

// setParca: setler.yaml'da bir parça yuvası. Tek kod (akinci_kemeri) ya da aynı türden alternatifler listesi
// ([akinci_hanceri, akinci_yayi]: Çevik'in silahı hançer ya da Okçu yayı, Yavuz isteği 18.12.2026).
type setParca []string

func (p *setParca) UnmarshalYAML(n *yaml.Node) error {
	if n.Kind == yaml.SequenceNode {
		var l []string
		if err := n.Decode(&l); err != nil {
			return err
		}
		*p = l
		return nil
	}
	var k string
	if err := n.Decode(&k); err != nil {
		return err
	}
	*p = setParca{k}
	return nil
}

type setsFile struct {
	Setler []struct {
		Kod        string    `yaml:"kod"`
		Ad         string    `yaml:"ad"`
		Basamaklar []SetTier `yaml:"basamaklar"`
		Siniflar   []struct {
			Sinif    string     `yaml:"sinif"`
			Ad       string     `yaml:"ad"`
			Parcalar []setParca `yaml:"parcalar"`
		} `yaml:"siniflar"`
	} `yaml:"setler"`
}

// SetBonus: giyili setlerin kazandırdığı toplam (basamaklar birikmiş).
type SetBonus struct {
	Stats   Stats
	Direnc  int32 // alev, buz, yıldırım
	Saldiri int32
	Savunma int32 // kılıç ve hançer savunması (yüzde puanı)
}

// loadMergeAndSets, birlestirme.yaml ve setler.yaml'ı okur ve doğrular (eşyalar ve sınıflar okunduktan sonra).
func (d *Data) loadMergeAndSets(bad func(string, ...any)) {
	m := &d.Merge
	if err := readYAML(d.dir, "birlestirme.yaml", m); err != nil {
		bad("%v", err)
	} else {
		f := "birlestirme.yaml: "
		if it := d.Items[m.Parsomen]; it == nil {
			bad(f+"parsomen %q esyalar.yaml'da yok", m.Parsomen)
		} else if it.Yigin <= 1 {
			bad(f+"%s üst üste yığılmalı (yigin 1'den büyük)", m.Parsomen)
		}
		if m.Adet < 2 {
			bad(f + "adet en az 2 olmalı")
		}
		for _, t := range m.Turler {
			if _, ok := slotByType[t]; !ok {
				bad(f+"tur %q giyilebilen bir eşya türü değil", t)
			}
			if slices.Contains(d.Upgrade.Turler, t) {
				bad(f+"tur %q Demirci'de yükseltilir, birleşemez", t)
			}
		}
		if m.UniqueEnYuksek < 1 || m.NadirEnYuksek < 1 {
			bad(f + "unique_en_yuksek ve nadir_en_yuksek en az 1 olmalı")
		}
		n := max(m.UniqueEnYuksek, m.NadirEnYuksek)
		for name, l := range map[string][]int32{"stat_saldiri_zirh": m.StatSaldiriZirh, "element_direnci": m.ElementDirenci,
			"kilic_hancer_savunmasi": m.KilicHancerSavunmasi} {
			if len(l) != n {
				bad(f+"%s listesinde tam %d sayı olmalı (her artı için bir tane)", name, n)
			}
			for i, v := range l {
				if v < 0 || (i > 0 && v < l[i-1]) {
					bad(f+"%s: yüzdeler eksi olamaz ve artarak gitmeli", name)
				}
			}
		}
		if m.SatisCarpani < 1 {
			bad(f + "satis_carpani en az 1 olmalı")
		}
	}

	var sf setsFile
	if err := readYAML(d.dir, "setler.yaml", &sf); err != nil {
		bad("%v", err)
		return
	}
	d.SetOf = map[string]*ItemSet{}
	for _, s := range sf.Setler {
		f := "setler.yaml: " + s.Kod + ": "
		if s.Kod == "" || s.Ad == "" {
			bad("setler.yaml: kod ve ad boş olamaz")
		}
		for i, b := range s.Basamaklar {
			if b.Parca < 2 || (i > 0 && b.Parca <= s.Basamaklar[i-1].Parca) {
				bad(f + "basamakların parca sayısı 2'den başlayıp artmalı")
			}
		}
		for _, c := range s.Siniflar {
			if _, ok := classCodes[c.Sinif]; !ok {
				bad(f+"sınıf %q tanınmıyor", c.Sinif)
			}
			set := &ItemSet{Kod: s.Kod + "_" + c.Sinif, Kademe: s.Kod, Ad: c.Ad, Basamaklar: s.Basamaklar}
			if c.Ad == "" {
				bad(f+"%s: ad boş olamaz", c.Sinif)
			}
			seen := map[string]bool{}
			for _, yuva := range c.Parcalar {
				if len(yuva) == 0 {
					bad(f+"%s: boş parça yuvası", c.Sinif)
					continue
				}
				tur := ""
				for _, k := range yuva {
					it := d.Items[k]
					switch {
					case it == nil:
						bad(f+"%s: %q esyalar.yaml'da yok", c.Sinif, k)
						continue
					case it.Slot == pb.EquipSlot_EQUIP_NONE:
						bad(f+"%s: %s giyilen bir eşya değil", c.Sinif, k)
					case tur != "" && it.Tur != tur:
						// Alternatifler aynı yuvaya takılır: aynı anda ikisi giyilemez, sayımda tek parçadır.
						bad(f+"%s: %s alternatifleri aynı türden olmalı (%s, %s)", c.Sinif, k, tur, it.Tur)
					case tur == "" && seen[it.Tur]:
						bad(f+"%s: %s türünden iki parça var (her türden bir parça olmalı)", c.Sinif, it.Tur)
					case d.SetOf[k] != nil:
						bad(f+"%s: %s iki sette birden", c.Sinif, k)
					}
					if tur == "" {
						tur = it.Tur
					}
					seen[it.Tur] = true
					d.SetOf[k] = set
					set.Parcalar = append(set.Parcalar, k)
				}
				set.Yuvalar = append(set.Yuvalar, []string(yuva))
			}
			if n := len(s.Basamaklar); n > 0 && s.Basamaklar[n-1].Parca > len(set.Yuvalar) {
				bad(f+"%s: en yüksek basamak parça sayısından fazla", c.Sinif)
			}
			d.Sets = append(d.Sets, set)
		}
	}
}

// Mergeable: eşya birleştirilebilen bir takı mı (nadir ya da unique, birlestirme.yaml → turler).
func (d *Data) Mergeable(it *Item) bool {
	return it != nil && (it.Nadir || it.Unique) && slices.Contains(d.Merge.Turler, it.Tur)
}

// MergeMax: takının birleştirmeyle çıkabileceği en yüksek artı (birleşemiyorsa 0).
func (d *Data) MergeMax(it *Item) int {
	switch {
	case !d.Mergeable(it):
		return 0
	case it.Unique:
		return d.Merge.UniqueEnYuksek
	}
	return d.Merge.NadirEnYuksek
}

// MergeScale: v değerinin +plus hali. Tam sayıyla, yarım yukarı yuvarlanır: v × (100 + yüzde) / 100; sıfır olmayan
// değer her artıda en az 1 artar (v + plus'tan az olmaz). pcts[i] = +(i+1)'in toplam yüzdesi.
func MergeScale(v int32, pcts []int32, plus int) int32 {
	if v == 0 || plus <= 0 || len(pcts) == 0 {
		return v
	}
	p := int64(pcts[min(plus, len(pcts))-1])
	neg := v < 0
	a := int64(v)
	if neg {
		a = -a
	}
	r := (a*(100+p)*2 + 100) / 200 // yarım yukarı
	r = max(r, a+int64(plus))
	if neg {
		return int32(-r)
	}
	return int32(r)
}

// AccessoryView: artılı takının değerleri (birleştirme artısı uygulanmış).
type AccessoryView struct {
	Bonus               Stats
	Saldiri, Zirh       int32
	Alev, Buz, Yildirim int32
	Kilic, Hancer       int32
}

// AccessoryPlus: takının +plus değerleri. Birleşemeyen takıda ya da plus 0'da eşyanın kendi değerleri.
func (d *Data) AccessoryPlus(it *Item, plus int) AccessoryView {
	if !d.Mergeable(it) {
		plus = 0
	}
	m := &d.Merge
	s := func(v int32) int32 { return MergeScale(v, m.StatSaldiriZirh, plus) }
	e := func(v int32) int32 { return MergeScale(v, m.ElementDirenci, plus) }
	k := func(v int32) int32 { return MergeScale(v, m.KilicHancerSavunmasi, plus) }
	return AccessoryView{
		Bonus:   Stats{s(it.Guc), s(it.Cev), s(it.Zeka), s(it.Day)},
		Saldiri: s(it.Saldiri), Zirh: s(it.Zirh),
		Alev: e(it.AlevDirenci), Buz: e(it.BuzDirenci), Yildirim: e(it.YildirimDirenci),
		Kilic: k(it.KilicSavunmasi), Hancer: k(it.HancerSavunmasi),
	}
}

// Count: giyili eşya kodlarından setin kaç farklı parçası giyili (aynı kod iki kez sayılmaz; bir yuvanın
// alternatiflerinden hangisi giyiliyse o yuva bir parça sayılır).
func (s *ItemSet) Count(worn []string) int {
	n := 0
	for _, yuva := range s.Yuvalar {
		for _, k := range yuva {
			if slices.Contains(worn, k) {
				n++
				break
			}
		}
	}
	return n
}

// SetBonuses: giyili eşyaların kazandırdığı set bonusları (her set ayrı sayılır, basamaklar birikir).
// mainStat: giyen sınıfın ana statı (guc, cev, zeka, day).
func (d *Data) SetBonuses(worn []string, mainStat string) SetBonus {
	var b SetBonus
	var done []*ItemSet
	for _, k := range worn {
		s := d.SetOf[k]
		if s == nil || slices.Contains(done, s) {
			continue
		}
		done = append(done, s)
		n := s.Count(worn)
		for _, t := range s.Basamaklar {
			if n < t.Parca {
				break
			}
			b.Stats.Day += t.Day
			b.Stats = b.Stats.Add(statOf(mainStat, t.AnaStat))
			b.Direnc += t.Direnc
			b.Saldiri += t.Saldiri
			b.Savunma += t.Savunma
		}
	}
	return b
}

func statOf(name string, v int32) Stats {
	switch name {
	case "guc":
		return Stats{Guc: v}
	case "cev":
		return Stats{Cev: v}
	case "zeka":
		return Stats{Zeka: v}
	case "day":
		return Stats{Day: v}
	}
	return Stats{}
}
