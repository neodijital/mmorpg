package game

import (
	"context"
	"log/slog"
	"math"
	"strings"
	"time"
	"unicode"
	"unicode/utf8"

	"mmo/internal/netx"
	"mmo/internal/pb"
	"mmo/internal/session"
	"mmo/internal/store"
)

const (
	KindPlayer = 1

	viewRadiusCells = 1 // kendi karesi + çevresindeki 8 kare
	maxChatRunes    = 200
)

// Entity, haritadaki her şeyin (oyuncu, ileride NPC/canavar) ortak kısmıdır.
type Entity struct {
	ID      uint32
	Kind    int32
	Name    string
	Class   pb.CharacterClass
	Faction pb.Faction
	Level   int32
	X, Z    float32
	Yaw     float32
	Moving  bool

	dirty   bool // bu tick'te hareket etti mi
	cell    int
	cellPos int
}

func (e *Entity) info() *pb.EntityInfo {
	return &pb.EntityInfo{
		EntityId: e.ID, Kind: e.Kind, Name: e.Name, Class: e.Class, Faction: e.Faction,
		Level: e.Level, Position: &pb.Vec2{X: e.X, Z: e.Z}, Yaw: e.Yaw, Moving: e.Moving,
	}
}

// Player, dünyadaki bir oyuncu. Tüm alanlarına sadece dünya döngüsü dokunur.
type Player struct {
	Entity
	char        *store.Character
	conn        *netx.Conn // nil ise bağlantı kopmuş, geri dönmesi bekleniyor
	resumeToken string
	linkdeadAt  time.Time

	known    map[uint32]uint32 // gördüğü varlık → son görüldüğü tick
	lastMove time.Time
	lastChat time.Time
	lastSave time.Time
}

// ---- Dünya döngüsüne gelen olaylar ----

type joinResult struct {
	player *Player
	resp   *pb.Envelope
}

type evJoin struct {
	conn   *netx.Conn
	ticket session.WorldTicket
	char   *store.Character
	reply  chan joinResult
}

type evResume struct {
	conn  *netx.Conn
	token string
	reply chan joinResult
}

type evPacket struct {
	player *Player
	conn   *netx.Conn
	env    *pb.Envelope
}

type evDisconnect struct {
	player *Player
	conn   *netx.Conn
}

type WorldConfig struct {
	MapID        int32
	MinX, MinZ   float32
	MaxX, MaxZ   float32
	CellSize     float32
	TickRate     int
	MoveSpeed    float32
	MaxPlayers   int
	ResumeGrace  time.Duration
	SaveInterval time.Duration
	ChatCooldown time.Duration
}

// World, bir haritanın tüm durumudur. Tek bir goroutine'de çalışır (kilit gerekmez):
// ağdan gelen her şey olay kanalı üzerinden bu döngüye gelir.
type World struct {
	cfg    WorldConfig
	grid   *Grid
	log    *slog.Logger
	saver  *Saver
	events chan any

	players   map[uint32]*Player
	byAccount map[int64]*Player
	byName    map[string]*Player // küçük harf isim
	byResume  map[string]*Player
	nextID    uint32
	tick      uint32

	stats *Stats
}

func NewWorld(cfg WorldConfig, saver *Saver, stats *Stats, log *slog.Logger) *World {
	return &World{
		cfg:       cfg,
		grid:      NewGrid(cfg.MinX, cfg.MinZ, cfg.MaxX, cfg.MaxZ, cfg.CellSize),
		log:       log,
		saver:     saver,
		events:    make(chan any, 16384),
		players:   make(map[uint32]*Player),
		byAccount: make(map[int64]*Player),
		byName:    make(map[string]*Player),
		byResume:  make(map[string]*Player),
		stats:     stats,
	}
}

// Post, dünya döngüsüne bir olay gönderir (her goroutine'den çağrılabilir).
func (w *World) Post(ev any) { w.events <- ev }

// Run, ctx iptal edilene kadar dünyayı çalıştırır; çıkarken herkesi kaydeder.
func (w *World) Run(ctx context.Context) {
	period := time.Second / time.Duration(w.cfg.TickRate)
	ticker := time.NewTicker(period)
	defer ticker.Stop()
	for {
		select {
		case <-ctx.Done():
			w.shutdown()
			return
		case ev := <-w.events:
			w.handle(ev)
		case <-ticker.C:
			start := time.Now()
			w.doTick()
			took := time.Since(start)
			w.stats.TickMicros.Set(took.Microseconds())
			if took > period {
				w.log.Warn("tick gecikti", "sure", took, "oyuncu", len(w.players))
			}
		}
	}
}

func (w *World) handle(ev any) {
	switch e := ev.(type) {
	case evJoin:
		e.reply <- w.join(e)
	case evResume:
		e.reply <- w.resume(e)
	case evPacket:
		if e.player.conn != e.conn { // eski bağlantıdan kalan paket
			return
		}
		w.handlePacket(e.player, e.env)
	case evDisconnect:
		p := e.player
		if p.conn == e.conn && p.conn != nil {
			p.conn = nil
			p.linkdeadAt = time.Now()
			p.Moving = false
			p.dirty = true
		}
	}
}

func enterResp(r pb.ResultCode) *pb.Envelope {
	return &pb.Envelope{Payload: &pb.Envelope_EnterWorldResp{EnterWorldResp: &pb.EnterWorldResponse{Result: r}}}
}

func (w *World) join(e evJoin) joinResult {
	// Aynı hesap zaten oyunda mı? (ör. uygulama kapanıp yeniden açıldı)
	if old := w.byAccount[e.ticket.AccountID]; old != nil {
		if old.char.ID == e.char.ID {
			// Aynı karakter: veritabanından değil bellekteki güncel halinden devam et.
			w.attach(old, e.conn)
			return joinResult{player: old, resp: w.enterWorldOK(old)}
		}
		w.removePlayer(old, "aynı hesapla başka karakter girdi")
	}
	if len(w.players) >= w.cfg.MaxPlayers {
		return joinResult{resp: enterResp(pb.ResultCode_ERR_SERVER_FULL)}
	}

	w.nextID++
	if w.nextID == 0 {
		w.nextID = 1
	}
	ch := e.char
	x, z := ch.X, ch.Z
	if ch.MapID != w.cfg.MapID || !w.grid.InBounds(x, z) {
		// Başka haritadaysa (ileride çoklu harita) şimdilik bu haritanın ortasına koy.
		x, z = (w.cfg.MinX+w.cfg.MaxX)/2, (w.cfg.MinZ+w.cfg.MaxZ)/2
	}
	p := &Player{
		Entity: Entity{
			ID: w.nextID, Kind: KindPlayer, Name: ch.Name,
			Class: pb.CharacterClass(ch.Class), Faction: pb.Faction(ch.Faction), Level: ch.Level,
			X: x, Z: z, Yaw: ch.Yaw, cell: -1,
		},
		char:     ch,
		known:    make(map[uint32]uint32),
		lastSave: time.Now(),
	}
	w.players[p.ID] = p
	w.byAccount[ch.AccountID] = p
	w.byName[strings.ToLower(ch.Name)] = p
	w.grid.Add(&p.Entity)
	w.attach(p, e.conn)
	w.stats.Players.Set(int64(len(w.players)))
	w.log.Info("oyuncu girdi", "isim", p.Name, "varlik", p.ID, "ip", e.conn.RemoteIP, "toplam", len(w.players))
	return joinResult{player: p, resp: w.enterWorldOK(p)}
}

// attach, oyuncuya yeni bir bağlantı bağlar ve yeni bir devam jetonu verir.
func (w *World) attach(p *Player, c *netx.Conn) {
	if p.conn != nil && p.conn != c {
		p.conn.SendAndClose(&pb.Envelope{Payload: &pb.Envelope_Kick{Kick: &pb.Kick{
			Reason: pb.ResultCode_OK, Message: "başka bir cihazdan bağlanıldı"}}})
	}
	p.conn = c
	p.linkdeadAt = time.Time{}
	if p.resumeToken != "" {
		delete(w.byResume, p.resumeToken)
	}
	p.resumeToken = session.NewToken()
	w.byResume[p.resumeToken] = p
	p.lastMove = time.Now()
	// Görüş listesini sıfırla: bir sonraki tick'te çevredeki herkes yeniden gönderilir.
	clear(p.known)
}

func (w *World) enterWorldOK(p *Player) *pb.Envelope {
	return &pb.Envelope{Payload: &pb.Envelope_EnterWorldResp{EnterWorldResp: &pb.EnterWorldResponse{
		Result:             pb.ResultCode_OK,
		EntityId:           p.ID,
		Character:          &pb.CharacterSummary{Id: p.char.ID, Name: p.Name, Class: p.Class, Faction: p.Faction, Level: p.Level, MapId: w.cfg.MapID},
		Position:           &pb.Vec2{X: p.X, Z: p.Z},
		Yaw:                p.Yaw,
		MoveSpeed:          w.cfg.MoveSpeed,
		TickRate:           int32(w.cfg.TickRate),
		ResumeToken:        p.resumeToken,
		ResumeGraceSeconds: int32(w.cfg.ResumeGrace.Seconds()),
		MapMin:             &pb.Vec2{X: w.cfg.MinX, Z: w.cfg.MinZ},
		MapMax:             &pb.Vec2{X: w.cfg.MaxX, Z: w.cfg.MaxZ},
	}}}
}

func (w *World) resume(e evResume) joinResult {
	p := w.byResume[e.token]
	if p == nil {
		return joinResult{resp: &pb.Envelope{Payload: &pb.Envelope_ResumeResp{ResumeResp: &pb.ResumeResponse{
			Result: pb.ResultCode_ERR_INVALID_TOKEN}}}}
	}
	w.attach(p, e.conn)
	w.stats.Resumes.Add(1)
	return joinResult{player: p, resp: &pb.Envelope{Payload: &pb.Envelope_ResumeResp{ResumeResp: &pb.ResumeResponse{
		Result:      pb.ResultCode_OK,
		EntityId:    p.ID,
		Position:    &pb.Vec2{X: p.X, Z: p.Z},
		Yaw:         p.Yaw,
		ResumeToken: p.resumeToken,
	}}}}
}

func (w *World) removePlayer(p *Player, reason string) {
	if p.conn != nil {
		p.conn.SendAndClose(&pb.Envelope{Payload: &pb.Envelope_Kick{Kick: &pb.Kick{Message: reason}}})
		p.conn = nil
	}
	w.grid.Remove(&p.Entity)
	delete(w.players, p.ID)
	if w.byAccount[p.char.AccountID] == p {
		delete(w.byAccount, p.char.AccountID)
	}
	if w.byName[strings.ToLower(p.Name)] == p {
		delete(w.byName, strings.ToLower(p.Name))
	}
	delete(w.byResume, p.resumeToken)
	w.saveAsync(p)
	w.stats.Players.Set(int64(len(w.players)))
	w.log.Info("oyuncu çıktı", "isim", p.Name, "neden", reason, "toplam", len(w.players))
	// Diğer oyuncuların görüş listesinden bir sonraki tick'te otomatik düşer.
}

func (w *World) saveAsync(p *Player) {
	p.char.X, p.char.Z, p.char.Yaw = p.X, p.Z, p.Yaw
	p.char.MapID = w.cfg.MapID
	p.char.Level = p.Level
	snapshot := *p.char
	p.lastSave = time.Now()
	w.saver.Save(&snapshot)
}

// ---- Paketler ----

func (w *World) handlePacket(p *Player, env *pb.Envelope) {
	switch m := env.Payload.(type) {
	case *pb.Envelope_MoveReq:
		w.handleMove(p, m.MoveReq)
	case *pb.Envelope_ChatSend:
		w.handleChat(p, m.ChatSend)
	}
}

func finite(f float32) bool {
	return !math.IsNaN(float64(f)) && !math.IsInf(float64(f), 0)
}

// handleMove: istemci konumunu kendisi hesaplar ve bildirir; sunucu bunun fiziksel olarak
// mümkün olup olmadığını (hız, harita sınırı) kontrol eder. Değilse istemciyi geri çeker.
func (w *World) handleMove(p *Player, req *pb.MoveRequest) {
	if req.Position == nil {
		return
	}
	nx, nz, yaw := req.Position.X, req.Position.Z, req.Yaw
	now := time.Now()
	if !finite(nx) || !finite(nz) || !finite(yaw) {
		w.correct(p)
		return
	}
	dt := float32(min(now.Sub(p.lastMove).Seconds(), 1.0))
	allowed := w.cfg.MoveSpeed*dt*1.25 + 0.5 // ağ gecikmesi için pay
	dx, dz := nx-p.X, nz-p.Z
	dist := float32(math.Sqrt(float64(dx*dx + dz*dz)))
	if dist > allowed || !w.grid.InBounds(nx, nz) {
		w.stats.Corrections.Add(1)
		w.correct(p)
		p.lastMove = now
		return
	}
	p.lastMove = now
	if dist > 0 || p.Yaw != yaw || p.Moving != req.Moving {
		p.X, p.Z, p.Yaw, p.Moving = nx, nz, yaw, req.Moving
		p.dirty = true
		w.grid.Moved(&p.Entity)
	}
}

func (w *World) correct(p *Player) {
	if p.conn == nil {
		return
	}
	p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_Correction{Correction: &pb.PositionCorrection{
		Position: &pb.Vec2{X: p.X, Z: p.Z}, Yaw: p.Yaw}}})
}

func sanitizeChat(s string) string {
	if !utf8.ValidString(s) {
		return ""
	}
	var b strings.Builder
	n := 0
	for _, r := range s {
		if unicode.IsControl(r) {
			continue
		}
		b.WriteRune(r)
		n++
		if n >= maxChatRunes {
			break
		}
	}
	return strings.TrimSpace(b.String())
}

func (w *World) handleChat(p *Player, req *pb.ChatSend) {
	now := time.Now()
	if now.Sub(p.lastChat) < w.cfg.ChatCooldown {
		p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_Error{Error: &pb.ErrorResponse{
			Result: pb.ResultCode_ERR_RATE_LIMITED, Message: "çok hızlı yazıyorsun"}}})
		return
	}
	text := sanitizeChat(req.Text)
	if text == "" {
		return
	}
	p.lastChat = now
	w.stats.Chats.Add(1)
	msg := &pb.Envelope{Payload: &pb.Envelope_ChatMsg{ChatMsg: &pb.ChatMessage{
		Channel: req.Channel, FromName: p.Name, FromEntityId: p.ID, Text: text}}}

	switch req.Channel {
	case pb.ChatChannel_CHAT_LOCAL:
		w.grid.ForEachNear(p.X, p.Z, viewRadiusCells, func(e *Entity) {
			if e.Kind == KindPlayer {
				if op := w.players[e.ID]; op != nil && op.conn != nil {
					op.conn.Send(msg)
				}
			}
		})
	case pb.ChatChannel_CHAT_GLOBAL:
		for _, op := range w.players {
			if op.conn != nil {
				op.conn.Send(msg)
			}
		}
	case pb.ChatChannel_CHAT_WHISPER:
		target := w.byName[strings.ToLower(req.TargetName)]
		if target == nil || target.conn == nil {
			p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_Error{Error: &pb.ErrorResponse{
				Result: pb.ResultCode_ERR_CHARACTER_NOT_FOUND, Message: "oyuncu çevrimiçi değil"}}})
			return
		}
		target.conn.Send(msg)
		if target != p {
			p.conn.Send(msg) // gönderen de kendi fısıltısını görsün
		}
	}
}

// ---- Tick ----

func (w *World) doTick() {
	w.tick++
	tick := w.tick
	now := time.Now()

	for _, p := range w.players {
		if p.conn == nil {
			continue
		}
		var upd *pb.WorldUpdate
		ensure := func() {
			if upd == nil {
				upd = &pb.WorldUpdate{Tick: tick}
			}
		}
		w.grid.ForEachNear(p.X, p.Z, viewRadiusCells, func(e *Entity) {
			if e.ID == p.ID {
				return
			}
			if _, seen := p.known[e.ID]; !seen {
				ensure()
				upd.Spawns = append(upd.Spawns, e.info())
			} else if e.dirty {
				ensure()
				upd.Moves = append(upd.Moves, &pb.EntityMove{
					EntityId: e.ID, Position: &pb.Vec2{X: e.X, Z: e.Z}, Yaw: e.Yaw, Moving: e.Moving})
			}
			p.known[e.ID] = tick
		})
		for id, t := range p.known {
			if t != tick {
				ensure()
				upd.Despawns = append(upd.Despawns, id)
				delete(p.known, id)
			}
		}
		if upd != nil {
			p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_WorldUpdate{WorldUpdate: upd}})
		}
	}

	for _, p := range w.players {
		p.dirty = false
		if p.conn == nil && now.Sub(p.linkdeadAt) > w.cfg.ResumeGrace {
			w.removePlayer(p, "bağlantı zaman aşımı")
			continue
		}
		if now.Sub(p.lastSave) > w.cfg.SaveInterval {
			w.saveAsync(p)
		}
	}
}

func (w *World) shutdown() {
	w.log.Info("dünya kapanıyor, oyuncular kaydediliyor", "oyuncu", len(w.players))
	for _, p := range w.players {
		w.removePlayer(p, "sunucu kapanıyor")
	}
}
