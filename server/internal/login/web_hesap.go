package login

import (
	"errors"
	"fmt"
	"math"
	"net/http"
	"strings"
	"time"

	"mmo/internal/pb"
	"mmo/internal/store"
)

// Üyelik, hesap işlemleri ve oyuncunun destek talepleri. Kurallar oyundakiyle aynıdır (account.go, server.go).

const (
	talepEnAz    = 10
	talepEnCok   = 1000
	talepSaatlik = 5
	talepListe   = 50
)

type talepKonusu struct {
	Kod   pb.ReportReason
	Ad    string
	Hedef bool // bir oyuncuyu şikâyet eder
}

// talepKonulari: sitedeki sıra. Ad, oyundaki "Taleplerim" ekranıyla aynı olmalı (istemci: TalepWindow.cs).
var talepKonulari = []talepKonusu{
	{pb.ReportReason_REPORT_QUESTION, "Soru", false},
	{pb.ReportReason_REPORT_BUG, "Hata bildirimi", false},
	{pb.ReportReason_REPORT_ACCOUNT, "Hesap sorunu", false},
	{pb.ReportReason_REPORT_IDEA, "Öneri", false},
	{pb.ReportReason_REPORT_APPEAL, "Cezaya itiraz", false},
	{pb.ReportReason_REPORT_ABUSE, "Oyuncu şikâyeti: küfür, taciz", true},
	{pb.ReportReason_REPORT_CHEAT, "Oyuncu şikâyeti: hile, bot", true},
	{pb.ReportReason_REPORT_SCAM, "Oyuncu şikâyeti: dolandırıcılık", true},
	{pb.ReportReason_REPORT_ADVERT, "Oyuncu şikâyeti: reklam, Gold satışı", true},
	{pb.ReportReason_REPORT_NAME, "Oyuncu şikâyeti: uygunsuz isim", true},
}

func konuAdi(k int16) string {
	for _, x := range talepKonulari {
		if int16(x.Kod) == k {
			return x.Ad
		}
	}
	return "Diğer"
}

func (w *web) hesapSayfalari(mux *http.ServeMux) {
	mux.HandleFunc("GET /giris", w.sifreli(func(i *webIstek) {
		if i.kul != nil {
			i.git("/hesabim")
			return
		}
		w.girisGoster(i, 200, "")
	}))
	mux.HandleFunc("POST /giris", w.sifreli(w.giris))
	mux.HandleFunc("POST /cikis", w.sifreli(func(i *webIstek) { w.oturumKapat(i); i.git("/") }))
	mux.HandleFunc("GET /kayit", w.sifreli(func(i *webIstek) { w.goster(i, "kayit", 200, sayfa{Baslik: "Hesap aç"}) }))
	mux.HandleFunc("POST /kayit", w.sifreli(w.kayit))
	mux.HandleFunc("GET /sifre", w.sifreli(func(i *webIstek) { w.goster(i, "sifre", 200, sayfa{Baslik: "Şifremi unuttum"}) }))
	mux.HandleFunc("POST /sifre", w.sifreli(w.sifreYenile))

	mux.HandleFunc("GET /hesabim", w.uye(func(i *webIstek) { w.hesabim(i, "", nil) }))
	mux.HandleFunc("POST /hesabim/sifre", w.uye(func(i *webIstek) {
		if i.r.PostFormValue("yeni") != i.r.PostFormValue("yeni2") {
			w.hesabim(i, "sifre", olmadi("Yeni şifreyi iki kutuya da aynı yaz."))
			return
		}
		st := i.hal()
		r := w.changePassword(i.r.Context(), i.conn(), st, &pb.ChangePasswordRequest{OldPassword: i.r.PostFormValue("eski"), NewPassword: i.r.PostFormValue("yeni")})
		if r.Ok {
			_ = w.oturumAc(i, i.kul.ID, st.sifreOzet) // öbür tarayıcılardaki oturumlar düşer, bu kalır
		}
		w.hesabim(i, "sifre", r)
	}))
	mux.HandleFunc("POST /hesabim/kod", w.uye(func(i *webIstek) {
		w.hesabim(i, "kod", w.newRecoveryCode(i.r.Context(), i.conn(), i.hal(), &pb.RecoveryCodeRequest{Password: i.r.PostFormValue("sifre")}))
	}))
	mux.HandleFunc("POST /hesabim/sil", w.uye(func(i *webIstek) {
		if i.r.PostFormValue("onay") == "" {
			w.hesabim(i, "sil", olmadi("Silmek istediğini işaretle."))
			return
		}
		r := w.deleteAccount(i.r.Context(), i.conn(), i.hal(), &pb.DeleteAccountRequest{Password: i.r.PostFormValue("sifre")})
		if r.Ok {
			r.Message = "" // oyundaki cümle "giriş yapman yeter" der; siteye giriş silmeyi durdurmaz, sayfa kendisi anlatır
		}
		w.hesabim(i, "sil", r)
	}))
	mux.HandleFunc("POST /hesabim/vazgec", w.uye(func(i *webIstek) {
		if _, err := w.store.CancelDeletion(i.r.Context(), i.kul.ID); err != nil {
			w.bozuk(i, "silme iptal edilemedi", err)
			return
		}
		w.log.Info("hesap silme siteden iptal", "hesap", i.kul.ID)
		w.hesabim(i, "sil", &pb.AccountResult{Ok: true, Message: "Hesabın silinmeyecek. İyi ki kaldın."})
	}))

	mux.HandleFunc("GET /talepler", w.uye(func(i *webIstek) { w.talepler(i, "") }))
	mux.HandleFunc("POST /talepler", w.uye(w.talepAc))
	mux.HandleFunc("GET /talep/{no}", w.uye(func(i *webIstek) { w.talep(i, "") }))
	mux.HandleFunc("POST /talep/{no}", w.uye(w.talepYaz))
}

// donusYolu: girişten sonra gidilecek yer; yalnız bu sitenin içi (dışarı yönlendirme tuzağına araç olmasın).
func donusYolu(s string) string {
	if !strings.HasPrefix(s, "/") || strings.HasPrefix(s, "//") || strings.ContainsAny(s, "\\\r\n") {
		return "/hesabim"
	}
	return s
}

func (w *web) girisGoster(i *webIstek, kod int, hata string) {
	w.goster(i, "giris", kod, sayfa{Baslik: "Giriş yap", Hata: hata, V: map[string]string{
		"Don": donusYolu(i.r.FormValue("don")), "Ad": i.r.PostFormValue("kullanici")}})
}

func kodYazisi(c pb.ResultCode) string {
	switch c {
	case pb.ResultCode_ERR_INVALID_CREDENTIALS:
		return "Kullanıcı adı ya da şifre yanlış."
	case pb.ResultCode_ERR_RATE_LIMITED:
		return "Çok fazla deneme oldu. Biraz bekleyip tekrar dene."
	case pb.ResultCode_ERR_USERNAME_TAKEN:
		return "Bu kullanıcı adı alınmış."
	case pb.ResultCode_ERR_INVALID_USERNAME:
		return "Kullanıcı adı 3-20 karakter olmalı; yalnız İngilizce harf, rakam ve _ kullan."
	case pb.ResultCode_ERR_INVALID_PASSWORD:
		return "Şifre 6-64 karakter olmalı; kullanıcı adın ya da 123456 gibi kolay bir şifre olamaz."
	}
	return msgSunucu
}

func (w *web) giris(i *webIstek) {
	// Uygulama sürümü burada sorulmaz. Kapalı hesap da girer: itirazını yazabilsin, hesabını silebilsin.
	acc, kod := w.authenticate(i.r.Context(), i.conn(), &pb.LoginRequest{Username: i.alan("kullanici"), Password: i.r.PostFormValue("sifre"),
		ClientVersion: math.MaxInt32, AppCode: math.MaxInt32})
	if kod != pb.ResultCode_OK {
		w.girisGoster(i, http.StatusUnauthorized, kodYazisi(kod))
		return
	}
	if err := w.oturumAc(i, acc.ID, acc.PasswordHash); err != nil {
		w.bozuk(i, "oturum açılamadı", err)
		return
	}
	w.log.Info("siteye giriş", "hesap", acc.ID, "ip", i.ip)
	i.git(donusYolu(i.r.PostFormValue("don")))
}

func (w *web) kayit(i *webIstek) {
	ad, sifre := i.alan("kullanici"), i.r.PostFormValue("sifre")
	hata := ""
	switch {
	case i.r.PostFormValue("kurallar") == "":
		hata = "Devam etmek için kuralları kabul et."
	case sifre != i.r.PostFormValue("sifre2"):
		hata = "Şifreyi iki kutuya da aynı yaz."
	default:
		if kod := w.register(i.r.Context(), i.conn(), &pb.RegisterRequest{Username: ad, Password: sifre, ClientVersion: math.MaxInt32}); kod != pb.ResultCode_OK {
			hata = kodYazisi(kod)
		}
	}
	if hata != "" {
		w.goster(i, "kayit", http.StatusUnprocessableEntity, sayfa{Baslik: "Hesap aç", Hata: hata, V: ad})
		return
	}
	acc, err := w.store.AccountByUsername(i.r.Context(), ad)
	if err == nil {
		err = w.oturumAc(i, acc.ID, acc.PasswordHash)
	}
	if err != nil {
		i.git("/giris")
		return
	}
	i.git("/hesabim")
}

func (w *web) sifreYenile(i *webIstek) {
	if i.r.PostFormValue("yeni") != i.r.PostFormValue("yeni2") {
		w.goster(i, "sifre", http.StatusUnprocessableEntity, sayfa{Baslik: "Şifremi unuttum", Hata: "Yeni şifreyi iki kutuya da aynı yaz."})
		return
	}
	r := w.recoverAccount(i.r.Context(), i.conn(), &pb.RecoverRequest{Username: i.alan("kullanici"), Code: i.alan("kod"), NewPassword: i.r.PostFormValue("yeni")})
	s := sayfa{Baslik: "Şifremi unuttum"}
	if r.Ok {
		s.Tamam = r.Message
	} else {
		s.Hata = r.Message
	}
	w.goster(i, "sifre", 200, s)
}

// hesabim: bolum, r'nin (işlemin sonucu) hangi formun altında yazacağı.
func (w *web) hesabim(i *webIstek, bolum string, r *pb.AccountResult) {
	ctx := i.r.Context()
	acc, err := w.store.WebAccount(ctx, i.kul.ID) // işlemden sonraki hâl
	if err != nil {
		w.bozuk(i, "hesap okunamadı", err)
		return
	}
	i.kul.WebAccount = acc
	chars, err := w.store.CharactersByAccount(ctx, acc.ID)
	if err != nil {
		w.bozuk(i, "karakterler okunamadı", err)
		return
	}
	ceza, err := w.store.SanctionsFor(ctx, acc.ID, 20)
	if err != nil {
		w.bozuk(i, "cezalar okunamadı", err)
		return
	}
	kod, _ := w.store.HasRecovery(ctx, acc.ID)
	yeni, _ := w.store.UnreadTickets(ctx, acc.ID)
	w.goster(i, "hesabim", 200, sayfa{Baslik: "Hesabım", V: map[string]any{"Karakterler": chars, "Cezalar": ceza, "KodVar": kod,
		"Bolum": bolum, "Sonuc": r, "Okunmamis": yeni}})
}

// ---- Destek talepleri ----

func (w *web) talepler(i *webIstek, hata string) {
	l, err := w.store.TicketsFor(i.r.Context(), i.kul.ID, talepListe)
	if err != nil {
		w.bozuk(i, "talepler okunamadı", err)
		return
	}
	kod := 200
	if hata != "" {
		kod = http.StatusUnprocessableEntity
	}
	w.goster(i, "talepler", kod, sayfa{Baslik: "Destek taleplerim", Hata: hata, V: map[string]any{"Talepler": l, "Konular": talepKonulari,
		"Konu": i.r.FormValue("konu"), "Yazi": i.r.PostFormValue("yazi"), "Oyuncu": i.r.PostFormValue("oyuncu"), "EnCok": talepEnCok}})
}

func (w *web) talepAc(i *webIstek) {
	ctx := i.r.Context()
	var konu *talepKonusu
	for k := range talepKonulari {
		if fmt.Sprint(int32(talepKonulari[k].Kod)) == i.r.PostFormValue("konu") {
			konu = &talepKonulari[k]
		}
	}
	yazi, oyuncu := i.alan("yazi"), i.alan("oyuncu")
	switch n := harfSay(yazi); {
	case konu == nil:
		w.talepler(i, "Bir konu seç.")
		return
	case n < talepEnAz || n > talepEnCok:
		w.talepler(i, fmt.Sprintf("Yazın %d ile %d harf arasında olmalı.", talepEnAz, talepEnCok))
		return
	case konu.Hedef && oyuncu == "":
		w.talepler(i, "Şikâyet ettiğin oyuncunun karakter adını yaz.")
		return
	}
	r := store.Report{Reason: int16(konu.Kod), ReporterAccount: i.kul.ID, ReporterName: i.kul.Username, Note: yazi}
	chars, err := w.store.CharactersByAccount(ctx, i.kul.ID)
	if err != nil {
		w.bozuk(i, "karakterler okunamadı", err)
		return
	}
	for _, c := range chars { // cevabın postası en yüksek seviyeli karaktere gider
		if r.ReporterID == 0 || c.Level > enSeviye(chars, r.ReporterID) {
			r.ReporterID, r.ReporterName = c.ID, c.Name
		}
	}
	if konu.Hedef {
		b, err := w.store.LookupChar(ctx, oyuncu, 0)
		if errors.Is(err, store.ErrNotFound) {
			w.talepler(i, "Bu adda bir karakter yok. Adı oyunda göründüğü gibi yaz.")
			return
		}
		if err != nil {
			w.bozuk(i, "şikâyet edilen aranamadı", err)
			return
		}
		if b.AccountID == i.kul.ID {
			w.talepler(i, "Kendi karakterini şikâyet edemezsin.")
			return
		}
		r.TargetAccount, r.TargetID, r.TargetName = b.AccountID, b.ID, b.Name
	}
	if n, err := w.sessions.CountFailure(ctx, fmt.Sprintf("talep:%d", i.kul.ID), time.Hour); err == nil && n > talepSaatlik {
		w.talepler(i, fmt.Sprintf("Bir saatte en çok %d talep açabilirsin. Biraz sonra tekrar dene.", talepSaatlik))
		return
	}
	id, err := w.store.OpenWebTicket(ctx, r)
	if errors.Is(err, store.ErrTicketFull) {
		w.talepler(i, "Çok fazla açık talebin var. Önce onların cevabını bekle.")
		return
	}
	if err != nil {
		w.bozuk(i, "talep açılamadı", err)
		return
	}
	w.log.Info("siteden talep", "talep", id, "hesap", i.kul.ID, "konu", konu.Ad)
	i.git(fmt.Sprintf("/talep/%d", id))
}

func enSeviye(l []*store.Character, id int64) int32 {
	for _, c := range l {
		if c.ID == id {
			return c.Level
		}
	}
	return 0
}

func (w *web) talep(i *webIstek, hata string) {
	t, m, err := w.store.OpenTicket(i.r.Context(), i.kul.ID, i.no("no"))
	if err != nil {
		w.bozuk(i, "talep okunamadı", err)
		return
	}
	w.goster(i, "talep", 200, sayfa{Baslik: fmt.Sprintf("Talep #%d", t.ID), Hata: hata, V: map[string]any{"T": t, "Yazilar": m,
		"Yazi": i.r.PostFormValue("yazi"), "EnCok": talepEnCok}})
}

func (w *web) talepYaz(i *webIstek) {
	yazi := i.alan("yazi")
	if n := harfSay(yazi); n < 2 || n > talepEnCok {
		w.talep(i, fmt.Sprintf("Yazın en fazla %d harf olabilir.", talepEnCok))
		return
	}
	id := i.no("no")
	switch err := w.store.ReplyTicket(i.r.Context(), i.kul.ID, id, i.kul.Username, yazi); {
	case errors.Is(err, store.ErrTicketFull):
		w.talep(i, "Ekibimiz cevap verene kadar bu talebe daha fazla yazamazsın.")
	case errors.Is(err, store.ErrNotFound):
		w.talep(i, "Bu talep kapanmış. Gerekirse yenisini aç.")
	case err != nil:
		w.bozuk(i, "talebe yazılamadı", err)
	default:
		i.git(fmt.Sprintf("/talep/%d", id))
	}
}
