package game

import (
	"cmp"
	"fmt"
	"slices"
	"strings"
	"time"
	"unicode"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
	"mmo/internal/store"
	"mmo/internal/suzgec"
)

// Klan (lonca), ilk aşama (Yavuz isteği 19.12.2026; değerler data/klanlar.yaml). Klan savaşı ve kale yok.
//
// Bellekteki hâl esastır: klanlar açılışta veritabanından okunur (LoadClans) ve her değişiklik, Gold'u ya da
// sayaçları değişen karakterin güncel hâliyle birlikte tek işlemde yazılır (store.MarketOp, banka gibi).
// Kişiye ait sayaçlar (klan parası, günlük bağış, haftalık dükkân, ayrılma zamanı) karakterin progress JSON'unda
// ("klan") durur; klan parası klandan ayrılınca da kalır. Davetler bellekte durur, süresi kısadır.

// clanMinClient: klanı bilen en eski istemci (Settings.ClientVersion). Daha eskisine klan paketi, klan sohbeti
// ve davet gönderilmez (EntityInfo.clan'ı zaten yok sayar).
const clanMinClient = 9

// Clan: bellekteki klan. Seviye XP'den hesaplanır (klanlar.yaml → seviyeler).
type Clan struct {
	id      int64
	name    string
	faction pb.Faction
	xp      int64
	created time.Time
	members map[int64]*clanMember // karakter numarası → üyelik
}

type clanMember struct {
	charID   int64
	name     string
	class    pb.CharacterClass
	level    int32
	role     pb.ClanRole
	donated  int64
	joined   time.Time
	lastSeen time.Time // son oyundan çıktığı an (bilinmiyorsa sıfır)
}

type clanInvite struct {
	clanID  int64
	from    int64 // davet edenin karakter numarası
	expires time.Time
}

// ClanProgress: karakterin klan sayaçları (progress JSON → "klan").
type ClanProgress struct {
	Para      int64            `json:"para,omitempty"`       // klan parası
	BagisGun  string           `json:"bagis_gun,omitempty"`  // Bagis'in sayıldığı oyun günü
	Bagis     int              `json:"bagis,omitempty"`      // o gün yapılan bağış sayısı
	Hafta     string           `json:"hafta,omitempty"`      // Alinan'ın sayıldığı hafta (PvPWeek: pazartesi)
	Alinan    map[string]int32 `json:"alinan,omitempty"`     // dükkân kodu → bu hafta alınan
	AyrilmaMs int64            `json:"ayrilma_ms,omitempty"` // kendi isteğiyle son ayrıldığı an (Unix ms)
}

func (w *World) clanCfg() *gamedata.Clan { return &w.data.Klan }

func (w *World) clanOf(p *Player) *Clan {
	if p == nil || p.char == nil {
		return nil
	}
	return w.clanByChar[p.char.ID]
}

func (w *World) clanLevel(c *Clan) gamedata.ClanLevel { return w.clanCfg().LevelFor(c.xp) }

// clanProg: oyuncunun klan sayaçları; gün ya da hafta değiştiyse bağış ve dükkân sayaçlarını sıfırlar.
func (w *World) clanProg(p *Player, now time.Time) *ClanProgress {
	if p.progress == nil {
		p.progress = &Progress{}
	}
	pr := p.progress.Klan
	if pr == nil {
		pr = &ClanProgress{}
		p.progress.Klan = pr
	}
	if day := w.gameDay(now); pr.BagisGun != day {
		pr.BagisGun, pr.Bagis = day, 0
	}
	if wk := PvPWeek(now); pr.Hafta != wk {
		pr.Hafta, pr.Alinan = wk, nil
	}
	return pr
}

// clanJoinWait: kendi isteğiyle ayrılan oyuncunun yeni klana girebilmesi (ya da kurabilmesi) için kalan süre.
func (w *World) clanJoinWait(p *Player, now time.Time) time.Duration {
	pr := w.clanProg(p, now)
	if pr.AyrilmaMs == 0 {
		return 0
	}
	return max(0, time.UnixMilli(pr.AyrilmaMs).Add(w.clanCfg().LeaveWait()).Sub(now))
}

func waitText(d time.Duration) string {
	if d >= time.Hour {
		return fmt.Sprintf("%d saat %d dakika", int(d.Hours()), int(d.Minutes())%60)
	}
	return fmt.Sprintf("%d dakika", max(1, int(d.Minutes()+0.999)))
}

func goldText(g int64) string {
	s := fmt.Sprint(g)
	for i := len(s) - 3; i > 0; i -= 3 {
		s = s[:i] + "." + s[i:]
	}
	return s
}

// clanNameKey: ad benzersizliği için karşılaştırma anahtarı (büyük/küçük harf ve Türkçe harf farkı sayılmaz,
// "Işık" ile "Isik" aynı sayılır: birbirine benzeyen adlar olmasın).
func clanNameKey(s string) string { return trFold(s) }

// cleanClanName: adı kurallara göre denetler (ad.en_az..en_cok harf; harf, rakam ve kelimeler arasında tek
// boşluk). Geçerliyse baştaki/sondaki boşluklar atılmış adı, değilse nedenini döndürür.
func cleanClanName(raw string, cfg *gamedata.Clan) (string, string) {
	name := strings.TrimSpace(raw)
	n := 0
	prevSpace := false
	for _, r := range name {
		switch {
		case r == ' ':
			if prevSpace {
				return "", "Klan adında kelimeler arasında tek boşluk olabilir."
			}
			prevSpace = true
		case unicode.IsLetter(r) || unicode.IsDigit(r):
			prevSpace = false
		default:
			return "", "Klan adında yalnız harf, rakam ve boşluk olabilir."
		}
		n++
	}
	if n < cfg.Ad.EnAz || n > cfg.Ad.EnCok {
		return "", fmt.Sprintf("Klan adı %d-%d harf olmalı.", cfg.Ad.EnAz, cfg.Ad.EnCok)
	}
	if !suzgec.AdUygun(strings.ReplaceAll(name, " ", "")) || suzgec.Yildizla(name) != name {
		return "", "Bu klan adı kullanılamaz."
	}
	return name, ""
}

func (w *World) clanNameTaken(name string) bool {
	k := clanNameKey(name)
	for _, c := range w.clans {
		if clanNameKey(c.name) == k {
			return true
		}
	}
	return false
}

func clanRow(c *Clan) store.ClanRow {
	return store.ClanRow{ID: c.id, Name: c.name, Faction: int16(c.faction), XP: c.xp, CreatedAt: c.created}
}

func memberRow(c *Clan, m *clanMember) store.ClanMemberRow {
	return store.ClanMemberRow{CharacterID: m.charID, ClanID: c.id, Role: int16(m.role), Donated: m.donated, JoinedAt: m.joined}
}

// clanWrite: klan değişikliğini, etkilenen çevrimiçi karakterlerin güncel hâliyle tek işlemde yazar.
func (w *World) clanWrite(op *store.MarketOp, players ...*Player) {
	for _, p := range players {
		if p != nil && p.bot == nil {
			p.lastSave = time.Now()
			op.Chars = append(op.Chars, w.snapshot(p))
		}
	}
	w.saver.Market(op)
}

// setClanLook: oyuncunun başının üstündeki klan adını günceller (görenlere spawns ile yeniden gider).
func (w *World) setClanLook(p *Player) {
	name := ""
	if c := w.clanOf(p); c != nil {
		name = c.name
	}
	if p.Clan != name {
		p.Clan, p.lookDirty = name, true
	}
}

func (w *World) addClanMember(c *Clan, p *Player, role pb.ClanRole, now time.Time) *clanMember {
	m := &clanMember{charID: p.char.ID, name: p.Name, class: p.Class, level: p.Level, role: role, joined: now}
	c.members[m.charID] = m
	w.clanByChar[m.charID] = c
	delete(w.clanInvites, m.charID)
	w.setClanLook(p)
	return m
}

func (w *World) removeClanMember(c *Clan, charID int64) {
	delete(c.members, charID)
	delete(w.clanByChar, charID)
	if p := w.byChar[charID]; p != nil {
		w.setClanLook(p)
	}
}

// clanNotice: klanın çevrimiçi üyelerine sistem satırı.
func (w *World) clanNotice(c *Clan, text string) {
	for id := range c.members {
		if p := w.byChar[id]; p != nil {
			w.sendSystem(p, text)
		}
	}
}

// clanBroadcast: klanın çevrimiçi üyelerine güncel ClanInfo (üyeler, roller, seviye değişince).
func (w *World) clanBroadcast(c *Clan) {
	for id := range c.members {
		if p := w.byChar[id]; p != nil {
			w.sendClanInfo(p)
		}
	}
}

func (w *World) sendClanInfo(p *Player) {
	if p.conn != nil && p.clientVer >= clanMinClient {
		p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_ClanInfo{ClanInfo: w.clanInfo(p, time.Now())}})
	}
}

func (w *World) clanInfo(p *Player, now time.Time) *pb.ClanInfo {
	cfg := w.clanCfg()
	pr := w.clanProg(p, now)
	ci := &pb.ClanInfo{
		Points: pr.Para, DonationsLeft: int32(max(0, cfg.Bagis.Gunluk-pr.Bagis)),
		JoinWaitMs:  w.clanJoinWait(p, now).Milliseconds(),
		CreateLevel: cfg.Kurma.Seviye, CreateGold: cfg.Kurma.Gold, NameMin: int32(cfg.Ad.EnAz), NameMax: int32(cfg.Ad.EnCok),
		DailyDonations: int32(cfg.Bagis.Gunluk), MaxOfficers: int32(cfg.EnCokYardimci),
	}
	for _, t := range cfg.Bagis.Kademeler {
		ci.Tiers = append(ci.Tiers, &pb.ClanDonationTier{Gold: t.Gold, Xp: t.XP, Points: t.Para})
	}
	for _, s := range cfg.Dukkan {
		ci.Shop = append(ci.Shop, &pb.ClanShopItem{Id: s.Kod, ItemId: s.Esya, Count: s.Adet, Price: s.Fiyat,
			WeeklyLimit: s.Sinir, MinClanLevel: s.KlanSeviye, Bought: pr.Alinan[s.Kod]})
	}
	for _, l := range cfg.Seviyeler {
		ci.Levels = append(ci.Levels, &pb.ClanLevelDef{Level: l.Seviye, Xp: l.XP, MaxMembers: l.Uye})
	}
	c := w.clanOf(p)
	if c == nil {
		return ci
	}
	lv := w.clanLevel(c)
	ci.InClan, ci.ClanId, ci.Name, ci.Level, ci.Xp, ci.MaxMembers, ci.Faction = true, c.id, c.name, lv.Seviye, c.xp, lv.Uye, c.faction
	if next, ok := cfg.NextLevel(lv.Seviye); ok {
		ci.NextXp = next.XP
	}
	ci.MyRole = c.members[p.char.ID].role
	for _, m := range c.members {
		mi := &pb.ClanMemberInfo{CharacterId: m.charID, Name: m.name, Class: m.class, Level: m.level, Role: m.role,
			Donated: m.donated}
		if op := w.byChar[m.charID]; op != nil && op.bot == nil {
			mi.Online, mi.Level, mi.Name = op.conn != nil, op.Level, op.Name
		}
		if !mi.Online && !m.lastSeen.IsZero() {
			mi.LastSeenMs = m.lastSeen.UnixMilli()
		}
		ci.Members = append(ci.Members, mi)
	}
	slices.SortFunc(ci.Members, func(a, b *pb.ClanMemberInfo) int {
		if a.Role != b.Role {
			return cmp.Compare(b.Role, a.Role)
		}
		if a.Online != b.Online {
			if a.Online {
				return -1
			}
			return 1
		}
		if a.Level != b.Level {
			return cmp.Compare(b.Level, a.Level)
		}
		return cmp.Compare(a.Name, b.Name)
	})
	return ci
}

// ---- Açılış, giriş, çıkış ----

// LoadClans, açılışta klanları yükler (Run'dan önce). Karakteri silinmiş üyelikleri ve boş klanları kaldırır;
// lideri olmayan klana en eski Yardımcıyı (yoksa en eski üyeyi) lider yapar.
func (w *World) LoadClans(rows []store.ClanRow, members []store.ClanMemberInfo, orphans []int64) {
	op := &store.MarketOp{ClanMemberDeletes: orphans}
	for _, r := range rows {
		w.clans[r.ID] = &Clan{id: r.ID, name: r.Name, faction: pb.Faction(r.Faction), xp: r.XP, created: r.CreatedAt,
			members: map[int64]*clanMember{}}
		w.nextClanID = max(w.nextClanID, r.ID)
	}
	for _, m := range members {
		c := w.clans[m.ClanID]
		if c == nil {
			op.ClanMemberDeletes = append(op.ClanMemberDeletes, m.CharacterID)
			continue
		}
		cm := &clanMember{charID: m.CharacterID, name: m.Name, class: pb.CharacterClass(m.Class), level: m.Level,
			role: pb.ClanRole(m.Role), donated: m.Donated, joined: m.JoinedAt}
		if m.LastPlayed != nil {
			cm.lastSeen = *m.LastPlayed
		}
		c.members[cm.charID] = cm
		w.clanByChar[cm.charID] = c
	}
	for id, c := range w.clans {
		if len(c.members) == 0 {
			delete(w.clans, id)
			op.ClanDeletes = append(op.ClanDeletes, id)
			continue
		}
		for _, m := range w.fixClanLeader(c) {
			op.ClanMemberSaves = append(op.ClanMemberSaves, memberRow(c, m))
		}
	}
	if len(op.ClanMemberDeletes)+len(op.ClanDeletes)+len(op.ClanMemberSaves) > 0 {
		w.log.Info("klan kayıtları düzeltildi", "silinen_uyelik", len(op.ClanMemberDeletes),
			"bos_klan", len(op.ClanDeletes), "rol_duzeltme", len(op.ClanMemberSaves))
		w.saver.Market(op)
	}
	w.log.Info("klanlar yüklendi", "klan", len(w.clans), "uye", len(w.clanByChar))
}

// fixClanLeader: klanda tam bir lider olsun; değişen üyelikleri döndürür.
func (w *World) fixClanLeader(c *Clan) []*clanMember {
	list := make([]*clanMember, 0, len(c.members))
	for _, m := range c.members {
		list = append(list, m)
	}
	// En yüksek rol, sonra en eski üye önce.
	slices.SortFunc(list, func(a, b *clanMember) int {
		if a.role != b.role {
			return cmp.Compare(b.role, a.role)
		}
		if !a.joined.Equal(b.joined) {
			return a.joined.Compare(b.joined)
		}
		return cmp.Compare(a.charID, b.charID)
	})
	var changed []*clanMember
	if list[0].role != pb.ClanRole_CLAN_LEADER {
		list[0].role = pb.ClanRole_CLAN_LEADER
		changed = append(changed, list[0])
	}
	for _, m := range list[1:] {
		if m.role == pb.ClanRole_CLAN_LEADER {
			m.role = pb.ClanRole_CLAN_OFFICER
			changed = append(changed, m)
		}
	}
	return changed
}

// clanOnJoin: oyuna giren üyenin listedeki bilgisini tazeler ve başının üstüne klan adını koyar.
func (w *World) clanOnJoin(p *Player) {
	c := w.clanOf(p)
	if c == nil {
		return
	}
	if m := c.members[p.char.ID]; m != nil {
		m.name, m.class, m.level = p.Name, p.Class, p.Level
	}
	w.setClanLook(p)
}

// clanOnRemove: oyundan çıkan üyenin son görülme anını yazar, bekleyen davetini düşürür.
func (w *World) clanOnRemove(p *Player) {
	delete(w.clanInvites, p.char.ID)
	if c := w.clanOf(p); c != nil {
		if m := c.members[p.char.ID]; m != nil {
			m.level, m.lastSeen = p.Level, time.Now()
		}
	}
}

// ---- İstekler ----

func (w *World) handleClanInfo(p *Player) { w.sendClanInfo(p) }

func (w *World) handleClanCreate(p *Player, req *pb.ClanCreateRequest) {
	cfg := w.clanCfg()
	now := time.Now()
	name, bad := cleanClanName(req.Name, cfg)
	switch {
	case p.bot != nil:
		return
	case w.clanOf(p) != nil:
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "Zaten bir klandasın.")
		return
	case p.Level < cfg.Kurma.Seviye:
		w.sendError(p, pb.ResultCode_ERR_LEVEL_TOO_LOW, fmt.Sprintf("Klan kurmak için en az %d. seviye olmalısın.", cfg.Kurma.Seviye))
		return
	case w.clanJoinWait(p, now) > 0:
		w.sendError(p, pb.ResultCode_ERR_COOLDOWN, "Klandan ayrıldığın için "+waitText(w.clanJoinWait(p, now))+" sonra klan kurabilirsin.")
		return
	case bad != "":
		w.sendError(p, pb.ResultCode_ERR_INVALID_NAME, bad)
		return
	case w.clanNameTaken(name):
		w.sendError(p, pb.ResultCode_ERR_NAME_TAKEN, "Bu adda bir klan var.")
		return
	case p.gold < cfg.Kurma.Gold:
		w.sendError(p, pb.ResultCode_ERR_NOT_ENOUGH_GOLD, fmt.Sprintf("Klan kurmak için %s Gold gerekli.", goldText(cfg.Kurma.Gold)))
		return
	}
	p.gold -= cfg.Kurma.Gold // oyundan silinir
	p.stateDirty = true
	w.nextClanID++
	c := &Clan{id: w.nextClanID, name: name, faction: p.Faction, created: now, members: map[int64]*clanMember{}}
	w.clans[c.id] = c
	m := w.addClanMember(c, p, pb.ClanRole_CLAN_LEADER, now)
	w.clanWrite(&store.MarketOp{ClanSaves: []store.ClanRow{clanRow(c)}, ClanMemberSaves: []store.ClanMemberRow{memberRow(c, m)}}, p)
	w.sendSystem(p, fmt.Sprintf("%s klanını kurdun (%s Gold).", name, goldText(cfg.Kurma.Gold)))
	w.sendClanInfo(p)
	w.log.Info("klan kuruldu", "klan", name, "lider", p.Name)
}

func (w *World) handleClanInvite(p *Player, req *pb.ClanInviteRequest) {
	cfg := w.clanCfg()
	now := time.Now()
	var t *Player
	if req.TargetId != 0 {
		t = w.players[req.TargetId]
	} else {
		t = w.byName[strings.ToLower(strings.TrimSpace(req.TargetName))]
	}
	c := w.clanOf(p)
	switch {
	case c == nil:
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "Bir klanda değilsin.")
		return
	case c.members[p.char.ID].role == pb.ClanRole_CLAN_MEMBER:
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "Yalnız Lider ve Yardımcı davet edebilir.")
		return
	case t == nil || t.conn == nil || t.bot != nil:
		w.sendError(p, pb.ResultCode_ERR_CHARACTER_NOT_FOUND, "Oyuncu çevrimiçi değil.")
		return
	case t == p:
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, "Kendini davet edemezsin.")
		return
	case blockedBy(t, p):
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, "Davet gönderilemedi.")
		return
	case t.Faction != c.faction:
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, "Klana yalnız kendi ırkından oyuncular girebilir.")
		return
	case w.clanOf(t) != nil:
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, t.Name+" zaten bir klanda.")
		return
	case t.clientVer < clanMinClient:
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, t.Name+" oyunun eski sürümünü kullanıyor; klana girmek için güncellemeli.")
		return
	case int32(len(c.members)) >= w.clanLevel(c).Uye:
		w.sendError(p, pb.ResultCode_ERR_LIMIT_REACHED, fmt.Sprintf("Klan dolu (%d kişi).", w.clanLevel(c).Uye))
		return
	case w.clanJoinWait(t, now) > 0:
		w.sendError(p, pb.ResultCode_ERR_COOLDOWN, t.Name+" klandan yeni ayrıldı; "+waitText(w.clanJoinWait(t, now))+" sonra davet edilebilir.")
		return
	}
	if inv, ok := w.clanInvites[t.char.ID]; ok && inv.from != p.char.ID && now.Before(inv.expires) {
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, t.Name+" başka bir klan davetine bakıyor, biraz sonra dene.")
		return
	}
	exp := now.Add(cfg.InviteWait())
	w.clanInvites[t.char.ID] = clanInvite{clanID: c.id, from: p.char.ID, expires: exp}
	t.conn.Send(&pb.Envelope{Payload: &pb.Envelope_ClanInvite{ClanInvite: &pb.ClanInvite{
		FromName: p.Name, ClanName: c.name, ExpiresMs: exp.UnixMilli(), ClanLevel: w.clanLevel(c).Seviye,
		Members: int32(len(c.members))}}})
	w.sendSystem(p, t.Name+" klana davet edildi.")
}

func (w *World) handleClanInviteReply(p *Player, req *pb.ClanInviteReply) {
	now := time.Now()
	inv, ok := w.clanInvites[p.char.ID]
	delete(w.clanInvites, p.char.ID)
	c := w.clans[inv.clanID]
	if !ok || now.After(inv.expires) || c == nil || (req.ClanName != "" && !strings.EqualFold(req.ClanName, c.name)) {
		if req.Accept {
			w.sendError(p, pb.ResultCode_ERR_NOT_FOUND, "Davetin süresi doldu.")
		}
		return
	}
	from := w.byChar[inv.from]
	if !req.Accept {
		if from != nil {
			w.sendSystem(from, p.Name+" klan davetini reddetti.")
		}
		return
	}
	switch {
	case w.clanOf(p) != nil:
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "Zaten bir klandasın.")
		return
	case p.Faction != c.faction:
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, "Bu klana yalnız kendi ırkından oyuncular girebilir.")
		return
	case int32(len(c.members)) >= w.clanLevel(c).Uye:
		w.sendError(p, pb.ResultCode_ERR_LIMIT_REACHED, "Klan dolu.")
		return
	case w.clanJoinWait(p, now) > 0:
		w.sendError(p, pb.ResultCode_ERR_COOLDOWN, "Klandan ayrıldığın için "+waitText(w.clanJoinWait(p, now))+" sonra klana girebilirsin.")
		return
	}
	if m := c.members[inv.from]; m == nil || m.role == pb.ClanRole_CLAN_MEMBER {
		w.sendError(p, pb.ResultCode_ERR_NOT_FOUND, "Davet eden artık davet edemiyor.")
		return
	}
	m := w.addClanMember(c, p, pb.ClanRole_CLAN_MEMBER, now)
	w.clanWrite(&store.MarketOp{ClanMemberSaves: []store.ClanMemberRow{memberRow(c, m)}})
	w.clanNotice(c, p.Name+" klana katıldı.")
	w.clanBroadcast(c)
}

func (w *World) handleClanLeave(p *Player) {
	c := w.clanOf(p)
	if c == nil {
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "Bir klanda değilsin.")
		return
	}
	if c.members[p.char.ID].role == pb.ClanRole_CLAN_LEADER {
		if len(c.members) == 1 {
			w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "Klanda tek kaldın: ayrılmak yerine klanı dağıtabilirsin.")
		} else {
			w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "Lider ayrılamaz: önce liderliği bir üyeye devret.")
		}
		return
	}
	now := time.Now()
	w.removeClanMember(c, p.char.ID)
	w.clanProg(p, now).AyrilmaMs = now.UnixMilli()
	w.clanWrite(&store.MarketOp{ClanMemberDeletes: []int64{p.char.ID}}, p)
	w.sendSystem(p, fmt.Sprintf("%s klanından ayrıldın. %s yeni bir klana giremezsin.", c.name, waitText(w.clanCfg().LeaveWait())))
	w.sendClanInfo(p)
	w.clanNotice(c, p.Name+" klandan ayrıldı.")
	w.clanBroadcast(c)
}

func (w *World) handleClanDisband(p *Player) {
	c := w.clanOf(p)
	switch {
	case c == nil:
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "Bir klanda değilsin.")
		return
	case c.members[p.char.ID].role != pb.ClanRole_CLAN_LEADER:
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "Klanı yalnız Lider dağıtabilir.")
		return
	case len(c.members) > 1:
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "Klanı dağıtmak için klanda tek kalmalısın.")
		return
	}
	w.removeClanMember(c, p.char.ID)
	delete(w.clans, c.id)
	for id, inv := range w.clanInvites {
		if inv.clanID == c.id {
			delete(w.clanInvites, id)
		}
	}
	w.clanWrite(&store.MarketOp{ClanDeletes: []int64{c.id}})
	w.castleClanGone(c.id, time.Now())
	w.sendSystem(p, c.name+" klanı dağıldı.")
	w.sendClanInfo(p)
	w.log.Info("klan dağıldı", "klan", c.name, "lider", p.Name)
}

func (w *World) handleClanKick(p *Player, req *pb.ClanKickRequest) {
	c := w.clanOf(p)
	if c == nil {
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "Bir klanda değilsin.")
		return
	}
	me, tm := c.members[p.char.ID], c.members[req.CharacterId]
	switch {
	case tm == nil:
		w.sendError(p, pb.ResultCode_ERR_NOT_FOUND, "Bu oyuncu klanında değil.")
		return
	case tm == me:
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "Kendini çıkaramazsın.")
		return
	case me.role == pb.ClanRole_CLAN_MEMBER:
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "Yalnız Lider ve Yardımcı üye çıkarabilir.")
		return
	case me.role == pb.ClanRole_CLAN_OFFICER && tm.role != pb.ClanRole_CLAN_MEMBER:
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "Yardımcı yalnız Üyeleri çıkarabilir.")
		return
	}
	w.removeClanMember(c, tm.charID)
	w.clanWrite(&store.MarketOp{ClanMemberDeletes: []int64{tm.charID}})
	if t := w.byChar[tm.charID]; t != nil {
		w.sendSystem(t, fmt.Sprintf("%s seni %s klanından çıkardı.", p.Name, c.name))
		w.sendClanInfo(t)
	}
	w.clanNotice(c, fmt.Sprintf("%s, %s tarafından klandan çıkarıldı.", tm.name, p.Name))
	w.clanBroadcast(c)
}

func (w *World) handleClanRole(p *Player, req *pb.ClanRoleRequest) {
	c := w.clanOf(p)
	if c == nil {
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "Bir klanda değilsin.")
		return
	}
	me, tm := c.members[p.char.ID], c.members[req.CharacterId]
	switch {
	case me.role != pb.ClanRole_CLAN_LEADER:
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "Rolleri yalnız Lider değiştirebilir.")
		return
	case tm == nil:
		w.sendError(p, pb.ResultCode_ERR_NOT_FOUND, "Bu oyuncu klanında değil.")
		return
	case tm == me:
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "Kendi rolünü değiştiremezsin; liderliği devretmek için bir üyeyi seç.")
		return
	case tm.role == req.Role:
		return
	}
	officers := 0
	for _, m := range c.members {
		if m.role == pb.ClanRole_CLAN_OFFICER {
			officers++
		}
	}
	var text string
	changed := []*clanMember{tm}
	switch req.Role {
	case pb.ClanRole_CLAN_LEADER:
		if tm.role == pb.ClanRole_CLAN_OFFICER {
			officers--
		}
		tm.role = pb.ClanRole_CLAN_LEADER
		me.role = pb.ClanRole_CLAN_MEMBER
		if officers < w.clanCfg().EnCokYardimci { // eski lider yer varsa Yardımcı olur
			me.role = pb.ClanRole_CLAN_OFFICER
		}
		changed = append(changed, me)
		text = fmt.Sprintf("%s liderliği devretti; yeni Lider: %s.", p.Name, tm.name)
	case pb.ClanRole_CLAN_OFFICER:
		if officers >= w.clanCfg().EnCokYardimci {
			w.sendError(p, pb.ResultCode_ERR_LIMIT_REACHED, fmt.Sprintf("Klanda en çok %d Yardımcı olabilir.", w.clanCfg().EnCokYardimci))
			return
		}
		tm.role = pb.ClanRole_CLAN_OFFICER
		text = tm.name + " Yardımcı oldu."
	case pb.ClanRole_CLAN_MEMBER:
		tm.role = pb.ClanRole_CLAN_MEMBER
		text = tm.name + " artık Üye."
	default:
		return
	}
	op := &store.MarketOp{}
	for _, m := range changed {
		op.ClanMemberSaves = append(op.ClanMemberSaves, memberRow(c, m))
	}
	w.clanWrite(op)
	w.clanNotice(c, text)
	w.clanBroadcast(c)
}

func (w *World) handleClanDonate(p *Player, req *pb.ClanDonateRequest) {
	cfg := w.clanCfg()
	now := time.Now()
	c := w.clanOf(p)
	pr := w.clanProg(p, now)
	if c == nil {
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "Bağış için bir klanda olmalısın.")
		return
	}
	if req.Tier < 0 || int(req.Tier) >= len(cfg.Bagis.Kademeler) {
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "Geçersiz bağış.")
		return
	}
	t := cfg.Bagis.Kademeler[req.Tier]
	switch {
	case pr.Bagis >= cfg.Bagis.Gunluk:
		w.sendError(p, pb.ResultCode_ERR_LIMIT_REACHED, fmt.Sprintf("Bugünkü %d bağış hakkını kullandın.", cfg.Bagis.Gunluk))
		return
	case p.gold < t.Gold:
		w.sendError(p, pb.ResultCode_ERR_NOT_ENOUGH_GOLD, "Gold'un yetmiyor.")
		return
	}
	before := w.clanLevel(c).Seviye
	p.gold -= t.Gold // oyundan silinir
	p.stateDirty = true
	pr.Bagis++
	pr.Para += t.Para
	c.xp += t.XP
	m := c.members[p.char.ID]
	m.donated += t.Gold
	w.clanWrite(&store.MarketOp{ClanSaves: []store.ClanRow{clanRow(c)}, ClanMemberSaves: []store.ClanMemberRow{memberRow(c, m)}}, p)
	w.sendSystem(p, fmt.Sprintf("%s Gold bağışladın: klana +%d XP, sana +%d klan parası.", goldText(t.Gold), t.XP, t.Para))
	if after := w.clanLevel(c); after.Seviye > before {
		w.clanNotice(c, fmt.Sprintf("Klan %d. seviyeye çıktı! Üye yeri: %d.", after.Seviye, after.Uye))
	}
	w.clanBroadcast(c)
}

func (w *World) handleClanShopBuy(p *Player, req *pb.ClanShopBuyRequest) {
	cfg := w.clanCfg()
	now := time.Now()
	s := cfg.ShopItem(req.Id)
	c := w.clanOf(p)
	pr := w.clanProg(p, now)
	switch {
	case s == nil:
		w.sendError(p, pb.ResultCode_ERR_NOT_FOUND, "Bu eşya klan dükkânında yok.")
		return
	case c == nil:
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "Klan dükkânı için bir klanda olmalısın.")
		return
	case w.clanLevel(c).Seviye < s.KlanSeviye:
		w.sendError(p, pb.ResultCode_ERR_LEVEL_TOO_LOW, fmt.Sprintf("Bu eşya klan %d. seviyeye çıkınca açılır.", s.KlanSeviye))
		return
	case pr.Alinan[s.Kod] >= s.Sinir:
		w.sendError(p, pb.ResultCode_ERR_LIMIT_REACHED, fmt.Sprintf("Bu hafta bundan %d kez aldın (sınır pazartesi yenilenir).", s.Sinir))
		return
	case pr.Para < s.Fiyat:
		w.sendError(p, pb.ResultCode_ERR_NOT_ENOUGH_GOLD, "Klan paran yetmiyor.")
		return
	case !p.inv.Space(w.data, []gamedata.ItemCount{{Item: s.Esya, Count: int(s.Adet)}}):
		w.sendError(p, pb.ResultCode_ERR_INVENTORY_FULL, "Çantada yer yok.")
		return
	}
	p.inv.Add(w.data, s.Esya, int(s.Adet))
	p.invDirty = true
	pr.Para -= s.Fiyat
	if pr.Alinan == nil {
		pr.Alinan = map[string]int32{}
	}
	pr.Alinan[s.Kod]++
	w.saveAsync(p)
	name := s.Esya
	if it := w.data.Items[s.Esya]; it != nil {
		name = it.Ad
	}
	if s.Adet > 1 {
		name = fmt.Sprintf("%d %s", s.Adet, name)
	}
	w.sendSystem(p, fmt.Sprintf("Klan dükkânından %s aldın (%d klan parası).", name, s.Fiyat))
	w.sendClanInfo(p)
}

// clanChat: "/k mesaj" (CHAT_CLAN): klanın çevrimiçi üyelerine.
func (w *World) clanChat(p *Player, msg *pb.Envelope) {
	c := w.clanOf(p)
	if c == nil {
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "Bir klanda değilsin.")
		return
	}
	for id := range c.members {
		if op := w.byChar[id]; op != nil && op.conn != nil && op.clientVer >= clanMinClient {
			op.conn.Send(msg)
		}
	}
}

// gmClan: GM deneme komutları (/klanxp 5000, /klanpara 1000).
func (w *World) gmClan(p *Player, cmd string, n int64) {
	switch cmd {
	case "/klanxp":
		c := w.clanOf(p)
		if c == nil {
			w.sendSystem(p, "Bir klanda değilsin.")
			return
		}
		c.xp = max(0, c.xp+n)
		w.clanWrite(&store.MarketOp{ClanSaves: []store.ClanRow{clanRow(c)}})
		w.sendSystem(p, fmt.Sprintf("Klan XP: %d (seviye %d).", c.xp, w.clanLevel(c).Seviye))
		w.clanBroadcast(c)
	case "/klanpara":
		w.clanProg(p, time.Now()).Para = max(0, n)
		w.saveAsync(p)
		w.sendSystem(p, fmt.Sprintf("Klan paran: %d.", max(0, n)))
		w.sendClanInfo(p)
	}
}
