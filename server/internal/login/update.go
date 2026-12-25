package login

// Uygulama güncellemesi: telefonlar oyunun yeni sürümünü login portundan (7000) HTTP ile öğrenir ve indirir.
// Ayrı bir port açmaya gerek kalmasın diye aynı port kullanılır: bağlantının ilk baytları "GET " / "HEAD"
// ise HTTP, değilse oyun protokolü (4 baytlık uzunluk + protobuf) sayılır.
//
//   GET /surum            → {"kod":3,"ad":"0.3.0","boyut":44395345,"dosya":"/indir/elvoras-0.3.0-3.apk"}
//   GET /durum            → sunucu güncellemesinin son durumu (scripts/auto-update.ps1 → durum.txt)
//   GET /indir/<dosya>    → APK dosyası (yarıda kalan indirme devam ettirilebilir)
//   GET /fark/<dosya>     → APK'nın dökümü: telefon yalnız değişen parçaları indirsin (fark.go)
//   öbür adresler         → oyunun resmî sitesi (web.go)
//
// APK'lar update_dir klasöründe (varsayılan server\guncelleme) "elvoras-<ad>-<kod>.apk" adıyla durur;
// en büyük kodlu olan en yeni sürüm sayılır.

import (
	"bufio"
	"context"
	"encoding/json"
	"net"
	"net/http"
	"os"
	"path/filepath"
	"sync"
	"time"

	"mmo/internal/apk"
	"mmo/internal/netx"
)

func (s *Server) updateHandler() http.Handler {
	mux := http.NewServeMux()
	mux.HandleFunc("/surum", func(w http.ResponseWriter, r *http.Request) {
		info, ok := apk.Latest(s.cfg.Login.UpdateDir)
		w.Header().Set("Cache-Control", "no-store")
		if !ok {
			http.Error(w, "güncelleme yok", http.StatusNotFound)
			return
		}
		go s.fark.get(info.File) // döküm, telefon istemeden hazır olsun
		w.Header().Set("Content-Type", "application/json")
		json.NewEncoder(w).Encode(info)
	})
	mux.HandleFunc("/fark/", s.serveFark)
	mux.HandleFunc("/durum", func(w http.ResponseWriter, r *http.Request) {
		b, err := os.ReadFile(filepath.Join(s.cfg.Login.UpdateDir, "durum.txt"))
		if err != nil {
			http.NotFound(w, r)
			return
		}
		w.Header().Set("Content-Type", "text/plain; charset=utf-8")
		w.Header().Set("Cache-Control", "no-store")
		w.Write(b)
	})
	site := s.webHandler()
	mux.Handle("/", site)
	mux.Handle("/indir", site) // yoksa aşağıdaki /indir/ klasörüne yönlenirdi
	mux.HandleFunc("/indir/", func(w http.ResponseWriter, r *http.Request) {
		name := filepath.Base(r.URL.Path)
		if !apk.AdGecerli(name) {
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
	if h := string(head); h == "GET " || h == "HEAD" || h == "POST" {
		s.httpOnce.Do(func() { s.startHTTP(ctx) })
		s.httpConns.push(&httpConn{pc})
		return
	}
	s.handleConn(ctx, netx.NewConn(pc))
}

func (s *Server) startHTTP(ctx context.Context) {
	s.httpConns = &chanListener{ch: make(chan net.Conn, 64), done: make(chan struct{})}
	srv := s.httpServer()
	go func() {
		<-ctx.Done()
		srv.Close()
	}()
	go srv.Serve(s.httpConns)
}

// httpServer: iki dinleyici (login portu ve sitenin yerel adresi) aynı sayfaları verir.
func (s *Server) httpServer() *http.Server {
	s.httpHazir.Do(func() { s.httpHandler = s.updateHandler() })
	return &http.Server{Handler: s.httpHandler, ReadHeaderTimeout: 10 * time.Second, IdleTimeout: 30 * time.Second}
}

// peekedConn, baştaki okunmuş baytları kaybetmeden okumaya devam eder.
type peekedConn struct {
	net.Conn
	r *bufio.Reader
}

func (c *peekedConn) Read(p []byte) (int, error) { return c.r.Read(p) }

// httpConn: indirmeyi başlatıp okumayı bırakan istemci bağlantıyı sonsuza kadar açık tutamasın. Her yazmanın süresi
// vardır; yavaş ama ilerleyen indirme kesilmez.
type httpConn struct{ *peekedConn }

const httpYazmaSuresi = 60 * time.Second

func (c *httpConn) Write(p []byte) (int, error) {
	_ = c.SetWriteDeadline(time.Now().Add(httpYazmaSuresi))
	return c.peekedConn.Write(p)
}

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
