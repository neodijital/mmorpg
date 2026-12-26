// gameserver: harita, oyuncular, hareket, sohbet, canavarlar, dövüş, eşya, pazar.
package main

import (
	_ "expvar" // /debug/vars
	"flag"
	"fmt"
	"net"
	"net/http"
	_ "net/http/pprof" // /debug/pprof (performans analizi)
	"os"
	"sync/atomic"
	"time"

	"mmo/internal/app"
	"mmo/internal/db"
	"mmo/internal/game"
	"mmo/internal/gamedata"
	"mmo/internal/magaza"
	"mmo/internal/netx"
	"mmo/internal/session"
	"mmo/internal/store"
)

func main() {
	checkData := flag.Bool("check-data", false, "sadece oyun verisini (data klasörü) kontrol et ve çık")
	ctx, cancel, cfg, log := app.Setup("game")
	defer cancel()

	data, err := gamedata.Load(cfg.Game.DataDir)
	if err != nil {
		fmt.Println("OYUN VERİSİNDE HATA (" + cfg.Game.DataDir + " klasörü):")
		fmt.Println(err)
		app.Fatal(log, "oyun verisi okunamadı", err)
	}
	// Oyunu durdurmayan uyarılar (ör. modeli henüz olmadığı için atlanan işaret yapıları).
	for _, u := range data.Uyarilar {
		log.Warn("oyun verisi uyarısı", "uyari", u)
	}
	if *checkData {
		for _, u := range data.Uyarilar {
			fmt.Println("Uyarı:", u)
		}
		for _, h := range data.Maps {
			b, hs := h.Terrain.Fingerprint()
			fmt.Printf("Arazi %d (%s): parmak izi %d %.6f\n", h.ID, h.Ad, b, hs)
		}
		for _, it := range data.ItemOrder { // Jungle taşları: hangi seviyeden ne kadar şans
			b := data.Boxes[it.Kod]
			if b == nil || b.Rastgele == nil {
				continue
			}
			r := b.Rastgele
			var band [4]float64
			var nadir, uniq float64
			for i, x := range r.Items {
				p := r.Weights[i] / r.Total * 100
				band[min(max(int(x.Seviye)-1, 0)/15, 3)] += p
				if x.Nadir {
					nadir += p
				}
				if x.Unique {
					uniq += p
				}
			}
			fmt.Printf("%s (%d eşya): seviye 1-15 %%%.1f, 16-30 %%%.1f, 31-45 %%%.1f, 46-60 %%%.1f · nadir %%%.2f · unique %%%.2f\n",
				it.Ad, len(r.Items), band[0], band[1], band[2], band[3], nadir, uniq)
		}
		fmt.Printf("Oyun verisi sorunsuz: %d eşya, %d skill, %d canavar türü, %d bölge, en yüksek seviye %d.\n",
			len(data.Items), len(data.Skills), len(data.Monsters), len(data.Areas), data.MaxLevel)
		return
	}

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
		Data: data,
	}, saver, stats, log)
	perf := game.NewPerfWriter(st, gc.PerfRetention.Duration, log)
	stopPerf := make(chan struct{})
	go perf.Run(stopPerf)
	world.SetPerf(perf)
	world.Populate()
	listings, maxListing, err := st.LoadMarket(ctx)
	if err != nil {
		app.Fatal(log, "pazar okunamadı", err)
	}
	world.LoadMarket(listings, maxListing)
	sales, err := st.RecentSales(ctx, 20000)
	if err != nil {
		app.Fatal(log, "pazar satışları okunamadı", err)
	}
	world.LoadSales(sales)
	mails, maxMail, err := st.LoadMail(ctx)
	if err != nil {
		app.Fatal(log, "posta okunamadı", err)
	}
	world.LoadMail(mails, maxMail)
	world.SetCharLookup(st.LookupChar)
	world.SetModStore(st)
	world.SetStoreDB(st)
	briefs, err := st.SellerBriefs(ctx, world.SellerIDs())
	if err != nil {
		app.Fatal(log, "pazar tezgâhları okunamadı", err)
	}
	sellers := make(map[int64]game.SellerInfo, len(briefs))
	for id, b := range briefs {
		sellers[id] = game.SellerInfo{Class: b.Class, Faction: b.Faction, Level: b.Level, Title: b.Title}
	}
	world.LoadStalls(sellers)
	ws, err := st.LoadWorldState(ctx)
	if err != nil {
		app.Fatal(log, "dünya durumu okunamadı", err)
	}
	world.LoadWorldState(ws)
	clans, clanMembers, clanOrphans, err := st.LoadClans(ctx)
	if err != nil {
		app.Fatal(log, "klanlar okunamadı", err)
	}
	world.LoadClans(clans, clanMembers, clanOrphans)
	now := time.Now()
	week := game.PvPWeek(now)
	// Sunucu pazartesi 00:00'da kapalıydıysa geçen haftanın PvP ödülü şimdi verilir.
	if prev := game.PvPWeek(now.AddDate(0, 0, -7)); world.PvPAwardedWeek() != prev && world.PvPAwardedWeek() != week {
		last, err := st.PvPWeek(ctx, prev)
		if err != nil {
			app.Fatal(log, "geçen haftanın PvP sıralaması okunamadı", err)
		}
		world.AwardPvPWeek(prev, last, now)
	}
	pvp, err := st.PvPWeek(ctx, week)
	if err != nil {
		app.Fatal(log, "PvP sıralaması okunamadı", err)
	}
	world.LoadPvPRanking(week, pvp)

	world.SurumIzle(ctx, cfg.Login.UpdateDir) // eski uygulamayla oynanmasın (surum.go)
	world.PanelIzle(ctx, st)

	// Mağaza: anahtar bozuksa oyun yine açılır, yalnız satış kapalı kalır.
	if gp := cfg.GooglePlay; gp.KeyFile != "" {
		if g, err := magaza.NewGoogle(gp.KeyFile, gp.Package); err != nil {
			log.Error("mağaza kapalı", "hata", err)
		} else {
			shop := &magaza.Service{Google: g, Store: st, Shop: data.Shop, Log: log}
			world.SetStorePay(shop)
			go shop.Run(ctx)
		}
	}

	worldDone := make(chan struct{})
	var worldFailed atomic.Bool
	go func() {
		world.Run(ctx)
		if ctx.Err() == nil { // dünya kendisi durdu (art arda panik): süreç de kapansın, servis yeniden başlatsın
			worldFailed.Store(true)
			cancel()
		}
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
	if err := srv.Serve(ctx, netx.NewListener(ln, gc.MaxConnsPerIP, gc.MaxPlayers+gc.MaxPlayers/2+100)); err != nil {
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
	close(stopPerf)
	done := make(chan struct{})
	go func() { saver.Wait(); perf.Wait(); close(done) }()
	select {
	case <-done:
	case <-time.After(30 * time.Second):
		log.Error("kayıtlar 30 sn içinde bitmedi")
	}
	log.Info("oyun sunucusu kapandı")
	if worldFailed.Load() {
		os.Exit(1)
	}
}
