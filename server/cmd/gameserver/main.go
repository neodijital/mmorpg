// gameserver: harita, oyuncular, hareket, sohbet (ileride NPC ve dövüş).
package main

import (
	_ "expvar" // /debug/vars
	"net"
	"net/http"
	_ "net/http/pprof" // /debug/pprof (performans analizi)
	"time"

	"mmo/internal/app"
	"mmo/internal/db"
	"mmo/internal/game"
	"mmo/internal/session"
	"mmo/internal/store"
)

func main() {
	ctx, cancel, cfg, log := app.Setup("game")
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

	st := store.New(pool)
	saver := game.NewSaver(st, log)
	stopSaver := make(chan struct{})
	go saver.Run(stopSaver)

	gc := cfg.Game
	stats := game.NewStats()
	world := game.NewWorld(game.WorldConfig{
		MapID: gc.MapID, MinX: gc.MapMinX, MinZ: gc.MapMinZ, MaxX: gc.MapMaxX, MaxZ: gc.MapMaxZ,
		CellSize: gc.AOICellSize, TickRate: gc.TickRate, MoveSpeed: gc.MoveSpeed,
		MaxPlayers: gc.MaxPlayers, ResumeGrace: gc.ResumeGrace.Duration,
		SaveInterval: gc.SaveInterval.Duration, ChatCooldown: gc.ChatCooldown.Duration,
	}, saver, stats, log)

	worldDone := make(chan struct{})
	go func() {
		world.Run(ctx)
		close(worldDone)
	}()

	if gc.DebugListen != "" {
		go func() {
			log.Info("izleme adresi", "url", "http://"+gc.DebugListen+"/debug/vars")
			if err := http.ListenAndServe(gc.DebugListen, nil); err != nil {
				log.Warn("izleme adresi açılamadı", "hata", err)
			}
		}()
	}

	ln, err := net.Listen("tcp", gc.Listen)
	if err != nil {
		app.Fatal(log, "port açılamadı", err)
	}
	log.Info("oyun sunucusu hazır", "adres", gc.Listen, "tick", gc.TickRate, "harita", gc.MapID)

	srv := &game.Server{
		World: world, Store: st, Sessions: sessions, Log: log, Stats: stats,
		IdleTimeout: gc.IdleTimeout.Duration, MaxPPS: gc.MaxPacketsPerSecond,
		MinVersion: cfg.MinClientVersion,
	}
	if err := srv.Serve(ctx, ln); err != nil {
		log.Error("sunucu durdu", "hata", err)
		cancel()
	}

	// Kapanış: dünya herkesi kaydetme kuyruğuna atar, sonra kuyruk boşaltılır.
	select {
	case <-worldDone:
	case <-time.After(10 * time.Second):
		log.Warn("dünya zamanında kapanmadı")
	}
	close(stopSaver)
	done := make(chan struct{})
	go func() { saver.Wait(); close(done) }()
	select {
	case <-done:
	case <-time.After(30 * time.Second):
		log.Error("kayıtlar 30 sn içinde bitmedi")
	}
	log.Info("oyun sunucusu kapandı")
}
