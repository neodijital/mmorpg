// Package login: hesap kaydı/girişi, karakter listesi ve oluşturma, oyun sunucusuna yönlendirme.
package login

import (
	"context"
	"errors"
	"fmt"
	"log/slog"
	"net"
	"runtime"
	"strings"
	"sync"
	"time"
	"unicode"
	"unicode/utf8"

	"golang.org/x/crypto/bcrypt"

	"mmo/internal/apk"
	"mmo/internal/config"
	"mmo/internal/game"
	"mmo/internal/netx"
	"mmo/internal/pb"
	"mmo/internal/session"
	"mmo/internal/store"
	"mmo/internal/suzgec"
)

const bcryptCost = 11

type Server struct {
	cfg      config.Config
	store    *store.Store
	sessions *session.Store
	log      *slog.Logger

	// bcrypt CPU yoğun: aynı anda en fazla bu kadar hash hesaplanır.
	hashSem chan struct{}
	// Var olmayan kullanıcı için de bcrypt çalıştırıp süre farkından bilgi sızmasını önler.
	dummyHash []byte

	// Güncelleme (HTTP) bağlantıları; ilk HTTP isteğinde kurulur.
	httpOnce  sync.Once
	httpConns *chanListener
	fark      farkCache
}

func NewServer(cfg config.Config, st *store.Store, ss *session.Store, log *slog.Logger) *Server {
	dummy, _ := bcrypt.GenerateFromPassword([]byte("dummy-password"), bcryptCost)
	return &Server{
		cfg:       cfg,
		store:     st,
		sessions:  ss,
		log:       log,
		hashSem:   make(chan struct{}, runtime.NumCPU()),
		dummyHash: dummy,
	}
}

// Serve bağlantıları kabul eder; ctx iptal edilince durur.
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
			var ne net.Error
			if errors.As(err, &ne) && ne.Timeout() {
				time.Sleep(50 * time.Millisecond)
				continue
			}
			return err
		}
		go s.route(ctx, nc)
	}
}

type connState struct {
	// Girişi ERR_ACCOUNT_BANNED dönen hesap: yalnız itiraz yazabilir.
	bannedID   int64
	bannedName string

	accountID int64
	username  string
}

func (s *Server) handleConn(ctx context.Context, c *netx.Conn) {
	st := &connState{}
	err := c.ReadLoop(2*time.Minute, 20, func(env *pb.Envelope) error {
		resp := s.dispatch(ctx, c, st, env)
		if resp != nil {
			resp.Seq = env.Seq
			c.Send(resp)
		}
		return nil
	})
	if err != nil && !isNormalClose(err) {
		s.log.Debug("login bağlantısı kapandı", "ip", c.RemoteIP, "hata", err)
	}
}

func isNormalClose(err error) bool {
	return errors.Is(err, net.ErrClosed) || strings.Contains(err.Error(), "EOF") ||
		strings.Contains(err.Error(), "connection reset")
}

func (s *Server) dispatch(ctx context.Context, c *netx.Conn, st *connState, env *pb.Envelope) *pb.Envelope {
	ctx, cancel := context.WithTimeout(ctx, 10*time.Second)
	defer cancel()

	switch m := env.Payload.(type) {
	case *pb.Envelope_Ping:
		return &pb.Envelope{Payload: &pb.Envelope_Pong{Pong: &pb.Pong{
			ClientTimeMs: m.Ping.ClientTimeMs, ServerTimeMs: time.Now().UnixMilli()}}}
	case *pb.Envelope_RegisterReq:
		return wrapRegister(s.register(ctx, c, m.RegisterReq))
	case *pb.Envelope_LoginReq:
		return &pb.Envelope{Payload: &pb.Envelope_LoginResp{LoginResp: s.login(ctx, c, st, m.LoginReq)}}
	case *pb.Envelope_ForgetDeviceReq:
		if t := m.ForgetDeviceReq.DeviceToken; validDeviceToken(t) {
			if err := s.store.RemoveDevice(ctx, t); err != nil {
				s.log.Error("cihaz anahtarı silinemedi", "hata", err)
			}
		}
		return nil
	case *pb.Envelope_AppealReq:
		return &pb.Envelope{Payload: &pb.Envelope_ReportResult{ReportResult: s.appeal(ctx, st, m.AppealReq)}}
	case *pb.Envelope_CharListReq:
		return &pb.Envelope{Payload: &pb.Envelope_CharListResp{CharListResp: s.charList(ctx, st)}}
	case *pb.Envelope_CreateCharReq:
		return &pb.Envelope{Payload: &pb.Envelope_CreateCharResp{CreateCharResp: s.createChar(ctx, st, m.CreateCharReq)}}
	case *pb.Envelope_SelectCharReq:
		return &pb.Envelope{Payload: &pb.Envelope_SelectCharResp{SelectCharResp: s.selectChar(ctx, st, m.SelectCharReq)}}
	default:
		return &pb.Envelope{Payload: &pb.Envelope_Error{Error: &pb.ErrorResponse{
			Result: pb.ResultCode_ERR_BAD_REQUEST, Message: "login sunucusu bu mesajı tanımıyor"}}}
	}
}

// appeal, kapalı hesabın itirazını GM'lerin listesine yazar (/sikayetler). Girişi reddedilmiş bağlantıda geçer:
// kimlik o girişte doğrulanmıştır.
func (s *Server) appeal(ctx context.Context, st *connState, req *pb.AppealRequest) *pb.ReportResult {
	if st.bannedID == 0 {
		return &pb.ReportResult{Message: "Önce giriş yapmayı dene."}
	}
	text := strings.TrimSpace(strings.ToValidUTF8(strings.ReplaceAll(req.Text, "\x00", ""), ""))
	if n := utf8.RuneCountInString(text); n < 10 || n > maxAppeal {
		return &pb.ReportResult{Message: fmt.Sprintf("İtirazını 10 ile %d harf arasında yaz.", maxAppeal)}
	}
	ok, err := s.store.AddAppeal(ctx, st.bannedID, st.bannedName, text, int16(pb.ReportReason_REPORT_APPEAL))
	if err != nil {
		s.log.Error("itiraz yazılamadı", "hata", err)
		return &pb.ReportResult{Message: "İtirazın kaydedilemedi, biraz sonra tekrar dene."}
	}
	if !ok {
		return &pb.ReportResult{Message: "Bekleyen bir itirazın var. Cevabı bu ekranda göreceksin."}
	}
	s.log.Info("itiraz", "hesap", st.bannedID)
	return &pb.ReportResult{Ok: true, Message: "İtirazın bize ulaştı. Cevabı giriş yaparken bu ekranda göreceksin."}
}

const maxAppeal = 500

func wrapRegister(r pb.ResultCode) *pb.Envelope {
	return &pb.Envelope{Payload: &pb.Envelope_RegisterResp{RegisterResp: &pb.RegisterResponse{Result: r}}}
}

// validDeviceToken: session.NewToken biçimi (32 karakter); saçma uzunlukta girdi veritabanına gitmesin.
func validDeviceToken(t string) bool { return len(t) >= 16 && len(t) <= 64 }

func (s *Server) versionOK(v int32) bool {
	return s.cfg.MinClientVersion == 0 || v >= s.cfg.MinClientVersion
}

// eskiUygulama: telefondaki sürümden yenisi sunuluyor mu (apk.go). Güncellemeden giriş yapılmaz.
func (s *Server) eskiUygulama(app int32) bool {
	son, _ := apk.Latest(s.cfg.Login.UpdateDir)
	return apk.Eski(app, son.Code)
}

// ValidUsername: 3-20 karakter, sadece İngilizce harf, rakam ve alt çizgi.
func ValidUsername(u string) bool {
	if len(u) < 3 || len(u) > 20 {
		return false
	}
	for _, r := range u {
		if !(r == '_' || (r >= '0' && r <= '9') || (r >= 'a' && r <= 'z') || (r >= 'A' && r <= 'Z')) {
			return false
		}
	}
	return true
}

func ValidPassword(p string) bool {
	return len(p) >= 6 && len(p) <= 64 // bcrypt 72 baytı aşamaz
}

// ValidCharacterName: 2-16 harf/rakam; Türkçe harfler dahil her dilden harf olabilir,
// boşluk ve sembol olmaz, rakamla başlayamaz.
func ValidCharacterName(n string) bool {
	count := utf8.RuneCountInString(n)
	if count < 2 || count > 16 || !utf8.ValidString(n) {
		return false
	}
	for i, r := range n {
		if i == 0 && !unicode.IsLetter(r) {
			return false
		}
		if !unicode.IsLetter(r) && !unicode.IsDigit(r) {
			return false
		}
	}
	return true
}

func (s *Server) withHashSlot(f func()) {
	s.hashSem <- struct{}{}
	defer func() { <-s.hashSem }()
	f()
}

func (s *Server) register(ctx context.Context, c *netx.Conn, req *pb.RegisterRequest) pb.ResultCode {
	if !s.versionOK(req.ClientVersion) {
		return pb.ResultCode_ERR_VERSION_MISMATCH
	}
	if !ValidUsername(req.Username) {
		return pb.ResultCode_ERR_INVALID_USERNAME
	}
	if !ValidPassword(req.Password) {
		return pb.ResultCode_ERR_INVALID_PASSWORD
	}
	// Aynı IP'den seri hesap açmayı sınırla.
	if lim := s.cfg.Login.MaxRegistrationsPerHour; lim > 0 {
		if n, err := s.sessions.CountFailure(ctx, "reg:"+c.RemoteIP, time.Hour); err == nil && n > int64(lim) {
			return pb.ResultCode_ERR_RATE_LIMITED
		}
	}
	var hash []byte
	var err error
	s.withHashSlot(func() { hash, err = bcrypt.GenerateFromPassword([]byte(req.Password), bcryptCost) })
	if err != nil {
		return pb.ResultCode_ERR_INTERNAL
	}
	id, err := s.store.CreateAccount(ctx, req.Username, string(hash))
	if errors.Is(err, store.ErrDuplicate) {
		return pb.ResultCode_ERR_USERNAME_TAKEN
	}
	if err != nil {
		s.log.Error("hesap oluşturulamadı", "hata", err)
		return pb.ResultCode_ERR_INTERNAL
	}
	s.log.Info("yeni hesap", "id", id, "kullanici", req.Username, "ip", c.RemoteIP)
	return pb.ResultCode_OK
}

func (s *Server) login(ctx context.Context, c *netx.Conn, st *connState, req *pb.LoginRequest) *pb.LoginResponse {
	acc, code := s.authenticate(ctx, c, req)
	if code != pb.ResultCode_OK {
		return &pb.LoginResponse{Result: code}
	}
	if acc.BannedUntil != nil && acc.BannedUntil.After(time.Now()) {
		st.bannedID, st.bannedName = acc.ID, acc.Username
		reason := acc.BanReason
		if answer, err := s.store.AppealAnswer(ctx, acc.ID, int16(pb.ReportReason_REPORT_APPEAL)); err == nil && answer != "" {
			reason += "\nSon itirazına cevap: " + answer
		}
		return &pb.LoginResponse{Result: pb.ResultCode_ERR_ACCOUNT_BANNED, BanReason: reason, BannedUntilMs: acc.BannedUntil.UnixMilli()}
	}
	st.accountID = acc.ID
	st.username = acc.Username
	_ = s.store.TouchLogin(ctx, acc.ID, c.RemoteIP)
	resp := &pb.LoginResponse{Result: pb.ResultCode_OK, AccountId: acc.ID, Username: acc.Username}
	if req.Remember && req.DeviceToken == "" {
		// Anahtar verilemezse giriş yine geçerlidir; oyuncu bir dahaki sefere şifresini yazar.
		if t := session.NewToken(); s.store.AddDevice(ctx, acc.ID, t) == nil {
			resp.DeviceToken = t
		} else {
			s.log.Error("cihaz anahtarı kaydedilemedi", "hesap", acc.ID)
		}
	}
	return resp
}

// authenticate, girişin sahibini bulur: cihaz anahtarı doluysa onunla, değilse kullanıcı adı ve şifreyle.
func (s *Server) authenticate(ctx context.Context, c *netx.Conn, req *pb.LoginRequest) (*store.Account, pb.ResultCode) {
	if !s.versionOK(req.ClientVersion) || s.eskiUygulama(req.AppCode) {
		return nil, pb.ResultCode_ERR_VERSION_MISMATCH
	}
	limitKey := "login:" + c.RemoteIP
	if n, err := s.sessions.Failures(ctx, limitKey); err == nil && n >= int64(s.cfg.Login.MaxFailedLoginsPerMinute) {
		return nil, pb.ResultCode_ERR_RATE_LIMITED
	}
	fail := func(code pb.ResultCode) (*store.Account, pb.ResultCode) {
		_, _ = s.sessions.CountFailure(ctx, limitKey, time.Minute)
		return nil, code
	}
	if req.DeviceToken != "" {
		if !validDeviceToken(req.DeviceToken) {
			return fail(pb.ResultCode_ERR_INVALID_TOKEN)
		}
		acc, err := s.store.AccountByDevice(ctx, req.DeviceToken)
		if errors.Is(err, store.ErrNotFound) {
			return fail(pb.ResultCode_ERR_INVALID_TOKEN)
		}
		if err != nil {
			s.log.Error("cihaz anahtarı okunamadı", "hata", err)
			return nil, pb.ResultCode_ERR_INTERNAL
		}
		return acc, pb.ResultCode_OK
	}
	if !ValidUsername(req.Username) || !ValidPassword(req.Password) {
		return fail(pb.ResultCode_ERR_INVALID_CREDENTIALS)
	}
	acc, err := s.store.AccountByUsername(ctx, req.Username)
	if err != nil && !errors.Is(err, store.ErrNotFound) {
		s.log.Error("hesap okunamadı", "hata", err)
		return nil, pb.ResultCode_ERR_INTERNAL
	}
	hash := s.dummyHash
	if acc != nil {
		hash = []byte(acc.PasswordHash)
	}
	var cmpErr error
	s.withHashSlot(func() { cmpErr = bcrypt.CompareHashAndPassword(hash, []byte(req.Password)) })
	if acc == nil || cmpErr != nil {
		return fail(pb.ResultCode_ERR_INVALID_CREDENTIALS)
	}
	return acc, pb.ResultCode_OK
}

func toSummary(ch *store.Character) *pb.CharacterSummary {
	return &pb.CharacterSummary{
		Id:      ch.ID,
		Name:    ch.Name,
		Class:   pb.CharacterClass(ch.Class),
		Faction: pb.Faction(ch.Faction),
		Level:   ch.Level,
		MapId:   ch.MapID,
	}
}

func (s *Server) charList(ctx context.Context, st *connState) *pb.CharacterListResponse {
	if st.accountID == 0 {
		return &pb.CharacterListResponse{Result: pb.ResultCode_ERR_NOT_AUTHENTICATED}
	}
	chars, err := s.store.CharactersByAccount(ctx, st.accountID)
	if err != nil {
		s.log.Error("karakterler okunamadı", "hata", err)
		return &pb.CharacterListResponse{Result: pb.ResultCode_ERR_INTERNAL}
	}
	resp := &pb.CharacterListResponse{Result: pb.ResultCode_OK, MaxCharacters: int32(s.cfg.Login.MaxCharacters)}
	for _, ch := range chars {
		sum := toSummary(ch)
		sum.Equipped = game.EquippedFromDB(ch.Equipment)
		resp.Characters = append(resp.Characters, sum)
	}
	return resp
}

func (s *Server) createChar(ctx context.Context, st *connState, req *pb.CreateCharacterRequest) *pb.CreateCharacterResponse {
	if st.accountID == 0 {
		return &pb.CreateCharacterResponse{Result: pb.ResultCode_ERR_NOT_AUTHENTICATED}
	}
	if !ValidCharacterName(req.Name) || !suzgec.AdUygun(req.Name) {
		return &pb.CreateCharacterResponse{Result: pb.ResultCode_ERR_INVALID_NAME}
	}
	if req.Class < pb.CharacterClass_CLASS_WARRIOR || req.Class > pb.CharacterClass_CLASS_PRIEST ||
		(req.Faction != pb.Faction_FACTION_FIRST && req.Faction != pb.Faction_FACTION_SECOND) {
		return &pb.CreateCharacterResponse{Result: pb.ResultCode_ERR_BAD_REQUEST}
	}
	ch := &store.Character{
		AccountID: st.accountID,
		Name:      req.Name,
		Class:     int16(req.Class),
		Faction:   int16(req.Faction),
		Level:     1,
		// Çok büyük yazılır: oyun sunucusu ilk girişte sınıfın azami HP/MP'sine indirir (tam dolu başlar).
		HP:    1_000_000,
		MP:    1_000_000,
		MapID: s.cfg.Login.StartMapID,
		X:     s.cfg.Login.StartX,
		Z:     s.cfg.Login.StartZ,
	}
	ok, err := s.store.CreateCharacter(ctx, ch, s.cfg.Login.MaxCharacters)
	switch {
	case errors.Is(err, store.ErrDuplicate):
		return &pb.CreateCharacterResponse{Result: pb.ResultCode_ERR_NAME_TAKEN}
	case err != nil:
		s.log.Error("karakter oluşturulamadı", "hata", err)
		return &pb.CreateCharacterResponse{Result: pb.ResultCode_ERR_INTERNAL}
	case !ok:
		return &pb.CreateCharacterResponse{Result: pb.ResultCode_ERR_CHARACTER_LIMIT}
	}
	s.log.Info("yeni karakter", "hesap", st.accountID, "isim", ch.Name, "id", ch.ID)
	return &pb.CreateCharacterResponse{Result: pb.ResultCode_OK, Character: toSummary(ch)}
}

func (s *Server) selectChar(ctx context.Context, st *connState, req *pb.SelectCharacterRequest) *pb.SelectCharacterResponse {
	if st.accountID == 0 {
		return &pb.SelectCharacterResponse{Result: pb.ResultCode_ERR_NOT_AUTHENTICATED}
	}
	if _, err := s.store.CharacterForAccount(ctx, st.accountID, req.CharacterId); err != nil {
		if errors.Is(err, store.ErrNotFound) {
			return &pb.SelectCharacterResponse{Result: pb.ResultCode_ERR_CHARACTER_NOT_FOUND}
		}
		return &pb.SelectCharacterResponse{Result: pb.ResultCode_ERR_INTERNAL}
	}
	token, err := s.sessions.IssueWorldTicket(ctx,
		session.WorldTicket{AccountID: st.accountID, CharacterID: req.CharacterId},
		s.cfg.Login.WorldTokenTTL.Duration)
	if err != nil {
		s.log.Error("dünya jetonu oluşturulamadı", "hata", err)
		return &pb.SelectCharacterResponse{Result: pb.ResultCode_ERR_INTERNAL}
	}
	return &pb.SelectCharacterResponse{
		Result:     pb.ResultCode_OK,
		GameHost:   s.cfg.Login.GamePublicHost,
		GamePort:   s.cfg.Login.GamePublicPort,
		WorldToken: token,
	}
}
