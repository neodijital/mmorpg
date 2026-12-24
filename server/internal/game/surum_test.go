package game

import (
	"context"
	"os"
	"path/filepath"
	"testing"
	"time"

	"mmo/internal/pb"
)

// Yeni sürüm yayımlanınca eski uygulamayla oynayan uyarılır, süre dolunca çıkarılır; güncel olan oynamaya devam eder.
func TestEskiSurumOyundaKalamaz(t *testing.T) {
	w := testWorld()
	eski, c := join(t, w, 1, "Eski", 520, 440)
	yeni, _ := join(t, w, 2, "Yeni", 522, 440)
	eski.appCode, yeni.appCode = 300, 301

	dir := t.TempDir()
	ctx, cancel := context.WithCancel(context.Background())
	defer cancel()
	w.SurumIzle(ctx, dir) // klasörde APK yok: kimse eski değil
	now := time.Now()
	w.updateSurum(now)
	if !eski.guncelleAt.IsZero() {
		t.Fatal("APK yokken kimse eski sayılmamalı")
	}

	if err := os.WriteFile(filepath.Join(dir, "diyarlar-0.301.0-301.apk"), []byte("x"), 0o644); err != nil {
		t.Fatal(err)
	}
	w.SurumIzle(ctx, dir)
	w.updateSurum(now)
	w.updateSurum(now.Add(guncelleSure - time.Second))
	if w.players[eski.ID] == nil || eski.guncelleAt.IsZero() {
		t.Fatal("süre dolmadan yalnız uyarılmalı")
	}
	w.updateSurum(now.Add(guncelleSure))
	if w.players[eski.ID] != nil || w.players[yeni.ID] == nil {
		t.Fatal("eski sürüm çıkarılmalı, güncel olan kalmalı")
	}
	uyari, atildi := 0, 0
	for dur := false; !dur; {
		var e *pb.Envelope
		select {
		case e = <-c.in:
		case <-time.After(100 * time.Millisecond):
			dur = true
		}
		if e.GetError().GetResult() == pb.ResultCode_ERR_VERSION_MISMATCH {
			uyari++
		}
		if e.GetKick().GetReason() == pb.ResultCode_ERR_VERSION_MISMATCH {
			atildi++
		}
	}
	if uyari != 1 || atildi != 1 {
		t.Fatalf("bir uyarı ve bir çıkarma beklenir: %d, %d", uyari, atildi)
	}
}
