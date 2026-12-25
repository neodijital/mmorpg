package game

import (
	"slices"
	"strings"
	"testing"
	"time"

	"mmo/internal/pb"
)

// Hikâye: her görevin bitince söylenecek sözü vardır, açılış ırka göre değişir.
func TestHikayeTam(t *testing.T) {
	d := loadTestData()
	insan, elf := d.Story.For(pb.Faction_FACTION_FIRST), d.Story.For(pb.Faction_FACTION_SECOND)
	if len(insan.Opening) == 0 || len(insan.Opening) != len(elf.Opening) || len(insan.Ending) == 0 {
		t.Fatalf("açılış ve son anlatımı olmalı: %d, %d, %d", len(insan.Opening), len(elf.Opening), len(insan.Ending))
	}
	fark := false
	for i := range insan.Opening {
		fark = fark || insan.Opening[i].Text != elf.Opening[i].Text
	}
	if !fark {
		t.Error("iki ırkın açılışı aynı")
	}
	if len(insan.ShardQuests) != 8 {
		t.Errorf("Güneş Mührü sekiz parça: %d", len(insan.ShardQuests))
	}
	if len(insan.Chapters) != len(d.MapQuestChains) {
		t.Fatalf("her görev zincirinin bölümü olmalı: %d / %d", len(insan.Chapters), len(d.MapQuestChains))
	}
	for _, ch := range insan.Chapters {
		if ch.Title == "" || ch.Summary == "" {
			t.Errorf("%s: başlık ya da özet boş", ch.ChainId)
		}
		for _, q := range ch.Quests {
			if len(q.Lines) == 0 {
				t.Errorf("%s bitince kimse konuşmuyor", q.Id)
			}
		}
	}
}

// Görülen anlatım bir kez yazılır, kayıtta kalır, uydurma ad kabul edilmez.
func TestHikayeGoruldu(t *testing.T) {
	w := testWorld()
	p, _ := join(t, w, 1, "Ayse", 100, 100)
	for _, id := range []string{"acilis", "acilis", "orman", "yok_boyle_bir_sey", ""} {
		w.handleStorySeen(p, &pb.StorySeenRequest{Id: id})
	}
	if got := loadProgress(p.progress.marshal()).MapQuests.Story; !slices.Equal(got, []string{"acilis", "orman"}) {
		t.Fatalf("görülenler: %v", got)
	}
}

// Mühür parçaları sayılır; sekizincisi bütün sunucuya duyurulur.
func TestMuhurParcalari(t *testing.T) {
	w := testWorld()
	p, _ := join(t, w, 1, "Ayse", 100, 100)
	_, tc := join(t, w, 2, "Bora", 110, 100)
	duyuru := make(chan bool, 1)
	go func() {
		for m := range tc.in {
			if c := m.GetChatMsg(); c != nil && strings.Contains(c.Text, "Ayse Güneş Mührü") {
				duyuru <- true
				return
			}
		}
	}()
	for i, kod := range w.data.Story.For(p.Faction).ShardQuests {
		w.completeMapQuest(p, w.data.MapQuests[kod])
		if have, all := w.shardCount(p); have != i+1 || all != 8 {
			t.Fatalf("%s sonrası %d/%d", kod, have, all)
		}
	}
	select {
	case <-duyuru:
	case <-time.After(3 * time.Second):
		t.Fatal("son parça öbür oyunculara duyurulmalı")
	}
}

// Boss görevi: bossun bölgesi yoktur, istemciye çıktığı harita ve yer gider.
func TestBossGoreviHedefi(t *testing.T) {
	w := testWorld()
	p, _ := join(t, w, 1, "Ayse", 100, 100)
	ch := chainByKod(t, w.data, "eski_devler")
	p.Level = 60
	for i := range ch.Gorevler {
		q := &ch.Gorevler[i]
		b := w.bossPlace(w.data.Monsters[q.Canavar])
		if b == nil {
			t.Fatalf("%s: %s bosslar.yaml'da yok", q.Kod, q.Canavar)
		}
		for _, info := range w.mapQuestInfos(p) {
			if info.ChainId != ch.Kod {
				continue
			}
			if h := w.data.MapAt(b.X, b.Z); info.MapId != h.ID || !info.HasTarget || info.Target.X != b.X || !info.Guardian {
				t.Errorf("%s: hedef yanlış: %+v", q.Kod, info)
			}
		}
		w.questKill(p, q.Canavar)
		if !p.progress.mapQuests().Done[q.Kod] {
			t.Errorf("%s: boss kesilince bitmeli", q.Kod)
		}
	}
}

// Günlük görevler: her seviyede en az iki seçenek vardır ve hiçbir görev oyuncuyu boyunu çok aşan bir canavara yollamaz.
func TestGunlukGorevSeviyeleri(t *testing.T) {
	d := loadTestData()
	for lv := int32(1); lv <= d.MaxLevel; lv++ {
		n := 0
		for _, q := range d.QuestOrder {
			if lv >= q.Seviye.Min && lv <= q.Seviye.Max {
				n++
			}
		}
		if n < 2 {
			t.Errorf("%d. seviyede %d günlük görev var", lv, n)
		}
	}
	for _, q := range d.QuestOrder {
		m := d.Monsters[q.Canavar]
		if q.Seviye.Min < m.Seviye.Min-3 || q.Seviye.Max < m.Seviye.Max {
			t.Errorf("%s: %d-%d. seviyeye %s (%d-%d) veriliyor", q.Kod, q.Seviye.Min, q.Seviye.Max, m.Ad, m.Seviye.Min, m.Seviye.Max)
		}
	}
}

// Yaratık Defteri: her canavarın notu var, ilk kesiş haber verilir, eski karakter bitmiş görevlerinin sayısıyla başlar.
func TestYaratikDefteri(t *testing.T) {
	w := testWorld()
	notlu := map[string]bool{}
	for _, b := range w.data.Story.For(pb.Faction_FACTION_FIRST).Beasts {
		notlu[b.Id] = true
	}
	for _, m := range w.data.MonsterOrder {
		if !notlu[m.Kod] {
			t.Errorf("hikaye.yaml → yaratiklar: %s (%s) için not yok", m.Kod, m.Ad)
		}
	}
	p, _ := join(t, w, 1, "Ayse", 100, 100)
	w.questKill(p, "boz_kurt")
	w.questKill(p, "boz_kurt")
	if got := loadProgress(p.progress.marshal()).MapQuests.Kills; len(got) != 1 || got["boz_kurt"] != 2 {
		t.Fatalf("defter: %v", got)
	}

	eski, _ := join(t, w, 2, "Bora", 100, 100)
	var q = w.data.MapQuests["cayirlar_boz_kurt"]
	eski.progress.MapQuests = &MapQuestProgress{Done: map[string]bool{q.Kod: true, "aurelia_kahya": true, "eski_gorev": true}}
	w.questKill(eski, "cayir_tavsani")
	if got := w.beasts(eski); len(got) != 2 || got["boz_kurt"] != q.Adet || got["cayir_tavsani"] != 1 {
		t.Fatalf("eski karakterin defteri: %v", got)
	}
}

// Dünya bossunu yenen parti bütün sunucuya duyurulur; sıradan canavar duyurulmaz.
func TestBossYenildiDuyurusu(t *testing.T) {
	w := testWorld()
	p, _ := join(t, w, 1, "Ayse", 100, 100)
	q, _ := join(t, w, 2, "Cem", 100, 100)
	_, tc := join(t, w, 3, "Bora", 110, 100)
	duyuru := make(chan string, 4)
	go func() {
		for m := range tc.in {
			if c := m.GetChatMsg(); c != nil && strings.Contains(c.Text, "yenildi!") {
				duyuru <- c.Text
			}
		}
	}()
	w.bossDefeated(&Monster{def: w.data.Monsters["boz_kurt"]}, []*Player{p})
	w.bossDefeated(&Monster{def: w.data.Monsters["tepegoz"]}, []*Player{p, q})
	select {
	case got := <-duyuru:
		if !strings.HasPrefix(got, "Kiklop yenildi! Yenenler: Ayse, Cem.") || !strings.HasSuffix(got, w.data.Story.Bosses["tepegoz"].Yenildi) {
			t.Fatalf("duyuru: %q", got)
		}
	case <-time.After(2 * time.Second):
		t.Fatal("boss yenilince duyuru gelmedi")
	}
	for _, m := range w.data.MonsterOrder {
		if _, ok := w.data.Story.Bosses[m.Kod]; m.Boss != ok && m.Kod != w.data.Zindan.Boss { // zindan boss'u duyurulmaz
			t.Errorf("hikaye.yaml → duyurular: %s, boss %v, söz %v", m.Kod, m.Boss, ok)
		}
	}
}
