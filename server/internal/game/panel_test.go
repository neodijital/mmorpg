package game

import (
	"strconv"
	"testing"
	"time"

	"mmo/internal/store"
)

func TestPanelJobs(t *testing.T) {
	w, a, _, b, _ := friendPair(t)
	now := time.Now()
	jobs := []store.PanelJob{
		{ID: 5, Kind: store.JobMail, Payload: []byte(`{"hesap":1,"karakter":` + strconv.FormatInt(a.char.ID, 10) + `,"baslik":"Talebine cevap (#3)","yazi":"bakıyoruz"}`)},
		{ID: 6, Kind: store.JobSanction, Payload: []byte(`{"hesap":` + strconv.FormatInt(b.char.AccountID, 10) + `,"karakter":` + strconv.FormatInt(b.char.ID, 10) + `,"ad":"Bora","tur":"ban","bitis":"2099-01-01T00:00:00Z","sebep":"hile","veren":"Yavuz"}`)},
		{ID: 7, Kind: store.JobMail, Payload: []byte(`bozuk`)},
	}
	w.panelJobs(jobs, now)
	w.panelJobs(jobs, now) // yazma sırasındayken yeniden okundu
	if n := len(w.mail[a.char.ID]); n != 1 {
		t.Errorf("posta %d kez geldi", n)
	}
	if w.byAccount[b.char.AccountID] != nil || !w.standings[b.char.AccountID].BannedUntil.After(now) {
		t.Error("ceza uygulanmadı")
	}
	w.panelJobs(nil, now)
	if len(w.panelDone) != 0 {
		t.Error("silinen işler bellekte kaldı")
	}
}
