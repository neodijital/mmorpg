package magaza

import (
	"context"
	"crypto"
	"crypto/rand"
	"crypto/rsa"
	"crypto/sha256"
	"crypto/x509"
	"encoding/base64"
	"encoding/json"
	"encoding/pem"
	"errors"
	"fmt"
	"io"
	"log/slog"
	"net/http"
	"net/http/httptest"
	"os"
	"path/filepath"
	"strings"
	"sync"
	"testing"
	"time"

	"mmo/internal/db"
	"mmo/internal/gamedata"
	"mmo/internal/store"
)

// sahteGoogle: Google'ın giriş ve satın alma adreslerini taklit eder.
type sahteGoogle struct {
	t         *testing.T
	key       *rsa.PrivateKey
	mu        sync.Mutex
	purchases map[string]map[string]any // ödeme anahtarı → cevap
	consumed  map[string]int
	voids     []map[string]any
	failNext  int // sıradaki bu kadar "consume" 500 döner
	logins    int
}

func (s *sahteGoogle) ServeHTTP(w http.ResponseWriter, r *http.Request) {
	s.mu.Lock()
	defer s.mu.Unlock()
	if r.URL.Path == "/token" {
		parts := strings.Split(r.FormValue("assertion"), ".")
		if len(parts) != 3 {
			http.Error(w, "jwt", 400)
			return
		}
		sig, _ := base64.RawURLEncoding.DecodeString(parts[2])
		sum := sha256.Sum256([]byte(parts[0] + "." + parts[1]))
		if err := rsa.VerifyPKCS1v15(&s.key.PublicKey, crypto.SHA256, sum[:], sig); err != nil {
			s.t.Errorf("imza yanlış: %v", err)
		}
		s.logins++
		fmt.Fprint(w, `{"access_token":"anahtar","expires_in":3600}`)
		return
	}
	if r.Header.Get("Authorization") != "Bearer anahtar" {
		http.Error(w, "yetki", 401)
		return
	}
	path, ok := strings.CutPrefix(r.URL.Path, "/androidpublisher/v3/applications/com.deneme/purchases/")
	if !ok {
		http.Error(w, "adres", 404)
		return
	}
	if tok, ok := strings.CutPrefix(path, "productsv2/tokens/"); ok {
		p := s.purchases[tok]
		if p == nil {
			http.Error(w, "yok", 404)
			return
		}
		_ = json.NewEncoder(w).Encode(p)
		return
	}
	if path == "voidedpurchases" { // sayfa sayfa: her sayfada bir iade
		i := 0
		fmt.Sscan(r.URL.Query().Get("token"), &i)
		out := map[string]any{}
		if i < len(s.voids) {
			out["voidedPurchases"] = s.voids[i : i+1]
		}
		if i+1 < len(s.voids) {
			out["tokenPagination"] = map[string]any{"nextPageToken": fmt.Sprint(i + 1)}
		}
		_ = json.NewEncoder(w).Encode(out)
		return
	}
	if rest, ok := strings.CutSuffix(path, ":consume"); ok && r.Method == http.MethodPost {
		if s.failNext > 0 {
			s.failNext--
			http.Error(w, "arıza", 500)
			return
		}
		s.consumed[rest]++
		return
	}
	http.Error(w, "adres", 404)
}

func odeme(state, product, account string, qty int) map[string]any {
	return map[string]any{"orderId": "GPA.1", "regionCode": "TR", "obfuscatedExternalAccountId": account,
		"purchaseStateContext": map[string]any{"purchaseState": state},
		"testPurchaseContext":  map[string]any{"fopType": "TEST"},
		"productLineItem": []any{map[string]any{"productId": product, "productOfferDetails": map[string]any{
			"quantity": qty, "consumptionState": "CONSUMPTION_STATE_YET_TO_BE_CONSUMED"}}}}
}

func yeniGoogle(t *testing.T) (*sahteGoogle, *Google) {
	key, err := rsa.GenerateKey(rand.Reader, 2048)
	if err != nil {
		t.Fatal(err)
	}
	s := &sahteGoogle{t: t, key: key, purchases: map[string]map[string]any{}, consumed: map[string]int{}}
	srv := httptest.NewServer(s)
	t.Cleanup(srv.Close)
	der, err := x509.MarshalPKCS8PrivateKey(key)
	if err != nil {
		t.Fatal(err)
	}
	js, _ := json.Marshal(map[string]string{"client_email": "a@b", "token_uri": srv.URL + "/token",
		"private_key": string(pem.EncodeToMemory(&pem.Block{Type: "PRIVATE KEY", Bytes: der}))})
	file := filepath.Join(t.TempDir(), "k.json")
	if err := os.WriteFile(file, js, 0o600); err != nil {
		t.Fatal(err)
	}
	g, err := NewGoogle(file, "com.deneme")
	if err != nil {
		t.Fatal(err)
	}
	g.api = srv.URL
	return s, g
}

func TestGoogle(t *testing.T) {
	s, g := yeniGoogle(t)
	ctx := context.Background()
	s.purchases["tamam"] = odeme("PURCHASED", "elmas_100", "x", 2)
	s.purchases["bekle"] = odeme("PENDING", "elmas_100", "x", 1)
	s.purchases["iptal"] = odeme("CANCELLED", "elmas_100", "x", 1)
	o, err := g.Verify(ctx, "tamam")
	if err != nil || o.ProductID != "elmas_100" || o.Quantity != 2 || o.Account != "x" || !o.Test || o.Consumed {
		t.Fatalf("ödeme yanlış okundu: %+v %v", o, err)
	}
	for tok, want := range map[string]error{"bekle": ErrPending, "iptal": ErrInvalid, "sahte": ErrInvalid, "a/../b": ErrInvalid} {
		if _, err := g.Verify(ctx, tok); !errors.Is(err, want) {
			t.Errorf("%s: %v, beklenen %v", tok, err, want)
		}
	}
	if s.logins != 1 {
		t.Errorf("giriş anahtarı saklanmalı: %d giriş", s.logins)
	}
	if _, err := NewGoogle("olmayan.json", "x"); err == nil {
		t.Error("olmayan anahtar dosyası hata vermeli")
	}
}

func TestBuyKapali(t *testing.T) {
	_, g := yeniGoogle(t)
	var yok *Service
	for _, s := range []*Service{yok, {Shop: &gamedata.Shop{Acik: true}}, {Google: g, Shop: &gamedata.Shop{}}} {
		if _, err := s.Buy(context.Background(), 1, 1, "x"); !errors.Is(err, ErrClosed) {
			t.Errorf("kapalı mağaza satmamalı: %v", err)
		}
	}
}

// TestBuyDB: satın alma, tekrar, başka hesap, Google arızası ve iade; gerçek PostgreSQL ister (MMO_TEST_DB).
func TestBuyDB(t *testing.T) {
	url := os.Getenv("MMO_TEST_DB")
	if url == "" {
		t.Skip("MMO_TEST_DB verilmedi")
	}
	ctx := context.Background()
	pool, err := db.Open(ctx, url, 8)
	if err != nil {
		t.Fatal(err)
	}
	defer pool.Close()
	if err := db.Migrate(ctx, pool); err != nil {
		t.Fatal(err)
	}
	st := store.New(pool)
	ek := fmt.Sprint(time.Now().UnixNano())
	hesap := func(ad string) int64 {
		id, err := st.CreateAccount(ctx, ad+ek, "x")
		if err != nil {
			t.Fatal(err)
		}
		return id
	}
	a, b := hesap("magaza_a"), hesap("magaza_b")
	g, api := yeniGoogle(t)
	pack := &gamedata.ShopPack{Urun: "elmas_100", Miktar: 100}
	s := &Service{Google: api, Store: st, Shop: &gamedata.Shop{Acik: true, ByUrun: map[string]*gamedata.ShopPack{"elmas_100": pack}},
		Log: slog.New(slog.NewTextHandler(io.Discard, nil))}
	bakiye := func(id, want int64) {
		t.Helper()
		if n, err := st.StoreBalance(ctx, id); err != nil || n != want {
			t.Fatalf("bakiye %d, beklenen %d (%v)", n, want, err)
		}
	}
	t1, t2, t3 := "t1"+ek, "t2"+ek, "t3"+ek

	// Aynı ödeme aynı anda çok kez gelse de bir kez yüklenir.
	g.purchases[t1] = odeme("PURCHASED", "elmas_100", AccountTag(a), 2)
	var wg sync.WaitGroup
	var mu sync.Mutex
	var toplam int64
	for range 8 {
		wg.Add(1)
		go func() {
			defer wg.Done()
			r, err := s.Buy(ctx, a, 5, t1)
			if err != nil {
				t.Error(err)
			}
			mu.Lock()
			toplam += r.Amount
			mu.Unlock()
		}()
	}
	wg.Wait()
	if toplam != 200 {
		t.Fatalf("yüklenen %d, beklenen 200", toplam)
	}
	bakiye(a, 200)

	// Başkasının ödemesi: hesap özeti tutmaz; özet hiç yoksa ilk yükleyen hesabındır.
	if _, err := s.Buy(ctx, b, 5, t1); !errors.Is(err, ErrOtherAccount) {
		t.Fatalf("başkasının ödemesi kabul edildi: %v", err)
	}
	g.purchases[t1]["obfuscatedExternalAccountId"] = ""
	if _, err := s.Buy(ctx, b, 5, t1); !errors.Is(err, ErrOtherAccount) {
		t.Fatalf("yüklenmiş ödeme ikinci hesaba verildi: %v", err)
	}
	bakiye(b, 0)

	// Tanınmayan ürün yüklenmez ve Google'a teslim edildi denmez (Google parayı geri verir).
	g.purchases[t3] = odeme("PURCHASED", "baska_urun", AccountTag(a), 1)
	if _, err := s.Buy(ctx, a, 5, t3); !errors.Is(err, ErrInvalid) {
		t.Fatalf("tanınmayan ürün: %v", err)
	}
	if g.consumed["products/baska_urun/tokens/"+t3] != 0 {
		t.Fatal("tanınmayan ürün teslim edildi sayıldı")
	}

	// Bildirim arızası: para yüklenir, sonraki denetim bildirir.
	g.purchases[t2] = odeme("PURCHASED", "elmas_100", AccountTag(a), 1)
	g.failNext = 1
	if r, err := s.Buy(ctx, a, 5, t2); err != nil || r.Amount != 100 || r.Balance != 300 {
		t.Fatalf("arızada satın alma: %+v %v", r, err)
	}
	if _, err := pool.Exec(ctx, `UPDATE store_purchases SET created_at = now() - interval '1 hour' WHERE token = $1`, t2); err != nil {
		t.Fatal(err)
	}
	if err := s.Sweep(ctx); err != nil {
		t.Fatal(err)
	}
	if g.consumed["products/elmas_100/tokens/"+t2] != 1 {
		t.Fatal("teslim yeniden bildirilmedi")
	}

	// İade: harcanmış olsa da bir kez geri alınır, bakiye eksiye inebilir.
	if _, err := pool.Exec(ctx, `UPDATE accounts SET store_balance = 50 WHERE id = $1`, a); err != nil {
		t.Fatal(err)
	}
	g.voids = []map[string]any{{"purchaseToken": "bilinmeyen" + ek}, {"purchaseToken": t1, "voidedReason": 1}}
	for range 2 {
		if err := s.Sweep(ctx); err != nil {
			t.Fatal(err)
		}
	}
	bakiye(a, -150)
	var n int
	if err := pool.QueryRow(ctx, `SELECT count(*) FROM store_ledger WHERE account_id = $1`, a).Scan(&n); err != nil || n != 3 {
		t.Fatalf("hareket sayısı %d, beklenen 3 (%v)", n, err)
	}
}
