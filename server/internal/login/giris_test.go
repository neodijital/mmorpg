package login

import (
	"context"
	"fmt"
	"log/slog"
	"os"
	"runtime"
	"sync"
	"sync/atomic"
	"testing"
	"time"

	"mmo/internal/config"
	"mmo/internal/db"
	"mmo/internal/netx"
	"mmo/internal/pb"
	"mmo/internal/session"
	"mmo/internal/store"
)

// Gerçek PostgreSQL ve Redis ister: MMO_TEST_DB ve MMO_TEST_REDIS (adres:port) verilmezse atlanır.
func TestLoginLimits(t *testing.T) {
	url, rds := os.Getenv("MMO_TEST_DB"), os.Getenv("MMO_TEST_REDIS")
	if url == "" || rds == "" {
		t.Skip("MMO_TEST_DB / MMO_TEST_REDIS yok")
	}
	ctx := context.Background()
	pool, err := db.Open(ctx, url, 20)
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
	cfg.Login.UpdateDir = t.TempDir()
	cfg.Login.MaxRegistrationsPerHour = 0
	s := NewServer(cfg, store.New(pool), ss, slog.New(slog.DiscardHandler))
	n := time.Now().UnixNano() % 1_000_000_000
	user, gm := fmt.Sprintf("u%d", n), fmt.Sprintf("Gm%s", harf(n))
	s.GMNames = []string{gm}
	ip := func(i int) *netx.Conn { return &netx.Conn{RemoteIP: fmt.Sprintf("t%d-%d", n, i)} }
	if r := s.register(ctx, ip(0), &pb.RegisterRequest{Username: user, Password: "123456"}); r != pb.ResultCode_ERR_INVALID_PASSWORD {
		t.Fatalf("kolay şifre kabul edilmemeli: %v", r)
	}
	for _, u := range []string{user, user + "b"} {
		if r := s.register(ctx, ip(0), &pb.RegisterRequest{Username: u, Password: "dogrusifre"}); r != pb.ResultCode_OK {
			t.Fatal(r)
		}
	}
	giris := func(c *netx.Conn, u, pw string) (*connState, *pb.LoginResponse) {
		st := &connState{}
		return st, s.login(ctx, c, st, &pb.LoginRequest{Username: u, Password: pw, Remember: true})
	}
	// Doğru girişler sınırdan yemez.
	var son *pb.LoginResponse
	var st *connState
	for range 15 {
		if st, son = giris(ip(0), user, "dogrusifre"); son.Result != pb.ResultCode_OK {
			t.Fatalf("doğru giriş sayılmamalı: %v", son.Result)
		}
	}
	// Aynı adresten birlikte giren çok sayıda dürüst oyuncu (mobil operatör, sunucu yeniden açılınca) takılmaz.
	var takilan atomic.Int32
	var dalga sync.WaitGroup
	for range 40 {
		dalga.Go(func() {
			if _, r := giris(ip(2), user, "dogrusifre"); r.Result != pb.ResultCode_OK {
				takilan.Add(1)
			}
		})
	}
	dalga.Wait()
	if takilan.Load() != 0 {
		t.Fatalf("doğru şifreyle birlikte girenler takılmamalı: %d", takilan.Load())
	}
	_, son = giris(ip(0), user, "dogrusifre") // son adres yine 0, cihaz anahtarı da en yenisi
	// Aynı anda açılan bağlantılar adres sınırını en çok işlemci sayısı kadar aşar.
	var wg sync.WaitGroup
	var denenen atomic.Int32
	for range 40 {
		wg.Go(func() {
			if _, r := giris(ip(1), user, "yanlissifre"); r.Result == pb.ResultCode_ERR_INVALID_CREDENTIALS {
				denenen.Add(1)
			}
		})
	}
	wg.Wait()
	if most := cfg.Login.MaxFailedLoginsPerMinute + runtime.NumCPU() - 1; int(denenen.Load()) > most {
		t.Fatalf("eşzamanlı deneme sınırı aşmamalı: %d", denenen.Load())
	}
	// Çok adresten tek hesaba deneme: hesap sınırında durur, doğru şifre bile yabancı adresten beklemeye girer.
	for i := range hesapDeneme {
		giris(ip(100+i), user, "yanlissifre")
	}
	if _, r := giris(ip(200), user, "dogrusifre"); r.Result != pb.ResultCode_ERR_RATE_LIMITED {
		t.Fatalf("hesap sınırı işlemeli: %v", r.Result)
	}
	// Sahibi kilitlenmez: son girdiği adresten şifreyle, her yerden cihaz anahtarıyla girer.
	if _, r := giris(ip(0), user, "dogrusifre"); r.Result != pb.ResultCode_OK {
		t.Fatalf("sahibi kendi adresinden girebilmeli: %v", r.Result)
	}
	if r := s.login(ctx, ip(201), &connState{}, &pb.LoginRequest{DeviceToken: son.DeviceToken}); r.Result != pb.ResultCode_OK {
		t.Fatalf("cihaz anahtarıyla girilebilmeli: %v", r.Result)
	}

	// GM adı: ilk alan hesabındır, silinse de başkasına geçmez, benzeri alınamaz.
	yap := func(acc int64, ad string) pb.ResultCode {
		return s.createChar(ctx, &connState{accountID: acc}, &pb.CreateCharacterRequest{Name: ad,
			Class: pb.CharacterClass_CLASS_WARRIOR, Faction: pb.Faction_FACTION_FIRST}).Result
	}
	st2, _ := giris(ip(0), user+"b", "dogrusifre")
	if r := yap(st.accountID, gm+"1"); r != pb.ResultCode_ERR_NAME_TAKEN {
		t.Fatalf("GM adının benzeri alınamamalı: %v", r)
	}
	if r := yap(st.accountID, gm); r != pb.ResultCode_OK {
		t.Fatal(r)
	}
	if _, err := pool.Exec(ctx, `UPDATE characters SET deleted_at = now() WHERE name = $1`, gm); err != nil {
		t.Fatal(err)
	}
	if r := yap(st2.accountID, gm); r != pb.ResultCode_ERR_NAME_TAKEN {
		t.Fatalf("silinen GM karakterinin adı başkasına geçmemeli: %v", r)
	}
	if r := yap(st.accountID, gm); r != pb.ResultCode_OK {
		t.Fatalf("sahibi yeniden açabilmeli: %v", r)
	}
}

// harf, sayıyı yalnız harflerden bir ada çevirir.
func harf(n int64) string {
	b := []byte{}
	for ; n > 0; n /= 20 {
		b = append(b, "bcdfghjkmnprstvyzaeu"[n%20])
	}
	return string(b)
}
