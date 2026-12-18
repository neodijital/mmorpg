package gamedata

import "testing"

// Scroll adları (Yavuz isteği 18.12.2026): yalnız görünen ad değişti, kodlar ve tür aynı.
func TestScrollNames(t *testing.T) {
	d, err := Load("../../data")
	if err != nil {
		t.Fatal(err)
	}
	want := map[string]string{
		"hafif_parsomen":       "Low Class Upgrade Scroll",
		"orta_parsomen":        "Middle Class Upgrade Scroll",
		"yuksek_parsomen":      "High Class Upgrade Scroll",
		"yuce_parsomen":        "Superior Class Upgrade Scroll",
		"birlestirme_parsomen": "Accessory Scroll",
	}
	for kod, ad := range want {
		it := d.Items[kod]
		if it == nil || it.Ad != ad || it.Tur != "parsomen" {
			t.Errorf("%s: %+v, beklenen ad %q, tur parsomen", kod, it, ad)
		}
	}
	acc := d.Items["birlestirme_parsomen"]
	if acc.Fiyat != 500_000 || !acc.Dukkanda || acc.Yigin <= 1 || d.Merge.Parsomen != acc.Kod {
		t.Errorf("Accessory Scroll: fiyat 500.000, Tüccar'da, yığılır olmalı: %+v", acc)
	}
	// SC adları değişmez.
	for kod, ad := range map[string]string{"atak_sc": "Atak SC", "defans_sc": "Defans SC", "can_sc": "Can SC",
		"duello_can_sc": "Düello Can SC", "duello_defans_sc": "Düello Defans SC"} {
		if d.Items[kod] == nil || d.Items[kod].Ad != ad {
			t.Errorf("%s adı %q kalmalı", kod, ad)
		}
	}
}

// Birleşebilen takılar: yalnız nadir ve unique; dükkân takıları birleşmez, silah ve zırh hiç birleşmez.
func TestMergeableItems(t *testing.T) {
	d, err := Load("../../data")
	if err != nil {
		t.Fatal(err)
	}
	for kod, want := range map[string]int{"bakir_yuzuk": 0, "gumus_kupe": 0, "deri_kemer": 0, "bakir_kolye": 0,
		"kor_kalbi_kolye": 2, "volkan_kemeri": 2, "alp_yuzugu": 3, "efsane_kam_kupesi": 3, "alp_kilici": 0, "alp_zirhi": 0} {
		if got := d.MergeMax(d.Items[kod]); got != want {
			t.Errorf("%s en fazla +%d olmalı, %d", kod, want, got)
		}
	}
	if len(d.Sets) != 12 {
		t.Errorf("4 sınıf × 3 set = 12 set olmalı: %d", len(d.Sets))
	}
}
