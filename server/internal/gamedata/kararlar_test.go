package gamedata

import (
	"slices"
	"testing"

	"mmo/internal/pb"
)

// Yavuz'un 16.12.2026 kararları ("Elvoras Online – Oyun Kurgusu" belgesi). Bu testler veri dosyalarındaki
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
// Yüksek parşömen belgede 1.500.000 idi; gece denge denetimi (25.12.2026) 750.000 yaptı.
func TestKarar_Yukseltme(t *testing.T) {
	d := loadRepo(t)
	want := []int32{100, 100, 100, 80, 65, 50, 35, 10, 5, 2}
	if !slices.Equal(d.Upgrade.Basari, want) {
		t.Errorf("başarı şansları %v, belge %v", d.Upgrade.Basari, want)
	}
	for kod, fiyat := range map[string]int64{"hafif_parsomen": 6000, "orta_parsomen": 200000, "yuksek_parsomen": 750000} {
		if it := d.Items[kod]; it == nil || int64(it.Fiyat) != fiyat || !it.Dukkanda {
			t.Errorf("%s: fiyat %v, belge %d (dükkânda satılmalı)", kod, it.Fiyat, fiyat)
		}
	}
	if it := d.Items["yuce_parsomen"]; it.Fiyat != 0 || it.Dukkanda {
		t.Error("Yüce parşömen NPC'de satılmaz")
	}
}

// Normal vuruş (R) bütün sınıflarda ve yayda 2 sn'de bir (Yavuz 25.12.2026; Çevik önce 1,3 sn); Hızlı Bıçak 1,35×, Zehirli Hançer 2,0×, Gölge Vuruşu 2,5×.
func TestKarar_CevikDengesi(t *testing.T) {
	d := loadRepo(t)
	for _, c := range d.Classes {
		if c.SaldiriAraligi != 2 {
			t.Errorf("%s normal vuruş aralığı %v, belge 2", c.Ad, c.SaldiriAraligi)
		}
	}
	if got := d.Genel.Yay.SaldiriAraligi; got != 2 {
		t.Errorf("yay normal vuruş aralığı %v, belge 2", got)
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

// 10.1, 10.2, 10.5: kesin iksir ve parşömen; ortak kademe havuzundan 1 eşya (kendi kademe 60, bir alt 30,
// bir üst 10); bonus Demir Aygır %5, Yılan Kraliçesi %8, Kiklop %10; bossa özel liste yok.
func TestKarar_BossDrop(t *testing.T) {
	d := loadRepo(t)
	type want struct {
		kesin   map[string]int
		weights map[string]float64
		bonus   float64
	}
	cases := map[string]want{
		"demir_tulpar": {map[string]int{"orta_can_iksiri": 2, "hafif_parsomen": 1},
			map[string]float64{"unique_k1": 60, "unique_k2": 10}, 5},
		"sahmeran": {map[string]int{"buyuk_can_iksiri": 3, "orta_parsomen": 1},
			map[string]float64{"unique_k2": 60, "unique_k1": 30, "unique_k3": 10}, 8},
		"tepegoz": {map[string]int{"buyuk_can_iksiri": 3, "yuksek_parsomen": 1},
			map[string]float64{"unique_k3": 60, "unique_k2": 30}, 10},
	}
	for kod, w := range cases {
		m := d.Monsters[kod]
		got := map[string]int{}
		for _, k := range m.Kesin {
			got[k.Esya] += k.Adet
		}
		if len(got) != len(w.kesin) {
			t.Errorf("%s: kesin %v, belge %v", kod, got, w.kesin)
		}
		for e, n := range w.kesin {
			if got[e] != n {
				t.Errorf("%s: kesin %v, belge %v", kod, got, w.kesin)
			}
		}
		weights := map[string]float64{}
		for _, sc := range m.ListedenBir.Secenekler {
			if sc.Havuz == "" {
				t.Errorf("%s: listeden_bir'de bossa özel eşya (%s) olmamalı", kod, sc.Esya)
			}
			weights[sc.Havuz] = sc.Agirlik
		}
		if len(weights) != len(w.weights) {
			t.Errorf("%s: ağırlıklar %v, belge %v", kod, weights, w.weights)
		}
		for p, a := range w.weights {
			if weights[p] != a {
				t.Errorf("%s: ağırlıklar %v, belge %v", kod, weights, w.weights)
			}
		}
		if m.ListedenBir.BonusSans != w.bonus {
			t.Errorf("%s: bonus %v, belge %v", kod, m.ListedenBir.BonusSans, w.bonus)
		}
	}
	// Kiklop %20 şansla Yüce Parşömen.
	if dr := d.Monsters["tepegoz"].Dusenler; len(dr) == 0 || dr[0].Esya != "yuce_parsomen" || dr[0].Sans != 20 {
		t.Errorf("Kiklop %%20 Yüce Parşömen düşürmeli: %+v", dr)
	}
	// Özel boss silahları kademe havuzunda: seviye 20'ler 2., seviye 30'lar 3. kademede.
	inPool := func(pool, item string) bool {
		for _, he := range d.Pools[pool].Esyalar {
			if he.Esya == item {
				return true
			}
		}
		return false
	}
	for _, it := range d.ItemOrder {
		if it.Tur == "silah" && it.Kaynak == "boss" {
			pool := map[int32]string{20: "unique_k2", 30: "unique_k3"}[it.Seviye]
			if pool == "" || !inPool(pool, it.Kod) {
				t.Errorf("%s (seviye %d) kademe havuzunda olmalı", it.Kod, it.Seviye)
			}
		}
	}
	if d.Pools["boss_silah_20"] != nil || d.Pools["boss_silah_30"] != nil {
		t.Error("bossa özel silah havuzları kaldırılmalı")
	}
}

// 10.7: Koruma Tılsımı NPC'de satılmaz, yığılır; bekçi %5, dünya bossu %15 düşürür.
func TestKarar_KorumaTilsimi(t *testing.T) {
	d := loadRepo(t)
	it := d.Items[d.Upgrade.KorumaTilsimi]
	if it == nil || it.Fiyat != 0 || it.Dukkanda || it.Yigin < 2 {
		t.Fatalf("Koruma Tılsımı: %+v", it)
	}
	chance := func(m *Monster) float64 {
		for _, dr := range m.Dusenler {
			if dr.Esya == it.Kod {
				return dr.Sans
			}
		}
		return 0
	}
	for _, b := range d.Bosses {
		if c := chance(d.Monsters[b.Canavar]); c != 15 {
			t.Errorf("dünya bossu %s: tılsım şansı %v, belge 15", b.Canavar, c)
		}
	}
	for _, m := range d.MonsterOrder {
		if m.Bekci && chance(m) != 5 {
			t.Errorf("bekçi %s: tılsım şansı %v, belge 5", m.Kod, chance(m))
		}
	}
}

// 3.4 ve 13.3: büyüler %20 fazla, alev/buz/yıldırım; dirençler yalnız takılardan, kademe değerleri belgede.
func TestKarar_BuyuVeDirenc(t *testing.T) {
	d := loadRepo(t)
	if d.Genel.Dovus.BuyuCarpani != 1.2 || d.Genel.Dovus.DirencOlcegi != 100 {
		t.Errorf("büyü çarpanı %v, direnç ölçeği %v; belge 1.2 / 100", d.Genel.Dovus.BuyuCarpani, d.Genel.Dovus.DirencOlcegi)
	}
	for kod, el := range map[string]string{"ates_topu": "alev", "alev_yagmuru": "alev", "buz_mizragi": "buz", "kutsal_isik": "yildirim"} {
		if got := d.Skills[kod].Element; got != el {
			t.Errorf("%s elementi %q, belge %q", kod, got, el)
		}
	}
	for _, s := range d.SkillOrder {
		if s.Duel {
			continue // Düello Sezonu'nun sınıfsız ortak skill'leri (fiziksel)
		}
		// Güç topuzu skill'leri (Atak Sağlıkçısı, Yavuz 18.12.2026) de fiziksel.
		phys := s.Class == pb.CharacterClass_CLASS_WARRIOR || s.Class == pb.CharacterClass_CLASS_ROGUE || s.SilahStat == "guc"
		if phys && s.Element != "" {
			t.Errorf("%s: Savaşçı ve Çevik vuruşları fiziksel kalır", s.Kod)
		}
		if !phys && s.Tur == SkillDamage && s.Element == "" {
			t.Errorf("%s: Büyücü ve Sağlıkçı hasar skill'i büyü olmalı", s.Kod)
		}
	}
	metal := map[int32]int{5: 0, 10: 1, 20: 2, 30: 3, 40: 4, 50: 5, 60: 6}
	// Yüzük, küpe ve kolye dirençleri PvP dengesi için belgedekinin 0,55 katı, yuvarlanmış (Claude önerisi 17.12.2026,
	// iç testte ayarlanacak). Belgedeki değerler: yüzük/küpe 4, 8, 15, 22, 30, 38, 45; kolye 8, 16, 30, 44, 60, 76, 90.
	ring := []int32{2, 4, 8, 12, 17, 21, 25}
	neck := []int32{4, 9, 17, 24, 33, 42, 50}
	belt := []int32{2, 3, 5, 7, 9, 11, 13}
	checked := 0
	for _, it := range d.ItemOrder {
		i, ok := metal[it.Seviye]
		if it.Kod == "bakir_kolye" { // seviye 8, Bakır kademesi
			i, ok = 0, true
		}
		if !ok || it.Nadir || it.Unique || !it.IsAccessory() || it.Kod == "deri_kemer" {
			continue
		}
		var want [5]int32
		switch it.Tur {
		case "yuzuk":
			want[0] = ring[i]
		case "kupe":
			want[1] = ring[i]
		case "kolye":
			want[2] = neck[i]
		case "kemer":
			want[3], want[4] = belt[i], belt[i]
		}
		got := [5]int32{it.AlevDirenci, it.BuzDirenci, it.YildirimDirenci, it.KilicSavunmasi, it.HancerSavunmasi}
		if got != want {
			t.Errorf("%s: dirençler %v, belge %v", it.Kod, got, want)
		}
		checked++
	}
	if checked != 85 { // Bakır 3 + Gümüş 2 + 5 metal × 16
		t.Errorf("%d takı denetlendi, 85 olmalı", checked)
	}
}

// 4.1: yeni skill'lerin seviyeleri ve belgedeki çarpanları.
func TestKarar_YeniSkiller(t *testing.T) {
	d := loadRepo(t)
	want := map[string]struct {
		lvl  int32
		mult float64
	}{
		"kalkan_durusu": {15, 0}, "sersemletme_darbesi": {20, 1.4}, "savas_narasi": {25, 0}, "atilim": {30, 1.6},
		"demir_irade": {35, 0}, "yer_sarsintisi": {45, 1.8},
		"golgeye_karis": {15, 0}, "arkadan_vurus": {20, 1.2}, "zayiflatan_kesik": {25, 1.3}, "geri_sicrama": {30, 0},
		"buyu_kesen_vurus": {35, 1.2}, "kor_eden_toz": {45, 0}, "olum_darbesi": {55, 1.5},
		"donduran_dokunus": {15, 1.2}, "mana_kalkani": {20, 0}, "yildirim_carpmasi": {25, 1.6}, "isinlanma": {30, 0},
		"zirh_eritme": {35, 0}, "buz_kafesi": {45, 0}, "meteor": {55, 2.0},
		"kutsama": {15, 0}, "koruma_duasi": {20, 0}, "isik_kalkani": {20, 0}, "lanet": {25, 0}, "arindirma": {30, 0}, "halsizlik": {35, 0},
		"diriltme": {45, 0}, "kutsal_alan": {55, 0.5},
	}
	for kod, w := range want {
		s := d.Skills[kod]
		if s == nil {
			t.Errorf("%s yok", kod)
			continue
		}
		if s.Seviye != w.lvl || s.Carpan != w.mult {
			t.Errorf("%s: seviye %d çarpan %v, belge %d / %v", kod, s.Seviye, s.Carpan, w.lvl, w.mult)
		}
	}
	if s := d.Skills["olum_darbesi"]; s.DusukCanEsik != 0.3 || s.DusukCanCarpan != 2.0 {
		t.Error("Ölüm Darbesi: canı %30'un altındaysa × 2,0")
	}
	if s := d.Skills["diriltme"]; s.DiriltmeSuresi != 60 || s.DiriltmeCan != 0.3 {
		t.Error("Diriltme: son 60 sn, %30 can")
	}
	if d.Genel.Dovus.KontrolAzalmaPenceresi != 15 {
		t.Error("PvP kontrol azalması penceresi 15 sn")
	}
}

// 10.2: Kül Dağları bossları da kendi kademesine 60, bir alt/üst kademeye 30 ve 10 verir (Lav Titanı 40 → 30).
func TestKarar_KulBosslariAgirlik(t *testing.T) {
	d := loadRepo(t)
	for _, kod := range []string{"kara_cam_kolosu", "lav_titani", "kul_ejderi"} {
		var ws []float64
		for _, sc := range d.Monsters[kod].ListedenBir.Secenekler {
			ws = append(ws, sc.Agirlik)
		}
		if !slices.Equal(ws, []float64{60, 30, 10}) {
			t.Errorf("%s ağırlıkları %v, belge 60/30/10", kod, ws)
		}
	}
}

// Boss ve nadir takıların da direnci var (Yavuz kararı 16.12.2026): aynı seviyedeki kademe takısının biraz üstü,
// nadirde bossunkinden de biraz üstü.
func TestKarar_BossNadirTakiDirenci(t *testing.T) {
	d := loadRepo(t)
	res := func(it *Item) int32 {
		return it.AlevDirenci + it.BuzDirenci + it.YildirimDirenci + it.KilicSavunmasi + it.HancerSavunmasi
	}
	// Kademe takısı: aynı türde, seviyesi en yakın (altında ya da eşit) olan normal takı.
	tier := func(tur string, L int32) int32 {
		var best *Item
		for _, it := range d.ItemOrder {
			if it.Tur == tur && !it.Nadir && !it.Unique && it.Seviye <= L && res(it) > 0 && (best == nil || it.Seviye > best.Seviye) {
				best = it
			}
		}
		if best == nil {
			return 0
		}
		return res(best)
	}
	for _, it := range d.ItemOrder {
		if !it.IsAccessory() || !(it.Nadir || it.Unique) {
			continue
		}
		if res(it) <= 0 {
			t.Errorf("%s (%s) direnç yok", it.Kod, it.Ad)
			continue
		}
		if b := tier(it.Tur, it.Seviye); res(it) <= b {
			t.Errorf("%s: direnç %d, kademe takısı %d; biraz üstünde olmalı", it.Kod, res(it), b)
		}
	}
	// Aynı seviyede nadir, boss takısından biraz yüksek: Kül Dağları'nda 50. seviye kemer (nadir) ve Efsane kemer (boss).
	if n, b := d.Items["kor_kemeri"], d.Items["efsane_alp_kemeri"]; n == nil || b == nil || res(n) <= res(b) {
		t.Errorf("nadir takı bossunkinden biraz üstte olmalı")
	}
}

// PvP dengesi (17.12.2026 rakip ve denge raporu; Claude önerisi, iç testte ayarlanacak).
func TestKarar_PvPDengesi(t *testing.T) {
	d := loadRepo(t)
	pv := d.Genel.PvP
	if pv.HasarCarpani != 0.35 || pv.IyilestirmeCarpani != 0.45 ||
		pv.IyilestirmeAzalmasi != (IyilestirmeAzalmasi{BaslangicDk: 2, DakikaBasina: 0.06}) {
		t.Errorf("pvp: hasar 0.35, iyileştirme 0.45, azalma 2 dk / 0.06 olmalı: %+v", pv)
	}
	if d.Genel.Dovus.KontrolAzalmaPenceresi != 15 || len(d.Genel.Dovus.KontrolAzalmaKategorileri) != 3 {
		t.Error("kontrol azalması: 15 sn, 3 kategori")
	}
	// Yavuz ilkesi 19.12.2026: en yüksek can ve savunma Savaşçı'da (zirh_carpani 1.15).
	// Yavuz kararı 23.12.2026: canı Büyücü'nün ~%150'si, Knight Online'daki gibi (hp_seviye_basi 24 → 42).
	if c := d.Classes[pb.CharacterClass_CLASS_WARRIOR]; c.HPSeviyeBasi != 42 || c.ZirhCarpani != 1.15 {
		t.Errorf("Savaşçı hp_seviye_basi 42, zirh_carpani 1.15 olmalı: %d / %v", c.HPSeviyeBasi, c.ZirhCarpani)
	}
	if s := d.Skills["sersemletme_darbesi"]; s.Bekleme != 12 {
		t.Errorf("Sersemletme Darbesi bekleme 12 olmalı: %v", s.Bekleme)
	}
	sk := d.Skills
	// 19.12.2026 denge ölçümü (Yavuz onayı: dene): Savaşçı'nın iki ana vuruşu oyunculara daha sert, zırhının %10'u
	// büyü direnci; PvP'de can iksiri × 0.45, kendine iyileştirme × 0.6.
	if s := sk["kahraman_vurusu"]; s.Carpan != 3.0 || s.PvpCarpan != 2.7 { // 25.12.2026 ölçümü (önce 3.3)
		t.Errorf("Kahraman Vuruşu: canavara 3.0, PvP 2.7: %v / %v", s.Carpan, s.PvpCarpan)
	}
	// 19.12.2026 (Yavuz: devam): Güçlü Darbe hedefin aldığı iyileştirmeyi 6 sn %30 azaltır.
	if e := sk["guclu_darbe"].Etkiler; len(e) != 1 || e[0].Tur != FxHealTaken || e[0].Oran != -0.3 || e[0].Sure != 6 {
		t.Errorf("Güçlü Darbe: iyilestirme_azaltma -0.3, 6 sn olmalı: %+v", e)
	}
	// Yavuz isteği 24.12.2026: Güçlü Darbe ana skill, kendi beklemesi 0,1 sn (animasyon kilidi 1 sn); 4 sn'deki 1,8 / 2,5 değerlerinin 4'te biri.
	if s := sk["guclu_darbe"]; !s.Ana || s.Bekleme != 0.1 || s.Carpan != 0.45 || s.PvpCarpan != 0.58 || s.MPYuzde != 12.5 || s.ZirhPayi != 0.25 {
		t.Errorf("Güçlü Darbe: ana, 0.1 sn, canavara 0.45, PvP 0.58, azami MP'nin %%12,5'i, zırh payı 0.25: %+v", s)
	}
	// 24.12.2026: animasyon kilidi 1 sn; bütün ana skill'lerin kendi beklemesi 0,1 sn (düğmede süre saymaz); combo değerleri.
	if dv := d.Genel.Dovus; dv.OrtakBekleme != 1 || dv.Combo != (Combo{Acik: true, EnErken: 0.1, Adim: 0.3, Sure: 0.3, Mana: 0.5, Kisalma: 0.5}) {
		t.Errorf("animasyon kilidi 1 sn, combo 0.1 sn / 0.3 m / 0.3 sn / mana 0.5 olmalı: %v %+v", dv.OrtakBekleme, dv.Combo)
	}
	for _, s := range sk {
		if s.Ana && s.Bekleme != 0.1 {
			t.Errorf("%s: ana skill beklemesi 0,1 sn olmalı: %v", s.Kod, s.Bekleme)
		}
	}
	if c := d.Classes[pb.CharacterClass_CLASS_WARRIOR]; c.ZirhBuyuDirenci != 0.10 {
		t.Errorf("Savaşçı zirh_buyu_direnci 0.10 olmalı: %v", c.ZirhBuyuDirenci)
	}
	// 25.12.2026 ölçümü: Atak Sağlıkçısı'nda (Güç silahı) kendine iyileştirme 1.0 (19.12.2026'da 0.8 idi). Yavuz kararı 19.12.2026: Atılım beklemesi 15 sn.
	if pv.KendineIyilestirmeGucSilahi != 1.0 || sk["atilim"].Bekleme != 15 {
		t.Errorf("pvp.kendine_iyilestirme_guc_silahi 1.0, Atılım bekleme 15 olmalı: %v / %v", pv.KendineIyilestirmeGucSilahi, sk["atilim"].Bekleme)
	}
	if pv.IksirCarpani != 0.45 || pv.KendineIyilestirmeCarpani != 0.55 {
		t.Errorf("pvp: iksir_carpani 0.45, kendine_iyilestirme_carpani 0.55 olmalı: %v / %v", pv.IksirCarpani, pv.KendineIyilestirmeCarpani)
	}
	// Yavuz isteği 24.12.2026: Kutsal Işık ana skill, kendi beklemesi 0,1 sn; 3 sn'deki 1,6 / 2,0'ın üçte biri.
	if s := sk["kutsal_isik"]; !s.Ana || s.Bekleme != 0.1 || s.Carpan != 0.85 || s.PvpCarpan != 0.66667 {
		t.Errorf("Kutsal Işık: ana, 0.1 sn, canavara 0.85 (25.12.2026; önce 0.53333), PvP 0.66667: %v / %v", s.Carpan, s.PvpCarpan)
	}
	for kod, cd := range map[string]float64{"atilim": 15, "demir_irade": 45, "isinlanma": 15, "buz_kafesi": 30} {
		if sk[kod].Bekleme != cd {
			t.Errorf("%s bekleme %v olmalı: %v", kod, cd, sk[kod].Bekleme)
		}
	}
	if s := sk["buz_kafesi"]; s.Menzil != 25 || s.Yaricap != 6 || s.Alan != AreaGround {
		t.Errorf("Buz Kafesi: yer hedefli, 25 m menzil, 6 m yarıçap: %+v", s)
	}
	effect := func(kod, tur string) *SkillEffect {
		for i, e := range sk[kod].Etkiler {
			if e.Tur == tur {
				return &sk[kod].Etkiler[i]
			}
		}
		t.Errorf("%s: %s etkisi yok", kod, tur)
		return &SkillEffect{}
	}
	if e := effect("zehirli_hancer", FxHealTaken); e.Oran != -0.3 || e.Sure != 8 {
		t.Errorf("Zehirli Hançer: iyileştirme 8 sn %%30 azalır: %+v", e)
	}
	if e := effect("zayiflatan_kesik", FxArmor); e.Oran != -0.4 || e.PvpOran != -0.25 || e.Sure != 8 {
		t.Errorf("Zayıflatan Kesik: zırh 8 sn, canavara -0.4, oyuncuya -0.25: %+v", e)
	}
	if e := effect("buyu_kesen_vurus", FxSilence); e.Sure != 2 {
		t.Errorf("Büyü Kesen Vuruş: 2 sn susturma: %+v", e)
	}
	if e := effect("buyu_kesen_vurus", FxSpell); e.Oran != -0.1 || e.Sure != 3 {
		t.Errorf("Büyü Kesen Vuruş: önceki etki kalmalı: %+v", e)
	}
	if e := effect("halsizlik", FxSlow); e.Oran != -0.4 || e.Sure != 3.5 {
		t.Errorf("Halsizlik: 3,5 sn -0.4: %+v", e)
	}
	// Takı dirençleri belgedekinin 0,55 katı; Göksel örnekleri.
	for kod, want := range map[string][3]int32{"yakut_goksel_yuzuk": {25, 0, 0}, "safir_goksel_kupe": {0, 25, 0},
		"kehribar_goksel_kolye": {0, 0, 50}} {
		it := d.Items[kod]
		if got := [3]int32{it.AlevDirenci, it.BuzDirenci, it.YildirimDirenci}; got != want {
			t.Errorf("%s dirençleri %v olmalı: %v", kod, want, got)
		}
	}
	if it := d.Items["kehribar_goksel_kemer"]; it != nil && (it.KilicSavunmasi != 13 || it.HancerSavunmasi != 13) {
		t.Errorf("kemerin kılıç/hançer savunması değişmemeli: %+v", it)
	}
}

// Çevik PvP dengesi (Yavuz isteği 17.12.2026): Gölge Vuruşu oyunculara 2,0; Çevik can/sv 19, zırh × 1,10.
func TestKarar_CevikPvPDengesi(t *testing.T) {
	d := loadRepo(t)
	if s := d.Skills["golge_vurusu"]; s.Carpan != 2.5 || s.PvpCarpan != 1.85 {
		t.Errorf("Gölge Vuruşu: canavara 2.5, oyuncuya 1.85 (25.12.2026; önce 1.7): %v / %v", s.Carpan, s.PvpCarpan)
	}
	c := d.Classes[pb.CharacterClass_CLASS_ROGUE]
	if c.HPSeviyeBasi != 19 || c.ZirhCarpani != 1.10 {
		t.Errorf("Çevik: hp_seviye_basi 19, zirh_carpani 1.10: %d / %v", c.HPSeviyeBasi, c.ZirhCarpani)
	}
	if c.HancerHPSeviyeBasi != 25 { // Yavuz kararı 23.12.2026
		t.Errorf("Çevik: hancer_hp_seviye_basi 25 olmalı: %d", c.HancerHPSeviyeBasi)
	}
	for _, k := range []pb.CharacterClass{pb.CharacterClass_CLASS_MAGE, pb.CharacterClass_CLASS_PRIEST} {
		if d.Classes[k].ZirhCarpani != 0 {
			t.Errorf("%s'in zırh çarpanı olmamalı", d.Classes[k].Ad)
		}
	}
}

// İksirler (Yavuz kararı 17.12.2026): can iksirleri 60 / 175 / 450 / 700, bekleme her yerde 3 sn.
func TestKarar_Iksirler(t *testing.T) {
	d := loadRepo(t)
	for kod, hp := range map[string]int32{"kucuk_can_iksiri": 60, "orta_can_iksiri": 175, "buyuk_can_iksiri": 450, "dev_can_iksiri": 700} {
		if it := d.Items[kod]; it == nil || it.HP != hp {
			t.Errorf("%s %d can doldurmalı", kod, hp)
		}
	}
	if b := d.Genel.Envanter.IksirBekleme; b != 3 {
		t.Errorf("iksir_bekleme 3 sn olmalı: %v", b)
	}
}

// 10.7 (Yavuz kararı, 26.12.2026): tılsım +5'e kadar kesin başarı, +6 … +10 için 18, 15, 10, 4, 2 puan ekler.
func TestKarar_KorumaTilsimiSanslari(t *testing.T) {
	d := loadRepo(t)
	for i, want := range []int32{100, 100, 100, 100, 100, 68, 50, 20, 9, 4} {
		if got := d.Upgrade.Chance(i+1, true); got != want {
			t.Errorf("tılsımla +%d: %%%d, belge %%%d", i+1, got, want)
		}
	}
	for i, want := range []int32{100, 100, 100, 80, 65, 50, 35, 10, 5, 2} {
		if got := d.Upgrade.Chance(i+1, false); got != want {
			t.Errorf("tılsımsız +%d: %%%d, belge %%%d", i+1, got, want)
		}
	}
}
