package gamedata

import (
	"math"
	"time"
)

// KaleKurali: haftalık Klan Kale Savaşı'nın kuralları (Yavuz onayı 23.12.2026; etkinlikler.yaml → tur: kale).
// Yerleşim, haritadaki modelle (tools/meshy/kale_savas.py) aynı olmalı.
type KaleKurali struct {
	// Yerleşim: kalenin ortası haritanın kendi koordinatında, uzaklıklar metre, açılar x'ten z'ye derece.
	Merkez      [2]float32 `yaml:"merkez"`
	KapiUzaklik float32    `yaml:"kapi_uzaklik"` // ortadan kapıların ortasına
	KapiYari    float32    `yaml:"kapi_yari"`    // kapı geçişinin yarı genişliği
	KapiAcilari []float32  `yaml:"kapi_acilari"` // her kapının karşısında bir kamp var
	KuleAcilari []float32  `yaml:"kule_acilari"`
	Uzaklik     float32    `yaml:"uzaklik"` // kampların ve kulelerin ortaya uzaklığı
	KampYaricap float32    `yaml:"kamp_yaricap"`
	IcAvlu      [4]float32 `yaml:"ic_avlu"` // en küçük x, z, en büyük x, z (ortaya göre)
	TahtYaricap float32    `yaml:"taht_yaricap"`
	KuleYaricap float32    `yaml:"kule_yaricap"`
	KapiMenzili float32    `yaml:"kapi_menzili"`  // bu kadar yakından kapıya vurulur (her sınıf aynı)
	KapiCani    int32      `yaml:"kapi_cani"`     // her vuruş 1 can götürür
	KapiVurusSn float64    `yaml:"kapi_vurus_sn"` // bir oyuncu kapıya bu aralıkla vurur
	// Kadro ve kayıt
	EnFazlaRakip   int     `yaml:"en_fazla_rakip"`
	Asil           int     `yaml:"asil"`
	Yedek          int     `yaml:"yedek"`
	KlanSeviye     int32   `yaml:"klan_seviye"`
	EnAzUye        int     `yaml:"en_az_uye"`        // şartları tutan en az bu kadar üye
	UyelikSaat     float64 `yaml:"uyelik_saat"`      // savaşacak üye en az bu kadar saattir klanda olmalı
	KayitUcreti    int64   `yaml:"kayit_ucreti"`     // Gold; savaşa giren klanınki oyundan silinir, giremeyeninki iade edilir
	SiralamaUye    int     `yaml:"siralama_uye"`     // başvuru çoksa en iyi bu kadar üyenin haftalık PvP puanı toplanır
	KayitKapanisDk int     `yaml:"kayit_kapanis_dk"` // savaştan bu kadar dakika önce kayıt kapanır
	GirisDk        int     `yaml:"giris_dk"`         // savaştan bu kadar dakika önce giriş açılır
	YedekGecSn     int     `yaml:"yedek_gec_sn"`     // gelmeyen ya da kopan asilin yerine bu süreden sonra yedek girer
	// Puan
	TahtSn       int   `yaml:"taht_sn"`
	KuleSn       int   `yaml:"kule_sn"`
	PuanAralikSn int   `yaml:"puan_aralik_sn"`
	TahtPuani    int64 `yaml:"taht_puani"` // her puan aralığında
	KulePuani    int64 `yaml:"kule_puani"`
	IkiKatDk     int   `yaml:"iki_kat_dk"` // son bu kadar dakika puanlar iki kat
	DirilmeSn    int   `yaml:"dirilme_sn"`
	DirilmeIcSn  int   `yaml:"dirilme_ic_sn"` // tahtı tutan klan
	SeriSinir    int   `yaml:"seri_sinir"`    // bu kadar hafta üst üste kazanan, sonraki savaşa kampta ve boş tahtla başlar
	// Ödül ve kasa
	KazananPara  int64   `yaml:"kazanan_para"` // klan parası, kişi başı
	KatilanPara  int64   `yaml:"katilan_para"`
	KazananXP    int64   `yaml:"kazanan_xp"` // klan XP'si
	KatilanXP    int64   `yaml:"katilan_xp"`
	KatilimOrani float64 `yaml:"katilim_orani"` // ödül için savaşın en az bu kadarı kamp dışında geçmeli
	KasaPayi     float64 `yaml:"kasa_payi"`     // pazar vergisinin bu kadarı kalenin kasasına
	KasaSiniri   int64   `yaml:"kasa_siniri"`   // haftalık

	Kapilar, Kuleler, Kamplar [][2]float32 `yaml:"-"` // dünya koordinatı
	Orta                      [2]float32   `yaml:"-"`
}

func (k *KaleKurali) Sn(n int) time.Duration { return time.Duration(n) * time.Second }
func (k *KaleKurali) Dk(n int) time.Duration { return time.Duration(n) * time.Minute }

// Aci: merkezden derece yönünde uzak metre ötedeki nokta (dünya koordinatı).
func (k *KaleKurali) Aci(derece, uzak float32) [2]float32 {
	a := float64(derece) * math.Pi / 180
	return [2]float32{k.Orta[0] + uzak*float32(math.Cos(a)), k.Orta[1] + uzak*float32(math.Sin(a))}
}

// checkKale: kuralları denetler, yerleri hesaplar.
func (d *Data) checkKale(e *Event, bad func(string, ...any)) {
	k := &e.Kale
	if len(k.KapiAcilari) == 0 || len(k.KuleAcilari) == 0 || k.KapiUzaklik <= 0 || k.KapiYari <= 0 || k.Uzaklik <= k.KapiUzaklik ||
		k.KampYaricap <= 0 || k.TahtYaricap <= 0 || k.KuleYaricap <= 0 || k.KapiMenzili <= 0 || k.KapiCani < 1 || k.KapiVurusSn <= 0 {
		bad("etkinlikler.yaml: %s: kale yerleşim değerleri eksik ya da geçersiz", e.Kod)
	}
	if k.EnFazlaRakip < 1 || k.EnFazlaRakip > 3 || k.EnFazlaRakip > len(k.KapiAcilari) || k.Asil < 1 || k.Asil > 25 || k.Yedek < 0 ||
		k.EnAzUye < 1 || k.EnAzUye > k.Asil+k.Yedek || k.KayitUcreti < 0 || k.SiralamaUye < 1 || k.UyelikSaat < 0 {
		bad("etkinlikler.yaml: %s: kale kadro değerleri geçersiz (en_fazla_rakip 1-3)", e.Kod)
	}
	if k.GirisDk < 1 || k.KayitKapanisDk < k.GirisDk || k.YedekGecSn < 0 {
		bad("etkinlikler.yaml: %s: kayit_kapanis_dk en az giris_dk kadar olmalı", e.Kod)
	}
	if k.TahtSn < 1 || k.KuleSn < 1 || k.PuanAralikSn < 1 || k.TahtPuani < 0 || k.KulePuani < 0 || k.IkiKatDk < 0 || k.IkiKatDk > e.SureDk ||
		k.DirilmeSn < 0 || k.DirilmeIcSn < 0 || k.SeriSinir < 1 {
		bad("etkinlikler.yaml: %s: kale puan değerleri geçersiz", e.Kod)
	}
	if k.KasaPayi < 0 || k.KasaPayi > 1 || k.KasaSiniri < 0 || k.KatilimOrani < 0 || k.KatilimOrani > 1 {
		bad("etkinlikler.yaml: %s: kasa_payi ve katilim_orani 0-1 arasında olmalı", e.Kod)
	}
	if len(e.Odul.Kazanan) == 0 || e.Odul.Herkes == "" {
		bad("etkinlikler.yaml: %s: odul.herkes (katılan) ve odul.kazanan yazılmalı", e.Kod)
	}
	if e.Map == nil {
		return
	}
	k.Orta = [2]float32{e.Map.OffX + k.Merkez[0], k.Merkez[1]}
	for _, a := range k.KapiAcilari {
		k.Kapilar = append(k.Kapilar, k.Aci(a, k.KapiUzaklik))
		k.Kamplar = append(k.Kamplar, k.Aci(a, k.Uzaklik))
	}
	for _, a := range k.KuleAcilari {
		k.Kuleler = append(k.Kuleler, k.Aci(a, k.Uzaklik))
	}
}
