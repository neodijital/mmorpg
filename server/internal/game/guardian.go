package game

import "time"

// Bölge bekçisinin çıkışı (kurgu 13.7): gün genel.yaml → bekci.dilim_saat'lik dilimlere ayrılır
// (00-08, 08-16, 16-24, Türkiye saati). Bekçi her dilimde rastgele bir anda çıkar, günde en fazla 3 kez.
// Kesilen bekçi, kesildiği dilimden SONRAKİ dilimde çıkar. Böylece kesilmeden dilim sonunu geçen bekçi
// sonraki dilimin hakkını yemiş olur; iki dilim sonunu geçerse o günün hakları biter (gün 00:00'da sıfırlanır).

// guardianSlot, t'nin içinde bulunduğu dilimin başı ve sonu.
func (w *World) guardianSlot(t time.Time) (start, end time.Time) {
	h := w.data.Genel.Bekci.DilimSaat
	lt := t.In(istanbul)
	day := time.Date(lt.Year(), lt.Month(), lt.Day(), 0, 0, 0, 0, istanbul)
	start = day.Add(time.Duration(lt.Hour()/h*h) * time.Hour)
	return start, start.Add(time.Duration(h) * time.Hour)
}

// guardianSpawnTime, now'dan sonraki "ahead"inci dilimde (0: içinde bulunulan dilimin kalanı) rastgele bir an.
func (w *World) guardianSpawnTime(now time.Time, ahead int) time.Time {
	start, end := w.guardianSlot(now)
	for range ahead {
		start, end = w.guardianSlot(end.Add(time.Minute))
	}
	if start.Before(now) {
		start = now
	}
	span := end.Sub(start)
	if span <= 0 {
		return start
	}
	return start.Add(time.Duration(w.rng.Int64N(int64(span))))
}
