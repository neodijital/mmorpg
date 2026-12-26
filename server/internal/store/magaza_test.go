package store

import (
	"context"
	"errors"
	"fmt"
	"os"
	"sync"
	"testing"
	"time"

	"mmo/internal/db"
)

// Mağaza parasıyla alışveriş: aynı anda çok istek gelse de para yettiği kadar satılır, her satışın teslimatı yazılır.
func TestSpendStoreDB(t *testing.T) {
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
	s := New(pool)
	ek := fmt.Sprint(time.Now().UnixNano())
	acc, err := s.CreateAccount(ctx, "alan"+ek, "x")
	if err != nil {
		t.Fatal(err)
	}
	c := &Character{AccountID: acc, Name: "A" + ek[8:], Class: 1, Faction: 1, Level: 1, MapID: 1}
	if ok, err := s.CreateCharacter(ctx, c, 3); err != nil || !ok {
		t.Fatal(ok, err)
	}
	char := c.ID
	if n, err := s.GrantStore(ctx, acc, 650, "gm"); err != nil || n != 650 {
		t.Fatalf("GM parası: %d %v", n, err)
	}
	var wg sync.WaitGroup
	var mu sync.Mutex
	sold, refused := 0, 0
	for range 5 {
		wg.Add(1)
		go func() {
			defer wg.Done()
			_, ds, err := s.SpendStore(ctx, acc, 300, "peri_30", []Delivery{{CharacterID: char, ItemID: "isik_perisi_30", Count: 1, Reason: "Mağaza"}})
			mu.Lock()
			defer mu.Unlock()
			switch {
			case err == nil && len(ds) == 1 && ds[0].ID > 0:
				sold++
			case errors.Is(err, ErrStoreFunds):
				refused++
			default:
				t.Errorf("beklenmeyen sonuç: %v %v", ds, err)
			}
		}()
	}
	wg.Wait()
	if n, _ := s.StoreBalance(ctx, acc); sold != 2 || refused != 3 || n != 50 {
		t.Fatalf("satılan %d, geri çevrilen %d, bakiye %d", sold, refused, n)
	}
	ds, err := s.DeliveriesFor(ctx, char)
	if err != nil || len(ds) != 2 || ds[0].ItemID != "isik_perisi_30" || ds[0].Count != 1 {
		t.Fatalf("iki teslimat olmalı: %+v %v", ds, err)
	}
	var moves int
	if err := pool.QueryRow(ctx, `SELECT count(*) FROM store_ledger WHERE account_id = $1`, acc).Scan(&moves); err != nil || moves != 3 {
		t.Fatalf("hareket sayısı %d, beklenen 3 (%v)", moves, err)
	}
	if _, _, err := s.SpendStore(ctx, acc, -5, "x", nil); err == nil {
		t.Fatal("eksi fiyat para kazandırmamalı")
	}
}
