package game

import (
	"context"
	"encoding/json"
	"errors"
	"fmt"
	"math"
	"slices"
	"strconv"
	"strings"
	"time"
	"unicode/utf8"

	"mmo/internal/pb"
	"mmo/internal/store"
	"mmo/internal/suzgec"
)

// Oyuncu şikâyeti, destek yazısı ve cezalar.
//
//   - Şikâyet tek başına ceza vermez (toplu yalan şikâyetle kimse atılamasın); GM bakar, sonucu şikâyet edene postayla
//     bildirilir. Kanıtı oyuncu değil sunucu toplar: hedefin son sohbet satırları, yeri, seviyesi.
//   - Her cezanın sebebi ve bitişi vardır, ikisi de oyuncuya gösterilir ve sanctions tablosunda kalır. Cezalı oyuncu
//     itiraz edebilir: sohbet cezasında Ayarlar → Destek, kapalı hesapta giriş ekranı (login/server.go → appeal).
//   - GM komutları: /sikayetler, /sikayet, /kapat, /sustur, /konustur, /ban, /banac, /ceza.

const (
	reportNoteMax   = 300
	reportsPerHour  = 5
	reportSameEvery = 24 * time.Hour // aynı kişi aynı sebeple
	chatLogLines    = 12             // oyuncu başına kanıt için bellekte tutulan sohbet satırı
	chatLogKeep     = 30 * time.Minute
	chatRepeatEvery = 20 * time.Second // aynı satır herkese açık kanala bu süreden önce yeniden yazılamaz
	maxSanctionDays = 3650
)

// chatLine: kanıt için tutulan sohbet satırı.
type chatLine struct {
	at   time.Time
	ch   pb.ChatChannel
	to   int64 // özel mesajda alıcının karakter numarası
	text string
}

// ModStore: şikâyet ve cezaların okunan kısmı (sunucuda store.Store).
type ModStore interface {
	OpenReports(ctx context.Context, limit int) ([]*store.Report, int, error)
	OpenReport(ctx context.Context, id int64) (*store.Report, error)
	SanctionsFor(ctx context.Context, accountID int64, limit int) ([]store.Sanction, error)
	TicketStore
}

func (w *World) SetModStore(s ModStore) { w.mod = s }

var reasonNames = map[pb.ReportReason]string{
	pb.ReportReason_REPORT_OTHER: "diğer", pb.ReportReason_REPORT_ABUSE: "küfür/taciz", pb.ReportReason_REPORT_CHEAT: "hile/bot",
	pb.ReportReason_REPORT_SCAM: "dolandırıcılık", pb.ReportReason_REPORT_ADVERT: "reklam", pb.ReportReason_REPORT_NAME: "uygunsuz isim",
	pb.ReportReason_REPORT_BUG: "HATA", pb.ReportReason_REPORT_APPEAL: "İTİRAZ", pb.ReportReason_REPORT_IDEA: "ÖNERİ",
	pb.ReportReason_REPORT_QUESTION: "SORU", pb.ReportReason_REPORT_ACCOUNT: "HESAP",
}

func trTime(t time.Time) string { return t.In(istanbul).Format("02.01.2006 15:04") }

// ---- Sohbet ----

// logChat, satırı kanıt için saklar.
func (w *World) logChat(p *Player, ch pb.ChatChannel, to int64, text string, now time.Time) {
	l := append(w.chatLog[p.char.ID], chatLine{at: now, ch: ch, to: to, text: text})
	if len(l) > chatLogLines {
		l = slices.Delete(l, 0, len(l)-chatLogLines)
	}
	w.chatLog[p.char.ID] = l
}

// sweepChatLog, eskiyen satırları atar (dakikada bir).
func (w *World) sweepChatLog(now time.Time) {
	for id, l := range w.chatLog {
		if now.Sub(l[len(l)-1].at) > chatLogKeep {
			delete(w.chatLog, id)
		}
	}
}

func publicChannel(ch pb.ChatChannel) bool {
	return ch == pb.ChatChannel_CHAT_LOCAL || ch == pb.ChatChannel_CHAT_GLOBAL || ch == pb.ChatChannel_CHAT_TRADE
}

// checkChat, satırın gönderilip gönderilemeyeceğine bakar; "" ise gönderilir. Parti ve klan kanalı serbesttir:
// cezalı oyuncu arkadaşlarıyla oynamayı sürdürebilsin.
func (w *World) checkChat(p *Player, ch pb.ChatChannel, text string, now time.Time) string {
	if publicChannel(ch) || ch == pb.ChatChannel_CHAT_WHISPER {
		if m := p.muteText(now); m != "" {
			return m
		}
		if suzgec.Reklam(text) {
			return "Sohbette site adresi, davet bağlantısı ve telefon numarası paylaşılamaz."
		}
	}
	if publicChannel(ch) && ch != pb.ChatChannel_CHAT_LOCAL && text == p.lastPublic && now.Sub(p.lastPublicAt) < chatRepeatEvery {
		return "Aynı mesajı bu kadar sık yazma."
	}
	return ""
}

// muteText: oyuncunun sohbeti kapalıysa söylenecek cümle, değilse "".
func (p *Player) muteText(now time.Time) string {
	if !now.Before(p.standing.MutedUntil) {
		return ""
	}
	return fmt.Sprintf("Sohbetin %s tarihine kadar kapalı. Sebep: %s. Parti ve klan sohbetine yazabilirsin; itirazını Ayarlar → Destek'ten gönder.",
		trTime(p.standing.MutedUntil), p.standing.MuteReason)
}

func banText(s store.Standing) string {
	return fmt.Sprintf("Hesabın %s tarihine kadar kapatıldı. Sebep: %s. Giriş ekranından itiraz edebilirsin.", trTime(s.BannedUntil), s.BanReason)
}

// ---- Şikâyet ----

func reportResult(p *Player, ok bool, msg string) {
	if p.conn != nil {
		p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_ReportResult{ReportResult: &pb.ReportResult{Ok: ok, Message: msg}}})
	}
}

func (w *World) handleReport(p *Player, req *pb.ReportRequest) {
	now := time.Now()
	note := cleanText(req.Note, true)
	if utf8.RuneCountInString(note) > reportNoteMax {
		reportResult(p, false, fmt.Sprintf("Açıklama en fazla %d harf olabilir.", reportNoteMax))
		return
	}
	log := slices.DeleteFunc(w.reportLog[p.char.AccountID], func(t time.Time) bool { return now.Sub(t) > time.Hour })
	w.reportLog[p.char.AccountID] = log
	if len(log) >= reportsPerHour {
		reportResult(p, false, "Bir saatte en fazla 5 bildirim gönderebilirsin. Biraz sonra tekrar dene.")
		return
	}
	base := store.Report{Reason: int16(req.Reason), ReporterAccount: p.char.AccountID, ReporterID: p.char.ID, ReporterName: p.Name, Note: note}
	name := strings.TrimSpace(req.TargetName)
	switch req.Reason {
	case pb.ReportReason_REPORT_BUG, pb.ReportReason_REPORT_APPEAL, pb.ReportReason_REPORT_IDEA,
		pb.ReportReason_REPORT_QUESTION, pb.ReportReason_REPORT_ACCOUNT:
		if utf8.RuneCountInString(note) < 10 {
			reportResult(p, false, "Ne olduğunu birkaç kelimeyle yaz.")
			return
		}
		base.Evidence = w.evidence(p, p)
		w.saveReport(p, base, now)
		reportResult(p, true, "Talebin alındı. Cevabı Ayarlar → Destek → Taleplerim'de görürsün, gelince posta da yollarız.")
		return
	}
	if reasonNames[req.Reason] == "" {
		reportResult(p, false, "Bir sebep seç.")
		return
	}
	t := w.players[req.TargetId]
	if t == nil && name != "" {
		t = w.byName[strings.ToLower(name)]
	}
	if t != nil {
		w.reportPlayer(p, t, t.char.AccountID, t.char.ID, t.Name, base, now)
		return
	}
	if name == "" {
		reportResult(p, false, "Oyuncu artık burada değil. Sohbetteki adına dokunarak da şikâyet edebilirsin.")
		return
	}
	charID := p.char.ID
	w.lookupChar(name, charID, func(b *store.CharBrief, err error) {
		if w.byChar[charID] != p {
			return
		}
		if err != nil {
			if !errors.Is(err, store.ErrNotFound) {
				w.log.Error("şikâyet edilen aranamadı", "hata", err)
			}
			reportResult(p, false, "Bu adda bir oyuncu yok.")
			return
		}
		w.reportPlayer(p, nil, b.AccountID, b.ID, b.Name, base, time.Now())
	})
}

// reportPlayer: t çevrimdışıysa nil.
func (w *World) reportPlayer(p, t *Player, account, charID int64, name string, r store.Report, now time.Time) {
	switch {
	case t != nil && t.bot != nil:
		reportResult(p, false, "Bu bir bot, şikâyet edilemez.")
		return
	case account == p.char.AccountID:
		reportResult(p, false, "Kendini şikâyet edemezsin.")
		return
	}
	key := reportKey{p.char.AccountID, account, r.Reason}
	if now.Sub(w.reported[key]) < reportSameEvery {
		reportResult(p, false, name+" için bu şikâyetin zaten bizde, inceleniyor.")
		return
	}
	w.reported[key] = now
	r.TargetAccount, r.TargetID, r.TargetName = account, charID, name
	r.Evidence = w.evidenceFor(p, t, charID)
	w.saveReport(p, r, now)
	reportResult(p, true, name+" şikâyet edildi. Durumunu Ayarlar → Destek → Taleplerim'de görürsün.")
}

type reportKey struct {
	reporter, target int64
	reason           int16
}

func (w *World) saveReport(p *Player, r store.Report, now time.Time) {
	w.reportLog[p.char.AccountID] = append(w.reportLog[p.char.AccountID], now)
	w.saver.Market(&store.MarketOp{Reports: []store.Report{r}})
	reason := reasonNames[pb.ReportReason(r.Reason)]
	w.log.Info("bildirim", "sebep", reason, "kimden", p.Name, "hedef", r.TargetName, "not", r.Note)
	for _, g := range w.players {
		if g.gm && g != p {
			w.sendSystem(g, fmt.Sprintf("Yeni bildirim (%s): %s %s · /sikayetler", reason, p.Name, r.TargetName))
		}
	}
}

// sweepReports, süresi geçmiş sınırlama kayıtlarını atar (dakikada bir).
func (w *World) sweepReports(now time.Time) {
	for k, t := range w.reported {
		if now.Sub(t) >= reportSameEvery {
			delete(w.reported, k)
		}
	}
	for id, l := range w.reportLog {
		if len(l) == 0 || now.Sub(l[len(l)-1]) > time.Hour {
			delete(w.reportLog, id)
		}
	}
}

// evidenceJSON: şikâyet anında sunucunun gördükleri.
type evidenceJSON struct {
	Harita   string   `json:"harita,omitempty"`
	X        int      `json:"x,omitempty"`
	Z        int      `json:"z,omitempty"`
	Seviye   int32    `json:"seviye,omitempty"`
	Uzaklik  int      `json:"uzaklik,omitempty"` // şikâyet edene (m)
	OyunSaat float64  `json:"oyun_saati,omitempty"`
	Surum    int32    `json:"surum,omitempty"`
	Sohbet   []string `json:"sohbet,omitempty"`
}

func (w *World) evidence(p, t *Player) []byte { return w.evidenceFor(p, t, t.char.ID) }

// evidenceFor: özel mesajlardan yalnız şikâyet edene yazılanlar girer; başkalarının özel yazışması, parti ve klan
// sohbeti (şikâyet eden orada değilse) kanıta konmaz.
func (w *World) evidenceFor(p, t *Player, charID int64) []byte {
	var e evidenceJSON
	if t != nil {
		if h := w.data.MapAt(t.X, t.Z); h != nil {
			e.Harita, e.X, e.Z = h.Ad, int(t.X-h.OffX), int(t.Z)
		}
		e.Seviye, e.Surum = t.Level, t.appCode
		e.OyunSaat = math.Round(float64(t.playSeconds(time.Now()))/360) / 10
		if t != p && t.inst == p.inst {
			e.Uzaklik = int(math.Hypot(float64(t.X-p.X), float64(t.Z-p.Z)))
		}
	}
	if t != p {
		for _, l := range w.chatLog[charID] {
			switch l.ch {
			case pb.ChatChannel_CHAT_WHISPER:
				if l.to != p.char.ID {
					continue
				}
			case pb.ChatChannel_CHAT_PARTY:
				if t == nil || w.partyOf(p) == nil || w.partyOf(p) != w.partyOf(t) {
					continue
				}
			case pb.ChatChannel_CHAT_CLAN:
				if t == nil || w.clanOf(p) == nil || w.clanOf(p) != w.clanOf(t) {
					continue
				}
			}
			e.Sohbet = append(e.Sohbet, fmt.Sprintf("%s [%s] %s", l.at.In(istanbul).Format("15:04:05"), channelNames[l.ch], l.text))
		}
	}
	js, _ := json.Marshal(e)
	return js
}

var channelNames = map[pb.ChatChannel]string{
	pb.ChatChannel_CHAT_LOCAL: "yakın", pb.ChatChannel_CHAT_GLOBAL: "genel", pb.ChatChannel_CHAT_TRADE: "pazar",
	pb.ChatChannel_CHAT_WHISPER: "özel mesaj", pb.ChatChannel_CHAT_PARTY: "parti", pb.ChatChannel_CHAT_CLAN: "klan",
}

// ---- GM ----

const modHelp = `
/sikayetler — bekleyen şikâyetler ve destek yazıları; /sikayet 12 — ayrıntısı ve kanıtı
/kapat 12 sonuç yazısı — kaydı kapatır, yazı bildirene postayla gider
/sustur Ad 60 sebep — 60 dakika sohbet cezası; /konustur Ad — kaldırır
/ban Ad 3 sebep — hesabı 3 gün kapatır; /banac Ad — açar; /ceza Ad — geçmiş cezaları`

// modAsync, veritabanını arka planda okur ve sonucu dünya döngüsünde GM'e yazar.
func (w *World) modAsync(p *Player, work func(ctx context.Context) (string, func(), error)) {
	if w.mod == nil {
		w.sendSystem(p, "Kayıtlara ulaşılamıyor.")
		return
	}
	done := func(msg string, then func(), err error) {
		if err != nil {
			if errors.Is(err, store.ErrNotFound) {
				w.sendSystem(p, "Böyle açık bir kayıt yok.")
				return
			}
			w.log.Error("şikâyet kaydı okunamadı", "hata", err)
			w.sendSystem(p, "Kayıt okunamadı.")
			return
		}
		if msg != "" {
			w.sendSystem(p, msg)
		}
		if then != nil {
			then()
		}
	}
	if w.lookupSync {
		done(work(context.Background()))
		return
	}
	go func() {
		ctx, cancel := context.WithTimeout(context.Background(), 5*time.Second)
		msg, then, err := work(ctx)
		cancel()
		w.Post(evCall{fn: func() { done(msg, then, err) }})
	}()
}

func reportLine(r *store.Report) string {
	s := fmt.Sprintf("#%d %s · %s", r.ID, reasonNames[pb.ReportReason(r.Reason)], r.ReporterName)
	if r.TargetName != "" {
		s += fmt.Sprintf(" → %s (%d kişi şikâyet etti)", r.TargetName, r.TargetTotal)
	}
	if n := []rune(r.Note); len(n) > 60 {
		s += " · " + string(n[:60]) + "…"
	} else if len(n) > 0 {
		s += " · " + r.Note
	}
	return strings.ReplaceAll(s, "\n", " ")
}

func reportDetail(r *store.Report) string {
	var b strings.Builder
	fmt.Fprintf(&b, "%s\n%s", reportLine(r), trTime(r.CreatedAt))
	if r.Note != "" {
		b.WriteString("\nYazı: " + r.Note)
	}
	var e evidenceJSON
	if json.Unmarshal(r.Evidence, &e) == nil && e.Harita != "" {
		fmt.Fprintf(&b, "\nYer: %s (%d, %d) · %d. seviye · %g saat oynamış · sürüm %d", e.Harita, e.X, e.Z, e.Seviye, e.OyunSaat, e.Surum)
	}
	for _, l := range e.Sohbet {
		b.WriteString("\n  " + l)
	}
	return b.String()
}

// handleModCommand: şikâyet ve ceza komutları. text oyuncunun yazdığı hâlidir (sebep olduğu gibi saklanır).
func (w *World) handleModCommand(p *Player, text string) bool {
	f := strings.Fields(text)
	cmd := trFold(f[0])
	args := f[1:]
	switch cmd {
	case "/sikayetler":
		w.modAsync(p, func(ctx context.Context) (string, func(), error) {
			l, total, err := w.mod.OpenReports(ctx, 10)
			if err != nil || total == 0 {
				return "Bekleyen bildirim yok.", nil, err
			}
			s := fmt.Sprintf("Bekleyen %d bildirim (en eski %d):", total, len(l))
			for _, r := range l {
				s += "\n" + reportLine(r)
			}
			return s, nil, nil
		})
	case "/sikayet", "/kapat":
		if len(args) == 0 {
			w.sendSystem(p, "Kullanım: "+cmd+" 12")
			return true
		}
		id, err := strconv.ParseInt(strings.TrimPrefix(args[0], "#"), 10, 64)
		if err != nil {
			w.sendSystem(p, "Kayıt numarası yaz: "+cmd+" 12")
			return true
		}
		note := strings.Join(args[1:], " ")
		if cmd == "/kapat" && note == "" {
			w.sendSystem(p, "Sonucu da yaz: /kapat 12 İncelendi, 3 gün ceza verildi. (Bildirene gider.)")
			return true
		}
		w.modAsync(p, func(ctx context.Context) (string, func(), error) {
			r, err := w.mod.OpenReport(ctx, id)
			if err != nil {
				return "", nil, err
			}
			if cmd == "/sikayet" {
				return reportDetail(r), nil, nil
			}
			return "", func() { w.closeReport(p, r, note) }, nil
		})
	case "/sustur", "/ban":
		unit := "dakika"
		if cmd == "/ban" {
			unit = "gün"
		}
		n := 0
		if len(args) >= 3 {
			n, _ = strconv.Atoi(args[1])
		}
		if n < 1 || n > maxSanctionDays*1440 || (cmd == "/ban" && n > maxSanctionDays) {
			w.sendSystem(p, fmt.Sprintf("Kullanım: %s Ad %s sebep (sebep oyuncuya gösterilir)", cmd, unit))
			return true
		}
		s := store.Sanction{Kind: store.SanctionMute, Reason: strings.Join(args[2:], " "), Until: time.Now().Add(time.Duration(n) * time.Minute)}
		if cmd == "/ban" {
			s.Kind, s.Until = store.SanctionBan, time.Now().Add(time.Duration(n)*24*time.Hour)
		}
		w.withAccount(p, args[0], func(acc, charID int64, name string) { w.sanction(p, acc, charID, name, s) })
	case "/konustur", "/banac":
		if len(args) == 0 {
			w.sendSystem(p, "Kullanım: "+cmd+" Ad")
			return true
		}
		s := store.Sanction{Kind: store.SanctionUnmute}
		if cmd == "/banac" {
			s.Kind = store.SanctionUnban
		}
		w.withAccount(p, args[0], func(acc, charID int64, name string) { w.sanction(p, acc, charID, name, s) })
	case "/ceza":
		if len(args) == 0 {
			w.sendSystem(p, "Kullanım: /ceza Ad")
			return true
		}
		w.withAccount(p, args[0], func(acc, _ int64, name string) {
			w.modAsync(p, func(ctx context.Context) (string, func(), error) {
				l, err := w.mod.SanctionsFor(ctx, acc, 10)
				if err != nil || len(l) == 0 {
					return name + ": geçmiş ceza yok.", nil, err
				}
				s := name + " hesabının cezaları:"
				for _, x := range l {
					s += fmt.Sprintf("\n%s %s (%s)", trTime(x.CreatedAt), x.Kind, x.By)
					if !x.Until.IsZero() {
						s += fmt.Sprintf(" bitiş %s: %s", trTime(x.Until), x.Reason)
					}
				}
				return s, nil, nil
			})
		})
	default:
		return false
	}
	return true
}

// withAccount, adı verilen karakterin hesabını bulur (çevrimdışı olabilir).
func (w *World) withAccount(gm *Player, name string, fn func(account, charID int64, name string)) {
	if t := w.byName[strings.ToLower(name)]; t != nil && t.bot == nil {
		fn(t.char.AccountID, t.char.ID, t.Name)
		return
	}
	w.lookupChar(name, gm.char.ID, func(b *store.CharBrief, err error) {
		if err != nil {
			w.sendSystem(gm, "Bu adda bir oyuncu yok: "+name)
			return
		}
		fn(b.AccountID, b.ID, b.Name)
	})
}

// sanction, cezayı verir ya da kaldırır: kayda yazar, oyuncuya sebebini söyler, hesabı kapananı oyundan çıkarır.
func (w *World) sanction(gm *Player, account, charID int64, name string, s store.Sanction) {
	if account == gm.char.AccountID {
		w.sendSystem(gm, "Kendi hesabına ceza veremezsin.")
		return
	}
	s.AccountID, s.CharName, s.By = account, name, gm.Name
	w.applySanction(&store.MarketOp{}, charID, s, time.Now())
	w.sendSystem(gm, fmt.Sprintf("%s: %s kaydedildi.", name, s.Kind))
}

// applySanction, cezayı op'a ekleyip yazar ve oyundaki oyuncuya uygular. Oyun içi komuttan ya da ekip panelinden gelir.
func (w *World) applySanction(op *store.MarketOp, charID int64, s store.Sanction, now time.Time) {
	account := s.AccountID
	t := w.byAccount[account]
	st, known := w.standings[account]
	if !known && t != nil {
		st = t.standing
	}
	op.Sanctions = append(op.Sanctions, s)
	var title, body string
	switch s.Kind {
	case store.SanctionMute:
		st.MutedUntil, st.MuteReason = s.Until, s.Reason
		title = "Sohbetin kapatıldı"
		body = fmt.Sprintf("Bitiş: %s. Sebep: %s. İtirazını Ayarlar → Destek'ten yazabilirsin.", trTime(s.Until), s.Reason)
	case store.SanctionUnmute:
		st.MutedUntil, st.MuteReason = time.Time{}, ""
		title, body = "Sohbetin açıldı", "Sohbet cezan kaldırıldı."
	case store.SanctionBan:
		st.BannedUntil, st.BanReason = s.Until, s.Reason
		title = "Hesabın kapatılmıştı"
		body = fmt.Sprintf("Bitiş: %s. Sebep: %s.", trTime(s.Until), s.Reason)
	case store.SanctionUnban:
		st.BannedUntil, st.BanReason = time.Time{}, ""
		title, body = "Hesabın yeniden açıldı", "Hesap cezan kaldırıldı. Beklettiğimiz için üzgünüz."
	}
	w.standings[account] = st // yazma sıradayken yeniden giren oyuncuda da geçerli olsun
	w.systemMail(op, charID, "Elvoras Online Ekibi", title, body, 0, now)
	w.saver.Market(op)
	w.log.Warn("ceza", "tur", s.Kind, "hesap", account, "isim", s.CharName, "bitis", s.Until, "sebep", s.Reason, "veren", s.By)
	if t != nil {
		t.standing = st
		if s.Kind == store.SanctionBan {
			w.saveAsync(t)
			w.removePlayer(t, banText(st))
		} else {
			w.sendSystem(t, title+". "+body)
		}
	}
}

func (w *World) closeReport(gm *Player, r *store.Report, note string) {
	op := &store.MarketOp{ReportCloses: []store.ReportClose{{ID: r.ID, By: gm.Name, Resolution: note}}}
	what := reasonNames[pb.ReportReason(r.Reason)]
	title := "Yazına cevap"
	body := note
	if r.TargetName != "" {
		title = "Şikâyetin incelendi"
		body = fmt.Sprintf("%s (%s): %s", r.TargetName, what, note)
	}
	if r.ReporterID != 0 { // kapalı hesabın itirazında karakter yoktur: cevabı giriş ekranında görür (login → AppealAnswer)
		w.systemMail(op, r.ReporterID, "Elvoras Online Ekibi", title, body, 0, time.Now())
	}
	w.saver.Market(op)
	w.sendSystem(gm, fmt.Sprintf("#%d kapatıldı.", r.ID))
}
