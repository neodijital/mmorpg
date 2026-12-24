package game

import (
	"context"
	"errors"
	"strings"
	"testing"
	"time"

	"mmo/internal/pb"
	"mmo/internal/store"
)

// mailPair: iki çevrimiçi oyuncu (farklı ırk: posta her ırka gider), boş çanta, 10.000 Gold.
func mailPair(t *testing.T) (*World, *Player, *testClient, *Player, *testClient) {
	t.Helper()
	w := testWorld()
	a, ca := join(t, w, 1, "Ayla", 100, 100)
	b, cb := joinFaction(t, w, 2, "Bora", 2, 300, 300)
	for _, p := range []*Player{a, b} {
		socialPlayer(p)
		p.inv = NewInventory(len(p.inv.Slots))
		p.gold = 10_000
	}
	ca.drain()
	cb.drain()
	return w, a, ca, b, cb
}

func sendResult(tc *testClient) *pb.MailSendResult {
	env := findPacket(tc, func(e *pb.Envelope) bool { return e.GetMailSendResult() != nil })
	if env == nil {
		return nil
	}
	return env.GetMailSendResult()
}

// itemTotal: çantadaki ve bütün postalardaki bir eşyanın toplam adedi (çoğalma/kaybolma denetimi).
func itemTotal(w *World, id string, ps ...*Player) int {
	n := 0
	for _, p := range ps {
		n += p.inv.Count(id)
	}
	for _, box := range w.mail {
		for _, m := range box {
			for _, it := range m.Items {
				if it.ID == id {
					n += it.Count
				}
			}
		}
	}
	return n
}

func TestMailSendAndTake(t *testing.T) {
	w, a, ca, b, cb := mailPair(t)
	a.inv.Add(w.data, "kucuk_can_iksiri", 50)
	a.inv.Slots[5] = Slot{ID: "tepegoz_baltasi", Count: 1, Plus: 3}
	before := itemTotal(w, "kucuk_can_iksiri", a, b)

	w.handleMailSend(a, &pb.MailSendRequest{To: "bora", Subject: "  Hediye ", Body: "İyi avlar",
		Gold: 2000, Items: []*pb.MailAttach{{Slot: 0, Count: 20}, {Slot: 5}}})
	if r := sendResult(ca); r == nil || !r.Ok {
		t.Fatalf("posta gitmeli: %v", r)
	}
	fee := int64(100 + 2000/100) // 100 + %1
	if a.gold != 10_000-2000-fee {
		t.Fatalf("Gold + ücret düşmeli: %d", a.gold)
	}
	if a.inv.Count("kucuk_can_iksiri") != 30 || a.inv.Count("tepegoz_baltasi") != 0 {
		t.Fatal("ekler çantadan çıkmalı")
	}
	if itemTotal(w, "kucuk_can_iksiri", a, b) != before {
		t.Fatal("eşya çoğalmamalı, kaybolmamalı")
	}
	// Gönderme tek işlem: posta ve göndericinin karakteri aynı MarketOp'ta.
	op := lastOp(t, w)
	if len(op.Mails) != 1 || len(op.Chars) != 1 || op.Chars[0].ID != a.char.ID || op.Chars[0].Gold != a.gold {
		t.Fatalf("posta ve gönderen aynı işlemde yazılmalı: %+v", op)
	}
	m := op.Mails[0]
	if m.RecipientID != b.char.ID || m.Subject != "Hediye" || m.Gold != 2000 || len(m.Items) != 2 || m.Items[1].Plus != 3 {
		t.Fatalf("posta yanlış: %+v", m)
	}
	n := findPacket(cb, func(e *pb.Envelope) bool { return e.GetMailNotice() != nil })
	if n == nil || n.GetMailNotice().FromName != "Ayla" || n.GetMailNotice().Unread != 1 {
		t.Fatal("alıcıya yeni posta bildirimi gitmeli")
	}

	// Okuyup hepsini al.
	id := w.mail[b.char.ID][0].ID
	w.handleMailRead(b, &pb.MailReadRequest{Id: id})
	if w.unreadMail(b.char.ID) != 0 {
		t.Fatal("okununca okunmamış sayısı düşmeli")
	}
	w.handleMailTake(b, &pb.MailTakeRequest{Id: id, All: true})
	if b.gold != 12_000 || b.inv.Count("kucuk_can_iksiri") != 20 || b.inv.Count("tepegoz_baltasi") != 1 {
		t.Fatalf("ekler alınmalı: gold=%d", b.gold)
	}
	op = lastOp(t, w)
	if len(op.Mails) != 1 || op.Mails[0].Gold != 0 || len(op.Mails[0].Items) != 0 || len(op.Chars) != 1 || op.Chars[0].ID != b.char.ID {
		t.Fatalf("alma tek işlemde yazılmalı: %+v", op)
	}
	if itemTotal(w, "kucuk_can_iksiri", a, b) != before {
		t.Fatal("almadan sonra da toplam aynı olmalı")
	}
	w.handleMailDelete(b, &pb.MailDeleteRequest{Id: id})
	if len(w.mail[b.char.ID]) != 0 {
		t.Fatal("eki alınmış posta silinebilmeli")
	}
}

// Postgres metinde 0 baytı kabul etmez: denetim karakterli posta ekleriyle birlikte kaydedilemezdi.
func TestMailDropsControlChars(t *testing.T) {
	w, a, _, b, _ := mailPair(t)
	w.handleMailSend(a, &pb.MailSendRequest{To: "Bora", Subject: "a\x00b\n", Body: "bir\x00\niki\x07"})
	ms := w.mail[b.char.ID]
	if len(ms) != 1 || ms[0].Subject != "ab" || ms[0].Body != "bir\niki" {
		t.Fatalf("posta temizlenmedi: %+v", ms)
	}
	w.lookupChar("x\x00", a.char.ID, func(_ *store.CharBrief, err error) {
		if !errors.Is(err, store.ErrNotFound) {
			t.Fatalf("denetim karakterli ad arandı: %v", err)
		}
	})
}

func TestMailFullBagKeepsAttachment(t *testing.T) {
	w, a, ca, b, cb := mailPair(t)
	a.inv.Add(w.data, "kucuk_can_iksiri", 30)
	a.inv.Slots[1] = Slot{ID: "tepegoz_baltasi", Count: 1}
	w.handleMailSend(a, &pb.MailSendRequest{To: "Bora", Subject: "x", Items: []*pb.MailAttach{{Slot: 0}, {Slot: 1}}})
	if r := sendResult(ca); r == nil || !r.Ok {
		t.Fatalf("posta gitmeli: %v", r)
	}
	// Bora'nın çantasında yalnız bir boş yuva kalsın.
	for i := range b.inv.Slots {
		b.inv.Slots[i] = Slot{ID: "tepegoz_migferi", Count: 1}
	}
	b.inv.Slots[len(b.inv.Slots)-1] = Slot{}
	id := w.mail[b.char.ID][0].ID
	cb.drain()
	w.handleMailTake(b, &pb.MailTakeRequest{Id: id, All: true})
	m := w.findMail(b.char.ID, id)
	if b.inv.Count("kucuk_can_iksiri") != 30 || len(m.Items) != 1 || m.Items[0].ID != "tepegoz_baltasi" {
		t.Fatalf("sığan alınmalı, sığmayan postada kalmalı: %+v", m.Items)
	}
	if !sawSystem(cb, "postada bekliyor") {
		t.Fatal("sığmayan ek için uyarı gelmeli")
	}
	// Çanta tamamen doluyken hiçbir şey değişmez.
	w.handleMailTake(b, &pb.MailTakeRequest{Id: id, All: true})
	if len(m.Items) != 1 || itemTotal(w, "tepegoz_baltasi", a, b) != 1 {
		t.Fatal("dolu çantada ek postada kalmalı")
	}
	// Ekli posta silinemez.
	w.handleMailDelete(b, &pb.MailDeleteRequest{Id: id})
	if w.findMail(b.char.ID, id) == nil {
		t.Fatal("ekli posta silinmemeli")
	}
}

func TestMailTrustRules(t *testing.T) {
	w, a, ca, b, cb := mailPair(t)
	a.inv.Add(w.data, "kucuk_can_iksiri", 5)

	// 20. seviye altı: yalnız yazı.
	a.Level = 19
	w.handleMailSend(a, &pb.MailSendRequest{To: "Bora", Subject: "x", Items: []*pb.MailAttach{{Slot: 0}}})
	if r := sendResult(ca); r == nil || r.Ok || !strings.Contains(r.Message, "20. seviye") {
		t.Fatalf("20 altı ek gönderememeli: %v", r)
	}
	w.handleMailSend(a, &pb.MailSendRequest{To: "Bora", Subject: "selam", Body: "yazı serbest"})
	if r := sendResult(ca); r == nil || !r.Ok {
		t.Fatalf("20 altı yazı gönderebilmeli: %v", r)
	}
	a.Level = 20

	// Alıcı 20 altıysa ekli posta gitmez.
	b.Level = 10
	w.handleMailSend(a, &pb.MailSendRequest{To: "Bora", Subject: "x", Gold: 10})
	if r := sendResult(ca); r == nil || r.Ok || !strings.Contains(r.Message, "yalnız yazı") {
		t.Fatalf("20 altına ekli posta gitmemeli: %v", r)
	}
	b.Level = 20

	// 10 saat oynamamış gönderen Gold gönderemez, eşya gönderebilir.
	a.char.PlaySeconds = 3600
	w.handleMailSend(a, &pb.MailSendRequest{To: "Bora", Subject: "x", Gold: 10})
	if r := sendResult(ca); r == nil || r.Ok || !strings.Contains(r.Message, "saat") {
		t.Fatalf("oyun süresi yetmeyen Gold gönderememeli: %v", r)
	}
	w.handleMailSend(a, &pb.MailSendRequest{To: "Bora", Subject: "x", Items: []*pb.MailAttach{{Slot: 0}}})
	if r := sendResult(ca); r == nil || !r.Ok {
		t.Fatalf("eşya gönderebilmeli: %v", r)
	}
	a.char.PlaySeconds = 11 * 3600

	// Alıcı 10 saat oynamadıysa ona Gold gitmez.
	b.char.PlaySeconds = 0
	w.handleMailSend(a, &pb.MailSendRequest{To: "Bora", Subject: "x", Gold: 10})
	if r := sendResult(ca); r == nil || r.Ok {
		t.Fatalf("oyun süresi yetmeyen alıcıya Gold gitmemeli: %v", r)
	}

	// Gold + ücret yetmezse gitmez; hiçbir şey düşmez.
	a.gold = 1000
	w.handleMailSend(a, &pb.MailSendRequest{To: "Bora", Subject: "x", Gold: 950})
	if r := sendResult(ca); r == nil || r.Ok || a.gold != 1000 {
		t.Fatalf("ücret yetmezse gitmemeli: %v gold=%d", r, a.gold)
	}
	_ = cb
}

func TestMailLimitsAndBlock(t *testing.T) {
	w, a, ca, b, _ := mailPair(t)
	long := strings.Repeat("ş", 31)
	w.handleMailSend(a, &pb.MailSendRequest{To: "Bora", Subject: long})
	if r := sendResult(ca); r == nil || r.Ok || !strings.Contains(r.Message, "30") {
		t.Fatalf("31 harfli konu reddedilmeli: %v", r)
	}
	w.handleMailSend(a, &pb.MailSendRequest{To: "Bora", Subject: strings.Repeat("ş", 30), Body: strings.Repeat("ğ", 201)})
	if r := sendResult(ca); r == nil || r.Ok || !strings.Contains(r.Message, "200") {
		t.Fatalf("201 harfli mesaj reddedilmeli: %v", r)
	}
	for i := 0; i < 6; i++ {
		a.inv.Slots[i] = Slot{ID: "tepegoz_migferi", Count: 1}
	}
	var six []*pb.MailAttach
	for i := 0; i < 6; i++ {
		six = append(six, &pb.MailAttach{Slot: int32(i)})
	}
	w.handleMailSend(a, &pb.MailSendRequest{To: "Bora", Subject: "x", Items: six})
	if r := sendResult(ca); r == nil || r.Ok || !strings.Contains(r.Message, "5") {
		t.Fatalf("6 yığın reddedilmeli: %v", r)
	}

	// Kutu dolu (50).
	for i := 0; i < w.mailCfg().Kutu; i++ {
		w.mail[b.char.ID] = append(w.mail[b.char.ID], &store.Mail{ID: int64(1000 + i), RecipientID: b.char.ID})
	}
	w.handleMailSend(a, &pb.MailSendRequest{To: "Bora", Subject: "x"})
	if r := sendResult(ca); r == nil || r.Ok || !strings.Contains(r.Message, "dolu") {
		t.Fatalf("dolu kutuya posta gitmemeli: %v", r)
	}
	delete(w.mail, b.char.ID)

	// Engel.
	w.handleBlock(b, &pb.BlockRequest{Name: "Ayla"})
	gold := a.gold
	w.handleMailSend(a, &pb.MailSendRequest{To: "Bora", Subject: "x"})
	if r := sendResult(ca); r == nil || r.Ok || r.Message != "Posta gönderilemedi." || a.gold != gold {
		t.Fatalf("engelleyene posta gitmemeli: %v", r)
	}
}

func TestMailToOfflineAndBigLog(t *testing.T) {
	w, a, ca, _, _ := mailPair(t)
	buf := captureLog(w)
	w.lookupSync = true
	blocks := false
	w.charLookup = func(_ context.Context, name string, asker int64) (*store.CharBrief, error) {
		if strings.EqualFold(name, "Uzakta") {
			return &store.CharBrief{ID: 77, Name: "Uzakta", Faction: 1, Level: 30, PlaySeconds: 20 * 3600, BlocksAsker: blocks}, nil
		}
		return nil, store.ErrNotFound
	}
	a.gold = 3_000_000
	w.handleMailSend(a, &pb.MailSendRequest{To: "yok", Subject: "x"})
	if r := sendResult(ca); r == nil || r.Ok || !strings.Contains(r.Message, "Bu adda") {
		t.Fatalf("olmayan oyuncuya posta gitmemeli: %v", r)
	}
	w.handleMailSend(a, &pb.MailSendRequest{To: "uzakta", Subject: "büyük", Gold: 1_000_000})
	if r := sendResult(ca); r == nil || !r.Ok {
		t.Fatalf("çevrimdışı oyuncuya posta gitmeli: %v", r)
	}
	if len(w.mail[77]) != 1 || w.mail[77][0].RecipientName != "Uzakta" {
		t.Fatal("posta çevrimdışı alıcının kutusunda olmalı")
	}
	if a.gold != 3_000_000-1_000_000-(100+10_000) {
		t.Fatalf("Gold ve %%1 ücret düşmeli: %d", a.gold)
	}
	if !strings.Contains(buf.String(), "BÜYÜK POSTA") {
		t.Fatal("eşiği aşan Gold için BÜYÜK POSTA logu düşmeli")
	}
	// Çevrimdışı alıcının engeli veritabanından okunur.
	blocks = true
	w.handleMailSend(a, &pb.MailSendRequest{To: "Uzakta", Subject: "x"})
	if r := sendResult(ca); r == nil || r.Ok {
		t.Fatalf("engelleyen çevrimdışı alıcıya posta gitmemeli: %v", r)
	}
}

func TestMailExpiresBackToSender(t *testing.T) {
	w, a, ca, b, _ := mailPair(t)
	a.inv.Add(w.data, "kucuk_can_iksiri", 10)
	w.handleMailSend(a, &pb.MailSendRequest{To: "Bora", Subject: "geri döner", Gold: 500, Items: []*pb.MailAttach{{Slot: 0}}})
	w.handleMailSend(a, &pb.MailSendRequest{To: "Bora", Subject: "yalnız yazı"})
	if len(w.mail[b.char.ID]) != 2 {
		t.Fatal("iki posta gitmeli")
	}
	ca.drain()
	later := time.Now().Add(31 * 24 * time.Hour)
	w.expireMail(later)
	if len(w.mail[b.char.ID]) != 0 {
		t.Fatal("süresi dolan postalar alıcıdan çıkmalı")
	}
	box := w.mail[a.char.ID]
	if len(box) != 1 || !box[0].Returned || box[0].Gold != 500 || box[0].Items[0].Count != 10 || box[0].SenderName != "Bora" {
		t.Fatalf("ekli posta göndericiye iade olmalı, eksiz silinmeli: %+v", box)
	}
	n := findPacket(ca, func(e *pb.Envelope) bool { return e.GetMailNotice() != nil })
	if n == nil || !n.GetMailNotice().Returned {
		t.Fatal("iade bildirimi gelmeli")
	}
	op := lastOp(t, w)
	if len(op.Mails) != 1 || op.Mails[0].RecipientID != a.char.ID || len(op.DeleteMails) != 1 {
		t.Fatalf("iade ve silme yazılmalı: %+v", op)
	}
	// İade bir daha dönmez.
	w.expireMail(later.Add(365 * 24 * time.Hour))
	if len(w.mail[a.char.ID]) != 1 {
		t.Fatal("iade postası kalmalı")
	}
	w.handleMailTake(a, &pb.MailTakeRequest{Id: box[0].ID, All: true})
	if a.inv.Count("kucuk_can_iksiri") != 10 {
		t.Fatal("iade edilen ek geri alınmalı")
	}
}

func TestMailUnreadNoticeOnLogin(t *testing.T) {
	w, a, _, _, _ := mailPair(t)
	w.mail[a.char.ID] = []*store.Mail{{ID: 5, RecipientID: a.char.ID, SenderName: "X", Subject: "y"}}
	a.needInit = true
	_, ca := a, newTestClient(t)
	w.attach(a, ca.conn)
	w.handle(evReady{player: a, conn: ca.conn})
	w.doTick()
	n := findPacket(ca, func(e *pb.Envelope) bool { return e.GetMailNotice() != nil })
	if n == nil || n.GetMailNotice().Unread != 1 || n.GetMailNotice().FromName != "" {
		t.Fatal("girişte okunmamış posta rozeti gelmeli")
	}
}
