// Package session, Redis'te tutulan kısa ömürlü oturum verisidir:
// login → oyun sunucusu geçiş jetonları ve hız sınırlama sayaçları.
package session

import (
	"context"
	"crypto/rand"
	"encoding/base64"
	"encoding/json"
	"errors"
	"fmt"
	"time"

	"github.com/redis/go-redis/v9"
)

var ErrInvalidToken = errors.New("geçersiz veya süresi dolmuş jeton")

type Store struct {
	rdb *redis.Client
}

func Open(ctx context.Context, addr, password string, db int) (*Store, error) {
	rdb := redis.NewClient(&redis.Options{Addr: addr, Password: password, DB: db})
	if err := rdb.Ping(ctx).Err(); err != nil {
		return nil, fmt.Errorf("Redis'e bağlanılamadı (%s): %w", addr, err)
	}
	return &Store{rdb: rdb}, nil
}

func (s *Store) Close() error { return s.rdb.Close() }

// NewToken tahmin edilemez rastgele bir jeton üretir.
func NewToken() string {
	var b [24]byte
	if _, err := rand.Read(b[:]); err != nil {
		panic(err)
	}
	return base64.RawURLEncoding.EncodeToString(b[:])
}

// WorldTicket, login sunucusunun oyun sunucusuna "bu kişi doğrulandı" notudur.
type WorldTicket struct {
	AccountID   int64 `json:"a"`
	CharacterID int64 `json:"c"`
}

func ticketKey(token string) string { return "wt:" + token }

func (s *Store) IssueWorldTicket(ctx context.Context, t WorldTicket, ttl time.Duration) (string, error) {
	token := NewToken()
	b, _ := json.Marshal(t)
	if err := s.rdb.Set(ctx, ticketKey(token), b, ttl).Err(); err != nil {
		return "", err
	}
	return token, nil
}

// ConsumeWorldTicket jetonu okur ve siler (tek kullanımlık).
// GET+DEL tek MULTI işleminde yapılır; Redis, Memurai ve Garnet'te çalışır.
func (s *Store) ConsumeWorldTicket(ctx context.Context, token string) (WorldTicket, error) {
	var t WorldTicket
	if token == "" || len(token) > 64 {
		return t, ErrInvalidToken
	}
	var get *redis.StringCmd
	_, err := s.rdb.TxPipelined(ctx, func(p redis.Pipeliner) error {
		get = p.Get(ctx, ticketKey(token))
		p.Del(ctx, ticketKey(token))
		return nil
	})
	if errors.Is(err, redis.Nil) || (get != nil && errors.Is(get.Err(), redis.Nil)) {
		return t, ErrInvalidToken
	}
	if err != nil {
		return t, err
	}
	if err := json.Unmarshal([]byte(get.Val()), &t); err != nil {
		return t, ErrInvalidToken
	}
	return t, nil
}

// CountFailure, anahtar için pencere süresi içindeki deneme sayısını artırır ve döndürür.
func (s *Store) CountFailure(ctx context.Context, key string, window time.Duration) (int64, error) {
	k := "rl:" + key
	var incr *redis.IntCmd
	var ttl *redis.DurationCmd
	if _, err := s.rdb.Pipelined(ctx, func(p redis.Pipeliner) error {
		incr, ttl = p.Incr(ctx, k), p.TTL(ctx, k)
		return nil
	}); err != nil {
		return 0, err
	}
	// Süresi olmayan sayaç ilk denemedir ya da önceki EXPIRE yazılamamıştır (bağlantı koptu): ikincisinde süre
	// verilmezse o adres sonsuza kadar engelli kalırdı. (EXPIRE NX eski Redis ve Windows alternatiflerinde yok.)
	if ttl.Val() < 0 {
		if err := s.rdb.Expire(ctx, k, window).Err(); err != nil {
			return incr.Val(), err
		}
	}
	return incr.Val(), nil
}

// Failures, anahtarın mevcut başarısızlık sayısını döndürür.
func (s *Store) Failures(ctx context.Context, key string) (int64, error) {
	n, err := s.rdb.Get(ctx, "rl:"+key).Int64()
	if errors.Is(err, redis.Nil) {
		return 0, nil
	}
	return n, err
}

// Resmî sitenin oturumları (login/web.go). key, çerezdeki anahtarın özetidir: Redis'i okuyan biri oturum çalamasın.

func (s *Store) SetWebSession(ctx context.Context, key string, v []byte, ttl time.Duration) error {
	return s.rdb.Set(ctx, "web:"+key, v, ttl).Err()
}

func (s *Store) WebSession(ctx context.Context, key string) ([]byte, error) {
	b, err := s.rdb.Get(ctx, "web:"+key).Bytes()
	if errors.Is(err, redis.Nil) {
		return nil, ErrInvalidToken
	}
	return b, err
}

func (s *Store) DropWebSession(ctx context.Context, key string) error {
	return s.rdb.Del(ctx, "web:"+key).Err()
}
