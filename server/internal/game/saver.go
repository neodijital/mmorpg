package game

import (
	"context"
	"errors"
	"log/slog"
	"slices"
	"sync"
	"sync/atomic"
	"time"

	"github.com/jackc/pgx/v5/pgconn"

	"mmo/internal/store"
)

// Saver, karakter kayıtlarını ve pazar işlemlerini dünya döngüsünü bekletmeden arka planda
// veritabanına yazar. Kayıtlar geldiği sırayla yazılır. Aynı karakter için kuyrukta birden fazla
// kayıt birikirse sadece en yenisi yazılır; bir pazar işlemi o karakterin güncel hâlini de
// taşıdığı için, işlemden önce kuyrukta bekleyen eski kaydı siler.
type Saver struct {
	store   *store.Store
	log     *slog.Logger
	mu      sync.Mutex
	pending map[int64]*store.Character
	order   []saverEntry
	wake    chan struct{}
	done    chan struct{}
	// stopping: sunucu kapanıyor; ulaşılamayan veritabanı uzun beklenmez.
	stopping atomic.Bool
}

// saverOutage: veritabanına ulaşılamazken bir kaydın en uzun deneme süresi.
const saverOutage = 10 * time.Minute

type saverEntry struct {
	charID int64
	op     *store.MarketOp
}

func NewSaver(st *store.Store, log *slog.Logger) *Saver {
	return &Saver{
		store:   st,
		log:     log,
		pending: make(map[int64]*store.Character),
		wake:    make(chan struct{}, 1),
		done:    make(chan struct{}),
	}
}

func (s *Saver) signal() {
	select {
	case s.wake <- struct{}{}:
	default:
	}
}

func (s *Saver) Save(c *store.Character) {
	s.mu.Lock()
	if _, ok := s.pending[c.ID]; !ok {
		s.order = append(s.order, saverEntry{charID: c.ID})
	}
	s.pending[c.ID] = c
	s.mu.Unlock()
	s.signal()
}

// Market, bir pazar işlemini kuyruğa ekler.
func (s *Saver) Market(op *store.MarketOp) {
	s.mu.Lock()
	for _, c := range op.Chars {
		if _, ok := s.pending[c.ID]; !ok {
			continue
		}
		delete(s.pending, c.ID) // işlem daha yeni hâli taşıyor
		// Sıradaki yeri de silinir: kalsaydı bundan sonraki kayıt o eski yere geçer, işlemden önce yazılır ve
		// işlemin taşıdığı daha eski hâl üstüne yazılırdı.
		s.order = slices.DeleteFunc(s.order, func(e saverEntry) bool { return e.op == nil && e.charID == c.ID })
	}
	s.order = append(s.order, saverEntry{op: op})
	s.mu.Unlock()
	s.signal()
}

func (s *Saver) next() (*store.Character, *store.MarketOp, bool) {
	s.mu.Lock()
	defer s.mu.Unlock()
	for len(s.order) > 0 {
		e := s.order[0]
		s.order = s.order[1:]
		if e.op != nil {
			return nil, e.op, true
		}
		if c, ok := s.pending[e.charID]; ok {
			delete(s.pending, e.charID)
			return c, nil, true
		}
	}
	return nil, nil, false
}

func (s *Saver) drain() {
	for {
		c, op, ok := s.next()
		if !ok {
			return
		}
		if op != nil {
			s.writeOp(op)
		} else {
			s.write(c)
		}
	}
}

// Run, stop kapanana kadar kayıtları yazar; kapandıktan sonra kuyrukta kalanları da yazıp döner.
func (s *Saver) Run(stop <-chan struct{}) {
	defer close(s.done)
	go func() {
		<-stop
		s.stopping.Store(true)
	}()
	for {
		s.drain()
		select {
		case <-s.wake:
		case <-stop:
			s.drain()
			return
		}
	}
}

// Wait, Run bitene kadar bekler.
func (s *Saver) Wait() { <-s.done }

// retry, yazma başarılı olana kadar dener. Veritabanı isteği reddettiyse (kural ihlali vb.) 5 denemede bırakır: aynı
// istek yine reddedilir, sıradakiler beklemesin. Veritabanına ulaşılamıyorsa saverOutage boyunca dener; yoksa kısa bir
// kesintide pazar, banka ve posta işlemleri sessizce kaybolurdu. Kapanışta bekleme kısadır.
func (s *Saver) retry(what string, fn func(ctx context.Context) error) {
	start := time.Now()
	for attempt := 1; ; attempt++ {
		ctx, cancel := context.WithTimeout(context.Background(), 5*time.Second)
		err := fn(ctx)
		cancel()
		if err == nil {
			return
		}
		s.log.Error(what+" yazılamadı", "deneme", attempt, "hata", err)
		outage := !refusedByDB(err) && time.Since(start) < saverOutage && !s.stopping.Load()
		if attempt >= 5 && !outage {
			s.log.Error(what+" bırakıldı, kayıp olabilir", "deneme", attempt)
			return
		}
		time.Sleep(min(time.Duration(attempt)*300*time.Millisecond, 5*time.Second))
	}
}

// refusedByDB: veritabanı isteği anladı ve reddetti mi? Bağlantı (08), kaynak (53), yönetici kapatması ve açılış (57)
// ile kilit çakışması (40) hataları geçicidir, ret sayılmaz.
func refusedByDB(err error) bool {
	var pg *pgconn.PgError
	if !errors.As(err, &pg) || len(pg.Code) < 2 {
		return false
	}
	switch pg.Code[:2] {
	case "08", "40", "53", "57":
		return false
	}
	return true
}

func (s *Saver) write(c *store.Character) {
	s.retry("karakter", func(ctx context.Context) error { return s.store.SaveCharacterState(ctx, c) })
}

func (s *Saver) writeOp(op *store.MarketOp) {
	s.retry("pazar işlemi", func(ctx context.Context) error { return s.store.ApplyMarketOp(ctx, op) })
}
