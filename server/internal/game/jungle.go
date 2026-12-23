package game

// Jungle etkinliği (Yavuz kurgusu 17.12.2026, çok odalı eşleştirme; veri: etkinlikler.yaml → tur: jungle).
// Günde iki kez (14.00 ve 01.00) davet min_seviye–jungle.en_fazla_seviye arasındaki her çevrimiçi oyuncuya gider.
// Kurulu partiler başvurmaz: herkes daveti tek tek kabul eder (başvuru sayısında sınır yok). Başvuru süresi
// bitince her ırkın başvuranları parti_boyu kişilik partilere bölünür (seviyeye göre sıralı, böylece bir
// partideki en yüksek ve en düşük seviye birbirine yakın olur). Oda sayısı az parti çıkaran ırkın parti
// sayısıdır; her odaya bir insan ve bir elf partisi girer, partiler seviye ortalaması en yakın olanla eşleşir.
// Artan oyuncular (partiye tamamlanamayan ya da karşılığı olmayan) bu tura giremez, ekranda mesaj görür ve bir
// sonraki Jungle'da partilere ilk onlar yerleştirilir.
//
// Her oda haritanın ayrı bir örneğidir (instance, Entity.inst; aoi.go): kendi koridorları, aşama yaratıkları,
// kapıları ve boss'u vardır; bir odadakiler başka odayı görmez, ona vuramaz. Her ırkın koridoru:
// kamp → 1. → 2. → 3. → 4. aşama → arena. Aşamalar arasında sarmaşık kapıları durur; bir aşamanın yaratıklarının
// hepsi ölmeden sonraki kapı açılmaz. Arenadaki boss'u (Jungle Fat Warrior) kesen parti o odanın kazananıdır
// ve o oda hemen biter (öbür odalar sürer). Harita PvP haritasıdır: ölen ırkının kampında dirilir. İlk 4 aşamanın
// yaratıklarından renkli Jungle taşları düşer (canavarlar.yaml); taşlar Hazinedar'da kırılır (kutular.yaml).

import (
	"fmt"
	"math"
	"slices"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

const (
	jungleGateTypeID = "jungle_kapi"
	jungleNoMatchMsg = "Bu turda eşleşme bulunamadı, bir sonraki Jungle'da önceliklisin."
)

// jungleLane: bir odadaki bir ırkın koridoru ve partisi.
type jungleLane struct {
	faction pb.Faction
	party   *Party
	leader  string
	avg     float64      // partinin seviye ortalaması (eşleşmede)
	lo, hi  int32        // partideki en düşük ve en yüksek seviye
	opened  int          // açılan kapı sayısı (0: kampta bekleniyor, len(Gates): arena açık)
	stages  [][]*Monster // aşama → yaratıkları
	gates   []*Entity    // kapı → NPC (açılınca nil)
}

// jungleRoom: Jungle haritasının bir örneği (oda).
type jungleRoom struct {
	no       int   // 1'den başlar
	inst     int32 // Entity.inst
	lanes    [3]*jungleLane
	boss     *Monster
	monsters []*Monster
	winner   pb.Faction
	done     bool
}

type jungleApplicant struct {
	p     *Player
	order int
}

type jungleRun struct {
	applied map[int64]*jungleApplicant // karakter id → başvuru (davet süresince)
	rooms   []*jungleRoom
	byInst  map[int32]*jungleRoom
}

func jungleFaction(f pb.Faction) bool {
	return f == pb.Faction_FACTION_FIRST || f == pb.Faction_FACTION_SECOND
}

// inJungle: oyuncu şu an bir Jungle odasında mı.
func inJungle(p *Player) bool {
	return p != nil && p.inst != 0 && p.event != nil && p.event.cfg.Tur == "jungle"
}

// jungleZ: koridordaki z'yi (haritanın kendi koordinatı) ırkın gözünden birinci ırkın koordinatına çevirir
// (ikinci ırkın koridoru arenanın ortasından aynalıdır). Aynı dönüşüm geri dönüşte de kullanılır.
func jungleZ(j *gamedata.JungleKurali, f pb.Faction, z float32) float32 {
	if f == pb.Faction_FACTION_SECOND {
		return 2*j.Arena.Z - z
	}
	return z
}

// jungleLevelOK: oyuncunun seviyesi Jungle aralığında mı.
func jungleLevelOK(cfg *gamedata.Event, lvl int32) bool {
	return lvl >= cfg.MinSeviye && (cfg.Jungle.EnFazlaSeviye == 0 || lvl <= cfg.Jungle.EnFazlaSeviye)
}

func jungleLevelText(cfg *gamedata.Event) string {
	if cfg.Jungle.EnFazlaSeviye > 0 {
		return fmt.Sprintf("%d–%d. seviye", cfg.MinSeviye, cfg.Jungle.EnFazlaSeviye)
	}
	return fmt.Sprintf("en az %d. seviye", cfg.MinSeviye)
}

// jungleRoomOf: oyuncunun odası (yoksa nil).
func (w *World) jungleRoomOf(p *Player) *jungleRoom {
	if !inJungle(p) || p.event.jungle == nil {
		return nil
	}
	return p.event.jungle.byInst[p.inst]
}

// ---------------- Davet ve başvuru ----------------

// inviteJungle: davet süresi başladı; seviyesi uyan her çevrimiçi oyuncuya Kabul / Reddet gider.
func (w *World) inviteJungle(ev *eventRun, inv *pb.EventInvite) int {
	ev.jungle = &jungleRun{applied: map[int64]*jungleApplicant{}, byInst: map[int32]*jungleRoom{}}
	n := 0
	for _, p := range w.players {
		if p.conn == nil || !p.ready || p.event != nil || !jungleFaction(p.Faction) || !jungleLevelOK(ev.cfg, p.Level) {
			continue
		}
		p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_EventInvite{EventInvite: inv}})
		if w.junglePrio[p.char.ID] {
			w.sendNews(p, ev.cfg.Ad+": geçen turda eşleşme bulamadığın için bu tur önceliklisin. Başvurmayı unutma!")
		}
		n++
	}
	w.eventAnnounce(ev, fmt.Sprintf("%s başlıyor! %s her oyuncu %d saniye içinde tek başına başvurabilir. "+
		"Başvuranlar seviyeye göre %d kişilik partilere bölünüp rakip ırkın bir partisiyle ayrı bir odada eşleşecek.",
		ev.cfg.Ad, jungleLevelText(ev.cfg), w.data.EventAccept, ev.cfg.Jungle.PartiBoyu))
	return n
}

// applyJungle: oyuncu daveti kabul etti; başvurusu yazılır (eşleşme süre bitince).
func (w *World) applyJungle(p *Player, ev *eventRun) {
	jr := ev.jungle
	switch {
	case jr == nil:
		return
	case !jungleFaction(p.Faction):
		return
	case !jungleLevelOK(ev.cfg, p.Level):
		w.sendSystem(p, fmt.Sprintf("%s için %s olmalısın.", ev.cfg.Ad, jungleLevelText(ev.cfg)))
		return
	case jr.applied[p.char.ID] != nil:
		w.sendSystem(p, ev.cfg.Ad+" başvurun zaten alındı.")
		return
	}
	jr.applied[p.char.ID] = &jungleApplicant{p: p, order: len(jr.applied)}
	w.sendNews(p, fmt.Sprintf("%s başvurun alındı. Başvuru %s'de kapanınca seviyene göre %d kişilik bir partiye yerleşip rakip ırkın bir partisiyle eşleşeceksin.",
		ev.cfg.Ad, ev.inviteUntil.In(istanbul).Format("15:04:05"), ev.cfg.Jungle.PartiBoyu))
}

// jungleEligible: başvuran eşleşme anında hâlâ girebilir mi.
func (w *World) jungleEligible(p *Player, ev *eventRun) bool {
	return w.players[p.ID] == p && (p.conn != nil || p.bot != nil) && (p.ready || p.bot != nil) && !p.Dead &&
		p.event == nil && !w.data.IsEventMap(w.data.MapAt(p.X, p.Z)) && jungleFaction(p.Faction) && jungleLevelOK(ev.cfg, p.Level)
}

// jungleGroup: eşleşmeye giren bir ırk partisi (henüz kurulmadı).
type jungleGroup struct {
	faction pb.Faction
	members []*Player // seviyesi yüksekten düşüğe
	avg     float64
	lo, hi  int32
}

// jungleSplit: ırkın seçilen oyuncularını seviyeye göre sıralayıp size kişilik gruplara böler. Sıralı listenin
// art arda dilimleri, grup büyüklüğü sabitken her gruptaki en yüksek-en düşük farkını en küçük tutar.
func jungleSplit(f pb.Faction, ps []*Player, size int) []*jungleGroup {
	slices.SortStableFunc(ps, func(a, b *Player) int { return int(b.Level - a.Level) })
	var out []*jungleGroup
	for i := 0; i+size <= len(ps); i += size {
		g := &jungleGroup{faction: f, members: ps[i : i+size], hi: ps[i].Level, lo: ps[i+size-1].Level}
		sum := 0
		for _, p := range g.members {
			sum += int(p.Level)
		}
		g.avg = float64(sum) / float64(size)
		out = append(out, g)
	}
	// Ortalamaya göre sırala (eşleşme için): en düşükten yükseğe.
	slices.SortStableFunc(out, func(a, b *jungleGroup) int {
		switch {
		case a.avg < b.avg:
			return -1
		case a.avg > b.avg:
			return 1
		}
		return 0
	})
	return out
}

// jungleMatchPlan: eşleşmenin saf (dünyaya dokunmayan) hesabı; test edilebilsin diye ayrı.
//
//	apps[f]: ırkın geçerli başvuranları, öncelikliler önde, sonra başvuru sırasıyla.
//
// Dönüş: oda başına [insan grubu, elf grubu] ve artanlar.
func jungleMatchPlan(apps [3][]*Player, size, maxRooms int) (pairs [][2]*jungleGroup, left []*Player) {
	f1, f2 := pb.Faction_FACTION_FIRST, pb.Faction_FACTION_SECOND
	rooms := min(len(apps[f1])/size, len(apps[f2])/size)
	if maxRooms > 0 {
		rooms = min(rooms, maxRooms)
	}
	var groups [3][]*jungleGroup
	for _, f := range []pb.Faction{f1, f2} {
		take := rooms * size
		in := slices.Clone(apps[f][:take])
		left = append(left, apps[f][take:]...)
		groups[f] = jungleSplit(f, in, size)
	}
	// İki ırkın partileri ortalamaya göre sıralı: sıradaki sıradakiyle eşleşir (farkların toplamını ve en
	// büyüğünü en küçük tutan eşleme budur).
	for i := 0; i < rooms; i++ {
		pairs = append(pairs, [2]*jungleGroup{groups[f1][i], groups[f2][i]})
	}
	return pairs, left
}

// matchJungle: başvuru süresi bitti; partileri kurar, odaları açar ve oyuncuları ışınlar. Oda açılmadıysa false.
func (w *World) matchJungle(ev *eventRun, now time.Time) bool {
	jr := ev.jungle
	cfg := ev.cfg
	j := &cfg.Jungle
	if w.junglePrio == nil {
		w.junglePrio = map[int64]bool{}
	}
	// Geçerli başvuranlar: öncelikliler önde, sonra başvuru sırasıyla.
	list := make([]*jungleApplicant, 0, len(jr.applied))
	for id, a := range jr.applied {
		if p := w.byChar[id]; p != nil {
			a.p = p // başvurduktan sonra çıkıp yeniden giren oyuncunun başvurusu geçerli kalsın
		}
		list = append(list, a)
	}
	slices.SortFunc(list, func(a, b *jungleApplicant) int {
		pa, pb := w.junglePrio[a.p.char.ID], w.junglePrio[b.p.char.ID]
		if pa != pb {
			if pa {
				return -1
			}
			return 1
		}
		return a.order - b.order
	})
	var apps [3][]*Player
	total := 0
	for _, a := range list {
		if !w.jungleEligible(a.p, ev) {
			if w.players[a.p.ID] == a.p {
				w.sendNews(a.p, cfg.Ad+": eşleşme anında katılamadın (ölü, başka etkinlikte ya da seviyen uymuyor).")
			}
			continue
		}
		apps[a.p.Faction] = append(apps[a.p.Faction], a.p)
		total++
	}
	jr.applied = nil
	pairs, left := jungleMatchPlan(apps, j.PartiBoyu, j.EnFazlaOda)
	w.log.Info("jungle eşleşmesi", "basvuru_insan", len(apps[pb.Faction_FACTION_FIRST]), "basvuru_elf", len(apps[pb.Faction_FACTION_SECOND]),
		"oda", len(pairs), "artan", len(left))

	for _, p := range left {
		w.junglePrio[p.char.ID] = true
		if p.conn != nil {
			p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_EventNotice{EventNotice: &pb.EventNotice{Text: jungleNoMatchMsg, Seconds: 10}}})
		}
		w.sendNews(p, cfg.Ad+": "+jungleNoMatchMsg)
		w.log.Info("jungle: eşleşme yok", "oyuncu", p.Name, "irk", factionName(p.Faction), "seviye", p.Level)
	}
	if len(pairs) == 0 {
		if total == 0 {
			w.eventAnnounce(ev, cfg.Ad+" başvuran olmadığı için yapılmadı.")
		} else {
			w.eventAnnounce(ev, fmt.Sprintf("%s yapılmadı: iki ırktan da en az %d kişilik birer parti çıkmadı.", cfg.Ad, j.PartiBoyu))
		}
		return false
	}
	for i, pair := range pairs {
		w.openJungleRoom(ev, i+1, pair, now)
	}
	w.eventAnnounce(ev, fmt.Sprintf("%s: %d oda açıldı (%d kahraman). Her odada bir insan ve bir elf partisi yarışıyor.",
		cfg.Ad, len(pairs), len(pairs)*2*j.PartiBoyu))
	return true
}

// openJungleRoom: yeni bir örnek açar, iki partiyi kurar, yaratıkları ve boss'u doğurur, oyuncuları kamplarına ışınlar.
func (w *World) openJungleRoom(ev *eventRun, no int, pair [2]*jungleGroup, now time.Time) *jungleRoom {
	j := &ev.cfg.Jungle
	h := ev.cfg.Map
	w.nextInst++
	if w.nextInst <= 0 {
		w.nextInst = 1
	}
	room := &jungleRoom{no: no, inst: w.nextInst}
	w.grid.AddLayer(room.inst, h.OffX, 0, h.OffX+h.Size, h.Size)
	jr := ev.jungle
	jr.rooms = append(jr.rooms, room)
	jr.byInst[room.inst] = room

	hw := j.KoridorGenislik / 2
	for _, g := range pair {
		f := g.faction
		lane := &jungleLane{faction: f, avg: g.avg, lo: g.lo, hi: g.hi}
		for si := range j.Asamalar {
			a := &j.Asamalar[si]
			cz := jungleZ(j, f, (a.Z[0]+a.Z[1])/2)
			r := min(hw, (a.Z[1]-a.Z[0])/2) - 4
			var mobs []*Monster
			for _, mc := range a.Mobs {
				def := w.data.Monsters[mc.Monster]
				for range mc.Count {
					mobs = append(mobs, w.spawnRoomMonster(ev, room, def, h.OffX+j.Arena.X, cz, r, now))
				}
			}
			lane.stages = append(lane.stages, mobs)
		}
		for gi, gz := range j.Gates {
			w.nextID++
			name := "Sarmaşık Kapısı"
			if gi == len(j.Gates)-1 {
				name = "Arena Kapısı"
			}
			yaw := float32(0)
			if f == pb.Faction_FACTION_SECOND {
				yaw = 180
			}
			// HP: kapının eni (m); istemci kapıyı bu genişlikte çizer.
			e := &Entity{ID: w.nextID, Kind: KindNPC, Name: name, TypeID: jungleGateTypeID, X: h.OffX + j.Arena.X,
				Z: jungleZ(j, f, gz), Yaw: yaw, HP: int32(j.KoridorGenislik), MaxHP: int32(j.KoridorGenislik), Level: 1,
				cell: -1, inst: room.inst}
			w.npcs[e.ID] = e
			w.grid.Add(e)
			lane.gates = append(lane.gates, e)
		}
		room.lanes[f] = lane
		w.formJungleParty(ev, room, lane, g)
	}
	room.boss = w.spawnRoomMonster(ev, room, j.BossDef, h.OffX+j.Arena.X, j.Arena.Z, j.Arena.Yaricap*0.5, now)

	l1, l2 := room.lanes[pb.Faction_FACTION_FIRST], room.lanes[pb.Faction_FACTION_SECOND]
	w.log.Info("jungle odası açıldı", "oda", no, "insan_lider", l1.leader, "insan_ort", fmt.Sprintf("%.1f", l1.avg),
		"insan_sv", fmt.Sprintf("%d-%d", l1.lo, l1.hi), "elf_lider", l2.leader, "elf_ort", fmt.Sprintf("%.1f", l2.avg),
		"elf_sv", fmt.Sprintf("%d-%d", l2.lo, l2.hi), "yaratik", len(room.monsters))
	return room
}

// formJungleParty: gruptakileri eski partilerinden çıkarır, yeni partiyi kurar ve ırkının kampına ışınlar.
func (w *World) formJungleParty(ev *eventRun, room *jungleRoom, lane *jungleLane, g *jungleGroup) {
	cfg := ev.cfg
	for _, p := range g.members {
		if old := w.partyOf(p); old != nil {
			w.leaveParty(old, p.char.ID, fmt.Sprintf("%s %s'a girdi, partiden ayrıldı.", p.Name, cfg.Ad))
		}
		delete(w.junglePrio, p.char.ID)
	}
	w.nextPartyID++
	pt := &Party{id: w.nextPartyID, leader: g.members[0].char.ID}
	for _, p := range g.members {
		pt.members = append(pt.members, p.char.ID)
		w.partyByChar[p.char.ID] = pt
	}
	w.parties[pt.id] = pt
	lane.party, lane.leader = pt, g.members[0].Name

	other := room.lanes[3-lane.faction]
	cx, cz := cfg.Map.Camp(int32(lane.faction))
	for _, p := range g.members {
		w.setInst(&p.Entity, room.inst)
		w.enterEvent(p, ev, cx, cz)
		msg := fmt.Sprintf("%s %d. odasına girdin. Partin %d kişi (lider %s, seviye %d–%d, ortalama %.1f).",
			cfg.Ad, room.no, len(g.members), lane.leader, g.lo, g.hi, g.avg)
		if other != nil {
			msg += fmt.Sprintf(" Rakip: %s partisi (ortalama %.1f).", factionName(other.faction), other.avg)
		}
		w.sendNews(p, msg)
	}
	w.sendPartyState(pt, true)
}

// spawnRoomMonster: odaya etkinlik canavarı doğurur (yeniden doğmaz, oda ya da etkinlik bitince silinir).
func (w *World) spawnRoomMonster(ev *eventRun, room *jungleRoom, def *gamedata.Monster, cx, cz, r float32, now time.Time) *Monster {
	m := w.newEventMonster(ev, def, cx, cz, r, room.inst)
	w.respawnMonster(m, now)
	room.monsters = append(room.monsters, m)
	return m
}

// ---------------- Akış ----------------

// startJungle: oyuncular kamplarında; her odanın iki koridorunun ilk kapısı açılır.
func (w *World) startJungle(ev *eventRun) {
	for _, room := range ev.jungle.rooms {
		for _, lane := range room.lanes {
			if lane != nil {
				w.openJungleGate(ev, room, lane)
			}
		}
		w.roomSay(ev, room, fmt.Sprintf("Kapılar açıldı! Dört aşamayı temizleyip arenada %s'ı rakip partiden önce kes.", room.boss.def.Ad))
	}
}

// openJungleGate: koridorun sıradaki kapısını kaldırır.
func (w *World) openJungleGate(ev *eventRun, room *jungleRoom, lane *jungleLane) {
	j := &ev.cfg.Jungle
	gi := lane.opened
	if gi >= len(lane.gates) {
		return
	}
	if g := lane.gates[gi]; g != nil {
		w.removeNPC(g)
		lane.gates[gi] = nil
	}
	lane.opened++
	ev.dirty = true
	var mine, other string
	if gi < len(j.Asamalar) {
		mine = fmt.Sprintf("%d. aşama açıldı: %s! Bütün yaratıkları kesmeden sonraki kapı açılmaz.", gi+1, j.Asamalar[gi].Ad)
		if gi > 0 {
			other = fmt.Sprintf("%s %d. aşamaya geçti.", factionName(lane.faction), gi+1)
		}
	} else {
		mine = "Arena açıldı! Boss'u ilk kesen parti kazanır."
		other = fmt.Sprintf("%s arenaya ulaştı!", factionName(lane.faction))
	}
	for _, e := range ev.joined {
		if e.p.inst != room.inst {
			continue
		}
		switch {
		case e.p.Faction == lane.faction:
			w.sendNews(e.p, mine)
		case other != "":
			w.sendNews(e.p, other)
		}
	}
}

// runJungle saniyede bir: her odada temizlenen aşamaların kapılarını açar; boss'u kesilen ya da boşalan oda
// biter. Bütün odalar bittiyse etkinlik de biter (true).
func (w *World) runJungle(ev *eventRun, now time.Time) bool {
	jr := ev.jungle
	people := map[int32]int{}
	for _, e := range ev.joined {
		people[e.p.inst]++
	}
	open := 0
	for _, room := range jr.rooms {
		if room.done {
			continue
		}
		for _, lane := range room.lanes {
			if lane == nil {
				continue
			}
			for lane.opened >= 1 && lane.opened <= len(lane.stages) && allDead(lane.stages[lane.opened-1]) {
				w.openJungleGate(ev, room, lane)
			}
		}
		switch {
		case room.boss != nil && room.boss.Dead:
			w.finishJungleRoom(ev, room, now)
		case people[room.inst] == 0:
			w.log.Info("jungle odası boşaldı", "oda", room.no)
			w.finishJungleRoom(ev, room, now)
		default:
			open++
		}
	}
	if open == 0 {
		w.log.Info("jungle bitti: bütün odalar kapandı", "oda", len(jr.rooms))
		w.eventAnnounce(ev, fmt.Sprintf("%s sona erdi: bütün odalar bitti.", ev.cfg.Ad))
		w.finishEvent(ev, now)
		return true
	}
	return false
}

func allDead(ms []*Monster) bool {
	for _, m := range ms {
		if !m.Dead {
			return false
		}
	}
	return true
}

// jungleKill: Jungle'da bir yaratık öldü; odanın boss'uysa ödülü hak eden (killMonster'ın seçtiği) oyuncunun
// ırkı o odayı kazanır.
func (w *World) jungleKill(ev *eventRun, m *Monster, winner *Player) {
	jr := ev.jungle
	if jr == nil {
		return
	}
	room := jr.byInst[m.inst]
	if room == nil || m != room.boss {
		return
	}
	if winner != nil && winner.event == ev && winner.inst == room.inst {
		room.winner = winner.Faction
	}
}

// finishJungleRoom: odanın ödüllerini verir, oyuncularını geldikleri yere gönderir ve örneği kapatır.
func (w *World) finishJungleRoom(ev *eventRun, room *jungleRoom, now time.Time) {
	if room.done {
		return
	}
	room.done = true
	cfg := ev.cfg
	if room.boss != nil && room.boss.Dead {
		name := room.boss.def.Ad
		if jungleFaction(room.winner) {
			w.eventAnnounce(ev, fmt.Sprintf("%s %d. oda bitti: %s'ı %s (lider %s'in partisi) kesti ve kazandı!",
				cfg.Ad, room.no, name, factionName(room.winner), room.lanes[room.winner].leader))
		} else {
			w.eventAnnounce(ev, fmt.Sprintf("%s %d. oda bitti: %s kesildi.", cfg.Ad, room.no, name))
		}
	}
	w.log.Info("jungle odası bitti", "oda", room.no, "kazanan", factionName(room.winner),
		"sure", now.Sub(ev.inviteUntil).Round(time.Second).String())
	w.rewardJungleRoom(ev, room)
	for id, e := range ev.joined {
		if e.p.inst != room.inst {
			continue
		}
		delete(ev.joined, id)
		delete(ev.score, id)
		e.p.event = nil
		if w.players[e.p.ID] == e.p {
			w.sendEventStatus(e.p, ev, false)
		}
		w.sendBack(ev.cfg.Map, e)
	}
	w.closeJungleRoom(room)
	ev.dirty = true
}

// closeJungleRoom: odanın canavarlarını, kapılarını, sandıklarını ve partilerini kaldırır, örneği kapatır.
// Odada oyuncu kalmamış olmalı (inst'leri 0'a dönmüş).
func (w *World) closeJungleRoom(room *jungleRoom) {
	for _, m := range room.monsters {
		if m.inGrid {
			w.grid.Remove(&m.Entity)
			m.inGrid = false
		}
		delete(w.monsters, m.ID)
	}
	for _, c := range w.chests {
		if c.inst == room.inst {
			w.removeChest(c)
		}
	}
	for _, lane := range room.lanes {
		if lane == nil {
			continue
		}
		for i, g := range lane.gates {
			if g != nil {
				w.removeNPC(g)
				lane.gates[i] = nil
			}
		}
		if pt := lane.party; pt != nil && w.parties[pt.id] == pt {
			w.disbandParty(pt)
		}
	}
	for _, p := range w.players { // güvenlik: odada kalan biri olursa ana dünyaya
		if p.inst == room.inst {
			w.setInst(&p.Entity, 0)
		}
	}
	w.grid.RemoveLayer(room.inst)
}

// disbandParty: Jungle'ın kurduğu partiyi dağıtır.
func (w *World) disbandParty(pt *Party) {
	for _, id := range pt.members {
		if w.partyByChar[id] == pt {
			delete(w.partyByChar, id)
		}
		if p := w.byChar[id]; p != nil {
			w.sendPartyStateTo(p, &pb.PartyState{MaxMembers: int32(w.partyCfg().EnFazlaUye)})
		}
	}
	delete(w.parties, pt.id)
}

// rewardJungleRoom: odada sona kalan herkese "herkes" ödülü, boss'u kesen ırkın partisine ayrıca "kazanan" ödülleri.
func (w *World) rewardJungleRoom(ev *eventRun, room *jungleRoom) {
	for _, e := range ev.joined {
		if e.p.inst != room.inst {
			continue
		}
		var items []gamedata.ItemCount
		if ev.cfg.Odul.Herkes != "" {
			items = append(items, gamedata.ItemCount{Item: ev.cfg.Odul.Herkes, Count: 1})
		}
		if jungleFaction(room.winner) && e.p.Faction == room.winner {
			for _, k := range ev.cfg.Odul.Kazanan {
				items = append(items, gamedata.ItemCount{Item: k, Count: 1})
			}
		}
		if len(items) > 0 {
			w.giveOrDeliver(e.p, items, ev.cfg.Ad+" ödülü")
		}
	}
}

// rewardJungle: süre bitti; açık kalan odalarda sona kalanlara ödül (boss kesilmediyse yalnız "herkes").
func (w *World) rewardJungle(ev *eventRun) {
	if ev.jungle == nil {
		return
	}
	for _, room := range ev.jungle.rooms {
		if !room.done {
			w.rewardJungleRoom(ev, room)
		}
	}
}

// clearJungle: etkinlik bitti; açık kalan odaları kapatır (oyuncular finishEvent'te gönderildi).
func (w *World) clearJungle(ev *eventRun) {
	if ev.jungle == nil {
		return
	}
	for _, room := range ev.jungle.rooms {
		if !room.done {
			room.done = true
			w.log.Info("jungle odası süre bitince kapandı", "oda", room.no)
			w.closeJungleRoom(room)
		}
	}
	ev.jungle = nil
}

func (w *World) roomSay(ev *eventRun, room *jungleRoom, text string) {
	for _, e := range ev.joined {
		if e.p.inst == room.inst {
			w.sendNews(e.p, text)
		}
	}
}

// ---------------- Hareket sınırı ve şerit ----------------

// jungleInside: (x, z) (dünya koordinatı), ırkın açık kapı sayısına göre girebileceği yerde mi.
func jungleInside(cfg *gamedata.Event, f pb.Faction, opened int, x, z float32) bool {
	j := &cfg.Jungle
	lx, lz := x-cfg.Map.OffX, jungleZ(j, f, z)
	last := len(j.Gates) - 1
	if opened > last {
		if within(lx, lz, j.Arena.X, j.Arena.Z, j.Arena.Yaricap) {
			return true
		}
		return float32(math.Abs(float64(lx-j.Arena.X))) <= j.KoridorGenislik/2 && lz <= j.Gates[last]+1
	}
	return float32(math.Abs(float64(lx-j.Arena.X))) <= j.KoridorGenislik/2 && lz <= j.Gates[opened]
}

// jungleAllows: Jungle'daki oyuncu (nx, nz)'ye yürüyebilir mi (kapalı kapıdan, koridorun dışına ve öbür ırkın
// koridoruna geçilmez). Zaten izinli alanın dışındaysa (ışınlanma, eski konum) her yöne serbest.
func (w *World) jungleAllows(p *Player, nx, nz float32) bool {
	room := w.jungleRoomOf(p)
	if room == nil || !jungleFaction(p.Faction) || !p.event.cfg.Map.Contains(nx, nz) {
		return true
	}
	lane := room.lanes[p.Faction]
	if lane == nil {
		return true
	}
	cfg := p.event.cfg
	if jungleInside(cfg, p.Faction, lane.opened, nx, nz) {
		return true
	}
	return !jungleInside(cfg, p.Faction, lane.opened, p.X, p.Z)
}

// jungleInfo: şeritte görünen kısa durum.
func (w *World) jungleInfo(p *Player, ev *eventRun) string {
	room := w.jungleRoomOf(p)
	if room == nil || !jungleFaction(p.Faction) {
		return ""
	}
	j := &ev.cfg.Jungle
	total := len(j.Asamalar) + 1
	stageText := func(l *jungleLane) string {
		switch {
		case l == nil:
			return "yok"
		case l.opened > len(j.Asamalar):
			return "arenada"
		default:
			return fmt.Sprintf("%d. aşama", max(l.opened, 1))
		}
	}
	mine := room.lanes[p.Faction]
	other := room.lanes[3-p.Faction]
	var s string
	switch {
	case mine == nil:
		return ""
	case mine.opened == 0:
		s = "Kapıların açılmasını bekle"
	case mine.opened <= len(j.Asamalar):
		alive := 0
		for _, m := range mine.stages[mine.opened-1] {
			if !m.Dead {
				alive++
			}
		}
		s = fmt.Sprintf("Aşama %d/%d: %s · Kalan yaratık %d", mine.opened, total, j.Asamalar[mine.opened-1].Ad, alive)
	default:
		pct := 0
		if b := room.boss; b != nil && b.MaxHP > 0 {
			pct = int(math.Ceil(float64(b.HP) * 100 / float64(b.MaxHP)))
		}
		s = fmt.Sprintf("Aşama %d/%d: Arena · %s %%%d", total, total, room.boss.def.Ad, pct)
	}
	return fmt.Sprintf("Oda %d · %s · Rakip: %s", room.no, s, stageText(other))
}
