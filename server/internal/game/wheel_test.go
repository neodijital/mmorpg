package game

import (
	"math"
	"testing"
	"time"

	"mmo/internal/pb"
)

// Şans Çarkı (cark.yaml; Yavuz kararı 19.12.2026): günde 1 bedava, sonra 1M Gold'la günde en çok 5;
// her sınıfın çark silahı oyundaki en güçlü silah.
func TestWheelData(t *testing.T) {
	d := loadTestData()
	c := d.Wheel
	if c == nil || !c.Acik || c.BedavaGunluk != 1 || c.GoldUcret != 1_000_000 || c.GoldGunlukEnFazla != 5 {
		t.Fatalf("çark ayarları: %+v", c)
	}
	if math.Abs(c.Total-100) > 0.001 {
		t.Fatalf("şanslar toplamı 100 olmalı: %v", c.Total)
	}
	// Her sınıfın çarkta bir dilimi var; dilimdeki silahlar o sınıfın Efsane silahından güçlü.
	efsane := map[string]string{"cark_kilici": "efsane_alp_silahi", "cark_hanceri": "efsane_akinci_silahi",
		"cark_yayi": "efsane_akinci_yayi", "cark_asasi": "efsane_kam_silahi", "cark_topuzu": "efsane_otaci_silahi",
		"cark_gurzu": "efsane_otaci_silahi"}
	classSlices := map[pb.CharacterClass]int{}
	var weaponChance float64
	for _, s := range c.Dilimler {
		cls := map[pb.CharacterClass]bool{}
		for _, ic := range s.Choices {
			it := d.Items[ic.Item]
			if it.Kaynak != "cark" || it.IsCostume() { // süreli kostüm silah değil (costume_test.go)
				continue
			}
			for _, cl := range it.Classes {
				cls[cl] = true
			}
			e := d.Items[efsane[it.Kod]]
			if e == nil || it.Saldiri <= e.Saldiri || !it.Unique || it.Seviye != 60 {
				t.Errorf("%s: 60. seviye unique ve %v'den güçlü olmalı", it.Kod, e)
			}
		}
		for cl := range cls {
			classSlices[cl]++
		}
		if len(cls) > 0 {
			weaponChance += s.Sans
		}
	}
	for _, cl := range []pb.CharacterClass{pb.CharacterClass_CLASS_WARRIOR, pb.CharacterClass_CLASS_ROGUE,
		pb.CharacterClass_CLASS_MAGE, pb.CharacterClass_CLASS_PRIEST} {
		if classSlices[cl] != 1 {
			t.Errorf("%v: çarkta tam bir silah dilimi olmalı (%d)", cl, classSlices[cl])
		}
	}
	if math.Abs(weaponChance-0.2) > 1e-9 {
		t.Errorf("silah dilimlerinin toplam şansı %%0,2 olmalı: %v", weaponChance)
	}
	// Çark silahları Jungle taşlarından çıkmaz.
	for _, b := range d.Boxes {
		if b.Rastgele == nil {
			continue
		}
		for _, it := range b.Rastgele.Items {
			if it.Kaynak == "cark" {
				t.Errorf("%s: %s Jungle taşından çıkmamalı", b.Esya, it.Kod)
			}
		}
	}
	// Pick: dilim sınırları.
	if c.Pick(0) != 0 || c.Pick(c.Dilimler[0].Sans) != 1 || c.Pick(c.Total-1e-9) != len(c.Dilimler)-1 {
		t.Error("Pick dilim sınırlarında yanlış")
	}
}

func TestWheelSpin(t *testing.T) {
	w := testWorld()
	p := skillUser(t, w, 1, "Ayse", pb.CharacterClass_CLASS_WARRIOR, 100, 100)
	now := time.Now()
	used := func() (int, int) { return w.wheelUsed(p, now) }
	spin := func(useGold bool) { w.handleWheelSpin(p, 0, &pb.WheelSpinRequest{UseGold: useGold}) }

	// Düşük seviye: çevrilmez.
	p.Level = w.data.Wheel.MinSeviye - 1
	spin(false)
	if f, g := used(); f != 0 || g != 0 {
		t.Fatalf("düşük seviyede çevrilmemeli: %d/%d", f, g)
	}
	p.Level = 60

	// Çanta doluysa çevrilmez, hak harcanmaz.
	saved := append([]Slot(nil), p.inv.Slots...)
	for i := range p.inv.Slots {
		p.inv.Slots[i] = Slot{ID: "goksel_kilic", Count: 1}
	}
	spin(false)
	if f, _ := used(); f != 0 {
		t.Fatal("çanta doluyken bedava hak harcanmamalı")
	}
	p.inv.Slots = saved

	// 1 bedava.
	p.gold = 0
	spin(false)
	if f, g := used(); f != 1 || g != 0 {
		t.Fatalf("bedava çevirme sayılmadı: %d/%d", f, g)
	}
	if st := w.wheelState(p, now); st.FreeLeft != 0 || st.GoldLeft != 5 || len(st.Slices) != len(w.data.Wheel.Dilimler) {
		t.Fatalf("durum: %+v", st)
	}
	// Bedava bitti: use_gold olmadan ve Gold yetmezken çevrilmez.
	spin(false)
	spin(true)
	if _, g := used(); g != 0 {
		t.Fatal("Gold'suz ya da onaysız çevrilmemeli")
	}
	// 1M Gold'la günde 5.
	for i := 0; i < 7; i++ {
		before := p.gold + 1_000_000
		p.gold = before
		spin(true)
		_, g := used()
		want := min(i+1, 5)
		if g != want {
			t.Fatalf("%d. Gold'lu çevirme: sayaç %d, beklenen %d", i+1, g, want)
		}
		if i < 5 && p.gold-before > 100_000-1_000_000 {
			t.Fatalf("1M Gold alınmadı: %d → %d", before, p.gold)
		}
		if i >= 5 && p.gold != before {
			t.Fatalf("hak bitince Gold alınmamalı: %d → %d", before, p.gold)
		}
	}
	// Ertesi gün haklar yenilenir.
	p.progress.Cark.Date = dayBefore(w.gameDay(now))
	if f, g := used(); f != 0 || g != 0 {
		t.Fatalf("yeni günde sayaçlar sıfır olmalı: %d/%d", f, g)
	}
}

// Çok çevirmede dilimler yazılı şanslarla gelir (±%0,5 puan).
func TestWheelOdds(t *testing.T) {
	w := testWorld()
	c := w.data.Wheel
	const n = 400_000
	hits := make([]int, len(c.Dilimler))
	for i := 0; i < n; i++ {
		hits[c.Pick(w.rng.Float64()*c.Total)]++
	}
	for i, s := range c.Dilimler {
		got := float64(hits[i]) * 100 / n
		if math.Abs(got-s.Sans) > 0.5 {
			t.Errorf("%d. dilim: %%%.2f geldi, yazılı %%%.2f", i+1, got, s.Sans)
		}
	}
}
