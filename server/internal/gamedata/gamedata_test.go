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
