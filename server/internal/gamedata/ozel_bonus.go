package gamedata

import (
	"fmt"
	"reflect"
	"strconv"
	"strings"
)

// OzelBonus: süreli zindanın silah ve takılarındaki özel bonuslar (esyalar.yaml → ozel), hepsi yüzde.
// MahzenHasar dışında hepsi yaratığa da oyuncuya da karşı aynı değerle işler (Yavuz, 26.12.2026).
// Düello Sezonu maçında herkesin değeri eşittir (duelDerived), hiçbir eşyanın bonusu sayılmaz.
// Giyili eşyalarınkiler toplanır; şartı tutmayan ya da kırık eşyanınki sayılmaz.
type OzelBonus struct {
	CanCal      float64 `yaml:"can_cal"`      // verilen hasarın bu kadarı can olarak döner
	ZayifVurus  float64 `yaml:"zayif_vurus"`  // canı ZayifEsik'in altındaki hedefe ek hasar
	IlkVurus    float64 `yaml:"ilk_vurus"`    // canı SaglamEsik'in üstündeki hedefe ek hasar
	OlumMana    float64 `yaml:"olum_mana"`    // öldüren vuruşta en fazla mananın bu kadarı dolar
	OlumCan     float64 `yaml:"olum_can"`     // öldüren vuruşta en fazla canın bu kadarı dolar
	Sifa        float64 `yaml:"sifa"`         // verilen iyileştirme artar
	MahzenHasar float64 `yaml:"mahzen_hasar"` // zindan yaratıklarına ek hasar
	Koruma      float64 `yaml:"koruma"`       // yaratıktan da oyuncudan da gelen her hasar azalır
}

// Hedefin kalan can payı: altında ZayifVurus, üstünde IlkVurus işler.
const (
	ZayifEsik  = 0.35
	SaglamEsik = 0.65
	ozelEnCok  = 50 // tek eşyada bir bonusun üst sınırı (yazım hatası denetimi)
)

func (o OzelBonus) Add(b OzelBonus) OzelBonus {
	return OzelBonus{
		CanCal: o.CanCal + b.CanCal, ZayifVurus: o.ZayifVurus + b.ZayifVurus, IlkVurus: o.IlkVurus + b.IlkVurus,
		OlumMana: o.OlumMana + b.OlumMana, OlumCan: o.OlumCan + b.OlumCan, Sifa: o.Sifa + b.Sifa,
		MahzenHasar: o.MahzenHasar + b.MahzenHasar, Koruma: o.Koruma + b.Koruma,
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
	add(o.CanCal, "Can Çalma +%%%s: verdiğin hasarın bu kadarı can olarak döner")
	add(o.ZayifVurus, "Son Darbe +%%%[1]s: canı %%%[2]d altına inen hedefe daha çok vurursun", int(ZayifEsik*100))
	add(o.IlkVurus, "İlk Ok +%%%[1]s: canı %%%[2]d üstünde olan hedefe daha çok vurursun", int(SaglamEsik*100))
	add(o.OlumMana, "Ruh Emme +%%%s: öldürdüğün her yaratık ya da oyuncu mananın bu kadarını doldurur")
	add(o.OlumCan, "Can Emme +%%%s: öldürdüğün her yaratık ya da oyuncu canının bu kadarını doldurur")
	add(o.Sifa, "Şifa Bereketi +%%%s: verdiğin iyileştirme artar")
	add(o.MahzenHasar, "Mezar Avcısı +%%%[1]s: %[2]s yaratıklarına daha çok vurursun", zindan)
	add(o.Koruma, "Kral Koruması %%%s: yaratıktan da oyuncudan da gelen her hasar bu kadar azalır")
	return out
}
