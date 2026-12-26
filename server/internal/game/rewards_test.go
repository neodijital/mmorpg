package game

import (
	"math"
	"strings"
	"testing"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

func TestLoginRewardStreak(t *testing.T) {
	w := testWorld()
	k := w.data.Genel.Sehir.Kahya
	p, _ := join(t, w, 1, "Ayse", k.X, k.Z+2)
	now := time.Now()
	today := w.gameDay(now)
	if d, c := w.loginStatus(p, now); d != 1 || c {
		t.Fatalf("ilk gün 1 olmalı: %d %v", d, c)
	}
	gold := p.gold
	w.handleClaimLogin(p)
	if p.gold != gold+w.data.LoginDays[0].GoldFor(p.Level) || p.progress.LoginDay != 1 || p.progress.LoginDate != today {
		t.Fatalf("1. gün ödülü verilmeli: gold %d, %+v", p.gold, p.progress)
	}
	gold = p.gold
	w.handleClaimLogin(p)
	if p.gold != gold {
		t.Fatal("aynı gün ikinci kez alınmamalı")
	}
	// Dün 3. günü aldıysa bugün 4. gün.
	p.progress.LoginDay, p.progress.LoginDate = 3, dayBefore(today)
	if d, c := w.loginStatus(p, now); d != 4 || c {
		t.Fatalf("seri devam etmeli: %d", d)
	}
	w.handleClaimLogin(p)
	if p.progress.LoginDay != 4 || p.inv.Count("gumus_kutu") != 1 {
		t.Fatalf("4. gün gümüş kutu: %+v", p.progress)
	}
	// Bir gün kaçırılırsa 1'e döner; 7. günden sonra da 1'e döner.
	p.progress.LoginDay, p.progress.LoginDate = 5, dayBefore(dayBefore(today))
	if d, _ := w.loginStatus(p, now); d != 1 {
		t.Fatalf("kaçırılınca 1. gün: %d", d)
	}
	p.progress.LoginDay, p.progress.LoginDate = 7, dayBefore(today)
	if d, _ := w.loginStatus(p, now); d != 1 {
		t.Fatalf("7 günden sonra baştan: %d", d)
	}
	// Kâhya'dan uzakta alınamaz.
	w.teleport(p, 300, 300)
	gold = p.gold
	w.handleClaimLogin(p)
	if p.gold != gold {
		t.Fatal("uzaktan alınmamalı")
	}
	// Kayıt ve geri yükleme.
	pr := loadProgress(p.progress.marshal())
	if pr.LoginDay != 7 || pr.QuestDate != today || len(pr.Quests) != len(p.progress.Quests) {
		t.Fatalf("ilerleme geri yüklenemedi: %+v", pr)
	}
}

func TestDailyQuest(t *testing.T) {
	w := testWorld()
	k := w.data.Genel.Sehir.Kahya
	p, _ := join(t, w, 1, "Ayse", k.X, k.Z+2)
	if len(p.progress.Quests) == 0 || len(p.progress.Quests) > w.data.DailyQuests {
		t.Fatalf("görev verilmeli: %+v", p.progress.Quests)
	}
	for _, qp := range p.progress.Quests {
		q := w.data.Quests[qp.ID]
		if p.Level < q.Seviye.Min || p.Level > q.Seviye.Max {
			t.Fatalf("seviyeye uygun olmayan görev: %s", q.Kod)
		}
	}
	qp := &p.progress.Quests[0]
	q := w.data.Quests[qp.ID]
	w.handleClaimQuest(p, &pb.ClaimQuestRequest{QuestId: q.Kod})
	if qp.Claimed {
		t.Fatal("bitmeden teslim edilmemeli")
	}
	for i := int32(0); i < q.Adet+3; i++ {
		w.questKill(p, q.Canavar)
	}
	if qp.Have != q.Adet {
		t.Fatalf("sayaç hedefte durmalı: %d", qp.Have)
	}
	gold, xp, lvl := p.gold, p.exp, p.Level
	w.handleClaimQuest(p, &pb.ClaimQuestRequest{QuestId: q.Kod})
	if !qp.Claimed || p.gold != gold+q.Odul.Gold || (p.exp == xp && p.Level == lvl) {
		t.Fatalf("ödül verilmeli: gold %d→%d", gold, p.gold)
	}
	gold = p.gold
	w.handleClaimQuest(p, &pb.ClaimQuestRequest{QuestId: q.Kod})
	if p.gold != gold {
		t.Fatal("iki kez teslim edilmemeli")
	}
	// Yeni gün: görevler yenilenir.
	p.progress.QuestDate = "2000-01-01"
	w.lastDay = ""
	w.updateDay(time.Now())
	if p.progress.QuestDate != w.gameDay(time.Now()) || p.progress.Quests[0].Claimed {
		t.Fatalf("yeni günde görevler yenilenmeli: %+v", p.progress)
	}
	env := w.rewardStateMsg(p, time.Now())
	if st := env.GetRewardState(); len(st.LoginDays) != 7 || len(st.Quests) == 0 || st.NextResetMs <= time.Now().UnixMilli() {
		t.Fatalf("durum mesajı eksik: %+v", st)
	}
}

func TestOpenBox(t *testing.T) {
	w := testWorld()
	h := w.data.Genel.Sehir.Hazinedar
	// Hazinedar'dan uzakta kutu açılmaz.
	far, _ := join(t, w, 3, "Uzak", 100, 100)
	far.inv.Add(w.data, "bronz_kutu", 1)
	w.handleUseItem(far, &pb.UseItemRequest{Slot: slotOf(far, "bronz_kutu")})
	if far.inv.Count("bronz_kutu") != 1 {
		t.Fatal("kutu Hazinedar'dan uzakta açılmamalı")
	}
	p, _ := join(t, w, 1, "Ayse", h.X, h.Z+2)
	box := w.data.Boxes["altin_kutu"]
	p.inv.Add(w.data, "altin_kutu", 50)
	gold := p.gold
	for i := 0; i < 50; i++ {
		w.handleUseItem(p, &pb.UseItemRequest{Slot: slotOf(p, "altin_kutu")})
		for s := range p.inv.Slots { // çıkan eşyalar çantayı doldurmasın
			if p.inv.Slots[s].ID != "altin_kutu" {
				p.inv.Slots[s] = Slot{}
			}
		}
	}
	if p.inv.Count("altin_kutu") != 0 {
		t.Fatalf("kutular açılmalı: %d kaldı", p.inv.Count("altin_kutu"))
	}
	pay := func(i int) int64 {
		return 50 * (box.Gold[i] + int64(math.Ceil(box.SeviyeGold[i]*gamedata.CanavarGold(p.Level))))
	}
	if p.gold < gold+pay(0)-50 || p.gold > gold+pay(1) {
		t.Fatalf("Gold aralık dışında: %d", p.gold-gold)
	}
	// Son kutunun boşalttığı tek yer iki eşyaya yetmez: biri çantaya girer, öteki teslimata yazılır, hiçbiri kaybolmaz.
	w2 := testWorld()
	q, _ := join(t, w2, 2, "Veli", h.X, h.Z+2)
	q.inv.Add(w2.data, "bronz_kutu", 1)
	for i := 0; i < 200; i++ {
		q.inv.Add(w2.data, "gumus_plaka_eldiven", 1)
	}
	w2.data.Boxes["bronz_kutu"].Icerik = []gamedata.BoxRoll{{Sans: 100, Items: []gamedata.ItemCount{{Item: "gumus_plaka_eldiven", Count: 1}}}, {Sans: 100, Items: []gamedata.ItemCount{{Item: "gumus_plaka_zirh", Count: 1}}}}
	w2.handleUseItem(q, &pb.UseItemRequest{Slot: slotOf(q, "bronz_kutu")})
	teslim := map[string]int{}
	for _, e := range w2.saver.order {
		if e.op != nil {
			for _, d := range e.op.Deliveries {
				teslim[d.ItemID] += d.Count
			}
		}
	}
	if q.inv.Count("bronz_kutu") != 0 || teslim["gumus_plaka_zirh"] != 1 || len(teslim) != 1 {
		t.Fatalf("kutu açılmalı, sığmayan zırh teslimata yazılmalı: %d kutu, teslimat %v", q.inv.Count("bronz_kutu"), teslim)
	}
}

// Yavuz kararı 25.12.2026: Bronz, Gümüş ve Altın Kutu'dan iksir çıkmaz; her birinden kendi set kademesinin 16 parçası
// ve unique silah çıkabilir.
func TestBoxContents(t *testing.T) {
	d := testWorld().data
	for kod, derece := range map[string]string{"bronz_kutu": "gumus", "gumus_kutu": "gumus", "altin_kutu": "altin"} {
		set, silah := 0, map[pb.CharacterClass]bool{}
		for _, r := range d.Boxes[kod].Icerik {
			for _, ic := range r.Items {
				it := d.Items[ic.Item]
				if it.Tur == "iksir" {
					t.Errorf("%s: iksir çıkmamalı (%s)", kod, it.Kod)
				}
				if it.Derece != "" {
					set++
					if it.Derece != derece {
						t.Errorf("%s: %s %s kademesinden olmalı", kod, it.Kod, derece)
					}
				}
				if it.Tur == "silah" && it.Unique {
					for _, cl := range it.Classes {
						silah[cl] = true
					}
				}
			}
		}
		if set != 16 || len(silah) != 4 {
			t.Errorf("%s: 16 set parçası ve 4 sınıfa unique silah olmalı: %d, %d", kod, set, len(silah))
		}
	}
}

func TestDelayedRuns(t *testing.T) {
	w := testWorld()
	n := 0
	w.after(time.Hour, func() { n += 10 })
	w.after(0, func() { n++ })
	w.runDelayed(time.Now())
	if n != 1 || len(w.delayed) != 1 {
		t.Fatalf("yalnız zamanı gelen çalışmalı: n=%d kalan=%d", n, len(w.delayed))
	}
	w.runDelayed(time.Now().Add(2 * time.Hour))
	if n != 11 || len(w.delayed) != 0 {
		t.Fatalf("hepsi çalışmalı: n=%d", n)
	}
}

// Günlük kutu yalnız son görevle birlikte ve bir kez verilir; pencere onu önceden gösterir.
func TestDailyQuestBonus(t *testing.T) {
	for _, q := range testWorld().data.QuestOrder {
		for _, it := range q.Odul.Items {
			if strings.HasSuffix(it.Item, "_kutu") {
				t.Errorf("%s: kutu tek görevden değil, günün bitiş ödülünden gelir", q.Kod)
			}
		}
	}
	for lvl, kod := range map[int32]string{5: "bronz_kutu", 60: "gumus_kutu"} {
		w := testWorld()
		k := w.data.Genel.Sehir.Kahya
		p, _ := join(t, w, 1, "Ayse", k.X, k.Z+2)
		p.Level = lvl
		p.progress.QuestDate = ""
		w.refreshQuests(p, time.Now())
		n := len(p.progress.Quests)
		if n != w.data.DailyQuests {
			t.Fatalf("%d. seviyede %d görev", lvl, n)
		}
		for i := range p.progress.Quests {
			qp := &p.progress.Quests[i]
			qp.Have = w.data.Quests[qp.ID].Adet
			shown := 0
			for _, it := range w.rewardStateMsg(p, time.Now()).GetRewardState().Quests[i].RewardItems {
				if it.ItemId == kod {
					shown++
				}
			}
			w.handleClaimQuest(p, &pb.ClaimQuestRequest{QuestId: qp.ID})
			want := 0
			if i == n-1 {
				want = 1
			}
			if p.inv.Count(kod) != want || shown != want {
				t.Fatalf("%d. seviye, %d. teslim: %d kutu, gösterilen %d, beklenen %d", lvl, i+1, p.inv.Count(kod), shown, want)
			}
			w.handleClaimQuest(p, &pb.ClaimQuestRequest{QuestId: qp.ID})
		}
		if p.inv.Count(kod) != 1 {
			t.Fatal("günlük kutu bir kez verilir")
		}
	}
}
