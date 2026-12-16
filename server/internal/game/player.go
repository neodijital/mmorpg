package game

import (
	"fmt"
	"math"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

func (p *Player) fighter() fighter {
	return fighter{Level: p.Level, Attack: p.dv.Attack, Armor: p.dv.Armor, Dex: p.dv.Stats.Cev, Crit: p.dv.Crit,
		Class: p.Class, Res: p.dv.Res}
}

// recalc, seviye/özellik/ekipman değişince dövüş değerlerini yeniden hesaplar.
func (w *World) recalc(p *Player) {
	p.dv = computeDerived(w.data, p.Class, p.Level, p.alloc, p.inv)
	if p.MaxHP != p.dv.MaxHP {
		p.MaxHP = p.dv.MaxHP
		p.hpDirty = true
	}
	if p.HP > p.MaxHP {
		p.HP = p.MaxHP
		p.hpDirty = true
	}
	p.MP = min(p.MP, p.dv.MaxMP)
	p.stateDirty = true
	if wpn := p.inv.Equip[pb.EquipSlot_EQUIP_WEAPON]; wpn != p.Weapon {
		p.Weapon = wpn
		p.lookDirty = true
	}
}

// freePoints, dağıtılmamış serbest puan.
func (w *World) freePoints(p *Player) int32 {
	used := p.alloc.Guc + p.alloc.Cev + p.alloc.Zeka + p.alloc.Day
	return w.data.FreePointsTotal(p.Level) - used
}

func (w *World) playerStateMsg(p *Player) *pb.Envelope {
	return &pb.Envelope{Payload: &pb.Envelope_PlayerState{PlayerState: &pb.PlayerState{
		Level: p.Level, Exp: p.exp, ExpNext: w.data.XPNeeded(p.Level),
		Hp: p.HP, MaxHp: p.MaxHP, Mp: p.MP, MaxMp: p.dv.MaxMP, Gold: p.gold,
		Str: p.dv.Stats.Guc, Dex: p.dv.Stats.Cev, Int: p.dv.Stats.Zeka, Vit: p.dv.Stats.Day,
		FreePoints: w.freePoints(p), Attack: p.dv.Attack, Armor: p.dv.Armor, Dead: p.Dead,
		TargetId: p.target, CritChance: float32(p.dv.Crit),
	}}}
}

func (w *World) sendError(p *Player, code pb.ResultCode, msg string) {
	if p.conn != nil {
		p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_Error{Error: &pb.ErrorResponse{Result: code, Message: msg}}})
	}
}

func (w *World) sendSystem(p *Player, text string) {
	if p.conn != nil {
		p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_ChatMsg{ChatMsg: &pb.ChatMessage{
			Channel: pb.ChatChannel_CHAT_SYSTEM, Text: text}}})
	}
}

func (w *World) announce(text string) { w.announceItem(text, "") }

// announceItem, metinde geçen eşyayı da bildirir; istemci adını nadirliğinin renginde gösterir.
func (w *World) announceItem(text, itemID string) {
	msg := &pb.Envelope{Payload: &pb.Envelope_ChatMsg{ChatMsg: &pb.ChatMessage{
		Channel: pb.ChatChannel_CHAT_ANNOUNCE, Text: text, ItemId: itemID}}}
	for _, op := range w.players {
		if op.conn != nil {
			op.conn.Send(msg)
		}
	}
}

// emitCombat, bir vuruşu (x, z) çevresindeki oyunculara bu tick'in sonunda gönderilmek üzere kaydeder.
func (w *World) emitCombat(attacker, target uint32, skill string, amount int32, kind pb.CombatKind, x, z float32) {
	ev := &pb.CombatEvent{AttackerId: attacker, TargetId: target, SkillId: skill, Amount: amount, Kind: kind}
	w.grid.ForEachNear(x, z, viewRadiusCells, func(e *Entity) {
		if e.Kind == KindPlayer {
			if op := w.players[e.ID]; op != nil && op.conn != nil {
				op.pendingCombat = append(op.pendingCombat, ev)
			}
		}
	})
}

// ---- Can, ölüm, dirilme ----

func (w *World) damagePlayer(p *Player, amount int32, now time.Time) {
	if p.Dead {
		return
	}
	p.HP = max(0, p.HP-amount)
	w.dismount(p, now) // hasar alan binekten iner
	p.hpDirty = true
	p.stateDirty = true
	p.lastCombat = now
	if p.HP == 0 {
		w.killPlayer(p)
	}
}

func (w *World) killPlayer(p *Player) {
	o := w.data.Genel.Olum
	p.Dead = true
	w.dismount(p, time.Now())
	p.Moving = false
	p.dirty = true
	p.target = 0
	p.stateDirty = true
	msg := "Öldün."
	if p.Level >= o.CezaBaslangicSeviyes && o.XPKayipOrani > 0 {
		loss := int64(math.Round(float64(w.data.XPNeeded(p.Level)) * o.XPKayipOrani))
		loss = min(loss, p.exp)
		if loss > 0 {
			p.exp -= loss
			msg += fmt.Sprintf(" %d XP kaybettin.", loss)
		}
	}
	if o.GoldKayipOrani > 0 && p.gold > 0 {
		loss := int64(math.Round(float64(p.gold) * o.GoldKayipOrani))
		if loss > 0 {
			p.gold -= loss
			msg += fmt.Sprintf(" %d Gold kaybettin.", loss)
		}
	}
	w.sendSystem(p, msg)
}

func (w *World) handleRevive(p *Player) {
	if !p.Dead {
		return
	}
	o := w.data.Genel.Olum
	p.Dead = false
	p.HP = max(1, int32(math.Round(float64(p.MaxHP)*o.DirilmeHPOrani)))
	p.MP = int32(math.Round(float64(p.dv.MaxMP) * o.DirilmeMPOrani))
	p.hpDirty = true
	p.stateDirty = true
	x, z := w.homePoint(p.X, p.Z) // öldüğü haritanın dönüş noktası (şehirde öldüyse şehir)
	w.teleport(p, x+float32(w.rng.Float64()*4-2), z+float32(w.rng.Float64()*4-2))
}

func (w *World) teleport(p *Player, x, z float32) {
	p.X, p.Z = w.grid.Clamp(x, z)
	p.Moving = false
	p.dirty = true
	w.grid.Moved(&p.Entity)
	p.lastMove = time.Now()
	w.correct(p)
}

// ---- Ödüller ----

func (w *World) rewardKill(p *Player, m *Monster) {
	def := m.def
	xp := greyXP(w.data, m.xp, p.Level, m.Level)
	gold := def.Gold[0]
	if def.Gold[1] > def.Gold[0] {
		gold += w.rng.Int64N(def.Gold[1] - def.Gold[0] + 1)
	}
	gold = int64(math.Round(float64(gold) * m.goldMul))
	w.sendSystem(p, fmt.Sprintf("%s öldü: +%d XP", def.Ad, xp))
	w.addXP(p, xp)
	w.questKill(p, def.Kod)

	got := w.rollDrops(p, m)
	for _, ic := range got {
		it := w.data.Items[ic.Item]
		if it.Nadir || it.Unique {
			kind := "nadir"
			if it.Unique {
				kind = "unique"
			}
			w.announceItem(fmt.Sprintf("%s, %s'den %s eşya düşürdü: %s!", p.Name, def.Ad, kind, it.Ad), it.Kod)
			w.log.Info(kind+" eşya", "oyuncu", p.Name, "esya", it.Kod, "canavar", def.Kod)
		}
	}
	w.dropChest(p, m, gold, got)
	p.stateDirty = true
}

func (w *World) addXP(p *Player, xp int64) {
	if p.Level >= w.data.MaxLevel {
		return
	}
	p.exp += xp
	leveled := false
	for p.Level < w.data.MaxLevel && p.exp >= w.data.XPNeeded(p.Level) {
		p.exp -= w.data.XPNeeded(p.Level)
		p.Level++
		leveled = true
	}
	if p.Level >= w.data.MaxLevel {
		p.exp = 0
	}
	if leveled {
		w.recalc(p)
		p.HP, p.MP = p.MaxHP, p.dv.MaxMP
		p.hpDirty = true
		w.sendSystem(p, fmt.Sprintf("Tebrikler! %d. seviyeye ulaştın. %d serbest puanın var.", p.Level, w.freePoints(p)))
	}
	p.stateDirty = true
}

// ---- Saldırı ----

func (w *World) handleAttack(p *Player, req *pb.AttackRequest) {
	if p.Dead {
		return
	}
	if req.TargetId == 0 {
		p.target = 0
		p.stateDirty = true
		return
	}
	m := w.monsters[req.TargetId]
	if m == nil || m.Dead {
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, "geçersiz hedef")
		return
	}
	w.dismount(p, time.Now()) // saldıran binekten iner
	p.target = m.ID
	p.stateDirty = true
}

func (w *World) attackRange(p *Player, base float64, m *Monster) float32 {
	return float32(base+w.data.Genel.Dovus.MenzilPayi) + m.radius()
}

// updatePlayerCombat: otomatik saldırı ve yenilenme (her tick).
func (w *World) updatePlayerCombat(p *Player, now time.Time) {
	if p.Dead {
		return
	}
	if p.target != 0 {
		m := w.monsters[p.target]
		if m == nil || m.Dead {
			p.target = 0
			p.stateDirty = true
		} else if now.After(p.nextAttack) && within(p.X, p.Z, m.X, m.Z, w.attackRange(p, w.data.Classes[p.Class].Menzil, m)) {
			cl := w.data.Classes[p.Class]
			p.nextAttack = now.Add(time.Duration(cl.SaldiriAraligi * float64(time.Second)))
			p.lastCombat = now
			amount, kind := rollHit(w.data, w.rng, p.fighter(), m.fighter(), 1, 0, "")
			w.emitCombat(p.ID, m.ID, "", amount, kind, m.X, m.Z)
			if kind != pb.CombatKind_MISS {
				w.damageMonster(m, p, amount, now)
			} else if m.state == mIdle {
				m.state, m.target = mChase, p.ID
			}
		}
	}
	// Yenilenme
	y := w.data.Genel.Yenilenme
	if now.Sub(p.lastCombat).Seconds() >= y.DovusDisiSure && now.After(p.nextRegen) {
		p.nextRegen = now.Add(time.Duration(y.Aralik * float64(time.Second)))
		if p.HP < p.MaxHP {
			p.HP = min(p.MaxHP, p.HP+max(1, int32(math.Round(float64(p.MaxHP)*y.HPOrani))))
			p.hpDirty, p.stateDirty = true, true
		}
		if p.MP < p.dv.MaxMP {
			p.MP = min(p.dv.MaxMP, p.MP+max(1, int32(math.Round(float64(p.dv.MaxMP)*y.MPOrani))))
			p.stateDirty = true
		}
	}
}

// ---- Skill ----

func (w *World) handleUseSkill(p *Player, req *pb.UseSkillRequest) {
	now := time.Now()
	sk := w.data.Skills[req.SkillId]
	switch {
	case p.Dead:
		w.sendError(p, pb.ResultCode_ERR_DEAD, "ölüyken skill kullanılamaz")
		return
	case sk == nil || sk.Class != p.Class:
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "bu skill senin sınıfına ait değil")
		return
	case p.Level < sk.Seviye:
		w.sendError(p, pb.ResultCode_ERR_LEVEL_TOO_LOW, fmt.Sprintf("%s için %d. seviye gerekli", sk.Ad, sk.Seviye))
		return
	case now.Before(p.gcdUntil) || now.Before(p.cooldowns[sk.Kod]):
		w.sendError(p, pb.ResultCode_ERR_COOLDOWN, sk.Ad+" henüz hazır değil")
		return
	case p.MP < sk.MP:
		w.sendError(p, pb.ResultCode_ERR_NOT_ENOUGH_MP, "yeterli MP yok")
		return
	}
	targetID := req.TargetId
	if targetID == 0 {
		targetID = p.target
	}
	rng := float32(sk.Menzil + w.data.Genel.Dovus.MenzilPayi)

	switch sk.Tur {
	case gamedata.SkillDamage:
		var center *Monster
		if sk.Alan != gamedata.AreaAroundSelf {
			center = w.monsters[targetID]
			if center == nil || center.Dead {
				w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, "önce bir hedef seç")
				return
			}
			if !within(p.X, p.Z, center.X, center.Z, rng+center.radius()) {
				w.sendError(p, pb.ResultCode_ERR_OUT_OF_RANGE, "hedef çok uzak")
				return
			}
		}
		w.spendSkill(p, sk, now)
		hit := func(m *Monster) {
			amount, kind := rollHit(w.data, w.rng, p.fighter(), m.fighter(), sk.Carpan, sk.EkKritik, sk.Element)
			w.emitCombat(p.ID, m.ID, sk.Kod, amount, kind, m.X, m.Z)
			if kind != pb.CombatKind_MISS {
				w.damageMonster(m, p, amount, now)
			} else if m.state == mIdle {
				m.state, m.target = mChase, p.ID
			}
		}
		switch sk.Alan {
		case gamedata.AreaSingle:
			hit(center)
		default:
			cx, cz := p.X, p.Z
			if center != nil {
				cx, cz = center.X, center.Z
			}
			r := float32(sk.Yaricap)
			var hits []*Monster
			w.grid.ForEachNear(cx, cz, 1, func(e *Entity) {
				if e.Kind == KindMonster {
					if m := w.monsters[e.ID]; m != nil && !m.Dead && within(cx, cz, m.X, m.Z, r+m.radius()) {
						hits = append(hits, m)
					}
				}
			})
			for _, m := range hits {
				hit(m)
			}
		}
		if center != nil {
			p.target = center.ID
			p.stateDirty = true
		}

	case gamedata.SkillHeal:
		var targets []*Player
		if sk.Alan == gamedata.AreaSingle {
			t := w.players[targetID]
			if t == nil || t.Dead || t.Faction != p.Faction {
				t = p // hedef dost oyuncu değilse kendini iyileştirir
			}
			if !within(p.X, p.Z, t.X, t.Z, rng) {
				w.sendError(p, pb.ResultCode_ERR_OUT_OF_RANGE, "hedef çok uzak")
				return
			}
			targets = []*Player{t}
		} else {
			r := float32(sk.Yaricap)
			w.grid.ForEachNear(p.X, p.Z, 1, func(e *Entity) {
				if e.Kind == KindPlayer {
					if t := w.players[e.ID]; t != nil && !t.Dead && t.Faction == p.Faction && within(p.X, p.Z, t.X, t.Z, r) {
						targets = append(targets, t)
					}
				}
			})
		}
		w.spendSkill(p, sk, now)
		amount := max(1, int32(math.Round(float64(p.dv.Attack)*sk.Carpan)))
		for _, t := range targets {
			healed := min(amount, t.MaxHP-t.HP)
			t.HP += healed
			t.hpDirty, t.stateDirty = true, true
			w.emitCombat(p.ID, t.ID, sk.Kod, amount, pb.CombatKind_HEAL, t.X, t.Z)
		}
	}
}

func (w *World) spendSkill(p *Player, sk *gamedata.Skill, now time.Time) {
	w.dismount(p, now)
	p.MP -= sk.MP
	cd := time.Duration(sk.Bekleme * float64(time.Second))
	p.cooldowns[sk.Kod] = now.Add(cd)
	p.gcdUntil = now.Add(time.Duration(w.data.Genel.Dovus.OrtakBekleme * float64(time.Second)))
	p.lastCombat = now
	p.stateDirty = true
	if p.conn != nil {
		p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_SkillUsed{SkillUsed: &pb.SkillUsed{
			SkillId: sk.Kod, CooldownMs: int32(cd.Milliseconds())}}})
	}
}

// ---- Özellik puanı ----

func (w *World) handleAddStat(p *Player, req *pb.AddStatRequest) {
	n := req.Amount
	if n <= 0 || n > w.freePoints(p) {
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "yeterli serbest puan yok")
		return
	}
	switch req.Stat {
	case pb.StatType_STAT_STR:
		p.alloc.Guc += n
	case pb.StatType_STAT_DEX:
		p.alloc.Cev += n
	case pb.StatType_STAT_INT:
		p.alloc.Zeka += n
	case pb.StatType_STAT_VIT:
		p.alloc.Day += n
	default:
		return
	}
	w.recalc(p)
}
