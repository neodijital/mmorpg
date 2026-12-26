package gamedata

import "math"

// saldirilar.yaml: boss ve bekçilerin önceden görünen büyük saldırıları. Açıklamalar dosyanın kendisinde.

// Saldırı alanının şekli; sayılar GroundWarning.shape ile istemciye gider.
const (
	SekilDaire int32 = iota
	SekilKoni
	SekilCizgi
	SekilHalka
)

var sekiller = map[string]int32{"daire": SekilDaire, "koni": SekilKoni, "cizgi": SekilCizgi, "halka": SekilHalka}

var saldiriRenkleri = map[string]bool{"kor": true, "buz": true, "zehir": true, "golge": true, "gunes": true}

// BuyukSaldiri: yerde önceden beliren bir saldırı.
type BuyukSaldiri struct {
	Ad       string  `yaml:"ad"`
	Sekil    string  `yaml:"sekil"`
	Yer      string  `yaml:"yer"` // hedef | kendi
	Yaricap  float32 `yaml:"yaricap"`
	Ic       float32 `yaml:"ic"`  // halkada güvenli orta
	Aci      float32 `yaml:"aci"` // konide derece
	En       float32 `yaml:"en"`  // çizgide genişlik
	Hazirlik float64 `yaml:"hazirlik"`
	Hasar    float64 `yaml:"hasar"` // normal vuruşun katı
	Adet     int     `yaml:"adet"`
	Arayla   float64 `yaml:"arayla"`
	Renk     string  `yaml:"renk"`
	Etki     string  `yaml:"etki"`
	EtkiSn   float64 `yaml:"etki_sn"`
	EtkiOran float64 `yaml:"etki_oran"`

	SekilNo int32 `yaml:"-"`
}

// Sure: ilk alanın belirmesinden sonuncunun patlamasına kadar geçen saniye.
func (s *BuyukSaldiri) Sure() float64 { return s.Hazirlik + float64(s.Adet-1)*s.Arayla }

// SaldiriKitabi: bir canavarın büyük saldırıları; sırayla döner.
type SaldiriKitabi struct {
	Ara   float64        `yaml:"ara"`
	Ilk   float64        `yaml:"ilk"`
	Liste []BuyukSaldiri `yaml:"liste"`
}

func (d *Data) loadSaldirilar(bad func(string, ...any)) {
	var f struct {
		Saldirilar map[string]*SaldiriKitabi `yaml:"saldirilar"`
	}
	if err := readYAML(d.dir, "saldirilar.yaml", &f); err != nil {
		bad("%v", err)
		return
	}
	for kod, k := range f.Saldirilar {
		m := d.Monsters[kod]
		if m == nil || k == nil || len(k.Liste) == 0 || k.Ara <= 0 || k.Ilk < 0 {
			bad("saldirilar.yaml: %s: canavarlar.yaml'da olmalı; ara 0'dan büyük, liste dolu olmalı", kod)
			continue
		}
		for i := range k.Liste {
			s := &k.Liste[i]
			no, ok := sekiller[s.Sekil]
			s.SekilNo = no
			s.Adet = max(1, s.Adet)
			if !ok || s.Ad == "" || (s.Yer != "hedef" && s.Yer != "kendi") || !saldiriRenkleri[s.Renk] {
				bad("saldirilar.yaml: %s: %q: ad, sekil (daire, koni, cizgi, halka), yer (hedef, kendi) ve renk tanınmalı", kod, s.Ad)
			}
			if s.Hazirlik < 0.8 || s.Hasar <= 0 || s.Yaricap <= 0 || s.Yaricap > 30 || (s.Adet > 1 && s.Arayla <= 0) || s.Sure() >= k.Ara ||
				(no == SekilKoni && (s.Aci <= 0 || s.Aci > 360)) || (no == SekilCizgi && s.En <= 0) || (no == SekilHalka && (s.Ic <= 0 || s.Ic >= s.Yaricap)) {
				bad("saldirilar.yaml: %s: %q: hazirlik en az 0.8 sn, ölçüler 0'dan büyük olmalı ve saldırı ara süresinden kısa sürmeli", kod, s.Ad)
			}
			if (no == SekilKoni || no == SekilCizgi || no == SekilHalka) && s.Yer != "kendi" {
				bad("saldirilar.yaml: %s: %q: koni, cizgi ve halka canavarın kendisinden çıkar (yer: kendi)", kod, s.Ad)
			}
			if s.Etki != "" && (s.Etki != FxSlow && s.Etki != FxRoot || s.EtkiSn <= 0) {
				bad("saldirilar.yaml: %s: %q: etki yavas ya da kok olmalı, etki_sn 0'dan büyük", kod, s.Ad)
			}
		}
		m.Saldirilar = k
	}
}

// AlandaMi: (x, z) noktası, merkezi (cx, cz) ve yönü yaw (derece, 0 = +Z) olan alanın içinde mi. pay: sınırdan bu kadar
// içeride olan sayılır (oyuncu lehine; telefonun gördüğü yer sunucudakinin biraz gerisindedir).
func AlandaMi(sekil int32, cx, cz, yaw, r, ic, aci, en, x, z, pay float32) bool {
	dx, dz := float64(x-cx), float64(z-cz)
	d := float32(math.Hypot(dx, dz))
	switch sekil {
	case SekilDaire:
		return d <= r-pay
	case SekilHalka:
		return d >= ic+pay && d <= r-pay
	}
	a := float64(yaw) * math.Pi / 180
	ileri := float32(dx*math.Sin(a) + dz*math.Cos(a))
	yan := float32(math.Abs(dx*math.Cos(a) - dz*math.Sin(a)))
	if sekil == SekilCizgi {
		return ileri >= -0.5 && ileri <= r-pay && yan <= en/2-pay
	}
	if d > r-pay {
		return false
	}
	if d < 1 {
		return true // canavarın dibinde
	}
	fark := math.Atan2(float64(yan), float64(ileri)) * 180 / math.Pi
	return fark <= float64(aci)/2-math.Asin(min(1, float64(pay/d)))*180/math.Pi
}
