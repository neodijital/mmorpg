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

// 13.7: bekçi kesin 1 nadir + 1 seviyesine uygun parşömen, %25 sonraki kademe, %2 Yüce Parşömen;
// elit %3 nadir, %10 kademe, %5 parşömen, %30 iksir.
func TestKarar_ElitVeBekci(t *testing.T) {
	d := loadRepo(t)
	scroll := func(l int32) string {
		switch {
		case l < 15:
			return "hafif_parsomen"
		case l < 45:
			return "orta_parsomen"
		}
		return "yuksek_parsomen"
	}
	rates := func(m *Monster) map[string]float64 {
		r := map[string]float64{}
		for _, dr := range m.Dusenler {
			key := dr.Esya
			switch {
			case len(dr.Havuz) > 5 && dr.Havuz[:5] == "ozel_":
				key = "nadir"
			case len(dr.Havuz) > 7 && dr.Havuz[:7] == "kademe_":
				key = "kademe"
			case len(dr.Havuz) > 6 && dr.Havuz[:6] == "iksir_":
				key = "iksir"
			case dr.Esya == scroll(m.Seviye.Min):
				key = "parsomen"
			}
			r[key] = dr.Sans
		}
		return r
	}
	bekci, elit := 0, 0
	for _, m := range d.MonsterOrder {
		r := rates(m)
		switch {
		case m.Bekci:
			bekci++
			if len(m.Kesin) != 1 || m.Kesin[0].Esya != scroll(m.Seviye.Min) || m.Kesin[0].Adet != 1 {
				t.Errorf("%s: kesin 1 seviyesine uygun parşömen olmalı: %+v", m.Kod, m.Kesin)
			}
			if lb := m.ListedenBir; lb == nil || len(lb.Secenekler) != 1 || lb.Secenekler[0].Havuz != "ozel_"+m.Kod || lb.BonusSans != 0 {
				t.Errorf("%s: kesin 1 bölgeye özel nadir olmalı", m.Kod)
			}
			if r["yuce_parsomen"] != 2 || (r["kademe"] != 25 && m.Seviye.Max < 58) {
				t.Errorf("%s: drop oranları %v", m.Kod, r)
			}
		case r["nadir"] > 0:
			elit++
			if r["nadir"] != 3 || r["parsomen"] != 5 || r["iksir"] != 30 || (r["kademe"] != 10 && m.Seviye.Max > 12) {
				t.Errorf("%s (elit): drop oranları %v", m.Kod, r)
			}
		}
	}
	if bekci != 8 || elit != 8 {
		t.Errorf("8 bekçi ve 8 elit olmalı: %d, %d", bekci, elit)
	}
	if d.Genel.Bekci.DilimSaat != 8 {
		t.Errorf("bekçi dilimi %d saat, belge 8", d.Genel.Bekci.DilimSaat)
	}
}
