package game

// Haftalık Sınır Savaşı (kurgu 16.2, Yavuz kararı 16.12.2026; veri: etkinlikler.yaml → tur: sinir).
// Saatli etkinliklerin (events.go) bir türüdür ama davet yoktur: başlayınca geçit listesinde War Camp Area çıkar,
// isteyen girer ve ırkının kampında başlar. Haritada bayraklar vardır; bir bayrağın yanında yalnız bir ırk
// ele_gecirme_sn durunca bayrak onun olur, tutulan her bayrak dakikada dakika_puani verir. Süre bitince puanı
// yüksek ırk kazanır ve kazanan_bonus_saat boyunca kazanan_xp_bonusu kadar fazla XP alır. Savaşta sayıca az olan
// ırkın oyuncuları az_irk_savunma kadar fazla savunma alır. Harita PvP haritasıdır (pvp.go kuralları geçerli).

import (
	"encoding/json"
	"fmt"
	"math"
	"strings"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
	"mmo/internal/store"
)

const flagTypeID = "bayrak"

// borderFlag, Sınır Savaşı haritasındaki bir bayrak.
type borderFlag struct {
	cfg      *gamedata.Bayrak
	ent      *Entity
	owner    pb.Faction // bayrağı tutan ırk (yoksa NONE)
	capBy    pb.Faction // ele geçirmeye çalışan ırk
	capSince int        // capBy'nin bayrağın yanında tek başına durduğu saniye
}

// raceBonus: Sınır Savaşı'nı kazanan ırkın XP bonusu (world_state'te saklanır).
type raceBonus struct {
	Faction int32     `json:"irk"`
	Rate    float64   `json:"oran"`
	Until   time.Time `json:"bitis"`
}

const worldKeyBorderBonus = "sinir_savasi_bonus"

func factionName(f pb.Faction) string {
	switch f {
	case pb.Faction_FACTION_FIRST:
		return "İnsanlar"
	case pb.Faction_FACTION_SECOND:
		return "Elfler"
	}
	return "Kimse"
}

// borderEventFor, haritası h olan Sınır Savaşı etkinliği (yoksa nil).
func (w *World) borderEventFor(h *gamedata.Harita) *eventRun {
	for _, ev := range w.timedEvents {
		if ev.cfg.Tur == "sinir" && ev.cfg.Map == h {
			return ev
		}
	}
	return nil
}

// startBorder: davet yok, savaş hemen başlar ve bayraklar dikilir.
func (w *World) startBorder(ev *eventRun, now time.Time) {
	ev.phase = evRunning
	ev.endAt = now.Add(time.Duration(ev.cfg.SureDk) * time.Minute)
	ev.raceScore = [3]int64{}
	ev.nextMinute = now.Add(time.Minute)
	ev.minority = pb.Faction_FACTION_NONE
	clear(ev.score)
	ev.fought = map[int64]int{}
	sv := &ev.cfg.Sinir
	for i := range sv.Bayraklar {
		b := &sv.Bayraklar[i]
		w.nextID++
		e := &Entity{ID: w.nextID, Kind: KindNPC, Name: b.Ad, TypeID: flagTypeID,
			X: ev.cfg.Map.OffX + b.X, Z: b.Z, HP: 1, MaxHP: 1, Level: 1, cell: -1}
		w.npcs[e.ID] = e
		w.grid.Add(e)
		ev.flags = append(ev.flags, &borderFlag{cfg: b, ent: e})
	}
	ev.dirty = true
	w.eventAnnounce(ev, fmt.Sprintf("%s başladı! Katılmak için bir geçide dokun ve %s'yı seç (en az %d. seviye). %d dakika sürecek.",
		ev.cfg.Ad, ev.cfg.Map.Ad, ev.cfg.MinSeviye, ev.cfg.SureDk))
	w.log.Info("sınır savaşı başladı", "etkinlik", ev.cfg.Ad)
}

// joinBorder: geçitten gelen oyuncu savaşa katılır; bitince (bx, bz)'ye (girdiği geçide) döner.
func (w *World) joinBorder(p *Player, ev *eventRun, bx, bz float32) {
	if p.char == nil {
		return
	}
	ev.joined[p.char.ID] = &eventEntry{p: p, backX: bx, backZ: bz, order: len(ev.joined)}
	p.event = ev
	ev.dirty = true
	w.updateMinority(ev)
	w.sendNews(p, fmt.Sprintf("%s'na geldin. Bayrakların yanında dur, ele geçir ve koru. Savaş %s'de bitiyor; bitince girdiğin geçide döneceksin.",
		ev.cfg.Map.Ad, ev.endAt.In(istanbul).Format("15:04")))
}

// updateMinority: savaştaki ırk sayılarına göre sayıca az olan ırk (eşitse ya da bir ırk hiç yoksa yok).
func (w *World) updateMinority(ev *eventRun) {
	var n [3]int
	for _, e := range ev.joined {
		if f := e.p.Faction; f == pb.Faction_FACTION_FIRST || f == pb.Faction_FACTION_SECOND {
			n[f]++
		}
	}
	m := pb.Faction_FACTION_NONE
	switch {
	case n[1] > 0 && n[2] > 0 && n[1] < n[2]:
		m = pb.Faction_FACTION_FIRST
	case n[1] > 0 && n[2] > 0 && n[2] < n[1]:
		m = pb.Faction_FACTION_SECOND
	}
	if m != ev.minority {
		ev.minority = m
		ev.dirty = true
		for _, e := range ev.joined {
			e.p.stateDirty = true
		}
	}
}

// borderDefense: oyuncunun Sınır Savaşı savunma çarpanı (sayıca az olan ırka bonus).
func (p *Player) borderDefense() float64 {
	ev := p.event
	if ev == nil || ev.cfg.Tur != "sinir" || ev.phase != evRunning || ev.minority == pb.Faction_FACTION_NONE || ev.minority != p.Faction {
		return 1
	}
	return 1 + ev.cfg.Sinir.AzIrkSavunma
}

// runBorder saniyede bir: bayrakları ve puanları günceller.
func (w *World) runBorder(ev *eventRun, now time.Time) {
	sv := &ev.cfg.Sinir
	w.updateMinority(ev)
	w.countFighters(ev)
	for _, f := range ev.flags {
		var near [3]int
		for _, e := range ev.joined {
			p := e.p
			if p.Dead || (p.Faction != pb.Faction_FACTION_FIRST && p.Faction != pb.Faction_FACTION_SECOND) {
				continue
			}
			if within(p.X, p.Z, f.ent.X, f.ent.Z, sv.BayrakYaricap) {
				near[p.Faction]++
			}
		}
		var alone pb.Faction
		switch {
		case near[1] > 0 && near[2] == 0:
			alone = pb.Faction_FACTION_FIRST
		case near[2] > 0 && near[1] == 0:
			alone = pb.Faction_FACTION_SECOND
		case near[1] > 0 && near[2] > 0:
			continue // çekişmeli: sayaç durur
		}
		if alone == pb.Faction_FACTION_NONE || alone == f.owner {
			f.capBy, f.capSince = pb.Faction_FACTION_NONE, 0
			continue
		}
		if f.capBy != alone {
			f.capBy, f.capSince = alone, 0
		}
		f.capSince++
		if f.capSince >= sv.EleGecirmeSn {
			f.owner = alone
			f.capBy, f.capSince = pb.Faction_FACTION_NONE, 0
			f.ent.Name = fmt.Sprintf("%s (%s)", f.cfg.Ad, factionName(alone))
			f.ent.Faction = alone // istemci bezi ırkın renginde çizer
			f.ent.lookDirty = true
			ev.dirty = true
			w.borderSay(ev, fmt.Sprintf("%s, %s'nı ele geçirdi!", factionName(alone), f.cfg.Ad))
		}
	}
	for !now.Before(ev.nextMinute) {
		ev.nextMinute = ev.nextMinute.Add(time.Minute)
		for _, f := range ev.flags {
			if f.owner != pb.Faction_FACTION_NONE {
				ev.raceScore[f.owner] += sv.DakikaPuani
				ev.dirty = true
			}
		}
	}
}

// countFighters: kampının dışında ve hayatta olan her savaşçının süresini bir saniye artırır (kampta bekleyen kutu almasın).
func (w *World) countFighters(ev *eventRun) {
	need := ev.cfg.Sinir.OdulDk * 60
	for id, e := range ev.joined {
		cx, cz := ev.cfg.Map.Camp(int32(e.p.Faction))
		if e.p.Dead || within(e.p.X, e.p.Z, cx, cz, ev.cfg.Sinir.KampYaricap) {
			continue
		}
		ev.fought[id]++
		if ev.fought[id] == need && ev.cfg.Odul.Herkes != "" {
			w.sendNews(e.p, "Savaş ödülünü hak ettin. Kutunu almak için savaşın sonuna kadar kal.")
		}
	}
}

// rewardBorder: savaşın sonunda orada olan ve yeterince savaşan herkese "herkes", kazanan ırka ayrıca "kazanan" kutuları.
func (w *World) rewardBorder(ev *eventRun, win pb.Faction) {
	need := ev.cfg.Sinir.OdulDk
	for id, e := range ev.joined {
		if w.players[e.p.ID] != e.p {
			continue
		}
		if ev.fought[id] < need*60 {
			w.sendSystem(e.p, fmt.Sprintf("%s ödülü için kampın dışında en az %d dakika savaşmalıydın (%d dk).", ev.cfg.Ad, need, ev.fought[id]/60))
			continue
		}
		var items []gamedata.ItemCount
		if ev.cfg.Odul.Herkes != "" {
			items = addItem(items, ev.cfg.Odul.Herkes)
		}
		if win != pb.Faction_FACTION_NONE && e.p.Faction == win {
			for _, k := range ev.cfg.Odul.Kazanan {
				items = addItem(items, k)
			}
		}
		if len(items) > 0 {
			w.giveOrDeliver(e.p, items, ev.cfg.Ad+" ödülü")
		}
	}
}

// borderSay: savaştakilere sistem mesajı.
func (w *World) borderSay(ev *eventRun, text string) {
	for _, e := range ev.joined {
		w.sendNews(e.p, text)
	}
}

// borderInfo: şeritte görünen kısa durum.
func (w *World) borderInfo(p *Player, ev *eventRun) string {
	var flags []string
	for _, f := range ev.flags {
		o := "boş"
		if f.owner != pb.Faction_FACTION_NONE {
			o = factionName(f.owner)
		}
		flags = append(flags, f.cfg.Ad+": "+o)
	}
	s := fmt.Sprintf("İnsanlar %d · Elfler %d · %s", ev.raceScore[1], ev.raceScore[2], strings.Join(flags, " · "))
	if b := p.borderDefense(); b > 1 {
		s += fmt.Sprintf(" · Sayıca azsınız: +%%%d savunma", int(math.Round((b-1)*100)))
	}
	return s
}

// finishBorder: kazanan ırkı duyurur ve XP bonusunu başlatır (finishEvent içinde, herkes dönmeden önce).
func (w *World) finishBorder(ev *eventRun, now time.Time) {
	sv := &ev.cfg.Sinir
	a, b := ev.raceScore[1], ev.raceScore[2]
	var win pb.Faction
	switch {
	case a > b:
		win = pb.Faction_FACTION_FIRST
	case b > a:
		win = pb.Faction_FACTION_SECOND
	}
	if win == pb.Faction_FACTION_NONE {
		w.eventAnnounce(ev, fmt.Sprintf("%s berabere bitti (%d - %d).", ev.cfg.Ad, a, b))
	} else {
		w.eventAnnounce(ev, fmt.Sprintf("%s'nı %s kazandı (İnsanlar %d - Elfler %d)! %s %d saat %%%d fazla XP alacak.",
			ev.cfg.Ad, factionName(win), a, b, factionName(win), int(sv.KazananBonusSaat), int(math.Round(sv.KazananXPBonusu*100))))
		w.setRaceBonus(raceBonus{Faction: int32(win), Rate: sv.KazananXPBonusu,
			Until: now.Add(time.Duration(sv.KazananBonusSaat * float64(time.Hour)))})
	}
	w.rewardBorder(ev, win)
	w.log.Info("sınır savaşı bitti", "insan", a, "elf", b, "kazanan", factionName(win))
	for _, f := range ev.flags {
		w.removeNPC(f.ent)
	}
	ev.flags = nil
	ev.minority = pb.Faction_FACTION_NONE
}

func (w *World) setRaceBonus(b raceBonus) {
	w.raceBonus = b
	v, _ := json.Marshal(b)
	w.saver.Market(&store.MarketOp{WorldState: []store.WorldKV{{Key: worldKeyBorderBonus, Value: v}}})
}

// xpWithBonus: Sınır Savaşı'nı kazanan ırkın canavar XP'si bonuslu; dinlenme payı varsa o da eklenir (hedef.go).
func (w *World) xpWithBonus(p *Player, xp int64, now time.Time) int64 {
	b := w.raceBonus
	if b.Rate > 0 && int32(p.Faction) == b.Faction && now.Before(b.Until) {
		xp = int64(math.Round(float64(xp) * (1 + b.Rate)))
	}
	return xp + w.dinlenmeXP(p, xp)
}

// LoadWorldState, açılışta kalıcı dünya durumunu (Sınır Savaşı bonusu, PvP unvanları, boss saatleri) yükler (Run'dan önce).
func (w *World) LoadWorldState(kv map[string][]byte) {
	if v := kv[worldKeyBorderBonus]; len(v) > 0 {
		_ = json.Unmarshal(v, &w.raceBonus)
	}
	w.loadPvPAwards(kv)
	w.loadKule(kv)
	w.loadDuel(kv)
	w.loadCastle(kv)
	w.loadBossPlans(kv, time.Now())
}
