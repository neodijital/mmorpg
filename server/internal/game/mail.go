package game

import (
	"errors"
	"fmt"
	"sort"
	"strings"
	"time"
	"unicode/utf8"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
	"mmo/internal/store"
	"mmo/internal/suzgec"
)

// Posta (genel.yaml → posta). Kurallar:
//
//   - Alıcı adıyla gönderilir; alıcı çevrimdışı da olabilir, her ırka gider. Konu, mesaj, en fazla en_fazla_esya
//     eşya yığını ve Gold konur. Ücret = ucret + Gold × ucret_yuzde / 100 ve oyundan silinir.
//   - Ek şartları takas.guven'den okunur: en_az_seviye altındaki karakter ek gönderemez ve ona ekli posta
//     gönderilemez (yalnız yazı serbest). en_az_oyun_saati'ni doldurmamış karakter Gold gönderemez/alamaz.
//     Büyük posta (takas.buyuk_takas_gold ya da nadir/unique/+buyuk_takas_arti eşya) loga "BÜYÜK POSTA" düşer.
//   - Gönderme tek veritabanı işlemidir: eşyalar ve Gold göndericiden düşer ve posta aynı işlemde yazılır. Ek
//     almak da öyle: eşya çantaya girer ve postadan aynı işlemde çıkar. Çantaya sığmayan ek postada kalır.
//   - Alınmayan ekli posta saklama_gun sonra göndericiye "İade" olarak döner (bir daha dönmez, süresi dolmaz);
//     eksiz posta silinir. Kutuda en fazla kutu kadar posta olur (iadeler bu sınıra takılmaz).
//   - Engellenen oyuncu engelleyene posta gönderemez.
//
// Bütün postalar bellekte tutulur (açılışta LoadMail); her değişiklik saver'dan MarketOp ile yazılır.

func (w *World) mailCfg() gamedata.Posta { return w.data.Genel.Posta }

// LoadMail, sunucu açılışında veritabanındaki postaları yükler (Run'dan önce).
func (w *World) LoadMail(mails []store.Mail, maxID int64) {
	for i := range mails {
		m := mails[i]
		for j := range m.Items {
			m.Items[j].ID = gamedata.MigrateItemID(m.Items[j].ID)
		}
		w.mail[m.RecipientID] = append(w.mail[m.RecipientID], &m)
	}
	w.nextMailID = maxID
	w.log.Info("posta yüklendi", "posta", len(mails))
}

func mailHasAttach(m *store.Mail) bool { return m.Gold > 0 || len(m.Items) > 0 }

func (w *World) unreadMail(charID int64) int {
	n := 0
	for _, m := range w.mail[charID] {
		if !m.Read {
			n++
		}
	}
	return n
}

func (w *World) findMail(charID, id int64) *store.Mail {
	for _, m := range w.mail[charID] {
		if m.ID == id {
			return m
		}
	}
	return nil
}

// countMail, kutu sınırına sayılan (iade olmayan) postalar.
func (w *World) countMail(charID int64) int {
	n := 0
	for _, m := range w.mail[charID] {
		if !m.Returned {
			n++
		}
	}
	return n
}

func mailPB(m *store.Mail) *pb.Mail {
	out := &pb.Mail{Id: m.ID, FromName: m.SenderName, Subject: m.Subject, Body: m.Body, Gold: m.Gold,
		SentMs: m.SentAt.UnixMilli(), Read: m.Read, Returned: m.Returned}
	if !m.ExpiresAt.IsZero() && mailHasAttach(m) {
		out.ExpiresMs = m.ExpiresAt.UnixMilli()
	}
	for _, it := range m.Items {
		out.Items = append(out.Items, &pb.MailItem{ItemId: it.ID, Count: int32(it.Count), Plus: int32(it.Plus)})
	}
	return out
}

func (w *World) mailListMsg(p *Player) *pb.Envelope {
	cfg := w.mailCfg()
	ml := &pb.MailList{Unread: int32(w.unreadMail(p.char.ID)), MaxMails: int32(cfg.Kutu), Fee: cfg.Ucret,
		FeePercent: int32(cfg.UcretYuzde), MaxItems: int32(cfg.EnFazlaEsya), SubjectMax: int32(cfg.KonuHarf),
		BodyMax: int32(cfg.MesajHarf), AttachMinLevel: w.tradeCfg().Guven.EnAzSeviye}
	ms := append([]*store.Mail(nil), w.mail[p.char.ID]...)
	sort.Slice(ms, func(i, j int) bool { return ms[i].ID > ms[j].ID })
	for _, m := range ms {
		ml.Mails = append(ml.Mails, mailPB(m))
	}
	return &pb.Envelope{Payload: &pb.Envelope_MailList{MailList: ml}}
}

func (w *World) sendMailList(p *Player) {
	if p != nil && p.conn != nil && p.clientVer >= socialMinClient {
		p.conn.Send(w.mailListMsg(p))
	}
}

// mailNotice, alıcı çevrimiçiyse "yeni posta" bildirimi gönderir (from boşsa yalnız rozet: girişte).
func (w *World) mailNotice(charID int64, m *store.Mail) {
	p := w.byChar[charID]
	if p == nil || p.conn == nil || p.clientVer < socialMinClient {
		return
	}
	n := &pb.MailNotice{Unread: int32(w.unreadMail(charID))}
	if m != nil {
		n.FromName, n.Subject, n.Returned = m.SenderName, m.Subject, m.Returned
	}
	p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_MailNotice{MailNotice: n}})
}

// mailFee, gönderilen Gold için alınacak ücret.
func (w *World) mailFee(gold int64) int64 {
	cfg := w.mailCfg()
	return cfg.Ucret + gold*cfg.UcretYuzde/100
}

func mailResult(p *Player, ok bool, msg string) {
	if p.conn != nil {
		p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_MailSendResult{MailSendResult: &pb.MailSendResult{Ok: ok, Message: msg}}})
	}
}

// mailTarget: alıcının postaya bakan bilgileri (çevrimiçiyse bellekten, değilse veritabanından).
type mailTarget struct {
	id          int64
	name        string
	level       int32
	playSeconds int64
	blocks      bool // alıcı göndericiyi engellemiş
}

// checkMail, isteğin kendi içinde doğru olup olmadığına bakar ("" ise doğru). Konu/mesaj kırpılmış gelir.
func (w *World) checkMail(p *Player, req *pb.MailSendRequest) string {
	cfg := w.mailCfg()
	guven := w.tradeCfg().Guven
	attach := req.Gold > 0 || len(req.Items) > 0
	switch {
	case p.muteText(time.Now()) != "":
		return p.muteText(time.Now())
	case suzgec.Reklam(req.Subject + " " + req.Body):
		return "Postada site adresi, davet bağlantısı ve telefon numarası paylaşılamaz."
	case strings.TrimSpace(req.To) == "":
		return "Alıcının adını yaz."
	case strings.EqualFold(strings.TrimSpace(req.To), p.Name):
		return "Kendine posta gönderemezsin."
	case req.Subject == "":
		return "Konu yaz."
	case utf8.RuneCountInString(req.Subject) > cfg.KonuHarf:
		return fmt.Sprintf("Konu en fazla %d harf olabilir.", cfg.KonuHarf)
	case utf8.RuneCountInString(req.Body) > cfg.MesajHarf:
		return fmt.Sprintf("Mesaj en fazla %d harf olabilir.", cfg.MesajHarf)
	case req.Gold < 0:
		return "Gold eksi olamaz."
	case len(req.Items) > cfg.EnFazlaEsya:
		return fmt.Sprintf("Bir postaya en fazla %d eşya yığını konur.", cfg.EnFazlaEsya)
	case attach && p.Level < guven.EnAzSeviye:
		return fmt.Sprintf("Postayla Gold ya da eşya göndermek için en az %d. seviye olmalısın. Yalnız yazı gönderebilirsin.", guven.EnAzSeviye)
	case req.Gold > 0 && w.goldLock(p) != "":
		return strings.NewReplacer("Gold takası", "Postayla Gold göndermek", "Eşya takası yapabilirsin", "Eşya gönderebilirsin").Replace(w.goldLock(p))
	// Önce tutarın kendisi: dev bir sayıya ücret eklenince toplam taşar, eksiye döner ve yoktan Gold çıkardı.
	case p.gold < req.Gold || p.gold-req.Gold < w.mailFee(req.Gold):
		return fmt.Sprintf("Yeterli Gold yok: %s Gold ve %s Gold ücret gerekir.", groupDigits(req.Gold), groupDigits(w.mailFee(req.Gold)))
	}
	used := map[int32]bool{}
	for _, it := range req.Items {
		if used[it.Slot] {
			return "Aynı yuva iki kez konmuş."
		}
		used[it.Slot] = true
		if it.Slot < 0 || int(it.Slot) >= len(p.inv.Slots) || p.inv.Slots[it.Slot].ID == "" {
			return "Postaya konan eşya çantada yok."
		}
		if it.Count < 0 || int(it.Count) > p.inv.Slots[it.Slot].Count {
			return "Postaya konan eşyanın adedi yanlış."
		}
		if w.bound(p.inv.Slots[it.Slot].ID) {
			return boundMsg
		}
		if p.inv.Slots[it.Slot].Lock {
			return lockMsg
		}
		if p.inv.Slots[it.Slot].Wear > 0 {
			return wearMsg
		}
	}
	return ""
}

func (w *World) handleMailSend(p *Player, req *pb.MailSendRequest) {
	req.Subject = cleanText(req.Subject, false)
	req.Body = cleanText(req.Body, true)
	if p.mailBusy {
		mailResult(p, false, "Önceki posta hâlâ gönderiliyor.")
		return
	}
	if msg := w.checkMail(p, req); msg != "" {
		mailResult(p, false, msg)
		return
	}
	to := strings.TrimSpace(req.To)
	if o := w.byName[strings.ToLower(to)]; o != nil && o.bot == nil {
		w.commitMail(p, req, mailTarget{id: o.char.ID, name: o.Name, level: o.Level,
			playSeconds: o.playSeconds(time.Now()), blocks: o.blocksChar(p.char.ID)})
		return
	}
	p.mailBusy = true
	charID := p.char.ID
	w.lookupChar(to, charID, func(b *store.CharBrief, err error) {
		if w.byChar[charID] != p {
			return
		}
		p.mailBusy = false
		if err != nil {
			if !errors.Is(err, store.ErrNotFound) {
				w.log.Error("posta alıcısı aranamadı", "hata", err)
				mailResult(p, false, "Posta şu an gönderilemedi, biraz sonra tekrar dene.")
				return
			}
			mailResult(p, false, "Bu adda bir oyuncu yok.")
			return
		}
		t := mailTarget{id: b.ID, name: b.Name, level: b.Level, playSeconds: b.PlaySeconds, blocks: b.BlocksAsker}
		if o := w.byChar[b.ID]; o != nil { // bu arada oyuna girdiyse güncel hâli
			t = mailTarget{id: o.char.ID, name: o.Name, level: o.Level, playSeconds: o.playSeconds(time.Now()),
				blocks: o.blocksChar(p.char.ID)}
		}
		w.commitMail(p, req, t)
	})
}

// commitMail, postayı gönderir: eşyalar ve Gold düşer, posta alıcının kutusuna girer, hepsi tek işlemde yazılır.
// Alıcı araması arka planda yapıldıysa çanta bu arada değişmiş olabilir; her şey burada yeniden denetlenir.
func (w *World) commitMail(p *Player, req *pb.MailSendRequest, t mailTarget) {
	cfg := w.mailCfg()
	guven := w.tradeCfg().Guven
	attach := req.Gold > 0 || len(req.Items) > 0
	if msg := w.checkMail(p, req); msg != "" {
		mailResult(p, false, msg)
		return
	}
	switch {
	case t.id == p.char.ID:
		mailResult(p, false, "Kendine posta gönderemezsin.")
		return
	case t.blocks:
		mailResult(p, false, "Posta gönderilemedi.")
		return
	case w.countMail(t.id) >= cfg.Kutu:
		mailResult(p, false, t.name+" adlı oyuncunun posta kutusu dolu.")
		return
	case attach && t.level < guven.EnAzSeviye:
		mailResult(p, false, fmt.Sprintf("%s henüz %d. seviye değil; ona yalnız yazı gönderebilirsin.", t.name, guven.EnAzSeviye))
		return
	case req.Gold > 0 && guven.EnAzOyunSaati > 0 && t.playSeconds < int64(guven.EnAzOyunSaati*3600):
		mailResult(p, false, fmt.Sprintf("%s henüz %g saat oynamadı; ona Gold gönderemezsin (eşya gönderebilirsin).", t.name, guven.EnAzOyunSaati))
		return
	}

	now := time.Now()
	m := &store.Mail{ID: w.nextMailID + 1, RecipientID: t.id, RecipientName: t.name, SenderID: p.char.ID, SenderName: p.Name,
		Subject: req.Subject, Body: req.Body, Gold: req.Gold, SentAt: now,
		ExpiresAt: now.Add(time.Duration(cfg.SaklamaGun) * 24 * time.Hour)}
	for _, it := range req.Items {
		s := p.inv.Slots[it.Slot]
		n := int(it.Count)
		if n == 0 {
			n = s.Count
		}
		m.Items = append(m.Items, store.MailItem{ID: s.ID, Count: n, Plus: s.Plus})
	}
	for _, it := range req.Items {
		n := int(it.Count)
		if n == 0 {
			n = p.inv.Slots[it.Slot].Count
		}
		p.inv.Take(int(it.Slot), n)
	}
	fee := w.mailFee(req.Gold)
	p.gold -= req.Gold + fee
	p.invDirty, p.stateDirty = true, true
	w.nextMailID = m.ID
	w.mail[t.id] = append(w.mail[t.id], m)
	w.saver.Market(&store.MarketOp{Mails: []store.Mail{*m}, Chars: []*store.Character{w.snapshot(p)}})
	p.lastSave = now

	w.log.Info("posta", "gonderen", p.Name, "alici", t.name, "gold", m.Gold, "ucret", fee, "esyalar", mailItemsLog(w, m.Items))
	if w.bigMail(m) {
		w.log.Warn("BÜYÜK POSTA", "gonderen", p.Name, "gonderen_karakter", p.char.ID, "gonderen_seviye", p.Level,
			"gonderen_hesap_yasi_gun", accountAgeDays(p, now), "alici", t.name, "alici_karakter", t.id, "alici_seviye", t.level,
			"gold", m.Gold, "esyalar", mailItemsLog(w, m.Items))
	}
	msg := fmt.Sprintf("Posta %s adlı oyuncuya gönderildi. Ücret: %s Gold.", t.name, groupDigits(fee))
	mailResult(p, true, msg)
	w.sendSystem(p, msg)
	w.mailNotice(t.id, m)
	if o := w.byChar[t.id]; o != nil && o.mailOpen {
		w.sendMailList(o)
	}
}

func accountAgeDays(p *Player, now time.Time) int {
	if p.char.AccountCreatedAt.IsZero() {
		return -1
	}
	return int(now.Sub(p.char.AccountCreatedAt).Hours() / 24)
}

// bigMail, posta "büyük" mü (büyük takasla aynı ölçüt).
func (w *World) bigMail(m *store.Mail) bool {
	cfg := w.tradeCfg()
	if cfg.BuyukTakasGold > 0 && m.Gold >= cfg.BuyukTakasGold {
		return true
	}
	for _, it := range m.Items {
		if d := w.data.Items[it.ID]; d != nil && (d.Nadir || d.Unique) {
			return true
		}
		if cfg.BuyukTakasArti > 0 && it.Plus >= cfg.BuyukTakasArti {
			return true
		}
	}
	return false
}

func mailItemsLog(w *World, items []store.MailItem) string {
	var parts []string
	for _, it := range items {
		s := it.ID
		if it.Plus > 0 {
			s += fmt.Sprintf("+%d", it.Plus)
		}
		if d := w.data.Items[it.ID]; d != nil && d.Unique {
			s += "(unique)"
		} else if d != nil && d.Nadir {
			s += "(nadir)"
		}
		parts = append(parts, fmt.Sprintf("%s×%d", s, it.Count))
	}
	return strings.Join(parts, ", ")
}

func (w *World) handleMailList(p *Player) {
	p.mailOpen = true
	w.sendMailList(p)
}

func (w *World) handleMailRead(p *Player, req *pb.MailReadRequest) {
	m := w.findMail(p.char.ID, req.Id)
	if m == nil {
		w.sendMailList(p)
		return
	}
	if !m.Read {
		m.Read = true
		w.saver.Market(&store.MarketOp{Mails: []store.Mail{*m}})
	}
	w.sendMailList(p)
}

// handleMailTake, postanın eklerini (hepsini ya da birini) çantaya alır. Sığmayan kısım postada kalır.
func (w *World) handleMailTake(p *Player, req *pb.MailTakeRequest) {
	m := w.findMail(p.char.ID, req.Id)
	if m == nil {
		w.sendError(p, pb.ResultCode_ERR_NOT_FOUND, "Posta bulunamadı.")
		w.sendMailList(p)
		return
	}
	takeGold := req.All || req.Index == -1
	var gold int64
	if takeGold {
		gold = m.Gold
	}
	inv := &Inventory{Slots: append([]Slot(nil), p.inv.Slots...)}
	var left []store.MailItem
	var got []string
	full := false
	for i, it := range m.Items {
		if !req.All && int32(i) != req.Index {
			left = append(left, it)
			continue
		}
		n := 0
		if w.data.Items[it.ID] != nil {
			n = inv.AddPlus(w.data, it.ID, it.Count, it.Plus)
		}
		if n > 0 {
			got = append(got, fmt.Sprintf("%s ×%d", plusName(w.itemName(it.ID), it.Plus), n))
		}
		if n < it.Count {
			full = true
			it.Count -= n
			left = append(left, it)
		}
	}
	if gold == 0 && len(got) == 0 {
		if full {
			w.sendError(p, pb.ResultCode_ERR_INVENTORY_FULL, "Çantanda yer yok; ekler postada kalıyor.")
		}
		w.sendMailList(p)
		return
	}
	p.inv.Slots = inv.Slots
	p.gold += gold
	m.Gold -= gold
	m.Items = left
	m.Read = true
	p.invDirty, p.stateDirty = true, true
	w.saver.Market(&store.MarketOp{Mails: []store.Mail{*m}, Chars: []*store.Character{w.snapshot(p)}})
	p.lastSave = time.Now()
	if gold > 0 {
		got = append(got, groupDigits(gold)+" Gold")
	}
	w.log.Info("posta eki alındı", "alici", p.Name, "posta", m.ID, "gonderen", m.SenderName, "alinan", strings.Join(got, ", "))
	msg := "Postadan alındı: " + strings.Join(got, ", ") + "."
	if full {
		msg += " Çantada yer kalmadı; kalan ekler postada bekliyor."
	}
	w.sendSystem(p, msg)
	w.sendMailList(p)
}

func (w *World) itemName(id string) string {
	if it := w.data.Items[id]; it != nil {
		return it.Ad
	}
	return id
}

func (w *World) handleMailDelete(p *Player, req *pb.MailDeleteRequest) {
	m := w.findMail(p.char.ID, req.Id)
	if m == nil {
		w.sendMailList(p)
		return
	}
	if mailHasAttach(m) {
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "Önce postadaki ekleri al.")
		return
	}
	w.removeMail(p.char.ID, m.ID)
	w.saver.Market(&store.MarketOp{DeleteMails: []int64{m.ID}})
	w.sendMailList(p)
}

func (w *World) removeMail(charID, id int64) {
	box := w.mail[charID]
	for i, m := range box {
		if m.ID == id {
			w.mail[charID] = append(box[:i:i], box[i+1:]...)
			break
		}
	}
	if len(w.mail[charID]) == 0 {
		delete(w.mail, charID)
	}
}

// expireMail, süresi dolan postaları işler (dakikada bir): ekli olan göndericiye iade edilir, eksiz olan silinir.
func (w *World) expireMail(now time.Time) {
	var op store.MarketOp
	type moved struct {
		from int64
		m    *store.Mail
	}
	var returns []moved
	var deletes [][2]int64
	for charID, box := range w.mail {
		for _, m := range box {
			if m.ExpiresAt.IsZero() || now.Before(m.ExpiresAt) {
				continue
			}
			if mailHasAttach(m) && !m.Returned && m.SenderID != 0 {
				returns = append(returns, moved{charID, m})
			} else if !mailHasAttach(m) || m.SenderID == 0 {
				deletes = append(deletes, [2]int64{charID, m.ID})
			}
		}
	}
	for _, d := range deletes {
		w.removeMail(d[0], d[1])
		op.DeleteMails = append(op.DeleteMails, d[1])
	}
	for _, r := range returns {
		m := r.m
		w.removeMail(r.from, m.ID)
		to := m.RecipientID
		m.RecipientID, m.RecipientName, m.SenderID, m.SenderName = m.SenderID, m.SenderName, m.RecipientID, m.RecipientName
		m.Returned, m.Read, m.ExpiresAt = true, false, time.Time{}
		w.mail[m.RecipientID] = append(w.mail[m.RecipientID], m)
		op.Mails = append(op.Mails, *m)
		w.log.Info("posta iade edildi", "posta", m.ID, "geri_donen", m.RecipientID, "gold", m.Gold, "esyalar", mailItemsLog(w, m.Items))
		w.mailNotice(m.RecipientID, m)
		if o := w.byChar[to]; o != nil && o.mailOpen {
			w.sendMailList(o)
		}
		if o := w.byChar[m.RecipientID]; o != nil && o.mailOpen {
			w.sendMailList(o)
		}
	}
	if len(op.Mails) > 0 || len(op.DeleteMails) > 0 {
		w.saver.Market(&op)
	}
	for _, d := range deletes {
		if o := w.byChar[d[0]]; o != nil && o.mailOpen {
			w.sendMailList(o)
		}
	}
}
