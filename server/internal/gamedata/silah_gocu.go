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

// MigrateItemID: kayıtlı bir eşya kodunu güncel koduna çevirir (kalkan silah → yerine geçen silah; diğerleri aynı).
func MigrateItemID(id string) string {
	if to, ok := WeaponMigration[id]; ok {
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
}
