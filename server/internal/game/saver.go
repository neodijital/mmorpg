package game

import (
	"context"
	"log/slog"
	"sync"
	"time"

	"mmo/internal/store"
)

// Saver, karakter kayıtlarını dünya döngüsünü bekletmeden arka planda veritabanına yazar.
// Aynı karakter için kuyrukta birden fazla kayıt birikirse sadece en yenisi yazılır.
type Saver struct {
	store   *store.Store
	log     *slog.Logger
	mu      sync.Mutex
	pending map[int64]*store.Character
	order   []int64
	wake    chan struct{}
	done    chan struct{}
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

func (s *Saver) Save(c *store.Character) {
	s.mu.Lock()
	if _, ok := s.pending[c.ID]; !ok {
		s.order = append(s.order, c.ID)
	}
	s.pending[c.ID] = c
	s.mu.Unlock()
	select {
	case s.wake <- struct{}{}:
	default:
	}
}

func (s *Saver) next() *store.Character {
	s.mu.Lock()
	defer s.mu.Unlock()
	for len(s.order) > 0 {
		id := s.order[0]
		s.order = s.order[1:]
		if c, ok := s.pending[id]; ok {
			delete(s.pending, id)
			return c
		}
	}
	return nil
}

// Run, stop kapanana kadar kayıtları yazar; kapandıktan sonra kuyrukta kalanları da yazıp döner.
func (s *Saver) Run(stop <-chan struct{}) {
	defer close(s.done)
	for {
		for c := s.next(); c != nil; c = s.next() {
			s.write(c)
		}
		select {
		case <-s.wake:
		case <-stop:
			for c := s.next(); c != nil; c = s.next() {
				s.write(c)
			}
			return
		}
	}
}

// Wait, Run bitene kadar bekler.
func (s *Saver) Wait() { <-s.done }

func (s *Saver) write(c *store.Character) {
	for attempt := 1; attempt <= 3; attempt++ {
		ctx, cancel := context.WithTimeout(context.Background(), 5*time.Second)
		err := s.store.SaveCharacterState(ctx, c)
		cancel()
		if err == nil {
			return
		}
		s.log.Error("karakter kaydedilemedi", "id", c.ID, "deneme", attempt, "hata", err)
		time.Sleep(time.Duration(attempt) * 200 * time.Millisecond)
	}
}
