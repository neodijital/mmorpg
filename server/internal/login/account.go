package login

import (
	"context"
	"crypto/rand"
	"errors"
	"fmt"
	"strings"
	"time"

	"golang.org/x/crypto/bcrypt"

	"mmo/internal/netx"
	"mmo/internal/pb"
	"mmo/internal/session"
	"mmo/internal/store"
)

// Hesap işlemleri: şifre değiştirme, kurtarma kodu, karakter ve hesap silme. Rakip oyunlarda "şifre yenileme maili
// gelmiyor", "karakter silinemiyor" ve "çalınan hesabı geri alamadım" en sık şikâyetler arasında. Oyun e-posta istemediği
// için unutulan şifre, oyuncunun önceden alıp sakladığı tek kullanımlık kurtarma koduyla yenilenir.

func wrapAccount(r *pb.AccountResult) *pb.Envelope {
	return &pb.Envelope{Payload: &pb.Envelope_AccountResult{AccountResult: r}}
}

func olmadi(m string) *pb.AccountResult { return &pb.AccountResult{Message: m} }

const (
	msgGiris     = "Oturumun kapanmış. Yeniden giriş yap."
	msgSunucu    = "Şu an yapılamadı, biraz sonra tekrar dene."
	msgSifre     = "Şifren yanlış."
	msgCokDeneme = "Çok fazla deneme oldu. 15 dakika sonra tekrar dene."
	msgKolay     = "Yeni şifre 6-64 karakter olmalı; kullanıcı adın ya da 123456 gibi kolay bir şifre olamaz."
	msgKurtarma  = "Kullanıcı adı ya da kurtarma kodu yanlış."
	kurtarDeneme = 10
	kodHarfleri  = "ABCDEFGHJKMNPQRSTUVWXYZ23456789" // karışan harfler (I, L, O, 0, 1) yok
	kodUzunluk   = 16
	kapanisAra   = time.Hour
)

// kontrolSifre, giriş yapmış oyuncunun şifresini yeniden sorar; "" doğru, değilse gösterilecek cümle. Deneme sınırı
// girişteki gibi sıranın içinde bakılır ve sayılır (authenticate).
func (s *Server) kontrolSifre(ctx context.Context, c *netx.Conn, st *connState, pass string) string {
	acc, err := s.store.AccountByUsername(ctx, st.username)
	if err != nil || acc.ID != st.accountID {
		return msgSunucu
	}
	// Girişin sayacından ayrı: hesabına şifre denenen oyuncu tam o sırada şifresini değiştirebilsin.
	msg, key := msgSunucu, fmt.Sprintf("islem:%d", acc.ID)
	s.withHashSlot(ctx, func() {
		if s.cokDeneme(ctx, key, hesapDeneme) {
			msg = msgCokDeneme
			return
		}
		if bcrypt.CompareHashAndPassword([]byte(acc.PasswordHash), []byte(pass)) == nil {
			msg = ""
			return
		}
		_, _ = s.sessions.CountFailure(ctx, key, hesapPencere)
		s.log.Info("hesap işleminde yanlış şifre", "hesap", acc.ID, "ip", c.RemoteIP)
		msg = msgSifre
	})
	return msg
}

// oturumBak, bağlantının girişi artık geçerli değilse onu düşürür: şifre bu arada değiştiyse ya da hesap silinmeyi
// bekliyorsa. Yoksa çalınan şifreyle açık tutulan bağlantı, şifre değişse de karakter silip oyuna girebilirdi.
func (s *Server) oturumBak(ctx context.Context, st *connState) {
	if st.accountID == 0 {
		return
	}
	ok, err := s.store.LoginValid(ctx, st.accountID, st.sifreOzet)
	if err != nil {
		s.log.Error("oturum denetlenemedi", "hesap", st.accountID, "hata", err)
		return // veritabanı yoksa asıl işlem de yapılamaz
	}
	if !ok {
		s.log.Info("eski giriş düştü", "hesap", st.accountID)
		st.accountID, st.username, st.sifreOzet = 0, "", ""
	}
}

func (s *Server) yeniOzet(ctx context.Context, pass string) (string, bool) {
	var hash []byte
	var err error
	ok := s.withHashSlot(ctx, func() { hash, err = bcrypt.GenerateFromPassword([]byte(pass), bcryptCost) })
	return string(hash), ok && err == nil
}

func (s *Server) changePassword(ctx context.Context, c *netx.Conn, st *connState, req *pb.ChangePasswordRequest) *pb.AccountResult {
	if st.accountID == 0 {
		return olmadi(msgGiris)
	}
	if !ValidPassword(req.NewPassword) || kolaySifre(st.username, req.NewPassword) {
		return olmadi(msgKolay)
	}
	if m := s.kontrolSifre(ctx, c, st, req.OldPassword); m != "" {
		return olmadi(m)
	}
	hash, ok := s.yeniOzet(ctx, req.NewPassword)
	if !ok {
		return olmadi(msgSunucu)
	}
	// Kurtarma kodu da iptal olur: eski şifreyi bilen biri kendine kod almışsa hesaba onunla dönemesin.
	if err := s.store.SetPassword(ctx, st.accountID, hash); err != nil {
		s.log.Error("şifre değiştirilemedi", "hesap", st.accountID, "hata", err)
		return olmadi(msgSunucu)
	}
	s.log.Info("şifre değişti", "hesap", st.accountID, "ip", c.RemoteIP)
	st.sifreOzet = hash
	r := &pb.AccountResult{Ok: true, Message: "Şifren değişti. Diğer cihazlarda yeni şifreyle girilecek. Kurtarma kodu aldıysan artık geçmez, yenisini al."}
	if t := session.NewToken(); s.store.AddDevice(ctx, st.accountID, t) == nil {
		r.DeviceToken = t
	}
	return r
}

// yeniKod, okunması ve yazılması kolay rastgele kod (yaklaşık 79 bit).
func yeniKod() string {
	b := make([]byte, 0, kodUzunluk)
	for buf := make([]byte, 32); len(b) < kodUzunluk; {
		_, _ = rand.Read(buf)
		for _, x := range buf {
			// 248 = 31 × 8: üstü atılır, yoksa ilk harfler daha sık çıkardı.
			if x < 248 && len(b) < kodUzunluk {
				b = append(b, kodHarfleri[int(x)%len(kodHarfleri)])
			}
		}
	}
	return string(b)
}

// kodSade: oyuncunun yazdığı kod; tire, boşluk ve küçük harf fark etmez.
func kodSade(k string) string {
	return strings.Map(func(r rune) rune {
		if r == '-' || r == ' ' {
			return -1
		}
		return r
	}, strings.ToUpper(k))
}

func (s *Server) newRecoveryCode(ctx context.Context, c *netx.Conn, st *connState, req *pb.RecoveryCodeRequest) *pb.AccountResult {
	if st.accountID == 0 {
		return olmadi(msgGiris)
	}
	if m := s.kontrolSifre(ctx, c, st, req.Password); m != "" {
		return olmadi(m)
	}
	k := yeniKod()
	if err := s.store.SetRecovery(ctx, st.accountID, k); err != nil {
		s.log.Error("kurtarma kodu yazılamadı", "hesap", st.accountID, "hata", err)
		return olmadi(msgSunucu)
	}
	s.log.Info("yeni kurtarma kodu", "hesap", st.accountID, "ip", c.RemoteIP)
	return &pb.AccountResult{Ok: true, Code: k[:4] + "-" + k[4:8] + "-" + k[8:12] + "-" + k[12:],
		Message: "Bu kodu bir yere yaz ve kimseye verme. Şifreni unutursan hesabını bununla geri alırsın. Bir daha gösterilmez."}
}

func (s *Server) recoverAccount(ctx context.Context, c *netx.Conn, req *pb.RecoverRequest) *pb.AccountResult {
	if !ValidUsername(req.Username) {
		return olmadi(msgKurtarma)
	}
	if !ValidPassword(req.NewPassword) || kolaySifre(req.Username, req.NewPassword) {
		return olmadi(msgKolay)
	}
	keys := []string{"kurtar:" + strings.ToLower(req.Username), "kurtar-ip:" + c.RemoteIP}
	for _, k := range keys {
		if s.cokDeneme(ctx, k, kurtarDeneme) {
			return olmadi(msgCokDeneme)
		}
	}
	id, err := s.store.AccountByRecovery(ctx, req.Username, kodSade(req.Code))
	if errors.Is(err, store.ErrNotFound) {
		for _, k := range keys {
			_, _ = s.sessions.CountFailure(ctx, k, hesapPencere)
		}
		return olmadi(msgKurtarma)
	}
	if err != nil {
		s.log.Error("kurtarma kodu okunamadı", "hata", err)
		return olmadi(msgSunucu)
	}
	hash, ok := s.yeniOzet(ctx, req.NewPassword)
	if !ok {
		return olmadi(msgSunucu)
	}
	if err := s.store.SetPassword(ctx, id, hash); err != nil {
		s.log.Error("kurtarmada şifre yazılamadı", "hesap", id, "hata", err)
		return olmadi(msgSunucu)
	}
	s.log.Info("hesap kurtarma koduyla geri alındı", "hesap", id, "ip", c.RemoteIP)
	return &pb.AccountResult{Ok: true, Message: "Şifren yenilendi. Kod bir kez kullanılır; girince Hesap bölümünden yenisini al."}
}

// gmKarakteri: yetki addan geldiği için GM karakteri ve hesabı oyundan silinemez.
func (s *Server) gmKarakteri(name string) bool {
	for _, g := range s.GMNames {
		if strings.EqualFold(g, name) {
			return true
		}
	}
	return false
}

func (s *Server) deleteChar(ctx context.Context, st *connState, req *pb.DeleteCharacterRequest) *pb.AccountResult {
	if st.accountID == 0 {
		return olmadi(msgGiris)
	}
	ch, err := s.store.CharacterForAccount(ctx, st.accountID, req.CharacterId)
	if err != nil {
		return olmadi("Karakter bulunamadı.")
	}
	if strings.TrimSpace(req.Name) != ch.Name {
		return olmadi("Yazdığın ad karakterin adıyla aynı değil.")
	}
	if s.gmKarakteri(ch.Name) {
		return olmadi("Yönetici karakteri silinemez.")
	}
	switch err := s.store.DeleteCharacter(ctx, st.accountID, ch.ID); {
	case errors.Is(err, store.ErrClanLeader):
		return olmadi("Klan lideri silinemez. Önce liderliği devret ya da klanı dağıt.")
	case errors.Is(err, store.ErrDeleteLimit):
		return olmadi(fmt.Sprintf("Bir haftada en çok %d karakter silinebilir.", store.MaxDeletesPerWindow))
	case err != nil:
		s.log.Error("karakter silinemedi", "karakter", ch.ID, "hata", err)
		return olmadi(msgSunucu)
	}
	s.log.Info("karakter silindi", "hesap", st.accountID, "karakter", ch.ID, "isim", ch.Name)
	return &pb.AccountResult{Ok: true, Message: ch.Name + " silindi. 7 gün içinde Hesap bölümünden geri alabilirsin."}
}

func (s *Server) restoreChar(ctx context.Context, st *connState, req *pb.RestoreCharacterRequest) *pb.AccountResult {
	if st.accountID == 0 {
		return olmadi(msgGiris)
	}
	switch err := s.store.RestoreCharacter(ctx, st.accountID, req.CharacterId, s.cfg.Login.MaxCharacters); {
	case errors.Is(err, store.ErrSlotsFull):
		return olmadi("Karakter yerlerin dolu. Önce bir yer boşalt.")
	case errors.Is(err, store.ErrDuplicate):
		return olmadi("Bu adla yeni bir karakterin var; ikisi birlikte olamaz.")
	case errors.Is(err, store.ErrNotFound):
		return olmadi("Bu karakter artık geri alınamıyor.")
	case err != nil:
		s.log.Error("karakter geri alınamadı", "karakter", req.CharacterId, "hata", err)
		return olmadi(msgSunucu)
	}
	s.log.Info("karakter geri alındı", "hesap", st.accountID, "karakter", req.CharacterId)
	return &pb.AccountResult{Ok: true, Message: "Karakterin geri geldi."}
}

func (s *Server) deleteAccount(ctx context.Context, c *netx.Conn, st *connState, req *pb.DeleteAccountRequest) *pb.AccountResult {
	if st.accountID == 0 {
		return olmadi(msgGiris)
	}
	if m := s.kontrolSifre(ctx, c, st, req.Password); m != "" {
		return olmadi(m)
	}
	chars, err := s.store.CharactersByAccount(ctx, st.accountID)
	if err != nil {
		return olmadi(msgSunucu)
	}
	for _, ch := range chars {
		if s.gmKarakteri(ch.Name) {
			return olmadi("Yönetici karakteri olan hesap silinemez.")
		}
	}
	at, err := s.store.RequestDeletion(ctx, st.accountID)
	if err != nil {
		s.log.Error("hesap silme isteği yazılamadı", "hesap", st.accountID, "hata", err)
		return olmadi(msgSunucu)
	}
	s.log.Info("hesap silme isteği", "hesap", st.accountID, "tarih", at, "ip", c.RemoteIP)
	st.accountID, st.username = 0, ""
	return &pb.AccountResult{Ok: true, Message: "Hesabın 30 gün sonra kalıcı olarak silinecek. Vazgeçersen bu süre içinde giriş yapman yeter."}
}

// silinenler, karakter listesine geri alınabilen karakterleri ve kurtarma kodunun olup olmadığını ekler. Okunamazsa
// liste yine gider: oyuna giriş bunlara takılmasın.
func (s *Server) silinenler(ctx context.Context, st *connState, resp *pb.CharacterListResponse) {
	list, err := s.store.RestorableChars(ctx, st.accountID)
	if err != nil {
		s.log.Error("silinen karakterler okunamadı", "hata", err)
	}
	for _, d := range list {
		resp.Deleted = append(resp.Deleted, &pb.DeletedCharacter{Id: d.ID, Name: d.Name, Class: pb.CharacterClass(d.Class),
			Level: d.Level, RestoreUntilMs: d.DeletedAt.Add(store.RestoreWindow).UnixMilli()})
	}
	resp.HasRecovery, err = s.store.HasRecovery(ctx, st.accountID)
	if err != nil {
		s.log.Error("kurtarma kodu durumu okunamadı", "hata", err)
	}
}

// kapanisDongusu, silinme süresi dolan hesapları saatte bir kapatır.
func (s *Server) kapanisDongusu(ctx context.Context) {
	t := time.NewTicker(kapanisAra)
	defer t.Stop()
	for {
		if n, err := s.store.PurgeAccounts(ctx); err != nil && ctx.Err() == nil {
			s.log.Error("silinecek hesaplar kapatılamadı", "hata", err)
		} else if n > 0 {
			s.log.Info("silinen hesaplar", "sayi", n)
		}
		select {
		case <-ctx.Done():
			return
		case <-t.C:
		}
	}
}
