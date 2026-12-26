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
	"net/http"
	"net/url"
	"os"
	"strings"
	"sync"
	"time"
)

// Google Play Developer API: satın almayı doğrular, teslimi bildirir, iadeleri okur.
// https://developers.google.com/android-publisher/api-ref/rest

const (
	playAPI   = "https://androidpublisher.googleapis.com"
	playScope = "https://www.googleapis.com/auth/androidpublisher"
)

var (
	// ErrInvalid: Google böyle geçerli bir ödeme tanımıyor (sahte, iptal ya da iade edilmiş).
	ErrInvalid = errors.New("ödeme geçerli değil")
	// ErrPending: ödeme daha tamamlanmadı (ör. sonradan ödenen yöntem); tamamlanınca yeniden sorulur.
	ErrPending = errors.New("ödeme bekliyor")
)

// Google, servis hesabıyla konuşan istemcidir. Eşzamanlı kullanılabilir.
type Google struct {
	pkg      string
	email    string
	key      *rsa.PrivateKey
	tokenURL string
	api      string
	http     *http.Client

	mu     sync.Mutex
	access string
	until  time.Time
}

// NewGoogle, Google Cloud'dan indirilen servis hesabı dosyasını (JSON) okur. pkg: uygulamanın paket adı.
func NewGoogle(keyFile, pkg string) (*Google, error) {
	b, err := os.ReadFile(keyFile)
	if err != nil {
		return nil, fmt.Errorf("Google Play anahtarı okunamadı: %w", err)
	}
	var f struct {
		Email    string `json:"client_email"`
		Key      string `json:"private_key"`
		TokenURI string `json:"token_uri"`
	}
	if err := json.Unmarshal(b, &f); err != nil {
		return nil, fmt.Errorf("Google Play anahtarı JSON değil: %w", err)
	}
	block, _ := pem.Decode([]byte(f.Key))
	if f.Email == "" || f.TokenURI == "" || block == nil {
		return nil, errors.New("Google Play anahtarı eksik: servis hesabının JSON dosyası olmalı")
	}
	k, err := x509.ParsePKCS8PrivateKey(block.Bytes)
	if err != nil {
		return nil, fmt.Errorf("Google Play anahtarı çözülemedi: %w", err)
	}
	key, ok := k.(*rsa.PrivateKey)
	if !ok {
		return nil, errors.New("Google Play anahtarı RSA değil")
	}
	return &Google{pkg: pkg, email: f.Email, key: key, tokenURL: f.TokenURI, api: playAPI,
		http: &http.Client{Timeout: 15 * time.Second}}, nil
}

// signedJWT: erişim anahtarı istemek için servis hesabının imzaladığı kısa ömürlü belge.
func (g *Google) signedJWT(now time.Time) (string, error) {
	enc := base64.RawURLEncoding
	claims, err := json.Marshal(map[string]any{"iss": g.email, "scope": playScope, "aud": g.tokenURL,
		"iat": now.Unix(), "exp": now.Add(time.Hour).Unix()})
	if err != nil {
		return "", err
	}
	body := enc.EncodeToString([]byte(`{"alg":"RS256","typ":"JWT"}`)) + "." + enc.EncodeToString(claims)
	sum := sha256.Sum256([]byte(body))
	sig, err := rsa.SignPKCS1v15(rand.Reader, g.key, crypto.SHA256, sum[:])
	if err != nil {
		return "", err
	}
	return body + "." + enc.EncodeToString(sig), nil
}

func (g *Google) accessToken(ctx context.Context) (string, error) {
	g.mu.Lock()
	defer g.mu.Unlock()
	now := time.Now()
	if g.access != "" && now.Before(g.until) {
		return g.access, nil
	}
	jwt, err := g.signedJWT(now)
	if err != nil {
		return "", err
	}
	form := url.Values{"grant_type": {"urn:ietf:params:oauth:grant-type:jwt-bearer"}, "assertion": {jwt}}
	req, err := http.NewRequestWithContext(ctx, http.MethodPost, g.tokenURL, strings.NewReader(form.Encode()))
	if err != nil {
		return "", err
	}
	req.Header.Set("Content-Type", "application/x-www-form-urlencoded")
	var out struct {
		Access  string `json:"access_token"`
		Seconds int    `json:"expires_in"`
	}
	if err := g.do(req, &out); err != nil {
		return "", fmt.Errorf("Google girişi: %w", err)
	}
	if out.Access == "" {
		return "", errors.New("Google girişi: boş anahtar")
	}
	g.access, g.until = out.Access, now.Add(time.Duration(out.Seconds)*time.Second-time.Minute)
	return g.access, nil
}

// statusError: Google'ın 2xx olmayan cevabı.
type statusError struct {
	code int
	body string
}

func (e *statusError) Error() string { return fmt.Sprintf("Google %d: %s", e.code, e.body) }

func (g *Google) do(req *http.Request, out any) error {
	res, err := g.http.Do(req)
	if err != nil {
		// url.Error isteğin adresini de yazar; adreste ödeme anahtarı var, loga düşmesin.
		var ue *url.Error
		if errors.As(err, &ue) {
			err = ue.Err
		}
		return err
	}
	defer res.Body.Close()
	b, err := io.ReadAll(io.LimitReader(res.Body, 4<<20))
	if err != nil {
		return err
	}
	if res.StatusCode/100 != 2 {
		return &statusError{res.StatusCode, string(b[:min(len(b), 300)])}
	}
	if out == nil || len(b) == 0 {
		return nil
	}
	return json.Unmarshal(b, out)
}

func (g *Google) call(ctx context.Context, method, path string, out any) error {
	tok, err := g.accessToken(ctx)
	if err != nil {
		return err
	}
	req, err := http.NewRequestWithContext(ctx, method, g.api+"/androidpublisher/v3/applications/"+url.PathEscape(g.pkg)+"/purchases/"+path, nil)
	if err != nil {
		return err
	}
	req.Header.Set("Authorization", "Bearer "+tok)
	return g.do(req, out)
}

// Order: Google'ın tamamlandığını söylediği satın alma.
type Order struct {
	ProductID string
	Quantity  int
	OrderID   string
	Account   string // telefonun satın almaya yazdığı hesap özeti (AccountTag); boş olabilir
	Region    string
	Test      bool
	Consumed  bool
}

// Verify, ödemeyi Google'a sorar. Geçersizse ErrInvalid, daha tamamlanmadıysa ErrPending; başka hata geçicidir.
func (g *Google) Verify(ctx context.Context, token string) (*Order, error) {
	var r struct {
		State struct {
			State string `json:"purchaseState"`
		} `json:"purchaseStateContext"`
		Test    *struct{} `json:"testPurchaseContext"`
		OrderID string    `json:"orderId"`
		Account string    `json:"obfuscatedExternalAccountId"`
		Region  string    `json:"regionCode"`
		Lines   []struct {
			ProductID string `json:"productId"`
			Offer     struct {
				Quantity int    `json:"quantity"`
				Consumed string `json:"consumptionState"`
			} `json:"productOfferDetails"`
		} `json:"productLineItem"`
	}
	if err := g.call(ctx, http.MethodGet, "productsv2/tokens/"+url.PathEscape(token), &r); err != nil {
		var se *statusError
		if errors.As(err, &se) && (se.code == 400 || se.code == 404 || se.code == 410) {
			return nil, fmt.Errorf("%w (%v)", ErrInvalid, err)
		}
		return nil, err
	}
	switch r.State.State {
	case "PURCHASED":
	case "PENDING":
		return nil, ErrPending
	default:
		return nil, fmt.Errorf("%w (durum %q)", ErrInvalid, r.State.State)
	}
	if len(r.Lines) != 1 { // sepet satmıyoruz
		return nil, fmt.Errorf("%w (%d ürün)", ErrInvalid, len(r.Lines))
	}
	l := r.Lines[0]
	return &Order{ProductID: l.ProductID, Quantity: max(l.Offer.Quantity, 1), OrderID: r.OrderID, Account: r.Account,
		Region: r.Region, Test: r.Test != nil, Consumed: l.Offer.Consumed == "CONSUMPTION_STATE_CONSUMED"}, nil
}

// Consume, ürünün teslim edildiğini bildirir; oyuncu aynı ürünü yeniden alabilir.
func (g *Google) Consume(ctx context.Context, product, token string) error {
	return g.call(ctx, http.MethodPost, "products/"+url.PathEscape(product)+"/tokens/"+url.PathEscape(token)+":consume", nil)
}

// Void: parası iade edilmiş satın alma.
type Void struct {
	Token  string `json:"purchaseToken"`
	Reason int    `json:"voidedReason"`
}

// Voided, son 30 günde (Google'ın sınırı) iade edilen bütün satın almalar.
func (g *Google) Voided(ctx context.Context) ([]Void, error) {
	var all []Void
	next := ""
	for {
		var r struct {
			Voids []Void `json:"voidedPurchases"`
			Page  struct {
				Next string `json:"nextPageToken"`
			} `json:"tokenPagination"`
		}
		q := url.Values{"maxResults": {"1000"}}
		if next != "" {
			q.Set("token", next)
		}
		if err := g.call(ctx, http.MethodGet, "voidedpurchases?"+q.Encode(), &r); err != nil {
			return nil, err
		}
		all = append(all, r.Voids...)
		if next = r.Page.Next; next == "" {
			return all, nil
		}
	}
}
