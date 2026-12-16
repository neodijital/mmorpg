package gamedata

import (
	"slices"
	"testing"
)

// Yavuz'un 16.12.2026 kararları ("Diyarlar – Oyun Kurgusu" belgesi). Bu testler veri dosyalarındaki
// kesin değerlerin belgeyle aynı kaldığını denetler; belge değişirse burası da değişmeli.

func loadRepo(t *testing.T) *Data {
	t.Helper()
	d, err := Load("../../data")
	if err != nil {
		t.Fatalf("veri okunamadı:\n%v", err)
	}
	return d
}

// 10.4 ve 10.6: +8 %10, +9 %5, +10 %2; Hafif Yükseltme Parşömeni 6.000 Gold.
func TestKarar_Yukseltme(t *testing.T) {
	d := loadRepo(t)
	want := []int32{100, 100, 100, 80, 65, 50, 35, 10, 5, 2}
	if !slices.Equal(d.Upgrade.Basari, want) {
		t.Errorf("başarı şansları %v, belge %v", d.Upgrade.Basari, want)
	}
	for kod, fiyat := range map[string]int64{"hafif_parsomen": 6000, "orta_parsomen": 200000, "yuksek_parsomen": 1500000} {
		if it := d.Items[kod]; it == nil || int64(it.Fiyat) != fiyat || !it.Dukkanda {
			t.Errorf("%s: fiyat %v, belge %d (dükkânda satılmalı)", kod, it.Fiyat, fiyat)
		}
	}
	if it := d.Items["yuce_parsomen"]; it.Fiyat != 0 || it.Dukkanda {
		t.Error("Yüce parşömen NPC'de satılmaz")
	}
}
