// loginserver: hesap girişi, karakter listesi ve oyun sunucusuna yönlendirme.
package main

import (
	"net"

	"mmo/internal/app"
	"mmo/internal/db"
	"mmo/internal/login"
	"mmo/internal/session"
	"mmo/internal/store"
)

func main() {
	ctx, cancel, cfg, log := app.Setup("login")
	defer cancel()

	pool, err := db.Open(ctx, cfg.Database.URL, cfg.Database.MaxConns)
	if err != nil {
		app.Fatal(log, "veritabanı", err)
	}
	defer pool.Close()
	if err := db.Migrate(ctx, pool); err != nil {
		app.Fatal(log, "veritabanı göçü", err)
	}
	sessions, err := session.Open(ctx, cfg.Redis.Addr, cfg.Redis.Password, cfg.Redis.DB)
	if err != nil {
		app.Fatal(log, "redis", err)
	}
	defer sessions.Close()

	ln, err := net.Listen("tcp", cfg.Login.Listen)
	if err != nil {
		app.Fatal(log, "port açılamadı", err)
	}
	log.Info("login sunucusu hazır", "adres", cfg.Login.Listen,
		"oyun_sunucusu", cfg.Login.GamePublicHost, "oyun_portu", cfg.Login.GamePublicPort)

	srv := login.NewServer(cfg, store.New(pool), sessions, log)
	if err := srv.Serve(ctx, ln); err != nil {
		app.Fatal(log, "sunucu durdu", err)
	}
	log.Info("login sunucusu kapandı")
}
