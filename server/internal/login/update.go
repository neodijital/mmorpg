package login

// Uygulama güncellemesi: telefonlar oyunun yeni sürümünü login portundan (7000) HTTP ile öğrenir ve indirir.
// Ayrı bir port açmaya gerek kalmasın diye aynı port kullanılır: bağlantının ilk baytları "GET " / "HEAD"
// ise HTTP, değilse oyun protokolü (4 baytlık uzunluk + protobuf) sayılır.
//
//   GET /surum            → {"kod":3,"ad":"0.3.0","boyut":44395345,"dosya":"/indir/diyarlar-0.3.0-3.apk"}
//   GET /indir/<dosya>    → APK dosyası (yarıda kalan indirme devam ettirilebilir)
//   GET /fark/<dosya>     → APK'nın dökümü: telefon yalnız değişen parçaları indirsin (fark.go)
//
// APK'lar update_dir klasöründe (varsayılan server\guncelleme) "diyarlar-<ad>-<kod>.apk" adıyla durur;
// en büyük kodlu olan en yeni sürüm sayılır.

import (
	"bufio"
	"context"
	"encoding/json"
	"net"
	"net/http"
	"os"
	"path/filepath"
	"regexp"
	"strconv"
	"sync"
	"time"

	"mmo/internal/netx"
)

var apkName = regexp.MustCompile(`^diyarlar-(\d+\.\d+\.\d+)-(\d+)\.apk$`)

type apkInfo struct {
	Code int    `json:"kod"`
	Name string `json:"ad"`
	Size int64  `json:"boyut"`
	Path string `json:"dosya"`
	file string
}

// latestAPK, klasördeki en yeni APK'yı bulur (yoksa ok=false).
func latestAPK(dir string) (apkInfo, bool) {
	entries, err := os.ReadDir(dir)
	if err != nil {
		return apkInfo{}, false
	}
	var best apkInfo
	for _, e := range entries {
		m := apkName.FindStringSubmatch(e.Name())
		if m == nil || e.IsDir() {
			continue
		}
		code, _ := strconv.Atoi(m[2])
		if code <= best.Code {
			continue
		}
		fi, err := e.Info()
		if err != nil {
			continue
		}
		best = apkInfo{Code: code, Name: m[1], Size: fi.Size(), Path: "/indir/" + e.Name(), file: filepath.Join(dir, e.Name())}
	}
	return best, best.Code > 0
}

func (s *Server) updateHandler() http.Handler {
	mux := http.NewServeMux()
	mux.HandleFunc("/surum", func(w http.ResponseWriter, r *http.Request) {
		info, ok := latestAPK(s.cfg.Login.UpdateDir)
		w.Header().Set("Cache-Control", "no-store")
		if !ok {
			http.Error(w, "güncelleme yok", http.StatusNotFound)
			return
		}
		go s.fark.get(info.file) // döküm, telefon istemeden hazır olsun
		w.Header().Set("Content-Type", "application/json")
		json.NewEncoder(w).Encode(info)
	})
	mux.HandleFunc("/fark/", s.serveFark)
	mux.HandleFunc("/indir/", func(w http.ResponseWriter, r *http.Request) {
		name := filepath.Base(r.URL.Path)
		if !apkName.MatchString(name) {
			http.NotFound(w, r)
			return
		}
		f, err := os.Open(filepath.Join(s.cfg.Login.UpdateDir, name))
		if err != nil {
			http.NotFound(w, r)
			return
		}
		defer f.Close()
		fi, err := f.Stat()
		if err != nil {
			http.NotFound(w, r)
			return
		}
		w.Header().Set("Content-Type", "application/vnd.android.package-archive")
		w.Header().Set("Content-Disposition", `attachment; filename="`+name+`"`)
		http.ServeContent(w, r, name, fi.ModTime(), f)
	})
	return mux
}

// route, bağlantının ilk baytlarına bakıp HTTP mi oyun protokolü mü olduğuna karar verir.
func (s *Server) route(ctx context.Context, nc net.Conn) {
	br := bufio.NewReaderSize(nc, 4096)
	nc.SetReadDeadline(time.Now().Add(15 * time.Second))
	head, err := br.Peek(4)
	nc.SetReadDeadline(time.Time{})
	if err != nil {
		nc.Close()
		return
	}
	pc := &peekedConn{Conn: nc, r: br}
	if string(head) == "GET " || string(head) == "HEAD" {
		s.httpOnce.Do(func() { s.startHTTP(ctx) })
		s.httpConns.push(pc)
		return
	}
	s.handleConn(ctx, netx.NewConn(pc))
}

func (s *Server) startHTTP(ctx context.Context) {
	s.httpConns = &chanListener{ch: make(chan net.Conn, 64), done: make(chan struct{})}
	srv := &http.Server{
		Handler:           s.updateHandler(),
		ReadHeaderTimeout: 10 * time.Second,
		IdleTimeout:       30 * time.Second,
	}
	go func() {
		<-ctx.Done()
		srv.Close()
	}()
	go srv.Serve(s.httpConns)
}

// peekedConn, baştaki okunmuş baytları kaybetmeden okumaya devam eder.
type peekedConn struct {
	net.Conn
	r *bufio.Reader
}

func (c *peekedConn) Read(p []byte) (int, error) { return c.r.Read(p) }

// chanListener, elle verilen bağlantıları http.Server'a dinleyici gibi sunar.
type chanListener struct {
	ch   chan net.Conn
	done chan struct{}
	once sync.Once
}

func (l *chanListener) push(c net.Conn) {
	select {
	case l.ch <- c:
	case <-l.done:
		c.Close()
	}
}

func (l *chanListener) Accept() (net.Conn, error) {
	select {
	case c := <-l.ch:
		return c, nil
	case <-l.done:
		return nil, net.ErrClosed
	}
}

func (l *chanListener) Close() error {
	l.once.Do(func() { close(l.done) })
	return nil
}

func (l *chanListener) Addr() net.Addr { return &net.TCPAddr{} }
