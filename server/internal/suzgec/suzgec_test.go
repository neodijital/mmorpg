package suzgec

import "testing"

func TestYildizla(t *testing.T) {
	for in, want := range map[string]string{
		"lan amk ya":              "lan *** ya",
		"SİKTİR git":              "****** git",
		"orospuçocuğu":            "************",
		"amına koyayım gel":       "***** ******* gel",
		"ananı sikeyim":           "***** *******",
		"FUCK you BITCH":          "**** you *****",
		"piç, gel buraya!":        "***, gel buraya!",
		"sık sık geliyorum":       "sık sık geliyorum",
		"sıkıldım, sıktır git":    "sıkıldım, sıktır git",
		"klasik müzik, pic atar":  "klasik müzik, pic atar",
		"ama amacım aynı":         "ama amacım aynı",
		"yaralı askere götür":     "yaralı askere götür",
		"götürüyorum, götürdüm":   "götürüyorum, götürdüm",
		"koyun amca koydu":        "koyun amca koydu",
		"+7 kılıç SAT 5.000.000 ": "+7 kılıç SAT 5.000.000 ",
		"parti kuralım mı 8/8 ?":  "parti kuralım mı 8/8 ?",
	} {
		if got := Yildizla(in); got != want {
			t.Errorf("%q → %q, beklenen %q", in, got, want)
		}
	}
}

func TestReklam(t *testing.T) {
	for in, want := range map[string]bool{
		"ucuz gold www.goldcu.net":     true,
		"goldpazari . com gel":         true,
		"https://x.y/z":                true,
		"discord.gg/abc":               true,
		"ara 0532 123 45 67":           true,
		"wp +90 5321234567":            true,
		"SAT +7 kılıç 5.000.000":       false,
		"5000000 gold 10 adet":         false,
		"geldim.nerdesin":              false,
		"boss 05:30 da, 0532 değil mi": false,
		"bekle...com mu dedin":         false,
	} {
		if got := Reklam(in); got != want {
			t.Errorf("%q: %v, beklenen %v", in, got, want)
		}
	}
}

func TestAdUygun(t *testing.T) {
	for in, want := range map[string]bool{
		"Yavuz": true, "Gmail": true, "Gümüş": true, "Destekçi": true, "Sistematik": true, "Kasık": true, "Klasik": true,
		"GMAhmet": false, "GM": false, "gm": false, "Admin1": false, "Yönetici": false, "Moderatör": false, "Destek": false,
		"xOrospux": false, "Siktirgit": false, "Elvoras": false, "Diyarlar": false,
	} {
		if got := AdUygun(in); got != want {
			t.Errorf("%s: %v, beklenen %v", in, got, want)
		}
	}
}
