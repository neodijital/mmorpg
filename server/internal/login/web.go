package login

// Oyunun resmî sitesi: tanıtım, haberler, sıralama, hesap işlemleri, destek talepleri ve ekip paneli. Ayrı bir program
// değildir; hesap kuralları (şifre denemesi sınırı, kurtarma kodu, silme) oyundaki girişle aynı koddan geçsin diye login
// sunucusunun içindedir.
//
// İki yerden açılır: login portu (7000, şifresiz http: yalnız herkese açık sayfalar) ve login.web_listen (varsayılan
// 127.0.0.1:7080, önündeki https ters vekil için). Şifre isteyen sayfalar yalnız https'te açılır (guvenli).
//
// Sayfalar: web_sayfa.go (herkese açık), web_hesap.go (üyelik ve talepler), web_ekip.go (ekip paneli).

import (
	"bytes"
	"context"
	"crypto/sha256"
	"embed"
	"encoding/hex"
	"encoding/json"
	"errors"
	"html/template"
	"io/fs"
	"net"
	"net/http"
	"path"
	"runtime/debug"
	"strconv"
	"strings"
	"sync"
	"sync/atomic"
	"time"

	"mmo/internal/netx"
	"mmo/internal/session"
	"mmo/internal/store"
)

//go:embed all:web
var webDosya embed.FS

const (
	webCerez  = "elvoras_oturum"
	webOturum = 12 * time.Hour
	webGovde  = 64 << 10 // en büyük form
	webSureSn = 10 * time.Second
)

type web struct {
	*Server
	sablon map[string]*template.Template
	ozet   map[string]string // gömülü dosyanın içerik özeti: değişince adresi de değişir, tarayıcı eskisini kullanmaz
	veri   func() *siteVeri
	sira   siraCache
	durum  durumCache
	// alanAdi: site.yaml'daki adres bağlandı mı. Vekilden gelen ilk https ziyaretiyle açılır; o ana kadar 7000'deki
	// sayfalar kimseyi henüz açılmayan adrese göndermez.
	alanAdi atomic.Bool
}

// webKul: sitede oturum açmış kişi.
type webKul struct {
	*store.WebAccount
	Yetki int    // yetkiYok, yetkiDestek, yetkiYonetici
	Ad    string // ekipte görünen ad
}

const (
	yetkiYok = iota
	yetkiDestek
	yetkiYonetici
)

func (k *webKul) Kapali() bool      { return k.BannedUntil.After(time.Now()) }
func (k *webKul) Susturulmus() bool { return k.MutedUntil.After(time.Now()) }
func (k *webKul) Yonetici() bool    { return k.Yetki == yetkiYonetici }

// sayfa: şablonlara giden her şey. V sayfanın kendi verisidir.
type sayfa struct {
	Baslik, Aciklama string
	Yol              string
	Resim            string // paylaşım resmi
	Kul              *webKul
	Guvenli          bool
	Hata, Tamam      string
	Bilgi            siteBilgi
	Yil              int
	Zindan, Kule     bool // menüde var mı
	V                any
}

// webIstek: bir isteğin bağlamı.
type webIstek struct {
	w       http.ResponseWriter
	r       *http.Request
	ip      string
	guvenli bool
	kul     *webKul
}

func (s *Server) webHandler() http.Handler {
	w := &web{Server: s, sablon: map[string]*template.Template{}, ozet: map[string]string{}}
	w.veri = sync.OnceValue(func() *siteVeri {
		v, err := siteVerisi(s.cfg.Game.DataDir)
		if err != nil {
			s.log.Error("site verisi okunamadı", "hata", err)
			return &siteVeri{}
		}
		return v
	})
	go w.veri()
	_ = fs.WalkDir(webDosya, "web", func(p string, d fs.DirEntry, err error) error {
		if err == nil && !d.IsDir() {
			b, _ := webDosya.ReadFile(p)
			h := sha256.Sum256(b)
			w.ozet[strings.TrimPrefix(p, "web/")] = hex.EncodeToString(h[:5])
		}
		return err
	})
	ortak := template.Must(template.New("").Funcs(w.islevler()).ParseFS(webDosya, "web/sablon/_*.html"))
	names, _ := fs.Glob(webDosya, "web/sablon/*.html")
	for _, n := range names {
		if ad := path.Base(n); !strings.HasPrefix(ad, "_") {
			w.sablon[strings.TrimSuffix(ad, ".html")] = template.Must(template.Must(ortak.Clone()).ParseFS(webDosya, n))
		}
	}

	mux := http.NewServeMux()
	mux.HandleFunc("GET /site/{dosya...}", w.dosya)
	mux.HandleFunc("GET /favicon.ico", func(rw http.ResponseWriter, r *http.Request) { w.gomulu(rw, r, "simge.png") })
	mux.HandleFunc("GET /robots.txt", func(rw http.ResponseWriter, _ *http.Request) {
		_, _ = rw.Write([]byte("User-agent: *\nDisallow: /ekip\nDisallow: /hesabim\nDisallow: /talep\n"))
	})
	w.acikSayfalar(mux)
	w.hesapSayfalari(mux)
	w.ekipSayfalari(mux)
	mux.HandleFunc("/", w.herkese(func(i *webIstek) { w.yok(i) }))

	csrf := http.NewCrossOriginProtection()
	if a := w.veri().Bilgi.Adres; a != "" {
		if err := csrf.AddTrustedOrigin(a); err != nil {
			s.log.Error("site.yaml adres geçersiz", "hata", err)
		}
	}
	return csrf.Handler(mux)
}

// bilgi: site.yaml; adres bağlanana kadar boş görünür.
func (w *web) bilgi() siteBilgi {
	b := w.veri().Bilgi
	if !w.alanAdi.Load() {
		b.Adres = ""
	}
	return b
}

// ServeWeb, ters vekilin (Plesk/IIS) bağlandığı yerel adresi dinler. Açılamazsa oyun girişi etkilenmez.
func (s *Server) ServeWeb(ctx context.Context) {
	if s.cfg.Login.WebListen == "" {
		return
	}
	ln, err := net.Listen("tcp", s.cfg.Login.WebListen)
	if err != nil {
		s.log.Warn("site adresi açılamadı", "adres", s.cfg.Login.WebListen, "hata", err)
		return
	}
	s.log.Info("site hazır", "adres", s.cfg.Login.WebListen)
	srv := s.httpServer()
	go func() {
		<-ctx.Done()
		srv.Close()
	}()
	_ = srv.Serve(ln)
}

// ---- Bağlantı ----

func yerelMi(addr string) (string, bool) {
	host, _, err := net.SplitHostPort(addr)
	if err != nil {
		host = addr
	}
	ip := net.ParseIP(host)
	return host, ip != nil && ip.IsLoopback()
}

// istemci: gerçek adres ve bağlantının şifreli olup olmadığı. Başlıklara yalnız aynı makinedeki vekilden gelince
// inanılır: X-Forwarded-For'un sonuncusunu vekil ekler (IIS "adres:port" yazar), öncekileri ziyaretçi uydurmuş olabilir.
func istemci(r *http.Request) (ip string, guvenli bool) {
	ip, yerel := yerelMi(r.RemoteAddr)
	if !yerel {
		return ip, r.TLS != nil
	}
	xff := r.Header.Values("X-Forwarded-For")
	if len(xff) == 0 {
		return ip, true // aynı bilgisayardan doğrudan
	}
	son := strings.TrimSpace(xff[len(xff)-1])
	if i := strings.LastIndexByte(son, ','); i >= 0 {
		son = strings.TrimSpace(son[i+1:])
	}
	if h, _, err := net.SplitHostPort(son); err == nil {
		son = h
	}
	if net.ParseIP(son) != nil {
		ip = son
	}
	// X-ARR-SSL: IIS'in vekili asıl bağlantı https ise ekler.
	return ip, r.Header.Get("X-ARR-SSL") != "" || r.Header.Get("X-Forwarded-Proto") == "https"
}

func (i *webIstek) conn() *netx.Conn { return &netx.Conn{RemoteIP: i.ip} }

// hal: hesap işlemlerinin beklediği giriş bilgisi (account.go).
func (i *webIstek) hal() *connState {
	return &connState{accountID: i.kul.ID, username: i.kul.Username, sifreOzet: i.kul.PasswordHash}
}

func (i *webIstek) git(adres string) { http.Redirect(i.w, i.r, adres, http.StatusSeeOther) }

func (i *webIstek) alan(ad string) string {
	return strings.TrimSpace(strings.ToValidUTF8(strings.ReplaceAll(strings.ReplaceAll(i.r.PostFormValue(ad), "\r\n", "\n"), "\x00", ""), ""))
}

func (i *webIstek) no(ad string) int64 {
	n, _ := strconv.ParseInt(i.r.PathValue(ad), 10, 64)
	return n
}

// herkese, sayfayı ortak işlerle sarar: süre, başlıklar, oturum, panik ve form sınırı.
func (w *web) herkese(f func(*webIstek)) http.HandlerFunc {
	return func(rw http.ResponseWriter, r *http.Request) {
		ctx, cancel := context.WithTimeout(r.Context(), webSureSn)
		defer cancel()
		r = r.WithContext(ctx)
		defer func() {
			if e := recover(); e != nil {
				w.log.Error("sitede panik", "yol", r.URL.Path, "hata", e, "yigin", string(debug.Stack()))
				http.Error(rw, "Bir şeyler ters gitti, biraz sonra tekrar dene.", http.StatusInternalServerError)
			}
		}()
		h := rw.Header()
		h.Set("Content-Security-Policy", "default-src 'none'; img-src 'self'; style-src 'self'; script-src 'self'; font-src 'self'; form-action 'self'; frame-ancestors 'none'; base-uri 'none'")
		h.Set("X-Content-Type-Options", "nosniff")
		h.Set("Referrer-Policy", "same-origin")
		h.Set("Cache-Control", "no-store")
		i := &webIstek{w: rw, r: r}
		i.ip, i.guvenli = istemci(r)
		if i.guvenli {
			if r.Header.Get("X-Forwarded-For") != "" {
				w.alanAdi.Store(true)
			}
			h.Set("Strict-Transport-Security", "max-age=2592000")
			w.oturumOku(i)
		}
		if r.Method == http.MethodPost {
			rc := http.NewResponseController(rw)
			_ = rc.SetReadDeadline(time.Now().Add(webSureSn))
			r.Body = http.MaxBytesReader(rw, r.Body, webGovde)
			err := r.ParseForm()
			_ = rc.SetReadDeadline(time.Time{})
			if err != nil {
				http.Error(rw, "Form okunamadı.", http.StatusBadRequest)
				return
			}
		}
		f(i)
	}
}

// sifreli: yalnız https'te açılan sayfa (şifre ve oturum taşır).
func (w *web) sifreli(f func(*webIstek)) http.HandlerFunc {
	return w.herkese(func(i *webIstek) {
		if !i.guvenli {
			if a := w.bilgi().Adres; a != "" && i.r.Method == http.MethodGet {
				i.git(a + i.r.URL.RequestURI())
				return
			}
			w.goster(i, "guvensiz", http.StatusForbidden, sayfa{Baslik: "Güvenli bağlantı gerekiyor"})
			return
		}
		f(i)
	})
}

// uye: giriş ister.
func (w *web) uye(f func(*webIstek)) http.HandlerFunc {
	return w.sifreli(func(i *webIstek) {
		if i.kul == nil {
			i.git("/giris?don=" + template.URLQueryEscaper(i.r.URL.Path))
			return
		}
		f(i)
	})
}

// ekip: panel sayfası. Yetkisi olmayana sayfanın varlığı da söylenmez.
func (w *web) ekip(yetki int, f func(*webIstek)) http.HandlerFunc {
	return w.uye(func(i *webIstek) {
		if i.kul.Yetki < yetki {
			w.yok(i)
			return
		}
		f(i)
	})
}

// ---- Oturum ----

type webOturumu struct {
	Hesap int64  `json:"a"`
	Ozet  string `json:"o"` // giriş anındaki şifre özetinin özeti: şifre değişince bütün oturumlar düşer
}

func sifreIzi(hash string) string {
	h := sha256.Sum256([]byte(hash))
	return hex.EncodeToString(h[:12])
}

func webAnahtar(token string) string {
	h := sha256.Sum256([]byte(token))
	return hex.EncodeToString(h[:])
}

func (w *web) oturumOku(i *webIstek) {
	c, err := i.r.Cookie(webCerez)
	if err != nil || !validDeviceToken(c.Value) {
		return
	}
	ctx := i.r.Context()
	b, err := w.sessions.WebSession(ctx, webAnahtar(c.Value))
	if err != nil {
		if !errors.Is(err, session.ErrInvalidToken) {
			w.log.Error("site oturumu okunamadı", "hata", err)
		}
		return
	}
	var o webOturumu
	if json.Unmarshal(b, &o) != nil {
		return
	}
	acc, err := w.store.WebAccount(ctx, o.Hesap)
	if err != nil || sifreIzi(acc.PasswordHash) != o.Ozet {
		return
	}
	k := &webKul{WebAccount: acc, Ad: acc.Username}
	if acc.Support && !k.Kapali() { // kapatılan destek hesabı panelde de iş yapamaz
		k.Yetki = yetkiDestek
	}
	// Yönetici yetkisi oyundaki gibi karakter adından gelir; adın ilk sahibi sayılır (names.go).
	for _, g := range w.GMNames {
		if id, err := w.store.FirstNameOwner(ctx, g); err == nil && id == acc.ID {
			k.Yetki, k.Ad = yetkiYonetici, g
			break
		}
	}
	i.kul = k
}

func (w *web) oturumAc(i *webIstek, hesap int64, hash string) error {
	t := session.NewToken()
	b, _ := json.Marshal(webOturumu{hesap, sifreIzi(hash)})
	if err := w.sessions.SetWebSession(i.r.Context(), webAnahtar(t), b, webOturum); err != nil {
		return err
	}
	w.cerez(i, t, int(webOturum/time.Second))
	return nil
}

func (w *web) oturumKapat(i *webIstek) {
	if c, err := i.r.Cookie(webCerez); err == nil && validDeviceToken(c.Value) {
		_ = w.sessions.DropWebSession(i.r.Context(), webAnahtar(c.Value))
	}
	w.cerez(i, "", -1)
}

func (w *web) cerez(i *webIstek, deger string, omur int) {
	_, yerel := yerelMi(i.r.Host)
	http.SetCookie(i.w, &http.Cookie{Name: webCerez, Value: deger, Path: "/", MaxAge: omur, HttpOnly: true,
		Secure: !yerel || i.r.Header.Get("X-Forwarded-For") != "", SameSite: http.SameSiteLaxMode})
}

// ---- Gösterme ----

func (w *web) goster(i *webIstek, ad string, kod int, s sayfa) {
	s.Kul, s.Guvenli, s.Yol, s.Bilgi, s.Yil = i.kul, i.guvenli, i.r.URL.Path, w.bilgi(), time.Now().In(istanbul).Year()
	s.Zindan, s.Kule = w.veri().Zindan != nil, w.veri().Kule != nil
	var b bytes.Buffer
	if err := w.sablon[ad].ExecuteTemplate(&b, "taban", s); err != nil {
		w.log.Error("sayfa çizilemedi", "sayfa", ad, "hata", err)
		http.Error(i.w, "Sayfa şu an açılamıyor.", http.StatusInternalServerError)
		return
	}
	i.w.Header().Set("Content-Type", "text/html; charset=utf-8")
	i.w.WriteHeader(kod)
	_, _ = i.w.Write(b.Bytes())
}

func (w *web) yok(i *webIstek) {
	w.goster(i, "yok", http.StatusNotFound, sayfa{Baslik: "Sayfa bulunamadı"})
}

// bozuk: veritabanı hatası gibi beklenmeyen durum.
func (w *web) bozuk(i *webIstek, ne string, err error) {
	if errors.Is(err, store.ErrNotFound) {
		w.yok(i)
		return
	}
	w.log.Error("site: "+ne, "yol", i.r.URL.Path, "hata", err)
	w.goster(i, "bozuk", http.StatusServiceUnavailable, sayfa{Baslik: "Şu an açılamıyor"})
}

func (w *web) dosya(rw http.ResponseWriter, r *http.Request) {
	ad := r.PathValue("dosya")
	if strings.HasPrefix(ad, "sablon") {
		http.NotFound(rw, r)
		return
	}
	w.gomulu(rw, r, ad)
}

func (w *web) gomulu(rw http.ResponseWriter, r *http.Request, ad string) {
	ozet, ok := w.ozet[ad]
	if !ok {
		http.NotFound(rw, r)
		return
	}
	b, _ := webDosya.ReadFile("web/" + ad)
	h := rw.Header()
	h.Set("X-Content-Type-Options", "nosniff")
	h.Set("ETag", `"`+ozet+`"`)
	if r.URL.Query().Get("v") == ozet {
		h.Set("Cache-Control", "public, max-age=31536000, immutable")
	} else {
		h.Set("Cache-Control", "public, max-age=3600")
	}
	switch path.Ext(ad) { // Windows'ta uzantı türleri kayıt defterinden okunur, yanlış olabilir
	case ".css":
		h.Set("Content-Type", "text/css; charset=utf-8")
	case ".js":
		h.Set("Content-Type", "text/javascript; charset=utf-8")
	case ".png":
		h.Set("Content-Type", "image/png")
	case ".webp":
		h.Set("Content-Type", "image/webp")
	case ".svg":
		h.Set("Content-Type", "image/svg+xml")
	case ".woff2":
		h.Set("Content-Type", "font/woff2")
	case ".txt":
		h.Set("Content-Type", "text/plain; charset=utf-8")
	}
	http.ServeContent(rw, r, ad, time.Time{}, bytes.NewReader(b))
}
