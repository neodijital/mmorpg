package gamedata

import (
	"strings"
	"testing"
)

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

// Nadir zırh sadeleştirmesi (Yavuz kararı 23.12.2026): her yuvada beş set dışı nadir kalır, kalkan 31 parça göç eder.
func TestNadirZirhSadelesti(t *testing.T) {
	d, err := Load("../../data")
	if err != nil {
		t.Fatal(err)
	}
	if n := len(RareArmorMigration); n != 31 {
		t.Errorf("göç tablosu %d girdi, beklenen 31", n)
	}
	say := map[string]int{}
	for _, it := range d.Items {
		if (it.Nadir || it.Unique) && it.Derece == "" && setParcasi["savasci"][it.Tur] != "" && !strings.HasPrefix(it.Model, it.Tur+"_valor") &&
			!strings.HasPrefix(it.Model, it.Tur+"_titan") && !strings.HasPrefix(it.Model, it.Tur+"_dragonlord") {
			say[it.Tur]++
		}
	}
	for _, tur := range []string{"zirh", "kask", "eldiven", "cizme"} {
		if say[tur] != 5 {
			t.Errorf("%s: set dışı nadir %d, beklenen 5", tur, say[tur])
		}
	}
	for _, c := range []struct{ id, sinif, want string }{
		{"deri_kask", "buyucu", "gumus_sapka"}, {"deri_kask", "", "gumus_migfer"},
		{"yilan_derisi_yelek", "savasci", "gumus_deri_yelek"}, {"general_yelegi", "cevik", "mithril_deri_yelek"},
		{"saman_basligi", "saglikci", "gumus_pullu_kask"}, {"kurt_postu_zirh", "cevik", "gumus_deri_yelek"},
	} {
		if got := MigrateItemIDFor(c.id, c.sinif); got != c.want {
			t.Errorf("%s (%s) → %s, beklenen %s", c.id, c.sinif, got, c.want)
		}
	}
}
