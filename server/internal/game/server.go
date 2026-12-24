package game

import (
	"context"
	"errors"
	"fmt"
	"log/slog"
	"net"
	"runtime/debug"
	"strings"
	"time"

	"mmo/internal/apk"
	"mmo/internal/netx"
	"mmo/internal/pb"
	"mmo/internal/session"
	"mmo/internal/store"
)

// Server, oyun sunucusunun TCP tarafıdır: bağlantıyı kabul eder, ilk paketle (EnterWorld
// veya Resume) oyuncuyu doğrular, sonra paketleri dünya döngüsüne iletir.
type Server struct {
	World       *World
	Store       *store.Store
	Sessions    *session.Store
	Log         *slog.Logger
	Stats       *Stats
	IdleTimeout time.Duration
	MaxPPS      int
	MinVersion  int32
}

// girisSuresi: bağlanan istemci bu sürede oyuna girmezse (EnterWorld ya da Resume) bağlantı kapanır. Yoksa yalnız Ping
// yollayan, hiç giriş yapmayan bağlantılar sonsuza kadar açık kalırdı.
const girisSuresi = 40 * time.Second

func (s *Server) Serve(ctx context.Context, ln net.Listener) error {
	go func() {
		<-ctx.Done()
		ln.Close()
	}()
	for {
		nc, err := ln.Accept()
		if err != nil {
			if ctx.Err() != nil {
				return nil
			}
			return err
		}
		go s.handleConn(ctx, netx.NewConn(nc))
	}
}

func pong(m *pb.Ping) *pb.Envelope {
	return &pb.Envelope{Payload: &pb.Envelope_Pong{Pong: &pb.Pong{
		ClientTimeMs: m.ClientTimeMs, ServerTimeMs: time.Now().UnixMilli()}}}
}

func (s *Server) handleConn(ctx context.Context, c *netx.Conn) {
	defer func() { // tek bir bağlantının hatası oyun sunucusunu kapatmasın
		if r := recover(); r != nil {
			c.Close()
			s.Log.Error("oyun bağlantısında panik", "ip", c.RemoteIP, "hata", r, "yigin", string(debug.Stack()))
		}
	}()
	s.Stats.Connections.Add(1)
	defer s.Stats.Connections.Add(-1)

	var player *Player
	rejected := false
	giris := time.AfterFunc(girisSuresi, c.Close)
	defer giris.Stop()
	defer func() {
		if player != nil {
			s.World.Post(evDisconnect{player: player, conn: c})
		}
	}()
	err := c.ReadLoop(s.IdleTimeout, s.MaxPPS, func(env *pb.Envelope) error {
		if rejected {
			return nil
		}
		if p, ok := env.Payload.(*pb.Envelope_Ping); ok {
			c.Send(withSeq(pong(p.Ping), env.Seq))
			return nil
		}
		if player != nil {
			s.World.Post(evPacket{player: player, conn: c, env: env})
			return nil
		}
		// Henüz giriş yapılmadı: sadece EnterWorld veya Resume kabul edilir.
		var res joinResult
		switch m := env.Payload.(type) {
		case *pb.Envelope_EnterWorldReq:
			res = s.enterWorld(ctx, c, m.EnterWorldReq)
		case *pb.Envelope_ResumeReq:
			reply := make(chan joinResult, 1)
			s.World.Post(evResume{conn: c, token: m.ResumeReq.ResumeToken, reply: reply})
			res = <-reply
		default:
			return fmt.Errorf("giriş yapılmadan beklenmeyen paket")
		}
		c.Send(withSeq(res.resp, env.Seq))
		if res.player == nil {
			// Okuma döngüsü burada bitirilmez: bitince bağlantı hemen kapanır, ret cevabı istemciye ulaşmadan silinirdi
			// (uzun aradan dönen oyuncu 30 sn boşuna beklerdi). Cevap gidince kapanır.
			rejected = true
			time.AfterFunc(500*time.Millisecond, c.Close)
			return nil
		}
		giris.Stop()
		player = res.player
		s.World.Post(evReady{player: player, conn: c})
		return nil
	})
	if err != nil && !isNormalClose(err) {
		s.Log.Debug("oyun bağlantısı kapandı", "ip", c.RemoteIP, "hata", err)
	}
}

func withSeq(env *pb.Envelope, seq uint32) *pb.Envelope {
	env.Seq = seq
	return env
}

func isNormalClose(err error) bool {
	return errors.Is(err, net.ErrClosed) || strings.Contains(err.Error(), "EOF") ||
		strings.Contains(err.Error(), "connection reset")
}

// enterWorld, Redis'teki tek kullanımlık jetonu doğrular ve karakteri veritabanından yükler.
// Bu işler ağ goroutine'inde yapılır; dünya döngüsü veritabanını hiç beklemez.
func (s *Server) enterWorld(ctx context.Context, c *netx.Conn, req *pb.EnterWorldRequest) joinResult {
	if s.MinVersion > 0 && req.ClientVersion < s.MinVersion || apk.Eski(req.AppCode, s.World.sonUygulama.Load()) {
		return joinResult{resp: enterResp(pb.ResultCode_ERR_VERSION_MISMATCH)}
	}
	ctx, cancel := context.WithTimeout(ctx, 10*time.Second)
	defer cancel()
	ticket, err := s.Sessions.ConsumeWorldTicket(ctx, req.WorldToken)
	if err != nil {
		if !errors.Is(err, session.ErrInvalidToken) {
			s.Log.Error("jeton okunamadı", "hata", err)
			return joinResult{resp: enterResp(pb.ResultCode_ERR_INTERNAL)}
		}
		return joinResult{resp: enterResp(pb.ResultCode_ERR_INVALID_TOKEN)}
	}
	ch, err := s.Store.CharacterForAccount(ctx, ticket.AccountID, ticket.CharacterID)
	if err != nil {
		if errors.Is(err, store.ErrNotFound) {
			return joinResult{resp: enterResp(pb.ResultCode_ERR_CHARACTER_NOT_FOUND)}
		}
		s.Log.Error("karakter yüklenemedi", "hata", err)
		return joinResult{resp: enterResp(pb.ResultCode_ERR_INTERNAL)}
	}
	deliveries, err := s.Store.DeliveriesFor(ctx, ch.ID)
	if err != nil {
		s.Log.Error("teslimatlar okunamadı", "hata", err)
		deliveries = nil // girişi engelleme; sonraki girişte verilir
	}
	bank, err := s.Store.BankFor(ctx, ticket.AccountID)
	if err != nil {
		s.Log.Error("banka okunamadı", "hata", err)
		return joinResult{resp: enterResp(pb.ResultCode_ERR_INTERNAL)} // boş bankayla girip eşyaların üstüne yazmasın
	}
	friends, err := s.Store.FriendsFor(ctx, ch.ID)
	if err != nil {
		s.Log.Error("arkadaşlar okunamadı", "hata", err)
		return joinResult{resp: enterResp(pb.ResultCode_ERR_INTERNAL)} // boş listeyle girip arkadaşları kaybetmesin
	}
	blocks, err := s.Store.BlocksFor(ctx, ch.ID)
	if err != nil {
		s.Log.Error("engeller okunamadı", "hata", err)
		return joinResult{resp: enterResp(pb.ResultCode_ERR_INTERNAL)}
	}
	standing, err := s.Store.StandingFor(ctx, ticket.AccountID)
	if err != nil {
		s.Log.Error("ceza durumu okunamadı", "hata", err)
		return joinResult{resp: enterResp(pb.ResultCode_ERR_INTERNAL)}
	}
	reply := make(chan joinResult, 1)
	s.World.Post(evJoin{standing: standing, conn: c, ticket: ticket, char: ch, deliveries: deliveries, bank: bank, friends: friends, blocks: blocks,
		clientVer: req.ClientVersion, appCode: req.AppCode, reply: reply})
	return <-reply
}
