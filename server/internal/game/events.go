package game

// Saatli etkinlikler (veri: etkinlikler.yaml; kurgu: Yavuz).
// Sabit saatten uyari_dk önce herkese duyuru gider. Saat gelince uygun oyunculara davet (EventInvite) gider;
// istemci bunu ortada pencere açmadan ekranın kenarında yanıp sönen simge olarak gösterir (oyunu bölmez),
// başvuran etkinliğin kendi haritasına ışınlanır. Bütün etkinlik duyuruları eventAnnounce ile gider: yeni
// istemcide ekranın üstünde kayan yazı + sohbette sarı [Duyuru] satırı (davet süresinde [Katıl] bağlantılı). Süre bitince sona kalanlar ödül alır
// ve geldikleri yere geri döner.
//   dalga:  canavar dalgaları sırayla gelir; sıralama canavarlara verilen toplam hasara göre.
//   hazine: haritaya sandıklar saçılır; üstüne yürüyen toplar; sıralama toplanan sandık sayısına göre.
//   sinir:  haftalık Sınır Savaşı (border.go).  jungle: ırk başına bir parti, aşamalar ve boss (jungle.go).

import (
	"fmt"
	"math"
	"os"
	"sort"
	"strconv"
	"strings"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
	"mmo/internal/store"
)

const (
	evIdle = iota
	evInvite
	evRunning
)

const (
	treasureTypeID  = "hazine"
	treasureTrigger = 2.5 // sandığa bu kadar yaklaşan toplar (metre)
)

type eventEntry struct {
	p            *Player
	backX, backZ float32 // etkinlik bitince döneceği yer
	order        int     // katılma sırası (eşitlikte önce gelen önde)
}

type eventRun struct {
	cfg         *gamedata.Event
	phase       int
	next        time.Time // sıradaki başlangıç
	warned      bool      // bu başlangıç için uyarı yapıldı
	inviteUntil time.Time
	endAt       time.Time
	joined      map[int64]*eventEntry // karakter id → katılımcı
	score       map[int64]int64       // karakter id → hasar (dalga) ya da sandık (hazine)
	dirty       bool                  // katılımcılara durum gönderilecek
	testSoon    bool                  // deneme: ilk oyuncu girince 20 sn sonra başla

	// dalga
	wave     int // gelen son dalga (1..N), 0: henüz gelmedi
	cleared  int // tamamı temizlenen dalga sayısı
	waveAt   time.Time
	monsters []*Monster

	// hazine
	chests []*Entity

	// sinir (border.go)
	flags      []*borderFlag
	raceScore  [3]int64 // ırk (pb.Faction) → puan
	nextMinute time.Time
	minority   pb.Faction    // sayıca az olan ırk (savunma bonusu)
	fought     map[int64]int // karakter id → kampın dışında geçen saniye (çıkıp dönünce sıfırlanmaz)

	// jungle (jungle.go)
	jungle *jungleRun

	// kale (castle.go, castle_war.go)
	castle    *castleWar
	kaleHazir bool // açılış denetimi (setupCastle) yapıldı

	// zindan (zindan.go): bu etkinlik saatli değildir, her grubun kendi eventRun'ı vardır
	zindan *zindanRun
	kule   *kuleRun // Nöbet Kulesi (kule.go): her oyuncunun kendi eventRun'ı
}

// setupEvents, etkinliklerin ilk saatlerini hesaplar. Ortam değişkeni ELVORAS_ETKINLIK_TEST=kod verilirse
// o etkinlik ilk oyuncu girdikten 20 saniye (ELVORAS_ETKINLIK_TEST_SN) sonra, seviye sınırı olmadan ve 15 sn
// (ELVORAS_ETKINLIK_TEST_KABUL_SN) kabul süresiyle başlar (ELVORAS_ETKINLIK_TEST_SEVIYE: seviye sınırı) (deneme için). Virgülle birden çok kod verilebilir.
func (w *World) setupEvents(now time.Time) {
	test := "," + strings.ReplaceAll(os.Getenv("ELVORAS_ETKINLIK_TEST"), " ", "") + ","
	for _, cfg := range w.data.Events {
		ev := &eventRun{cfg: cfg, joined: map[int64]*eventEntry{}, score: map[int64]int64{}}
		if cfg.Enabled() {
			ev.next = nextEventTime(cfg, now)
		}
		if strings.Contains(test, ","+cfg.Kod+",") {
			ev.testSoon, ev.next = true, time.Time{}
			cfg.MinSeviye = 1
			if v, err := strconv.Atoi(os.Getenv("ELVORAS_ETKINLIK_TEST_SEVIYE")); err == nil && v > 0 {
				cfg.MinSeviye = int32(v) // seviye sınırını denemek için
			}
			w.data.EventAccept = 15
			if v, err := strconv.Atoi(os.Getenv("ELVORAS_ETKINLIK_TEST_KABUL_SN")); err == nil && v >= 10 {
				w.data.EventAccept = v
			}
			w.log.Warn("DENEME: etkinlik ilk oyuncu girdikten 20 sn sonra başlayacak, seviye sınırı yok", "etkinlik", cfg.Ad)
		}
		w.timedEvents = append(w.timedEvents, ev)
		if ev.next.IsZero() {
			w.log.Info("etkinlik zamanlanmadı", "etkinlik", cfg.Ad)
		} else {
			w.log.Info("etkinlik zamanlandı", "etkinlik", cfg.Ad, "ilk", ev.next.In(istanbul).Format("02.01 15:04"))
		}
	}
}

// nextEventTime, now'dan sonraki ilk başlangıç (Türkiye saati, yalnızca etkinliğin günlerinde).
func nextEventTime(cfg *gamedata.Event, now time.Time) time.Time {
	l := now.In(istanbul)
	for dayOff := 0; dayOff < 9; dayOff++ {
		var best time.Time
		for _, t := range cfg.Times {
			c := time.Date(l.Year(), l.Month(), l.Day()+dayOff, t[0], t[1], 0, 0, istanbul)
			if len(cfg.Days) > 0 && !cfg.Days[c.Weekday()] {
				continue
			}
			if c.After(now) && (best.IsZero() || c.Before(best)) {
				best = c
			}
		}
		if !best.IsZero() {
			return best
		}
	}
	return time.Time{}
}

func (w *World) eventByCode(kod string) *eventRun {
	for _, ev := range w.timedEvents {
		if ev.cfg.Kod == kod {
			return ev
		}
	}
	return nil
}

// updateEvents saniyede bir çağrılır.
func (w *World) updateEvents(now time.Time) {
	for _, ev := range w.timedEvents {
		if ev.cfg.Tur == "kale" {
			w.updateCastle(ev, now) // kendi akışı var: kayıt, kadro, savaş (castle_war.go)
			continue
		}
		switch ev.phase {
		case evIdle:
			if ev.testSoon && len(w.players) > 0 {
				ev.testSoon, ev.next = false, now.Add(time.Duration(eventTestDelay())*time.Second)
			}
			if ev.next.IsZero() {
				continue
			}
			if !ev.warned && w.data.EventWarn > 0 && !now.Before(ev.next.Add(-time.Duration(w.data.EventWarn)*time.Minute)) {
				ev.warned = true
				w.warnEvent(ev, now)
			}
			if !now.Before(ev.next) {
				w.startInvite(ev, now)
			}
			continue
		case evInvite:
			if !now.Before(ev.inviteUntil) {
				if ev.cfg.Tur == "jungle" && !w.matchJungle(ev, now) {
					w.finishEvent(ev, now)
					continue
				}
				w.pruneEvent(ev)
				if len(ev.joined) == 0 {
					w.eventAnnounce(ev, ev.cfg.Ad+" katılan olmadığı için yapılmadı.")
					w.finishEvent(ev, now)
					continue
				}
				ev.phase = evRunning
				ev.dirty = true
				w.eventAnnounce(ev, fmt.Sprintf("%s başladı! %d kahraman %s'nda.", ev.cfg.Ad, len(ev.joined), ev.cfg.Map.Ad))
				w.startRules(ev, now)
			}
		case evRunning:
			if w.runRules(ev, now) {
				continue // erken bitti
			}
		}
		w.pruneEvent(ev)
		if !now.Before(ev.endAt) {
			w.eventAnnounce(ev, ev.cfg.Ad+" sona erdi.")
			w.finishEvent(ev, now)
			continue
		}
		if ev.dirty {
			ev.dirty = false
			for _, e := range ev.joined {
				w.sendEventStatus(e.p, ev, true)
			}
		}
	}
}

// eventTestDelay: denemede (ELVORAS_ETKINLIK_TEST) ilk oyuncu girdikten kaç saniye sonra başlasın.
func eventTestDelay() int {
	if v, err := strconv.Atoi(os.Getenv("ELVORAS_ETKINLIK_TEST_SN")); err == nil && v > 0 {
		return v
	}
	return 20
}

// warnEvent, başlamadan önce herkese duyurur.
func (w *World) warnEvent(ev *eventRun, now time.Time) {
	mins := int(math.Ceil(ev.next.Sub(now).Minutes()))
	text := fmt.Sprintf("%s %d dakika sonra (%s) başlıyor! Yer: %s · En az %d. seviye", ev.cfg.Ad, mins,
		ev.next.In(istanbul).Format("15:04"), ev.cfg.Map.Ad, ev.cfg.MinSeviye)
	// Eski istemci (duyuruMinClient öncesi) ekranın ortasındaki büyük yazıyı (EventNotice) görür.
	env := &pb.Envelope{Payload: &pb.Envelope_EventNotice{EventNotice: &pb.EventNotice{Text: text, Seconds: 12}}}
	for _, p := range w.players {
		if p.conn != nil && p.ready && p.clientVer < duyuruMinClient {
			p.conn.Send(env)
		}
	}
	w.eventAnnounce(ev, text)
}

// duyuruMinClient: etkinlik duyurusunu (CHAT_EVENT: kayan yazı + sarı [Duyuru] satırı + kenar simgesi) bilen en
// eski istemci (0.55.0). Eskiler duyuruyu CHAT_ANNOUNCE olarak alır.
const duyuruMinClient = 5

// eventAnnounce: etkinlik duyurusu herkese. Yeni istemci bunu ekranın üstünde kayan yazı ve sohbette sarı
// [Duyuru] satırı olarak gösterir; event_id ile, daveti olan oyuncunun satırına [Katıl] bağlantısı ekler.
// Duyuru hiçbir zaman ekranın ortasında pencere açmaz (PvP'de oyuncuyu engellemesin).
func (w *World) eventAnnounce(ev *eventRun, text string) {
	msg := &pb.Envelope{Payload: &pb.Envelope_ChatMsg{ChatMsg: &pb.ChatMessage{
		Channel: pb.ChatChannel_CHAT_EVENT, Text: text, EventId: ev.cfg.Kod}}}
	old := &pb.Envelope{Payload: &pb.Envelope_ChatMsg{ChatMsg: &pb.ChatMessage{
		Channel: pb.ChatChannel_CHAT_ANNOUNCE, Text: text}}}
	for _, op := range w.players {
		if op.conn == nil {
			continue
		}
		if op.clientVer >= duyuruMinClient {
			op.conn.Send(msg)
		} else {
			op.conn.Send(old)
		}
	}
}

func (w *World) startInvite(ev *eventRun, now time.Time) {
	if ev.cfg.Tur == "sinir" {
		w.startBorder(ev, now) // davetsiz: geçit listesinden girilir
		return
	}
	ev.phase = evInvite
	ev.inviteUntil = now.Add(time.Duration(w.data.EventAccept) * time.Second)
	ev.endAt = now.Add(time.Duration(w.data.EventAccept)*time.Second + time.Duration(ev.cfg.SureDk)*time.Minute)
	clear(ev.score)
	ev.wave, ev.cleared = 0, 0
	inv := &pb.EventInvite{
		EventId: ev.cfg.Kod, Name: ev.cfg.Ad, Description: ev.cfg.Aciklama, MapName: ev.cfg.Map.Ad,
		AcceptUntilMs: ev.inviteUntil.UnixMilli(), DurationMin: int32(ev.cfg.SureDk),
	}
	if ev.cfg.Tur == "jungle" {
		n := w.inviteJungle(ev, inv)
		w.log.Info("etkinlik daveti", "etkinlik", ev.cfg.Ad, "davet", n)
		return
	}
	n := 0
	for _, p := range w.players {
		if p.conn == nil || !p.ready || p.Level < ev.cfg.MinSeviye || p.event != nil {
			continue
		}
		p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_EventInvite{EventInvite: inv}})
		n++
	}
	// Davet önce gider, duyuru sonra: istemci duyuru satırına [Katıl]'ı davetini aldıysa ekler.
	{
		w.eventAnnounce(ev, fmt.Sprintf("%s başlıyor! Katılmak için %d saniye içinde başvur (en az %d. seviye).",
			ev.cfg.Ad, w.data.EventAccept, ev.cfg.MinSeviye))
	}
	w.log.Info("etkinlik daveti", "etkinlik", ev.cfg.Ad, "davet", n)
}

// handleEventReply: davete Kabul / Reddet.
func (w *World) handleEventReply(p *Player, req *pb.EventReply) {
	if req.EventId == zindanEventID {
		w.zindanDavetYaniti(p, req.Accept) // parti zindana çağrılıyor (zindan.go)
		return
	}
	if !req.Accept {
		return
	}
	if req.EventId == duelEventID {
		w.duelAccept(p) // Düello Sezonu maç daveti (duel.go)
		return
	}
	ev := w.eventByCode(req.EventId)
	if ev != nil && ev.cfg.Tur == "kale" {
		w.handleCastleEnter(p)
		return
	}
	now := time.Now()
	switch {
	case ev == nil || ev.phase != evInvite || !now.Before(ev.inviteUntil):
		w.sendSystem(p, "Bu etkinliğe katılma süresi doldu.")
		return
	case p.event != nil:
		return
	case p.duel != nil: // arenadan etkinliğe ışınlanıp maçı yarıda bırakmasın
		w.sendSystem(p, "Düello maçındayken etkinliğe katılamazsın.")
		return
	case p.Level < ev.cfg.MinSeviye:
		w.sendSystem(p, fmt.Sprintf("%s için en az %d. seviye olmalısın.", ev.cfg.Ad, ev.cfg.MinSeviye))
		return
	case p.Dead:
		w.sendSystem(p, "Ölüyken etkinliğe katılamazsın.")
		return
	}
	if ev.cfg.Tur == "jungle" {
		w.applyJungle(p, ev)
		return
	}
	x, z := ev.cfg.Map.Entry()
	w.enterEvent(p, ev, x, z)
}

// enterEvent: oyuncuyu etkinliğe yazar ve (x, z) çevresine ışınlar.
func (w *World) enterEvent(p *Player, ev *eventRun, x, z float32) {
	ev.joined[p.char.ID] = &eventEntry{p: p, backX: p.X, backZ: p.Z, order: len(ev.joined)}
	p.event = ev
	p.target = 0
	p.openChest = 0
	r := 6.0
	if ev.cfg.Tur == "jungle" || ev.cfg.Tur == "kale" || ev.zindan != nil || ev.kule != nil {
		r = 2
	}
	w.teleport(p, x+float32(w.rng.Float64()*2*r-r), z+float32(w.rng.Float64()*2*r-r))
	p.stateDirty = true
	ev.dirty = true
	if ev.cfg.Tur == "jungle" || ev.cfg.Tur == "kale" || ev.zindan != nil || ev.kule != nil {
		return // kendi mesajını yazar
	}
	w.sendNews(p, fmt.Sprintf("%s'na geldin. Etkinlik %s'de başlıyor; bitince geldiğin yere döneceksin.",
		ev.cfg.Map.Ad, ev.inviteUntil.In(istanbul).Format("15:04:05")))
}

// pruneEvent, oyundan çıkan, ölüp şehre dönen ya da "Şehre dön" diyen katılımcıları etkinlikten çıkarır.
func (w *World) pruneEvent(ev *eventRun) {
	for id, e := range ev.joined {
		p := e.p
		inWorld := w.players[p.ID] == p
		if inWorld && w.data.MapAt(p.X, p.Z) == ev.cfg.Map {
			continue
		}
		delete(ev.joined, id)
		delete(ev.score, id)
		w.castleLeave(p, time.Now())
		p.event = nil
		w.setInst(&p.Entity, 0)
		ev.dirty = true
		if inWorld && ev.cfg.Tur == "kale" {
			w.sendNews(p, "Kale Savaşı'ndan çıktın. Etkinlikler → Kale Savaşı'ndan geri dönebilirsin.")
		} else if inWorld {
			w.sendEventStatus(p, ev, false)
			w.sendNews(p, ev.cfg.Ad+" etkinliğinden ayrıldın; ödül alamazsın.")
		}
	}
}

// ranking, katılımcıları puana göre sıralar.
func (ev *eventRun) ranking() []*eventEntry {
	list := make([]*eventEntry, 0, len(ev.joined))
	for _, e := range ev.joined {
		list = append(list, e)
	}
	sort.Slice(list, func(i, j int) bool {
		si, sj := ev.score[list[i].p.char.ID], ev.score[list[j].p.char.ID]
		if si != sj {
			return si > sj
		}
		return list[i].order < list[j].order
	})
	return list
}

// finishEvent, ödülleri verir, herkesi geldiği yere geri gönderir ve bir sonraki saati kurar.
func (w *World) finishEvent(ev *eventRun, now time.Time) {
	w.clearRules(ev)
	if ev.phase == evRunning {
		switch ev.cfg.Tur {
		case "sinir":
			w.finishBorder(ev, now)
		case "jungle":
			w.rewardJungle(ev)
		case "kale": // ödül endCastle'da verildi
		default:
			w.rewardEvent(ev)
		}
	}
	for id, e := range ev.joined {
		p := e.p
		delete(ev.joined, id)
		w.castleLeave(p, now)
		p.event = nil
		if w.players[p.ID] != p {
			w.setInst(&p.Entity, 0)
			continue
		}
		w.sendEventStatus(p, ev, false)
		w.sendBack(ev.cfg.Map, e)
	}
	clear(ev.score)
	w.clearJungle(ev)
	ev.phase = evIdle
	ev.warned = false
	ev.next = time.Time{}
	if ev.cfg.Enabled() {
		ev.next = nextEventTime(ev.cfg, now.Add(time.Minute))
	}
}

// sendBack: etkinlikten çıkan (p.event artık nil) oyuncuyu ana dünyaya ve geldiği yere gönderir.
func (w *World) sendBack(h *gamedata.Harita, e *eventEntry) {
	p := e.p
	w.setInst(&p.Entity, 0)
	if w.players[p.ID] != p || w.data.MapAt(p.X, p.Z) != h {
		return
	}
	w.collectEventChests(p, h)
	p.target = 0
	p.openChest = 0
	x, z := w.unstuck(e.backX, e.backZ)
	if h := w.data.MapAt(x, z); h == nil || w.data.IsEventMap(h) {
		x, z = w.data.Genel.Sehir.X, w.data.Genel.Sehir.Z
	}
	w.teleport(p, x, z)
	p.stateDirty = true
}

// collectEventChests: oyuncunun etkinlik haritasında açmadan kalan sandıkları. Etkinlik son canavarla birlikte biter ve
// oyuncu aynı anda gönderilir: son düşen sandığa yürümeye vakti olmazdı.
func (w *World) collectEventChests(p *Player, h *gamedata.Harita) {
	for _, c := range w.chests {
		if c.ownerChr != p.char.ID || w.data.MapAt(c.X, c.Z) != h {
			continue
		}
		if c.gold > 0 {
			p.gold += c.gold
			p.stateDirty = true
			w.sendSystem(p, fmt.Sprintf("Açmadığın sandık: +%s Gold", binlik(c.gold)))
		}
		if len(c.items) > 0 {
			w.giveOrDeliver(p, c.items, "Açmadığın sandık")
		}
		w.removeChest(c)
	}
}

// rewardEvent: sona kalan herkese "herkes" kutusu, puanı olan ilk sıralara "sira" kutuları; dalga etkinliğinde
// canavarlara vurmuş herkese temizlenen dalga sayısına göre "dalga" kutuları.
func (w *World) rewardEvent(ev *eventRun) {
	if ev.cfg.Tur == "dalga" {
		ev.countCleared()
	}
	var podium []string
	for i, e := range ev.ranking() {
		var items []gamedata.ItemCount
		if ev.cfg.Odul.Herkes != "" {
			items = append(items, gamedata.ItemCount{Item: ev.cfg.Odul.Herkes, Count: 1})
		}
		sc := ev.score[e.p.char.ID]
		if i < len(ev.cfg.Odul.Sira) && sc > 0 {
			items = append(items, gamedata.ItemCount{Item: ev.cfg.Odul.Sira[i], Count: 1})
		}
		for _, o := range ev.cfg.Odul.Dalga {
			if sc > 0 && ev.cleared >= o.Temiz {
				items = addItem(items, o.Kutu)
			}
		}
		if i < 3 && sc > 0 {
			podium = append(podium, fmt.Sprintf("%d. %s (%s)", i+1, e.p.Name, ev.scoreText(sc)))
		}
		if len(items) > 0 {
			w.giveOrDeliver(e.p, items, ev.cfg.Ad+" ödülü")
		}
	}
	if len(podium) > 0 {
		w.eventAnnounce(ev, ev.cfg.Ad+" birincileri: "+strings.Join(podium, ", "))
	}
}

// addItem: listede varsa sayısını artırır, yoksa ekler (aynı kutu iki satır yazılmasın).
func addItem(items []gamedata.ItemCount, kod string) []gamedata.ItemCount {
	for i := range items {
		if items[i].Item == kod {
			items[i].Count++
			return items
		}
	}
	return append(items, gamedata.ItemCount{Item: kod, Count: 1})
}

func (ev *eventRun) scoreText(sc int64) string {
	if ev.cfg.Tur == "hazine" {
		return fmt.Sprintf("%d sandık", sc)
	}
	return fmt.Sprintf("%d hasar", sc)
}

// giveOrDeliver, eşyaları çantaya koyar; sığmazsa bir sonraki girişte verilmek üzere teslimat kutusuna yazar.
func (w *World) giveOrDeliver(p *Player, items []gamedata.ItemCount, reason string) {
	if p.inv.Space(w.data, items) {
		for _, ic := range items {
			p.inv.Add(w.data, ic.Item, ic.Count)
		}
		p.invDirty = true
		w.sendSystem(p, reason+": "+describeReward(w.data, 0, items))
		return
	}
	op := &store.MarketOp{}
	for _, ic := range items {
		op.Deliveries = append(op.Deliveries, store.Delivery{CharacterID: p.char.ID, ItemID: ic.Item, Count: ic.Count, Reason: reason})
	}
	w.saver.Market(op)
	w.sendSystem(p, reason+" çantana sığmadı; bir sonraki girişinde verilecek.")
}

func (w *World) sendEventStatus(p *Player, ev *eventRun, active bool) {
	if p.conn == nil {
		return
	}
	st := &pb.EventStatus{EventId: ev.cfg.Kod, Name: ev.cfg.Ad, Active: active, EndsMs: ev.endAt.UnixMilli(),
		Players: int32(len(ev.joined))}
	if active {
		st.Info = w.eventInfo(p, ev)
	}
	p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_EventStatus{EventStatus: st}})
}

// eventInfo, şeritte görünen kısa bilgi: dalga / sandık sayısı ve oyuncunun sırası.
func (w *World) eventInfo(p *Player, ev *eventRun) string {
	if ev.cfg.Tur == "sinir" {
		return w.borderInfo(p, ev)
	}
	if ev.cfg.Tur == "kale" {
		return "" // göstergesi ayrı (CastleState)
	}
	if ev.zindan != nil {
		return w.zindanInfo(ev.zindan, time.Now())
	}
	if ev.cfg.Tur == "jungle" && ev.phase == evRunning {
		return w.jungleInfo(p, ev)
	}
	if ev.phase == evInvite {
		return "Başlamasına " + fmt.Sprint(int(time.Until(ev.inviteUntil).Seconds())+1) + " sn"
	}
	rank := 0
	for i, e := range ev.ranking() {
		if e.p == p {
			rank = i + 1
		}
	}
	sc := ev.score[p.char.ID]
	if ev.cfg.Tur == "hazine" {
		return fmt.Sprintf("Sandığın %d · Sıran %d", sc, rank)
	}
	s := fmt.Sprintf("Dalga %d/%d · Temizlenen %d · Hasarın %d", ev.wave, len(ev.cfg.Waves), ev.cleared, sc)
	for _, o := range ev.cfg.Odul.Dalga {
		if ev.cleared < o.Temiz {
			return s + fmt.Sprintf(" · %d dalgada %s", o.Temiz, w.data.Items[o.Kutu].Ad)
		}
	}
	return s
}

// ---------------- Kurallar ----------------

func (w *World) startRules(ev *eventRun, now time.Time) {
	switch ev.cfg.Tur {
	case "dalga":
		w.nextWave(ev, now)
	case "hazine":
		for range ev.cfg.Hazine.Adet {
			w.spawnTreasure(ev)
		}
	case "jungle":
		w.startJungle(ev)
	}
}

// runRules saniyede bir; etkinlik erken bittiyse true.
func (w *World) runRules(ev *eventRun, now time.Time) bool {
	switch ev.cfg.Tur {
	case "sinir":
		w.runBorder(ev, now)
		return false
	case "jungle":
		return w.runJungle(ev, now)
	}
	if ev.cfg.Tur != "dalga" {
		return false
	}
	alive := ev.countCleared()
	timeUp := now.Sub(ev.waveAt) >= time.Duration(ev.cfg.DalgaSuresiSn)*time.Second
	switch {
	case ev.wave < len(ev.cfg.Waves) && (alive == 0 || timeUp):
		w.nextWave(ev, now)
	case ev.wave >= len(ev.cfg.Waves) && alive == 0:
		w.pruneEvent(ev)
		w.eventAnnounce(ev, fmt.Sprintf("%s: bütün dalgalar temizlendi! Tebrikler kahramanlar.", ev.cfg.Ad))
		w.finishEvent(ev, now)
		return true
	}
	return false
}

// countCleared: yaşayan dalga canavarlarını ve bütün canavarları ölmüş dalgaları sayar. Süresi dolunca sonraki dalga
// eskisi bitmeden gelir; geride kalan bir canavar yalnız kendi dalgasını eksik bırakır.
func (ev *eventRun) countCleared() (alive int) {
	open := map[int]bool{}
	for _, m := range ev.monsters {
		if !m.Dead {
			alive++
			open[m.wave] = true
		}
	}
	if n := ev.wave - len(open); n != ev.cleared {
		ev.cleared, ev.dirty = n, true
	}
	return
}

func (w *World) nextWave(ev *eventRun, now time.Time) {
	ev.wave++
	ev.waveAt = now
	ev.dirty = true
	cx, cz := ev.cfg.Map.Entry()
	up := ev.waveLevelUp()
	for _, mc := range ev.cfg.Waves[ev.wave-1] {
		def := w.data.Monsters[mc.Monster]
		for range mc.Count {
			m := w.spawnEventMonster(ev, def, cx, cz, ev.cfg.DogmaYaricap, now)
			m.wave = ev.wave
			m.levelUp(up, w.data.Genel.Dovus.CanavarCeviklik)
		}
	}
	for _, e := range ev.joined {
		w.sendNews(e.p, fmt.Sprintf("%d. dalga geliyor!", ev.wave))
	}
}

// waveLevelUp: dalga canavarlarının kaç seviye güçleneceği: katılanların ortalama seviyesi − seviye_taban.
func (ev *eventRun) waveLevelUp() int32 {
	if ev.cfg.SeviyeTaban <= 0 || len(ev.joined) == 0 {
		return 0
	}
	var sum int32
	for _, e := range ev.joined {
		sum += e.p.Level
	}
	return max(0, sum/int32(len(ev.joined))-ev.cfg.SeviyeTaban)
}

// levelUp: canavarı n seviye büyütür. Eğriler icerik_uret.py → base ile aynı: elit ve boss kendi katını korur.
func (m *Monster) levelUp(n int32, dexPerLevel float64) {
	if n <= 0 {
		return
	}
	from, to := float64(m.Level), float64(m.Level+n)
	ratio := func(a, b, c float64) float64 { return (a*to*to + b*to + c) / (a*from*from + b*from + c) }
	m.Level += n
	m.MaxHP = int32(math.Round(float64(m.MaxHP) * ratio(2.5, 10, 40)))
	m.HP = m.MaxHP
	m.atk = int32(math.Round(float64(m.atk) * ratio(0, 4.6, 3)))
	m.armor = int32(math.Round(float64(m.armor) * to / from))
	m.dex = int32(math.Round(to * dexPerLevel))
	m.xp = int64(math.Round(float64(m.xp) * ratio(0.9, 8, 20)))
	m.goldMul *= ratio(0.1, 1.5, 3)
}

// eventKill: etkinlik canavarı öldü; ona vuranların hasarı puana eklenir. winner: ödülü hak eden oyuncu (yoksa nil).
func (w *World) eventKill(m *Monster, winner *Player) {
	ev := m.event
	if ev.cfg.Tur == "jungle" {
		w.jungleKill(ev, m, winner)
	}
	for id, dmg := range m.dmg {
		if p := w.players[id]; p != nil && p.event == ev {
			ev.score[p.char.ID] += dmg
		}
	}
	ev.dirty = true
}

func (w *World) spawnTreasure(ev *eventRun) {
	cx, cz := ev.cfg.Map.Entry()
	x, z := w.randomPointAround(cx, cz, ev.cfg.Hazine.Yaricap, nil, nil)
	w.nextID++
	e := &Entity{ID: w.nextID, Kind: KindNPC, Name: "Hazine Sandığı", TypeID: treasureTypeID,
		X: x, Z: z, HP: 1, MaxHP: 1, Level: 1, cell: -1}
	w.npcs[e.ID] = e
	w.grid.Add(e)
	ev.chests = append(ev.chests, e)
}

// checkTreasure, oyuncu bir hazine sandığının üstüne yürüdüyse toplar.
func (w *World) checkTreasure(p *Player) {
	ev := p.event
	if ev == nil || ev.phase != evRunning || ev.cfg.Tur != "hazine" || p.Dead {
		return
	}
	for i, c := range ev.chests {
		if !within(p.X, p.Z, c.X, c.Z, treasureTrigger) {
			continue
		}
		w.removeNPC(c)
		ev.chests = append(ev.chests[:i], ev.chests[i+1:]...)
		ev.score[p.char.ID]++
		ev.dirty = true
		w.sendSystem(p, fmt.Sprintf("Hazine sandığı topladın! (%d)", ev.score[p.char.ID]))
		w.spawnTreasure(ev)
		return
	}
}

func (w *World) removeNPC(e *Entity) {
	delete(w.npcs, e.ID)
	w.grid.Remove(e)
}

// clearRules, etkinlik bitince canavarları ve sandıkları kaldırır.
func (w *World) clearRules(ev *eventRun) {
	for _, m := range ev.monsters {
		if m.inGrid {
			w.grid.Remove(&m.Entity)
			m.inGrid = false
		}
		delete(w.monsters, m.ID)
	}
	ev.monsters = nil
	for _, c := range ev.chests {
		w.removeNPC(c)
	}
	ev.chests = nil
}

// spawnEventMonster: etkinlik canavarı doğurur (yeniden doğmaz, etkinlik bitince silinir).
func (w *World) spawnEventMonster(ev *eventRun, def *gamedata.Monster, cx, cz, r float32, now time.Time) *Monster {
	m := w.newEventMonster(ev, def, cx, cz, r, 0)
	w.respawnMonster(m, now)
	return m
}

// newEventMonster: etkinlik canavarını inst örneğinde kurar; doğması için respawnMonster çağrılmalı.
func (w *World) newEventMonster(ev *eventRun, def *gamedata.Monster, cx, cz, r float32, inst int32) *Monster {
	area := &gamedata.Area{Canavar: def.Kod, X: cx, Z: cz, Yaricap: r, Adet: 1}
	w.nextID++
	m := &Monster{Entity: Entity{ID: w.nextID, Kind: KindMonster, Name: def.Ad, TypeID: def.Kod, cell: -1, inst: inst},
		def: def, area: area, dmg: map[uint32]int64{}, event: ev}
	w.monsters[m.ID] = m
	ev.monsters = append(ev.monsters, m)
	return m
}
