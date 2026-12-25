package gamedata

import (
	"fmt"
	"reflect"
	"strconv"
	"strings"
)

// OzelBonus: süreli zindanın silah ve takılarındaki özel bonuslar (esyalar.yaml → ozel), hepsi yüzde.
// Oyuncuya karşı dövüşte (PvP, düello) hiçbiri sayılmaz: PvP dengesi bunlarsız ölçüldü.
// Giyili eşyalarınkiler toplanır; şartı tutmayan ya da kırık eşyanınki sayılmaz.
type OzelBonus struct {
	CanCal       float64 `yaml:"can_cal"`       // yaratığa verilen hasarın bu kadarı can olarak döner
	ZayifVurus   float64 `yaml:"zayif_vurus"`   // canı ZayifEsik'in altındaki yaratığa ek hasar
	IlkVurus     float64 `yaml:"ilk_vurus"`     // canı SaglamEsik'in üstündeki yaratığa ek hasar
	OlumMana     float64 `yaml:"olum_mana"`     // yaratığı öldüren vuruşta en fazla mananın bu kadarı dolar
	OlumCan      float64 `yaml:"olum_can"`      // yaratığı öldüren vuruşta en fazla canın bu kadarı dolar
	Sifa         float64 `yaml:"sifa"`          // verilen iyileştirme artar
	MahzenHasar  float64 `yaml:"mahzen_hasar"`  // zindan yaratıklarına ek hasar
	MahzenKoruma float64 `yaml:"mahzen_koruma"` // zindan yaratıklarından gelen hasar azalır
}

// Yaratığın kalan can payı: altında ZayifVurus, üstünde IlkVurus işler.
const (
	ZayifEsik  = 0.35
	SaglamEsik = 0.65
	ozelEnCok  = 50 // tek eşyada bir bonusun üst sınırı (yazım hatası denetimi)
)

func (o OzelBonus) Add(b OzelBonus) OzelBonus {
	return OzelBonus{
		CanCal: o.CanCal + b.CanCal, ZayifVurus: o.ZayifVurus + b.ZayifVurus, IlkVurus: o.IlkVurus + b.IlkVurus,
		OlumMana: o.OlumMana + b.OlumMana, OlumCan: o.OlumCan + b.OlumCan, Sifa: o.Sifa + b.Sifa,
		MahzenHasar: o.MahzenHasar + b.MahzenHasar, MahzenKoruma: o.MahzenKoruma + b.MahzenKoruma,
	}
}

func (o OzelBonus) gecerli() string {
	v := reflect.ValueOf(o)
	for i := range v.NumField() {
		if x := v.Field(i).Float(); x < 0 || x > ozelEnCok {
			return fmt.Sprintf("%s 0 ile %d arasında olmalı", v.Type().Field(i).Tag.Get("yaml"), ozelEnCok)
		}
	}
	return ""
}

// Yazilar: eşya kartındaki satırlar.
func (o OzelBonus) Yazilar(zindan string) []string {
	var out []string
	add := func(v float64, format string, args ...any) {
		if v > 0 {
			n := strings.Replace(strconv.FormatFloat(v, 'f', -1, 64), ".", ",", 1)
			out = append(out, fmt.Sprintf(format, append([]any{n}, args...)...))
		}
	}
	add(o.CanCal, "Can Çalma +%%%s: yaratığa verdiğin hasarın bu kadarı can olarak döner")
	add(o.ZayifVurus, "Son Darbe +%%%[1]s: canı %%%[2]d altına inen yaratığa daha çok vurursun", int(ZayifEsik*100))
	add(o.IlkVurus, "İlk Ok +%%%[1]s: canı %%%[2]d üstünde olan yaratığa daha çok vurursun", int(SaglamEsik*100))
	add(o.OlumMana, "Ruh Emme +%%%s: öldürdüğün her yaratık mananın bu kadarını doldurur")
	add(o.OlumCan, "Can Emme +%%%s: öldürdüğün her yaratık canının bu kadarını doldurur")
	add(o.Sifa, "Şifa Bereketi +%%%s: verdiğin iyileştirme artar (PvP'de işlemez)")
	add(o.MahzenHasar, "Mezar Avcısı +%%%[1]s: %[2]s yaratıklarına daha çok vurursun", zindan)
	add(o.MahzenKoruma, "Mezar Koruması %%%[1]s: %[2]s yaratıklarından daha az hasar alırsın", zindan)
	return out
}
