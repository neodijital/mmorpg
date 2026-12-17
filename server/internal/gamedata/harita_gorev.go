package gamedata

// gorevler.yaml → harita_gorevleri: her haritanın tek seferlik görev zinciri (bölüm).
// Bir bölümün görevleri sırayla yapılır: biri bitince ödülü (XP, bazen az Gold) hemen verilir ve sıradaki açılır.
// Bir görev, gereken seviyeye gelmeden ilerlemez. Görev bir kez yapılır, bir daha çıkmaz.
// Görev türleri:
//   canavar + adet: o canavardan bu kadar kes (ganimeti alan / partide payı olan sayılır).
//   npc: şehirdeki bir NPC'nin (kahya, tuccar, demirci, hazinedar, bankaci, tellal, pvp_tuccar) ya da
//        bölümün haritasındaki gezgin tüccarın (bolge_tuccar) veya geçit taşının (gecit) yanına git.
//   yer: agora → pazar meydanına git.
//   varis: true → bölümün haritasına gir.

import "fmt"

type MapQuestKind int

const (
	MapQuestKill MapQuestKind = iota
	MapQuestVisit
	MapQuestArrive
)

// MapQuest, bir bölümdeki tek görev.
type MapQuest struct {
	Kod      string `yaml:"kod"`
	Ad       string `yaml:"ad"`
	Aciklama string `yaml:"aciklama"`
	Seviye   int32  `yaml:"seviye"` // bu seviyeden önce ilerlemez
	Canavar  string `yaml:"canavar"`
	Adet     int32  `yaml:"adet"`
	NPC      string `yaml:"npc"`
	Yer      string `yaml:"yer"`
	Varis    bool   `yaml:"varis"`
	Odul     Reward `yaml:"odul"`

	Kind   MapQuestKind   `yaml:"-"`
	Chain  *MapQuestChain `yaml:"-"`
	Index  int            `yaml:"-"` // bölümdeki sırası (0'dan)
	X, Z   float32        `yaml:"-"` // gidilecek yer (dünya koordinatı), MapQuestVisit için
	Radius float32        `yaml:"-"`
}

// Need, görevin bitmesi için gereken sayı (gitme görevlerinde 1).
func (q *MapQuest) Need() int32 {
	if q.Kind == MapQuestKill {
		return q.Adet
	}
	return 1
}

// MapQuestChain, bir haritanın (ya da Kül Dağları gibi büyük haritanın bir kuşağının) görev zinciri.
type MapQuestChain struct {
	Kod      string     `yaml:"kod"`
	Bolum    string     `yaml:"bolum"`
	Harita   string     `yaml:"harita"`
	Gorevler []MapQuest `yaml:"gorevler"`

	Map *Harita `yaml:"-"`
}

func (d *Data) cityNPC(kod string) (NPC, bool) {
	s := d.Genel.Sehir
	switch kod {
	case "kahya":
		return s.Kahya, true
	case "tuccar":
		return s.Tuccar, true
	case "demirci":
		return s.Demirci, true
	case "hazinedar":
		return s.Hazinedar, true
	case "bankaci":
		return s.Bankaci, true
	case "tellal":
		return s.Tellal, true
	case "pvp_tuccar":
		return s.PvPTuccar, true
	}
	return NPC{}, false
}

// loadMapQuests, harita görevlerini doğrular ve gidilecek yerleri dünya koordinatına çevirir.
func (d *Data) loadMapQuests(chains []MapQuestChain, bad func(string, ...any)) {
	d.MapQuests = map[string]*MapQuest{}
	seen := map[string]bool{}
	for i := range chains {
		ch := &chains[i]
		where := fmt.Sprintf("gorevler.yaml: harita_gorevleri: %d. bölüm (%s)", i+1, ch.Kod)
		if ch.Kod == "" || ch.Bolum == "" || seen[ch.Kod] {
			bad("%s: kod/bolum boş veya kod tekrar ediyor", where)
			continue
		}
		seen[ch.Kod] = true
		ch.Map = d.MapsByKod[ch.Harita]
		if ch.Map == nil {
			bad("%s: harita %q haritalar.yaml'da yok", where, ch.Harita)
			continue
		}
		if len(ch.Gorevler) == 0 {
			bad("%s: görev yok", where)
		}
		city := ch.Map == d.Maps[0]
		for j := range ch.Gorevler {
			q := &ch.Gorevler[j]
			q.Chain, q.Index = ch, j
			if q.Kod == "" || q.Ad == "" || d.MapQuests[q.Kod] != nil || d.Quests[q.Kod] != nil {
				bad("%s: %d. görevin kodu/adı boş veya kod tekrar ediyor (%q)", where, j+1, q.Kod)
				continue
			}
			if q.Seviye < 1 {
				q.Seviye = 1
			}
			if q.Odul.Gold < 0 || q.Odul.XP < 0 || (q.Odul.Gold == 0 && q.Odul.XP == 0) {
				bad("%s: %s: ödül XP ya da Gold olmalı, eksi olamaz", where, q.Kod)
			}
			if len(q.Odul.Esyalar) > 0 {
				bad("%s: %s: harita görevi eşya vermez (ödül kendiliğinden verilir, çanta dolu olabilir)", where, q.Kod)
			}
			kinds := 0
			if q.Canavar != "" {
				kinds++
				q.Kind = MapQuestKill
				if d.Monsters[q.Canavar] == nil {
					bad("%s: %s: canavar %q canavarlar.yaml'da yok", where, q.Kod, q.Canavar)
				}
				if q.Adet < 1 {
					bad("%s: %s: adet en az 1 olmalı", where, q.Kod)
				}
			}
			if q.NPC != "" {
				kinds++
				q.Kind = MapQuestVisit
				q.Radius = d.Genel.Sehir.IslemMesafesi + 2
				switch q.NPC {
				case "bolge_tuccar":
					if ch.Map.Tuccar == nil {
						bad("%s: %s: %s haritasında gezgin tüccar yok", where, q.Kod, ch.Harita)
						break
					}
					q.X, q.Z = ch.Map.Tuccar.X, ch.Map.Tuccar.Z
				case "gecit":
					if len(ch.Map.Gecitler) == 0 {
						bad("%s: %s: %s haritasında geçit yok", where, q.Kod, ch.Harita)
						break
					}
					q.X, q.Z, q.Radius = ch.Map.Gecitler[0].X, ch.Map.Gecitler[0].Z, 6
				default:
					n, ok := d.cityNPC(q.NPC)
					if !ok {
						bad("%s: %s: npc %q tanınmıyor (kahya, tuccar, demirci, hazinedar, bankaci, tellal, pvp_tuccar, bolge_tuccar, gecit)", where, q.Kod, q.NPC)
					} else if !city {
						bad("%s: %s: şehir NPC'si %q yalnız şehrin haritasındaki bölümde olur", where, q.Kod, q.NPC)
					}
					q.X, q.Z = n.X, n.Z
				}
			}
			if q.Yer != "" {
				kinds++
				q.Kind = MapQuestVisit
				switch q.Yer {
				case "agora":
					a := d.Genel.Pazar.Alan
					q.X, q.Z, q.Radius = a.X, a.Z, max(a.Genislik, a.Derinlik)/2
					if !city {
						bad("%s: %s: agora yalnız şehrin haritasındaki bölümde olur", where, q.Kod)
					}
				default:
					bad("%s: %s: yer %q tanınmıyor (agora)", where, q.Kod, q.Yer)
				}
			}
			if q.Varis {
				kinds++
				q.Kind = MapQuestArrive
			}
			if kinds != 1 {
				bad("%s: %s: görev ya canavar, ya npc, ya yer, ya da varis olmalı (yalnız biri)", where, q.Kod)
			}
			d.MapQuests[q.Kod] = q
		}
		d.MapQuestChains = append(d.MapQuestChains, ch)
	}
}
