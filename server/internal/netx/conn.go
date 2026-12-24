// Package netx, TCP üzerinde uzunluk önekli Protobuf paketlerini taşır.
//
// Kablo formatı: [4 bayt uzunluk, big-endian][Envelope baytları]
package netx

import (
	"bufio"
	"encoding/binary"
	"errors"
	"fmt"
	"io"
	"net"
	"sync"
	"sync/atomic"
	"time"

	"google.golang.org/protobuf/proto"

	"mmo/internal/pb"
)

const (
	// İstemciden gelebilecek en büyük paket. Daha büyüğü saldırı sayılır.
	MaxInboundPacket = 16 * 1024
	// Sunucudan gidebilecek en büyük paket (kalabalık bölgede WorldUpdate büyüyebilir).
	MaxOutboundPacket = 1024 * 1024

	sendQueueSize = 512
	writeTimeout  = 10 * time.Second
	burstSeconds  = 6
)

var ErrPacketTooLarge = errors.New("paket çok büyük")

// ReadPacket bir paketi okur ve çözer.
func ReadPacket(r io.Reader, maxSize int, buf []byte) (*pb.Envelope, []byte, error) {
	var hdr [4]byte
	if _, err := io.ReadFull(r, hdr[:]); err != nil {
		return nil, buf, err
	}
	n := int(binary.BigEndian.Uint32(hdr[:]))
	if n > maxSize {
		return nil, buf, fmt.Errorf("%w: %d bayt", ErrPacketTooLarge, n)
	}
	if cap(buf) < n {
		buf = make([]byte, n)
	}
	buf = buf[:n]
	if _, err := io.ReadFull(r, buf); err != nil {
		return nil, buf, err
	}
	env := &pb.Envelope{}
	if err := proto.Unmarshal(buf, env); err != nil {
		return nil, buf, fmt.Errorf("bozuk paket: %w", err)
	}
	return env, buf, nil
}

// AppendPacket paketi uzunluk önekiyle dst'nin sonuna ekler.
func AppendPacket(dst []byte, env *pb.Envelope) ([]byte, error) {
	start := len(dst)
	dst = append(dst, 0, 0, 0, 0)
	dst, err := proto.MarshalOptions{}.MarshalAppend(dst, env)
	if err != nil {
		return dst[:start], err
	}
	n := len(dst) - start - 4
	if n > MaxOutboundPacket {
		return dst[:start], ErrPacketTooLarge
	}
	binary.BigEndian.PutUint32(dst[start:], uint32(n))
	return dst, nil
}

// Conn, bir istemci bağlantısıdır. Send engellemez: paketler kuyruğa girer
// ve ayrı bir goroutine tarafından yazılır. Kuyruk dolarsa (istemci çok yavaşsa)
// bağlantı kapatılır; böylece tek bir yavaş telefon sunucuyu yavaşlatamaz.
type Conn struct {
	nc     net.Conn
	sendCh chan *pb.Envelope
	done   chan struct{}
	once   sync.Once
	closed atomic.Bool
	okundu atomic.Int64 // son paketin geldiği an (Unix ns)

	RemoteIP string
}

func NewConn(nc net.Conn) *Conn {
	ip := nc.RemoteAddr().String()
	if host, _, err := net.SplitHostPort(ip); err == nil {
		ip = host
	}
	if tc, ok := nc.(interface {
		SetNoDelay(bool) error
		SetKeepAlive(bool) error
		SetKeepAlivePeriod(time.Duration) error
	}); ok {
		_ = tc.SetNoDelay(true)
		_ = tc.SetKeepAlive(true)
		_ = tc.SetKeepAlivePeriod(30 * time.Second)
	}
	c := &Conn{
		nc:       nc,
		sendCh:   make(chan *pb.Envelope, sendQueueSize),
		done:     make(chan struct{}),
		RemoteIP: ip,
	}
	go c.writeLoop()
	return c
}

// Send paketi kuyruğa koyar. Bağlantı kapalıysa veya kuyruk doluysa false döner.
func (c *Conn) Send(env *pb.Envelope) bool {
	if c.closed.Load() {
		return false
	}
	select {
	case c.sendCh <- env:
		return true
	default:
		c.Close()
		return false
	}
}

// SendAndClose son bir paket (ör. Kick) gönderir ve bağlantıyı kısa süre sonra kapatır.
func (c *Conn) SendAndClose(env *pb.Envelope) {
	if c.Send(env) {
		time.AfterFunc(500*time.Millisecond, c.Close)
		return
	}
	c.Close()
}

func (c *Conn) Close() {
	c.once.Do(func() {
		c.closed.Store(true)
		close(c.done)
		_ = c.nc.Close()
	})
}

func (c *Conn) Done() <-chan struct{} { return c.done }

func (c *Conn) IsClosed() bool { return c.closed.Load() }

func (c *Conn) writeLoop() {
	w := bufio.NewWriterSize(c.nc, 32*1024)
	var buf []byte
	for {
		select {
		case <-c.done:
			return
		case env := <-c.sendCh:
			buf = buf[:0]
			var err error
			buf, err = AppendPacket(buf, env)
			if err != nil {
				c.Close()
				return
			}
			// Kuyrukta bekleyen başka paket varsa onları da aynı yazmaya ekle.
		drain:
			for len(buf) < 64*1024 {
				select {
				case more := <-c.sendCh:
					if buf, err = AppendPacket(buf, more); err != nil {
						c.Close()
						return
					}
				default:
					break drain
				}
			}
			_ = c.nc.SetWriteDeadline(time.Now().Add(writeTimeout))
			if _, err := w.Write(buf); err != nil {
				c.Close()
				return
			}
			if err := w.Flush(); err != nil {
				c.Close()
				return
			}
		}
	}
}

// LastRead, istemciden son paketin geldiği an; hiç gelmediyse sıfır zaman.
func (c *Conn) LastRead() time.Time {
	if n := c.okundu.Load(); n != 0 {
		return time.Unix(0, n)
	}
	return time.Time{}
}

// ReadLoop paketleri okur ve her biri için handle'ı çağırır. idle süresince paket
// gelmezse bağlantı kapanır (istemci düzenli Ping göndermelidir).
// maxPerSecond > 0 ise ortalama bundan hızlı paket gönderen istemci atılır (burstSeconds saniyelik birikme payıyla).
func (c *Conn) ReadLoop(idle time.Duration, maxPerSecond int, handle func(*pb.Envelope) error) error {
	defer c.Close()
	r := bufio.NewReaderSize(c.nc, 16*1024)
	var buf []byte
	// Paket sınırı biriken haktır: mobil bağlantı birkaç saniye takılınca bekleyen paketler birlikte gelir, oyuncu
	// bunun için atılmaz. Ortalama yine saniyede maxPerSecond'ı geçemez.
	credit := float64(maxPerSecond * burstSeconds)
	last := time.Now()
	for {
		if idle > 0 {
			_ = c.nc.SetReadDeadline(time.Now().Add(idle))
		}
		env, b, err := ReadPacket(r, MaxInboundPacket, buf)
		buf = b
		if err != nil {
			return err
		}
		c.okundu.Store(time.Now().UnixNano())
		if maxPerSecond > 0 {
			now := time.Now()
			credit = min(credit+now.Sub(last).Seconds()*float64(maxPerSecond), float64(maxPerSecond*burstSeconds))
			last = now
			if credit--; credit < 0 {
				return errors.New("paket sınırı aşıldı")
			}
		}
		if err := handle(env); err != nil {
			return err
		}
	}
}
