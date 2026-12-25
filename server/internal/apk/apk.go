// Package apk, telefonlara sunulan en yeni oyun sürümünü bulur ve eski uygulamayı ayırt eder. Login ve oyun sunucusu
// aynı klasöre (config login.update_dir, varsayılan server\guncelleme) bakar.
package apk

import (
	"os"
	"path/filepath"
	"regexp"
	"strconv"
)

// IlkBildiren: kodunu (app_code) sunucuya bildiren ilk uygulama. Daha eskileri 0 gönderir; klasördeki en yeni sürüm
// bundan eskiyse onlara karışılmaz, yoksa indirecek yeni sürüm yokken oyundan atılırlardı.
const IlkBildiren = 272

// Oyunun eski adı Diyarlar'dı (0.259.0'a kadar); o adla inmiş dosya da geçerlidir.
var ad = regexp.MustCompile(`^(?:elvoras|diyarlar)-(\d+\.\d+\.\d+)-(\d+)\.apk$`)

type Info struct {
	Code int32  `json:"kod"`
	Name string `json:"ad"`
	Size int64  `json:"boyut"`
	Path string `json:"dosya"`
	File string `json:"-"`
}

// AdGecerli: dosya adı "elvoras-<sürüm>-<kod>.apk" biçiminde mi.
func AdGecerli(name string) bool { return ad.MatchString(name) }

// Latest, klasördeki en büyük kodlu APK'yı bulur (yoksa ok=false).
func Latest(dir string) (Info, bool) {
	entries, err := os.ReadDir(dir)
	if err != nil {
		return Info{}, false
	}
	var best Info
	for _, e := range entries {
		m := ad.FindStringSubmatch(e.Name())
		if m == nil || e.IsDir() {
			continue
		}
		code, err := strconv.ParseInt(m[2], 10, 32)
		if err != nil || int32(code) <= best.Code {
			continue
		}
		fi, err := e.Info()
		if err != nil {
			continue
		}
		best = Info{Code: int32(code), Name: m[1], Size: fi.Size(), Path: "/indir/" + e.Name(), File: filepath.Join(dir, e.Name())}
	}
	return best, best.Code > 0
}

// Eski: uygulamanın kodu (app_code; bildirmeyen eski uygulamada 0) en yeni sürümün gerisinde mi. son 0 ise klasörde
// APK yoktur, kimse eski sayılmaz.
func Eski(app, son int32) bool {
	if app <= 0 {
		return son >= IlkBildiren
	}
	return app < son
}
