package game

// Süreli zindan: Unutulmuş Mahzen (Yavuz isteği 25.12.2026; veri: zindan.yaml → gamedata.Zindan).
//
// 1–4 kişi, günün her saatinde Etkinlikler penceresinden girer. Partide yalnız lider başlatır; üyelere etkinlik daveti
// (EventInvite, event_id "zindan") gider. Partisi olmayan tek başına girer, kiralık parti üyeleri varsa onlar da gelir
// (kiralik.go). Her grup haritanın ayrı bir örneğinde oynar (Entity.inst, Jungle odaları gibi) ve kendi eventRun'ı vardır:
// Player.event dolu olduğu için takas, düello, öbür etkinlik davetleri ve ışınlanma kuralları etkinliktekiyle aynıdır.
//
// Akış: davet → hazırlık → odalar sırayla (kapı açılınca yaratıkları doğar, hepsi ölünce sonraki kapı açılır) → boss →
// ödül, toplanma süresi, geldiği yere dönüş. Süre dolarsa ödülsüz biter.

import (
	"fmt"
	"math"
	"strings"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

const (
	zindanEventID    = "zindan"
	zindanGateTypeID = "zindan_kapi"
	zindanPack       = 4 // odadaki yaratıklar bu kadarlık gruplar hâlinde durur
)

// ZindanProgress: karakterin zindan kaydı (Progress içinde).
type ZindanProgress struct {
	Tarih string `json:"tarih"`            // Sayi'nın oyun günü
	Sayi  int    `json:"sayi"`             // o gün ödüllü bitiriş
	EnIyi int32  `json:"en_iyi,omitempty"` // en kısa bitirme süresi (sn)
}

// zindanRun: bir grubun zindanı.
type zindanRun struct {
	ev      *eventRun
	inst    int32
	leader  int64          // başlatan (karakter id)
	pending map[int64]bool // daveti bekleyen parti üyeleri
	solo    bool           // partisiz girildi: kiralık üyeler gelebilir
	level   int32          // yaratıkların seviyesi
	canMul  float64        // yaratık canı çarpanı (grubun büyüklüğü ve seviyesi)
	atkMul  float64        // yaratık saldırısı çarpanı (grubun seviyesi)
	opened  int            // açılan kapı sayısı; oyuncular Odalar[opened]'a kadar girebilir
	gates   []*Entity      // açılınca nil
	mobs    []*Monster     // son açılan odanınkiler
	boss    *Monster
	called  int       // boss'un çağırdığı dalga
	started time.Time // ilk kapının açıldığı an
	won     bool
	closed  bool
}

func (w *World) zindanOf(p *Player) *zindanRun {
	if p == nil || p.event == nil {
		return nil
	}
	return p.event.zindan
}

// ---------------- Başlatma ----------------

// zindanEngel: oyuncu şu an zindana giremiyorsa nedeni.
func (w *World) zindanEngel(p *Player, now time.Time) string {
	c := w.data.Zindan
	switch {
	case c == nil:
		return "Zindan şu an kapalı."
	case p.Level < c.MinSeviye:
		return fmt.Sprintf("%s için en az %d. seviye olmalısın.", c.Ad, c.MinSeviye)
	case w.zindanOf(p) != nil:
		return "Zaten zindandasın."
	case p.Dead:
		return "Ölüyken zindana girilmez."
	case p.duel != nil || p.event != nil || p.castle != nil || p.inst != 0:
		return "Etkinlikteyken, kuledeyken ya da düelloda zindana girilmez."
	case p.loading(now):
		return "Harita yükleniyor."
	case now.Sub(p.lastCombat) < recallCombat:
		return "Dövüşteyken zindana girilmez."
	}
	h := w.data.MapAt(p.X, p.Z)
	if h != nil && (h.PvP || w.data.IsEventMap(h)) {
		return "PvP haritasından zindana girilmez."
	}
	return ""
}

// zindanBaslatEngel: oyuncu grubunu şu an zindana sokamıyorsa nedeni.
func (w *World) zindanBaslatEngel(p *Player, now time.Time) string {
	if why := w.zindanEngel(p, now); why != "" {
		return why
	}
	pt := w.partyOf(p)
	switch {
	case pt == nil:
		return ""
	case pt.leader != p.char.ID:
		return "Zindanı parti lideri başlatır."
	case len(pt.members) > w.data.Zindan.EnFazlaKisi:
		return fmt.Sprintf("Zindana en fazla %d kişilik parti girer (partin %d kişi).", w.data.Zindan.EnFazlaKisi, len(pt.members))
	}
	return ""
}

func (w *World) handleDungeonEnter(p *Player) {
	now := time.Now()
	if why := w.zindanBaslatEngel(p, now); why != "" {
		w.sendSystem(p, why)
		w.sendDungeonInfo(p)
		return
	}
	c := w.data.Zindan
	w.nextInst++
	if w.nextInst <= 0 {
		w.nextInst = 1
	}
	pt := w.partyOf(p)
	z := &zindanRun{inst: w.nextInst, leader: p.char.ID, pending: map[int64]bool{}, solo: pt == nil}
	z.ev = &eventRun{cfg: c.Event, phase: evInvite, joined: map[int64]*eventEntry{}, score: map[int64]int64{}, zindan: z}
	z.ev.inviteUntil = now.Add(time.Duration(c.HazirlikSn) * time.Second)
	h := c.Map
	w.grid.AddLayer(z.inst, h.OffX, 0, h.OffX+h.Size, h.Size)
	for _, k := range c.Kapilar {
		w.nextID++
		// HP: kapının eni (m); istemci kapıyı bu genişlikte çizer (Jungle kapısı gibi).
		e := &Entity{ID: w.nextID, Kind: KindNPC, Name: "Mahzen Kapısı", TypeID: zindanGateTypeID, X: h.OffX + k.X, Z: k.Z,
			HP: int32(k.En), MaxHP: int32(k.En), Level: 1, cell: -1, inst: z.inst}
		w.npcs[e.ID] = e
		w.grid.Add(e)
		z.gates = append(z.gates, e)
	}
	w.zindanlar = append(w.zindanlar, z)
	if pt != nil {
		until := now.Add(time.Duration(c.DavetSn) * time.Second)
		inv := &pb.EventInvite{EventId: zindanEventID, Name: c.Ad, MapName: h.Ad, DurationMin: int32(c.SureDk),
			Description: fmt.Sprintf("%s partiyi zindana çağırıyor.", p.Name), AcceptUntilMs: until.UnixMilli()}
		for _, id := range pt.members {
			m := w.byChar[id]
			if m == nil || m == p || m.conn == nil {
				continue
			}
			if why := w.zindanEngel(m, now); why != "" {
				w.sendSystem(p, fmt.Sprintf("%s zindana gelemiyor.", m.Name))
				w.sendSystem(m, fmt.Sprintf("Partin zindana giriyor, sen katılamıyorsun: %s", why))
				continue
			}
			z.pending[id] = true
			m.conn.Send(&pb.Envelope{Payload: &pb.Envelope_EventInvite{EventInvite: inv}})
		}
		if len(z.pending) > 0 {
			z.ev.inviteUntil = until
		}
	}
	z.ev.endAt = z.ev.inviteUntil.Add(time.Duration(c.SureDk) * time.Minute)
	w.zindanKatil(p, z)
	w.log.Info("zindan açıldı", "oyuncu", p.Name, "seviye", p.Level, "davet", len(z.pending), "tek", z.solo)
}

// zindanKatil: oyuncuyu zindanın girişine ışınlar.
func (w *World) zindanKatil(p *Player, z *zindanRun) {
	x, zz := z.ev.cfg.Map.Entry()
	w.setInst(&p.Entity, z.inst)
	p.Yaw = 0 // ilk kapıya baksın (istemci kamerayı arkasına alır)
	w.enterEvent(p, z.ev, x, zz)
	w.sendNews(p, fmt.Sprintf("%s: %d oda, %d dakika. Bir odanın bütün yaratıkları ölünce sonraki kapı açılır. Ölürsen girişte dirilirsin, süre durmaz.",
		z.ev.cfg.Ad, len(w.data.Zindan.Odalar), w.data.Zindan.SureDk))
}

// zindanDavetYaniti: parti üyesi zindan davetine yanıt verdi.
func (w *World) zindanDavetYaniti(p *Player, accept bool) {
	for _, z := range w.zindanlar {
		if !z.pending[p.char.ID] || z.ev.phase != evInvite {
			continue
		}
		delete(z.pending, p.char.ID)
		z.ev.dirty = true
		if !accept {
			w.zindanSoyle(z, p.Name+" zindana gelmiyor.")
			return
		}
		if why := w.zindanEngel(p, time.Now()); why != "" {
			w.sendSystem(p, why)
			return
		}
		if l := w.byChar[z.leader]; l == nil || w.partyOf(l) == nil || w.partyOf(l) != w.partyOf(p) {
			w.sendSystem(p, "Artık o partide değilsin.")
			return
		}
		w.zindanKatil(p, z)
		w.zindanSoyle(z, p.Name+" zindana girdi.")
		return
	}
	if accept {
		w.sendSystem(p, "Zindan davetinin süresi doldu.")
	}
}

func (w *World) handleDungeonLeave(p *Player) {
	z := w.zindanOf(p)
	if z == nil {
		return
	}
	if p.Dead {
		w.sendSystem(p, "Önce diril, sonra zindandan çıkabilirsin.")
		return
	}
	e := z.ev.joined[p.char.ID]
	w.zindanCikar(z, e)
	if !z.won {
		w.sendNews(p, z.ev.cfg.Ad+"'nden ayrıldın; ödül alamazsın.")
	}
	w.sendDungeonInfo(p)
}

// zindanCikar: katılımcıyı zindandan çıkarıp geldiği yere gönderir (kiralık üyeleri updateHires getirir).
func (w *World) zindanCikar(z *zindanRun, e *eventEntry) {
	if e == nil {
		return
	}
	p := e.p
	delete(z.ev.joined, p.char.ID)
	delete(z.ev.score, p.char.ID)
	z.ev.dirty = true
	p.event = nil
	if w.players[p.ID] == p {
		w.sendEventStatus(p, z.ev, false)
	}
	w.sendBack(z.ev.cfg.Map, e)
}

// ---------------- Akış ----------------

// updateZindan saniyede bir.
func (w *World) updateZindan(now time.Time) {
	kept := w.zindanlar[:0]
	for _, z := range w.zindanlar {
		w.updateZindanOf(z, now)
		if !z.closed {
			kept = append(kept, z)
		}
	}
	clear(w.zindanlar[len(kept):])
	w.zindanlar = kept
}

func (w *World) updateZindanOf(z *zindanRun, now time.Time) {
	ev, c := z.ev, w.data.Zindan
	w.pruneEvent(ev)
	if len(ev.joined) == 0 {
		w.zindanKapat(z)
		return
	}
	switch {
	case ev.phase == evInvite:
		for id := range z.pending {
			if m := w.byChar[id]; m == nil || m.conn == nil {
				delete(z.pending, id)
			}
		}
		// Herkes yanıt verince davet süresinin kalanı beklenmez.
		if soon := now.Add(time.Duration(c.HazirlikSn) * time.Second); len(z.pending) == 0 && ev.inviteUntil.After(soon) {
			ev.inviteUntil, ev.dirty = soon, true
		}
		if !now.Before(ev.inviteUntil) {
			w.zindanBasla(z, now)
		}
		ev.dirty = true // geri sayım şeritte
	case z.won:
		if !now.Before(ev.endAt) {
			w.zindanBitir(z)
			return
		}
	case !now.Before(ev.endAt):
		w.zindanDuyur(z, "Süre doldu! Mahzen kapanıyor.", 6)
		w.log.Info("zindan süresi doldu", "acilan_oda", z.opened, "kisi", len(ev.joined), "seviye", z.level)
		w.zindanBitir(z)
		return
	default:
		w.zindanIlerle(z, now)
	}
	if ev.dirty {
		ev.dirty = false
		for _, e := range ev.joined {
			w.sendEventStatus(e.p, ev, true)
		}
	}
}

// zindanBasla: grubun seviyesi ve büyüklüğü belli oldu; süre başlar, ilk kapı açılır.
func (w *World) zindanBasla(z *zindanRun, now time.Time) {
	ev, c := z.ev, w.data.Zindan
	z.pending = nil
	ev.phase = evRunning
	z.started = now
	ev.endAt = now.Add(time.Duration(c.SureDk) * time.Minute)
	var sum int32
	bots := 0
	for _, e := range ev.joined {
		sum += e.p.Level
		if z.solo && e.p.progress != nil {
			bots = len(e.p.progress.Kiralik) // beklemedekiler de: içeride çağrılabilirler
		}
	}
	z.level = max(c.MinSeviye, sum/int32(len(ev.joined)))
	z.canMul, z.atkMul = c.Pay(z.level)
	z.canMul *= 1 + c.KisiCan*float64(len(ev.joined)-1) + c.BotCan*float64(bots)
	w.log.Info("zindan başladı", "kisi", len(ev.joined), "bot", bots, "seviye", z.level, "can", fmt.Sprintf("%.2f", z.canMul))
	w.zindanKapiAc(z, now)
}

// zindanKapiAc: sıradaki kapıyı kaldırır ve açılan odanın yaratıklarını (son odada boss'u) doğurur.
func (w *World) zindanKapiAc(z *zindanRun, now time.Time) {
	c := w.data.Zindan
	if z.opened >= len(z.gates) {
		return
	}
	if g := z.gates[z.opened]; g != nil {
		w.removeNPC(g)
		z.gates[z.opened] = nil
	}
	z.opened++
	z.ev.dirty = true
	o := &c.Odalar[z.opened]
	z.mobs = nil
	if z.opened == len(c.Odalar)-1 {
		z.boss = w.zindanDogur(z, c.BossDef, c.BossYeri[0], c.BossYeri[1], 1, now)
		w.zindanDuyur(z, fmt.Sprintf("%s açıldı. %s uyandı!", o.Ad, c.BossDef.Ad), 5)
		return
	}
	var defs []*gamedata.Monster
	left := make([]int, len(o.Mobs))
	for i, mc := range o.Mobs {
		left[i] = mc.Count
	}
	for more := true; more; { // türler gruplara karışık dağılsın
		more = false
		for i, mc := range o.Mobs {
			if left[i] > 0 {
				defs = append(defs, w.data.Monsters[mc.Monster])
				left[i]--
				more = true
			}
		}
	}
	packs := (len(defs) + zindanPack - 1) / zindanPack
	a := o.Alan
	for i, def := range defs {
		k := i % packs
		side := float32(k%2*2 - 1)
		x := (a[0]+a[2])/2 + side*(a[2]-a[0])*0.2
		zz := a[1] + 12 + (a[3]-a[1]-20)*(float32(k)+0.5)/float32(packs)
		z.mobs = append(z.mobs, w.zindanDogur(z, def, x, zz, 5, now))
	}
	w.zindanDuyur(z, fmt.Sprintf("%s açıldı! (%d/%d)", o.Ad, z.opened, len(c.Odalar)-1), 4)
}

// zindanDogur: yaratığı grubun seviyesinde ve canıyla doğurur ((x, zz) haritanın kendi koordinatı).
func (w *World) zindanDogur(z *zindanRun, def *gamedata.Monster, x, zz, r float32, now time.Time) *Monster {
	m := w.newEventMonster(z.ev, def, z.ev.cfg.Map.OffX+x, zz, r, z.inst)
	w.respawnMonster(m, now)
	m.levelUp(z.level-m.Level, w.data.Genel.Dovus.CanavarCeviklik)
	m.MaxHP = int32(math.Round(float64(m.MaxHP) * z.canMul))
	m.HP = m.MaxHP
	m.atk = int32(math.Round(float64(m.atk) * z.atkMul))
	return m
}

// zindanIlerle: oda temizlendiyse kapı açılır; boss yardımcı çağırır; boss öldüyse ödül.
func (w *World) zindanIlerle(z *zindanRun, now time.Time) {
	c := w.data.Zindan
	if z.boss == nil {
		if allDead(z.mobs) {
			w.zindanKapiAc(z, now)
		}
		return
	}
	if z.boss.Dead {
		w.zindanKazan(z, now)
		return
	}
	for z.called < len(c.Cagri) && float64(z.boss.HP) < float64(z.boss.MaxHP)*c.Cagri[z.called].Can {
		for _, mc := range c.Cagri[z.called].Mobs {
			for range mc.Count {
				m := w.zindanDogur(z, w.data.Monsters[mc.Monster], z.boss.X-z.ev.cfg.Map.OffX, z.boss.Z, 7, now)
				if t := w.players[z.boss.target]; t != nil {
					m.state, m.target = mChase, t.ID // mezardan kalkar kalkmaz saldırır
				}
			}
		}
		z.called++
		w.zindanDuyur(z, z.boss.Name+" ölüleri çağırıyor!", 3)
	}
}

// zindanKazan: boss öldü; ödüller verilir, toplanma süresi başlar.
func (w *World) zindanKazan(z *zindanRun, now time.Time) {
	ev, c := z.ev, w.data.Zindan
	z.won = true
	sec := int32(now.Sub(z.started).Seconds())
	fast := now.Sub(z.started) <= time.Duration(c.HizliDk)*time.Minute
	for _, m := range ev.monsters { // çağrılanlar boss'la birlikte çöker
		if !m.Dead {
			w.zindanSil(m)
		}
	}
	sure := fmt.Sprintf("%d:%02d", sec/60, sec%60)
	w.log.Info("zindan bitti", "sure", sure, "kisi", len(ev.joined), "seviye", z.level, "tek", z.solo)
	for _, e := range ev.joined {
		pr := w.zindanProgress(e.p, now)
		if pr.EnIyi == 0 || sec < pr.EnIyi {
			pr.EnIyi = sec
		}
		e.p.basarimSay(gamedata.OlcuZindan, 1)
		w.hedefSay(e.p, gamedata.HedefZindan, 1)
		if pr.Sayi >= c.GunlukOdul {
			w.sendNews(e.p, fmt.Sprintf("Zindan %s'de bitti. Bugünkü ödül hakkın dolduğu için kutu çıkmadı.", sure))
			continue
		}
		pr.Sayi++
		items := append([]gamedata.ItemCount(nil), c.Items...)
		if fast {
			items = append(items, c.FastItems...)
		}
		for _, it := range w.zindanGanimet(e.p) {
			items = append(items, gamedata.ItemCount{Item: it.Kod, Count: 1})
			w.announceItem(fmt.Sprintf("%s, %s'de özel eşya buldu: %s!", e.p.Name, c.Ad, it.Ad), it.Kod)
			w.log.Info("zindan eşyası", "oyuncu", e.p.Name, "esya", it.Kod)
		}
		w.giveOrDeliver(e.p, items, c.Ad+" ödülü")
		w.saveAsync(e.p) // hak ile ödül birlikte yazılsın
	}
	text := fmt.Sprintf("%s yenildi! Süre %s", z.boss.Name, sure)
	if fast {
		text += ", hızlı bitirme ödülü kazandın"
	}
	w.zindanDuyur(z, text+".", 7)
	w.zindanSoyle(z, fmt.Sprintf("%d sn sonra geldiğin yere döneceksin; sandıkları topla.", c.ToplanmaSn))
	ev.endAt = now.Add(time.Duration(c.ToplanmaSn) * time.Second)
	ev.dirty = true
}

// zindanGanimet: ödüllü bitirişte çıkan zindana özel eşyalar (çoğu zaman hiç). Silah oyuncunun sınıfından ve elindeki
// silahın türünden (yaylı Çevik'e yay) seçilir.
func (w *World) zindanGanimet(p *Player) []*gamedata.Item {
	g := &w.data.Zindan.Ganimet
	var out []*gamedata.Item
	if w.rng.Float64()*100 < g.SilahSans {
		yay := w.activeWeapon(p).IsBow()
		for _, kod := range g.Silahlar {
			if it := w.data.Items[kod]; it.AllowedFor(p.Class) && (p.Class != pb.CharacterClass_CLASS_ROGUE || it.IsBow() == yay) {
				out = append(out, it)
				break
			}
		}
	}
	if w.rng.Float64()*100 < g.TakiSans {
		out = append(out, w.data.Items[g.Takilar[w.rng.IntN(len(g.Takilar))]])
	}
	if w.rng.Float64()*100 < g.KolyeSans {
		out = append(out, w.data.Items[g.Kolye])
	}
	return out
}

func zindanAdi(d *gamedata.Data) string {
	if d.Zindan == nil {
		return "Zindan"
	}
	return d.Zindan.Ad
}

// zindanBitir: kalan herkesi geri gönderir ve zindanı kapatır.
func (w *World) zindanBitir(z *zindanRun) {
	for _, e := range z.ev.joined {
		w.zindanCikar(z, e)
	}
	w.zindanKapat(z)
}

func (w *World) zindanSil(m *Monster) {
	if m.inGrid {
		w.grid.Remove(&m.Entity)
		m.inGrid = false
	}
	delete(w.monsters, m.ID)
}

// zindanKapat: örneği kaldırır. İçinde katılımcı kalmamış olmalı.
func (w *World) zindanKapat(z *zindanRun) {
	z.closed = true
	w.clearRules(z.ev)
	for i, g := range z.gates {
		if g != nil {
			w.removeNPC(g)
			z.gates[i] = nil
		}
	}
	for _, c := range w.chests {
		if c.inst == z.inst {
			w.removeChest(c)
		}
	}
	for _, p := range w.players { // kiralık üyeler henüz sahibinin yanına dönmediyse
		if p.inst == z.inst {
			w.setInst(&p.Entity, 0)
		}
	}
	w.grid.RemoveLayer(z.inst)
}

// ---------------- Kurallar ----------------

// zindanAllows: kapalı kapıdan geçilmez. Kiralık üye sahibinin zindanındadır. Zaten ötesindeyse (olmamalı) serbest.
func (w *World) zindanAllows(p *Player, nz float32) bool {
	z := w.zindanOf(hirer(p))
	if z == nil || z.opened >= len(z.gates) || p.inst != z.inst {
		return true
	}
	sinir := w.data.Zindan.Kapilar[z.opened].Z - 0.8
	return nz <= sinir || p.Z > sinir
}

// zindanKapilariGor: zindandaki oyuncu kapalı kapıları uzaktan da görür. Böylece istemcide kapının kalkması yalnız
// açılması demektir: uzaklaşınca açılıyormuş gibi görünmez, odanın ucundan bakan da açılışı kaçırmaz.
func (w *World) zindanKapilariGor(p *Player, gor func(*Entity)) {
	z := w.zindanOf(p)
	if z == nil || p.inst != z.inst {
		return
	}
	for _, g := range z.gates {
		if g != nil && p.known[g.ID] != w.tick {
			gor(g)
		}
	}
}

// zindanDirilme: zindanda ölenin dirileceği yer (giriş salonu).
func (w *World) zindanDirilme(p *Player) (x, z float32, ok bool) {
	if w.zindanOf(p) == nil {
		return 0, 0, false
	}
	x, z = p.event.cfg.Map.Entry()
	return x, z, true
}

func (w *World) zindanProgress(p *Player, now time.Time) *ZindanProgress {
	if p.progress == nil {
		return &ZindanProgress{}
	}
	if p.progress.Zindan == nil {
		p.progress.Zindan = &ZindanProgress{}
	}
	pr := p.progress.Zindan
	if day := w.gameDay(now); pr.Tarih != day {
		pr.Tarih, pr.Sayi = day, 0
	}
	return pr
}

// ---------------- Mesajlar ----------------

func (w *World) zindanSoyle(z *zindanRun, text string) {
	for _, e := range z.ev.joined {
		w.sendNews(e.p, text)
	}
}

// zindanDuyur: grubun ekranında büyük yazı ve sohbet satırı.
func (w *World) zindanDuyur(z *zindanRun, text string, seconds int32) {
	env := &pb.Envelope{Payload: &pb.Envelope_EventNotice{EventNotice: &pb.EventNotice{Text: text, Seconds: seconds}}}
	for _, e := range z.ev.joined {
		if e.p.conn != nil {
			e.p.conn.Send(env)
		}
	}
	w.zindanSoyle(z, text)
}

// zindanInfo: etkinlik şeridindeki kısa durum.
func (w *World) zindanInfo(z *zindanRun, now time.Time) string {
	c := w.data.Zindan
	switch {
	case z.ev.phase == evInvite:
		left := int(math.Ceil(max(z.ev.inviteUntil.Sub(now).Seconds(), 0)))
		if len(z.pending) > 0 {
			return fmt.Sprintf("Partin bekleniyor · %d sn", left)
		}
		return fmt.Sprintf("Kapı %d sn sonra açılıyor", left)
	case z.won:
		return "Mahzen temizlendi · sandıkları topla"
	case z.boss != nil:
		pct := int(math.Ceil(float64(z.boss.HP) * 100 / float64(max(z.boss.MaxHP, 1))))
		return fmt.Sprintf("%s · %s %%%d", c.Odalar[z.opened].Ad, z.boss.Name, pct)
	}
	alive := 0
	for _, m := range z.mobs {
		if !m.Dead {
			alive++
		}
	}
	return fmt.Sprintf("Oda %d/%d: %s · Kalan %d", z.opened, len(c.Odalar)-1, c.Odalar[z.opened].Ad, alive)
}

func (w *World) sendDungeonInfo(p *Player) {
	c := w.data.Zindan
	if p.conn == nil || c == nil {
		return
	}
	now := time.Now()
	pr := w.zindanProgress(p, now)
	info := &pb.DungeonInfo{RewardsLeft: int32(max(0, c.GunlukOdul-pr.Sayi)), BestSeconds: pr.EnIyi, Players: 1,
		Inside: w.zindanOf(p) != nil}
	if !info.Inside {
		info.Blocked = w.zindanBaslatEngel(p, now)
	}
	if pt := w.partyOf(p); pt != nil {
		info.Players = int32(len(pt.members))
	} else if p.progress != nil {
		for _, h := range p.progress.Kiralik {
			if !h.Bekle && now.UnixMilli() < h.Bitis {
				info.Hired++
			}
		}
	}
	p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_DungeonInfo{DungeonInfo: info}})
}

// dungeonDefMsg: zindanın yerleşimi (GameData); zindan kapalıysa nil.
func (w *World) dungeonDefMsg() *pb.DungeonDef {
	c := w.data.Zindan
	if c == nil {
		return nil
	}
	alan := func(ad string, a [4]float32) *pb.DungeonArea {
		return &pb.DungeonArea{Name: ad, MinX: a[0], MinZ: a[1], MaxX: a[2], MaxZ: a[3]}
	}
	odul := func(list []gamedata.ItemCount) []string {
		var out []string
		for _, ic := range list {
			out = append(out, fmt.Sprintf("%s x%d", ic.Item, ic.Count))
		}
		return out
	}
	d := &pb.DungeonDef{MapId: c.Map.ID, Name: c.Ad, Description: strings.TrimSpace(c.Aciklama), MinLevel: c.MinSeviye,
		MaxPlayers: int32(c.EnFazlaKisi), Minutes: int32(c.SureDk), FastMinutes: int32(c.HizliDk),
		DailyRewards: int32(c.GunlukOdul), RewardItems: odul(c.Items), FastRewardItems: odul(c.FastItems), BossName: c.BossDef.Ad,
		WeaponChance: float32(c.Ganimet.SilahSans), AccessoryChance: float32(c.Ganimet.TakiSans), NecklaceChance: float32(c.Ganimet.KolyeSans)}
	for _, o := range c.Odalar {
		d.Rooms = append(d.Rooms, alan(o.Ad, o.Alan))
	}
	for _, k := range c.Koridorlar {
		d.Corridors = append(d.Corridors, alan("", k))
	}
	for _, k := range c.Dekor {
		d.Props = append(d.Props, &pb.DungeonProp{Kind: k.Tur, X: k.X, Z: k.Z, Yaw: k.Yon, Size: k.Boy})
	}
	return d
}

// zindanListEntry: Etkinlikler penceresindeki satır (saati yok, her an girilir).
func (w *World) zindanListEntry(p *Player) *pb.EventListEntry {
	c := w.data.Zindan
	if c == nil {
		return nil
	}
	e := &pb.EventListEntry{Id: zindanEventID, Name: c.Ad, Description: strings.TrimSpace(c.Aciklama), MapName: fmt.Sprintf("1-%d kişi", c.EnFazlaKisi),
		MinLevel: c.MinSeviye, Days: fmt.Sprintf("%d dakika", c.SureDk)}
	if z := w.zindanOf(p); z != nil {
		e.Joined, e.Running, e.Info = true, true, "Şu an içindesin"
	}
	return e
}

// gmZindan (/zindan): denemek için açık odayı temizler; boss odasındaysa boss'u ve yanındakileri öldürür.
func (w *World) gmZindan(p *Player) {
	z := w.zindanOf(p)
	if z == nil || z.opened == 0 {
		w.sendSystem(p, "Önce zindana girip ilk kapının açılmasını bekle.")
		return
	}
	now := time.Now()
	mobs := z.mobs
	if z.boss != nil {
		mobs = append([]*Monster{z.boss}, mobs...)
	}
	for _, m := range mobs {
		if !m.Dead {
			if m.state == mReturn {
				m.state = mChase // GM düşünce evine dönen boss da ölsün
			}
			w.damageMonster(m, p, m.HP, now)
		}
	}
}
