package apk

import (
	"os"
	"path/filepath"
	"testing"
)

func TestLatest(t *testing.T) {
	dir := t.TempDir()
	if _, ok := Latest(dir); ok {
		t.Fatal("boş klasörde sürüm olmamalı")
	}
	// .hazir: auto-update.ps1'in indirip henüz yayımlamadığı dosya; sunulmaz.
	for _, n := range []string{"diyarlar-0.9.0-9.apk", "diyarlar-0.10.0-10.apk", "diyarlar-0.11.0-11.apk.hazir", "diyarlar-0.12.0-12.apk.part"} {
		if err := os.WriteFile(filepath.Join(dir, n), []byte("x"), 0o644); err != nil {
			t.Fatal(err)
		}
	}
	if i, ok := Latest(dir); !ok || i.Code != 10 || i.Name != "0.10.0" {
		t.Fatalf("en yeni 10 olmalı: %+v", i)
	}
}

func TestEski(t *testing.T) {
	for _, c := range []struct {
		app, son int32
		eski     bool
	}{
		{0, 0, false}, {300, 0, false}, // klasörde APK yok
		{300, 301, true}, {301, 301, false}, {302, 301, false},
		{0, IlkBildiren - 1, false}, // indirecek yeni sürüm yok
		{0, IlkBildiren, true},
	} {
		if Eski(c.app, c.son) != c.eski {
			t.Errorf("Eski(%d, %d) %v olmalı", c.app, c.son, c.eski)
		}
	}
}
