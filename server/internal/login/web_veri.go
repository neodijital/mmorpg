package login

import (
	"bytes"
	"cmp"
	"fmt"
	"os"
	"path/filepath"
	"slices"
	"strings"
	"time"

	"gopkg.in/yaml.v3"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// Sitenin oyun verisinden (server/data) çıkardığı tanıtım bilgisi. Haritalar, yaratıklar, yetenekler ve etkinlik
// saatleri oyunla birlikte değişsin diye elle yazılmaz; burada yalnız tanıtım cümleleri vardır.

var istanbul = func() *time.Location {
	if l, err := time.LoadLocation("Europe/Istanbul"); err == nil {
		return l
	}
	return time.FixedZone("TR", 3*3600)
}()

// siteBilgi: data/site.yaml.
type siteBilgi struct {
	Adres       string `yaml:"adres"`
	GooglePlay  string `yaml:"google_play"`
	Sirket      string `yaml:"sirket"`
	PostaAdresi string `yaml:"posta_adresi"`
	Eposta      string `yaml:"eposta"`
	Topluluk    []struct {
		Ad    string `yaml:"ad"`
		Adres string `yaml:"adres"`
	} `yaml:"topluluk"`
}

type siteYetenek struct {
	Ad     string
	Seviye int32
}

type siteSinif struct {
	Kod, Ad, Aciklama string
	Uzun, Rol, Silah  string
	Menzil            string
	Insan, Elf        string // resimler
	Yetenekler        []siteYetenek
}

type siteYaratik struct {
	Ad, Resim, Yazi string
	Seviye          string
	Bekci, Boss     bool
	Siklik          string // boss: "günde 2 kez"
}

type siteHarita struct {
	Kod, Ad, Seviye, Resim, Yazi string
	PvP                          bool
	Yaratiklar                   []siteYaratik
}

type siteEtkinlik struct {
	Kod, Ad, Aciklama, Gunler, Saat, Resim, Odul string
	MinSeviye                                    int32
	SureDk                                       int
	olay                                         *gamedata.Event
}

type siteBolum struct{ Baslik, Ozet string }

type siteVeri struct {
	Bilgi        siteBilgi
	Siniflar     []siteSinif
	Haritalar    []siteHarita
	Savas        []siteHarita // PvP haritaları
	Bosslar      []siteYaratik
	Etkinlikler  []siteEtkinlik
	Bolumler     []siteBolum
	Zindan       *siteZindan // kapalıysa nil: sayfa ve bağlantıları görünmez
	Kule         *siteKule   // kapalıysa nil
	Hazine       *siteHazine // kapalıysa nil
	Duello       *siteDuello // kapalıysa nil
	Kutular      []siteKutu
	EsyaGruplari []siteEsyaGrubu
	sinifNo      map[string]pb.CharacterClass
	EnSeviye     int32
	Yaratik      int // yaratık çeşidi
}

// sınıfların tanıtım cümleleri (kod → uzun yazı, rol, silah) ve resimleri.
var sinifYazi = map[string][4]string{
	"savasci": {"Düşman önce ona çarpar. Kalkanını kaldırır, narasını atar, kalabalığın ortasına atılır. Partinin arkası onun durduğu yerde güvendedir.",
		"Ön saf, koruyucu", "Kılıç", "warrior"},
	"cevik": {"İster hançerle gölgeden çıkar, ister yayla uzaktan indirir. Zırhı ince, sabrı kısadır; dövüşü uzamadan bitirmeyi sever.",
		"Yakın ya da uzak hasar", "Çift hançer ya da yay", "rogue"},
	"buyucu": {"Ateş, buz ve yıldırım onun elinden çıkar. Kalabalığı dondurur, üstüne meteor indirir. Yanına kadar gelen düşman ise onun en büyük derdidir.",
		"Uzak hasar, alan büyüsü", "Asa", "mage"},
	"saglikci": {"İyi bir parti onunla başlar. Yaraları kapatır, dostlarını kutsar, düşeni ayağa kaldırır. Yıldırımı da küçümsenecek gibi değildir.",
		"İyileştirme, destek", "Topuz", "priest"},
}

var haritaResim = map[string][2]string{
	"cayirlar":    {"harita_agora", "Aurelia'nın surlarının dibindeki geniş çayırlar. Hayvanlar huysuz, yollar haydut dolu. Her yolculuk burada başlar."},
	"orman":       {"harita_orman", "Yapraklar konuşur, ama artık fısıldayan başka bir şey. Goblinler ilk kez bir krala boyun eğiyor."},
	"bataklik":    {"harita_bataklik", "Sis yüz yıl önce çöktü ve bir daha kalkmadı. İçinde bir kadın dolaşıyor, kime rastlasa aynı ismi soruyor."},
	"kanyon":      {"harita_kanyon", "Kızıl kumların altında dev solucanlar, üstünde tek sancak altında toplanan orklar var."},
	"kul":         {"harita_kul", "Güneş Mührü bu dağın ocağında döküldü, Ejder de altına kapatıldı. Yer yer lav akar, dağ yine tütüyor."},
	"savas_ovasi": {"harita_kale", "İnsanlar ve elfler yüz yıldır burada aynı soru için dövüşüyor: Mührü kim bozdu?"},
	"war_camp":    {"harita_savas", "Sınır Savaşı'nın yapıldığı yer. Üç bayrağı en uzun tutan halk kazanır ve 24 saat fazladan XP alır."},
	"taht_vadisi": {"harita_taht_vadisi", "Kale Savaşı'nın vadisi. Tahtı ve kuleleri tutan klan kalenin sahibi olur."},
	"jungle":      {"harita_jungle", "Sarmaşıklar arasında iki parti yarışır. Dört aşama, bir arena, tek kazanan."},
}

var etkinlikResim = map[string]string{"canavar_dalgalari": "harita_er_meydani", "hazine_avi": "harita_er_meydani",
	"sinir_savasi": "harita_savas", "jungle": "harita_jungle", "kale_savasi": "taht"}

var gunAdlari = []struct {
	gun time.Weekday
	ad  string
}{{time.Monday, "Pazartesi"}, {time.Tuesday, "Salı"}, {time.Wednesday, "Çarşamba"}, {time.Thursday, "Perşembe"},
	{time.Friday, "Cuma"}, {time.Saturday, "Cumartesi"}, {time.Sunday, "Pazar"}}

func seviyeYazi(l gamedata.LevelRange) string {
	if l.Min == l.Max {
		return fmt.Sprint(l.Min)
	}
	return fmt.Sprintf("%d-%d", l.Min, l.Max)
}

func siteVerisi(dir string) (*siteVeri, error) {
	d, err := gamedata.Load(dir)
	if err != nil {
		return nil, err
	}
	v := &siteVeri{EnSeviye: d.MaxLevel, EsyaGruplari: siteEsyalari(d), sinifNo: map[string]pb.CharacterClass{}}
	b, err := os.ReadFile(filepath.Join(dir, "site.yaml"))
	if err != nil {
		return nil, err
	}
	if err := yaml.Unmarshal(bytes.TrimPrefix(b, []byte("\xef\xbb\xbf")), &v.Bilgi); err != nil {
		return nil, fmt.Errorf("site.yaml: %w", err)
	}
	v.Bilgi.Adres = strings.TrimRight(v.Bilgi.Adres, "/")

	for _, c := range []pb.CharacterClass{pb.CharacterClass_CLASS_WARRIOR, pb.CharacterClass_CLASS_ROGUE, pb.CharacterClass_CLASS_MAGE, pb.CharacterClass_CLASS_PRIEST} {
		k := d.Classes[c]
		if k == nil {
			continue
		}
		v.sinifNo[k.Kod] = c
		y := sinifYazi[k.Kod]
		s := siteSinif{Kod: k.Kod, Ad: k.Ad, Aciklama: k.Aciklama, Uzun: y[0], Rol: y[1], Silah: y[2],
			Insan: "s_insan_" + y[3], Elf: "s_elf_" + y[3]}
		if k.Menzil < 5 {
			s.Menzil = "Yakın"
		} else {
			s.Menzil = fmt.Sprintf("%g metre", k.Menzil)
		}
		if k.Kod == "cevik" {
			s.Menzil = "Yakın (hançer), uzak (yay)"
		}
		for _, x := range d.SkillsByClass[c] {
			if !strings.HasPrefix(x.Kod, "duello_") {
				s.Yetenekler = append(s.Yetenekler, siteYetenek{x.Ad, x.Seviye})
			}
		}
		slices.SortStableFunc(s.Yetenekler, func(a, b siteYetenek) int { return cmp.Compare(a.Seviye, b.Seviye) })
		v.Siniflar = append(v.Siniflar, s)
	}

	yazi := map[string]string{}
	if d.Story != nil {
		for _, x := range d.Story.For(pb.Faction_FACTION_FIRST).Beasts {
			yazi[x.Id] = x.Text
		}
	}
	yaratik := func(m *gamedata.Monster) siteYaratik {
		y := siteYaratik{Ad: m.Ad, Seviye: seviyeYazi(m.Seviye), Yazi: yazi[m.Kod], Bekci: m.Bekci, Boss: m.Boss}
		if r := "y_" + m.Kod; resimVar(r) {
			y.Resim = r
		}
		return y
	}
	v.Yaratik = len(yazi)
	v.Zindan, v.Kule, v.Hazine, v.Kutular = siteZindani(d, yaratik), siteKulesi(d, yaratik), siteHazinesi(d), siteKutulari(d)
	for _, h := range d.Maps {
		r, ok := haritaResim[h.Kod]
		if !ok {
			continue
		}
		sh := siteHarita{Kod: h.Kod, Ad: h.Ad, Seviye: seviyeYazi(h.Seviye), Resim: r[0], Yazi: r[1], PvP: h.PvP}
		if h.PvP {
			v.Savas = append(v.Savas, sh)
			continue
		}
		var kodlar []string
		for _, a := range d.Areas {
			if a.Harita == h.Kod || (a.Harita == "" && h.ID == 1) {
				kodlar = append(kodlar, a.Canavar)
				for _, k := range a.Karisik {
					kodlar = append(kodlar, k.Canavar)
				}
			}
		}
		slices.SortFunc(kodlar, func(a, b string) int {
			x, y := d.Monsters[a], d.Monsters[b]
			return cmp.Or(cmp.Compare(x.Seviye.Min, y.Seviye.Min), cmp.Compare(x.Seviye.Max, y.Seviye.Max), cmp.Compare(a, b))
		})
		for _, k := range slices.Compact(kodlar) {
			if m := d.Monsters[k]; m != nil && !m.Boss {
				sh.Yaratiklar = append(sh.Yaratiklar, yaratik(m))
			}
		}
		slices.SortStableFunc(sh.Yaratiklar, func(a, b siteYaratik) int { return bekciSon(a) - bekciSon(b) })
		v.Haritalar = append(v.Haritalar, sh)
	}
	for _, b := range d.Bosses {
		m := d.Monsters[b.Canavar]
		if m == nil {
			continue
		}
		y := yaratik(m)
		if b.Haftada > 0 {
			y.Siklik = fmt.Sprintf("Haftada %d kez", b.Haftada)
		} else {
			y.Siklik = fmt.Sprintf("Günde %d kez", b.Gunde)
		}
		if h := d.MapsByKod[b.Harita]; h != nil {
			y.Siklik += ", " + h.Ad
		}
		v.Bosslar = append(v.Bosslar, y)
	}
	if d.Story != nil {
		for _, c := range d.Story.For(pb.Faction_FACTION_FIRST).Chapters {
			v.Bolumler = append(v.Bolumler, siteBolum{c.Title, c.Summary})
		}
	}
	for _, e := range d.Events {
		if e.Acik != nil && !*e.Acik {
			continue
		}
		s := siteEtkinlik{Kod: e.Kod, Ad: e.Ad, Aciklama: e.Aciklama, MinSeviye: e.MinSeviye, SureDk: e.SureDk,
			Saat: strings.ReplaceAll(strings.Join(e.Saatler, " ve "), ":", "."), Resim: etkinlikResim[e.Kod], Odul: etkinlikOdulu(d, e), olay: e}
		var g []string
		for _, x := range gunAdlari {
			if e.Days[x.gun] {
				g = append(g, x.ad)
			}
		}
		if s.Gunler = strings.Join(g, ", "); len(g) == 0 || len(g) == 7 {
			s.Gunler = "Her gün"
		}
		v.Etkinlikler = append(v.Etkinlikler, s)
	}
	v.Duello = duelloBilgisi(d)
	return v, nil
}

// etkinlikOdulu: etkinliğin ödül cümlesi (etkinlikler.yaml → odul); ödülü yazılmamışsa boş.
func etkinlikOdulu(d *gamedata.Data, e *gamedata.Event) string {
	kutu := func(l ...string) string {
		var items []gamedata.ItemCount
		for _, k := range l {
			if i := slices.IndexFunc(items, func(x gamedata.ItemCount) bool { return x.Item == k }); i >= 0 {
				items[i].Count++
			} else {
				items = append(items, gamedata.ItemCount{Item: k, Count: 1})
			}
		}
		return esyaYazi(d, items)
	}
	var s []string
	if o := e.Odul; e.Tur == "kale" && o.Herkes != "" {
		s = append(s, "Savaşan klanlardan herkese kişi başı "+kutu(o.Herkes)+", kazanan klana "+kutu(o.Kazanan...))
	} else {
		switch {
		case o.Herkes == "":
		case e.Tur == "sinir":
			s = append(s, fmt.Sprintf("Kampın dışında en az %d dakika savaşan ve sona kalan herkese %s", e.Sinir.OdulDk, kutu(o.Herkes)))
		default:
			s = append(s, "Sona kalan herkese "+kutu(o.Herkes))
		}
		for _, x := range o.Dalga {
			s = append(s, fmt.Sprintf("%d dalga temizlenince dövüşen herkese %s", x.Temiz, kutu(x.Kutu)))
		}
		if len(o.Sira) > 0 {
			var l []string
			for i, k := range o.Sira {
				l = append(l, fmt.Sprintf("%d. olana %s", i+1, kutu(k)))
			}
			s = append(s, strings.Join(l, ", "))
		}
		if len(o.Kazanan) > 0 && e.Tur == "sinir" {
			s = append(s, "Kazanan halkın savaşçılarına ayrıca "+kutu(o.Kazanan...))
		} else if len(o.Kazanan) > 0 {
			s = append(s, "Kazanan partiye ayrıca "+kutu(o.Kazanan...))
		}
	}
	if len(s) == 0 {
		return ""
	}
	return strings.Join(s, ". ") + "."
}

func bekciSon(y siteYaratik) int {
	if y.Bekci {
		return 1
	}
	return 0
}

func resimVar(ad string) bool {
	f, err := webDosya.Open("web/resim/" + ad + ".webp")
	if err != nil {
		return false
	}
	f.Close()
	return true
}

// siradaki: başlamasına en az kalan etkinlikler.
type siradaki struct {
	siteEtkinlik
	Bas     time.Time
	Suruyor bool
}

func (v *siteVeri) Siradakiler(now time.Time, n int) []siradaki {
	var out []siradaki
	t := now.In(istanbul)
	for _, e := range v.Etkinlikler {
		en := siradaki{siteEtkinlik: e}
		for g := -1; g <= 7; g++ {
			gun := time.Date(t.Year(), t.Month(), t.Day()+g, 0, 0, 0, 0, istanbul)
			if len(e.olay.Days) > 0 && !e.olay.Days[gun.Weekday()] {
				continue
			}
			for _, s := range e.olay.Times {
				bas := gun.Add(time.Duration(s[0])*time.Hour + time.Duration(s[1])*time.Minute)
				if bas.Add(time.Duration(e.SureDk)*time.Minute).After(now) && (en.Bas.IsZero() || bas.Before(en.Bas)) {
					en.Bas, en.Suruyor = bas, !bas.After(now)
				}
			}
		}
		if !en.Bas.IsZero() {
			out = append(out, en)
		}
	}
	slices.SortStableFunc(out, func(a, b siradaki) int { return a.Bas.Compare(b.Bas) })
	return out[:min(n, len(out))]
}
