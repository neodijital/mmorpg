package game

// Klan Kale Savaşı: kalenin kalıcı durumu, kayıt, kadro, kasa ve unvanlar (Yavuz onayı 23.12.2026; kurallar
// etkinlikler.yaml → kale_savasi). Savaşın kendisi castle_war.go'da.
//
// Haftalık akış: Lider/Yardımcı klanı kaydettirir (ücret o an düşer) → kayit_kapanis_dk kala kayıt kapanır, rakipler
// seçilir, girmeyenlerin ücreti iade edilir, sahibin kasası paylaştırılır → giris_dk kala giriş açılır → savaş →
// yeni sahip yazılır. Bütün durum world_state'te tek JSON'dur; savaş ortasında sunucu kapanırsa savaş iptal sayılır:
// kale sahibinde kalır, ücretler iade edilir.

import (
	"cmp"
	"encoding/json"
	"fmt"
	"math"
	"slices"
	"time"

	"mmo/internal/pb"
	"mmo/internal/store"
)

// castleMinClient: Kale Savaşı'nı bilen en eski istemci (Settings.ClientVersion).
const castleMinClient = 12

const worldKeyCastle = "kale"

// castleState: world_state → "kale".
type castleState struct {
	Sahip   int64         `json:"sahip,omitempty"` // klan numarası (0: sahibi yok)
	Ad      string        `json:"ad,omitempty"`    // klanın adı (klan sonradan dağılsa da görünsün diye değil, log için)
	Renk    int32         `json:"renk,omitempty"`  // 1..4: şehirdeki bayrağın rengi (kazandığı savaştaki takım)
	Seri    int           `json:"seri,omitempty"`  // üst üste kazanılan savaş
	Kasa    int64         `json:"kasa,omitempty"`
	Kadro   []int64       `json:"kadro,omitempty"` // kaleyi kazanan kadro: kasa bunlara bölünür
	Kayitli []*castleClan `json:"kayitli,omitempty"`
	Kesin   bool          `json:"kesin,omitempty"`   // kayıt kapandı: Kayitli savaşacak klanlardır
	Savas   time.Time     `json:"savas,omitempty"`   // Kesin ise savaşın saati
	Suruyor bool          `json:"suruyor,omitempty"` // savaş sürüyor (açılışta hâlâ böyleyse yarım kalmıştır)
	Son     string        `json:"son,omitempty"`     // son savaşın sonucu (pencerede)
	// Unvanlar: karakter → "Kale Lordu" / "Kale Muhafızı"; sonraki savaşa kadar.
	Unvan map[int64]string `json:"unvan,omitempty"`
	// Para: savaş bitince oyunda olmayanların klan parası; girişte verilir.
	Para map[int64]int64 `json:"para,omitempty"`
}

// castleClan: savaşa kaydolan klan (kalenin sahibi de listededir, ücretsiz).
type castleClan struct {
	Klan   int64     `json:"klan"`
	Zaman  time.Time `json:"zaman"`
	Odeyen int64     `json:"odeyen,omitempty"` // ücreti ödeyen karakter (iade ona gider)
	Ucret  int64     `json:"ucret,omitempty"`
	Asil   []int64   `json:"asil,omitempty"`
	Yedek  []int64   `json:"yedek,omitempty"`
}

func (w *World) castleEvent() *eventRun {
	for _, ev := range w.timedEvents {
		if ev.cfg.Tur == "kale" {
			return ev
		}
	}
	return nil
}

func (w *World) loadCastle(kv map[string][]byte) {
	if v := kv[worldKeyCastle]; len(v) > 0 {
		if err := json.Unmarshal(v, &w.castle); err != nil {
			w.log.Error("kale durumu okunamadı", "hata", err)
		}
	}
}

func (w *World) castleKV() store.WorldKV {
	v, _ := json.Marshal(&w.castle)
	return store.WorldKV{Key: worldKeyCastle, Value: v}
}

func (w *World) saveCastle(op *store.MarketOp) {
	op.WorldState = append(op.WorldState, w.castleKV())
	w.saver.Market(op)
}

// setupCastle: klanlar yüklendikten sonra bir kez. Yarım kalmış savaşı ve sahipsiz kalmış kaydı düzeltir.
func (w *World) setupCastle(ev *eventRun, now time.Time) {
	if ev.kaleHazir {
		return
	}
	ev.kaleHazir = true
	c := &w.castle
	if c.Sahip != 0 && w.clans[c.Sahip] == nil {
		w.dropCastleOwner()
	}
	if c.Suruyor || (c.Kesin && !c.Savas.After(now)) {
		w.log.Warn("kale savaşı yarım kalmış, iptal edildi", "savas", c.Savas)
		c.Son = "Son savaş sunucu kapandığı için iptal edildi; kale el değiştirmedi, kayıt ücretleri iade edildi."
		w.cancelCastle(now)
	}
}

// cancelCastle: savaş yapılmadı ya da yarım kaldı. Sahip değişmez, ücretler iade edilir, kayıtlar silinir.
func (w *World) cancelCastle(now time.Time) {
	c := &w.castle
	op := &store.MarketOp{}
	for _, k := range c.Kayitli {
		w.castleRefund(op, k, "Kale Savaşı yapılmadı.", now)
	}
	c.Kayitli, c.Kesin, c.Suruyor, c.Savas = nil, false, false, time.Time{}
	w.saveCastle(op)
}

// dropCastleOwner: sahip klan dağıldı: kale boşa çıkar, kasası silinir.
func (w *World) dropCastleOwner() {
	c := &w.castle
	c.Kayitli = slices.DeleteFunc(c.Kayitli, func(k *castleClan) bool { return k.Klan == c.Sahip })
	c.Sahip, c.Ad, c.Renk, c.Seri, c.Kasa, c.Kadro = 0, "", 0, 0, 0, nil
	w.setCastleTitles(nil)
	w.saveCastle(&store.MarketOp{})
	w.broadcastCastleOwner()
}

// castleClanGone: klan dağıldı (clan.go).
func (w *World) castleClanGone(id int64, now time.Time) {
	c := &w.castle
	if c.Sahip == id {
		w.dropCastleOwner()
		return
	}
	for i, k := range c.Kayitli {
		if k.Klan == id && !c.Kesin { // kadrolar belli olduktan sonra dağılan klanın ücreti yanar
			c.Kayitli = slices.Delete(c.Kayitli, i, i+1)
			op := &store.MarketOp{}
			w.castleRefund(op, k, "Klan dağıldı.", now)
			w.saveCastle(op)
			return
		}
	}
}

// systemMail: oyunun kendisinden posta (gönderen numarası 0). op'a eklenir, op'u yazan çağırandır.
func (w *World) systemMail(op *store.MarketOp, charID int64, from, subject, body string, gold int64, now time.Time) {
	w.systemMailItems(op, charID, from, subject, body, gold, nil, now)
}

// systemMailItems, eşya ekli sistem postası.
func (w *World) systemMailItems(op *store.MarketOp, charID int64, from, subject, body string, gold int64, items []store.MailItem, now time.Time) {
	if charID <= 0 || gold < 0 {
		return
	}
	w.nextMailID++
	m := &store.Mail{ID: w.nextMailID, RecipientID: charID, SenderName: from, Subject: subject, Body: body, Gold: gold, Items: items, SentAt: now}
	w.mail[charID] = append(w.mail[charID], m)
	op.Mails = append(op.Mails, *m)
	w.mailNotice(charID, m)
	if o := w.byChar[charID]; o != nil && o.mailOpen {
		w.sendMailList(o)
	}
}

func (w *World) castleRefund(op *store.MarketOp, k *castleClan, why string, now time.Time) {
	if k.Ucret > 0 && k.Odeyen > 0 {
		w.systemMail(op, k.Odeyen, "Kale Kâhyası", "Kayıt ücreti iadesi",
			why+" Kale Savaşı kayıt ücretin iade edildi.", k.Ucret, now)
	}
	k.Ucret = 0
}

// ---- Kayıt ve kadro ----

func (c *castleState) entry(clanID int64) *castleClan {
	for _, k := range c.Kayitli {
		if k.Klan == clanID {
			return k
		}
	}
	return nil
}

func (w *World) memberLevel(m *clanMember) int32 {
	if p := w.byChar[m.charID]; p != nil {
		return p.Level
	}
	return m.level
}

// castleBlocked: üye savaşa giremiyorsa nedeni (girebiliyorsa boş). at: savaşın saati.
func (w *World) castleBlocked(ev *eventRun, m *clanMember, at time.Time) string {
	k := &ev.cfg.Kale
	if w.memberLevel(m) < ev.cfg.MinSeviye {
		return fmt.Sprintf("%d. seviye gerekli", ev.cfg.MinSeviye)
	}
	if left := m.joined.Add(time.Duration(k.UyelikSaat * float64(time.Hour))).Sub(at); left > 0 {
		return "Klana yeni girdi"
	}
	return ""
}

func (w *World) castleEligible(ev *eventRun, c *Clan, at time.Time) []*clanMember {
	var out []*clanMember
	for _, m := range c.members {
		if w.castleBlocked(ev, m, at) == "" {
			out = append(out, m)
		}
	}
	// En çok haftalık PvP puanı, sonra seviye, sonra kıdem.
	slices.SortFunc(out, func(a, b *clanMember) int {
		return cmp.Or(cmp.Compare(w.weekPoints(b.charID), w.weekPoints(a.charID)),
			cmp.Compare(w.memberLevel(b), w.memberLevel(a)), a.joined.Compare(b.joined), cmp.Compare(a.charID, b.charID))
	})
	return out
}

func (w *World) weekPoints(charID int64) int64 {
	if e := w.pvpRank[charID]; e != nil {
		return e.points
	}
	return 0
}

// castleStrength: başvuru sıralamasının ölçüsü: en iyi siralama_uye üyenin haftalık PvP puanı.
func (w *World) castleStrength(ev *eventRun, c *Clan, at time.Time) int64 {
	var s int64
	for i, m := range w.castleEligible(ev, c, at) {
		if i >= ev.cfg.Kale.SiralamaUye {
			break
		}
		s += w.weekPoints(m.charID)
	}
	return s
}

func (w *World) castleRegClose(ev *eventRun) time.Time {
	return ev.next.Add(-ev.cfg.Kale.Dk(ev.cfg.Kale.KayitKapanisDk))
}

// castleRegisterCheck: klanın kaydolamama nedeni (boşsa kaydolur).
func (w *World) castleRegisterCheck(p *Player, ev *eventRun, now time.Time) string {
	k := &ev.cfg.Kale
	c := w.clanOf(p)
	switch {
	case c == nil:
		return "Savaşa klanlar girer; önce bir klana katıl."
	case w.castle.Sahip == c.id:
		return "Kale sizin: savaşa ücretsiz ve kendiliğinden girersiniz."
	case w.castle.entry(c.id) != nil:
		return "Klanın kayıtlı."
	case ev.phase != evIdle || ev.next.IsZero() || w.castle.Kesin || !now.Before(w.castleRegClose(ev)):
		return "Bu haftanın kaydı kapandı."
	case c.members[p.char.ID].role == pb.ClanRole_CLAN_MEMBER:
		return "Klanı Lider ya da Yardımcı kaydettirir."
	case w.clanLevel(c).Seviye < k.KlanSeviye:
		return fmt.Sprintf("Klan en az %d. seviye olmalı.", k.KlanSeviye)
	}
	if n := len(w.castleEligible(ev, c, ev.next)); n < k.EnAzUye {
		return fmt.Sprintf("En az %d. seviye ve %.0f saattir klanda olan %d üye gerekli (şu an %d).",
			ev.cfg.MinSeviye, k.UyelikSaat, k.EnAzUye, n)
	}
	return ""
}

func (w *World) handleCastleRegister(p *Player) {
	ev := w.castleEvent()
	if ev == nil {
		return
	}
	now := time.Now()
	if why := w.castleRegisterCheck(p, ev, now); why != "" {
		w.sendCastleInfo(p, why)
		return
	}
	fee := ev.cfg.Kale.KayitUcreti
	if p.gold < fee {
		w.sendCastleInfo(p, fmt.Sprintf("Kayıt ücreti %s Gold; Gold'un yetmiyor.", goldText(fee)))
		return
	}
	c := w.clanOf(p)
	p.gold -= fee
	p.stateDirty = true
	w.castle.Kayitli = append(w.castle.Kayitli, &castleClan{Klan: c.id, Zaman: now, Odeyen: p.char.ID, Ucret: fee})
	p.lastSave = now
	w.saveCastle(&store.MarketOp{Chars: []*store.Character{w.snapshot(p)}})
	w.clanNotice(c, fmt.Sprintf("%s klanı Kale Savaşı'na kaydettirdi. Savaş: %s.", p.Name, duelDayTime(ev.next)))
	w.log.Info("kale savaşı kaydı", "klan", c.name, "kaydeden", p.Name)
	w.sendCastleInfo(p, "Klanın Kale Savaşı'na kaydoldu.")
}

// handleCastleRoster: Lider/Yardımcı asilleri ve yedekleri seçer (giriş açılana kadar).
func (w *World) handleCastleRoster(p *Player, req *pb.CastleRosterRequest) {
	ev := w.castleEvent()
	c := w.clanOf(p)
	if ev == nil || c == nil {
		return
	}
	k := &ev.cfg.Kale
	e := w.castle.entry(c.id)
	if e == nil && w.castle.Sahip == c.id && !w.castle.Kesin {
		e = &castleClan{Klan: c.id, Zaman: time.Now()}
		w.castle.Kayitli = append(w.castle.Kayitli, e)
	}
	switch {
	case e == nil:
		w.sendCastleInfo(p, "Klanın bu savaşa kayıtlı değil.")
		return
	case c.members[p.char.ID].role == pb.ClanRole_CLAN_MEMBER:
		w.sendCastleInfo(p, "Kadroyu Lider ya da Yardımcı kurar.")
		return
	case ev.phase != evIdle:
		w.sendCastleInfo(p, "Giriş açıldı; kadro artık değişmez.")
		return
	case len(req.Starters) > k.Asil || len(req.Reserves) > k.Yedek:
		w.sendCastleInfo(p, fmt.Sprintf("En çok %d asil ve %d yedek seçilir.", k.Asil, k.Yedek))
		return
	}
	seen := map[int64]bool{}
	pick := func(ids []int64) []int64 {
		var out []int64
		for _, id := range ids {
			if m := c.members[id]; m != nil && !seen[id] && w.castleBlocked(ev, m, ev.next) == "" {
				seen[id] = true
				out = append(out, id)
			}
		}
		return out
	}
	e.Asil = pick(req.Starters)
	e.Yedek = pick(req.Reserves)
	w.saveCastle(&store.MarketOp{})
	w.sendCastleInfo(p, fmt.Sprintf("Kadro kaydedildi: %d asil, %d yedek.", len(e.Asil), len(e.Yedek)))
}

// fillRoster: seçilmemiş yerleri sırayla (haftalık PvP puanı, seviye) doldurur; klandan ayrılanları çıkarır.
func (w *World) fillRoster(ev *eventRun, e *castleClan) {
	c := w.clans[e.Klan]
	if c == nil {
		e.Asil, e.Yedek = nil, nil
		return
	}
	k := &ev.cfg.Kale
	gone := func(id int64) bool {
		m := c.members[id]
		return m == nil || w.castleBlocked(ev, m, ev.next) != ""
	}
	e.Asil = slices.DeleteFunc(e.Asil, gone)
	e.Yedek = slices.DeleteFunc(e.Yedek, gone)
	for _, m := range w.castleEligible(ev, c, ev.next) {
		if slices.Contains(e.Asil, m.charID) || slices.Contains(e.Yedek, m.charID) {
			continue
		}
		if len(e.Asil) < k.Asil {
			e.Asil = append(e.Asil, m.charID)
		} else if len(e.Yedek) < k.Yedek {
			e.Yedek = append(e.Yedek, m.charID)
		}
	}
	for len(e.Asil) < k.Asil && len(e.Yedek) > 0 { // elle yalnız yedek seçilmiş olabilir
		e.Asil = append(e.Asil, e.Yedek[0])
		e.Yedek = e.Yedek[1:]
	}
}

// castleSeriesBreak: sahip seri_sinir hafta üst üste kazandı: bu savaşa kampta, boş tahtla başlar.
func (w *World) castleSeriesBreak(ev *eventRun) bool {
	return w.castle.Sahip != 0 && w.castle.Seri >= ev.cfg.Kale.SeriSinir
}

// closeCastleReg: kayıt kapandı. Rakipleri seçer, girmeyenlere iade eder, kasayı paylaştırır.
func (w *World) closeCastleReg(ev *eventRun, now time.Time) {
	c := &w.castle
	k := &ev.cfg.Kale
	op := &store.MarketOp{}
	w.payTreasury(op, now)
	var owner *castleClan
	var rivals []*castleClan
	for _, e := range c.Kayitli {
		switch {
		case w.clans[e.Klan] == nil:
			w.castleRefund(op, e, "Klan dağıldı.", now)
		case e.Klan == c.Sahip:
			owner = e
		default:
			rivals = append(rivals, e)
		}
	}
	if owner == nil && c.Sahip != 0 {
		owner = &castleClan{Klan: c.Sahip, Zaman: now}
	}
	limit := k.EnFazlaRakip
	if owner != nil && w.castleSeriesBreak(ev) {
		limit = min(limit, len(k.KapiAcilari)-1) // sahip de kampta başlar: ona bir kamp kalsın
	}
	power := map[int64]int64{}
	for _, e := range rivals {
		power[e.Klan] = w.castleStrength(ev, w.clans[e.Klan], ev.next)
	}
	slices.SortStableFunc(rivals, func(a, b *castleClan) int {
		return cmp.Or(cmp.Compare(power[b.Klan], power[a.Klan]), cmp.Compare(w.clans[b.Klan].xp, w.clans[a.Klan].xp), a.Zaman.Compare(b.Zaman))
	})
	for _, e := range rivals[min(limit, len(rivals)):] {
		w.castleRefund(op, e, fmt.Sprintf("Bu hafta %d klan savaşıyor, klanınız sıralamada dışarıda kaldı.", limit), now)
		w.clanNotice(w.clans[e.Klan], "Klanımız bu haftaki Kale Savaşı'na seçilemedi; kayıt ücreti iade edildi.")
	}
	rivals = rivals[:min(limit, len(rivals))]
	list := rivals
	if owner != nil {
		list = append([]*castleClan{owner}, rivals...)
	}
	if len(list) < 2 || len(rivals) == 0 {
		// Rakip yok: savaş yapılmaz. Sahip kalesini korur; sahipsiz kaleye tek başvuru da yetmez.
		for _, e := range rivals {
			w.castleRefund(op, e, "Rakip çıkmadığı için savaş yapılmıyor.", now)
		}
		text := "Kale Savaşı bu hafta yeterli klan kaydolmadığı için yapılmıyor."
		if owner != nil {
			text = fmt.Sprintf("Kale Savaşı'na rakip çıkmadı: kale %s klanında kalıyor.", w.clans[owner.Klan].name)
		}
		c.Son = text
		c.Kayitli, c.Kesin, c.Savas = nil, false, time.Time{}
		ev.next = nextEventTime(ev.cfg, ev.next.Add(time.Minute))
		ev.warned = false
		w.saveCastle(op)
		w.eventAnnounce(ev, text)
		return
	}
	names := make([]string, 0, len(list))
	for _, e := range list {
		w.fillRoster(ev, e)
		names = append(names, w.clans[e.Klan].name)
		w.clanNotice(w.clans[e.Klan], fmt.Sprintf("Klanımız Kale Savaşı'nda: %s. Giriş %s'de açılır (Etkinlikler → Kale Savaşı).",
			duelDayTime(ev.next), ev.next.Add(-k.Dk(k.GirisDk)).In(istanbul).Format("15:04")))
	}
	c.Kayitli, c.Kesin, c.Savas = list, true, ev.next
	w.saveCastle(op)
	w.eventAnnounce(ev, fmt.Sprintf("Kale Savaşı kadroları belli oldu: %s. Savaş %s'de.", joinComma(names), ev.next.In(istanbul).Format("15:04")))
	w.log.Info("kale savaşı kaydı kapandı", "klanlar", names)
}

// ---- Kasa ----

// castleTax: pazar vergisinin payı sahibin kasasına (haftalık sınıra kadar). op, satışla aynı işlemde yazılır.
func (w *World) castleTax(op *store.MarketOp, tax int64) {
	ev := w.castleEvent()
	c := &w.castle
	if ev == nil || c.Sahip == 0 || tax <= 0 {
		return
	}
	k := &ev.cfg.Kale
	add := min(int64(math.Floor(float64(tax)*k.KasaPayi)), k.KasaSiniri-c.Kasa)
	if add <= 0 {
		return
	}
	c.Kasa += add
	op.WorldState = append(op.WorldState, w.castleKV())
}

// payTreasury: kasayı, kaleyi kazanan ve hâlâ klanda olan kadroya eşit böler. Klandan ayrılanın payı silinir.
func (w *World) payTreasury(op *store.MarketOp, now time.Time) {
	c := &w.castle
	cl := w.clans[c.Sahip]
	if cl == nil || c.Kasa <= 0 || len(c.Kadro) == 0 {
		return
	}
	share := c.Kasa / int64(len(c.Kadro))
	n := 0
	for _, id := range c.Kadro {
		if cl.members[id] != nil && share > 0 {
			w.systemMail(op, id, "Kale Kâhyası", "Kale kasası", "Bu hafta kalenin kasasında biriken pazar vergisinden payına düşen Gold.", share, now)
			n++
		}
	}
	w.log.Info("kale kasası paylaştırıldı", "klan", cl.name, "kasa", c.Kasa, "kisi", n, "pay", share)
	c.Kasa = 0
}

// ---- Unvanlar ----

const (
	titleCastleLord  = "Kale Lordu"
	titleCastleGuard = "Kale Muhafızı"
)

// playerTitle: oyuncunun görünen unvanı: haftanın PvP unvanı, yoksa kale unvanı, yoksa haftanın kule unvanı.
func (w *World) playerTitle(charID int64, now time.Time) string {
	if now.Before(w.pvpAwards.Until) {
		if t := w.pvpAwards.Titles[charID]; t != "" {
			return t
		}
	}
	if t := w.castle.Unvan[charID]; t != "" {
		return t
	}
	return w.kuleHafta.Unvan[charID]
}

func (w *World) refreshTitle(charID int64) {
	if p := w.byChar[charID]; p != nil && p.bot == nil {
		if t := w.shownTitle(p, time.Now()); t != p.Title {
			p.Title, p.lookDirty, p.stateDirty = t, true, true
		}
	}
}

func (w *World) setCastleTitles(t map[int64]string) {
	old := w.castle.Unvan
	w.castle.Unvan = t
	for id := range old {
		w.refreshTitle(id)
	}
	for id := range t {
		w.refreshTitle(id)
	}
}

// castleOnJoin: giren oyuncuya bekleyen klan parasını verir.
func (w *World) castleOnJoin(p *Player) {
	n := w.castle.Para[p.char.ID]
	if n <= 0 {
		return
	}
	delete(w.castle.Para, p.char.ID)
	w.clanProg(p, time.Now()).Para += n
	p.lastSave = time.Now()
	w.saveCastle(&store.MarketOp{Chars: []*store.Character{w.snapshot(p)}})
	p.pendingNotes = append(p.pendingNotes, fmt.Sprintf("Kale Savaşı ödülün: +%d klan parası.", n))
}

func (w *World) castleOwnerMsg() *pb.Envelope {
	o := &pb.CastleOwner{}
	if c := w.clans[w.castle.Sahip]; c != nil {
		o.Clan, o.Color = c.name, w.castle.Renk
	}
	return &pb.Envelope{Payload: &pb.Envelope_CastleOwner{CastleOwner: o}}
}

func (w *World) broadcastCastleOwner() {
	msg := w.castleOwnerMsg()
	for _, p := range w.players {
		if p.conn != nil && p.ready && p.clientVer >= castleMinClient {
			p.conn.Send(msg)
		}
	}
}

// ---- Pencere ----

func (w *World) sendCastleInfo(p *Player, msg string) {
	ev := w.castleEvent()
	if ev == nil || p.conn == nil || p.clientVer < castleMinClient {
		return
	}
	info := w.castleInfo(p, ev, time.Now())
	info.Message = msg
	p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_CastleInfo{CastleInfo: info}})
}

func (w *World) castleInfo(p *Player, ev *eventRun, now time.Time) *pb.CastleInfo {
	c := &w.castle
	k := &ev.cfg.Kale
	at := ev.next
	if c.Kesin {
		at = c.Savas
	}
	out := &pb.CastleInfo{Streak: int32(c.Seri), Treasury: c.Kasa, TreasuryCap: k.KasaSiniri, Fee: k.KayitUcreti,
		MaxStarters: int32(k.Asil), MaxReserves: int32(k.Yedek), LastResult: c.Son, Rules: castleRules(ev)}
	if !at.IsZero() {
		out.StartMs = at.UnixMilli()
		out.RegisterUntilMs = at.Add(-k.Dk(k.KayitKapanisDk)).UnixMilli()
		out.EnterFromMs = at.Add(-k.Dk(k.GirisDk)).UnixMilli()
		out.EndMs = at.Add(k.Dk(ev.cfg.SureDk)).UnixMilli()
	}
	switch {
	case ev.phase == evRunning:
		out.Phase = 3
	case ev.phase == evInvite:
		out.Phase = 2
	case c.Kesin:
		out.Phase = 1
	}
	if o := w.clans[c.Sahip]; o != nil {
		out.Owner, out.OwnerColor = o.name, c.Renk
	}
	mine := w.clanOf(p)
	for _, e := range c.Kayitli {
		cl := w.clans[e.Klan]
		if cl == nil {
			continue
		}
		out.Applicants = append(out.Applicants, &pb.CastleApplicant{Clan: cl.name, Members: int32(len(w.castleEligible(ev, cl, at))),
			PvpPoints: w.castleStrength(ev, cl, at), Selected: c.Kesin, Mine: cl == mine, Owner: cl.id == c.Sahip})
	}
	slices.SortStableFunc(out.Applicants, func(a, b *pb.CastleApplicant) int {
		if a.Owner != b.Owner {
			if a.Owner {
				return -1
			}
			return 1
		}
		return cmp.Compare(b.PvpPoints, a.PvpPoints)
	})
	out.RegisterNote = w.castleRegisterCheck(p, ev, now)
	out.CanRegister = out.RegisterNote == ""
	if mine == nil {
		return out
	}
	e := c.entry(mine.id)
	out.Registered = e != nil || (c.Sahip == mine.id && !c.Kesin)
	if !out.Registered {
		return out
	}
	out.CanEdit = ev.phase == evIdle && mine.members[p.char.ID].role != pb.ClanRole_CLAN_MEMBER
	slot := func(id int64) int32 {
		switch {
		case e == nil:
			return 0
		case slices.Contains(e.Asil, id):
			return 1
		case slices.Contains(e.Yedek, id):
			return 2
		}
		return 0
	}
	for _, m := range mine.members {
		op := w.byChar[m.charID]
		out.Roster = append(out.Roster, &pb.CastleMember{CharacterId: m.charID, Name: m.name, Class: m.class, Level: w.memberLevel(m),
			Slot: slot(m.charID), Blocked: w.castleBlocked(ev, m, at), PvpPoints: w.weekPoints(m.charID), Online: op != nil && op.conn != nil})
	}
	slices.SortFunc(out.Roster, func(a, b *pb.CastleMember) int {
		rank := func(m *pb.CastleMember) int32 { return (m.Slot + 2) % 3 } // asil, yedek, yok
		return cmp.Or(cmp.Compare(rank(a), rank(b)), cmp.Compare(b.PvpPoints, a.PvpPoints), cmp.Compare(b.Level, a.Level), cmp.Compare(a.Name, b.Name))
	})
	if ev.phase != evIdle {
		out.EnterNote = w.castleEnterCheck(p, ev, now)
		out.CanEnter = out.EnterNote == ""
	}
	return out
}

func castleRules(ev *eventRun) string {
	k := &ev.cfg.Kale
	return fmt.Sprintf("Kadro: her klan %d kişiyle savaşır, %d yedeği olur. Yalnız kendi klanın dosttur.\n"+
		"Taht: dairesinde klanın %d saniye tek başına kalırsa sizin olur. Biriniz dairede durduğu sürece dakikada %d puan verir.\n"+
		"Kuleler: %d saniyede alınır, her biri dakikada %d puan verir; başında beklemek gerekmez.\n"+
		"Kapılar: vura vura kırılır, her sınıf aynı hızda kırar. Tahtı tutan klan kapılardan geçer.\n"+
		"Süre: son %d dakikada puanlar iki kat. Ölen %d saniye sonra kampında dirilir (tahtı tutan klan %d saniye, iç avluda).\n"+
		"Eşitlik: buff parşömeni kullanılmaz; herkese aynı Can ve Defans buff'ı verilir. Ölünce kayıp yoktur.\n"+
		"Ödül: kale bir hafta sizin olur: pazar vergisinin %%%.0f'i kasanızda birikir ve kadroya bölünür.",
		k.Asil, k.Yedek, k.TahtSn, k.TahtPuani*60/int64(k.PuanAralikSn), k.KuleSn, k.KulePuani*60/int64(k.PuanAralikSn),
		k.IkiKatDk, k.DirilmeSn, k.DirilmeIcSn, k.KasaPayi*100)
}

func (w *World) castleLayoutMsg() *pb.CastleLayout {
	ev := w.castleEvent()
	if ev == nil {
		return nil
	}
	k := &ev.cfg.Kale
	v := func(p [2]float32) *pb.Vec2 { return &pb.Vec2{X: p[0], Z: p[1]} }
	l := &pb.CastleLayout{MapId: ev.cfg.Map.ID, Center: v(k.Orta), Apothem: k.KapiUzaklik, GateHalf: k.KapiYari, GateAngles: k.KapiAcilari,
		ThroneRadius: k.TahtYaricap, TowerRadius: k.KuleYaricap, CampRadius: k.KampYaricap,
		InnerMin:   &pb.Vec2{X: k.Orta[0] + k.IcAvlu[0], Z: k.Orta[1] + k.IcAvlu[1]},
		InnerMax:   &pb.Vec2{X: k.Orta[0] + k.IcAvlu[2], Z: k.Orta[1] + k.IcAvlu[3]},
		RespawnSec: int32(k.DirilmeSn), RespawnOwnerSec: int32(k.DirilmeIcSn)}
	for _, t := range k.Kuleler {
		l.Towers = append(l.Towers, v(t))
	}
	for _, c := range k.Kamplar {
		l.Camps = append(l.Camps, v(c))
	}
	return l
}
