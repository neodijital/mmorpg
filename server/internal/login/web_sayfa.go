package login

import (
	"context"
	"fmt"
	"html/template"
	"net"
	"net/http"
	"strconv"
	"strings"
	"sync"
	"time"
	"unicode/utf8"

	"mmo/internal/apk"
	"mmo/internal/game"
	"mmo/internal/pb"
	"mmo/internal/store"
)

// Herkese açık sayfalar.

const (
	haberSayfada = 9
	siraUzunluk  = 100
	siraOmur     = time.Minute
	durumOmur    = 20 * time.Second
)

var haberTurleri = map[int16]string{store.NewsNotice: "Duyuru", store.NewsEvent: "Etkinlik", store.NewsUpdate: "Güncelleme"}

var aylar = [...]string{"Ocak", "Şubat", "Mart", "Nisan", "Mayıs", "Haziran", "Temmuz", "Ağustos", "Eylül", "Ekim", "Kasım", "Aralık"}

func tarihYazi(t time.Time) string {
	t = t.In(istanbul)
	return fmt.Sprintf("%d %s %d", t.Day(), aylar[t.Month()-1], t.Year())
}

func saatliYazi(t time.Time) string { return tarihYazi(t) + " " + t.In(istanbul).Format("15.04") }

func gunYazi(t time.Time) string {
	for _, g := range gunAdlari {
		if g.gun == t.In(istanbul).Weekday() {
			return g.ad
		}
	}
	return ""
}

func (w *web) islevler() template.FuncMap {
	sinif := map[int16]string{int16(pb.CharacterClass_CLASS_WARRIOR): "Savaşçı", int16(pb.CharacterClass_CLASS_ROGUE): "Çevik",
		int16(pb.CharacterClass_CLASS_MAGE): "Büyücü", int16(pb.CharacterClass_CLASS_PRIEST): "Sağlıkçı"}
	return template.FuncMap{
		"st":     func(ad string) string { return "/site/" + ad + "?v=" + w.ozet[ad] },
		"resim":  func(ad string) string { ad = "resim/" + ad + ".webp"; return "/site/" + ad + "?v=" + w.ozet[ad] },
		"tarih":  tarihYazi,
		"saatli": saatliYazi,
		"gun":    gunYazi,
		"saat":   func(t time.Time) string { return t.In(istanbul).Format("15.04") },
		"ms":     func(t time.Time) int64 { return t.UnixMilli() },
		"tur":    func(k int16) string { return haberTurleri[k] },
		"sinif":  func(k int16) string { return sinif[k] },
		"irk": func(k int16) string {
			if k == int16(pb.Faction_FACTION_SECOND) {
				return "Elf"
			}
			return "İnsan"
		},
		"konu":  konuAdi,
		"bin":   binlik,
		"mb":    func(b int64) string { return strconv.FormatInt((b+1<<19)>>20, 10) + " MB" },
		"arti":  func(a, b int) int { return a + b },
		"yazi":  duzYazi,
		"durum": func(d int16) string { return [...]string{"İnceleniyor", "Cevaplandı", "Kapandı"}[d] },
		"liste": func(x ...any) []any { return x },
	}
}

// binlik: 12500 → "12.500".
func binlik(n int64) string {
	s := strconv.FormatInt(n, 10)
	for i := len(s) - 3; i > 0 && s[i-1] != '-'; i -= 3 {
		s = s[:i] + "." + s[i:]
	}
	return s
}

// duzYazi, haberin düz yazısını güvenli HTML'e çevirir: boş satır paragraf, "## " başlık, "- " madde.
func duzYazi(s string) template.HTML {
	var b strings.Builder
	var p []string
	madde := false
	bitir := func() {
		if len(p) > 0 {
			b.WriteString("<p>" + strings.Join(p, "<br>") + "</p>")
			p = nil
		}
		if madde {
			b.WriteString("</ul>")
			madde = false
		}
	}
	for l := range strings.SplitSeq(strings.ReplaceAll(s, "\r\n", "\n"), "\n") {
		l = strings.TrimSpace(l)
		if x, ok := strings.CutPrefix(l, "- "); ok {
			if !madde {
				bitir()
				b.WriteString("<ul>")
				madde = true
			}
			b.WriteString("<li>" + template.HTMLEscapeString(x) + "</li>")
			continue
		}
		if x, ok := strings.CutPrefix(l, "## "); ok {
			bitir()
			b.WriteString("<h2>" + template.HTMLEscapeString(x) + "</h2>")
			continue
		}
		if madde || l == "" {
			bitir()
		}
		if l != "" {
			p = append(p, template.HTMLEscapeString(l))
		}
	}
	bitir()
	return template.HTML(b.String())
}

func (w *web) acikSayfalar(mux *http.ServeMux) {
	mux.HandleFunc("GET /{$}", w.herkese(w.anaSayfa))
	mux.HandleFunc("GET /haberler", w.herkese(w.haberler))
	mux.HandleFunc("GET /haber/{no}", w.herkese(w.haber))
	mux.HandleFunc("GET /siralama", w.herkese(w.siralama))
	mux.HandleFunc("GET /indir", w.herkese(w.indirSayfasi))
	mux.HandleFunc("GET /esyalar", w.herkese(w.esyalar))
	mux.HandleFunc("GET /etkinlikler", w.herkese(func(i *webIstek) {
		w.goster(i, "etkinlikler", 200, sayfa{Baslik: "Etkinlikler", Aciklama: "Elvoras Online'ın haftalık etkinlik takvimi ve dünya bossları.",
			V: map[string]any{"Veri": w.veri(), "Sirada": w.veri().Siradakiler(time.Now(), 9), "Gunler": w.takvim()}})
	}))
	mux.HandleFunc("GET /zindan", w.herkese(func(i *webIstek) {
		v := w.veri()
		if v.Zindan == nil {
			w.yok(i)
			return
		}
		w.goster(i, "zindan", 200, sayfa{Baslik: v.Zindan.Ad, V: v,
			Aciklama: fmt.Sprintf("%s: %d kişiye kadar girilen süreli zindan. Odaları, yaratıkları ve yalnız orada çıkan silahlar.", v.Zindan.Ad, v.Zindan.EnFazlaKisi)})
	}))
	mux.HandleFunc("GET /kule", w.herkese(func(i *webIstek) {
		k := w.veri().Kule
		if k == nil {
			w.yok(i)
			return
		}
		w.goster(i, "kule", 200, sayfa{Baslik: k.Ad, V: k,
			Aciklama: k.Ad + ": tek başına çıkılan sonsuz kule. Katları, bekçileri, lütufları ve haftalık ödülleri."})
	}))
	for yol, s := range map[string]sayfa{
		"siniflar":    {Baslik: "Sınıflar", Aciklama: "Savaşçı, Çevik, Büyücü ve Sağlıkçı: Elvoras Online'ın dört sınıfı, yetenekleri ve oynanışı."},
		"dunya":       {Baslik: "Dünya ve yaratıklar", Aciklama: "Elvoras'ın haritaları, bölge bekçileri ve yaratıkları."},
		"hikaye":      {Baslik: "Hikâye", Aciklama: "Kül Ejderi uyanıyor, Güneş Mührü sekiz parça. Elvoras'ın hikâyesi."},
		"destek":      {Baslik: "Destek", Aciklama: "Sık sorulan sorular ve destek talebi."},
		"kurallar":    {Baslik: "Oyun kuralları", Aciklama: "Elvoras Online'ın oyun kuralları, cezaları ve itiraz yolu."},
		"gizlilik":    {Baslik: "Gizlilik ve kişisel veriler", Aciklama: "Elvoras Online hangi bilgileri saklar, neden saklar, nasıl silinir."},
		"hesap-silme": {Baslik: "Hesabını silme", Aciklama: "Elvoras Online hesabını ve verilerini nasıl silersin, neler silinir, neler kalır."},
	} {
		mux.HandleFunc("GET /"+yol, w.herkese(func(i *webIstek) {
			s.V = w.veri()
			w.goster(i, yol, 200, s)
		}))
	}
}

func (w *web) anaSayfa(i *webIstek) {
	ctx := i.r.Context()
	haber, err := w.store.ListNews(ctx, 0, false, 3, 0)
	if err != nil {
		w.log.Error("haberler okunamadı", "hata", err)
	}
	enler, _ := w.siralamaOku(ctx, store.RankLevel)
	son, var_ := apk.Latest(w.cfg.Login.UpdateDir)
	v := w.veri()
	w.goster(i, "ana", 200, sayfa{Aciklama: "Elvoras Online, Android için Türkçe bir MMORPG. İki halk, dört sınıf, klan ve kale savaşları.", V: map[string]any{
		"Haberler": haber, "Veri": v, "Sirada": v.Siradakiler(time.Now(), 3), "Enler": enler[:min(5, len(enler))],
		"Apk": son, "ApkVar": var_, "Acik": w.acikMi()}})
}

func (w *web) haberler(i *webIstek) {
	tur, _ := strconv.Atoi(i.r.URL.Query().Get("tur"))
	s, _ := strconv.Atoi(i.r.URL.Query().Get("s"))
	s = min(max(s, 0), 1000)
	if haberTurleri[int16(tur)] == "" {
		tur = 0
	}
	l, err := w.store.ListNews(i.r.Context(), int16(tur), false, haberSayfada+1, s*haberSayfada)
	if err != nil {
		w.bozuk(i, "haberler okunamadı", err)
		return
	}
	sonraki := len(l) > haberSayfada
	w.goster(i, "haberler", 200, sayfa{Baslik: "Haberler", Aciklama: "Elvoras Online'dan duyurular, etkinlikler ve güncelleme notları.",
		V: map[string]any{"Haberler": l[:min(len(l), haberSayfada)], "Tur": int16(tur), "S": s, "Sonraki": sonraki, "Turler": []int16{1, 2, 3}}})
}

func (w *web) haber(i *webIstek) {
	n, err := w.store.NewsByID(i.r.Context(), i.no("no"))
	if err == nil && (n.Hidden || n.PublishedAt.After(time.Now())) && (i.kul == nil || !i.kul.Yonetici()) {
		err = store.ErrNotFound
	}
	if err != nil {
		w.bozuk(i, "haber okunamadı", err)
		return
	}
	obur, _ := w.store.ListNews(i.r.Context(), 0, false, 4, 0)
	var diger []store.News
	for _, x := range obur {
		if x.ID != n.ID && len(diger) < 3 {
			diger = append(diger, x)
		}
	}
	w.goster(i, "haber", 200, sayfa{Baslik: n.Title, Aciklama: n.Summary, Resim: n.Image, V: map[string]any{"H": n, "Diger": diger}})
}

func (w *web) indirSayfasi(i *webIstek) {
	son, ok := apk.Latest(w.cfg.Login.UpdateDir)
	w.goster(i, "indir", 200, sayfa{Baslik: "Oyunu indir", Aciklama: "Elvoras Online'ı Android telefonuna kur.", V: map[string]any{"Apk": son, "ApkVar": ok}})
}

// ---- Sıralama ----

type siraCache struct {
	mu    sync.Mutex
	zaman map[string]time.Time
	satir map[string][]store.RankRow
	klan  []store.ClanRank
}

// siralamaOku, sıralamayı en çok dakikada bir veritabanından okur: site ne kadar çok açılırsa açılsın yük aynı kalır.
func (w *web) siralamaOku(ctx context.Context, tur string) ([]store.RankRow, []store.ClanRank) {
	c := &w.sira
	c.mu.Lock()
	defer c.mu.Unlock()
	if c.zaman == nil {
		c.zaman, c.satir = map[string]time.Time{}, map[string][]store.RankRow{}
	}
	now := time.Now()
	if now.Sub(c.zaman[tur]) >= siraOmur {
		var err error
		if tur == "klan" {
			var k []store.ClanRank
			if k, err = w.store.ClanRanking(ctx, siraUzunluk); err == nil {
				c.klan = k
			}
		} else {
			haric := make([]string, 0, len(w.GMNames))
			for _, g := range w.GMNames {
				haric = append(haric, strings.ToLower(g))
			}
			var l []store.RankRow
			if l, err = w.store.Ranking(ctx, tur, game.PvPWeek(now), haric, siraUzunluk); err == nil {
				c.satir[tur] = l
			}
		}
		if err != nil {
			w.log.Error("sıralama okunamadı", "tur", tur, "hata", err)
		}
		c.zaman[tur] = now
	}
	return c.satir[tur], c.klan
}

func (w *web) siralama(i *webIstek) {
	tur := i.r.URL.Query().Get("tur")
	switch tur {
	case store.RankLevel, store.RankPvPWeek, store.RankPvPAll, "klan":
	default:
		tur = store.RankLevel
	}
	l, k := w.siralamaOku(i.r.Context(), tur)
	w.goster(i, "siralama", 200, sayfa{Baslik: "Sıralama", Aciklama: "Seviye, PvP ve klan sıralamaları.",
		V: map[string]any{"Tur": tur, "Satirlar": l, "Klanlar": k}})
}

// ---- Sunucu durumu ----

type durumCache struct {
	mu    sync.Mutex
	zaman time.Time
	acik  bool
}

// acikMi: oyun sunucusu bağlantı kabul ediyor mu.
func (w *web) acikMi() bool {
	d := &w.durum
	d.mu.Lock()
	defer d.mu.Unlock()
	if time.Since(d.zaman) > durumOmur {
		_, port, _ := net.SplitHostPort(w.cfg.Game.Listen)
		c, err := net.DialTimeout("tcp", net.JoinHostPort("127.0.0.1", port), time.Second)
		if d.acik = err == nil; d.acik {
			c.Close()
		}
		d.zaman = time.Now()
	}
	return d.acik
}

// takvim: haftanın her günü yapılan etkinlikler, saat sırasıyla.
type takvimGun struct {
	Ad    string
	Bugun bool
	Olay  []takvimOlay
}

type takvimOlay struct{ Saat, Ad string }

func (w *web) takvim() []takvimGun {
	bugun := time.Now().In(istanbul).Weekday()
	var out []takvimGun
	for _, g := range gunAdlari {
		t := takvimGun{Ad: g.ad, Bugun: g.gun == bugun}
		for sa := range 24 { // gece yarısından sonrakiler o günün başındadır
			for _, e := range w.veri().Etkinlikler {
				if len(e.olay.Days) > 0 && !e.olay.Days[g.gun] {
					continue
				}
				for _, s := range e.olay.Times {
					if s[0] == sa {
						t.Olay = append(t.Olay, takvimOlay{fmt.Sprintf("%02d.%02d", s[0], s[1]), e.Ad})
					}
				}
			}
			if du := w.veri().Duello; du != nil {
				for _, o := range du.Takvim {
					if o.gun == g.gun && o.saat.H == sa {
						t.Olay = append(t.Olay, takvimOlay{saatYazi(o.saat), o.ad})
					}
				}
			}
		}
		out = append(out, t)
	}
	return out
}

func harfSay(s string) int { return utf8.RuneCountInString(s) }
