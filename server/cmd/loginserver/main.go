// loginserver: hesap girişi, karakter listesi ve oyun sunucusuna yönlendirme.
package main

import (
	"net"

	"mmo/internal/app"
	"mmo/internal/db"
	"mmo/internal/gamedata"
	"mmo/internal/login"
	"mmo/internal/netx"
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

	// Yeni karakterler şehrin dirilme noktasında doğar (genel.yaml → sehir); okunamazsa config'teki start_x/start_z.
	if x, z, yaw, ok := gamedata.CityPos(cfg.Game.DataDir); ok {
		cfg.Login.StartX, cfg.Login.StartZ, cfg.Login.StartYaw = x, z, yaw
	}
	log.Info("yeni karakterlerin doğduğu yer", "x", cfg.Login.StartX, "z", cfg.Login.StartZ)

	gmNames, err := gamedata.GMNames(cfg.Game.DataDir)
	if err != nil {
		log.Warn("GM adları okunamadı, bu adlar korunmuyor", "hata", err)
	}

	ln, err := net.Listen("tcp", cfg.Login.Listen)
	if err != nil {
		app.Fatal(log, "port açılamadı", err)
	}
	log.Info("login sunucusu hazır", "adres", cfg.Login.Listen,
		"oyun_sunucusu", cfg.Login.GamePublicHost, "oyun_portu", cfg.Login.GamePublicPort)

	srv := login.NewServer(cfg, store.New(pool), sessions, log)
	srv.GMNames = gmNames
	if err := srv.Serve(ctx, netx.NewListener(ln, cfg.Login.MaxConnsPerIP, cfg.Login.MaxConns)); err != nil {
		app.Fatal(log, "sunucu durdu", err)
	}
	log.Info("login sunucusu kapandı")
}
