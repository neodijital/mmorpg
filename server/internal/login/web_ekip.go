package login

import (
	"encoding/json"
	"errors"
	"fmt"
	"net/http"
	"strconv"
	"time"

	"mmo/internal/store"
)

// Ekip paneli (/ekip): destek taleplerinin cevaplandığı yer. Oyundaki GM karakteri yalnız denetler.
//
//   - Yönetici: GM karakterinin hesabı (genel.yaml → gm.karakterler). Her şeyi yapar.
//   - Destek: yöneticinin yetki verdiği hesap. Talepleri cevaplar, en çok 7 gün sohbet kapatır; hesap kapatamaz.
//
// Posta ve ceza oyun sunucusuna iş olarak bırakılır (store.PanelJob, game/panel.go).

const (
	ekipSayfada     = 30
	cevapEnCok      = 1500
	destekSusturGun = 7
	enUzunCezaGun   = 3650
	haberGovde      = 10000
)

func (w *web) ekipSayfalari(mux *http.ServeMux) {
	mux.HandleFunc("GET /ekip", w.ekip(yetkiDestek, w.ekipListe))
	mux.HandleFunc("GET /ekip/talep/{no}", w.ekip(yetkiDestek, func(i *webIstek) { w.ekipTalep(i, "") }))
	mux.HandleFunc("POST /ekip/talep/{no}", w.ekip(yetkiDestek, w.ekipCevap))
	mux.HandleFunc("GET /ekip/oyuncu", w.ekip(yetkiDestek, func(i *webIstek) { w.ekipOyuncu(i, i.r.FormValue("ad"), "", "") }))
	mux.HandleFunc("POST /ekip/oyuncu", w.ekip(yetkiDestek, w.ekipCeza))
	mux.HandleFunc("GET /ekip/haberler", w.ekip(yetkiYonetici, w.ekipHaberler))
	mux.HandleFunc("GET /ekip/haber/{no}", w.ekip(yetkiYonetici, w.ekipHaber))
	mux.HandleFunc("POST /ekip/haber/{no}", w.ekip(yetkiYonetici, w.ekipHaberYaz))
	mux.HandleFunc("GET /ekip/uyeler", w.ekip(yetkiYonetici, func(i *webIstek) { w.ekipUyeler(i, "", "") }))
	mux.HandleFunc("POST /ekip/uyeler", w.ekip(yetkiYonetici, w.ekipUyeYaz))
}

func (w *web) ekipListe(i *webIstek) {
	ctx := i.r.Context()
	d, _ := strconv.Atoi(i.r.URL.Query().Get("durum"))
	if d < 0 || d > 2 {
		d = 0
	}
	s, _ := strconv.Atoi(i.r.URL.Query().Get("s"))
	s = min(max(s, 0), 10000)
	l, err := w.store.StaffTickets(ctx, int16(d), ekipSayfada+1, s*ekipSayfada)
	if err != nil {
		w.bozuk(i, "talepler okunamadı", err)
		return
	}
	say, err := w.store.TicketCounts(ctx)
	if err != nil {
		w.bozuk(i, "talepler sayılamadı", err)
		return
	}
	w.goster(i, "ekip", 200, sayfa{Baslik: "Ekip paneli", V: map[string]any{"Talepler": l[:min(len(l), ekipSayfada)], "Durum": d, "S": s,
		"Sonraki": len(l) > ekipSayfada, "Sayi": say}})
}

// kanit: sunucunun şikâyet anında topladığı bilgi (game/report.go → evidenceJSON).
type kanit struct {
	Harita   string   `json:"harita"`
	X        int      `json:"x"`
	Z        int      `json:"z"`
	Seviye   int32    `json:"seviye"`
	Uzaklik  int      `json:"uzaklik"`
	OyunSaat float64  `json:"oyun_saati"`
	Surum    int32    `json:"surum"`
	Sohbet   []string `json:"sohbet"`
	Site     bool     `json:"site"`
}

func (w *web) ekipTalep(i *webIstek, hata string) {
	t, m, err := w.store.StaffTicket(i.r.Context(), i.no("no"))
	if err != nil {
		w.bozuk(i, "talep okunamadı", err)
		return
	}
	var k kanit
	_ = json.Unmarshal(t.Evidence, &k)
	w.goster(i, "ekip_talep", 200, sayfa{Baslik: fmt.Sprintf("Talep #%d", t.ID), Hata: hata,
		V: map[string]any{"T": t, "Yazilar": m, "Kanit": k, "Yazi": i.r.PostFormValue("yazi"), "EnCok": cevapEnCok}})
}

func kisalt(s string, n int) string {
	if r := []rune(s); len(r) > n {
		return string(r[:n]) + "…"
	}
	return s
}

func (w *web) ekipCevap(i *webIstek) {
	ctx, id := i.r.Context(), i.no("no")
	yazi, kapat := i.alan("yazi"), i.r.PostFormValue("is") == "kapat"
	if n := harfSay(yazi); n < 2 || n > cevapEnCok {
		w.ekipTalep(i, fmt.Sprintf("Cevabı yaz (en fazla %d harf). Kapatırken de oyuncuya sonucu söyle.", cevapEnCok))
		return
	}
	t, _, err := w.store.StaffTicket(ctx, id)
	if err != nil {
		w.bozuk(i, "talep okunamadı", err)
		return
	}
	if t.ReporterAccount == i.kul.ID && i.kul.Yetki < yetkiYonetici {
		w.ekipTalep(i, "Kendi talebini sen cevaplayamazsın.")
		return
	}
	var posta *store.MailJob
	if t.ReporterID != 0 { // giriş ekranından gelen itirazda karakter yoktur: cevabını orada ve sitede görür
		posta = &store.MailJob{Account: t.ReporterAccount, Char: t.ReporterID, Title: fmt.Sprintf("Talebine cevap (#%d)", id),
			Body: kisalt(yazi, 300) + "\n\nTamamı: Ayarlar → Destek → Taleplerim."}
	}
	err = w.store.StaffReply(ctx, id, i.kul.Ad, yazi, kapat, posta)
	if errors.Is(err, store.ErrNotFound) {
		w.ekipTalep(i, "Bu talep zaten kapanmış.")
		return
	}
	if err != nil {
		w.bozuk(i, "cevap yazılamadı", err)
		return
	}
	w.log.Info("talebe cevap", "talep", id, "kapandi", kapat, "yazan", i.kul.Ad)
	i.git(fmt.Sprintf("/ekip/talep/%d", id))
}

func (w *web) ekipOyuncu(i *webIstek, ad, hata, tamam string) {
	ctx := i.r.Context()
	v := map[string]any{"Ad": ad, "SusturGun": destekSusturGun}
	if ad != "" {
		b, err := w.store.LookupChar(ctx, ad, 0)
		switch {
		case errors.Is(err, store.ErrNotFound):
			hata = "Bu adda bir karakter yok."
		case err != nil:
			w.bozuk(i, "oyuncu aranamadı", err)
			return
		default:
			st, err := w.store.StandingFor(ctx, b.AccountID)
			if err != nil {
				w.bozuk(i, "ceza durumu okunamadı", err)
				return
			}
			l, err := w.store.SanctionsFor(ctx, b.AccountID, 30)
			if err != nil {
				w.bozuk(i, "cezalar okunamadı", err)
				return
			}
			now := time.Now()
			v["O"], v["Cezalar"], v["Durum"], v["Kapali"], v["Susturulmus"] = b, l, st, st.BannedUntil.After(now), st.MutedUntil.After(now)
		}
	}
	w.goster(i, "ekip_oyuncu", 200, sayfa{Baslik: "Oyuncu ve cezalar", Hata: hata, Tamam: tamam, V: v})
}

// cezaSureleri: kurallardaki basamaklar (client-godot/Scripts/UI/Kurallar.cs; Yavuz 25.12.2026'da onayladı).
var cezaSureleri = map[string]time.Duration{"1s": time.Hour, "1g": 24 * time.Hour, "3g": 3 * 24 * time.Hour, "7g": 7 * 24 * time.Hour,
	"30g": 30 * 24 * time.Hour, "1y": 365 * 24 * time.Hour, "10y": enUzunCezaGun * 24 * time.Hour}

func (w *web) ekipCeza(i *webIstek) {
	ctx, ad := i.r.Context(), i.alan("ad")
	hata := func(s string) { w.ekipOyuncu(i, ad, s, "") }
	b, err := w.store.LookupChar(ctx, ad, 0)
	if err != nil {
		hata("Bu adda bir karakter yok.")
		return
	}
	j := store.SanctionJob{Account: b.AccountID, Char: b.ID, Name: b.Name, Kind: i.r.PostFormValue("tur"), By: i.kul.Ad}
	switch j.Kind {
	case store.SanctionBan, store.SanctionUnban:
		if !i.kul.Yonetici() {
			hata("Hesabı yalnız yönetici kapatıp açabilir.")
			return
		}
	case store.SanctionMute, store.SanctionUnmute:
	default:
		hata("Bir işlem seç.")
		return
	}
	if b.AccountID == i.kul.ID {
		hata("Kendi hesabına ceza veremez, kendi cezanı kaldıramazsın.")
		return
	}
	for _, g := range w.GMNames {
		if id, err := w.store.FirstNameOwner(ctx, g); err != nil || id == b.AccountID {
			hata("Yönetici hesabına ceza verilemez.")
			return
		}
	}
	mesaj := "Ceza kaldırıldı."
	if j.Kind == store.SanctionBan || j.Kind == store.SanctionMute {
		sure := cezaSureleri[i.r.PostFormValue("sure")]
		j.Reason = i.alan("sebep")
		n := harfSay(j.Reason)
		switch {
		case sure == 0:
			hata("Süreyi seç.")
			return
		case n < 5 || n > 200:
			hata("Sebebi yaz (5-200 harf). Oyuncu bunu görür.")
			return
		case !i.kul.Yonetici() && sure > destekSusturGun*24*time.Hour:
			hata(fmt.Sprintf("Destek ekibi en çok %d gün sohbet kapatabilir.", destekSusturGun))
			return
		}
		j.Until = time.Now().Add(sure).Truncate(time.Second)
		mesaj = "Ceza verildi: " + saatliYazi(j.Until) + " tarihine kadar."
	}
	if err := w.store.AddSanctionJob(ctx, j); err != nil {
		w.bozuk(i, "ceza yazılamadı", err)
		return
	}
	w.log.Warn("panelden ceza", "tur", j.Kind, "isim", j.Name, "bitis", j.Until, "sebep", j.Reason, "veren", j.By)
	w.ekipOyuncu(i, ad, "", mesaj+" Oyunda birkaç saniye içinde geçerli olur, listeye o zaman düşer.")
}

// ---- Haberler ----

// haberResimleri: habere konabilen hazır resimler.
var haberResimleri = []string{"ejder", "muhur", "taht", "kul", "aurelia", "harita_agora", "harita_orman", "harita_bataklik", "harita_kanyon",
	"harita_kul", "harita_kale", "harita_savas", "harita_jungle", "harita_arena", "harita_taht_vadisi", "harita_er_meydani"}

func (w *web) ekipHaberler(i *webIstek) {
	l, err := w.store.ListNews(i.r.Context(), 0, true, 100, 0)
	if err != nil {
		w.bozuk(i, "haberler okunamadı", err)
		return
	}
	w.goster(i, "ekip_haberler", 200, sayfa{Baslik: "Haberler", V: l})
}

func (w *web) haberForm(i *webIstek, n store.News, hata string) {
	baslik := "Yeni haber"
	if n.ID != 0 {
		baslik = "Haberi düzelt"
	}
	w.goster(i, "ekip_haber", 200, sayfa{Baslik: baslik, Hata: hata, V: map[string]any{"H": n, "Resimler": haberResimleri, "Turler": []int16{1, 2, 3}}})
}

func (w *web) ekipHaber(i *webIstek) {
	n := store.News{Kind: store.NewsNotice, Image: "aurelia"}
	if id := i.no("no"); id != 0 {
		var err error
		if n, err = w.store.NewsByID(i.r.Context(), id); err != nil {
			w.bozuk(i, "haber okunamadı", err)
			return
		}
	}
	w.haberForm(i, n, "")
}

func (w *web) ekipHaberYaz(i *webIstek) {
	tur, _ := strconv.Atoi(i.r.PostFormValue("tur"))
	n := store.News{ID: i.no("no"), Kind: int16(tur), Title: i.alan("baslik"), Summary: i.alan("ozet"), Body: i.alan("govde"),
		Image: i.r.PostFormValue("resim"), Author: "Elvoras Online Ekibi", Hidden: i.r.PostFormValue("gizli") != ""}
	switch {
	case haberTurleri[n.Kind] == "":
		w.haberForm(i, n, "Türünü seç.")
		return
	case harfSay(n.Title) < 5 || harfSay(n.Title) > 100:
		w.haberForm(i, n, "Başlık 5 ile 100 harf arasında olmalı.")
		return
	case harfSay(n.Summary) < 10 || harfSay(n.Summary) > 220:
		w.haberForm(i, n, "Özet 10 ile 220 harf arasında olmalı.")
		return
	case harfSay(n.Body) < 10 || harfSay(n.Body) > haberGovde:
		w.haberForm(i, n, fmt.Sprintf("Yazı 10 ile %d harf arasında olmalı.", haberGovde))
		return
	case !resimVar(n.Image):
		n.Image = "aurelia"
	}
	id, err := w.store.SaveNews(i.r.Context(), n)
	if err != nil {
		w.bozuk(i, "haber yazılamadı", err)
		return
	}
	w.log.Info("haber yazıldı", "haber", id, "yazan", i.kul.Ad)
	i.git(fmt.Sprintf("/haber/%d", id))
}

// ---- Destek ekibi ----

func (w *web) ekipUyeler(i *webIstek, hata, tamam string) {
	l, err := w.store.SupportStaff(i.r.Context())
	if err != nil {
		w.bozuk(i, "ekip okunamadı", err)
		return
	}
	w.goster(i, "ekip_uyeler", 200, sayfa{Baslik: "Destek ekibi", Hata: hata, Tamam: tamam, V: l})
}

func (w *web) ekipUyeYaz(i *webIstek) {
	ad, ekle := i.alan("kullanici"), i.r.PostFormValue("is") == "ekle"
	err := w.store.SetSupport(i.r.Context(), ad, ekle)
	if errors.Is(err, store.ErrNotFound) {
		w.ekipUyeler(i, "Bu kullanıcı adıyla bir hesap yok. Karakter adını değil, giriş adını yaz.", "")
		return
	}
	if err != nil {
		w.bozuk(i, "ekip yazılamadı", err)
		return
	}
	w.log.Warn("destek yetkisi", "kullanici", ad, "verildi", ekle, "veren", i.kul.Ad)
	if ekle {
		w.ekipUyeler(i, "", ad+" artık talepleri cevaplayabilir.")
	} else {
		w.ekipUyeler(i, "", ad+" ekipten çıkarıldı.")
	}
}
