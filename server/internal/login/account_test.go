package login

import (
	"context"
	"fmt"
	"log/slog"
	"os"
	"regexp"
	"testing"
	"time"

	"mmo/internal/config"
	"mmo/internal/db"
	"mmo/internal/netx"
	"mmo/internal/pb"
	"mmo/internal/session"
	"mmo/internal/store"
)

func TestRecoveryCodeFormat(t *testing.T) {
	re := regexp.MustCompile(`^[A-HJKMNP-Z2-9]{16}$`)
	seen := map[string]bool{}
	for range 200 {
		k := yeniKod()
		if !re.MatchString(k) || seen[k] {
			t.Fatalf("bozuk ya da tekrar eden kod: %q", k)
		}
		seen[k] = true
	}
	if g := kodSade(" abcd-efgh 2345-6789 "); g != "ABCDEFGH23456789" {
		t.Fatalf("kod sadeleşmedi: %q", g)
	}
}

// Şifre değiştirme, kurtarma kodu, karakter silme ve geri alma, hesap silme. Gerçek PostgreSQL ve Redis ister.
func TestAccountActions(t *testing.T) {
	url, rds := os.Getenv("MMO_TEST_DB"), os.Getenv("MMO_TEST_REDIS")
	if url == "" || rds == "" {
		t.Skip("MMO_TEST_DB / MMO_TEST_REDIS yok")
	}
	ctx := context.Background()
	pool, err := db.Open(ctx, url, 5)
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
	st := store.New(pool)
	s := NewServer(cfg, st, ss, slog.New(slog.DiscardHandler))
	n := time.Now().UnixNano() % 1_000_000_000
	user, ad := fmt.Sprintf("h%d", n), "K"+harf(n)
	gm := "Gmx" + harf(n)
	s.GMNames = []string{gm}
	c := &netx.Conn{RemoteIP: fmt.Sprintf("h%d", n)}
	giris := func(u, pw string) (*connState, *pb.LoginResponse) {
		cs := &connState{}
		return cs, s.login(ctx, c, cs, &pb.LoginRequest{Username: u, Password: pw, Remember: true})
	}
	olsun := func(ad string, r *pb.AccountResult, ok bool) {
		t.Helper()
		if r.Ok != ok || r.Message == "" {
			t.Fatalf("%s: beklenen %v, gelen %v", ad, ok, r)
		}
	}
	for _, u := range []string{user, user + "b"} {
		if r := s.register(ctx, c, &pb.RegisterRequest{Username: u, Password: "eskisifre"}); r != pb.ResultCode_OK {
			t.Fatal(r)
		}
	}
	cs, ilk := giris(user, "eskisifre")
	eskiBag, _ := giris(user, "eskisifre")
	bos := &connState{}

	// Girişsiz hiçbir işlem yapılamaz.
	olsun("girişsiz şifre", s.changePassword(ctx, c, bos, &pb.ChangePasswordRequest{OldPassword: "eskisifre", NewPassword: "yenisifre"}), false)
	olsun("girişsiz kod", s.newRecoveryCode(ctx, c, bos, &pb.RecoveryCodeRequest{Password: "eskisifre"}), false)
	olsun("girişsiz karakter silme", s.deleteChar(ctx, bos, &pb.DeleteCharacterRequest{}), false)
	olsun("girişsiz geri alma", s.restoreChar(ctx, bos, &pb.RestoreCharacterRequest{}), false)
	olsun("girişsiz hesap silme", s.deleteAccount(ctx, c, bos, &pb.DeleteAccountRequest{Password: "eskisifre"}), false)

	// Şifre: eskisi sorulur, kolay şifre olmaz, eski cihaz anahtarı düşer, yenisi çalışır.
	olsun("yanlış eski şifre", s.changePassword(ctx, c, cs, &pb.ChangePasswordRequest{OldPassword: "baska", NewPassword: "yenisifre"}), false)
	olsun("kolay şifre", s.changePassword(ctx, c, cs, &pb.ChangePasswordRequest{OldPassword: "eskisifre", NewPassword: user}), false)
	eskiKod := s.newRecoveryCode(ctx, c, cs, &pb.RecoveryCodeRequest{Password: "eskisifre"})
	r := s.changePassword(ctx, c, cs, &pb.ChangePasswordRequest{OldPassword: "eskisifre", NewPassword: "yenisifre"})
	olsun("şifre", r, true)
	// Şifre değişince açık kalan öbür bağlantı ve önceden alınmış kurtarma kodu da düşer; değiştiren bağlantı kalır.
	liste := func(cs *connState) pb.ResultCode {
		return s.dispatch(ctx, c, cs, &pb.Envelope{Payload: &pb.Envelope_CharListReq{CharListReq: &pb.CharacterListRequest{}}}).GetCharListResp().Result
	}
	if a, b := liste(eskiBag), liste(cs); a != pb.ResultCode_ERR_NOT_AUTHENTICATED || b != pb.ResultCode_OK {
		t.Fatalf("eski bağlantı %v, değiştiren %v", a, b)
	}
	olsun("eski kod", s.recoverAccount(ctx, c, &pb.RecoverRequest{Username: user, Code: eskiKod.Code, NewPassword: "calinti99"}), false)
	if x := s.login(ctx, c, &connState{}, &pb.LoginRequest{DeviceToken: ilk.DeviceToken}); x.Result == pb.ResultCode_OK {
		t.Fatal("eski cihaz anahtarı düşmeliydi")
	}
	if x := s.login(ctx, c, &connState{}, &pb.LoginRequest{DeviceToken: r.DeviceToken}); x.Result != pb.ResultCode_OK {
		t.Fatalf("yeni anahtar çalışmalı: %v", x.Result)
	}
	if _, x := giris(user, "eskisifre"); x.Result != pb.ResultCode_ERR_INVALID_CREDENTIALS {
		t.Fatalf("eski şifre geçmemeli: %v", x.Result)
	}

	// Kurtarma kodu: tire ve küçük harf fark etmez, bir kez kullanılır, başkasının hesabında işlemez.
	olsun("kod yanlış şifre", s.newRecoveryCode(ctx, c, cs, &pb.RecoveryCodeRequest{Password: "baska"}), false)
	k := s.newRecoveryCode(ctx, c, cs, &pb.RecoveryCodeRequest{Password: "yenisifre"})
	olsun("kod", k, true)
	if l := s.charList(ctx, cs); !l.HasRecovery {
		t.Fatal("kodun alındığı listede görünmeli")
	}
	olsun("başka hesap", s.recoverAccount(ctx, c, &pb.RecoverRequest{Username: user + "b", Code: k.Code, NewPassword: "ucuncusifre"}), false)
	olsun("boş kod", s.recoverAccount(ctx, c, &pb.RecoverRequest{Username: user + "b", NewPassword: "ucuncusifre"}), false)
	olsun("kurtarma", s.recoverAccount(ctx, c, &pb.RecoverRequest{Username: user, Code: k.Code, NewPassword: "ucuncusifre"}), true)
	olsun("kod ikinci kez", s.recoverAccount(ctx, c, &pb.RecoverRequest{Username: user, Code: k.Code, NewPassword: "dorduncu1"}), false)
	cs, x := giris(user, "ucuncusifre")
	if x.Result != pb.ResultCode_OK {
		t.Fatal(x.Result)
	}
	for range kurtarDeneme {
		s.recoverAccount(ctx, &netx.Conn{RemoteIP: "x" + user}, &pb.RecoverRequest{Username: user + "b", Code: "yanlis", NewPassword: "ucuncusifre"})
	}
	if m := s.recoverAccount(ctx, &netx.Conn{RemoteIP: "y" + user}, &pb.RecoverRequest{Username: user + "b", Code: "yanlis", NewPassword: "ucuncusifre"}); m.Message != msgCokDeneme {
		t.Fatalf("kurtarma denemesi sınırlanmalı: %v", m)
	}

	// Karakter silme.
	cs2, _ := giris(user+"b", "eskisifre")
	yap := func(cs *connState, ad string) *pb.CreateCharacterResponse {
		return s.createChar(ctx, cs, &pb.CreateCharacterRequest{Name: ad, Class: pb.CharacterClass_CLASS_WARRIOR, Faction: pb.Faction_FACTION_FIRST})
	}
	ch := yap(cs, ad).Character
	sil := func(cs *connState, id int64, ad string) *pb.AccountResult {
		return s.deleteChar(ctx, cs, &pb.DeleteCharacterRequest{CharacterId: id, Name: ad})
	}
	olsun("yanlış ad", sil(cs, ch.Id, "Baska"), false)
	olsun("başkasının karakteri", sil(cs2, ch.Id, ad), false)
	if _, err := pool.Exec(ctx, `INSERT INTO clans (id, name, faction, xp, created_at) VALUES ($1, $2, 1, 0, now())`, n, user); err != nil {
		t.Fatal(err)
	}
	if _, err := pool.Exec(ctx, `INSERT INTO clan_members (character_id, clan_id, role, donated, joined_at) VALUES ($1, $2, 2, 0, now())`, ch.Id, n); err != nil {
		t.Fatal(err)
	}
	olsun("klan lideri", sil(cs, ch.Id, ad), false)
	if _, err := pool.Exec(ctx, `UPDATE clan_members SET role = 1 WHERE character_id = $1`, ch.Id); err != nil {
		t.Fatal(err)
	}
	olsun("silme", sil(cs, ch.Id, ad), true)
	l := s.charList(ctx, cs)
	if len(l.Characters) != 0 || len(l.Deleted) != 1 || l.Deleted[0].Name != ad || l.Deleted[0].RestoreUntilMs < time.Now().Add(6*24*time.Hour).UnixMilli() {
		t.Fatalf("silinen karakter geri alınabilir listede olmalı: %v", l)
	}
	if y := yap(cs2, ad); y.Result != pb.ResultCode_ERR_NAME_TAKEN {
		t.Fatalf("silinen ad geri alma süresince başkasına verilmemeli: %v", y.Result)
	}
	geri := func(cs *connState) *pb.AccountResult {
		return s.restoreChar(ctx, cs, &pb.RestoreCharacterRequest{CharacterId: ch.Id})
	}
	olsun("başkası geri alamaz", geri(cs2), false)
	olsun("geri alma", geri(cs), true)
	olsun("silinmemişi geri alma", geri(cs), false)
	if l := s.charList(ctx, cs); len(l.Characters) != 1 || len(l.Deleted) != 0 {
		t.Fatalf("karakter geri gelmeli: %v", l)
	}
	// Süresi geçen karakter geri alınamaz, adı boşalır.
	olsun("yeniden silme", sil(cs, ch.Id, ad), true)
	if _, err := pool.Exec(ctx, `UPDATE characters SET deleted_at = now() - interval '8 days' WHERE id = $1`, ch.Id); err != nil {
		t.Fatal(err)
	}
	olsun("süresi geçmiş", geri(cs), false)
	if y := yap(cs2, ad); y.Result != pb.ResultCode_OK {
		t.Fatalf("ad boşalmalıydı: %v", y.Result)
	}
	// Haftalık silme sınırı ve GM karakteri.
	for i := range store.MaxDeletesPerWindow + 1 {
		a := ad + string(rune('a'+i))
		olsun("sınır "+a, sil(cs, yap(cs, a).Character.Id, a), i < store.MaxDeletesPerWindow)
	}
	g := yap(cs2, gm).Character
	olsun("GM karakteri", sil(cs2, g.Id, gm), false)
	olsun("GM hesabı", s.deleteAccount(ctx, c, cs2, &pb.DeleteAccountRequest{Password: "eskisifre"}), false)

	// Hesap silme: giriş iptal eder; süresi dolunca hesap kapanır, ad boşalır.
	olsun("hesap yanlış şifre", s.deleteAccount(ctx, c, cs, &pb.DeleteAccountRequest{Password: "baska"}), false)
	olsun("hesap silme", s.deleteAccount(ctx, c, cs, &pb.DeleteAccountRequest{Password: "ucuncusifre"}), true)
	if cs.accountID != 0 {
		t.Fatal("silme isteğinden sonra oturum kapanmalı")
	}
	cs, x = giris(user, "ucuncusifre")
	if x.Result != pb.ResultCode_OK || !x.DeletionCancelled {
		t.Fatalf("giriş silmeyi iptal etmeli: %v", x)
	}
	if _, x := giris(user, "ucuncusifre"); x.DeletionCancelled {
		t.Fatal("ikinci girişte iptal bildirimi olmamalı")
	}
	olsun("hesap silme 2", s.deleteAccount(ctx, c, cs, &pb.DeleteAccountRequest{Password: "ucuncusifre"}), true)
	if _, err := st.PurgeAccounts(ctx); err != nil {
		t.Fatal(err)
	}
	var var1 int
	if _ = pool.QueryRow(ctx, `SELECT count(*) FROM accounts WHERE username = $1`, user).Scan(&var1); var1 != 1 {
		t.Fatal("süresi dolmadan kapanmamalı")
	}
	if _, err := pool.Exec(ctx, `UPDATE accounts SET delete_at = now() - interval '1 minute' WHERE username = $1`, user); err != nil {
		t.Fatal(err)
	}
	if k, err := st.PurgeAccounts(ctx); err != nil || k != 1 {
		t.Fatalf("bir hesap kapanmalı: %d %v", k, err)
	}
	if _, x := giris(user, "ucuncusifre"); x.Result != pb.ResultCode_ERR_INVALID_CREDENTIALS {
		t.Fatalf("kapanan hesaba girilememeli: %v", x.Result)
	}
	if r := s.register(ctx, c, &pb.RegisterRequest{Username: user, Password: "eskisifre"}); r != pb.ResultCode_OK {
		t.Fatalf("kullanıcı adı boşalmalı: %v", r)
	}
	if _, x := giris(user+"b", "eskisifre"); x.Result != pb.ResultCode_OK {
		t.Fatalf("diğer hesap etkilenmemeli: %v", x.Result)
	}
}
