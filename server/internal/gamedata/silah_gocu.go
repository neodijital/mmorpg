package gamedata

// WeaponMigration: oyundan kalkan silahların kodu → kayıtlı olanın dönüştüğü silah (Yavuz kararı 18.12.2026,
// "Silah isimleri ve stat şartı" belgesi). Normal silah kademeleri her 10 seviyeye çıkınca 5, 15, 25, 35, 45 ve 55.
// seviyedeki 24 silah kalktı; elde, çantada, bankada, pazar ilanında ya da teslimat bekleyen silah artısı korunarak
// bir alt kademedeki aynı sınıf silahına döner (alt kademe: o silahı tutan herkes onu takabilir).
// Eski kodların depoda geçtiği tek yer burasıdır; esyalar.yaml'da bu kodlar artık yok (yüklemede denetlenir).
var WeaponMigration = map[string]string{
	"mese_asa": "egitim_asasi", "celik_hancer": "egitim_hanceri", "demir_topuz": "egitim_topuzu", "celik_kilic": "egitim_kilici",
	"sert_asa": "kristal_asa", "sert_hancer": "keskin_hancer", "sert_topuz": "kutsal_topuz", "sert_kilic": "suvari_kilici",
	"altin_asa": "gumus_asa", "altin_hancer": "gumus_hancer", "altin_topuz": "gumus_topuz", "altin_kilic": "gumus_kilic",
	"obsidyen_asa": "mithril_asa", "obsidyen_hancer": "mithril_hancer", "obsidyen_topuz": "mithril_topuz", "obsidyen_kilic": "mithril_kilic",
	"ejderkemigi_asa": "runlu_asa", "ejderkemigi_hancer": "runlu_hancer", "ejderkemigi_topuz": "runlu_topuz", "ejderkemigi_kilic": "runlu_kilic",
	"kadim_asa": "yildiz_asa", "kadim_hancer": "yildiz_hancer", "kadim_topuz": "yildiz_topuz", "kadim_kilic": "yildiz_kilic",
}

// ArmorMigration: zırh setleri sade kademelere indi (Yavuz kararı 21.12.2026: her seviyede yeni zırh aranmasın).
// Kalan setler Gümüş (Sv1+), Altın Kakmalı (Sv25+), Mithril (Sv40+) ve unique Valor, Titan, Dragonlord. Kalkan
// kademelerin parçası artısı korunarak aynı sınıf ve yuvadaki parçaya döner: Sertleştirilmiş → Gümüş, Obsidyen →
// Altın Kakmalı, Rünlü, Ejderkemiği, Yıldız Çeliği, Kadim, Göksel → Mithril.
var ArmorMigration = map[string]string{
	"ejderkemigi_baslik": "mithril_baslik", "ejderkemigi_cubbe": "mithril_cubbe", "ejderkemigi_deri_cizme": "mithril_deri_cizme", "ejderkemigi_deri_eldiven": "mithril_deri_eldiven",
	"ejderkemigi_deri_yelek": "mithril_deri_yelek", "ejderkemigi_kumas_eldiven": "mithril_kumas_eldiven", "ejderkemigi_migfer": "mithril_migfer", "ejderkemigi_plaka_cizme": "mithril_plaka_cizme",
	"ejderkemigi_plaka_eldiven": "mithril_plaka_eldiven", "ejderkemigi_plaka_zirh": "mithril_plaka_zirh", "ejderkemigi_pullu_cizme": "mithril_pullu_cizme", "ejderkemigi_pullu_eldiven": "mithril_pullu_eldiven",
	"ejderkemigi_pullu_kask": "mithril_pullu_kask", "ejderkemigi_pullu_zirh": "mithril_pullu_zirh", "ejderkemigi_sandalet": "mithril_sandalet", "ejderkemigi_sapka": "mithril_sapka",
	"goksel_baslik": "mithril_baslik", "goksel_cubbe": "mithril_cubbe", "goksel_deri_cizme": "mithril_deri_cizme", "goksel_deri_eldiven": "mithril_deri_eldiven",
	"goksel_deri_yelek": "mithril_deri_yelek", "goksel_kumas_eldiven": "mithril_kumas_eldiven", "goksel_migfer": "mithril_migfer", "goksel_plaka_cizme": "mithril_plaka_cizme",
	"goksel_plaka_eldiven": "mithril_plaka_eldiven", "goksel_plaka_zirh": "mithril_plaka_zirh", "goksel_pullu_cizme": "mithril_pullu_cizme", "goksel_pullu_eldiven": "mithril_pullu_eldiven",
	"goksel_pullu_kask": "mithril_pullu_kask", "goksel_pullu_zirh": "mithril_pullu_zirh", "goksel_sandalet": "mithril_sandalet", "goksel_sapka": "mithril_sapka",
	"kadim_baslik": "mithril_baslik", "kadim_cubbe": "mithril_cubbe", "kadim_deri_cizme": "mithril_deri_cizme", "kadim_deri_eldiven": "mithril_deri_eldiven",
	"kadim_deri_yelek": "mithril_deri_yelek", "kadim_kumas_eldiven": "mithril_kumas_eldiven", "kadim_migfer": "mithril_migfer", "kadim_plaka_cizme": "mithril_plaka_cizme",
	"kadim_plaka_eldiven": "mithril_plaka_eldiven", "kadim_plaka_zirh": "mithril_plaka_zirh", "kadim_pullu_cizme": "mithril_pullu_cizme", "kadim_pullu_eldiven": "mithril_pullu_eldiven",
	"kadim_pullu_kask": "mithril_pullu_kask", "kadim_pullu_zirh": "mithril_pullu_zirh", "kadim_sandalet": "mithril_sandalet", "kadim_sapka": "mithril_sapka",
	"obsidyen_baslik": "altin_baslik", "obsidyen_cubbe": "altin_cubbe", "obsidyen_deri_cizme": "altin_deri_cizme", "obsidyen_deri_eldiven": "altin_deri_eldiven",
	"obsidyen_deri_yelek": "altin_deri_yelek", "obsidyen_kumas_eldiven": "altin_kumas_eldiven", "obsidyen_migfer": "altin_migfer", "obsidyen_plaka_cizme": "altin_plaka_cizme",
	"obsidyen_plaka_eldiven": "altin_plaka_eldiven", "obsidyen_plaka_zirh": "altin_plaka_zirh", "obsidyen_pullu_cizme": "altin_pullu_cizme", "obsidyen_pullu_eldiven": "altin_pullu_eldiven",
	"obsidyen_pullu_kask": "altin_pullu_kask", "obsidyen_pullu_zirh": "altin_pullu_zirh", "obsidyen_sandalet": "altin_sandalet", "obsidyen_sapka": "altin_sapka",
	"runlu_baslik": "mithril_baslik", "runlu_cubbe": "mithril_cubbe", "runlu_deri_cizme": "mithril_deri_cizme", "runlu_deri_eldiven": "mithril_deri_eldiven",
	"runlu_deri_yelek": "mithril_deri_yelek", "runlu_kumas_eldiven": "mithril_kumas_eldiven", "runlu_migfer": "mithril_migfer", "runlu_plaka_cizme": "mithril_plaka_cizme",
	"runlu_plaka_eldiven": "mithril_plaka_eldiven", "runlu_plaka_zirh": "mithril_plaka_zirh", "runlu_pullu_cizme": "mithril_pullu_cizme", "runlu_pullu_eldiven": "mithril_pullu_eldiven",
	"runlu_pullu_kask": "mithril_pullu_kask", "runlu_pullu_zirh": "mithril_pullu_zirh", "runlu_sandalet": "mithril_sandalet", "runlu_sapka": "mithril_sapka",
	"sert_baslik": "gumus_baslik", "sert_cubbe": "gumus_cubbe", "sert_deri_cizme": "gumus_deri_cizme", "sert_deri_eldiven": "gumus_deri_eldiven",
	"sert_deri_yelek": "gumus_deri_yelek", "sert_kumas_eldiven": "gumus_kumas_eldiven", "sert_migfer": "gumus_migfer", "sert_plaka_cizme": "gumus_plaka_cizme",
	"sert_plaka_eldiven": "gumus_plaka_eldiven", "sert_plaka_zirh": "gumus_plaka_zirh", "sert_pullu_cizme": "gumus_pullu_cizme", "sert_pullu_eldiven": "gumus_pullu_eldiven",
	"sert_pullu_kask": "gumus_pullu_kask", "sert_pullu_zirh": "gumus_pullu_zirh", "sert_sandalet": "gumus_sandalet", "sert_sapka": "gumus_sapka",
	"yildiz_baslik": "mithril_baslik", "yildiz_cubbe": "mithril_cubbe", "yildiz_deri_cizme": "mithril_deri_cizme", "yildiz_deri_eldiven": "mithril_deri_eldiven",
	"yildiz_deri_yelek": "mithril_deri_yelek", "yildiz_kumas_eldiven": "mithril_kumas_eldiven", "yildiz_migfer": "mithril_migfer", "yildiz_plaka_cizme": "mithril_plaka_cizme",
	"yildiz_plaka_eldiven": "mithril_plaka_eldiven", "yildiz_plaka_zirh": "mithril_plaka_zirh", "yildiz_pullu_cizme": "mithril_pullu_cizme", "yildiz_pullu_eldiven": "mithril_pullu_eldiven",
	"yildiz_pullu_kask": "mithril_pullu_kask", "yildiz_pullu_zirh": "mithril_pullu_zirh", "yildiz_sandalet": "mithril_sandalet", "yildiz_sapka": "mithril_sapka",
}

// MigrateItemID: kayıtlı bir eşya kodunu güncel koduna çevirir (kalkan silah ya da zırh → yerine geçen; diğerleri aynı).
func MigrateItemID(id string) string {
	if to, ok := WeaponMigration[id]; ok {
		return to
	}
	if to, ok := ArmorMigration[id]; ok {
		return to
	}
	return id
}

// validateWeaponMigration: göç tablosundaki eski kodlar veride olmamalı, yenileri silah olmalı.
func (d *Data) validateWeaponMigration(bad func(string, ...any)) {
	for from, to := range WeaponMigration {
		if d.Items[from] != nil {
			bad("silah göçü: %s esyalar.yaml'da hâlâ var (kalkan silahlar silinmeli)", from)
		}
		if it := d.Items[to]; it == nil || !it.IsWeapon() {
			bad("silah göçü: %s → %s: hedef silah esyalar.yaml'da yok", from, to)
		}
	}
	for from, to := range ArmorMigration {
		if d.Items[from] != nil {
			bad("zırh göçü: %s esyalar.yaml'da hâlâ var (kalkan zırhlar silinmeli)", from)
		}
		if it := d.Items[to]; it == nil || (it.Tur != "zirh" && it.Tur != "kask" && it.Tur != "eldiven" && it.Tur != "cizme") {
			bad("zırh göçü: %s → %s: hedef zırh parçası esyalar.yaml'da yok", from, to)
		}
	}
}
