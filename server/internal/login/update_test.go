package login

import (
	"context"
	"encoding/json"
	"io"
	"log/slog"
	"net"
	"net/http"
	"os"
	"path/filepath"
	"testing"
	"time"

	"mmo/internal/apk"
	"mmo/internal/config"
)

func TestUpdateOverLoginPort(t *testing.T) {
	dir := t.TempDir()
	os.WriteFile(filepath.Join(dir, "diyarlar-0.2.0-2.apk"), []byte("eski"), 0o644)
	os.WriteFile(filepath.Join(dir, "diyarlar-0.3.0-3.apk"), []byte("yeni-apk"), 0o644)
	os.WriteFile(filepath.Join(dir, "baska.txt"), []byte("x"), 0o644)

	cfg := config.Default()
	cfg.Login.UpdateDir = dir
	s := &Server{cfg: cfg, log: slog.New(slog.DiscardHandler)}
	ln, err := net.Listen("tcp", "127.0.0.1:0")
	if err != nil {
		t.Fatal(err)
	}
	ctx, cancel := context.WithCancel(context.Background())
	defer cancel()
	go func() {
		for {
			c, err := ln.Accept()
			if err != nil {
				return
			}
			go s.route(ctx, c)
		}
	}()
	defer ln.Close()
	base := "http://" + ln.Addr().String()
	cl := &http.Client{Timeout: 5 * time.Second}

	r, err := cl.Get(base + "/surum")
	if err != nil {
		t.Fatal(err)
	}
	var info apk.Info
	json.NewDecoder(r.Body).Decode(&info)
	r.Body.Close()
	if info.Code != 3 || info.Name != "0.3.0" || info.Path != "/indir/diyarlar-0.3.0-3.apk" || info.Size != 8 {
		t.Fatalf("sürüm bilgisi yanlış: %+v", info)
	}
	r, err = cl.Get(base + info.Path)
	if err != nil {
		t.Fatal(err)
	}
	body, _ := io.ReadAll(r.Body)
	r.Body.Close()
	if string(body) != "yeni-apk" {
		t.Fatalf("APK içeriği yanlış: %q", body)
	}
	for _, bad := range []string{"/indir/baska.txt", "/indir/..%2Fconfig.yaml"} {
		r, err = cl.Get(base + bad)
		if err != nil {
			t.Fatal(err)
		}
		r.Body.Close()
		if r.StatusCode != http.StatusNotFound {
			t.Fatalf("%s sunulmamalı: %d", bad, r.StatusCode)
		}
	}
}
