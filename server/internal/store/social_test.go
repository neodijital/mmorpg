package store_test

import (
	"context"
	"errors"
	"os"
	"testing"
	"time"

	"mmo/internal/db"
	"mmo/internal/store"
)

// TestSocialDB, arkadaş/engel/posta tablolarını gerçek PostgreSQL'de dener. Boş bir veritabanı ister:
//
//	MMO_TEST_DB=postgres://mmo:mmo@127.0.0.1:5432/mmo_test?sslmode=disable go test ./internal/store/
func TestSocialDB(t *testing.T) {
	url := os.Getenv("MMO_TEST_DB")
	if url == "" {
		t.Skip("MMO_TEST_DB verilmedi")
	}
	ctx := context.Background()
	pool, err := db.Open(ctx, url, 4)
	if err != nil {
		t.Fatal(err)
	}
	defer pool.Close()
	if err := db.Migrate(ctx, pool); err != nil {
		t.Fatal(err)
	}
	st := store.New(pool)
	acc, err := st.CreateAccount(ctx, "posta_deneme", "x")
	if err != nil {
		t.Fatal(err)
	}
	var ids []int64
	for _, name := range []string{"Ayla", "Bora", "Cem"} {
		c := &store.Character{AccountID: acc, Name: name, Class: 1, Faction: 1, Level: 20, HP: 1, MP: 1, MapID: 1}
		if ok, err := st.CreateCharacter(ctx, c, 5); err != nil || !ok {
			t.Fatal(err)
		}
		ids = append(ids, c.ID)
	}
	a, b, c := ids[0], ids[1], ids[2]

	// Gönderme: posta ve göndericinin karakteri tek işlemde.
	ch, err := st.CharacterForAccount(ctx, acc, a)
	if err != nil {
		t.Fatal(err)
	}
	ch.Gold = 777
	m := store.Mail{ID: 1, RecipientID: b, RecipientName: "Bora", SenderID: a, SenderName: "Ayla", Subject: "Hediye",
		Body: "selam", Gold: 500, Items: []store.MailItem{{ID: "kucuk_can_iksiri", Count: 20}, {ID: "tepegoz_baltasi", Count: 1, Plus: 7}},
		SentAt: time.Now(), ExpiresAt: time.Now().Add(30 * 24 * time.Hour)}
	if err := st.ApplyMarketOp(ctx, &store.MarketOp{Mails: []store.Mail{m}, Chars: []*store.Character{ch},
		FriendAdds: []store.FriendPair{{A: a, B: b}}, BlockAdds: []store.BlockPair{{Owner: c, Blocked: a}}}); err != nil {
		t.Fatal(err)
	}
	if got, _ := st.CharacterForAccount(ctx, acc, a); got.Gold != 777 {
		t.Fatalf("gönderenin Gold'u yazılmalı: %d", got.Gold)
	}
	mails, maxID, err := st.LoadMail(ctx)
	if err != nil || len(mails) != 1 || maxID != 1 {
		t.Fatalf("posta okunmalı: %v %d %v", mails, maxID, err)
	}
	if g := mails[0]; g.Gold != 500 || len(g.Items) != 2 || g.Items[1].Plus != 7 || g.RecipientName != "Bora" || g.ExpiresAt.IsZero() {
		t.Fatalf("posta yanlış okundu: %+v", g)
	}

	// İşlemin bir parçası düşerse hiçbiri yazılmaz (alıcı karakter yok → göndericinin karakteri de yazılmamalı).
	ch.Gold = 1
	bad := m
	bad.ID = 2
	bad.RecipientID = 999999 // böyle karakter yok: yabancı anahtar hatası
	if err := st.ApplyMarketOp(ctx, &store.MarketOp{Mails: []store.Mail{bad}, Chars: []*store.Character{ch}}); err == nil {
		t.Fatal("hatalı posta reddedilmeli")
	}
	if got, _ := st.CharacterForAccount(ctx, acc, a); got.Gold != 777 {
		t.Fatalf("hatalı işlemde karakter de yazılmamalı: %d", got.Gold)
	}

	// İade: alıcı ve gönderen yer değiştirir, süresi kalkar.
	m.RecipientID, m.RecipientName, m.SenderID, m.SenderName = a, "Ayla", b, "Bora"
	m.Returned, m.ExpiresAt, m.Items = true, time.Time{}, m.Items[:1]
	if err := st.ApplyMarketOp(ctx, &store.MarketOp{Mails: []store.Mail{m}}); err != nil {
		t.Fatal(err)
	}
	mails, _, _ = st.LoadMail(ctx)
	if g := mails[0]; g.RecipientID != a || g.SenderName != "Bora" || !g.Returned || !g.ExpiresAt.IsZero() || len(g.Items) != 1 {
		t.Fatalf("iade yazılmalı: %+v", g)
	}

	fs, err := st.FriendsFor(ctx, b)
	if err != nil || len(fs) != 1 || fs[0].Name != "Ayla" || fs[0].Level != 20 {
		t.Fatalf("arkadaş iki yönde yazılmalı: %v %v", fs, err)
	}
	bs, err := st.BlocksFor(ctx, c)
	if err != nil || len(bs) != 1 || bs[0].Name != "Ayla" {
		t.Fatalf("engel okunmalı: %v %v", bs, err)
	}
	br, err := st.LookupChar(ctx, "cem", a)
	if err != nil || br.ID != c || !br.BlocksAsker {
		t.Fatalf("Cem, Ayla'yı engellemiş görünmeli: %+v %v", br, err)
	}
	if _, err := st.LookupChar(ctx, "yok", a); !errors.Is(err, store.ErrNotFound) {
		t.Fatalf("olmayan karakter ErrNotFound: %v", err)
	}

	if err := st.ApplyMarketOp(ctx, &store.MarketOp{FriendDels: []store.FriendPair{{A: b, B: a}},
		BlockDels: []store.BlockPair{{Owner: c, Blocked: a}}, DeleteMails: []int64{1}}); err != nil {
		t.Fatal(err)
	}
	if fs, _ := st.FriendsFor(ctx, a); len(fs) != 0 {
		t.Fatal("arkadaşlık iki yönden silinmeli")
	}
	if br, _ := st.LookupChar(ctx, "Cem", a); br.BlocksAsker {
		t.Fatal("engel kalkmalı")
	}
	if mails, _, _ := st.LoadMail(ctx); len(mails) != 0 {
		t.Fatal("posta silinmeli")
	}
}
