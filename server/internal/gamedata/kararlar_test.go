package gamedata

import (
	"slices"
	"testing"

	"mmo/internal/pb"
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

// 1 ve 4: Çevik saldırı aralığı 1,3 sn; Hızlı Bıçak 1,35×, Zehirli Hançer 2,0×, Gölge Vuruşu 2,5×.
func TestKarar_CevikDengesi(t *testing.T) {
	d := loadRepo(t)
	if got := d.Classes[pb.CharacterClass_CLASS_ROGUE].SaldiriAraligi; got != 1.3 {
		t.Errorf("Çevik saldırı aralığı %v, belge 1.3", got)
	}
	for kod, want := range map[string]float64{"hizli_bicak": 1.35, "zehirli_hancer": 2.0, "golge_vurusu": 2.5} {
		if got := d.Skills[kod].Carpan; got != want {
			t.Errorf("%s çarpanı %v, belge %v", kod, got, want)
		}
	}
}

// 10.3: fark 5'te %80, her ek seviye %20 az (9 ve üstünde hiç); bosslar kurala girmez.
func TestKarar_SeviyeFarkiDrop(t *testing.T) {
	dr := loadRepo(t).Genel.Drop
	if dr.NadirSeviyeFarki != 5 || dr.NadirAzalma != 0.20 || dr.BosslaraUygula {
		t.Errorf("drop ayarı %+v, belge: 5 / 0.20 / bosslara uygulanmaz", dr)
	}
}

// 12: grup en fazla 8 kişi, seviye farkı en fazla 20, her ek üyeye %10 XP bonusu.
func TestKarar_Grup(t *testing.T) {
	pt := loadRepo(t).Genel.Parti
	if pt.EnFazlaUye != 8 || pt.EnFazlaSeviyeFarki != 20 || pt.XPBonusUyeBasina != 0.10 {
		t.Errorf("parti ayarı %+v, belge: 8 kişi / 20 seviye / %%10", pt)
	}
}
