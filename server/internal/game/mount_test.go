package game

import (
	"testing"
	"time"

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
	// Mührü kullanınca öğrenir, mühür gider.
	p.inv.Add(w.data, "at_muhru", 2)
	slot := -1
	for i, s := range p.inv.Slots {
		if s.ID == "at_muhru" {
			slot = i
		}
	}
	w.handleUseItem(p, &pb.UseItemRequest{Slot: int32(slot)})
	if !w.ownsMount(p, "at") || p.inv.Count("at_muhru") != 1 {
		t.Fatalf("at öğrenilmeli, bir mühür gitmeli: %v %d", p.progress.Mounts, p.inv.Count("at_muhru"))
	}
	// İkinci mühür harcanmaz.
	w.handleUseItem(p, &pb.UseItemRequest{Slot: int32(slot)})
	if p.inv.Count("at_muhru") != 1 || len(p.progress.Mounts) != 1 {
		t.Fatal("aynı binek ikinci kez öğrenilmemeli")
	}
	// Kalıcı: kayıttan geri gelir.
	if pr := loadProgress(p.progress.marshal()); len(pr.Mounts) != 1 || pr.Mounts[0] != "at" {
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

func TestMountSealsOnlyFromBoxes(t *testing.T) {
	w := testWorld()
	for _, m := range w.data.Binek.Order {
		inBox := false
		for _, b := range w.data.Boxes {
			for _, r := range b.Icerik {
				for _, ic := range r.Items {
					inBox = inBox || ic.Item == m.Esya
				}
			}
		}
		if !inBox {
			t.Errorf("%s mührü hiçbir kutudan çıkmıyor", m.Esya)
		}
		if it := w.data.Items[m.Esya]; it.Dukkanda || it.Fiyat > 0 {
			t.Errorf("%s tüccarda satılmamalı", m.Esya)
		}
		for _, md := range w.data.Monsters {
			for _, d := range md.Dusenler {
				if d.Esya == m.Esya {
					t.Errorf("%s canavardan düşmemeli (%s)", m.Esya, md.Kod)
				}
			}
		}
	}
}
