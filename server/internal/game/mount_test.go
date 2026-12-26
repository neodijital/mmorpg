package game

import (
	"testing"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

func TestMountLearnRideAndDismount(t *testing.T) {
	w := testWorld()
	p, _ := join(t, w, 1, "Atli", 300, 300)
	if len(w.data.Binek.Order) == 0 || w.data.Binek.ByKod["at"] == nil {
		t.Fatal("binekler.yaml'da at olmalı")
	}
	// Bineği yokken binemez.
	w.handleMountToggle(p, &pb.MountToggleRequest{MountId: "at"})
	if p.Mount != "" {
		t.Fatal("sahip olmadığı bineğe binmemeli")
	}
	// Süreli atı kullanınca süresi başlar; ikincisi üstüne eklenir. Kalıcı binek yoktur.
	now := time.Now()
	p.inv.Slots[5] = Slot{ID: "doru_at_7", Count: 1}
	p.inv.Slots[6] = Slot{ID: "doru_at_15", Count: 1}
	for _, x := range []struct{ slot, days int32 }{{5, 7}, {6, 22}} {
		w.handleUseItem(p, &pb.UseItemRequest{Slot: x.slot})
		left := w.timedUntil(p, timedMount, "at", now).Sub(now)
		if want := time.Duration(x.days) * 24 * time.Hour; p.inv.Slots[x.slot].ID != "" || (left-want).Abs() > time.Minute {
			t.Fatalf("%d gün olmalı: %v", x.days, left)
		}
	}
	if pr := loadProgress(p.progress.marshal()); pr.Sureli["binek:at"] == 0 || len(pr.Binildi) != 1 {
		t.Fatalf("binek kaydedilmeli: %+v", pr)
	}

	// Dövüşten hemen sonra binemez.
	p.lastCombat = time.Now()
	w.handleMountToggle(p, &pb.MountToggleRequest{MountId: "at"})
	if p.Mount != "" {
		t.Fatal("dövüşteyken binmemeli")
	}
	p.lastCombat = time.Time{}
	w.handleMountToggle(p, &pb.MountToggleRequest{MountId: "at"})
	if p.Mount != "at" || p.info().Mount != "at" {
		t.Fatal("bineğe binmeli ve başkaları görmeli")
	}

	// Binekteyken hız sınırı yükselir: yaya hızının 1,5 katı kabul edilir.
	p.lastMove = time.Now().Add(-time.Second)
	x0 := p.X
	w.handleMove(p, &pb.MoveRequest{Position: &pb.Vec2{X: p.X + 9, Z: p.Z}, Moving: true})
	if p.X != x0+9 {
		t.Fatalf("binekte 9 m/sn kabul edilmeli: %v", p.X)
	}

	// Hasar almak indirmez; saldırınca iner, az sonra hız sınırı yayaya döner.
	hp := p.HP
	w.damagePlayer(p, 1, time.Now())
	if p.HP >= hp || p.Mount != "at" {
		t.Fatalf("hasar alan binekte kalmalı: can %d → %d, binek %q", hp, p.HP, p.Mount)
	}
	m := testMonster(w, "yaban_domuzu", p.X+1, p.Z)
	w.handleAttack(p, &pb.AttackRequest{TargetId: m.ID})
	if p.Mount != "" || p.target != m.ID {
		t.Fatal("saldırınca binekten inmeli")
	}
	w.handleAttack(p, &pb.AttackRequest{})
	p.fastUntil = time.Time{}
	p.lastMove = time.Now().Add(-time.Second)
	x0 = p.X
	w.handleMove(p, &pb.MoveRequest{Position: &pb.Vec2{X: p.X + 9, Z: p.Z}, Moving: true})
	if p.X != x0 {
		t.Fatal("yayayken 9 m/sn reddedilmeli")
	}

	// Bin-in arası bekleme, sonra tekrar binip aynı tuşla iner.
	p.lastCombat = time.Time{}
	w.handleMountToggle(p, &pb.MountToggleRequest{MountId: "at"})
	if p.Mount != "" {
		t.Fatal("bekleme dolmadan binmemeli")
	}
	p.nextMount = time.Time{}
	w.handleMountToggle(p, &pb.MountToggleRequest{MountId: "at"})
	p.nextMount = time.Time{}
	w.handleMountToggle(p, &pb.MountToggleRequest{MountId: "at"})
	if p.Mount != "" {
		t.Fatal("aynı bineğe tekrar basınca inmeli")
	}
}

// Kutulardan at ve kartalın 7, 15 ve 30 günlüğü çıkar, ejderha çıkmaz (yalnız mağazada); canavardan düşmez, tüccarda satılmaz (Yavuz, 26.12.2026).
func TestTimedMountsFromBoxes(t *testing.T) {
	w := testWorld()
	days := map[string]map[int]bool{}
	for _, b := range w.data.Boxes {
		for _, r := range b.Icerik {
			for _, ic := range r.Items {
				if tr := w.data.Items[ic.Item].Timed; tr != nil {
					if !w.bound(Slot{ID: ic.Item}) {
						t.Errorf("%s: kutudan çıkan binek karaktere bağlı olmalı", ic.Item)
					}
					if days[tr.ID] == nil {
						days[tr.ID] = map[int]bool{}
					}
					days[tr.ID][tr.Days] = true
				}
			}
		}
	}
	if len(days["ejderha"]) > 0 {
		t.Error("ejderha yalnız mağazada satılır, kutudan çıkmamalı")
	}
	for _, m := range w.data.Binek.Order {
		if m.Kod == "ejderha" {
			continue
		}
		if d := days[m.Kod]; !d[7] || !d[15] || !d[30] {
			t.Errorf("%s: kutulardan 7, 15 ve 30 günlüğü çıkmalı: %v", m.Kod, d)
		}
	}
	for _, it := range w.data.ItemOrder {
		if it.Timed != nil && (it.Dukkanda || it.Fiyat > 0) {
			t.Errorf("%s tüccarda satılmamalı", it.Kod)
		}
	}
}

// Eski kalıcı binek ve mühürler 30 güne döner.
func TestPermanentMountsConverted(t *testing.T) {
	now := time.Now()
	pr := loadProgress([]byte(`{"binekler":["at"],"yardimcilar":["peri"]}`))
	pr.surelendir(now)
	want := now.Add(720 * time.Hour).UnixMilli()
	if pr.Sureli["binek:at"] != want || pr.Sureli["yardimci:peri"] != want || len(pr.Binildi) != 1 {
		t.Fatalf("30 güne dönmeli: %+v", pr)
	}
	pr = loadProgress(pr.marshal())
	pr.surelendir(now)
	if pr.Sureli["binek:at"] != want {
		t.Fatal("ikinci girişte süre uzamamalı")
	}
	if gamedata.MigrateItemID("at_muhru") != "doru_at_30_bagli" || gamedata.MigrateItemID("ayi_muhru") != "kosucu_kartal_30_bagli" {
		t.Fatal("eski mühür 30 günlük eşyaya dönmeli")
	}
}
