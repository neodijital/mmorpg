package game

import (
	"fmt"
	"math"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

func (p *Player) fighter() fighter {
	now := time.Now()
	def := p.borderDefense() // Sınır Savaşı'nda sayıca az olan ırk
	lv, class := p.Level, p.Class
	if p.duel != nil { // Düello Sezonu: sınıfsız, herkes aynı seviyede (duel.go)
		lv, class = p.duelLevel, pb.CharacterClass_CLASS_NONE
	}
	crit := p.dv.Crit
	if g := p.lutfu(); g != nil {
		crit += g.d(gamedata.LutufKritik) / 100
	}
	return fighter{Level: lv, Dex: p.dv.Stats.Cev, Crit: crit, Class: class, Res: p.dv.Res.scaled(def),
		Attack:   int32(math.Round(float64(p.dv.Attack) * p.fx.mul(gamedata.FxAttack, now))),
		PhysMul:  p.physMul(now),
		Armor:    int32(math.Round(float64(p.dv.Armor) * p.fx.mul(gamedata.FxArmor, now) * def)),
		Miss:     p.fx.sum(gamedata.FxBlind, now),
		SpellMul: p.fx.mul(gamedata.FxSpell, now)}
}

// physMul: Atak SC'nin fiziksel vuruş çarpanı. Savaş Narası (saldırı +%10, Attack'a girer) ile üst üste binmez
// (Yavuz isteği 18.12.2026): ikisi birlikteyken yalnız büyüğü sayılır, Narası zaten Attack'ta olduğu için Atak SC
// yalnız aradaki farkı ekler.
func (p *Player) physMul(now time.Time) float64 {
	return 1 + max(0, p.fx.buffSum(gamedata.BuffAtak, now)-p.fx.sumPos(gamedata.FxAttack, now))
}

// recalc, seviye/özellik/ekipman değişince dövüş değerlerini yeniden hesaplar.
func (w *World) recalc(p *Player) {
	now := time.Now()
	mods := statMods{
		vitMul:   p.fx.mul(gamedata.FxVitality, now),
		hpAdd:    int32(math.Round(p.fx.buffSum(gamedata.BuffCan, now))),
		armorAdd: int32(math.Round(p.fx.buffSum(gamedata.BuffDefans, now))),
		gm:       p.gm,
	}
	w.addCostumeMods(p, &mods, now)
	p.dv = computeDerived(w.data, p.Class, p.Level, p.alloc, p.inv, mods)
	p.statInfo = w.statPreview(p, mods)
	if p.duel != nil {
		// Düello Sezonu: karakterin sınıfı, seviyesi, ekipmanı ve buff'ları yok sayılır; herkes duello.yaml →
		// degerler ile dövüşür (görünüşü değişmez).
		p.dv = w.duelDerived()
		p.duelLevel = w.data.Duel.Degerler.Seviye
	}
	if p.hire != nil { // kiralık bot oyuncudan zayıftır
		w.weakenHire(&p.dv)
	}
	if g := p.lutfu(); g != nil {
		p.dv.MaxHP = max(1, int32(math.Round(float64(p.dv.MaxHP)*g.can())))
	}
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
	wpn, plus := p.inv.Equip[pb.EquipSlot_EQUIP_WEAPON], int32(p.inv.EquipPlus[pb.EquipSlot_EQUIP_WEAPON])
	if wpn != p.Weapon || plus != p.WeaponPlus {
		p.Weapon, p.WeaponPlus = wpn, plus
		p.lookDirty = true
	}
	if gear := append(gearLook(p.inv), w.costumeLook(p, now)...); !sameGear(gear, p.Gear) {
		p.Gear = gear
		p.lookDirty = true
	}
}

// gearLook, silah dışındaki takılı eşyaların görünüş listesi (EntityInfo.gear); hiçbiri yoksa nil.
func gearLook(inv *Inventory) []*pb.EquippedItem {
	var out []*pb.EquippedItem
	for slot := pb.EquipSlot(1); int(slot) < len(inv.Equip); slot++ {
		if slot == pb.EquipSlot_EQUIP_WEAPON || inv.Equip[slot] == "" {
			continue
		}
		out = append(out, &pb.EquippedItem{Slot: slot, ItemId: inv.Equip[slot], Plus: int32(inv.EquipPlus[slot])})
	}
	return out
}

func sameGear(a, b []*pb.EquippedItem) bool {
	if len(a) != len(b) {
		return false
	}
	for i := range a {
		if a[i].Slot != b[i].Slot || a[i].ItemId != b[i].ItemId || a[i].Plus != b[i].Plus {
			return false
		}
	}
	return true
}

// freePoints, dağıtılmamış serbest puan.
// Düello maçında 0: maçta karakterin kendi puanları yok sayılır (değerler duelDerived), uyarı da çıkmaz.
func (w *World) freePoints(p *Player) int32 {
	if p.duel != nil {
		return 0
	}
	used := p.alloc.Guc + p.alloc.Cev + p.alloc.Zeka + p.alloc.Day
	return w.data.FreePointsTotal(p.Level) - used
}

func (w *World) playerStateMsg(p *Player) *pb.Envelope {
	var pvpWeekPts, pvpTotal int64
	if p.progress != nil && p.progress.PvP != nil {
		if p.progress.PvP.Week == PvPWeek(time.Now()) {
			pvpWeekPts = p.progress.PvP.WeekPoints
		}
		pvpTotal = p.progress.PvP.Total
	}
	return &pb.Envelope{Payload: &pb.Envelope_PlayerState{PlayerState: &pb.PlayerState{
		PvpWeek: pvpWeekPts, PvpTotal: pvpTotal,
		Level: p.Level, Exp: p.exp, ExpNext: w.data.XPNeeded(p.Level),
		Hp: p.HP, MaxHp: p.MaxHP, Mp: p.MP, MaxMp: p.dv.MaxMP, Gold: p.gold,
		Str: p.dv.Stats.Guc, Dex: p.dv.Stats.Cev, Int: p.dv.Stats.Zeka, Vit: p.dv.Stats.Day,
		FreePoints: w.freePoints(p), Attack: p.dv.Attack, Armor: p.dv.Armor, Dead: p.Dead,
		TargetId: p.target, CritChance: float32(p.dv.Crit), Effects: p.Effects, EffectMs: msLeft(p.EffectEnds),
		StatInfo: p.statInfo, StatCap: w.data.Genel.Stat.Sinir, StatResetPrice: w.data.Genel.Stat.ResetPrice(p.Level),
		HealPower: p.dv.HealPower, EffectPausedMs: msLeft(p.EffectPaused),
		SlowPct:  int32(math.Round((1 - p.fx.mul(gamedata.FxSlow, time.Now())*p.lutufHiz()) * 100)),
		RestedXp: w.dinlenmePayi(p),
		Title:    p.Title,
	}}}
}

func (w *World) sendError(p *Player, code pb.ResultCode, msg string) {
	if p.conn != nil {
		p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_Error{Error: &pb.ErrorResponse{Result: code, Message: msg}}})
	}
}

// sendSystem, oyuncunun kendi işiyle ilgili bilgi satırı (alınan Gold, eşya, buff, hata...). İstemci bunu sohbete değil
// yanındaki bilgi kutusuna yazar (0.145.0); etkinlik haberi için sendNews.
func (w *World) sendSystem(p *Player, text string) {
	if p.conn != nil {
		p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_ChatMsg{ChatMsg: &pb.ChatMessage{
			Channel: pb.ChatChannel_CHAT_SYSTEM, Text: text}}})
	}
}

// sendNews, tek oyuncuya giden etkinlik haberi (dalga, tur, maç saati...): istemci sohbette gösterir.
func (w *World) sendNews(p *Player, text string) {
	if p.conn != nil {
		p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_ChatMsg{ChatMsg: &pb.ChatMessage{
			Channel: pb.ChatChannel_CHAT_SYSTEM, Text: text, News: true}}})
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
	w.emitCombatEv(&pb.CombatEvent{AttackerId: attacker, TargetId: target, SkillId: skill, Amount: amount, Kind: kind}, x, z)
}

// emitCombatEv, hazır vuruş olayını (ör. resisted işaretli büyü) çevredekilere kaydeder.
func (w *World) emitCombatEv(ev *pb.CombatEvent, x, z float32) {
	inst := w.instOf(ev.AttackerId)
	if inst == 0 {
		inst = w.instOf(ev.TargetId)
	}
	w.grid.ForEachNear(inst, x, z, viewRadiusCells, func(e *Entity) {
		if e.Kind == KindPlayer {
			if op := w.players[e.ID]; op != nil && op.conn != nil {
				op.pendingCombat = append(op.pendingCombat, ev)
			}
		}
	})
}

// emitArea, yere atılan alan skill'ini (efekt için) çevredeki oyunculara bu tick'in sonunda gönderir.
func (w *World) emitArea(caster uint32, skill string, x, z float32) {
	ev := &pb.AreaCast{CasterId: caster, SkillId: skill, Center: &pb.Vec2{X: x, Z: z}}
	w.grid.ForEachNear(w.instOf(caster), x, z, viewRadiusCells, func(e *Entity) {
		if e.Kind == KindPlayer {
			if op := w.players[e.ID]; op != nil && op.conn != nil {
				op.pendingAreas = append(op.pendingAreas, ev)
			}
		}
	})
}

// emitArrow: yaydan çıkan bir okun uçuşu (efekt için): oyuncudan (x, z)'ye. target değdiği varlık (0: boşa gitti).
// Vuruşun kendisi ayrıca CombatEvent olarak gelir.
func (w *World) emitArrow(p *Player, skill string, x, z float32, target uint32) {
	ev := &pb.ArrowShot{CasterId: p.ID, SkillId: skill, From: &pb.Vec2{X: p.X, Z: p.Z}, To: &pb.Vec2{X: x, Z: z}, TargetId: target}
	w.grid.ForEachNear(p.inst, p.X, p.Z, viewRadiusCells, func(e *Entity) {
		if e.Kind == KindPlayer {
			if op := w.players[e.ID]; op != nil && op.conn != nil {
				op.pendingArrows = append(op.pendingArrows, ev)
			}
		}
	})
}

// emitCast: bir skill kullanıldı ya da iksir içildi (yalnız görsel; istemci klibi ve iksir efektini başlatır).
// Kullananın kendisi dahil çevredeki oyunculara bu tick'in sonunda gider.
func (w *World) emitCast(p *Player, skill, item string, target uint32) {
	p.poseBitir()
	ev := &pb.SkillCast{CasterId: p.ID, SkillId: skill, ItemId: item, TargetId: target}
	w.grid.ForEachNear(p.inst, p.X, p.Z, viewRadiusCells, func(e *Entity) {
		if e.Kind == KindPlayer {
			if op := w.players[e.ID]; op != nil && op.conn != nil {
				op.pendingCasts = append(op.pendingCasts, ev)
			}
		}
	})
}

// ---- Can, ölüm, dirilme ----

func (w *World) damagePlayer(p *Player, amount int32, now time.Time) {
	if p.Dead || p.loading(now) {
		return
	}
	amount = w.absorbDamage(p, amount, now)
	p.HP = max(0, p.HP-amount)
	// Hasar binekten indirmez (Yavuz 26.12.2026): yalnız saldırınca, skill kullanınca ya da ölünce inilir.
	p.hpDirty = true
	p.stateDirty = true
	p.lastCombat = now
	p.poseBitir()
	if p.HP == 0 && p.duel != nil {
		w.duelKO(p) // Düello Sezonu: maç biter; ölüm cezası, PvP puanı yok
		return
	}
	if p.HP == 0 && p.olmez {
		p.HP = p.MaxHP
		return
	}
	if p.HP == 0 && w.kuleOf(p) != nil {
		if !w.lutufSonNefes(p) {
			w.kuleYenildi(p, now) // kulede ölüm yok: çıkış biter
		}
		return
	}
	if p.HP == 0 {
		w.killPlayer(p)
	}
}

func (w *World) killPlayer(p *Player) {
	o := w.data.Genel.Olum
	lastHP := p.pvpFight.hpBefore
	p.Dead = true
	p.diedAt = time.Now()
	killer := p.pvpKiller
	p.pvpKiller = nil
	if killer != nil {
		w.logPvPDeath(killer, p, lastHP)
	} else {
		p.pvpFight = pvpFight{}
	}
	// Ölünce bütün etkiler düşer: SC'ler ve Şifacı buff'ları da (Yavuz isteği 17.12.2026).
	hadStat := p.fx.statSig() != [3]float64{}
	p.fx = effects{}
	p.Effects, p.EffectEnds, p.EffectPaused = nil, nil, nil
	p.lookDirty = true
	if hadStat {
		w.recalc(p)
	}
	w.dismount(p, time.Now())
	p.Moving = false
	p.dirty = true
	p.target = 0
	p.stateDirty = true
	p.basarimSay(gamedata.OlcuOlum, 1)
	if r := p.olumOzeti(p.diedAt); r != nil && p.conn != nil {
		p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_DeathRecap{DeathRecap: r}})
	}
	if killer != nil {
		// Başka oyuncu öldürdü: XP, Gold ya da eşya kaybı yok; yalnız PvP puanı (kurgu 16.5).
		w.pvpDeath(killer, p, p.diedAt)
		return
	}
	if p.linkLost(p.diedAt) {
		p.pendingNotes = append(p.pendingNotes, linkDeathText) // dönünce görsün
		w.sendSystem(p, linkDeathText)
		return
	}
	w.wearGear(p, w.data.Genel.Tamir.OlumAsinma) // canavara ölüm eşyaları aşındırır (PvP ölümünde kayıp yok)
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
			msg += fmt.Sprintf(" %s Gold kaybettin.", binlik(loss))
		}
	}
	w.sendSystem(p, msg)
}

func (w *World) handleRevive(p *Player) {
	if !p.Dead || p.duel != nil { // maçta yenilen, maç bitince eski hâliyle döner
		return
	}
	if w.castleRevive(p, time.Now()) { // Kale Savaşı: beklemeli, klanının yerinde
		return
	}
	o := w.data.Genel.Olum
	p.Dead = false
	p.HP = max(1, int32(math.Round(float64(p.MaxHP)*o.DirilmeHPOrani)))
	p.MP = int32(math.Round(float64(p.dv.MaxMP) * o.DirilmeMPOrani))
	p.hpDirty = true
	p.stateDirty = true
	if w.pvpRevive(p, time.Now()) { // PvP haritasında ırkının kampında, korumalı
		return
	}
	x, z, zindan := w.zindanDirilme(p)
	if !zindan {
		x, z = w.homePoint(p.X, p.Z) // öldüğü haritanın dönüş noktası (şehirde öldüyse şehir)
	}
	w.teleport(p, x+float32(w.rng.Float64()*4-2), z+float32(w.rng.Float64()*4-2))
}

func (w *World) teleport(p *Player, x, z float32) {
	ev := hirer(p).event // kiralık üye sahibinin zindanındadır
	if p.inst != 0 && (ev == nil || !ev.cfg.Map.Contains(x, z)) && (p.duel == nil || !w.data.Duel.Map.Contains(x, z)) {
		w.setInst(&p.Entity, 0) // örnekten (Jungle odasından) çıktı: ana dünyaya döner
	}
	from := w.mapID(p.X, p.Z)
	p.X, p.Z = w.grid.Clamp(x, z)
	if w.mapID(p.X, p.Z) != from {
		w.startLoading(p, time.Now())
	}
	p.Moving = false
	p.dirty = true
	w.grid.Moved(&p.Entity)
	p.lastMove = time.Now()
	w.correct(p)
}

// ---- Ödüller ----

func (w *World) rewardKill(p *Player, m *Monster) {
	def := m.def
	xp := w.xpWithBonus(p, greyXP(w.data, m.xp, p.Level, m.Level), time.Now())
	gold := def.Gold[0]
	if def.Gold[1] > def.Gold[0] {
		gold += w.rng.Int64N(def.Gold[1] - def.Gold[0] + 1)
	}
	gold = int64(math.Round(float64(gold) * m.goldMul))
	w.sendSystem(p, fmt.Sprintf("%s öldü: +%d XP", def.Ad, xp))
	w.addXP(p, xp)
	w.questKill(p, def.Kod)
	w.hazineKesim(p, m, time.Now())
	w.bossDefeated(m, []*Player{p})
	w.wearGear(p, w.data.Genel.Tamir.KesimAsinma)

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
		p.lookDirty = true // çevredekiler yeni seviyeyi ve seviye ışığını görsün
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
	if g := w.castleGateByID(p, req.TargetId); g != nil {
		w.dismount(p, time.Now())
		p.target = g.ent.ID
		p.stateDirty = true
		return
	}
	f := w.foeByID(p, req.TargetId, time.Now())
	if !f.ok() {
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, "geçersiz hedef")
		return
	}
	w.dismount(p, time.Now()) // saldıran binekten iner
	p.target = f.ent().ID
	p.stateDirty = true
}

// meleeRange / attackInterval: normal saldırının menzili ve aralığı (sınıftan; Düello maçında duello.yaml'dan).
func (w *World) meleeRange(p *Player) float64 {
	if p.duel != nil {
		return w.data.Duel.Degerler.Menzil
	}
	cl := w.data.Classes[p.Class]
	// Okçu yolu: yay takılıyken normal saldırı uzaktan (genel.yaml → yay.menzil).
	if w.activeWeapon(p).IsBow() {
		return w.data.Genel.Yay.Menzil
	}
	// Atak Sağlıkçısı: Güç topuzu takılıyken yakın dövüş (siniflar.yaml → guc_silahi_menzil).
	if wp := w.activeWeapon(p); cl.GucSilahiMenzil > 0 && cl.AnaOzellik != "guc" && wp != nil && wp.Req.Stat == "guc" {
		return cl.GucSilahiMenzil
	}
	return cl.Menzil
}

// activeWeapon: takılı ve stat şartı tutan (saldırısı sayılan) silah; yoksa nil. GM'in silahı hep sayılır.
func (w *World) activeWeapon(p *Player) *gamedata.Item {
	if p.inv == nil {
		return nil
	}
	it := w.data.Items[p.inv.Equip[pb.EquipSlot_EQUIP_WEAPON]]
	if it == nil || (!p.gm && !it.MeetsStatReq(ownStats(w.data, p))) {
		return nil
	}
	return it
}

func (w *World) attackInterval(p *Player) float64 {
	if p.duel != nil {
		return w.data.Duel.Degerler.SaldiriAraligi
	}
	if w.activeWeapon(p).IsBow() {
		return w.data.Genel.Yay.SaldiriAraligi
	}
	return w.data.Classes[p.Class].SaldiriAraligi
}

// normalHitMul: normal vuruşun (R) hasar oranı (genel.yaml → dovus.normal_vurus_orani); düello maçı ayrı dengelendi: 1.
func (w *World) normalHitMul(p *Player) float64 {
	if p.duel != nil {
		return 1
	}
	return w.data.Genel.Dovus.NormalVurusOrani
}

func (w *World) attackRange(p *Player, base float64, f foe) float32 {
	return float32(base+w.data.Genel.Dovus.MenzilPayi) + f.radius()
}

// updatePlayerCombat: otomatik saldırı ve yenilenme (her tick).
// bowOnTheRun: yaylı oyuncu koşuyor mu (son adımından beri yay.durma_suresi geçmedi)? Koşarken ok atılmaz
// (Yavuz kararı 19.12.2026). Düello maçında yay yok.
func (w *World) bowOnTheRun(p *Player, now time.Time) bool {
	return p.duel == nil && w.activeWeapon(p).IsBow() && w.kosuyor(p, w.data.Genel.Yay.DurmaSuresi, now)
}

// kosuyor: son adımından beri durma saniye geçmedi (combo adımından sonra duran beklemez).
func (w *World) kosuyor(p *Player, durma float64, now time.Time) bool {
	return durma > 0 && now.Sub(p.lastStep).Seconds() < durma && !w.comboDurus(p, now)
}

// durmali: skill yalnız dururken atılır (Yavuz kararı 26.12.2026, her sınıf): hasar ve zayıflatma skill'leri. Hareketli
// skill'ler (Atılım, Arkadan Vuruş, Kaçış Atışı) kendisi yer değiştirdiği için, düello skill'leri de hariç.
func (w *World) durmali(p *Player, sk *gamedata.Skill) bool {
	return !sk.Duel && sk.Hareket == "" && (sk.Tur == gamedata.SkillDamage || sk.Tur == gamedata.SkillDebuff) && w.durmaSuresi(p, sk) > 0
}

// durmaSuresi: skill'in son adımdan kaç saniye sonra atılacağı (genel.yaml → yay ve dovus). Yakın dövüş skill'i daha kısa
// bekler: koşan hedef o sürede menzilden çıkar.
func (w *World) durmaSuresi(p *Player, sk *gamedata.Skill) float64 {
	switch {
	case sk.SilahTuru == gamedata.WeaponBow:
		return w.data.Genel.Yay.DurmaSuresi
	case sk.Alan == gamedata.AreaAroundSelf || w.skillRange(p, sk) <= yakinMenzil:
		return w.data.Genel.Dovus.YakinDurmaSuresi
	}
	return w.data.Genel.Dovus.DurmaSuresi
}

// yakinMenzil: menzili (m) bundan uzun olmayan skill yakın dövüş sayılır.
const yakinMenzil = 4

// kosarkenOlmaz: skill dururken atılır ve oyuncu koşuyor.
func (w *World) kosarkenOlmaz(p *Player, sk *gamedata.Skill, now time.Time) bool {
	return p.duel == nil && w.durmali(p, sk) && w.kosuyor(p, w.durmaSuresi(p, sk), now)
}

func (w *World) updatePlayerCombat(p *Player, now time.Time) {
	w.trackCombat(p, now)
	w.okBekleyen(p, now)
	if p.Dead {
		return
	}
	if p.target != 0 {
		f := w.foeByID(p, p.target, now)
		if g := w.castleGateByID(p, p.target); g != nil {
			w.hitGate(p, g, now)
		} else if !f.ok() {
			p.target = 0
			p.stateDirty = true
		} else if t := f.ent(); now.After(p.nextAttack) && !p.fx.stunned(now) && !w.bowOnTheRun(p, now) && within(p.X, p.Z, t.X, t.Z, w.attackRange(p, w.meleeRange(p), f)) {
			p.nextAttack = now.Add(time.Duration(w.attackInterval(p) * float64(time.Second)))
			p.lastCombat = now
			p.poseBitir()
			w.breakInvisibility(p)
			k := w.normalHitMul(p)
			amount, kind := rollHitZ(w.data, w.rng, p.fighter(), f.fighter(), k, 0, "", k)
			amount = p.ozelHasar(f, w.pvpScale(f, amount))
			if p.duel == nil && w.activeWeapon(p).IsBow() {
				w.emitArrow(p, "", t.X, t.Z, t.ID)
			}
			w.emitCombat(p.ID, t.ID, "", amount, kind, t.X, t.Z)
			if kind != pb.CombatKind_MISS {
				w.strike(p, f, "", amount, now)
			} else {
				provoke(f, p)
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

// target: tek hedefli skill'in hedefi (yalnız görsel, SkillCast.target_id; yoksa 0).
func (w *World) spendSkill(p *Player, sk *gamedata.Skill, now time.Time, target uint32) {
	w.dismount(p, now)
	p.okBekle.req = nil // başka skill basıldı ya da bekleyen ok atıldı
	if sk.MPYuzde > 0 {
		// Azami MP'nin yüzdesi (mp_yuzde); küsurat birikir.
		p.mpFrac += float64(p.dv.MaxMP) * sk.MPYuzde / 100 * w.comboMana(p, sk)
		n := int32(p.mpFrac)
		p.mpFrac -= float64(n)
		p.MP = max(0, p.MP-n)
	} else {
		p.MP -= sk.MP
	}
	cd := time.Duration(sk.Bekleme * p.lutufBekleme() * float64(time.Second))
	p.cooldowns[sk.Kod] = now.Add(cd)
	lock := w.data.Genel.Dovus.OrtakBekleme
	p.gcdUntil = now.Add(time.Duration(lock * float64(time.Second)))
	w.comboBasla(p, sk, now)
	// Ana skill dışındaki her skill animasyon kilidi boyunca ana skill'i basamaz: kaybettirdiği süre (saniye) telafi
	// olarak bu skill'in (ya da hasarsızsa sonraki) ilk hasar vuruşuna eklenir; saniyedeki hasar değişmez.
	if !sk.Ana && !sk.Duel && w.data.Genel.Dovus.TelafiSuresi > 0 && w.anaSkill(p) != nil {
		if now.After(p.telafiUntil) {
			p.telafi = 0
		}
		p.telafi = min(p.telafi+lock, 2*lock)
		p.telafiUntil = now.Add(time.Duration(w.data.Genel.Dovus.TelafiSuresi * float64(time.Second)))
	}
	p.lastCombat = now
	p.stateDirty = true
	w.emitCast(p, sk.Kod, "", target)
	if p.conn != nil {
		p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_SkillUsed{SkillUsed: &pb.SkillUsed{
			SkillId: sk.Kod, CooldownMs: int32(cd.Milliseconds())}}})
	}
}

// ---- Özellik puanı ----

func (w *World) handleAddStat(p *Player, req *pb.AddStatRequest) {
	n := req.Amount
	if p.duel != nil {
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "düello maçında puan dağıtılamaz")
		return
	}
	if n <= 0 || n > w.freePoints(p) {
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "yeterli serbest puan yok")
		return
	}
	if room := w.statRoom(p, req.Stat); n > room {
		if room <= 0 {
			w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, fmt.Sprintf("bu stat sınırda (%d)", w.data.Genel.Stat.Sinir))
		} else {
			w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, fmt.Sprintf("bu stata en çok %d puan daha basılabilir (sınır %d)", room, w.data.Genel.Stat.Sinir))
		}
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
