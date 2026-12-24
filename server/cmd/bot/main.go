// bot: sunucuya gerçek bir istemci gibi bağlanan sahte oyuncular. Yük testi ve
// uçtan uca deneme için. Her bot: kayıt → giriş → karakter → oyuna gir → dolaş, sohbet et,
// canavar kes (-fight), sandık topla, ölünce diril, canı azalınca iksir iç.
//
// Örnek: bot -n 200 -login 127.0.0.1:7000
//
// Parti denemesi: bot -n 3 -prefix Yoldas -irk 1 -parti Oyuncu
//
//	Yoldas0 parti kurar, diğer botları ve "Oyuncu"yu davet eder (Oyuncu kabul edene kadar 5 sn'de bir);
//	botlar davetleri kabul eder, Oyuncu'nun peşinden gider ve yanındaki canavarlara saldırır.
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
	flagFight   = flag.Bool("fight", true, "canavarlarla dövüş (kapalıysa sadece dolaşır)")
	flagRace    = flag.Int("irk", 0, "yeni karakterlerin ırkı: 1 insan, 2 elf (0 = rastgele)")
	flagParty   = flag.String("parti", "", "bu oyuncuyla parti kur ve peşinden git (boş = parti yok)")
	flagCenter  = flag.String("merkez", "", "\"x,z\": botlar bu noktanın -spread yarıçapında dolaşır (boş = harita ortası, serbest dolaşma)")
	flagEvent   = flag.Bool("etkinlik", false, "bütün etkinlik davetlerini kabul et, etkinlikte karşı ırktan oyunculara da saldır")
	flagRandom  = flag.Bool("rastgele", false, "her adımda rastgele içerikli birkaç paket yolla (rastgele.go; yalnız yerel sunucuda)")
	flagDuel    = flag.Bool("duello", false, "Düello Sezonu'na kayıt ol, maç davetini kabul et ve maçta rakibe vur (-version 7 ile)")
)

type counters struct {
	online, loginOK, enterOK, errors          atomic.Int64
	updates, spawns, despawns, moves, chatsIn atomic.Int64
	corrections, resumes, resumeFail, sentPkt atomic.Int64
	eventJoins                                atomic.Int64
	rttSum, rttCount                          atomic.Int64
	hits, kills, chests, deaths, levelUps     atomic.Int64
	skills, potions, rares, gameErrors        atomic.Int64
	maxLevel                                  atomic.Int64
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
		if *flagFight {
			log.Printf("  dövüş: vuruş=%d öldürülen=%d sandık=%d ölüm=%d seviye_atlama=%d en_yüksek_seviye=%d skill=%d iksir=%d duyuru=%d sunucu_uyarısı=%d",
				stats.hits.Load(), stats.kills.Load(), stats.chests.Load(), stats.deaths.Load(), stats.levelUps.Load(),
				stats.maxLevel.Load(), stats.skills.Load(), stats.potions.Load(), stats.rares.Load(), stats.gameErrors.Load())
		}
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
		Username: name, Password: *flagPass, ClientVersion: int32(*flagVersion), AppCode: math.MaxInt32}}})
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
			Faction: botFaction(),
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

func botFaction() pb.Faction {
	if *flagRace == 1 || *flagRace == 2 {
		return pb.Faction(*flagRace)
	}
	return pb.Faction(1 + rand.IntN(2))
}

// ---- Oyun aşaması ----

type botState struct {
	mu          sync.Mutex
	x, z, yaw   float32
	speed       float32
	minX, minZ  float32
	maxX, maxZ  float32
	resumeToken string
	inEvent     bool       // etkinlik yerine ışınlandı (-etkinlik)
	race        pb.Faction // kendi ırkı
	blocked     bool       // sunucu geri çekti: yeni hedef seçilecek

	// dövüş
	myID    uint32
	class   pb.CharacterClass
	ents    map[uint32]*botEnt
	target  uint32
	dead    bool
	hp, max int32
	level   int32
	inv     map[string]int32 // eşya → yuva
	skills  []string
	rng     float32
	lastAtk time.Time
	lastAct time.Time

	// parti (-parti)
	index       int
	partyN      int // partideki kişi sayısı
	friendIn    bool
	lastInvite  time.Time
	partyInvite string // kabul edilecek davetin sahibi

	// Düello Sezonu (-duello)
	duelRegistered bool
	duelInvite     bool
	duel           *pb.DuelState
	duelSkill      int
	duelLast       time.Time
}

type botEnt struct {
	name  string
	kind  int32
	x, z  float32
	dead  bool
	owner uint32
	race  pb.Faction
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
		WorldToken: t.token, ClientVersion: int32(*flagVersion), AppCode: math.MaxInt32}}})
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
		myID:        ew.EntityId, class: ew.Character.GetClass(), ents: map[uint32]*botEnt{},
		inv: map[string]int32{}, rng: 2, index: i,
	}
	// Botları harita ortasında belli bir bölgeye dağıt (ilk girişte yürüyerek gitmek yerine
	// sadece hedef seç: sunucu ışınlanmaya izin vermez).
	cx, cz := (st.minX+st.maxX)/2, (st.minZ+st.maxZ)/2
	if mx, mz, ok := center(); ok {
		cx, cz = mx, mz
	}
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
		st.ents = map[uint32]*botEnt{}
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
				stats.moves.Add(int64(len(m.WorldUpdate.Moves) + len(m.WorldUpdate.GetPackedMoves().GetEntityIds())))
				st.applyUpdate(m.WorldUpdate)
			case *pb.Envelope_GameData:
				st.mu.Lock()
				for _, sk := range m.GameData.Skills {
					if sk.Class == st.class && sk.Kind == "hasar" {
						st.skills = append(st.skills, sk.Id)
					}
				}
				for _, c := range m.GameData.Classes {
					if c.Class == st.class {
						st.rng = c.AttackRange
					}
				}
				st.mu.Unlock()
			case *pb.Envelope_PlayerState:
				ps := m.PlayerState
				st.mu.Lock()
				if ps.Dead && !st.dead {
					stats.deaths.Add(1)
				}
				if st.level != 0 && ps.Level > st.level {
					stats.levelUps.Add(int64(ps.Level - st.level))
				}
				st.dead, st.hp, st.max, st.level = ps.Dead, ps.Hp, ps.MaxHp, ps.Level
				st.mu.Unlock()
				for l := stats.maxLevel.Load(); int64(ps.Level) > l && !stats.maxLevel.CompareAndSwap(l, int64(ps.Level)); l = stats.maxLevel.Load() {
				}
			case *pb.Envelope_Inventory:
				st.mu.Lock()
				clear(st.inv)
				for _, it := range m.Inventory.Items {
					st.inv[it.ItemId] = it.Slot
				}
				st.mu.Unlock()
			case *pb.Envelope_SkillUsed:
				stats.skills.Add(1)
			case *pb.Envelope_EventInvite:
				if m.EventInvite.EventId == "duello" && *flagDuel {
					st.mu.Lock()
					st.duelInvite = true
					st.mu.Unlock()
				} else if *flagEvent {
					stats.eventJoins.Add(1)
					_ = c.send(&pb.Envelope{Payload: &pb.Envelope_EventReply{EventReply: &pb.EventReply{EventId: m.EventInvite.EventId, Accept: true}}})
				}
			case *pb.Envelope_DuelState:
				st.mu.Lock()
				st.duel = m.DuelState
				st.mu.Unlock()
			case *pb.Envelope_PartyInvite:
				st.mu.Lock()
				st.partyInvite = m.PartyInvite.FromName
				st.mu.Unlock()
			case *pb.Envelope_PartyState:
				st.mu.Lock()
				st.partyN = len(m.PartyState.Members)
				st.friendIn = false
				for _, pm := range m.PartyState.Members {
					if pm.Name == *flagParty {
						st.friendIn = true
					}
				}
				st.mu.Unlock()
			case *pb.Envelope_Error:
				if stats.gameErrors.Add(1) <= 20 && *flagVerbose {
					log.Printf("sunucu uyarısı: %v %s", m.Error.Result, m.Error.Message)
				}
			case *pb.Envelope_Correction:
				stats.corrections.Add(1)
				st.mu.Lock()
				nx, nz := m.Correction.Position.X, m.Correction.Position.Z
				if *flagEvent && math.Hypot(float64(nx-st.x), float64(nz-st.z)) > 100 {
					// Etkinlik haritasına (ya da geri) ışınlandı: orada dolaşsın.
					st.inEvent = !st.inEvent
					st.minX, st.maxX, st.minZ, st.maxZ = nx-70, nx+70, nz-70, nz+70
					st.target = 0
				}
				st.x, st.z = nx, nz
				st.blocked = true // duvara ya da suya dayandı: aynı hedefe itmeye devam etmesin
				st.mu.Unlock()
			case *pb.Envelope_ChatMsg:
				stats.chatsIn.Add(1)
				if m.ChatMsg.Channel == pb.ChatChannel_CHAT_ANNOUNCE {
					stats.rares.Add(1)
					if *flagVerbose {
						log.Printf("DUYURU: %s", m.ChatMsg.Text)
					}
				}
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
			if *flagDuel {
				acts, busy := st.duelActs(now)
				for _, a := range acts {
					if err := c.send(a); err != nil {
						return err
					}
				}
				if busy {
					continue
				}
			}
			if *flagRandom {
				for range 4 {
					st.mu.Lock()
					e := st.rastgelePaket()
					st.mu.Unlock()
					if err := c.send(e); err != nil {
						return err
					}
				}
			}
			if *flagParty != "" {
				for _, a := range st.partyActs(now) {
					if err := c.send(a); err != nil {
						return err
					}
				}
			}
			st.mu.Lock()
			if *flagFight {
				acts, stop := st.fight(now, tx, tz)
				st.mu.Unlock()
				for _, a := range acts {
					if err := c.send(a); err != nil {
						return err
					}
				}
				if stop {
					continue
				}
				st.mu.Lock()
			}
			if st.blocked {
				st.blocked = false
				*tx, *tz = st.x, st.z
			}
			dx, dz := *tx-st.x, *tz-st.z
			d := float32(math.Sqrt(float64(dx*dx + dz*dz)))
			if *flagParty != "" && st.target == 0 {
				// Partideki oyuncunun peşinden git (görüş alanındaysa).
				for _, e := range st.ents {
					if e.kind == 1 && e.name == *flagParty {
						ox, oz := float32(st.index%3-1)*3, float32(st.index/3%3)*3+3
						*tx, *tz = e.x+ox, e.z+oz
						dx, dz = *tx-st.x, *tz-st.z
						d = float32(math.Sqrt(float64(dx*dx + dz*dz)))
					}
				}
				if d < 1.5 {
					st.mu.Unlock()
					continue
				}
			}
			if d < 1 {
				// Yeni rastgele hedef: yakın bir nokta (-merkez verildiyse o bölgenin içinde).
				if mx, mz, ok := center(); ok {
					sp := float32(*flagSpread)
					*tx = clamp(mx+(rand.Float32()*2-1)*sp, st.minX+1, st.maxX-1)
					*tz = clamp(mz+(rand.Float32()*2-1)*sp, st.minZ+1, st.maxZ-1)
				} else {
					*tx = clamp(st.x+(rand.Float32()*2-1)*40, st.minX+1, st.maxX-1)
					*tz = clamp(st.z+(rand.Float32()*2-1)*40, st.minZ+1, st.maxZ-1)
				}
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

// center: -merkez "x,z" bayrağı (verilmediyse ok=false).
func center() (x, z float32, ok bool) {
	if *flagCenter == "" {
		return 0, 0, false
	}
	if _, err := fmt.Sscanf(*flagCenter, "%f,%f", &x, &z); err != nil {
		return 0, 0, false
	}
	return x, z, true
}

func clamp(v, lo, hi float32) float32 { return min(max(v, lo), hi) }

// ---- Dövüş davranışı ----

func (st *botState) applyUpdate(u *pb.WorldUpdate) {
	st.mu.Lock()
	defer st.mu.Unlock()
	for _, e := range u.Spawns {
		st.ents[e.EntityId] = &botEnt{name: e.Name, kind: e.Kind, x: e.Position.X, z: e.Position.Z, dead: e.Dead, owner: e.OwnerId, race: e.Faction}
		if e.EntityId == st.myID {
			st.race = e.Faction
		}
	}
	for _, id := range u.Despawns {
		delete(st.ents, id)
	}
	for _, m := range u.Moves {
		if e := st.ents[m.EntityId]; e != nil {
			e.x, e.z = m.Position.X, m.Position.Z
		}
	}
	if pm := u.PackedMoves; pm != nil {
		for i, id := range pm.EntityIds {
			if e := st.ents[id]; e != nil {
				e.x, e.z = float32(pm.Xs[i])/100, float32(pm.Zs[i])/100
			}
		}
	}
	for _, h := range u.Hps {
		if e := st.ents[h.EntityId]; e != nil {
			e.dead = h.Dead
		}
	}
	for _, c := range u.Combat {
		if c.AttackerId == st.myID && c.Kind != pb.CombatKind_HEAL {
			stats.hits.Add(1)
		}
	}
}

func (st *botState) nearest(kind int32, ok func(*botEnt) bool) (uint32, *botEnt, float32) {
	var bestID uint32
	var best *botEnt
	bestD := float32(math.MaxFloat32)
	for id, e := range st.ents {
		if e.kind != kind || !ok(e) {
			continue
		}
		dx, dz := e.x-st.x, e.z-st.z
		if d := dx*dx + dz*dz; d < bestD {
			bestID, best, bestD = id, e, d
		}
	}
	return bestID, best, float32(math.Sqrt(float64(bestD)))
}

// fight, bu adımda gönderilecek paketleri ve yürüme hedefini belirler (st.mu kilitliyken).
// stop: bu adımda yürünmeyecek.
func (st *botState) fight(now time.Time, tx, tz *float32) ([]*pb.Envelope, bool) {
	var out []*pb.Envelope
	act := now.Sub(st.lastAct) > 700*time.Millisecond
	if st.dead {
		if act {
			st.lastAct = now
			st.target = 0
			out = append(out, &pb.Envelope{Payload: &pb.Envelope_ReviveReq{ReviveReq: &pb.ReviveRequest{}}})
		}
		return out, true
	}
	// Canı azsa iksir.
	if st.max > 0 && st.hp < st.max*4/10 && act {
		if slot, ok := st.inv["kucuk_can_iksiri"]; ok {
			st.lastAct = now
			stats.potions.Add(1)
			out = append(out, &pb.Envelope{Payload: &pb.Envelope_UseItemReq{UseItemReq: &pb.UseItemRequest{Slot: slot}}})
		}
	}
	// Kendi sandığım varsa topla.
	if id, ch, d := st.nearest(4, func(e *botEnt) bool { return e.owner == st.myID }); ch != nil && d < 40 {
		*tx, *tz = ch.x, ch.z
		if d < 3 && act {
			st.lastAct = now
			stats.chests.Add(1)
			out = append(out, &pb.Envelope{Payload: &pb.Envelope_TakeChestReq{TakeChestReq: &pb.TakeChestRequest{ChestId: id, Index: -1}}})
		}
		return out, d < 2
	}
	t := st.ents[st.target]
	if t == nil || t.dead {
		if t != nil && t.dead {
			stats.kills.Add(1)
		}
		st.target = 0
		// Şehirdeki güvenli alandan çıkmış, en fazla 50 m uzaktaki canavar.
		id, m, d := st.nearest(3, func(e *botEnt) bool { return !e.dead })
		if st.inEvent && st.race != 0 {
			if pid, pl, pd := st.nearest(1, func(e *botEnt) bool { return !e.dead && e.race != 0 && e.race != st.race }); pl != nil && pd < 40 {
				id, m, d = pid, pl, pd
			}
		}
		if m == nil || d > 50 {
			return out, false // dolaş
		}
		st.target, t = id, m
		out = append(out, &pb.Envelope{Payload: &pb.Envelope_AttackReq{AttackReq: &pb.AttackRequest{TargetId: id}}})
	}
	dx, dz := t.x-st.x, t.z-st.z
	d := float32(math.Sqrt(float64(dx*dx + dz*dz)))
	reach := max(st.rng-0.5, 1.5)
	if d > reach {
		// Menzile kadar yürü.
		*tx, *tz = t.x-dx/d*(reach-0.5), t.z-dz/d*(reach-0.5)
		return out, false
	}
	if len(st.skills) > 0 && now.Sub(st.lastAtk) > 2500*time.Millisecond {
		st.lastAtk = now
		out = append(out, &pb.Envelope{Payload: &pb.Envelope_UseSkillReq{UseSkillReq: &pb.UseSkillRequest{
			SkillId: st.skills[rand.IntN(len(st.skills))], TargetId: st.target}}})
	}
	*tx, *tz = st.x, st.z
	return out, true
}

// partyActs: davetleri kabul et; ilk bot partiyi kurar, diğer botları ve -parti oyuncusunu davet eder.
func (st *botState) partyActs(now time.Time) []*pb.Envelope {
	st.mu.Lock()
	defer st.mu.Unlock()
	var out []*pb.Envelope
	if st.partyInvite != "" {
		out = append(out, &pb.Envelope{Payload: &pb.Envelope_PartyInviteReply{PartyInviteReply: &pb.PartyInviteReply{
			FromName: st.partyInvite, Accept: true}}})
		st.partyInvite = ""
	}
	if st.index != 0 || now.Sub(st.lastInvite) < 5*time.Second {
		return out
	}
	st.lastInvite = now
	if st.partyN < *flagN {
		for i := 1; i < *flagN; i++ {
			out = append(out, &pb.Envelope{Payload: &pb.Envelope_PartyInviteReq{PartyInviteReq: &pb.PartyInviteRequest{
				TargetName: fmt.Sprintf("%s%d", *flagPrefix, i)}}})
		}
	}
	if !st.friendIn {
		out = append(out, &pb.Envelope{Payload: &pb.Envelope_PartyInviteReq{PartyInviteReq: &pb.PartyInviteRequest{
			TargetName: *flagParty}}})
	}
	return out
}

// duelActs (-duello): Düello Sezonu'na kayıt, maç davetini kabul, maçta rakibe saldırı ve ortak skill'ler.
// busy: maçtayken bot dolaşmaz.
func (st *botState) duelActs(now time.Time) ([]*pb.Envelope, bool) {
	st.mu.Lock()
	defer st.mu.Unlock()
	var out []*pb.Envelope
	if !st.duelRegistered {
		st.duelRegistered = true
		out = append(out, &pb.Envelope{Payload: &pb.Envelope_DuelRegisterReq{DuelRegisterReq: &pb.DuelRegisterRequest{}}})
	}
	if st.duelInvite {
		st.duelInvite = false
		out = append(out, &pb.Envelope{Payload: &pb.Envelope_EventReply{EventReply: &pb.EventReply{EventId: "duello", Accept: true}}})
	}
	d := st.duel
	if d == nil || !d.Active {
		return out, false
	}
	if d.Phase != "dovus" || st.dead || now.Sub(st.duelLast) < 1200*time.Millisecond {
		return out, true
	}
	st.duelLast = now
	opp := st.ents[d.OpponentId]
	if opp == nil {
		return out, true
	}
	out = append(out, &pb.Envelope{Payload: &pb.Envelope_AttackReq{AttackReq: &pb.AttackRequest{TargetId: d.OpponentId}}})
	dx, dz := opp.x-st.x, opp.z-st.z
	dist := float32(math.Sqrt(float64(dx*dx + dz*dz)))
	if dist > 2 { // rakibe yürü (bir adım)
		step := min(st.speed*1.1, dist-1.5)
		st.x += dx / dist * step
		st.z += dz / dist * step
		st.yaw = float32(math.Atan2(float64(dx), float64(dz)) * 180 / math.Pi)
		out = append(out, &pb.Envelope{Payload: &pb.Envelope_MoveReq{MoveReq: &pb.MoveRequest{
			Position: &pb.Vec2{X: st.x, Z: st.z}, Yaw: st.yaw, Moving: true}}})
	}
	if len(d.Skills) > 0 {
		sk := d.Skills[st.duelSkill%len(d.Skills)]
		st.duelSkill++
		out = append(out, &pb.Envelope{Payload: &pb.Envelope_UseSkillReq{UseSkillReq: &pb.UseSkillRequest{SkillId: sk, TargetId: d.OpponentId}}})
	}
	return out, true
}
