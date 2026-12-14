// Package app, sunucu programlarının ortak başlatma kodudur (log, ayar, sinyal).
package app

import (
	"context"
	"flag"
	"fmt"
	"log/slog"
	"os"
	"os/signal"
	"syscall"

	"mmo/internal/config"
)

// Setup bayrakları okur, ayarı yükler ve Ctrl+C / servis durdurma sinyalinde iptal olan bir ctx döner.
func Setup(name string) (context.Context, context.CancelFunc, config.Config, *slog.Logger) {
	cfgPath := flag.String("config", "config.yaml", "ayar dosyası")
	debug := flag.Bool("debug", false, "ayrıntılı log")
	flag.Parse()

	level := slog.LevelInfo
	if *debug {
		level = slog.LevelDebug
	}
	log := slog.New(slog.NewTextHandler(os.Stdout, &slog.HandlerOptions{Level: level})).With("sunucu", name)
	slog.SetDefault(log)

	cfg, err := config.Load(*cfgPath)
	if err != nil {
		fmt.Fprintln(os.Stderr, "HATA:", err)
		os.Exit(1)
	}
	// os.Interrupt Windows'ta Ctrl+C'yi, SIGTERM Linux'ta systemd/docker durdurmasını karşılar.
	ctx, cancel := signal.NotifyContext(context.Background(), os.Interrupt, syscall.SIGTERM)
	return ctx, cancel, cfg, log
}

func Fatal(log *slog.Logger, msg string, err error) {
	log.Error(msg, "hata", err)
	os.Exit(1)
}
