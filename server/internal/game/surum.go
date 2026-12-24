package game

import (
	"context"
	"time"

	"mmo/internal/apk"
	"mmo/internal/pb"
)

// Zorunlu güncelleme (0.239.0): telefonlara sunulan APK'dan (login.update_dir) eski uygulamayla oyuna girilmez
// (server.go → enterWorld, login/server.go → authenticate); oyundakiler uyarılır, guncelleSure sonra çıkarılır.
// Oyunun kendisi o anda güncelleme ekranını açar (client-godot/Scripts/UI/UpdateChecker.cs).

// guncelleSure: yeni sürüm yayımlanınca oyundaki oyuncuya dövüşünü bitirmesi için bırakılan süre.
const guncelleSure = 60 * time.Second

// SurumIzle, klasördeki en yeni APK'ya birkaç saniyede bir bakar (diski dünya döngüsü okumaz). İlk bakış dönmeden
// biter: sunucu açılır açılmaz eski sürümle girilemez.
func (w *World) SurumIzle(ctx context.Context, dir string) {
	bak := func() {
		// Klasör o an okunamazsa ya da APK değiştiriliyorsa bilinen sürüm geçerli kalır.
		if son, ok := apk.Latest(dir); ok && w.sonUygulama.Swap(son.Code) != son.Code {
			w.log.Info("sunulan uygulama sürümü", "ad", son.Name, "kod", son.Code)
		}
	}
	bak()
	go func() {
		t := time.NewTicker(5 * time.Second)
		defer t.Stop()
		for {
			select {
			case <-ctx.Done():
				return
			case <-t.C:
				bak()
			}
		}
	}()
}

// updateSurum (saniyede bir): eski uygulamayla oynayanları uyarır, süresi dolanı çıkarır.
func (w *World) updateSurum(now time.Time) {
	son := w.sonUygulama.Load()
	for _, p := range w.players {
		switch {
		case p.conn == nil || !p.ready:
		case !apk.Eski(p.appCode, son):
			p.guncelleAt = time.Time{}
		case p.guncelleAt.IsZero():
			p.guncelleAt = now.Add(guncelleSure)
			w.sendError(p, pb.ResultCode_ERR_VERSION_MISMATCH, "Yeni sürüm çıktı. 1 dakika sonra oyundan çıkarılıp güncellemeye alınacaksın.")
		case !now.Before(p.guncelleAt):
			w.log.Info("eski sürümle oynayan çıkarıldı", "isim", p.Name, "kod", p.appCode, "yeni", son)
			p.conn.SendAndClose(&pb.Envelope{Payload: &pb.Envelope_Kick{Kick: &pb.Kick{Reason: pb.ResultCode_ERR_VERSION_MISMATCH,
				Message: "Oyunun yeni sürümü çıktı. Oyunu kapatıp yeniden aç, çıkan soruda Güncelle'ye bas."}}})
			p.conn = nil
			w.removePlayer(p, "eski sürüm")
		}
	}
}
