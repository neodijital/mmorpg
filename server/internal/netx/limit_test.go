package netx

import (
	"errors"
	"net"
	"testing"
	"time"
)

type fakeConn struct {
	net.Conn
	addr   string
	closed bool
}

func (c *fakeConn) RemoteAddr() net.Addr { a, _ := net.ResolveTCPAddr("tcp", c.addr); return a }
func (c *fakeConn) Close() error         { c.closed = true; return nil }

// fakeListener sıradaki bağlantıları (ya da hataları) verir, bitince kapanmış sayılır.
type fakeListener struct {
	net.Listener
	next []any
}

func (l *fakeListener) Accept() (net.Conn, error) {
	if len(l.next) == 0 {
		return nil, net.ErrClosed
	}
	n := l.next[0]
	l.next = l.next[1:]
	if err, ok := n.(error); ok {
		return nil, err
	}
	return n.(net.Conn), nil
}

func TestListenerLimits(t *testing.T) {
	a1, a2, a3 := &fakeConn{addr: "9.9.9.9:1"}, &fakeConn{addr: "9.9.9.9:2"}, &fakeConn{addr: "9.9.9.9:3"}
	b := &fakeConn{addr: "8.8.8.8:1"}
	fl := &fakeListener{next: []any{a1, a2, a3, errors.New("too many open files"), b}}
	l := NewListener(fl, 2, 3)
	c1, _ := l.Accept()
	l.Accept()
	c, err := l.Accept() // a3 reddedilir, geçici hata atlanır, b gelir
	if err != nil || c.RemoteAddr().String() != "8.8.8.8:1" || !a3.closed || a1.closed {
		t.Fatalf("aynı adresten 3. bağlantı kapatılmalı, başkası girmeli: %v %v", c, err)
	}
	// Toplam sınır (3) doldu; biri kapanınca yer açılır, iki kez kapatmak iki yer açmaz.
	d1, d2, d3 := &fakeConn{addr: "7.7.7.7:1"}, &fakeConn{addr: "6.6.6.6:1"}, &fakeConn{addr: "5.5.5.5:1"}
	fl.next = []any{d1}
	if _, err := l.Accept(); !errors.Is(err, net.ErrClosed) || !d1.closed {
		t.Fatal("toplam sınır aşılmamalı")
	}
	c1.Close()
	c1.Close()
	fl.next = []any{d2, d3}
	if _, err := l.Accept(); err != nil {
		t.Fatal(err)
	}
	if _, err := l.Accept(); !errors.Is(err, net.ErrClosed) || !d3.closed {
		t.Fatal("bir kapanış bir yer açmalı")
	}
}

// Sunucunun kendisinden gelen bağlantılar (bot testi) adres sınırına takılmaz; IPv6'da /64 tek adres sayılır.
func TestListenerAddrKey(t *testing.T) {
	l := NewListener(&fakeListener{next: []any{&fakeConn{addr: "127.0.0.1:1"}, &fakeConn{addr: "127.0.0.1:2"},
		&fakeConn{addr: "[2a00:1:2:3::1]:1"}, &fakeConn{addr: "[2a00:1:2:3::9]:1"}}}, 1, 0)
	n := 0
	for {
		if _, err := l.Accept(); err != nil {
			break
		}
		n++
	}
	if n != 3 {
		t.Fatalf("3 bağlantı girmeli: %d", n)
	}
}

// Sarılmış bağlantı gerçek sokette çalışır.
func TestListenerRealConn(t *testing.T) {
	ln, err := net.Listen("tcp", "127.0.0.1:0")
	if err != nil {
		t.Fatal(err)
	}
	l := NewListener(ln, 1, 1)
	defer l.Close()
	cl, err := net.Dial("tcp", ln.Addr().String())
	if err != nil {
		t.Fatal(err)
	}
	defer cl.Close()
	nc, err := l.Accept()
	if err != nil {
		t.Fatal(err)
	}
	c := NewConn(nc)
	c.Close()
	time.Sleep(10 * time.Millisecond)
	if l.open != 0 {
		t.Fatalf("kapanan bağlantı yerini geri vermeli: %d", l.open)
	}
}
