package netx

import (
	"errors"
	"net"
	"net/netip"
	"sync"
	"time"
)

// Listener, bağlantı sayısını sınırlayan dinleyici: tek bir adres (ya da bir bot ağı) binlerce boş bağlantı açıp
// sunucunun belleğini ve soket hakkını tüketemesin. Sınırı aşan bağlantı hiç okunmadan kapatılır.
//
// perIP: bir adresten aynı anda açık bağlantı. Mobil operatörler çok sayıda telefonu tek adresin arkasına koyar,
// bu yüzden geniş tutulmalı. Sunucunun kendisinden (127.0.0.1) gelenlere uygulanmaz: bot testleri. 0: sınır yok.
type Listener struct {
	net.Listener
	perIP, total int

	mu     sync.Mutex
	open   int
	byAddr map[netip.Prefix]int
}

func NewListener(ln net.Listener, perIP, total int) *Listener {
	return &Listener{Listener: ln, perIP: perIP, total: total, byAddr: map[netip.Prefix]int{}}
}

// maxAcceptErrors: Accept art arda bu kadar hata verirse (yaklaşık 30 sn) dinleyici bozulmuş sayılır.
const maxAcceptErrors = 300

// Accept, sınırlar içindeki sıradaki bağlantıyı verir. Geçici hatalar (açık dosya sınırı gibi) sunucuyu durdurmaz.
func (l *Listener) Accept() (net.Conn, error) {
	for fails := 0; ; {
		nc, err := l.Listener.Accept()
		if err != nil {
			if fails++; errors.Is(err, net.ErrClosed) || fails > maxAcceptErrors {
				return nil, err
			}
			time.Sleep(100 * time.Millisecond)
			continue
		}
		fails = 0
		key, local := addrKey(nc.RemoteAddr())
		if !l.acquire(key, local) {
			nc.Close()
			continue
		}
		return &limitedConn{Conn: nc, release: func() { l.release(key) }}, nil
	}
}

func (l *Listener) acquire(key netip.Prefix, local bool) bool {
	l.mu.Lock()
	defer l.mu.Unlock()
	if l.total > 0 && l.open >= l.total || !local && l.perIP > 0 && l.byAddr[key] >= l.perIP {
		return false
	}
	l.open++
	l.byAddr[key]++
	return true
}

func (l *Listener) release(key netip.Prefix) {
	l.mu.Lock()
	defer l.mu.Unlock()
	l.open--
	if l.byAddr[key]--; l.byAddr[key] <= 0 {
		delete(l.byAddr, key)
	}
}

// addrKey: IPv4'te adresin kendisi, IPv6'da /64 (bir ev bağlantısı bütün /64'e sahiptir).
func addrKey(a net.Addr) (key netip.Prefix, local bool) {
	ap, err := netip.ParseAddrPort(a.String())
	if err != nil {
		return netip.Prefix{}, false
	}
	ip := ap.Addr().Unmap().WithZone("")
	bits := ip.BitLen()
	if ip.Is6() {
		bits = 64
	}
	key, _ = ip.Prefix(bits)
	return key, ip.IsLoopback()
}

// limitedConn, kapanınca hakkını bir kez geri verir.
type limitedConn struct {
	net.Conn
	once    sync.Once
	release func()
}

func (c *limitedConn) Close() error {
	err := c.Conn.Close()
	c.once.Do(c.release)
	return err
}

func (c *limitedConn) SetNoDelay(v bool) error {
	if tc, ok := c.Conn.(*net.TCPConn); ok {
		return tc.SetNoDelay(v)
	}
	return nil
}

func (c *limitedConn) SetKeepAlive(v bool) error {
	if tc, ok := c.Conn.(*net.TCPConn); ok {
		return tc.SetKeepAlive(v)
	}
	return nil
}

func (c *limitedConn) SetKeepAlivePeriod(d time.Duration) error {
	if tc, ok := c.Conn.(*net.TCPConn); ok {
		return tc.SetKeepAlivePeriod(d)
	}
	return nil
}
