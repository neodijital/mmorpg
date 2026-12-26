package gamedata

// basarimlar.yaml (başarımlar, unvanlar, karakter hareketleri) ve mevsim.yaml (tarihe bağlı süs ve hediye).

import (
	"fmt"
	"slices"
	"strings"
	"time"
	"unicode/utf8"

	"mmo/internal/pb"
)

// Başarımın saydığı şey (olcu).
const (
	OlcuSeviye     = "seviye"
	OlcuKesim      = "kesim"
	OlcuBekci      = "bekci"
	OlcuBoss       = "boss"
	OlcuTur        = "tur"
	OlcuGorev      = "harita_gorevi"
	OlcuMuhur      = "muhur"
	OlcuArkadas    = "arkadas"
	OlcuBinek      = "binek"
	OlcuSaat       = "saat"
	OlcuArti       = "arti"
	OlcuPvPPuan    = "pvp_puan"
	OlcuZindan     = "zindan"
	OlcuKule       = "kule"
	OlcuKutu       = "kutu"
	OlcuYanan      = "yanan"
	OlcuOlum       = "olum"
	OlcuHareket    = "hareket"
	OlcuGiris      = "giris"
	OlcuKacis      = "kacis"  // boss'un kırmızı alanından kaçış
	OlcuHazine     = "hazine" // kazılıp alınan hazine
	unvanUzunluk   = 20
	hareketOnEki   = "jest_"
	mevsimGunBicim = "01-02"
)

var olculer = []string{OlcuSeviye, OlcuKesim, OlcuBekci, OlcuBoss, OlcuTur, OlcuGorev, OlcuMuhur, OlcuArkadas, OlcuBinek,
	OlcuSaat, OlcuArti, OlcuPvPPuan, OlcuZindan, OlcuKule, OlcuKutu, OlcuYanan, OlcuOlum, OlcuHareket, OlcuGiris, OlcuKacis, OlcuHazine}

type BasarimAdim struct {
	N     int64  `yaml:"n"`
	Puan  int32  `yaml:"puan"`
	Unvan string `yaml:"unvan"`
}

type Basarim struct {
	Kod      string        `yaml:"kod"`
	Grup     string        `yaml:"grup"`
	Ad       string        `yaml:"ad"`
	Olcu     string        `yaml:"olcu"`
	Aciklama string        `yaml:"aciklama"`
	Adimlar  []BasarimAdim `yaml:"adimlar"`
}

// Hareket: selam, dans gibi görsel karakter hareketi.
type Hareket struct {
	Kod   string `yaml:"kod"`
	Ad    string `yaml:"ad"`
	Surer bool   `yaml:"surer"`
}

type basarimFile struct {
	Basarimlar []Basarim `yaml:"basarimlar"`
	Hareketler []Hareket `yaml:"hareketler"`
}

// MevsimHediye: aralıkta oyuna giren karaktere bir kez giden posta.
type MevsimHediye struct {
	Baslangic  string         `yaml:"baslangic"`
	Bitis      string         `yaml:"bitis"`
	EnAzSeviye int32          `yaml:"en_az_seviye"`
	Gonderen   string         `yaml:"gonderen"`
	Konu       string         `yaml:"konu"`
	Mesaj      string         `yaml:"mesaj"`
	Esyalar    map[string]int `yaml:"esyalar"`
}

type Mevsim struct {
	Kod            string        `yaml:"kod"`
	Ad             string        `yaml:"ad"`
	Acik           bool          `yaml:"acik"`
	Baslangic      string        `yaml:"baslangic"`
	Bitis          string        `yaml:"bitis"`
	Kar            []string      `yaml:"kar"`
	Fisek          string        `yaml:"fisek"`
	FisekSn        int32         `yaml:"fisek_sn"`
	BuyukGosteri   string        `yaml:"buyuk_gosteri"`
	BuyukGosteriSn int32         `yaml:"buyuk_gosteri_sn"`
	Hediye         *MevsimHediye `yaml:"hediye"`

	karIDs  []int32
	fisekID int32
}

type mevsimFile struct {
	Mevsimler []Mevsim `yaml:"mevsimler"`
}

// gunAraligi: "AA-GG" aralığının now'ı içeren ya da yoksa sıradaki tekrarı (bitiş, bitiş gününün ertesi 00.00'ı).
func gunAraligi(bas, bit string, now time.Time) (time.Time, time.Time) {
	b, _ := time.Parse(mevsimGunBicim, bas)
	e, _ := time.Parse(mevsimGunBicim, bit)
	for y := now.Year() - 1; ; y++ {
		from := time.Date(y, b.Month(), b.Day(), 0, 0, 0, 0, now.Location())
		to := time.Date(y, e.Month(), e.Day()+1, 0, 0, 0, 0, now.Location())
		if !to.After(from) {
			to = time.Date(y+1, e.Month(), e.Day()+1, 0, 0, 0, 0, now.Location())
		}
		if now.Before(to) {
			return from, to
		}
	}
}

// Suruyor: mevsim now'da (Türkiye saati) sürüyor mu.
func (m *Mevsim) Suruyor(now time.Time) bool {
	from, _ := gunAraligi(m.Baslangic, m.Bitis, now)
	return m.Acik && !now.Before(from)
}

// HediyeAnahtari: hediye now'da veriliyorsa bu yılki adı ("yilbasi-2027"; bir karaktere bir kez), yoksa "".
func (m *Mevsim) HediyeAnahtari(now time.Time) string {
	if !m.Acik || m.Hediye == nil {
		return ""
	}
	from, _ := gunAraligi(m.Hediye.Baslangic, m.Hediye.Bitis, now)
	if now.Before(from) {
		return ""
	}
	return fmt.Sprintf("%s-%d", m.Kod, from.Year())
}

// PB: istemciye giden süs bilgisi. Mevsim başlamadıysa da gönderilir; istemci saatine kendisi bakar.
func (m *Mevsim) PB(now time.Time) *pb.Season {
	from, to := gunAraligi(m.Baslangic, m.Bitis, now)
	s := &pb.Season{Id: m.Kod, Name: m.Ad, StartMs: from.UnixMilli(), EndMs: to.UnixMilli(), SnowMaps: m.karIDs,
		FireworksMap: m.fisekID, FireworksSeconds: m.FisekSn, GrandSeconds: m.BuyukGosteriSn}
	if m.BuyukGosteri != "" {
		g, _ := gunAraligi(m.BuyukGosteri, m.BuyukGosteri, from)
		s.GrandMs = g.UnixMilli()
	}
	return s
}

// MevsimAt: now'da süren, yoksa ilk başlayacak mevsim (hiç yoksa nil).
func (d *Data) MevsimAt(now time.Time) *Mevsim {
	var best *Mevsim
	var bestFrom time.Time
	for i := range d.Mevsimler {
		m := &d.Mevsimler[i]
		if !m.Acik {
			continue
		}
		if from, _ := gunAraligi(m.Baslangic, m.Bitis, now); best == nil || from.Before(bestFrom) {
			best, bestFrom = m, from
		}
	}
	return best
}

// Hareket: koddan karakter hareketi (yoksa nil).
func (d *Data) Hareket(kod string) *Hareket {
	for i := range d.Hareketler {
		if d.Hareketler[i].Kod == kod {
			return &d.Hareketler[i]
		}
	}
	return nil
}

// loadBasarimlar haritalar, eşyalar yüklendikten sonra çağrılır.
func (d *Data) loadBasarimlar(bf *basarimFile, mf *mevsimFile, bad func(string, ...any)) {
	seen := map[string]bool{}
	for i := range bf.Basarimlar {
		b := &bf.Basarimlar[i]
		where := fmt.Sprintf("basarimlar.yaml: %q", b.Kod)
		if b.Kod == "" || seen[b.Kod] {
			bad("%s: kod boş ya da iki kez yazılmış", where)
		}
		seen[b.Kod] = true
		if b.Ad == "" || b.Grup == "" || !strings.Contains(b.Aciklama, "{n}") {
			bad("%s: ad ve grup yazılmalı, aciklama'da {n} olmalı", where)
		}
		if !slices.Contains(olculer, b.Olcu) {
			bad("%s: olcu %q tanınmıyor (olabilecekler: %s)", where, b.Olcu, strings.Join(olculer, ", "))
		}
		if len(b.Adimlar) == 0 {
			bad("%s: adimlar boş", where)
		}
		for j, a := range b.Adimlar {
			if a.N <= 0 || a.Puan < 0 || (j > 0 && a.N <= b.Adimlar[j-1].N) {
				bad("%s: adımların sayısı artmalı, puanı eksi olmamalı", where)
			}
			if utf8.RuneCountInString(a.Unvan) > unvanUzunluk {
				bad("%s: unvan %q en çok %d harf olabilir", where, a.Unvan, unvanUzunluk)
			}
			if a.Unvan != "" && seen["unvan:"+a.Unvan] {
				bad("%s: unvan %q iki kez yazılmış", where, a.Unvan)
			}
			seen["unvan:"+a.Unvan] = true
		}
	}
	d.Basarimlar = bf.Basarimlar

	for _, h := range bf.Hareketler {
		if h.Kod == "" || h.Ad == "" || seen[hareketOnEki+h.Kod] {
			bad("basarimlar.yaml: hareketler: %q: kod ve ad yazılmalı, kod bir kez geçmeli", h.Kod)
		}
		seen[hareketOnEki+h.Kod] = true
	}
	d.Hareketler = bf.Hareketler

	mapID := func(kod string) int32 {
		for _, h := range d.Maps {
			if h.Kod == kod {
				return h.ID
			}
		}
		bad("mevsim.yaml: %q diye bir harita yok", kod)
		return 0
	}
	day := func(s string) {
		if _, err := time.Parse(mevsimGunBicim, s); err != nil {
			bad("mevsim.yaml: gün %q \"AA-GG\" biçiminde olmalı", s)
		}
	}
	for i := range mf.Mevsimler {
		m := &mf.Mevsimler[i]
		day(m.Baslangic)
		day(m.Bitis)
		if m.BuyukGosteri != "" {
			day(m.BuyukGosteri)
		}
		for _, k := range m.Kar {
			m.karIDs = append(m.karIDs, mapID(k))
		}
		if m.Fisek != "" {
			m.fisekID = mapID(m.Fisek)
		}
		if h := m.Hediye; h != nil {
			day(h.Baslangic)
			day(h.Bitis)
			if h.Konu == "" || h.Gonderen == "" {
				bad("mevsim.yaml: %s: hediyenin konusu ve göndereni yazılmalı", m.Kod)
			}
			for kod, n := range h.Esyalar {
				if d.Items[kod] == nil || n <= 0 {
					bad("mevsim.yaml: %s: hediye eşyası %q yok ya da adedi yanlış", m.Kod, kod)
				}
			}
		}
	}
	d.Mevsimler = mf.Mevsimler
}

// BasarimlarPB, HareketlerPB: girişte istemciye giden tanımlar.
func (d *Data) BasarimlarPB() []*pb.AchievementDef {
	out := make([]*pb.AchievementDef, 0, len(d.Basarimlar))
	for _, b := range d.Basarimlar {
		a := &pb.AchievementDef{Id: b.Kod, Name: b.Ad, Description: b.Aciklama, Group: b.Grup}
		for _, s := range b.Adimlar {
			a.Steps = append(a.Steps, &pb.AchievementStep{Need: s.N, Points: s.Puan, Title: s.Unvan})
		}
		out = append(out, a)
	}
	return out
}

func (d *Data) HareketlerPB() []*pb.EmoteDef {
	out := make([]*pb.EmoteDef, 0, len(d.Hareketler))
	for _, h := range d.Hareketler {
		out = append(out, &pb.EmoteDef{Id: h.Kod, Name: h.Ad, Loop: h.Surer})
	}
	return out
}
