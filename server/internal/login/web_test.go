package login

import (
	"context"
	"io"
	"log/slog"
	"net/http"
	"net/http/cookiejar"
	"net/http/httptest"
	"net/url"
	"os"
	"regexp"
	"slices"
	"strings"
	"testing"
	"time"

	"mmo/internal/config"
	"mmo/internal/db"
	"mmo/internal/gamedata"
	"mmo/internal/session"
	"mmo/internal/store"
)

func TestIstemci(t *testing.T) {
	for _, x := range []struct {
		uzak, xff, ssl string
		ip             string
		guvenli        bool
	}{
		{"203.0.113.5:4000", "", "", "203.0.113.5", false},
		{"203.0.113.5:4000", "198.51.100.1", "x", "203.0.113.5", false}, // dışarıdan gelenin başlığına inanılmaz
		{"127.0.0.1:4000", "", "", "127.0.0.1", true},
		{"127.0.0.1:4000", "198.51.100.1:5512", "2048|256", "198.51.100.1", true},
		{"127.0.0.1:4000", "10.9.9.9, 198.51.100.1:5512", "", "198.51.100.1", false}, // ziyaretçinin uydurduğu baştadır
		{"127.0.0.1:4000", "saçma", "x", "127.0.0.1", true},
	} {
		r := httptest.NewRequest("GET", "/", nil)
		r.RemoteAddr = x.uzak
		if x.xff != "" {
			r.Header.Set("X-Forwarded-For", x.xff)
		}
		if x.ssl != "" {
			r.Header.Set("X-ARR-SSL", x.ssl)
		}
		if ip, g := istemci(r); ip != x.ip || g != x.guvenli {
			t.Errorf("%+v → %s %v", x, ip, g)
		}
	}
}

func TestDuzYazi(t *testing.T) {
	got := string(duzYazi("a <b>\nb\n\n## C&\n- 1\n- 2\nson"))
	if want := "<p>a &lt;b&gt;<br>b</p><h2>C&amp;</h2><ul><li>1</li><li>2</li></ul><p>son</p>"; got != want {
		t.Errorf("\n%s\n%s", got, want)
	}
	for in, want := range map[string]string{"/talep/3": "/talep/3", "//kotu.com": "/hesabim", "https://kotu.com": "/hesabim", "/\\kotu.com": "/hesabim", "": "/hesabim"} {
		if got := donusYolu(in); got != want {
			t.Errorf("donusYolu(%q) = %q", in, got)
		}
	}
	if binlik(1234567) != "1.234.567" || binlik(999) != "999" || binlik(-1000) != "-1.000" {
		t.Error("binlik")
	}
}

func TestSiradakiler(t *testing.T) {
	v, err := siteVerisi("../../data")
	if err != nil {
		t.Fatal(err)
	}
	if len(v.Siniflar) != 4 || len(v.Haritalar) != 5 || len(v.Bosslar) == 0 || len(v.Bolumler) == 0 {
		t.Fatalf("site verisi eksik: %d sınıf %d harita %d boss %d bölüm", len(v.Siniflar), len(v.Haritalar), len(v.Bosslar), len(v.Bolumler))
	}
	for _, s := range v.Siniflar {
		if s.Uzun == "" || !resimVar(s.Insan) || !resimVar(s.Elf) {
			t.Errorf("%s: tanıtım yazısı ya da resmi yok", s.Kod)
		}
	}
	for _, h := range append(v.Haritalar, v.Savas...) {
		if !resimVar(h.Resim) {
			t.Errorf("%s: resim yok", h.Kod)
		}
	}
	for _, e := range v.Etkinlikler {
		if !resimVar(e.Resim) {
			t.Errorf("%s: resim yok (etkinlikResim)", e.Kod)
		}
	}
	z := v.Zindan
	if z == nil || len(z.Odalar) == 0 || !z.Odalar[len(z.Odalar)-1].Boss || len(z.Silahlar) != 5 || len(z.Takilar) == 0 || len(z.Kolye) != 1 || len(z.Parsomenler) == 0 || len(v.Kutular) != 3 {
		t.Fatalf("zindan sayfasının verisi eksik: %+v", z)
	}
	for _, y := range append([]siteYaratik{z.Kral}, z.Yaratiklar...) {
		if y.Resim == "" || y.Yazi == "" {
			t.Errorf("zindan: %s için resim (y_<kod>.webp) ya da not yok", y.Ad)
		}
	}
	for _, g := range slices.Concat(z.Silahlar, z.Takilar, z.Kolye) {
		if g.Resim == "" || len(g.Bonus) == 0 || g.Tur == "" || g.Sart == "" {
			t.Errorf("zindan eşyası eksik (resim e_<kod>.webp, bonus, tür, şart): %+v", g)
		}
	}
	k := v.Kule
	if k == nil || len(k.Bolumler) != 10 || len(k.Aileler) != 3 || len(k.Sandik) == 0 || len(k.Rekor) == 0 || len(k.Derece) != 3 {
		t.Fatalf("kule sayfasının verisi eksik: %+v", k)
	}
	n := 0
	for _, a := range k.Aileler {
		n += len(a.Lutuflar)
		for _, l := range a.Lutuflar {
			if strings.Contains(l.Yazi, "{") {
				t.Errorf("lütuf yazısı eksik: %+v", l)
			}
		}
	}
	if n != k.Lutuf {
		t.Errorf("%d lütuftan %d'i sayfada (lutufAileleri)", k.Lutuf, n)
	}
	for _, b := range k.Bolumler {
		if b.Bekci.Resim == "" || b.Kim == "" {
			t.Errorf("kule kuşağı eksik: %+v", b)
		}
	}
	for _, r := range []string{"harita_kule", "kule_bekci"} {
		if !resimVar(r) {
			t.Errorf("%s.webp yok", r)
		}
	}
	if h := v.Hazine; h == nil || len(h.Yerler) != 5 || h.Sandik == "" || h.KadimSandi == "" || !resimVar("hazine_sandik") {
		t.Errorf("hazine bölümünün verisi ya da resmi eksik: %+v", h)
	}
	for _, k := range v.Kutular {
		if k.Resim == "" || len(k.Icerik) < 2 {
			t.Errorf("kutu eksik: %+v", k)
		}
	}
	if u := v.Duello; u == nil || u.Kayit != "Pazartesi 00.00 - Salı 18.00" || u.Turlar != "Salı, Çarşamba, Perşembe, Cuma akşamları, ilk maç 19.00" ||
		u.Galibiyet == "" || !strings.HasPrefix(u.Sira, "Birinciye 5 ") || len(u.Takvim) != 8 || !resimVar("harita_arena") {
		t.Errorf("düello bölümü eksik ya da yanlış: %+v", u)
	}
	// 27 Aralık 2026 Pazar 22.10: Kale Savaşı sürüyor.
	l := v.Siradakiler(time.Date(2026, 12, 27, 22, 10, 0, 0, istanbul), 9)
	if len(l) != len(v.Etkinlikler) || l[0].Kod != "kale_savasi" || !l[0].Suruyor || l[1].Suruyor {
		t.Errorf("sıra yanlış: %+v", l)
	}
}

func TestSiteEsyalari(t *testing.T) {
	d, err := gamedata.Load("../../data")
	if err != nil {
		t.Fatal(err)
	}
	v, err := siteVerisi("../../data")
	if err != nil {
		t.Fatal(err)
	}
	l, n := v.Esyalar("", "", "")
	if n != len(d.ItemOrder) {
		t.Errorf("sayfada %d eşya var, oyunda %d (yeni tür esyaGruplari'na yazılmalı)", n, len(d.ItemOrder))
	}
	for _, g := range l {
		for _, e := range g.Esyalar {
			if e.Resim == "" {
				t.Errorf("%s: resim/e_%s.webp yok (tools/site/resimler.py)", e.Ad, e.Kod)
			}
			if len(e.Ozellikler)+len(e.Notlar) == 0 && g.Kod != "parsomen" {
				t.Errorf("%s: özelliği yazmıyor", e.Ad)
			}
		}
	}
	// Açıklama gerçek kaynakla çelişmesin: taştan da çıkan eşya "sadece kutudan" demez.
	for kod, l := range esyaKaynaklari(d) {
		if a := d.Items[kod].Aciklama; strings.Contains(a, "Sadece") && slices.Contains(l, "Jungle Taşları") != strings.Contains(a, "Jungle Taşları") {
			t.Errorf("%s: açıklaması (%s) kaynağıyla uyuşmuyor: %v", kod, a, l)
		}
	}
	if _, n := v.Esyalar("yuzuk", "", "YUZUK"); n == 0 {
		t.Error("arama Türkçe harfe takılıyor")
	}
	yay, _ := v.Esyalar("silah", "cevik", "Twigbow")
	if len(yay) != 1 || len(yay[0].Esyalar) != 1 || !slices.Contains(yay[0].Esyalar[0].Ozellikler, "Saldırı +6") || !slices.Contains(yay[0].Esyalar[0].Nereden, "Tüccar") {
		t.Errorf("Twigbow yanlış: %+v", yay)
	}
	// Twigbow tabanı 6, +10'da %120 artar: 13,2 → 13. Takı birleşir: unique +3'e, nadir +2'ye kadar; dükkân takısı artmaz.
	if y := yay[0].Esyalar[0]; len(y.Artilar) != 10 || len(y.Artan) != 1 || y.Artan[0].Ad != "Saldırı" || y.Artan[0].Degerler[9] != "13" {
		t.Errorf("Twigbow artıları yanlış: %v %+v", y.Artilar, y.Artan)
	}
	for _, g := range l {
		for _, e := range g.Esyalar {
			it, want := d.Items[e.Kod], 0
			switch {
			case d.Upgradable(it):
				want = d.Upgrade.EnYuksek
			case it.IsAccessory():
				want = d.MergeMax(it)
			}
			if len(e.Artilar) != want {
				t.Errorf("%s: %d artı yazıyor, %d olmalı", e.Kod, len(e.Artilar), want)
			}
		}
	}
	if l, _ := v.Esyalar("silah", "buyucu", "Twigbow"); len(l) != 0 {
		t.Error("yay büyücünün listesinde olmamalı")
	}
}

// Alan adı sunucuya bağlanmadan kimse oraya gönderilmez; vekilden gelen ilk https ziyareti yönlendirmeyi açar.
func TestAlanAdiBaglanincaAcilir(t *testing.T) {
	cfg := config.Default()
	cfg.Game.DataDir = "../../data"
	h := NewServer(cfg, nil, nil, slog.New(slog.DiscardHandler)).webHandler()
	iste := func(yol, uzak, xff, ssl string) *httptest.ResponseRecorder {
		r := httptest.NewRequest("GET", yol, nil)
		r.RemoteAddr = uzak
		if xff != "" {
			r.Header.Set("X-Forwarded-For", xff)
		}
		if ssl != "" {
			r.Header.Set("X-ARR-SSL", ssl)
		}
		w := httptest.NewRecorder()
		h.ServeHTTP(w, r)
		return w
	}
	const disari = "203.0.113.5:4000"
	kapali := func(ne string) {
		t.Helper()
		if w := iste("/giris", disari, "", ""); w.Code != http.StatusForbidden || strings.Contains(w.Body.String(), "//elvorasonline.com") {
			t.Errorf("%s: /giris %d, adres bağlanmadan yönlendirmemeli", ne, w.Code)
		}
	}
	kapali("başta")
	iste("/kurallar", disari, "198.51.100.1", "x") // dışarıdan gelen başlığa inanılmaz
	iste("/kurallar", "127.0.0.1:4000", "198.51.100.1:5512", "")
	kapali("uydurma ve http ziyaretinden sonra")
	if w := iste("/kurallar", "127.0.0.1:4000", "198.51.100.1:5512", "2048|256"); w.Code != 200 || !strings.Contains(w.Body.String(), `rel="canonical" href="https://elvorasonline.com/kurallar"`) {
		t.Errorf("https ziyareti: %d", w.Code)
	}
	if w := iste("/giris", disari, "", ""); w.Code != http.StatusSeeOther || w.Header().Get("Location") != "https://elvorasonline.com/giris" {
		t.Errorf("bağlandıktan sonra /giris: %d %s", w.Code, w.Header().Get("Location"))
	}
	if w := iste("/kurallar", disari, "", ""); w.Code != 200 {
		t.Errorf("eski adres çalışmaya devam etmeli: %d", w.Code)
	}
	b := iste("/gizlilik", disari, "", "").Body.String()
	if !strings.Contains(b, "<p>Elvoras Game</p>") || !strings.Contains(b, `href="mailto:info@elvorasonline.com"`) {
		t.Error("gizlilik sayfasında veri sorumlusu ve e-posta yazmalı; posta adresi verilmedi, satırı görünmemeli")
	}
}

type webDeneme struct {
	t    *testing.T
	cl   *http.Client
	base string
}

func (d *webDeneme) git(yol string) (int, string) {
	d.t.Helper()
	r, err := d.cl.Get(d.base + yol)
	if err != nil {
		d.t.Fatal(err)
	}
	return d.oku(r)
}

func (d *webDeneme) oku(r *http.Response) (int, string) {
	defer r.Body.Close()
	b, _ := io.ReadAll(r.Body)
	return r.StatusCode, string(b)
}

func (d *webDeneme) yolla(yol string, v ...string) (int, string) {
	d.t.Helper()
	f := url.Values{}
	for i := 0; i < len(v); i += 2 {
		f.Set(v[i], v[i+1])
	}
	r, err := d.cl.PostForm(d.base+yol, f)
	if err != nil {
		d.t.Fatal(err)
	}
	return d.oku(r)
}

// Sitenin baştan sona yolu: sayfalar, üyelik, talep, ekip yetkileri, silme (MMO_TEST_DB ve MMO_TEST_REDIS ister).
func TestWebAkis(t *testing.T) {
	dburl, rds := os.Getenv("MMO_TEST_DB"), os.Getenv("MMO_TEST_REDIS")
	if dburl == "" || rds == "" {
		t.Skip("MMO_TEST_DB / MMO_TEST_REDIS yok")
	}
	ctx := context.Background()
	pool, err := db.Open(ctx, dburl, 10)
	if err != nil {
		t.Fatal(err)
	}
	defer pool.Close()
	if err := db.Migrate(ctx, pool); err != nil {
		t.Fatal(err)
	}
	ss, err := session.Open(ctx, rds, "", 0)
	if err != nil {
		t.Fatal(err)
	}
	defer ss.Close()
	cfg := config.Default()
	cfg.Login.UpdateDir, cfg.Login.MaxRegistrationsPerHour, cfg.Game.DataDir = t.TempDir(), 0, "../../data"
	st := store.New(pool)
	s := NewServer(cfg, st, ss, slog.New(slog.DiscardHandler))
	n := time.Now().UnixNano() % 1_000_000_000
	gm, oyuncu, hedef := "Gw"+harf(n), "Oa"+harf(n), "Hb"+harf(n)
	s.GMNames = []string{gm}
	srv := httptest.NewServer(s.updateHandler())
	defer srv.Close()
	kisi := func() *webDeneme {
		j, _ := cookiejar.New(nil)
		return &webDeneme{t, &http.Client{Jar: j, Timeout: 10 * time.Second}, srv.URL}
	}
	uye := func(ad, karakter string) (*webDeneme, int64) {
		d := kisi()
		if k, b := d.yolla("/kayit", "kullanici", ad, "sifre", "uzun-Sifre1", "sifre2", "uzun-Sifre1", "kurallar", "on"); k != 200 || !strings.Contains(b, "Çıkış yap") {
			t.Fatalf("%s kayıt olamadı: %d", ad, k)
		}
		a, err := st.AccountByUsername(ctx, ad)
		if err != nil {
			t.Fatal(err)
		}
		if _, err := pool.Exec(ctx, `INSERT INTO characters (account_id, name, class, faction, level, map_id, pos_x, pos_z) VALUES ($1,$2,1,1,10,1,0,0)`, a.ID, karakter); err != nil {
			t.Fatal(err)
		}
		return d, a.ID
	}

	z := kisi()
	for _, y := range []string{"/", "/haberler", "/haberler?tur=2&s=1", "/haber/1", "/siniflar", "/dunya", "/esyalar", "/esyalar?tur=silah&sinif=cevik&ara=bow", "/zindan", "/kule", "/hikaye", "/etkinlikler", "/siralama", "/siralama?tur=pvp",
		"/siralama?tur=pvp-toplam", "/siralama?tur=klan", "/indir", "/destek", "/kurallar", "/gizlilik", "/hesap-silme", "/giris", "/kayit", "/sifre"} {
		if k, b := z.git(y); k != 200 || !strings.HasSuffix(b, "</html>") {
			t.Errorf("%s: %d", y, k)
		}
	}
	for _, y := range []string{"/yok", "/haber/999999", "/site/sablon/ana.html", "/site/../web.go"} {
		if k, _ := z.git(y); k != 404 {
			t.Errorf("%s: %d, 404 olmalı", y, k)
		}
	}
	// Sayfalardaki bütün resim, stil ve sayfa bağlantıları açılır.
	bak := map[string]bool{}
	bag := regexp.MustCompile(`(?:src|href)="(/[^"#]*)`)
	for _, y := range []string{"/", "/dunya", "/zindan", "/kule", "/siniflar", "/hikaye", "/etkinlikler", "/destek"} {
		_, b := z.git(y)
		for _, m := range bag.FindAllStringSubmatch(b, -1) {
			bak[strings.ReplaceAll(m[1], "&amp;", "&")] = true
		}
	}
	for y := range bak {
		if k, _ := z.git(y); k != 200 {
			t.Errorf("kırık bağlantı %s: %d", y, k)
		}
	}
	// Şifresiz bağlantıda şifre sorulmaz.
	r, _ := http.NewRequest("GET", srv.URL+"/giris", nil)
	r.Header.Set("X-Forwarded-For", "198.51.100.7:99")
	if rs, err := z.cl.Do(r); err != nil || rs.StatusCode != 403 {
		t.Errorf("http'de giriş açıldı: %v %v", rs, err)
	}

	a, aID := uye(strings.ToLower(oyuncu), oyuncu)
	b, bID := uye(strings.ToLower(hedef), hedef)
	g, _ := uye(strings.ToLower(gm), gm)

	// Başka siteden yollanan form işlemez.
	r, _ = http.NewRequest("POST", srv.URL+"/hesabim/vazgec", nil)
	r.Header.Set("Sec-Fetch-Site", "cross-site")
	if rs, err := a.cl.Do(r); err != nil || rs.StatusCode != 403 {
		t.Errorf("başka siteden form geçti: %v %v", rs, err)
	}

	if k, x := a.yolla("/talepler", "konu", "2", "oyuncu", oyuncu, "yazi", "kendimi şikâyet ediyorum"); k != 422 || !strings.Contains(x, "Kendi karakterini") {
		t.Errorf("kendini şikâyet: %d", k)
	}
	_, x := a.yolla("/talepler", "konu", "2", "oyuncu", strings.ToUpper(hedef), "yazi", "<script>hile</script> yapıyor")
	m := regexp.MustCompile(`<h1>#(\d+)`).FindStringSubmatch(x)
	if m == nil || strings.Contains(x, "<script>hile") {
		t.Fatal("talep açılmadı ya da yazı süzülmedi")
	}
	no := m[1]
	if k, _ := b.git("/talep/" + no); k != 404 {
		t.Errorf("başkasının talebi açıldı: %d", k)
	}
	if _, x := b.yolla("/talep/"+no, "yazi", "ben de yazayım"); strings.Contains(x, "ben de yazayım") {
		t.Error("başkasının talebine yazıldı")
	}
	for _, y := range []string{"/ekip", "/ekip/talep/" + no, "/ekip/oyuncu", "/ekip/haberler", "/ekip/haber/0", "/ekip/uyeler"} {
		if k, _ := a.git(y); k != 404 {
			t.Errorf("oyuncu %s sayfasını açtı: %d", y, k)
		}
		if k, _ := g.git(y); k != 200 {
			t.Errorf("yönetici %s sayfasını açamadı: %d", y, k)
		}
	}
	for y, v := range map[string][]string{"/ekip/uyeler": {"kullanici", oyuncu, "is", "ekle"}, "/ekip/talep/" + no: {"yazi", "sahte cevap"},
		"/ekip/oyuncu": {"ad", hedef, "tur", "ban", "sure", "1y", "sebep", "sahte ceza"}, "/ekip/haber/0": {"tur", "1", "baslik", "sahte haber", "ozet", "sahte özet yazısı", "govde", "sahte gövde"}} {
		if k, _ := a.yolla(y, v...); k != 404 {
			t.Errorf("oyuncu %s formunu yolladı: %d", y, k)
		}
	}

	isler := func() (n int) {
		if err := pool.QueryRow(ctx, `SELECT count(*) FROM panel_jobs WHERE (payload->>'hesap')::bigint IN ($1, $2)`, aID, bID).Scan(&n); err != nil {
			t.Fatal(err)
		}
		return n
	}
	if _, x := g.yolla("/ekip/talep/"+no, "yazi", "bakıyoruz", "is", "cevap"); !strings.Contains(x, "Cevaplandı") || isler() != 1 {
		t.Errorf("cevap yazılmadı ya da posta işi yok: %d", isler())
	}
	if _, x := a.git("/talep/" + no); !strings.Contains(x, "bakıyoruz") || strings.Contains(x, gm) {
		t.Error("oyuncu cevabı görmeli, yetkilinin adını görmemeli")
	}

	// Destek üyesi: susturur ama hesap kapatamaz, yöneticiye dokunamaz.
	g.yolla("/ekip/uyeler", "kullanici", hedef, "is", "ekle")
	ceza := func(d *webDeneme, ad, tur, sure string) string {
		_, x := d.yolla("/ekip/oyuncu", "ad", ad, "tur", tur, "sure", sure, "sebep", "deneme sebebi")
		return x
	}
	for _, c := range [][3]string{{oyuncu, "ban", "7g"}, {oyuncu, "banac", ""}, {oyuncu, "sustur", "30g"}, {gm, "sustur", "1s"}, {hedef, "konustur", ""}} {
		if ceza(b, c[0], c[1], c[2]); isler() != 1 {
			t.Fatalf("destek yapmamalıydı: %v", c)
		}
	}
	if ceza(b, oyuncu, "sustur", "7g"); isler() != 2 {
		t.Error("destek 7 gün susturabilmeli")
	}
	if ceza(g, gm, "ban", "7g"); isler() != 2 {
		t.Error("yönetici kendini kapattı")
	}
	if ceza(g, hedef, "ban", "7g"); isler() != 3 {
		t.Error("yönetici hesap kapatabilmeli")
	}
	// Hesabı kapatılan destek üyesinin panel yetkisi durur, ceza bitince döner.
	for _, c := range []struct {
		bitis string
		kod   int
	}{{"now() + interval '1 day'", 404}, {"now() - interval '1 day'", 200}} {
		if _, err := pool.Exec(ctx, `UPDATE accounts SET banned_until = `+c.bitis+` WHERE id = $1`, bID); err != nil {
			t.Fatal(err)
		}
		if k, _ := b.git("/ekip"); k != c.kod {
			t.Errorf("kapalı destek hesabı (bitiş %s): panel %d, %d olmalı", c.bitis, k, c.kod)
		}
	}
	if g.yolla("/ekip/talep/"+no, "yazi", "sonuçlandı", "is", "kapat"); true {
		if _, x := a.yolla("/talep/"+no, "yazi", "hâlâ sürüyor"); !strings.Contains(x, "kapan") || strings.Contains(x, `satirli">hâlâ`) {
			t.Error("kapanan talebe yazıldı")
		}
	}

	// Kapalı hesap girer, itiraz eder.
	if _, err := pool.Exec(ctx, `UPDATE accounts SET banned_until = now() + interval '1 day', ban_reason = 'hile' WHERE id = $1`, aID); err != nil {
		t.Fatal(err)
	}
	a2 := kisi()
	if _, x := a2.yolla("/giris", "kullanici", oyuncu, "sifre", "uzun-Sifre1"); !strings.Contains(x, "tarihine kadar kapalı") {
		t.Error("kapalı hesap siteye girebilmeli")
	}
	if _, x := a2.yolla("/talepler", "konu", "11", "yazi", "itiraz ediyorum, ben yapmadım"); !strings.Contains(x, "Cezaya itiraz") {
		t.Error("itiraz yazılamadı")
	}
	// Şifre değişince öbür oturum düşer, değiştiren kalır.
	a2.yolla("/hesabim/sifre", "eski", "uzun-Sifre1", "yeni", "yeni-Sifre22", "yeni2", "yeni-Sifre22")
	if _, x := a.git("/hesabim"); strings.Contains(x, "Çıkış yap") {
		t.Error("eski oturum düşmedi")
	}
	if _, x := a2.git("/hesabim"); !strings.Contains(x, "Çıkış yap") {
		t.Error("şifreyi değiştirenin oturumu düştü")
	}
	// Silme: yanlış şifreyle olmaz; siteye girmek silmeyi iptal etmez, "vazgeç" eder.
	bekleyen := func() (v bool) {
		_ = pool.QueryRow(ctx, `SELECT delete_at IS NOT NULL FROM accounts WHERE id = $1`, aID).Scan(&v)
		return v
	}
	if a2.yolla("/hesabim/sil", "sifre", "yanlis-Sifre", "onay", "1"); bekleyen() {
		t.Error("yanlış şifreyle silindi")
	}
	if a2.yolla("/hesabim/sil", "sifre", "yeni-Sifre22", "onay", "1"); !bekleyen() {
		t.Error("silme isteği yazılmadı")
	}
	a3 := kisi()
	if a3.yolla("/giris", "kullanici", oyuncu, "sifre", "yeni-Sifre22"); !bekleyen() {
		t.Error("siteye giriş silmeyi iptal etmemeli")
	}
	if a3.yolla("/hesabim/vazgec"); bekleyen() {
		t.Error("vazgeçilemedi")
	}
	a3.yolla("/cikis")
	if _, x := a3.git("/hesabim"); strings.Contains(x, "Çıkış yap") {
		t.Error("çıkış yapılmadı")
	}

	// Süresi dolan hesapta kullanıcı adı destek kayıtlarında da kalmaz.
	if _, err := pool.Exec(ctx, `UPDATE accounts SET delete_at = now() - interval '1 minute' WHERE id = $1`, aID); err != nil {
		t.Fatal(err)
	}
	if _, err := st.PurgeAccounts(ctx); err != nil {
		t.Fatal(err)
	}
	var kalan int
	if err := pool.QueryRow(ctx, `SELECT (SELECT count(*) FROM reports WHERE lower(reporter_name) = $1 AND reporter_id = 0) +
		(SELECT count(*) FROM report_messages WHERE author = $1)`, strings.ToLower(oyuncu)).Scan(&kalan); err != nil || kalan != 0 {
		t.Errorf("silinen hesabın adı %d kayıtta kaldı (%v)", kalan, err)
	}
	_, _ = pool.Exec(ctx, `DELETE FROM panel_jobs WHERE (payload->>'hesap')::bigint IN ($1, $2)`, aID, bID)
}

func TestEtkinlikOdulu(t *testing.T) {
	v, err := siteVerisi("../../data")
	if err != nil {
		t.Fatal(err)
	}
	for _, e := range v.Etkinlikler {
		if e.Odul == "" {
			t.Errorf("%s: ödül yazısı boş", e.Kod)
		}
		t.Log(e.Ad, "→", e.Odul)
	}
}
