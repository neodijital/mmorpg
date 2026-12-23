package game

import (
	"testing"

	"mmo/internal/gamedata"
)

func chainByKod(t *testing.T, d *gamedata.Data, kod string) *gamedata.MapQuestChain {
	t.Helper()
	for _, ch := range d.MapQuestChains {
		if ch.Kod == kod {
			return ch
		}
	}
	t.Fatalf("bölüm yok: %s", kod)
	return nil
}

// Şehir bölümü: NPC'lere gidince görev kendiliğinden biter, ödül hemen gelir, sıradaki açılır.
func TestHaritaGorevSehirTuru(t *testing.T) {
	w := testWorld()
	k := w.data.Genel.Sehir.Kahya
	p, _ := join(t, w, 1, "Ayse", k.X, k.Z+2)
	ch := chainByKod(t, w.data, "aurelia")
	first := &ch.Gorevler[0]
	if q := currentMapQuest(p, ch); q != first || q.NPC != "kahya" {
		t.Fatalf("ilk görev Kâhya olmalı: %+v", q)
	}
	xp := p.exp
	w.updateMapQuests()
	if !p.progress.mapQuests().Done[first.Kod] || p.exp != xp+first.Odul.XP {
		t.Fatalf("Kâhya'nın yanında görev bitmeli ve XP gelmeli: %d → %d", xp, p.exp)
	}
	// Sıradaki görev (Demirci) uzaktayken bitmez.
	next := currentMapQuest(p, ch)
	if next == nil || next.NPC != "demirci" {
		t.Fatalf("sıradaki Demirci olmalı: %+v", next)
	}
	w.updateMapQuests()
	if p.progress.mapQuests().Done[next.Kod] {
		t.Fatal("Demirci'ye gitmeden bitmemeli")
	}
	xp = p.exp
	w.teleport(p, next.X, next.Z+3)
	w.updateMapQuests()
	if !p.progress.mapQuests().Done[next.Kod] || p.exp != xp+next.Odul.XP {
		t.Fatalf("Demirci'de bitmeli ve XP gelmeli: %d → %d", xp, p.exp)
	}
	// Bölümün geri kalanı: her hedefe git.
	for q := currentMapQuest(p, ch); q != nil; q = currentMapQuest(p, ch) {
		if q.Kind != gamedata.MapQuestVisit {
			t.Fatalf("şehir bölümünde gitme görevi olmalı: %s", q.Kod)
		}
		gold := p.gold
		w.teleport(p, q.X+1, q.Z+1)
		w.updateMapQuests()
		if p.gold != gold+q.Odul.Gold {
			t.Fatalf("%s: ödül Gold'u gelmeli: %d → %d", q.Kod, gold, p.gold)
		}
		if !p.progress.mapQuests().Done[q.Kod] {
			t.Fatalf("%s: hedefte bitmeli (%v, %v)", q.Kod, q.X, q.Z)
		}
	}
	infos := w.mapQuestInfos(p)
	if len(infos) != len(w.data.MapQuestChains) || !infos[0].Done || infos[1].Done || infos[1].Step != 1 {
		t.Fatalf("pencere bilgisi yanlış: %+v", infos[:2])
	}
	// Kayıt ve geri yükleme.
	pr := loadProgress(p.progress.marshal())
	if len(pr.MapQuests.Done) != len(ch.Gorevler) {
		t.Fatalf("ilerleme geri yüklenemedi: %+v", pr.MapQuests)
	}
}

// Kesme görevi: seviye yetmezken saymaz, sonra sayar; bitince ödül verilir ve bir daha sayılmaz.
func TestHaritaGorevKesme(t *testing.T) {
	w := testWorld()
	p, _ := join(t, w, 1, "Ayse", 100, 100)
	ch := chainByKod(t, w.data, "orman")
	mq := p.progress.mapQuests()
	var q *gamedata.MapQuest
	for i := range ch.Gorevler { // kesme görevine kadar olanları bitmiş say
		if ch.Gorevler[i].Kind == gamedata.MapQuestKill {
			q = &ch.Gorevler[i]
			break
		}
		mq.Done[ch.Gorevler[i].Kod] = true
	}
	if q == nil || q.Seviye <= 1 {
		t.Fatalf("ormanda seviyeli kesme görevi olmalı: %+v", q)
	}
	w.questKill(p, q.Canavar)
	if mq.Have[q.Kod] != 0 {
		t.Fatal("seviye yetmezken saymamalı")
	}
	p.Level = q.Seviye
	gold := p.gold
	for i := int32(0); i < q.Adet-1; i++ {
		w.questKill(p, q.Canavar)
	}
	if mq.Have[q.Kod] != q.Adet-1 || mq.Done[q.Kod] {
		t.Fatalf("sayaç %d olmalı: %d", q.Adet-1, mq.Have[q.Kod])
	}
	w.questKill(p, "yaban_domuzu") // başka canavar saymaz
	if mq.Have[q.Kod] != q.Adet-1 {
		t.Fatal("başka canavar saymamalı")
	}
	w.questKill(p, q.Canavar)
	if !mq.Done[q.Kod] || mq.Have[q.Kod] != 0 || p.gold != gold+q.Odul.Gold || p.Level <= q.Seviye-1 {
		t.Fatalf("görev bitmeli: done=%v gold %d→%d", mq.Done[q.Kod], gold, p.gold)
	}
	if next := currentMapQuest(p, ch); next == nil || next.Index != q.Index+1 {
		t.Fatalf("sıradaki görev açılmalı: %+v", next)
	}
}

// Denge: görevlerin hepsini yapan oyuncu (yalnız görevdeki kesimler ve görev ödülleri) Kara Cam bölümünün
// sonunda 50. seviyeye ulaşır; saatte bir çıkan boss'ları kaçırsa bile hiçbir görevde seviyesi yetersiz kalmaz;
// 60'a görevlerle ulaşılmaz.
func TestHaritaGorevDengesi(t *testing.T) {
	d := loadTestData()
	type sim struct {
		level int32
		exp   int64
	}
	add := func(s *sim, xp int64) {
		s.exp += xp
		for s.level < d.MaxLevel && s.exp >= d.XPNeeded(s.level) {
			s.exp -= d.XPNeeded(s.level)
			s.level++
		}
	}
	killXP := func(m *gamedata.Monster, lv int32) int64 {
		// Canavar aralığındaki her seviyede eşit olasılıkla doğar: ortalama XP ortadaki seviyeninki.
		avg := float64(m.Seviye.Min+m.Seviye.Max) / 2
		xp := int64(float64(m.XP) * (1 + d.SeviyeArtisi*(avg-float64(m.Seviye.Min))))
		return greyXP(d, xp, lv, int32(avg+0.5))
	}
	rare := func(q *gamedata.MapQuest) bool { // saatte bir çıkan tek boss
		return q.Kind == gamedata.MapQuestKill && q.Adet == 1 && d.Monsters[q.Canavar].YenidenDogma >= 1800
	}
	run := func(skipRare bool) (levels map[string]int32) {
		levels = map[string]int32{}
		s := &sim{level: 1}
		for _, ch := range d.MapQuestChains {
			for i := range ch.Gorevler {
				q := &ch.Gorevler[i]
				if skipRare && rare(q) {
					continue
				}
				if s.level < q.Seviye {
					t.Errorf("%s (boss'lar atlanınca=%v): seviye %d gerekli, oyuncu %d", q.Kod, skipRare, q.Seviye, s.level)
				}
				if q.Kind == gamedata.MapQuestKill {
					for range q.Adet {
						add(s, killXP(d.Monsters[q.Canavar], s.level))
					}
				}
				add(s, q.Odul.XP)
			}
			levels[ch.Kod] = s.level
		}
		return levels
	}
	all := run(false)
	if lv := all["kul_karacam"]; lv != 50 {
		t.Errorf("Kara Cam bölümü bitince 50. seviye olmalı: %d", lv)
	}
	if lv := all["kul_zirve"]; lv >= d.MaxLevel {
		t.Errorf("görevlerle %d. seviyeye ulaşılmamalı: %d", d.MaxLevel, lv)
	}
	run(true)
	t.Logf("bölüm sonu seviyeleri: %v", all)
}

// Bölge bekçisi görevi istemciye işaretli gider: takipçi oyuncuyu belirsiz saatte çıkan bekçiye kilitlemez.
func TestHaritaGorevBekciIsareti(t *testing.T) {
	w := testWorld()
	p, _ := join(t, w, 1, "Ayse", 100, 100)
	ch := chainByKod(t, w.data, "cayirlar")
	mq := p.progress.mapQuests()
	for i := range ch.Gorevler {
		q := &ch.Gorevler[i]
		for _, info := range w.mapQuestInfos(p) {
			if info.ChainId != ch.Kod {
				continue
			}
			want := q.Canavar != "" && w.data.Monsters[q.Canavar].Bekci
			if info.Id != q.Kod || info.Guardian != want {
				t.Fatalf("%s: bekçi işareti %v olmalı: %+v", q.Kod, want, info)
			}
		}
		mq.Done[q.Kod] = true
	}
}
