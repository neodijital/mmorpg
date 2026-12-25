// Package login: hesap kaydı/girişi, karakter listesi ve oluşturma, oyun sunucusuna yönlendirme.
package login

import (
	"context"
	"errors"
	"fmt"
	"log/slog"
	"net"
	"net/http"
	"runtime"
	"runtime/debug"
	"strings"
	"sync"
	"time"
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

	// GMNames: yönetici karakterlerinin adları (gamedata.GMNames); başkası alamaz.
	GMNames []string

	// bcrypt CPU yoğun: aynı anda en fazla bu kadar hash hesaplanır.
	hashSem chan struct{}
	// Var olmayan kullanıcı için de bcrypt çalıştırıp süre farkından bilgi sızmasını önler.
	dummyHash []byte

	// Güncelleme (HTTP) bağlantıları; ilk HTTP isteğinde kurulur.
	httpOnce  sync.Once
	httpConns *chanListener
	fark      farkCache

	// Site ve güncelleme sayfaları; ilk HTTP sunucusu kurulurken hazırlanır.
	httpHazir   sync.Once
	httpHandler http.Handler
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
	go s.kapanisDongusu(ctx)
	go s.ServeWeb(ctx)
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
		go s.route(ctx, nc)
	}
}

type connState struct {
	// Girişi ERR_ACCOUNT_BANNED dönen hesap: yalnız itiraz yazabilir.
	bannedID   int64
	bannedName string

	accountID int64
	username  string
	sifreOzet string // girişteki şifre özeti: şifre değişince bu bağlantının girişi düşer (oturumBak)
}

func (s *Server) handleConn(ctx context.Context, c *netx.Conn) {
	defer func() { // tek bir bağlantının hatası login sunucusunu kapatmasın
		if r := recover(); r != nil {
			c.Close()
			s.log.Error("login bağlantısında panik", "ip", c.RemoteIP, "hata", r, "yigin", string(debug.Stack()))
		}
	}()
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

	switch env.Payload.(type) {
	case *pb.Envelope_CharListReq, *pb.Envelope_CreateCharReq, *pb.Envelope_SelectCharReq, *pb.Envelope_DeleteCharReq,
		*pb.Envelope_RestoreCharReq:
		s.oturumBak(ctx, st) // şifre soran işlemler zaten güncel şifreye bakar
	}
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
	case *pb.Envelope_ChangePasswordReq:
		return wrapAccount(s.changePassword(ctx, c, st, m.ChangePasswordReq))
	case *pb.Envelope_RecoveryCodeReq:
		return wrapAccount(s.newRecoveryCode(ctx, c, st, m.RecoveryCodeReq))
	case *pb.Envelope_RecoverReq:
		return wrapAccount(s.recoverAccount(ctx, c, m.RecoverReq))
	case *pb.Envelope_DeleteCharReq:
		return wrapAccount(s.deleteChar(ctx, st, m.DeleteCharReq))
	case *pb.Envelope_RestoreCharReq:
		return wrapAccount(s.restoreChar(ctx, st, m.RestoreCharReq))
	case *pb.Envelope_DeleteAccountReq:
		return wrapAccount(s.deleteAccount(ctx, c, st, m.DeleteAccountReq))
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

// withHashSlot, sırası gelince f'yi çalıştırır; ctx biterse çalıştırmadan false döner (giriş yağmurunda bekleyenler
// birikip sunucuyu dakikalarca meşgul etmesin).
func (s *Server) withHashSlot(ctx context.Context, f func()) bool {
	select {
	case s.hashSem <- struct{}{}:
	case <-ctx.Done():
		return false
	}
	defer func() { <-s.hashSem }()
	f()
	return true
}

// kolaySifreler: saldırganların ilk denediği şifreler. Hesap açarken kabul edilmez.
var kolaySifreler = map[string]bool{"123456": true, "1234567": true, "12345678": true, "123456789": true, "1234567890": true,
	"0123456789": true, "123123": true, "123321": true, "654321": true, "112233": true, "121212": true, "987654321": true,
	"qwerty": true, "qwerty123": true, "password": true, "abc123": true, "asdasd": true, "asdfgh": true, "123qwe": true, "1q2w3e": true,
	"sifre1": true, "şifre": true, "parola": true, "sifresifre": true, "galatasaray": true, "fenerbahce": true, "besiktas": true,
	"trabzonspor": true, "istanbul": true, "seniseviyorum": true, "askim1": true, "elvoras": true, "diyarlar": true}

// kolaySifre: kullanıcı adıyla aynı, tek harfin tekrarı ya da herkesin kullandığı bir şifre mi.
func kolaySifre(user, pass string) bool {
	p := strings.ToLower(pass)
	return kolaySifreler[p] || p == strings.ToLower(user) || strings.Trim(p, p[:1]) == ""
}

func (s *Server) register(ctx context.Context, c *netx.Conn, req *pb.RegisterRequest) pb.ResultCode {
	if !s.versionOK(req.ClientVersion) {
		return pb.ResultCode_ERR_VERSION_MISMATCH
	}
	if !ValidUsername(req.Username) {
		return pb.ResultCode_ERR_INVALID_USERNAME
	}
	if !ValidPassword(req.Password) || kolaySifre(req.Username, req.Password) {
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
	if !s.withHashSlot(ctx, func() { hash, err = bcrypt.GenerateFromPassword([]byte(req.Password), bcryptCost) }) {
		return pb.ResultCode_ERR_RATE_LIMITED
	}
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
	st.username, st.sifreOzet = acc.Username, acc.PasswordHash
	_ = s.store.TouchLogin(ctx, acc.ID, c.RemoteIP)
	resp := &pb.LoginResponse{Result: pb.ResultCode_OK, AccountId: acc.ID, Username: acc.Username}
	if iptal, err := s.store.CancelDeletion(ctx, acc.ID); err != nil {
		s.log.Error("hesap silme iptal edilemedi", "hesap", acc.ID, "hata", err)
		return &pb.LoginResponse{Result: pb.ResultCode_ERR_INTERNAL} // girişe izin verilirse hesap oynanırken silinebilirdi
	} else if iptal {
		resp.DeletionCancelled = true
		s.log.Info("hesap silme iptal", "hesap", acc.ID)
	}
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
	ipKey, limit := "login:"+c.RemoteIP, int64(s.cfg.Login.MaxFailedLoginsPerMinute)
	if s.cokDeneme(ctx, ipKey, limit) {
		return nil, pb.ResultCode_ERR_RATE_LIMITED
	}
	fail := func(code pb.ResultCode) (*store.Account, pb.ResultCode) {
		_, _ = s.sessions.CountFailure(ctx, ipKey, time.Minute)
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
	// Çok adresten tek hesaba şifre denemesi: hesabın kendi sınırı da var. Sahibi kilitlenmesin diye son girdiği
	// adres ve cihaz anahtarıyla giriş bunun dışındadır. Olmayan hesap da sayılır, yoksa hangi adın kayıtlı olduğu
	// yanıttan anlaşılırdı.
	accKey := ""
	if acc == nil || acc.LastIP != c.RemoteIP {
		accKey = "hesap:" + strings.ToLower(req.Username)
	}
	// Sınırlar sıra gelince bakılır ve yanlış deneme sıra bırakılmadan sayılır: aynı anda açılan yüzlerce bağlantı
	// sınırı aşamaz (en çok işlemci sayısı kadar taşar), aynı adresten birlikte giren dürüst oyuncular da takılmaz.
	code := pb.ResultCode_ERR_RATE_LIMITED
	s.withHashSlot(ctx, func() {
		if s.cokDeneme(ctx, ipKey, limit) {
			return
		}
		if accKey != "" && s.cokDeneme(ctx, accKey, hesapDeneme) {
			s.log.Warn("hesaba çok sayıda şifre denemesi", "kullanici", req.Username, "ip", c.RemoteIP)
			return
		}
		if bcrypt.CompareHashAndPassword(hash, []byte(req.Password)) == nil && acc != nil {
			code = pb.ResultCode_OK
			return
		}
		if accKey != "" {
			_, _ = s.sessions.CountFailure(ctx, accKey, hesapPencere)
		}
		_, code = fail(pb.ResultCode_ERR_INVALID_CREDENTIALS)
	})
	if code != pb.ResultCode_OK {
		return nil, code
	}
	return acc, pb.ResultCode_OK
}

// Bir hesaba hesapPencere içinde en çok hesapDeneme yanlış şifre (bütün adreslerden toplam).
const (
	hesapDeneme  = 20
	hesapPencere = 15 * time.Minute
)

// cokDeneme: anahtarın yanlış deneme sınırı doldu mu. Redis'e ulaşılamazsa giriş engellenmez.
func (s *Server) cokDeneme(ctx context.Context, key string, limit int64) bool {
	n, err := s.sessions.Failures(ctx, key)
	return err == nil && n >= limit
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
	s.silinenler(ctx, st, resp)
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
	// GM yetkisi karakterin adından gelir (genel.yaml → gm.karakterler): silinince boşalan adı başkası alamasın,
	// benzeriyle de kimse yönetici gibi görünmesin.
	if ayni, taklit := s.gmAdi(req.Name); taklit {
		return &pb.CreateCharacterResponse{Result: pb.ResultCode_ERR_NAME_TAKEN}
	} else if ayni {
		owner, err := s.store.FirstNameOwner(ctx, req.Name)
		if err != nil {
			s.log.Error("ad sahibi okunamadı", "hata", err)
			return &pb.CreateCharacterResponse{Result: pb.ResultCode_ERR_INTERNAL}
		}
		if owner != 0 && owner != st.accountID {
			s.log.Warn("GM adı başka hesaptan istendi", "hesap", st.accountID, "isim", req.Name)
			return &pb.CreateCharacterResponse{Result: pb.ResultCode_ERR_NAME_TAKEN}
		}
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
		Yaw:   s.cfg.Login.StartYaw,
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
