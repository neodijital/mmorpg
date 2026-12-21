package gamedata

import "testing"

// Zırh setleri sade kademeler (Yavuz kararı 21.12.2026): kalkan zırhlar göçle kalan setlere döner,
// kalan setlerin giyme seviyeleri Gümüş 1, Altın Kakmalı 25, Mithril 40.
func TestZirhSetleriSade(t *testing.T) {
	d, err := Load("../../data")
	if err != nil {
		t.Fatal(err)
	}
	for from, to := range map[string]string{
		"sert_plaka_zirh": "gumus_plaka_zirh", "obsidyen_sapka": "altin_sapka",
		"goksel_pullu_cizme": "mithril_pullu_cizme", "runlu_deri_yelek": "mithril_deri_yelek",
	} {
		if got := MigrateItemID(from); got != to {
			t.Errorf("%s → %s, beklenen %s", from, got, to)
		}
	}
	for kod, sv := range map[string]int32{"gumus_plaka_zirh": 1, "altin_cubbe": 25, "mithril_pullu_kask": 40} {
		it := d.Items[kod]
		if it == nil || it.Seviye != sv {
			t.Errorf("%s seviyesi %v, beklenen %d", kod, it, sv)
		}
	}
}
