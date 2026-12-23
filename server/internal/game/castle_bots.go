package game

// Kale Savaşı denemesi: bot klanlar (testbots.go'daki botların savaş kafası) ve GM komutu /kale. Deneme savaşı gerçek
// kayıtlara, kalenin sahibine ve ödüllere dokunmaz (castleWar.test).

import (
	"fmt"
	"math"
	"strconv"
	"time"

	"mmo/internal/pb"
)

const gmCastleHelp = `Kale Savaşı denemesi:
/kale 30 — 30 sn sonra başlayan deneme savaşı: senin klanın (yoksa "Deneme Klanı") ve üç bot klan
/kale 30 5 — aynısı, savaş 5 dakika sürer
/kale 30 5 iceride — sen kalenin sahibi olarak iç avluda başlarsın
/kale bitir — deneme savaşını bitirir`

var castleBotNames = []string{"Demir Pençe", "Gece Kurtları", "Altın Şahin", "Kara Sancak"}

// gmCastle: /kale komutu.
func (w *World) gmCastle(p *Player, args []string) {
	ev := w.castleEvent()
	if ev == nil {
		w.sendSystem(p, "etkinlikler.yaml'da kale savaşı yok.")
		return
	}
	if len(args) == 0 {
		w.sendSystem(p, gmCastleHelp)
		return
	}
	now := time.Now()
	if args[0] == "bitir" {
		if ev.castle == nil || !ev.castle.test {
			w.sendSystem(p, "Süren bir deneme savaşı yok.")
			return
		}
		ev.endAt = now
		return
	}
	sec, err := strconv.Atoi(args[0])
	if err != nil || sec < 1 || sec > 600 {
		w.sendSystem(p, gmCastleHelp)
		return
	}
	if ev.phase != evIdle || w.castle.Kesin {
		w.sendSystem(p, "Gerçek Kale Savaşı'nın kadroları belli ya da bir savaş sürüyor; deneme şimdi yapılamaz.")
		return
	}
	if p.event != nil || p.duel != nil || p.Dead {
		w.sendSystem(p, "Önce içinde olduğun etkinlikten çık.")
		return
	}
	mins := ev.cfg.SureDk
	if len(args) > 1 {
		if v, err := strconv.Atoi(args[1]); err == nil && v >= 1 && v <= 180 {
			mins = v
		}
	}
	w.removeTestBots(nil)
	mine := &castleClan{Klan: -1, Asil: []int64{p.char.ID}}
	name := "Deneme Klanı"
	if c := w.clanOf(p); c != nil {
		name = c.name
		mine.Klan = c.id
		for id := range c.members {
			if id != p.char.ID && len(mine.Asil) < ev.cfg.Kale.Asil {
				mine.Asil = append(mine.Asil, id)
			}
		}
	}
	clans := []*Clan{{id: mine.Klan, name: name}}
	entries := []*castleClan{mine}
	for i := range min(3, len(ev.cfg.Kale.KapiAcilari)) {
		id := int64(-10 - i)
		clans = append(clans, &Clan{id: id, name: castleBotNames[i]})
		entries = append(entries, &castleClan{Klan: id})
	}
	ev.next = now.Add(time.Duration(sec) * time.Second)
	owner := -1
	if len(args) > 2 && args[2] == "iceride" {
		owner = 0
	} else {
		owner = 1
	}
	w.openCastleWar(ev, clans, entries, owner, true)
	ev.endAt = ev.next.Add(time.Duration(mins) * time.Minute)
	w.enterCastle(p, ev, ev.castle.sides[0], now)
	for i, s := range ev.castle.sides {
		n := ev.cfg.Kale.Asil
		if i == 0 {
			n -= len(mine.Asil)
		}
		w.castleBots(p, ev, s, n, now)
	}
	w.sendSystem(p, fmt.Sprintf("Deneme savaşı %d sn sonra başlıyor (%d dk). Gerçek kaleyi etkilemez.", sec, mins))
}

// castleBots: klana n bot ekler: altı oyun tarzı sırayla.
func (w *World) castleBots(owner *Player, ev *eventRun, s *castleSide, n int, now time.Time) {
	for i := range n {
		bb := botBuilds[i%len(botBuilds)]
		f := pb.Faction_FACTION_FIRST
		if s.id%2 == 0 {
			f = pb.Faction_FACTION_SECOND
		}
		x, z := w.castleSpot(ev, s)
		p := w.spawnBuildBot(owner, true, i, bb, f, w.data.MaxLevel, x, z, 0, 1)
		p.Name = fmt.Sprintf("%s %d", s.name, i+1)
		p.bot.noBuff = true
		s.entry.Asil = append(s.entry.Asil, p.char.ID)
		w.enterCastle(p, ev, s, now)
	}
}

const castleTowerBots = 6 // her klanın son bu kadar botu kulelere gider

// castleBotGoal: çevrede düşman yokken botun gideceği yer: kapı, taht ya da kule.
func (w *World) castleBotGoal(p *Player) {
	b := p.bot
	ev := p.event
	b.goal = nil
	if ev == nil || ev.castle == nil || ev.phase != evRunning {
		return
	}
	cw := ev.castle
	k := &ev.cfg.Kale
	spot := func(c [2]float32, r float32) *[2]float32 {
		a := float64(b.index)*2.4 + float64(p.castle.id)
		return &[2]float32{c[0] + r*float32(math.Cos(a)), c[1] + r*float32(math.Sin(a))}
	}
	inside := func(x, z float32) bool { return within(x, z, k.Orta[0], k.Orta[1], k.KapiUzaklik) }
	target := *spot(k.Orta, k.TahtYaricap*0.72)
	if b.index >= ev.cfg.Kale.Asil-castleTowerBots {
		best := float32(math.MaxFloat32)
		for i := range cw.towers {
			t := &cw.towers[i]
			if t.owner == p.castle {
				continue
			}
			if d := dist2(p.X, p.Z, t.pos[0], t.pos[1]); d < best {
				best, target = d, *spot(t.pos, k.KuleYaricap*0.72)
			}
		}
	}
	// Surun öbür tarafına ancak kapıdan: açık olan en yakını, hiçbiri açık değilse kampına en yakın kapıyı kır.
	if in := inside(p.X, p.Z); in != inside(target[0], target[1]) {
		pass := cw.throne.owner == p.castle
		var g *castleGate
		best := float32(math.MaxFloat32)
		for _, open := range []bool{true, false} {
			for _, c := range cw.gates {
				if (c.open() || pass) != open {
					continue
				}
				if d := dist2(p.X, p.Z, c.pos[0], c.pos[1]); d < best {
					g, best = c, d
				}
			}
			if g != nil {
				break
			}
		}
		side := float32(-7)
		if !in {
			side = 7
		}
		if !g.open() && !pass { // kapının önünde dur ve vur
			off := float32(b.index%5-2) * 1.1
			target = [2]float32{g.pos[0] + g.n[0]*side*0.8 - g.n[1]*off, g.pos[1] + g.n[1]*side*0.8 + g.n[0]*off}
			if within(p.X, p.Z, g.ent.X, g.ent.Z, k.KapiMenzili) {
				if p.target != g.ent.ID {
					w.handleAttack(p, &pb.AttackRequest{TargetId: g.ent.ID})
				}
				return
			}
		} else if !within(p.X, p.Z, g.pos[0], g.pos[1], 8) {
			target = [2]float32{g.pos[0] + g.n[0]*side, g.pos[1] + g.n[1]*side}
		} else { // geçidin içinden öbür yana
			target = [2]float32{g.pos[0] - g.n[0]*side*1.3, g.pos[1] - g.n[1]*side*1.3}
		}
	}
	if !within(p.X, p.Z, target[0], target[1], 1.5) {
		b.goal = &target
		if p.Mount == "" && b.mount != "" && !within(p.X, p.Z, target[0], target[1], botMountDist*2) {
			w.handleMountToggle(p, &pb.MountToggleRequest{MountId: b.mount})
		}
	}
}

// castleBotSees: bot op'u kovalar mı: yakında, surun aynı yanında ve görev yerinden çok uzakta değil.
func (w *World) castleBotSees(p, op *Player) bool {
	if !within(p.X, p.Z, op.X, op.Z, 18) {
		return false
	}
	k := &p.event.cfg.Kale
	in := func(q *Player) bool { return within(q.X, q.Z, k.Orta[0], k.Orta[1], k.KapiUzaklik) }
	return in(p) == in(op)
}
