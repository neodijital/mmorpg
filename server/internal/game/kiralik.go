package game

// Kiralık parti üyeleri (Yavuz isteği 23.12.2026; değerler genel.yaml → kiralik).
//
// Partisi olmayan oyuncu Gold'la en fazla en_fazla bot kiralar. Botlar yalnız ona özel bir partidir (gerçek Party
// kurulmaz): gerçek bir partiye girince, PvP haritasında, düelloda ve etkinlikte ortadan kalkar, sonra kendiliğinden
// dönerler. Şehirde surların içinde de dolaşmazlar (Yavuz isteği 26.12.2026; genel.yaml → kiralik.sur_ici): orada
// kiralanabilirler, oyuncu surlardan çıkınca yanına gelirler. Tek etkinlik istisnası süreli zindandır: tek başına giren oyuncunun yanında gelirler (zindan.go). Oyuncuyu sürekli izler; yalnız onun Saldır dediği canavara (Player.target) saldırır, o bırakınca dururlar.
// Canavara verdikleri hasar oyuncunun sayılır (hirer), ödülün hepsi onundur.
//
// Kiralama kaydı Progress.Kiralik'te durur, süre oyuncu çıkınca da işler. Botun kendisi testbots.go'daki botlar gibi
// bağlantısız bir oyuncudur (Player.bot ve Player.hire dolu); veritabanına yazılmaz.

import (
	"fmt"
	"math"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
	"mmo/internal/store"
)

// hire: bir kiralama (oyuncunun kaydında JSON).
type hire struct {
	No    int64  `json:"no"`
	Tur   string `json:"tur"`             // hireKind.kod
	Bitis int64  `json:"bitis"`           // Unix ms
	Bekle bool   `json:"bekle,omitempty"` // oyuncu beklemeye aldı

	owner *Player
	bot   *Player // dünyadaki botu (yanında değilse nil)
	// deadUntil: ölen bot bu ana kadar dönemez. Beklemeye alıp çağırmak süreyi atlatmasın diye botla silinmez.
	deadUntil time.Time
}

type hireKind struct {
	kod, ad, aciklama string
	build             botBuild
}

var hireKinds = []hireKind{
	{"savasci", "Savaşçı", "Ön safta durur, canavarın vuruşlarını karşılar.", botBuild{pb.CharacterClass_CLASS_WARRIOR, ""}},
	{"hancer", "Hançer Çevik", "Yakından hızlı ve yüksek hasar.", botBuild{pb.CharacterClass_CLASS_ROGUE, botHancer}},
	{"okcu", "Okçu Çevik", "Uzaktan ok atar.", botBuild{pb.CharacterClass_CLASS_ROGUE, botOkcu}},
	{"buyucu", "Büyücü", "Uzaktan büyü hasarı.", botBuild{pb.CharacterClass_CLASS_MAGE, ""}},
	{"saglikci", "Sağlıkçı", "Seni ve öbür botları iyileştirir.", botBuild{pb.CharacterClass_CLASS_PRIEST, botSifa}},
}

func hireKindOf(kod string) *hireKind {
	for i := range hireKinds {
		if hireKinds[i].kod == kod {
			return &hireKinds[i]
		}
	}
	return nil
}

const (
	hireFollowDist = 7    // oyuncudan bu kadar uzaklaşınca peşinden gider (metre)
	hireRestRegen  = 0.02 // dövüş dışındayken her düşünmede (0,3 sn) dolan can oranı
)

func (w *World) hireCfg() gamedata.Kiralik { return w.data.Genel.Kiralik }

// hirer: kiralık botun yerine onu kiralayan oyuncu; öbürlerinde kendisi.
func hirer(p *Player) *Player {
	if p != nil && p.hire != nil {
		return p.hire.owner
	}
	return p
}

func (w *World) weakenHire(dv *derived) {
	k := w.hireCfg()
	mul := func(v int32, m float64) int32 { return max(1, int32(math.Round(float64(v)*m))) }
	dv.Attack = mul(dv.Attack, k.SaldiriCarpani)
	dv.MaxHP = mul(dv.MaxHP, k.CanCarpani)
	dv.HealPower = mul(dv.HealPower, k.SifaCarpani)
}

// hireInCity: oyuncu şehrin surlarının içinde mi. İçerideyken (hireCity) dışarı sayılması için çıkış payı kadar
// uzaklaşması gerekir: kapıda duran oyuncunun botları gidip gelmesin.
func (w *World) hireInCity(p *Player) bool {
	s := w.hireCfg().SurIci
	r := s.Yaricap
	if r > 0 && p.hireCity {
		r += s.CikisPayi
	}
	return r > 0 && p.inst == 0 && within(p.X, p.Z, s.X, s.Z, r)
}

// hireAway: botlar şu an oyuncunun yanında olamıyorsa nedeni (olabiliyorsa boş).
func (w *World) hireAway(p *Player) string {
	if why := w.hireForbidden(p); why != "" {
		return why
	}
	if w.hireInCity(p) {
		return "Kiralık üyeler surların içinde dolaşmaz. Şehirden çıkınca yanına gelirler."
	}
	return ""
}

// hireForbidden: oyuncu bot kiralayamayacağı bir durumdaysa nedeni. Şehrin içi bunlardan değildir: orada kiralanır,
// bot dışarıda gelir.
func (w *World) hireForbidden(p *Player) string {
	h := w.data.MapAt(p.X, p.Z)
	z := w.zindanOf(p) // süreli zindana tek başına giren oyuncunun yanında gelirler
	switch {
	case !w.hireCfg().Acik:
		return "Kiralık parti üyeleri şu an kapalı."
	case w.partyOf(p) != nil:
		return "Gerçek oyuncularla partideyken kiralık üyeler gelmez."
	case z != nil && z.solo:
		return ""
	case p.duel != nil || p.event != nil || p.castle != nil || p.inst != 0 || h == nil || h.PvP || w.data.IsEventMap(h):
		return "Kiralık üyeler savaşa, PvP haritalarına, kuleye ve etkinliklere gelmez."
	}
	return ""
}

// hireBlocked: oyuncu şu an bot kiralayamıyorsa nedeni.
func (w *World) hireBlocked(p *Player) string {
	k := w.hireCfg()
	if why := w.hireForbidden(p); why != "" {
		return why
	}
	switch {
	case p.Dead:
		return "Ölüyken kiralanamaz."
	case w.zindanOf(p) != nil: // yaratıkların canı girişteki üye sayısına göre
		return "Zindandayken kiralanamaz."
	case len(p.progress.Kiralik) >= k.EnFazla:
		return fmt.Sprintf("En fazla %d üye kiralayabilirsin.", k.EnFazla)
	}
	return ""
}

func (w *World) handleHire(p *Player, req *pb.HireRequest) {
	kind := hireKindOf(req.Kind)
	if kind == nil {
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "böyle bir üye yok")
		return
	}
	if why := w.hireBlocked(p); why != "" {
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, why)
		w.sendHireInfo(p)
		return
	}
	k := w.hireCfg()
	price := k.Price(k.BotLevel(p.Level), w.data.MaxLevel)
	if p.gold < price {
		w.sendError(p, pb.ResultCode_ERR_NOT_ENOUGH_GOLD, "yeterli Gold yok")
		return
	}
	now := time.Now()
	p.gold -= price
	p.stateDirty = true
	c := &hire{No: 1, Tur: kind.kod, Bitis: now.Add(time.Duration(k.SureSaat) * time.Hour).UnixMilli()}
	for _, o := range p.progress.Kiralik {
		c.No = max(c.No, o.No+1)
	}
	p.progress.Kiralik = append(p.progress.Kiralik, c)
	text := fmt.Sprintf("Kiralık %s %d saatliğine seninle (-%s Gold). Sen saldırınca saldırır.", kind.ad, k.SureSaat, binlik(price))
	if w.hireInCity(p) {
		text += " Şehirden çıkınca yanına gelir."
	}
	w.sendSystem(p, text)
	w.log.Info("parti botu kiralandı", "oyuncu", p.Name, "seviye", p.Level, "tur", c.Tur, "fiyat", price)
	w.updateHiresOf(p, now)
	w.saveAsync(p) // ödenen Gold ile kiralama birlikte yazılsın
	w.sendHireParty(p)
	w.sendHireInfo(p)
}

// handleHireWait: botu (Id 0: hepsini) beklemeye alır ya da çağırır.
func (w *World) handleHireWait(p *Player, req *pb.HireWaitRequest) {
	if p.progress == nil || len(p.progress.Kiralik) == 0 {
		return
	}
	for _, c := range p.progress.Kiralik {
		if req.Id == 0 || req.Id == c.No {
			c.Bekle = req.Waiting
		}
	}
	w.updateHiresOf(p, time.Now())
	w.sendHireParty(p)
	w.sendHireInfo(p)
}

// hireByChar: oyuncunun, botunun karakter numarası charID olan kiralaması.
func (w *World) hireByChar(p *Player, charID int64) *hire {
	if p.progress == nil {
		return nil
	}
	for _, c := range p.progress.Kiralik {
		if c.bot != nil && c.bot.char.ID == charID {
			return c
		}
	}
	return nil
}

func (w *World) sendHireInfo(p *Player) {
	if p.conn == nil || p.progress == nil {
		return
	}
	k := w.hireCfg()
	msg := &pb.HireInfo{Max: int32(k.EnFazla), Price: k.Price(k.BotLevel(p.Level), w.data.MaxLevel), Hours: int32(k.SureSaat),
		MaxLevel: k.BotEnFazlaSv, Blocked: w.hireBlocked(p), Away: w.hireAway(p), ReturnSeconds: int32(k.DonusSn)}
	for _, h := range hireKinds {
		msg.Offers = append(msg.Offers, &pb.HireOffer{Kind: h.kod, Name: h.ad, Class: h.build.class, Description: h.aciklama})
	}
	for _, c := range p.progress.Kiralik {
		if h := hireKindOf(c.Tur); h != nil {
			msg.Bots = append(msg.Bots, &pb.HiredBot{Id: c.No, Kind: c.Tur, Name: h.ad, Class: h.build.class,
				ExpiresMs: c.Bitis, Waiting: c.Bekle, Present: c.bot != nil})
		}
	}
	p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_HireInfo{HireInfo: msg}})
}

// sendHireParty: oyuncunun kiralık partisi, istemcinin bildiği PartyState biçiminde; değişmediyse gitmez.
func (w *World) sendHireParty(p *Player) {
	if p.conn == nil || !p.ready || p.progress == nil {
		return
	}
	if w.partyOf(p) != nil {
		p.hireSent = "" // gerçek partinin durumu gidiyor (party.go)
		return
	}
	st := &pb.PartyState{MaxMembers: int32(w.partyCfg().EnFazlaUye)}
	add := func(q *Player) {
		st.Members = append(st.Members, &pb.PartyMember{
			CharacterId: q.char.ID, EntityId: q.ID, Name: q.Name, Class: q.Class, Level: q.Level,
			Hp: q.HP, MaxHp: q.MaxHP, Mp: q.MP, MaxMp: q.dv.MaxMP, Leader: q == p, Online: true, Dead: q.Dead,
			MapId: w.mapID(q.X, q.Z), Hired: q.hire != nil,
			Position: &pb.Vec2{X: float32(math.Round(float64(q.X))), Z: float32(math.Round(float64(q.Z)))}})
	}
	for _, c := range p.progress.Kiralik {
		if c.bot != nil {
			if len(st.Members) == 0 {
				add(p)
			}
			add(c.bot)
		}
	}
	key := ""
	if len(st.Members) > 0 {
		key = st.String()
	}
	if key != p.hireSent {
		p.hireSent = key
		w.sendPartyStateTo(p, st)
	}
}

// ---- Botların gelmesi ve gitmesi ----

// updateHires: her tick.
func (w *World) updateHires(now time.Time) {
	var owners []*Player // botlar eklenip çıkarken w.players gezilmesin
	for _, p := range w.players {
		if p.bot == nil && p.progress != nil && (len(p.progress.Kiralik) > 0 || p.hireSent != "") {
			owners = append(owners, p)
		}
	}
	dt := 1 / float32(w.cfg.TickRate)
	for _, p := range owners {
		w.updateHiresOf(p, now)
		for _, c := range p.progress.Kiralik {
			if c.bot != nil {
				w.hireTick(c, now, dt)
			}
		}
		if w.tick%uint32(w.cfg.TickRate) == 0 {
			w.sendHireParty(p)
		}
	}
}

// updateHiresOf: süresi dolan kiralamayı siler, botları getirir, götürür, ölenleri döndürür.
func (w *World) updateHiresOf(p *Player, now time.Time) {
	p.hireCity = w.hireInCity(p)
	away := w.hireAway(p) != ""
	kept := p.progress.Kiralik[:0:0]
	for _, c := range p.progress.Kiralik {
		c.owner = p
		kind := hireKindOf(c.Tur)
		if kind == nil || now.UnixMilli() >= c.Bitis {
			w.dropHire(c)
			if kind != nil {
				text := fmt.Sprintf("Kiralık %s üyenin süresi doldu. Menü → Parti'den yeniden kiralayabilirsin.", kind.ad)
				if p.conn == nil || !p.ready {
					p.pendingNotes = append(p.pendingNotes, text)
				} else {
					w.sendSystem(p, text)
				}
			}
			continue
		}
		kept = append(kept, c)
		switch b := c.bot; {
		case away || c.Bekle:
			w.dropHire(c)
		case b == nil:
			if !p.Dead && p.conn != nil && p.ready && !p.loading(now) && !now.Before(c.deadUntil) {
				w.spawnHire(c, kind)
			}
		case b.Dead:
			if c.deadUntil.Before(b.diedAt) {
				c.deadUntil = b.diedAt.Add(time.Duration(w.hireCfg().DonusSn * float64(time.Second)))
			}
			if !p.Dead && !now.Before(c.deadUntil) {
				b.Dead, b.HP, b.MP = false, b.MaxHP, b.dv.MaxMP
				b.hpDirty = true
				w.placeHire(b, p)
			}
		case b.Level != w.hireCfg().BotLevel(p.Level): // oyuncu seviye atladı
			b.Level = w.hireCfg().BotLevel(p.Level)
			w.outfitBot(b, b.Level, 0)
			w.recalc(b)
			b.HP, b.lookDirty, b.hpDirty = b.MaxHP, true, true
		}
	}
	p.progress.Kiralik = kept
}

func (w *World) spawnHire(c *hire, kind *hireKind) {
	o := c.owner
	w.nextID++
	if w.nextID == 0 {
		w.nextID = 1
	}
	id := -int64(w.nextID) // gerçek karakterlerle (pozitif numaralar) karışmaz
	name := "Kiralık " + kind.ad
	lvl := w.hireCfg().BotLevel(o.Level)
	p := &Player{
		Entity: Entity{ID: w.nextID, Kind: KindPlayer, Name: name, Class: kind.build.class, Faction: o.Faction, Level: lvl,
			X: o.X, Z: o.Z, Yaw: o.Yaw, cell: -1, inst: o.inst},
		char: &store.Character{ID: id, AccountID: id, Name: name, Class: int16(kind.build.class), Faction: int16(o.Faction),
			Level: lvl},
		clientVer: math.MaxInt32,
		known:     make(map[uint32]uint32),
		lastSave:  time.Now(),
		lastMove:  time.Now(),
		cooldowns: make(map[string]time.Time),
		progress:  &Progress{},
		bot:       &testBot{owner: o, friendly: true, index: int(c.No), yol: kind.build.yol, noBuff: true},
		hire:      c,
	}
	w.outfitBot(p, p.Level, 0)
	w.recalc(p)
	p.HP, p.MP = p.MaxHP, p.dv.MaxMP
	w.players[p.ID] = p
	w.byChar[id] = p
	w.grid.Add(&p.Entity)
	w.placeHire(p, o)
	w.hiredBots++
	c.bot = p
}

// dropHire: botu dünyadan kaldırır (kiralama kaydı kalır).
func (w *World) dropHire(c *hire) {
	b := c.bot
	if b == nil {
		return
	}
	c.bot = nil
	w.hiredBots--
	w.removePlayer(b, "kiralık bot gitti")
}

// removeHires: oyuncu çıkıyor; botları da gider.
func (w *World) removeHires(p *Player) {
	if p.bot != nil || p.progress == nil {
		return
	}
	for _, c := range p.progress.Kiralik {
		w.dropHire(c)
	}
}

// hireSpots: botların oyuncuya göre yeri (bakış yönünden açı, uzaklık). Tam arkası boş kalır: kamera orada.
var hireSpots = [...][2]float64{{-110, 3}, {110, 3}, {-85, 5}}

// hireSpot: botun oyuncunun çevresinde duracağı yer.
func (w *World) hireSpot(b, o *Player) (float32, float32) {
	n := 0 // sahibinin kaçıncı botu (kiralama numarası değil: yenilenince iki bot aynı yere düşmesin)
	for i, c := range o.progress.Kiralik {
		if c == b.hire {
			n = i % len(hireSpots)
		}
	}
	a, r := (float64(o.Yaw)+hireSpots[n][0])*math.Pi/180, hireSpots[n][1]
	x, z := o.X+float32(r*math.Sin(a)), o.Z+float32(r*math.Cos(a))
	if !w.sameMap(o.X, o.Z, x, z) || !w.walkable(x, z) {
		return o.X, o.Z
	}
	return x, z
}

// placeHire: botu oyuncunun yanına koyar.
func (w *World) placeHire(b, o *Player) {
	x, z := w.hireSpot(b, o)
	w.setInst(&b.Entity, o.inst)
	w.teleport(b, x, z)
	b.Yaw, b.target = o.Yaw, 0
	b.bot.goal, b.bot.path, b.bot.stuck = nil, nil, 0
}

// ---- Yapay zekâ ----

func (w *World) hireTick(c *hire, now time.Time, dt float32) {
	p, o := c.bot, c.owner
	if p.Dead {
		return
	}
	if p.inst != o.inst || !w.sameMap(p.X, p.Z, o.X, o.Z) || !within(p.X, p.Z, o.X, o.Z, w.hireCfg().IsinlanmaMesafe) {
		w.placeHire(p, o)
	}
	m := w.hireTarget(c)
	if m == nil && p.target != 0 { // oyuncu bıraktı: hemen dur, düşünme sırasını bekleme
		p.target = 0
		p.bot.goal = nil
	}
	if !now.Before(p.bot.nextThink) {
		p.bot.nextThink = now.Add(botThinkEvery)
		w.hireThink(c, m, now)
	}
	w.botMove(p, now, dt)
}

// hireTarget: oyuncunun şu an saldırdığı canavar. Etkinlik canavarına (zindan dışında) ve evine dönen canavara saldırılmaz.
func (w *World) hireTarget(c *hire) *Monster {
	if c.owner.Dead {
		return nil
	}
	m := w.monsters[c.owner.target]
	if m == nil || m.Dead || (m.event != nil && m.event.zindan == nil) || m.inst != c.bot.inst || m.state == mReturn ||
		!within(c.owner.X, c.owner.Z, m.X, m.Z, w.hireCfg().IsinlanmaMesafe) {
		return nil
	}
	return m
}

func (w *World) hireThink(c *hire, m *Monster, now time.Time) {
	p, o, b := c.bot, c.owner, c.bot.bot
	p.MP = p.dv.MaxMP // mana iksiri taşımaz
	if now.Sub(p.lastCombat).Seconds() >= w.data.Genel.Yenilenme.DovusDisiSure && p.HP < p.MaxHP {
		p.HP = min(p.MaxHP, p.HP+max(1, int32(float64(p.MaxHP)*hireRestRegen)))
		p.hpDirty = true
	}
	if p.fx.stunned(now) {
		return
	}
	if w.hireSupport(c, now) {
		return
	}
	if m == nil || w.hireLetTankPull(c, m) {
		w.hireFollow(p, o)
		return
	}
	if p.target != m.ID {
		w.handleAttack(p, &pb.AttackRequest{TargetId: m.ID})
	}
	w.hireCast(c, m, now)
	reach := float32(w.meleeRange(p)) + m.radius()
	d := float32(math.Sqrt(float64(dist2(p.X, p.Z, m.X, m.Z))))
	if d > reach {
		keep := max(reach*0.8, 1.2)
		dx, dz := p.X-m.X, p.Z-m.Z
		l := max(d, 0.01)
		// Yakın dövüşçüler üst üste binmesin: her bot hedefe biraz farklı açıdan girer.
		a := math.Atan2(float64(dx/l), float64(dz/l)) + float64(b.index%3-1)*0.5
		b.goal = &[2]float32{m.X + keep*float32(math.Sin(a)), m.Z + keep*float32(math.Cos(a))}
		return
	}
	b.goal = nil
	if yaw := yawDeg(m.X-p.X, m.Z-p.Z); yaw != p.Yaw || p.Moving {
		w.handleMove(p, &pb.MoveRequest{Position: &pb.Vec2{X: p.X, Z: p.Z}, Yaw: yaw})
	}
}

// hireLetTankPull: canavar henüz kimseyle dövüşmüyorsa ve partide ayakta bir Savaşçı bot varsa öbür botlar ilk vuruşu ona bırakır.
func (w *World) hireLetTankPull(c *hire, m *Monster) bool {
	if m.state != mIdle || c.bot.Class == pb.CharacterClass_CLASS_WARRIOR {
		return false
	}
	for _, o := range c.owner.progress.Kiralik {
		if o.bot != nil && !o.bot.Dead && o.bot.Class == pb.CharacterClass_CLASS_WARRIOR {
			return true
		}
	}
	return false
}

// hireFollow: oyuncunun yanında yürür; o binekteyse aynı bineğe biner.
func (w *World) hireFollow(p, o *Player) {
	b := p.bot
	if p.Mount != o.Mount {
		if o.Mount != "" {
			p.progress.Sureli = map[string]int64{timedKey(timedMount, o.Mount): time.Now().Add(48 * time.Hour).UnixMilli()}
		}
		w.handleMountToggle(p, &pb.MountToggleRequest{MountId: o.Mount})
	}
	if b.goal == nil && within(p.X, p.Z, o.X, o.Z, hireFollowDist) {
		return
	}
	x, z := w.hireSpot(p, o)
	b.goal = &[2]float32{x, z}
}

// hireSupport: Sağlıkçı bot ölen oyuncuyu ve botları diriltir, yaralıyı iyileştirir (yalnız kendi partisini).
func (w *World) hireSupport(c *hire, now time.Time) bool {
	p := c.bot
	if p.Class != pb.CharacterClass_CLASS_PRIEST || p.fx.has(gamedata.FxSilence, now) {
		return false
	}
	team := []*Player{c.owner}
	for _, o := range c.owner.progress.Kiralik {
		if o.bot != nil {
			team = append(team, o.bot)
		}
	}
	var hurt, dead *Player
	worst := botHealBelow
	for _, t := range team {
		if t.Dead {
			if dead == nil {
				dead = t
			}
		} else if r := float64(t.HP) / float64(max(t.MaxHP, 1)); r < worst {
			hurt, worst = t, r
		}
	}
	for _, sk := range p.bot.skills {
		var t *Player
		switch sk.Tur {
		case gamedata.SkillRevive:
			if t = dead; t == nil || now.Sub(t.diedAt) >= time.Duration(sk.DiriltmeSuresi*float64(time.Second)) {
				continue
			}
		case gamedata.SkillHeal:
			t = hurt
		}
		if t == nil || !w.skillReady(p, sk, now) {
			continue
		}
		r := w.skillRange(p, sk)
		if sk.Alan != gamedata.AreaSingle {
			r = float32(sk.Yaricap)
		}
		if within(p.X, p.Z, t.X, t.Z, r) {
			w.castBot(p, sk, t.ID, nil)
			return true
		}
		if sk.Alan == gamedata.AreaSingle { // yanına git
			p.bot.goal = &[2]float32{t.X, t.Z}
			return true
		}
	}
	return false
}

// hireCast: hazır olan ilk uygun skill (güçlüler önce). Hareketli skill'leri ve oyunculara verilen Can/Defans
// buff'larını kullanmaz: o buff'lar PvP haritasına taşınırdı.
func (w *World) hireCast(c *hire, m *Monster, now time.Time) {
	p := c.bot
	d := float32(math.Sqrt(float64(dist2(p.X, p.Z, m.X, m.Z))))
	pay := float32(w.data.Genel.Dovus.MenzilPayi) + m.radius()
	for _, sk := range p.bot.skills {
		if sk.Hareket != "" || sk.BuffBozma || !w.skillReady(p, sk, now) || w.kosarkenOlmaz(p, sk, now) {
			continue
		}
		switch sk.Tur {
		case gamedata.SkillDamage, gamedata.SkillDebuff:
			r := w.skillRange(p, sk) + pay
			if sk.Alan == gamedata.AreaAroundSelf {
				r = float32(sk.Yaricap) + m.radius()
			}
			if d > r {
				continue
			}
			var pt *pb.Vec2
			if sk.Alan == gamedata.AreaGround {
				pt = &pb.Vec2{X: m.X, Z: m.Z}
			}
			w.castBot(p, sk, m.ID, pt)
			return
		case gamedata.SkillBuff:
			t := p
			if sk.TargetKind() != "kendi" && within(p.X, p.Z, c.owner.X, c.owner.Z, w.skillRange(p, sk)) {
				t = c.owner
			}
			if sk.Temizle || len(sk.Etkiler) == 0 || hasAnyFx(t, sk, now) {
				continue
			}
			w.castBot(p, sk, t.ID, nil)
			return
		}
	}
}

// hasAnyFx: skill'in etkilerinden biri zaten üstünde ya da bot tarafından verilmeyen türden (görünmezlik, Can/Defans buff'ı).
func hasAnyFx(t *Player, sk *gamedata.Skill, now time.Time) bool {
	for _, e := range sk.Etkiler {
		if e.Tur == gamedata.FxInvisible || gamedata.BuffGroup(e.Tur) != "" || t.fx.has(e.Tur, now) {
			return true
		}
	}
	return false
}
