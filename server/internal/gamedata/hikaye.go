package gamedata

// hikaye.yaml: oyunun hikâyesi (NPC konuşmaları, açılış ve son anlatımı, yükleme ekranı satırları). Yalnız yazı;
// oyunun kurallarını etkilemez. Dünyanın aslı ve yazım kuralları dosyanın başında.

import (
	"slices"
	"strings"
	"unicode/utf8"

	"mmo/internal/pb"
)

const (
	storyLineMax     = 170 // telefonda konuşma kutusuna sığan harf
	storyGreetingMax = 70  // baş üstü balonu
	storyNewsMax     = 90  // duyurunun eki
)

type storySoz struct {
	Kim string `yaml:"kim"`
	Soz string `yaml:"soz"`
}

type storyKisi struct {
	Ad    *string `yaml:"ad"`
	Unvan string  `yaml:"unvan"`
	Resim string  `yaml:"resim"`
}

type storyKare struct {
	Resim string `yaml:"resim"`
	Yazi  string `yaml:"yazi"`
	Insan string `yaml:"insan"`
	Elf   string `yaml:"elf"`
}

type storyBolum struct {
	Baslik   string                `yaml:"baslik"`
	Ozet     string                `yaml:"ozet"`
	Giris    []storySoz            `yaml:"giris"`
	Gorevler map[string][]storySoz `yaml:"gorevler"`
}

type storySelam struct {
	Parca int32  `yaml:"parca"`
	Soz   string `yaml:"soz"`
}

type storyFile struct {
	Kisiler   map[string]storyKisi    `yaml:"kisiler"`
	Acilis    []storyKare             `yaml:"acilis"`
	Son       []storyKare             `yaml:"son"`
	Parcalar  []string                `yaml:"parcalar"`
	Bolumler  map[string]storyBolum   `yaml:"bolumler"`
	Haritalar map[string][]string     `yaml:"haritalar"`
	Selamlar  map[string][]storySelam `yaml:"selamlar"`
	// Yaratiklar: Yaratık Defteri; canavar kodu → Ptolemaios'un notu.
	Yaratiklar map[string]string `yaml:"yaratiklar"`
	// Duyurular: dünya bossu duyurularının arkasına eklenen sözler.
	Duyurular map[string]BossLines `yaml:"duyurular"`
}

// BossLines, tellalın bir dünya bossu için sözleri: ortaya çıkınca, yenilince, kimse yenemeden gidince.
type BossLines struct {
	Geldi   string `yaml:"geldi"`
	Yenildi string `yaml:"yenildi"`
	Gitti   string `yaml:"gitti"`
}

// Story, istemciye girişte gönderilen hikâye. Açılış iki ırka farklı anlatılır, gerisi ortaktır.
type Story struct {
	byRace map[pb.Faction]*pb.Story
	seen   map[string]bool // StorySeenRequest'te kabul edilen adlar
	Bosses map[string]BossLines
}

// For, oyuncunun ırkının hikâyesi (tanınmayan ırkta insanınki).
func (s *Story) For(f pb.Faction) *pb.Story {
	if st := s.byRace[f]; st != nil {
		return st
	}
	return s.byRace[pb.Faction_FACTION_FIRST]
}

// Known, istemcinin "gördüm" diyebileceği bir anlatım mı.
func (s *Story) Known(id string) bool { return s.seen[id] }

// loadStory görev zincirlerinden (loadMapQuests) sonra çağrılır.
func (d *Data) loadStory(sf *storyFile, bad func(string, ...any)) {
	const file = "hikaye.yaml: "
	st := &pb.Story{ShardQuests: sf.Parcalar}
	d.Story = &Story{byRace: map[pb.Faction]*pb.Story{}, seen: map[string]bool{"acilis": true, "son": true}, Bosses: sf.Duyurular}

	lines := func(where string, list []storySoz) []*pb.StoryLine {
		out := make([]*pb.StoryLine, 0, len(list))
		for _, l := range list {
			if _, ok := sf.Kisiler[l.Kim]; !ok {
				bad(file+"%s: kim %q kisiler'de yok", where, l.Kim)
			}
			if l.Soz == "" || utf8.RuneCountInString(l.Soz) > storyLineMax {
				bad(file+"%s: söz boş ya da %d harften uzun: %q", where, storyLineMax, l.Soz)
			}
			out = append(out, &pb.StoryLine{Who: l.Kim, Text: l.Soz})
		}
		return out
	}

	for kod, k := range sf.Kisiler {
		p := &pb.StoryPerson{Id: kod, Title: k.Unvan, Image: k.Resim}
		if p.Image == "" && kod != "anlatici" {
			p.Image = kod
		}
		if k.Ad != nil {
			p.Name = *k.Ad
		} else if n, ok := d.cityNPC(kod); ok {
			p.Name = n.Ad
		} else if m := d.Monsters[kod]; m != nil {
			p.Name = m.Ad
		} else {
			bad(file+"kisiler: %s: ad yazılmamış; şehir NPC'si ya da canavar da değil", kod)
		}
		st.People = append(st.People, p)
	}

	for _, ch := range d.MapQuestChains {
		b, ok := sf.Bolumler[ch.Kod]
		if !ok {
			bad(file+"bolumler: %s bölümü yok (gorevler.yaml'da var)", ch.Kod)
			continue
		}
		d.Story.seen[ch.Kod] = true
		sc := &pb.StoryChapter{ChainId: ch.Kod, Title: b.Baslik, Summary: b.Ozet, Intro: lines(ch.Kod+" giris", b.Giris)}
		for i := range ch.Gorevler {
			q := &ch.Gorevler[i]
			l := lines(q.Kod, b.Gorevler[q.Kod])
			// Sayıyla kesilen canavarın sözü avı durdurmaz; gitme görevi ve tek hedef (elit, bekçi, boss) sahnedir.
			sc.Quests = append(sc.Quests, &pb.StoryQuest{Id: q.Kod, Name: q.Ad, Lines: l, Scene: q.Kind != MapQuestKill || q.Adet == 1})
		}
		for kod := range b.Gorevler {
			if q := d.MapQuests[kod]; q == nil || q.Chain != ch {
				bad(file+"%s: %q bu bölümün görevi değil", ch.Kod, kod)
			}
		}
		st.Chapters = append(st.Chapters, sc)
	}
	for kod := range sf.Bolumler {
		if !d.Story.seen[kod] {
			bad(file+"bolumler: %s gorevler.yaml'da yok", kod)
		}
	}
	for _, kod := range sf.Parcalar {
		if d.MapQuests[kod] == nil {
			bad(file+"parcalar: %q görevi yok", kod)
		}
	}
	for kod := range sf.Haritalar {
		if d.MapsByKod[kod] == nil {
			bad(file+"haritalar: %q haritalar.yaml'da yok", kod)
		}
	}
	for _, m := range d.Maps {
		if l := sf.Haritalar[m.Kod]; len(l) > 0 {
			st.Tips = append(st.Tips, &pb.StoryTips{MapId: m.ID, Lines: l})
		}
	}
	for npc, list := range sf.Selamlar {
		if !slices.ContainsFunc(st.People, func(k *pb.StoryPerson) bool { return k.Id == npc }) {
			bad(file+"selamlar: %q kisiler'de yok", npc)
		}
		for _, g := range list {
			if utf8.RuneCountInString(g.Soz) > storyGreetingMax {
				bad(file+"selamlar: %s: söz %d harften uzun: %q", npc, storyGreetingMax, g.Soz)
			}
			st.Greetings = append(st.Greetings, &pb.StoryGreeting{Npc: npc, Shards: g.Parca, Text: g.Soz})
		}
	}

	for kod, yazi := range sf.Yaratiklar {
		if d.Monsters[kod] == nil {
			bad(file+"yaratiklar: %q canavarlar.yaml'da yok", kod)
		}
		if n := utf8.RuneCountInString(yazi); n == 0 || n > storyLineMax {
			bad(file+"yaratiklar: %s: not boş ya da %d harften uzun", kod, storyLineMax)
		}
	}
	for _, m := range d.MonsterOrder {
		if yazi := sf.Yaratiklar[m.Kod]; yazi != "" {
			st.Beasts = append(st.Beasts, &pb.StoryBeast{Id: m.Kod, Text: yazi})
		}
	}

	for kod, b := range sf.Duyurular {
		if m := d.Monsters[kod]; m == nil || !m.Boss {
			bad(file+"duyurular: %q dünya bossu değil", kod)
		}
		for _, soz := range []string{b.Geldi, b.Yenildi, b.Gitti} {
			if n := utf8.RuneCountInString(soz); n == 0 || n > storyNewsMax {
				bad(file+"duyurular: %s: söz boş ya da %d harften uzun: %q", kod, storyNewsMax, soz)
			}
		}
	}

	slides := func(where string, list []storyKare, f pb.Faction) []*pb.StorySlide {
		out := make([]*pb.StorySlide, 0, len(list))
		for i, k := range list {
			text := k.Yazi
			if text == "" {
				text = map[pb.Faction]string{pb.Faction_FACTION_FIRST: k.Insan, pb.Faction_FACTION_SECOND: k.Elf}[f]
			}
			if strings.TrimSpace(text) == "" || k.Resim == "" {
				bad(file+"%s: %d. karenin yazısı ya da resmi boş", where, i+1)
			}
			out = append(out, &pb.StorySlide{Image: k.Resim, Text: text})
		}
		return out
	}
	for _, f := range []pb.Faction{pb.Faction_FACTION_FIRST, pb.Faction_FACTION_SECOND} {
		d.Story.byRace[f] = &pb.Story{People: st.People, Chapters: st.Chapters, ShardQuests: st.ShardQuests, Tips: st.Tips,
			Greetings: st.Greetings, Beasts: st.Beasts, Opening: slides("acilis", sf.Acilis, f), Ending: slides("son", sf.Son, f)}
	}
}
