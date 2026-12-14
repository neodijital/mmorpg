// bot: sunucuya gerçek bir istemci gibi bağlanan sahte oyuncular. Yük testi ve
// uçtan uca deneme için. Her bot: kayıt → giriş → karakter → oyuna gir → dolaş, sohbet et.
//
// Örnek: bot -n 200 -login 127.0.0.1:7000
package main

import (
	"bufio"
	"context"
	"errors"
	"flag"
	"fmt"
	"log"
	"math"
	"math/rand/v2"
	"net"
	"os"
	"os/signal"
	"sync"
	"sync/atomic"
	"time"

	"mmo/internal/netx"
	"mmo/internal/pb"
)

var (
	flagN       = flag.Int("n", 10, "bot sayısı")
	flagLogin   = flag.String("login", "127.0.0.1:7000", "login sunucusu adresi")
	flagPrefix  = flag.String("prefix", "bot", "hesap/karakter adı öneki (sadece harf)")
	flagPass    = flag.String("password", "botsifre123", "bot hesaplarının şifresi")
	flagRamp    = flag.Duration("ramp", 20*time.Millisecond, "iki botun başlaması arasındaki süre")
	flagChat    = flag.Duration("chat", 30*time.Second, "ortalama sohbet aralığı (0 = kapalı)")
	flagChaos   = flag.Duration("chaos", 0, "ortalama bağlantı koparma aralığı (yeniden bağlanma testi, 0 = kapalı)")
	flagSpread  = flag.Float64("spread", 200, "botların doğduğu bölgenin yarıçapı (m)")
	flagVersion = flag.Int("version", 1, "istemci sürümü")
	flagVerbose = flag.Bool("v", false, "her botun hatasını yaz")
)

type counters struct {
	online, loginOK, enterOK, errors          atomic.Int64
	updates, spawns, despawns, moves, chatsIn atomic.Int64
	corrections, resumes, resumeFail, sentPkt atomic.Int64
	rttSum, rttCount                          atomic.Int64
}

var stats counters

func main() {
	flag.Parse()
	ctx, cancel := signal.NotifyContext(context.Background(), os.Interrupt)
	defer cancel()

	go report(ctx)
	var wg sync.WaitGroup
	for i := 0; i < *flagN; i++ {
		wg.Add(1)
		go func(i int) {
			defer wg.Done()
			runBot(ctx, i)
		}(i)
		select {
		case <-ctx.Done():
		case <-time.After(*flagRamp):
		}
	}
	wg.Wait()
}

func report(ctx context.Context) {
	t := time.NewTicker(5 * time.Second)
	defer t.Stop()
	var lastUpd, lastMoves, lastSent int64
	for {
		select {
		case <-ctx.Done():
			return
		case <-t.C:
		}
		upd, mv, sent := stats.updates.Load(), stats.moves.Load(), stats.sentPkt.Load()
		rtt := 0.0
		if c := stats.rttCount.Swap(0); c > 0 {
			rtt = float64(stats.rttSum.Swap(0)) / float64(c)
		}
		log.Printf("çevrimiçi=%d giriş=%d oyuna_giren=%d hata=%d | güncelleme/sn=%d hareket/sn=%d gönderilen/sn=%d | düzeltme=%d resume=%d/%d sohbet_alınan=%d | ping=%.1fms",
			stats.online.Load(), stats.loginOK.Load(), stats.enterOK.Load(), stats.errors.Load(),
			(upd-lastUpd)/5, (mv-lastMoves)/5, (sent-lastSent)/5,
			stats.corrections.Load(), stats.resumes.Load(), stats.resumeFail.Load(), stats.chatsIn.Load(), rtt)
		lastUpd, lastMoves, lastSent = upd, mv, sent
	}
}

func runBot(ctx context.Context, i int) {
	name := fmt.Sprintf("%s%d", *flagPrefix, i)
	for ctx.Err() == nil {
		err := playSession(ctx, i, name)
		if ctx.Err() != nil {
			return
		}
		stats.errors.Add(1)
		if *flagVerbose {
			log.Printf("%s: %v (2 sn sonra yeniden)", name, err)
		}
		select {
		case <-ctx.Done():
		case <-time.After(2*time.Second + time.Duration(rand.IntN(2000))*time.Millisecond):
		}
	}
}

// ---- Basit senkron istemci (login aşaması için) ----

type client struct {
	nc  net.Conn
	r   *bufio.Reader
	wmu sync.Mutex
	seq uint32
	buf []byte
}

func dial(addr string) (*client, error) {
	nc, err := net.DialTimeout("tcp", addr, 5*time.Second)
	if err != nil {
		return nil, err
	}
	return &client{nc: nc, r: bufio.NewReader(nc)}, nil
}

func (c *client) send(env *pb.Envelope) error {
	c.wmu.Lock()
	defer c.wmu.Unlock()
	b, err := netx.AppendPacket(nil, env)
	if err != nil {
		return err
	}
	_ = c.nc.SetWriteDeadline(time.Now().Add(10 * time.Second))
	_, err = c.nc.Write(b)
	stats.sentPkt.Add(1)
	return err
}

func (c *client) read() (*pb.Envelope, error) {
	env, b, err := netx.ReadPacket(c.r, netx.MaxOutboundPacket, c.buf)
	c.buf = b
	return env, err
}

// call, isteği gönderir ve aynı seq ile gelen yanıtı bekler.
func (c *client) call(env *pb.Envelope) (*pb.Envelope, error) {
	c.seq++
	env.Seq = c.seq
	if err := c.send(env); err != nil {
		return nil, err
	}
	_ = c.nc.SetReadDeadline(time.Now().Add(15 * time.Second))
	defer c.nc.SetReadDeadline(time.Time{})
	for {
		resp, err := c.read()
		if err != nil {
			return nil, err
		}
		if resp.Seq == env.Seq {
			if e := resp.GetError(); e != nil {
				return nil, fmt.Errorf("sunucu hatası: %v %s", e.Result, e.Message)
			}
			return resp, nil
		}
	}
}

type ticket struct {
	host  string
	port  int32
	token string
}

func loginFlow(name string) (*ticket, error) {
	c, err := dial(*flagLogin)
	if err != nil {
		return nil, err
	}
	defer c.nc.Close()

	r, err := c.call(&pb.Envelope{Payload: &pb.Envelope_RegisterReq{RegisterReq: &pb.RegisterRequest{
		Username: name, Password: *flagPass, ClientVersion: int32(*flagVersion)}}})
	if err != nil {
		return nil, err
	}
	if res := r.GetRegisterResp().GetResult(); res != pb.ResultCode_OK && res != pb.ResultCode_ERR_USERNAME_TAKEN {
		return nil, fmt.Errorf("kayıt: %v", res)
	}
	r, err = c.call(&pb.Envelope{Payload: &pb.Envelope_LoginReq{LoginReq: &pb.LoginRequest{
		Username: name, Password: *flagPass, ClientVersion: int32(*flagVersion)}}})
	if err != nil {
		return nil, err
	}
	if res := r.GetLoginResp().GetResult(); res != pb.ResultCode_OK {
		return nil, fmt.Errorf("giriş: %v", res)
	}
	stats.loginOK.Add(1)

	r, err = c.call(&pb.Envelope{Payload: &pb.Envelope_CharListReq{CharListReq: &pb.CharacterListRequest{}}})
	if err != nil {
		return nil, err
	}
	var charID int64
	if chars := r.GetCharListResp().GetCharacters(); len(chars) > 0 {
		charID = chars[0].Id
	} else {
		r, err = c.call(&pb.Envelope{Payload: &pb.Envelope_CreateCharReq{CreateCharReq: &pb.CreateCharacterRequest{
			Name:    name,
			Class:   pb.CharacterClass(1 + rand.IntN(4)),
			Faction: pb.Faction(1 + rand.IntN(2)),
		}}})
		if err != nil {
			return nil, err
		}
		cr := r.GetCreateCharResp()
		if cr.GetResult() != pb.ResultCode_OK {
			return nil, fmt.Errorf("karakter oluşturma: %v", cr.GetResult())
		}
		charID = cr.Character.Id
	}

	r, err = c.call(&pb.Envelope{Payload: &pb.Envelope_SelectCharReq{SelectCharReq: &pb.SelectCharacterRequest{CharacterId: charID}}})
	if err != nil {
		return nil, err
	}
	sr := r.GetSelectCharResp()
	if sr.GetResult() != pb.ResultCode_OK {
		return nil, fmt.Errorf("karakter seçimi: %v", sr.GetResult())
	}
	return &ticket{host: sr.GameHost, port: sr.GamePort, token: sr.WorldToken}, nil
}

// ---- Oyun aşaması ----

type botState struct {
	mu          sync.Mutex
	x, z, yaw   float32
	speed       float32
	minX, minZ  float32
	maxX, maxZ  float32
	resumeToken string
}

func playSession(ctx context.Context, i int, name string) error {
	t, err := loginFlow(name)
	if err != nil {
		return err
	}
	gameAddr := net.JoinHostPort(t.host, fmt.Sprint(t.port))
	c, err := dial(gameAddr)
	if err != nil {
		return err
	}
	r, err := c.call(&pb.Envelope{Payload: &pb.Envelope_EnterWorldReq{EnterWorldReq: &pb.EnterWorldRequest{
		WorldToken: t.token, ClientVersion: int32(*flagVersion)}}})
	if err != nil {
		c.nc.Close()
		return err
	}
	ew := r.GetEnterWorldResp()
	if ew.GetResult() != pb.ResultCode_OK {
		c.nc.Close()
		return fmt.Errorf("oyuna giriş: %v", ew.GetResult())
	}
	stats.enterOK.Add(1)

	st := &botState{
		x: ew.Position.X, z: ew.Position.Z, yaw: ew.Yaw, speed: ew.MoveSpeed * 0.9,
		minX: ew.MapMin.X, minZ: ew.MapMin.Z, maxX: ew.MapMax.X, maxZ: ew.MapMax.Z,
		resumeToken: ew.ResumeToken,
	}
	// Botları harita ortasında belli bir bölgeye dağıt (ilk girişte yürüyerek gitmek yerine
	// sadece hedef seç: sunucu ışınlanmaya izin vermez).
	cx, cz := (st.minX+st.maxX)/2, (st.minZ+st.maxZ)/2
	sp := float32(*flagSpread)
	targetX := cx + (rand.Float32()*2-1)*sp
	targetZ := cz + (rand.Float32()*2-1)*sp

	stats.online.Add(1)
	defer stats.online.Add(-1)

	for {
		err := playConn(ctx, c, st, &targetX, &targetZ)
		c.nc.Close()
		if ctx.Err() != nil {
			return nil
		}
		if !errors.Is(err, errChaos) {
			return err
		}
		// Kopma testi: aynı oyun sunucusuna devam jetonu ile geri dön.
		time.Sleep(time.Duration(200+rand.IntN(1500)) * time.Millisecond)
		c, err = dial(gameAddr)
		if err != nil {
			return err
		}
		st.mu.Lock()
		tok := st.resumeToken
		st.mu.Unlock()
		r, err := c.call(&pb.Envelope{Payload: &pb.Envelope_ResumeReq{ResumeReq: &pb.ResumeRequest{ResumeToken: tok}}})
		if err != nil || r.GetResumeResp().GetResult() != pb.ResultCode_OK {
			stats.resumeFail.Add(1)
			c.nc.Close()
			return fmt.Errorf("resume başarısız: %v %v", err, r.GetResumeResp().GetResult())
		}
		rr := r.GetResumeResp()
		stats.resumes.Add(1)
		st.mu.Lock()
		st.x, st.z, st.yaw, st.resumeToken = rr.Position.X, rr.Position.Z, rr.Yaw, rr.ResumeToken
		st.mu.Unlock()
	}
}

var errChaos = errors.New("kasıtlı kopma")

func playConn(ctx context.Context, c *client, st *botState, tx, tz *float32) error {
	readErr := make(chan error, 1)
	go func() {
		for {
			_ = c.nc.SetReadDeadline(time.Now().Add(30 * time.Second))
			env, err := c.read()
			if err != nil {
				readErr <- err
				return
			}
			switch m := env.Payload.(type) {
			case *pb.Envelope_WorldUpdate:
				stats.updates.Add(1)
				stats.spawns.Add(int64(len(m.WorldUpdate.Spawns)))
				stats.despawns.Add(int64(len(m.WorldUpdate.Despawns)))
				stats.moves.Add(int64(len(m.WorldUpdate.Moves)))
			case *pb.Envelope_Correction:
				stats.corrections.Add(1)
				st.mu.Lock()
				st.x, st.z = m.Correction.Position.X, m.Correction.Position.Z
				st.mu.Unlock()
			case *pb.Envelope_ChatMsg:
				stats.chatsIn.Add(1)
			case *pb.Envelope_Pong:
				stats.rttSum.Add(time.Now().UnixMilli() - m.Pong.ClientTimeMs)
				stats.rttCount.Add(1)
			case *pb.Envelope_Kick:
				readErr <- fmt.Errorf("atıldı: %s", m.Kick.Message)
				return
			}
		}
	}()

	moveTick := time.NewTicker(100 * time.Millisecond)
	defer moveTick.Stop()
	pingTick := time.NewTicker(5 * time.Second)
	defer pingTick.Stop()

	nextChat := randDur(*flagChat)
	nextChaos := randDur(*flagChaos)
	last := time.Now()
	start := last

	for {
		select {
		case <-ctx.Done():
			return nil
		case err := <-readErr:
			return err
		case <-pingTick.C:
			if err := c.send(&pb.Envelope{Payload: &pb.Envelope_Ping{Ping: &pb.Ping{ClientTimeMs: time.Now().UnixMilli()}}}); err != nil {
				return err
			}
		case now := <-moveTick.C:
			dt := float32(now.Sub(last).Seconds())
			last = now
			st.mu.Lock()
			dx, dz := *tx-st.x, *tz-st.z
			d := float32(math.Sqrt(float64(dx*dx + dz*dz)))
			if d < 1 {
				// Yeni rastgele hedef: yakın bir nokta.
				*tx = clamp(st.x+(rand.Float32()*2-1)*40, st.minX+1, st.maxX-1)
				*tz = clamp(st.z+(rand.Float32()*2-1)*40, st.minZ+1, st.maxZ-1)
				st.mu.Unlock()
				continue
			}
			step := min(st.speed*dt, d)
			st.x += dx / d * step
			st.z += dz / d * step
			st.yaw = float32(math.Atan2(float64(dx), float64(dz)) * 180 / math.Pi)
			env := &pb.Envelope{Payload: &pb.Envelope_MoveReq{MoveReq: &pb.MoveRequest{
				Position: &pb.Vec2{X: st.x, Z: st.z}, Yaw: st.yaw, Moving: true}}}
			st.mu.Unlock()
			if err := c.send(env); err != nil {
				return err
			}

			elapsed := now.Sub(start)
			if nextChat > 0 && elapsed > nextChat {
				nextChat = elapsed + randDur(*flagChat)
				_ = c.send(&pb.Envelope{Payload: &pb.Envelope_ChatSend{ChatSend: &pb.ChatSend{
					Channel: pb.ChatChannel_CHAT_LOCAL, Text: "merhaba!"}}})
			}
			if nextChaos > 0 && elapsed > nextChaos {
				return errChaos
			}
		}
	}
}

func randDur(avg time.Duration) time.Duration {
	if avg <= 0 {
		return 0
	}
	return time.Duration(float64(avg) * (0.5 + rand.Float64()))
}

func clamp(v, lo, hi float32) float32 { return min(max(v, lo), hi) }
