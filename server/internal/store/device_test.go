package store_test

import (
	"context"
	"errors"
	"fmt"
	"os"
	"testing"

	"mmo/internal/db"
	"mmo/internal/store"
)

// Cihaz anahtarı: ekle, onunla hesabı bul, iptal edince bulunmasın, sınır aşılınca eskisi düşsün (MMO_TEST_DB ister).
func TestDeviceDB(t *testing.T) {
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
	acc, err := st.CreateAccount(ctx, "cihaz_deneme", "x")
	if err != nil {
		t.Fatal(err)
	}
	defer pool.Exec(ctx, `DELETE FROM accounts WHERE id = $1`, acc)
	tok := func(i int) string { return fmt.Sprintf("cihaz-anahtari-deneme-%d", i) }
	if err := st.AddDevice(ctx, acc, tok(0)); err != nil {
		t.Fatal(err)
	}
	if a, err := st.AccountByDevice(ctx, tok(0)); err != nil || a.ID != acc || a.Username != "cihaz_deneme" {
		t.Fatalf("hesap bulunmalı: %v %v", a, err)
	}
	if _, err := st.AccountByDevice(ctx, tok(99)); !errors.Is(err, store.ErrNotFound) {
		t.Fatalf("bilinmeyen anahtar: %v", err)
	}
	if err := st.RemoveDevice(ctx, tok(0)); err != nil {
		t.Fatal(err)
	}
	if _, err := st.AccountByDevice(ctx, tok(0)); !errors.Is(err, store.ErrNotFound) {
		t.Fatalf("iptal edilen anahtar geçmemeli: %v", err)
	}
	for i := 1; i <= store.MaxDevices+1; i++ {
		if err := st.AddDevice(ctx, acc, tok(i)); err != nil {
			t.Fatal(err)
		}
	}
	if _, err := st.AccountByDevice(ctx, tok(1)); !errors.Is(err, store.ErrNotFound) {
		t.Fatalf("sınır aşılınca en eski düşmeli: %v", err)
	}
	if _, err := st.AccountByDevice(ctx, tok(store.MaxDevices+1)); err != nil {
		t.Fatalf("yeni anahtar geçmeli: %v", err)
	}
	// Süresi dolmuş anahtar geçmez.
	if _, err := pool.Exec(ctx, `UPDATE account_devices SET expires_at = now() - interval '1 minute' WHERE account_id = $1`, acc); err != nil {
		t.Fatal(err)
	}
	if _, err := st.AccountByDevice(ctx, tok(store.MaxDevices+1)); !errors.Is(err, store.ErrNotFound) {
		t.Fatalf("süresi dolan anahtar geçmemeli: %v", err)
	}
}
