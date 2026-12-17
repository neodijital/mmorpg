package game

import "time"

// revealDelay: kutu açmada istemcinin oynattığı efektin süresi (+ küçük pay).
// Sonucu ele veren sohbet satırları ve duyurular bu kadar sonra gönderilir.
const revealDelay = 1800 * time.Millisecond

// upgradeRevealDelay: Demirci penceresindeki örs animasyonu (~3 sn, istemcide SmithWindow.AnimSeconds) + pay.
// Yükseltme duyurusu bundan önce gelirse sonucu animasyon bitmeden ele verir.
const upgradeRevealDelay = 3600 * time.Millisecond

type delayedFn struct {
	at time.Time
	fn func()
}

// after, fn'i d kadar sonra dünya döngüsünde çalıştırır (tick çözünürlüğünde).
func (w *World) after(d time.Duration, fn func()) {
	w.delayed = append(w.delayed, delayedFn{at: time.Now().Add(d), fn: fn})
}

// runDelayed, zamanı gelen işleri sırayla çalıştırır.
func (w *World) runDelayed(now time.Time) {
	if len(w.delayed) == 0 {
		return
	}
	keep := w.delayed[:0]
	var due []func()
	for _, d := range w.delayed {
		if now.Before(d.at) {
			keep = append(keep, d)
		} else {
			due = append(due, d.fn)
		}
	}
	for i := len(keep); i < len(w.delayed); i++ {
		w.delayed[i] = delayedFn{}
	}
	w.delayed = keep
	for _, fn := range due {
		fn()
	}
}
