package game

import (
	"testing"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
	"mmo/internal/store"
)

// Dolu çantayla kutu açılamaz ve sonuca göre geri çevrilmez; birden çok eşya çıkıp sığmazsa kalanı teslimata yazılır.
func TestKutuDoluCanta(t *testing.T) {
	w := testWorld()
	hz := w.data.Genel.Sehir.Hazinedar
	p := skillUser(t, w, 1, "Dolu", pb.CharacterClass_CLASS_WARRIOR, hz.X, hz.Z)
	box := *w.data.Boxes["altin_kutu"]
	esya := func(kod string) []gamedata.ItemCount { return []gamedata.ItemCount{{Item: kod, Count: 1}} }
	kur := func(kutu int) {
		for i := range p.inv.Slots {
			p.inv.Slots[i] = Slot{ID: "safir_kilic", Count: 1}
		}
		p.inv.Slots[0] = Slot{ID: "altin_kutu", Count: kutu}
	}
	// Hiç eşya çıkmayacak kutu bile dolu çantayla açılmaz: ret, içinden ne çıkacağını ele vermez.
	for _, icerik := range [][]gamedata.BoxRoll{nil, {{Sans: 100, Items: esya("safir_kilic")}}} {
		b := box
		b.Icerik = icerik
		w.data.Boxes["altin_kutu"] = &b
		kur(2)
		gold := p.gold
		w.openBox(p, 0, w.data.Items["altin_kutu"])
		if p.gold != gold || p.inv.Slots[0].Count != 2 {
			t.Fatalf("dolu çantayla kutu açıldı: %d eşyalı kutu", len(icerik))
		}
	}
	// Son kutu kendi yuvasını açar: ilk eşya oraya girer, ikincisi kaybolmaz.
	b := box
	b.Icerik = []gamedata.BoxRoll{{Sans: 100, Items: esya("zumrut_dis_hancer")}, {Sans: 100, Items: esya("gul_kristali_asasi")}}
	w.data.Boxes["altin_kutu"] = &b
	kur(1)
	w.openBox(p, 0, w.data.Items["altin_kutu"])
	if p.inv.Count("altin_kutu") != 0 || p.inv.Slots[0].ID != "zumrut_dis_hancer" {
		t.Fatalf("son kutu açılmalı: %+v", p.inv.Slots[0])
	}
	var op *store.MarketOp
	for _, e := range w.saver.order {
		if e.op != nil {
			op = e.op
		}
	}
	if op == nil || len(op.Deliveries) != 1 || op.Deliveries[0].ItemID != "gul_kristali_asasi" || op.Deliveries[0].CharacterID != p.char.ID {
		t.Fatalf("sığmayan eşya teslimata yazılmalı: %+v", op)
	}
}
