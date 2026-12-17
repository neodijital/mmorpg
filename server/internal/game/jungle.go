package game

// Jungle etkinliği (Yavuz kurgusu 17.12.2026; veri: etkinlikler.yaml → tur: jungle).
// Günde iki kez (14.00 ve 01.00) davet gider; ama daveti yalnız parti liderleri görür. Her ırktan daveti ilk
// kabul eden liderin partisi (çevrimiçi, yeterli seviyedeki üyeleriyle) Jungle haritasına ışınlanır; ırk
// başına tek parti girer. Her partinin kendi koridoru vardır: kamp → 1. → 2. → 3. → 4. aşama → arena.
// Aşamalar arasında sarmaşık kapıları durur; bir aşamanın yaratıklarının hepsi ölmeden sonraki kapı açılmaz
// (sunucu kapıdan öteye yürümeye izin vermez). 4. aşama temizlenince koridor, iki ırkın karşılaştığı engelsiz
// arenaya (5. aşama) açılır. Arenadaki tek boss'u (Jungle Fat Warrior) kesen parti etkinliği kazanır ve
// etkinlik hemen biter. Harita PvP haritasıdır: arenada iki ırk birbirine de saldırabilir; ölen ırkının
// kampında dirilir ve temizlediği aşamalardan yürüyerek geri gelir. İlk 4 aşamanın yaratıklarından renkli
// Jungle taşları düşer (canavarlar.yaml); taşlar Hazinedar'da kırılır (kutular.yaml → rastgele).

import (
	"fmt"
	"math"
	"strings"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

const jungleGateTypeID = "jungle_kapi"

// jungleLane: bir ırkın koridoru.
type jungleLane struct {
	faction pb.Faction
	party   *Party
	leader  string
	opened  int          // açılan kapı sayısı (0: kampta bekleniyor, len(Gates): arena açık)
	stages  [][]*Monster // aşama → yaratıkları
	gates   []*Entity    // kapı → NPC (açılınca nil)
}

type jungleRun struct {
	lanes  [3]*jungleLane // pb.Faction → koridor
	boss   *Monster
	winner pb.Faction
}

func jungleFaction(f pb.Faction) bool {
	return f == pb.Faction_FACTION_FIRST || f == pb.Faction_FACTION_SECOND
}

// jungleZ: koridordaki z'yi (haritanın kendi koordinatı) ırkın gözünden birinci ırkın koordinatına çevirir
// (ikinci ırkın koridoru arenanın ortasından aynalıdır). Aynı dönüşüm geri dönüşte de kullanılır.
func jungleZ(j *gamedata.JungleKurali, f pb.Faction, z float32) float32 {
	if f == pb.Faction_FACTION_SECOND {
		return 2*j.Arena.Z - z
	}
	return z
}

// setupJungle: davet başlarken iki koridorun yaratıklarını, kapılarını ve arenadaki boss'u yerleştirir.
func (w *World) setupJungle(ev *eventRun, now time.Time) {
	j := &ev.cfg.Jungle
	h := ev.cfg.Map
	jr := &jungleRun{}
	ev.jungle = jr
	hw := j.KoridorGenislik / 2
	for _, f := range []pb.Faction{pb.Faction_FACTION_FIRST, pb.Faction_FACTION_SECOND} {
		lane := &jungleLane{faction: f}
		for si := range j.Asamalar {
			a := &j.Asamalar[si]
			cz := jungleZ(j, f, (a.Z[0]+a.Z[1])/2)
			r := min(hw, (a.Z[1]-a.Z[0])/2) - 4
			var mobs []*Monster
			for _, mc := range a.Mobs {
				def := w.data.Monsters[mc.Monster]
				for range mc.Count {
					mobs = append(mobs, w.spawnEventMonster(ev, def, h.OffX+j.Arena.X, cz, r, now))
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
				Z: jungleZ(j, f, gz), Yaw: yaw, HP: int32(j.KoridorGenislik), MaxHP: int32(j.KoridorGenislik), Level: 1, cell: -1}
			w.npcs[e.ID] = e
			w.grid.Add(e)
			lane.gates = append(lane.gates, e)
		}
		jr.lanes[f] = lane
	}
	jr.boss = w.spawnEventMonster(ev, j.BossDef, h.OffX+j.Arena.X, j.Arena.Z, j.Arena.Yaricap*0.5, now)
}

// spawnEventMonster: etkinlik canavarı doğurur (yeniden doğmaz, etkinlik bitince silinir).
func (w *World) spawnEventMonster(ev *eventRun, def *gamedata.Monster, cx, cz, r float32, now time.Time) *Monster {
	area := &gamedata.Area{Canavar: def.Kod, X: cx, Z: cz, Yaricap: r, Adet: 1}
	w.nextID++
	m := &Monster{Entity: Entity{ID: w.nextID, Kind: KindMonster, Name: def.Ad, TypeID: def.Kod, cell: -1},
		def: def, area: area, dmg: map[uint32]int64{}, event: ev}
	w.monsters[m.ID] = m
	w.respawnMonster(m, now)
	ev.monsters = append(ev.monsters, m)
	return m
}

// jungleCanLead: oyuncu Jungle davetini alabilir mi (yeterli kişilik partinin lideri).
func (w *World) jungleCanLead(p *Player, ev *eventRun) bool {
	pt := w.partyOf(p)
	return pt != nil && pt.leader == p.char.ID && len(pt.members) >= ev.cfg.Jungle.EnAzUye && jungleFaction(p.Faction)
}

// joinJungle: lider daveti kabul etti; ırkının yeri boşsa partisi girer.
func (w *World) joinJungle(p *Player, ev *eventRun) {
	j := &ev.cfg.Jungle
	pt := w.partyOf(p)
	switch {
	case ev.jungle == nil:
		return
	case !jungleFaction(p.Faction):
		return
	case pt == nil || pt.leader != p.char.ID:
		w.sendSystem(p, ev.cfg.Ad+"'a yalnız parti lideri partisiyle katılabilir.")
		return
	case len(pt.members) < j.EnAzUye:
		w.sendSystem(p, fmt.Sprintf("%s için partinde en az %d kişi olmalı.", ev.cfg.Ad, j.EnAzUye))
		return
	}
	lane := ev.jungle.lanes[p.Faction]
	if lane.party != nil {
		w.sendSystem(p, fmt.Sprintf("%s için %s'nden bir parti (lider %s) zaten girdi. Bir sonrakine!",
			ev.cfg.Ad, factionName(p.Faction), lane.leader))
		return
	}
	lane.party, lane.leader = pt, p.Name
	cx, cz := ev.cfg.Map.Camp(int32(p.Faction))
	var skipped []string
	n := 0
	for _, id := range pt.members {
		m := w.byChar[id]
		switch {
		case m == nil || m.conn == nil || !m.ready || w.players[m.ID] != m:
			continue
		case m.Level < ev.cfg.MinSeviye || m.Dead || m.event != nil || w.data.IsEventMap(w.data.MapAt(m.X, m.Z)):
			skipped = append(skipped, m.Name)
			if m != p {
				w.sendSystem(m, fmt.Sprintf("Partin %s'a girdi ama sen katılamadın (en az %d. seviye, ölü ya da başka etkinlikte olmamalısın).",
					ev.cfg.Ad, ev.cfg.MinSeviye))
			}
			continue
		}
		w.enterEvent(m, ev, cx, cz)
		n++
	}
	msg := fmt.Sprintf("%s partisi (%d kişi) %s'na girdi.", p.Name, n, ev.cfg.Map.Ad)
	if len(skipped) > 0 {
		msg += " Katılamayanlar: " + strings.Join(skipped, ", ") + "."
	}
	w.partyNotice(pt, msg)
	w.eventAnnounce(ev, fmt.Sprintf("%s: %s adına %s'in partisi girdi.", ev.cfg.Ad, factionName(p.Faction), p.Name))
}

// startJungle: davet süresi bitti; partisi olan koridorların ilk kapısı açılır.
func (w *World) startJungle(ev *eventRun) {
	for _, lane := range ev.jungle.lanes {
		if lane == nil || lane.party == nil {
			continue
		}
		w.openJungleGate(ev, lane)
	}
	if b := ev.jungle.boss; b != nil {
		w.jungleSay(ev, fmt.Sprintf("Kapılar açıldı! Dört aşamayı temizleyip arenaya ilk ulaşan parti %s'ı kesmeye çalışsın.", b.def.Ad))
	}
}

// openJungleGate: koridorun sıradaki kapısını kaldırır.
func (w *World) openJungleGate(ev *eventRun, lane *jungleLane) {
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
		switch {
		case e.p.Faction == lane.faction:
			w.sendSystem(e.p, mine)
		case other != "":
			w.sendSystem(e.p, other)
		}
	}
}

// runJungle saniyede bir: temizlenen aşamaların kapılarını açar; boss öldüyse true (etkinlik biter).
func (w *World) runJungle(ev *eventRun, now time.Time) bool {
	jr := ev.jungle
	for _, lane := range jr.lanes {
		if lane == nil || lane.party == nil {
			continue
		}
		for lane.opened >= 1 && lane.opened <= len(lane.stages) && allDead(lane.stages[lane.opened-1]) {
			w.openJungleGate(ev, lane)
		}
	}
	if jr.boss != nil && jr.boss.Dead {
		w.pruneEvent(ev)
		name := jr.boss.def.Ad
		if jungleFaction(jr.winner) {
			leader := ""
			if l := jr.lanes[jr.winner]; l != nil {
				leader = l.leader
			}
			w.eventAnnounce(ev, fmt.Sprintf("%s bitti: %s'ı %s (lider %s'in partisi) kesti ve kazandı!", ev.cfg.Ad, name, factionName(jr.winner), leader))
		} else {
			w.eventAnnounce(ev, fmt.Sprintf("%s bitti: %s kesildi.", ev.cfg.Ad, name))
		}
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

// jungleKill: Jungle'da bir yaratık öldü; boss'sa ödülü hak eden (killMonster'ın seçtiği) oyuncunun ırkı kazanır.
func (w *World) jungleKill(ev *eventRun, m *Monster, winner *Player) {
	jr := ev.jungle
	if jr == nil || m != jr.boss {
		return
	}
	if winner != nil && winner.event == ev {
		jr.winner = winner.Faction
	}
}

// rewardJungle: sona kalan herkese "herkes" ödülü, boss'u kesen ırkın partisine ayrıca "kazanan" ödülleri.
func (w *World) rewardJungle(ev *eventRun) {
	jr := ev.jungle
	for _, e := range ev.joined {
		var items []gamedata.ItemCount
		if ev.cfg.Odul.Herkes != "" {
			items = append(items, gamedata.ItemCount{Item: ev.cfg.Odul.Herkes, Count: 1})
		}
		if jr != nil && jungleFaction(jr.winner) && e.p.Faction == jr.winner {
			for _, k := range ev.cfg.Odul.Kazanan {
				items = append(items, gamedata.ItemCount{Item: k, Count: 1})
			}
		}
		if len(items) > 0 {
			w.giveOrDeliver(e.p, items, ev.cfg.Ad+" ödülü")
		}
	}
}

// clearJungle: kalan kapıları kaldırır (yaratıklar clearRules'ta silinir).
func (w *World) clearJungle(ev *eventRun) {
	if ev.jungle == nil {
		return
	}
	for _, lane := range ev.jungle.lanes {
		if lane == nil {
			continue
		}
		for i, g := range lane.gates {
			if g != nil {
				w.removeNPC(g)
				lane.gates[i] = nil
			}
		}
	}
	ev.jungle = nil
}

func (w *World) jungleSay(ev *eventRun, text string) {
	for _, e := range ev.joined {
		w.sendSystem(e.p, text)
	}
}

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
	ev := p.event
	if ev == nil || ev.jungle == nil || !jungleFaction(p.Faction) || !ev.cfg.Map.Contains(nx, nz) {
		return true
	}
	lane := ev.jungle.lanes[p.Faction]
	if jungleInside(ev.cfg, p.Faction, lane.opened, nx, nz) {
		return true
	}
	return !jungleInside(ev.cfg, p.Faction, lane.opened, p.X, p.Z)
}

// jungleInfo: şeritte görünen kısa durum.
func (w *World) jungleInfo(p *Player, ev *eventRun) string {
	jr := ev.jungle
	if jr == nil || !jungleFaction(p.Faction) {
		return ""
	}
	j := &ev.cfg.Jungle
	total := len(j.Asamalar) + 1
	stageText := func(l *jungleLane) string {
		switch {
		case l == nil || l.party == nil:
			return "yok"
		case l.opened > len(j.Asamalar):
			return "arenada"
		default:
			return fmt.Sprintf("%d. aşama", max(l.opened, 1))
		}
	}
	mine := jr.lanes[p.Faction]
	other := jr.lanes[3-p.Faction]
	var s string
	switch {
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
		if b := jr.boss; b != nil && b.MaxHP > 0 {
			pct = int(math.Ceil(float64(b.HP) * 100 / float64(b.MaxHP)))
		}
		s = fmt.Sprintf("Aşama %d/%d: Arena · %s %%%d", total, total, jr.boss.def.Ad, pct)
	}
	return s + " · Rakip: " + stageText(other)
}
