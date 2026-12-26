package game

import (
	"slices"
	"testing"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

func sonPaket[T any](t *testing.T, tc *testClient, al func(*pb.Envelope) *T) *T {
	t.Helper()
	for {
		select {
		case e := <-tc.in:
			if v := al(e); v != nil {
				return v
			}
		case <-time.After(2 * time.Second):
			t.Fatal("beklenen paket gelmedi")
		}
	}
}

// Basamak bir kez bildirilir, sayılar kayıtta kalır, unvan yalnız kazanılınca seçilir ve adın altında görünür.
func TestBasarimVeUnvan(t *testing.T) {
	w := testWorld()
	p, tc := join(t, w, 1, "Ayse", 100, 100)
	now := time.Now()
	w.basarimKontrol(p, now) // ilk denetim: sessiz
	w.beasts(p)["gulyabani"] = 99
	w.basarimKontrol(p, now)
	if p.progress.Basarim.Adim["kesim"] != 0 {
		t.Fatal("99 canavarla ilk basamak bitmemeli")
	}
	w.beasts(p)["gulyabani"]++
	w.basarimKontrol(p, now)
	u := sonPaket(t, tc, func(e *pb.Envelope) *pb.AchievementUnlocked { return e.GetAchievementUnlocked() })
	if u.Id != "kesim" || u.Step != 1 {
		t.Fatalf("kesim 1 beklenirdi: %v", u)
	}

	w.handleTitleSelect(p, &pb.TitleSelectRequest{Title: "Usta Avcı"})
	if p.Title != "" {
		t.Fatal("kazanılmamış unvan seçildi")
	}
	w.beasts(p)["gulyabani"] = 10000
	w.basarimKontrol(p, now)
	w.handleTitleSelect(p, &pb.TitleSelectRequest{Title: "Usta Avcı"})
	if p.Title != "Usta Avcı" || !p.lookDirty {
		t.Fatalf("unvan görünmüyor: %q", p.Title)
	}
	if got := loadProgress(p.progress.marshal()).Basarim; got.Unvan != "Usta Avcı" || got.Adim["kesim"] != 3 {
		t.Fatalf("kayıt: %+v", got)
	}
	// Haftanın unvanı öne geçer, süresi dolunca seçilen geri gelir.
	w.setCastleTitles(map[int64]string{1: titleCastleLord})
	if p.Title != titleCastleLord {
		t.Fatalf("kale unvanı görünmeli: %q", p.Title)
	}
	w.setCastleTitles(nil)
	if p.Title != "Usta Avcı" {
		t.Fatalf("seçilen unvan dönmeli: %q", p.Title)
	}
}

// Eskiden oynamış karakterin geçmişi ilk girişte sessizce sayılır.
func TestBasarimGecmisi(t *testing.T) {
	w := testWorld()
	p, tc := join(t, w, 1, "Ayse", 100, 100)
	p.Level = 60
	w.basarimKontrol(p, time.Now())
	if p.progress.Basarim.Adim["seviye"] != 5 {
		t.Fatalf("seviye basamakları: %v", p.progress.Basarim.Adim)
	}
	w.sendBasarimlar(p, time.Now())
	for {
		e := <-tc.in
		if e.GetAchievementUnlocked() != nil {
			t.Fatal("geçmiş için kutlama gitmemeli")
		}
		if l := e.GetAchievementList(); l != nil {
			if !slices.Contains(l.Titles, "Efsane") || l.Points == 0 || len(l.Entries) != len(w.data.Basarimlar) {
				t.Fatalf("liste: %v", l)
			}
			return
		}
	}
}

// Hareketi çevredeki görür; süren hareket yürüyünce biter; dövüşte yapılmaz.
func TestHareket(t *testing.T) {
	w := testWorld()
	a, _ := join(t, w, 1, "Ayse", 100, 100)
	_, cb := join(t, w, 2, "Bora", 105, 100)
	a.loadingUntil = time.Time{}
	w.data.Hareketler = []gamedata.Hareket{{Kod: "surer", Ad: "Süren", Surer: true}} // oyunda şu an süren hareket yok
	w.handleEmote(a, &pb.EmoteRequest{Id: "boyle_sey_yok"})
	w.handleEmote(a, &pb.EmoteRequest{Id: "surer"})
	if a.Pose != "surer" || a.progress.basarim().Sayac[gamedata.OlcuHareket] != 1 {
		t.Fatalf("süren: %q %v", a.Pose, a.progress.basarim().Sayac)
	}
	w.doTick()
	u := sonPaket(t, cb, func(e *pb.Envelope) *pb.WorldUpdate {
		if u := e.GetWorldUpdate(); u != nil && len(u.Emotes) > 0 {
			return u
		}
		return nil
	})
	if u.Emotes[0].Id != "surer" || u.Emotes[0].EntityId != a.ID {
		t.Fatalf("olay: %v", u.Emotes)
	}
	a.lastMove = time.Now().Add(-time.Second)
	w.handleMove(a, &pb.MoveRequest{Position: &pb.Vec2{X: 101, Z: 100}, Moving: true})
	if a.Pose != "" {
		t.Fatal("yürüyünce hareket bitmeli")
	}
	a.lastEmote, a.lastCombat = time.Time{}, time.Now()
	w.handleEmote(a, &pb.EmoteRequest{Id: "surer"})
	if a.Pose != "" {
		t.Fatal("dövüşte hareket yapılmaz")
	}
}

// Ölüm özeti: kaynağa ve skill'e göre toplanır, eski vuruş sayılmaz, ikinci ölüme taşmaz.
func TestOlumOzeti(t *testing.T) {
	w := testWorld()
	p, tc := join(t, w, 1, "Ayse", 100, 100)
	now := time.Now()
	ayi, buyucu := &Entity{Name: "Boz Ayı", Level: 12, Kind: KindMonster}, &Entity{Name: "Bora", Level: 40, Kind: KindPlayer}
	p.hasarYaz(ayi, "", 999, now.Add(-time.Minute))
	p.hasarYaz(buyucu, "meteor", 300, now.Add(-4*time.Second))
	p.hasarYaz(ayi, "", 50, now.Add(-2*time.Second))
	p.hasarYaz(ayi, "", 60, now)
	p.HP = 10
	w.damagePlayer(p, 60, now)
	r := sonPaket(t, tc, func(e *pb.Envelope) *pb.DeathRecap { return e.GetDeathRecap() })
	if r.Killer != "Boz Ayı" || r.KillerPlayer || r.Total != 410 || r.Seconds != 4 || len(r.Damage) != 2 ||
		r.Damage[0].Skill != "meteor" || r.Damage[1].Amount != 110 || r.Damage[1].Hits != 2 {
		t.Fatalf("özet: %v", r)
	}
	if p.olumOzeti(now) != nil {
		t.Fatal("kayıt boşalmalı")
	}
}

// Mevsim yılbaşını aşar; hediye yalnız kendi günlerinde, yeterli seviyede ve bir kez gider.
func TestMevsimHediyesi(t *testing.T) {
	w := testWorld()
	p, _ := join(t, w, 1, "Ayse", 100, 100)
	m := w.data.MevsimAt(time.Date(2026, 12, 27, 12, 0, 0, 0, istanbul))
	if m == nil || !m.Suruyor(time.Date(2027, 1, 4, 23, 0, 0, 0, istanbul)) || m.Suruyor(time.Date(2027, 1, 5, 0, 0, 0, 0, istanbul)) ||
		m.Suruyor(time.Date(2026, 12, 25, 23, 59, 0, 0, istanbul)) {
		t.Fatal("yılbaşı aralığı yanlış")
	}
	if g := m.PB(time.Date(2026, 12, 27, 12, 0, 0, 0, istanbul)).GrandMs; g != time.Date(2027, 1, 1, 0, 0, 0, 0, istanbul).UnixMilli() {
		t.Fatalf("büyük gösteri: %v", time.UnixMilli(g).In(istanbul))
	}
	posta := func() int { return len(w.mail[1]) }
	w.mevsimHediyesi(p, time.Date(2026, 12, 31, 12, 0, 0, 0, istanbul))
	p.Level = 10
	w.mevsimHediyesi(p, time.Date(2026, 12, 31, 12, 0, 0, 0, istanbul))
	if posta() != 0 {
		t.Fatal("hediye 1 Ocak'tan önce gitmemeli")
	}
	for range 3 {
		w.mevsimHediyesi(p, time.Date(2027, 1, 2, 12, 0, 0, 0, istanbul))
	}
	if posta() != 1 || len(w.mail[1][0].Items) != 1 {
		t.Fatalf("bir hediye beklenirdi: %d", posta())
	}
	if !slices.Equal(p.progress.Hediyeler, []string{"yilbasi-2027"}) {
		t.Fatalf("anahtar: %v", p.progress.Hediyeler)
	}
}
