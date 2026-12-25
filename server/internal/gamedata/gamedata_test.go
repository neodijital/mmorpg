package gamedata

import (
	"os"
	"path/filepath"
	"strings"
	"testing"
)

// Depodaki gerçek veri dosyaları her zaman hatasız okunmalı.
func TestRepoDataLoads(t *testing.T) {
	d, err := Load("../../data")
	if err != nil {
		t.Fatalf("veri okunamadı:\n%v", err)
	}
	if d.MaxLevel != 60 {
		t.Errorf("en yüksek seviye %d", d.MaxLevel)
	}
	if len(d.Classes) != 4 || len(d.Areas) == 0 || len(d.Items) == 0 {
		t.Errorf("eksik veri")
	}
}

func TestTypoReported(t *testing.T) {
	dir := t.TempDir()
	src := "../../data"
	ents, _ := os.ReadDir(src)
	for _, e := range ents {
		b, _ := os.ReadFile(filepath.Join(src, e.Name()))
		if e.Name() == "genel.yaml" {
			b = []byte(strings.Replace(string(b), "zirh_etkisi:", "zirh_etksi:", 1))
		}
		os.WriteFile(filepath.Join(dir, e.Name()), b, 0o644)
	}
	_, err := Load(dir)
	if err == nil || !strings.Contains(err.Error(), "zirh_etksi") {
		t.Fatalf("yanlış yazılmış anahtar yakalanmadı: %v", err)
	}
}

// Özel silahlar: kaynak: boss olan sadece bosstan, kaynak: kutu olan sadece kutudan çıkabilir.
func TestSpecialWeaponSources(t *testing.T) {
	d, err := Load("../../data")
	if err != nil {
		t.Fatal(err)
	}
	boss, kutu := 0, 0
	for _, it := range d.ItemOrder {
		if it.Tur == "silah" && it.Kaynak == "boss" {
			boss++
		}
		if it.Tur == "silah" && it.Kaynak == "kutu" {
			kutu++
		}
	}
	if boss != 8 || kutu != 8 {
		t.Fatalf("özel silah sayısı: boss %d, kutu %d (her sınıfa 2+2 olmalı)", boss, kutu)
	}
	try := func(file, old, new, want string) {
		t.Helper()
		dir := t.TempDir()
		ents, _ := os.ReadDir("../../data")
		for _, e := range ents {
			src := filepath.Join("../../data", e.Name())
			if e.IsDir() {
				os.Symlink(mustAbs(t, src), filepath.Join(dir, e.Name()))
				continue
			}
			b, _ := os.ReadFile(src)
			if e.Name() == file {
				if !strings.Contains(string(b), old) {
					t.Fatalf("%s içinde %q yok", file, old)
				}
				b = []byte(strings.Replace(string(b), old, new, 1))
			}
			os.WriteFile(filepath.Join(dir, e.Name()), b, 0o644)
		}
		if _, err := Load(dir); err == nil || !strings.Contains(err.Error(), want) {
			t.Fatalf("%s: hata yakalanmadı: %v", want, err)
		}
	}
	// Boss silahı normal canavardan düşemez.
	try("canavarlar.yaml", "      - { esya: gece_hancerleri, sans: 0.125 }",
		"      - { esya: gece_hancerleri, sans: 0.125 }\n      - { esya: yakut_ejder_kilici, sans: 1 }", "sadece bosslardan")
	// Kutu silahı bosstan da düşemez.
	try("havuzlar.yaml", "      - { esya: bordo_kutsal_topuz,   agirlik: 10 }",
		"      - { esya: bordo_kutsal_topuz,   agirlik: 10 }\n      - { esya: safir_kilic, agirlik: 10 }", "sadece kutulardan")
	// Boss silahı kutudan çıkamaz.
	try("kutular.yaml", "[safir_kilic, zumrut_dis_hancer, gul_kristali_asasi, yaprak_topuzu], sans: 0.4", "[safir_kilic, buzul_asasi], sans: 0.4", "sadece bosslardan")
}

func mustAbs(t *testing.T, p string) string {
	a, err := filepath.Abs(p)
	if err != nil {
		t.Fatal(err)
	}
	return a
}
