package game

import (
	"fmt"
	"math"
	"strings"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// Parti: aynı ırktan (ulustan) en fazla genel.yaml → parti.en_fazla_uye oyuncu birlikte canavar keser.
// Partinin kestiği canavarın XP'si ve Gold'u yakındaki üyelere bölünür; ganimet sandığa düşmez,
// eşyalar sırayla üyelerin çantasına girer. Parti bellekte tutulur (sunucu kapanınca dağılır);
// üye oyundan çıkınca (bağlantı kopup bekleme süresi dolunca) partiden ayrılır.

type Party struct {
	id       int64
	leader   int64   // karakter numarası
	members  []int64 // karakter numaraları, katılma sırasıyla
	nextLoot int     // sıradaki ganimetin gideceği üyenin members içindeki yeri
	lastSent string  // son gönderilen PartyState'in özeti (değişmediyse tekrar gönderilmez)
}

type partyInvite struct {
	from    int64 // davet edenin karakter numarası
	expires time.Time
}

func (w *World) partyOf(p *Player) *Party {
	if p == nil || p.char == nil {
		return nil
	}
	return w.partyByChar[p.char.ID]
}

func (w *World) partyCfg() gamedata.Parti { return w.data.Genel.Parti }

// handlePartyInvite: lider (ya da partisi olmayan oyuncu) aynı ırktan birini davet eder.
func (w *World) handlePartyInvite(p *Player, req *pb.PartyInviteRequest) {
	var t *Player
	if req.TargetId != 0 {
		t = w.players[req.TargetId]
	} else {
		t = w.byName[strings.ToLower(strings.TrimSpace(req.TargetName))]
	}
	pt := w.partyOf(p)
	switch {
	case t == nil || t.conn == nil:
		w.sendError(p, pb.ResultCode_ERR_CHARACTER_NOT_FOUND, "oyuncu çevrimiçi değil")
		return
	case t == p:
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, "kendini davet edemezsin")
		return
	case blockedBy(t, p):
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, "Davet gönderilemedi.")
		return
	case inJungle(p) || inJungle(t):
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, "Jungle sürerken parti değiştirilemez")
		return
	case (t.castle != nil || p.castle != nil) && !ally(t, p):
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, "Kale Savaşı'nda yalnız savaştaki klan arkadaşlarınla parti kurabilirsin")
		return
	case t.Faction != p.Faction:
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, "sadece kendi ırkından oyuncularla parti kurabilirsin")
		return
	case pt != nil && pt.leader != p.char.ID:
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, "sadece parti lideri davet edebilir")
		return
	case pt != nil && len(pt.members) >= w.partyCfg().EnFazlaUye:
		w.sendError(p, pb.ResultCode_ERR_LIMIT_REACHED, fmt.Sprintf("parti dolu (en fazla %d kişi)", w.partyCfg().EnFazlaUye))
		return
	case w.partyOf(t) != nil:
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, t.Name+" zaten bir partide")
		return
	case !w.partyLevelOK(pt, p, t):
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, fmt.Sprintf("parti üyeleri arasındaki seviye farkı en fazla %d olabilir", w.partyCfg().EnFazlaSeviyeFarki))
		return
	}
	if inv, ok := w.partyInvites[t.char.ID]; ok && inv.from != p.char.ID && time.Now().Before(inv.expires) {
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, t.Name+" başka bir parti davetine bakıyor, biraz sonra dene")
		return
	}
	exp := time.Now().Add(time.Duration(w.partyCfg().DavetSuresi * float64(time.Second)))
	w.partyInvites[t.char.ID] = partyInvite{from: p.char.ID, expires: exp}
	n := int32(1)
	if pt != nil {
		n = int32(len(pt.members))
	}
	t.conn.Send(&pb.Envelope{Payload: &pb.Envelope_PartyInvite{PartyInvite: &pb.PartyInvite{
		FromName: p.Name, FromId: p.ID, ExpiresMs: exp.UnixMilli(), Members: n}}})
	w.sendSystem(p, t.Name+" partiye davet edildi.")
}

// partyLevelOK: yeni üye katılınca partideki en yüksek ve en düşük seviye arasındaki fark
// genel.yaml → parti.en_fazla_seviye_farki'yi geçmemeli (kurgu 12). pt nil ise parti henüz kurulmamıştır.
func (w *World) partyLevelOK(pt *Party, leader, joiner *Player) bool {
	limit := w.partyCfg().EnFazlaSeviyeFarki
	if limit <= 0 {
		return true
	}
	lo, hi := min(leader.Level, joiner.Level), max(leader.Level, joiner.Level)
	if pt != nil {
		for _, id := range pt.members {
			if m := w.byChar[id]; m != nil {
				lo, hi = min(lo, m.Level), max(hi, m.Level)
			}
		}
	}
	return hi-lo <= limit
}

func (w *World) handlePartyInviteReply(p *Player, req *pb.PartyInviteReply) {
	inv, ok := w.partyInvites[p.char.ID]
	delete(w.partyInvites, p.char.ID)
	from := w.byChar[inv.from]
	if !ok || time.Now().After(inv.expires) || from == nil ||
		(req.FromName != "" && !strings.EqualFold(req.FromName, from.Name)) {
		if req.Accept {
			w.sendError(p, pb.ResultCode_ERR_NOT_FOUND, "davetin süresi doldu")
		}
		return
	}
	if !req.Accept {
		w.sendSystem(from, p.Name+" parti davetini reddetti.")
		return
	}
	w.joinParty(p, from)
}

// joinParty, p'yi from'un partisine katar; from'un partisi yoksa onun liderliğinde kurar. Olmazsa nedenini yazar.
func (w *World) joinParty(p, from *Player) bool {
	if w.partyOf(p) != nil {
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, "zaten bir partidesin")
		return false
	}
	if inJungle(p) || inJungle(from) {
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, "Jungle sürerken parti değiştirilemez")
		return false
	}
	if from.Faction != p.Faction || !ally(from, p) {
		return false
	}
	pt := w.partyOf(from)
	switch {
	case pt != nil && pt.leader != from.char.ID:
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, "davet eden artık parti lideri değil")
		return false
	case pt != nil && len(pt.members) >= w.partyCfg().EnFazlaUye:
		w.sendError(p, pb.ResultCode_ERR_LIMIT_REACHED, "parti dolu")
		return false
	case !w.partyLevelOK(pt, from, p):
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, fmt.Sprintf("parti üyeleri arasındaki seviye farkı en fazla %d olabilir", w.partyCfg().EnFazlaSeviyeFarki))
		return false
	}
	if pt == nil {
		w.nextPartyID++
		pt = &Party{id: w.nextPartyID, leader: from.char.ID, members: []int64{from.char.ID}}
		w.parties[pt.id] = pt
		w.partyByChar[from.char.ID] = pt
	}
	pt.members = append(pt.members, p.char.ID)
	w.partyByChar[p.char.ID] = pt
	delete(w.partyInvites, p.char.ID)
	delete(w.board, p.char.ID)
	w.partyNotice(pt, p.Name+" partiye katıldı.")
	w.sendPartyState(pt, true)
	return true
}

func (w *World) handlePartyLeave(p *Player) {
	if pt := w.partyOf(p); pt != nil {
		w.leaveParty(pt, p.char.ID, p.Name+" partiden ayrıldı.")
		return
	}
	w.handleHireWait(p, &pb.HireWaitRequest{Waiting: true}) // yalnız kiralık botlarla: hepsi beklemeye geçer
}

func (w *World) handlePartyKick(p *Player, req *pb.PartyKickRequest) {
	pt := w.partyOf(p)
	if h := w.hireByChar(p, req.CharacterId); pt == nil && h != nil {
		w.handleHireWait(p, &pb.HireWaitRequest{Id: h.No, Waiting: true})
		return
	}
	if pt == nil || pt.leader != p.char.ID {
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, "sadece parti lideri üye çıkarabilir")
		return
	}
	if req.CharacterId == p.char.ID || w.partyByChar[req.CharacterId] != pt {
		return
	}
	name := "Bir üye"
	if t := w.byChar[req.CharacterId]; t != nil {
		name = t.Name
		w.sendSystem(t, "Partiden çıkarıldın.")
	}
	w.leaveParty(pt, req.CharacterId, name+" partiden çıkarıldı.")
}

func (w *World) handlePartyLeader(p *Player, req *pb.PartyLeaderRequest) {
	pt := w.partyOf(p)
	if pt == nil || pt.leader != p.char.ID || w.partyByChar[req.CharacterId] != pt {
		return
	}
	pt.leader = req.CharacterId
	if t := w.byChar[req.CharacterId]; t != nil {
		w.partyNotice(pt, t.Name+" artık parti lideri.")
	}
	w.sendPartyState(pt, true)
}

// leaveParty, üyeyi partiden çıkarır; tek kişi kalırsa parti dağılır.
func (w *World) leaveParty(pt *Party, charID int64, notice string) {
	idx := -1
	for i, id := range pt.members {
		if id == charID {
			idx = i
		}
	}
	if idx < 0 {
		return
	}
	pt.members = append(pt.members[:idx], pt.members[idx+1:]...)
	delete(w.partyByChar, charID)
	if pt.nextLoot > idx {
		pt.nextLoot--
	}
	if len(pt.members) > 0 {
		pt.nextLoot %= len(pt.members)
	}
	if p := w.byChar[charID]; p != nil {
		w.sendPartyStateTo(p, &pb.PartyState{MaxMembers: int32(w.partyCfg().EnFazlaUye)})
	}
	if len(pt.members) <= 1 {
		for _, id := range pt.members {
			delete(w.partyByChar, id)
			if p := w.byChar[id]; p != nil {
				w.sendSystem(p, notice+" Parti dağıldı.")
				w.sendPartyStateTo(p, &pb.PartyState{MaxMembers: int32(w.partyCfg().EnFazlaUye)})
			}
		}
		delete(w.parties, pt.id)
		return
	}
	if pt.leader == charID {
		pt.leader = pt.members[0]
		if l := w.byChar[pt.leader]; l != nil {
			notice += " Yeni lider: " + l.Name + "."
		}
	}
	w.partyNotice(pt, notice)
	w.sendPartyState(pt, true)
}

// partyNotice, partideki herkese sistem mesajı gönderir.
func (w *World) partyNotice(pt *Party, text string) {
	for _, id := range pt.members {
		if p := w.byChar[id]; p != nil {
			w.sendSystem(p, text)
		}
	}
}

func (w *World) partyChat(p *Player, msg *pb.Envelope) {
	pt := w.partyOf(p)
	if pt == nil {
		w.sendError(p, pb.ResultCode_ERR_NOT_FOUND, "partide değilsin")
		return
	}
	for _, id := range pt.members {
		if op := w.byChar[id]; op != nil && op.conn != nil {
			op.conn.Send(msg)
		}
	}
}

func (w *World) partyStateMsg(pt *Party) *pb.PartyState {
	st := &pb.PartyState{MaxMembers: int32(w.partyCfg().EnFazlaUye), ShareRange: float32(w.partyCfg().PaylasimMesafesi)}
	for i, id := range pt.members {
		p := w.byChar[id]
		if p == nil {
			continue
		}
		st.Members = append(st.Members, &pb.PartyMember{
			CharacterId: id, EntityId: p.ID, Name: p.Name, Class: p.Class, Level: p.Level,
			Hp: p.HP, MaxHp: p.MaxHP, Mp: p.MP, MaxMp: p.dv.MaxMP, Leader: id == pt.leader,
			Online: p.conn != nil, Dead: p.Dead, MapId: w.mapID(p.X, p.Z),
			Position: &pb.Vec2{X: float32(math.Round(float64(p.X))), Z: float32(math.Round(float64(p.Z)))},
			NextLoot: i == pt.nextLoot,
		})
	}
	return st
}

func (w *World) sendPartyStateTo(p *Player, st *pb.PartyState) {
	if p.conn != nil && p.ready {
		p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_PartyState{PartyState: st}})
	}
}

// sendPartyState, durum değiştiyse (ya da force) partideki herkese gönderir.
func (w *World) sendPartyState(pt *Party, force bool) {
	st := w.partyStateMsg(pt)
	key := st.String()
	if !force && key == pt.lastSent {
		return
	}
	pt.lastSent = key
	for _, id := range pt.members {
		if p := w.byChar[id]; p != nil {
			w.sendPartyStateTo(p, st)
		}
	}
}

// updateParties: saniyede bir can/konum değişikliklerini gönderir, süresi dolan davetleri siler.
func (w *World) updateParties(now time.Time) {
	for _, pt := range w.parties {
		w.sendPartyState(pt, false)
	}
	for id, inv := range w.partyInvites {
		if now.After(inv.expires) {
			delete(w.partyInvites, id)
		}
	}
	w.sweepBoard(now)
}

// partyOnRemove: oyuncu oyundan tamamen çıkınca partiden ayrılır.
func (w *World) partyOnRemove(p *Player) {
	delete(w.partyInvites, p.char.ID)
	delete(w.board, p.char.ID)
	if pt := w.partyOf(p); pt != nil {
		w.leaveParty(pt, p.char.ID, p.Name+" oyundan çıktı.")
	}
}

// partyShareMembers, canavarın ödülünü paylaşacak üyeler: ölü olmayan, canavarla aynı haritada ve
// paylaşım mesafesi içinde olanlar (katılma sırasıyla).
func (w *World) partyShareMembers(pt *Party, m *Monster) []*Player {
	r := float32(w.partyCfg().PaylasimMesafesi)
	mapID := w.mapID(m.X, m.Z)
	var out []*Player
	for _, id := range pt.members {
		p := w.byChar[id]
		if p != nil && !p.Dead && p.inst == m.inst && w.mapID(p.X, p.Z) == mapID && within(p.X, p.Z, m.X, m.Z, r) {
			out = append(out, p)
		}
	}
	return out
}

// rewardPartyKill: partinin kestiği canavarın ödülü. XP ve Gold yakındaki üyelere bölünür,
// eşyalar sırayla üyelerin çantasına girer. killer ödülü hak eden üyedir (paylaşanlar arasında olmasa da
// sandık gerekirse onun adına düşer).
func (w *World) rewardPartyKill(pt *Party, killer *Player, m *Monster) {
	share := w.partyShareMembers(pt, m)
	if len(share) == 0 {
		if !killer.Dead {
			w.rewardKill(killer, m)
		}
		return
	}
	def := m.def
	n := len(share)
	cfg := w.partyCfg()
	for _, mb := range share {
		w.wearGear(mb, w.data.Genel.Tamir.KesimAsinma)
	}

	// XP: toplam = XP × (1 + bonus × (n − 1)), eşit bölünür; her üyenin seviye farkı ayrı uygulanır.
	total := float64(m.xp) * (1 + cfg.XPBonusUyeBasina*float64(n-1))
	each := int64(math.Round(total / float64(n)))
	for _, p := range share {
		xp := w.xpWithBonus(p, greyXP(w.data, each, p.Level, m.Level), time.Now())
		w.sendSystem(p, fmt.Sprintf("%s öldü (parti, %d kişi): +%d XP", def.Ad, n, xp))
		w.addXP(p, xp)
		w.questKill(p, def.Kod)
		w.hazineKesim(p, m, time.Now())
	}
	w.bossDefeated(m, share)

	// Gold: eşit bölünür, artanı sıradaki üyeler alır.
	gold := def.Gold[0]
	if def.Gold[1] > def.Gold[0] {
		gold += w.rng.Int64N(def.Gold[1] - def.Gold[0] + 1)
	}
	gold = int64(math.Round(float64(gold) * m.goldMul))
	if gold > 0 {
		per, rest := gold/int64(n), gold%int64(n)
		for i, p := range share {
			g := per
			if int64(i) < rest {
				g++
			}
			if g > 0 {
				p.gold += g
				p.stateDirty = true
				w.sendSystem(p, fmt.Sprintf("+%s Gold", binlik(g)))
			}
		}
	}

	// Ganimet: drop şansı paylaşanların en yüksek seviyelisine göre hesaplanır (düşük seviyeli üye
	// partiye alınarak nadir drop cezası atlatılmasın).
	top := share[0]
	for _, p := range share[1:] {
		if p.Level > top.Level {
			top = p
		}
	}
	got := w.rollDrops(top, m)
	var leftover []gamedata.ItemCount
	for _, ic := range got {
		ic = w.giveLootInTurn(pt, share, ic, def.Ad)
		if ic.Count > 0 {
			leftover = append(leftover, ic)
		}
	}
	if len(leftover) > 0 {
		owner := killer
		if owner.Dead {
			owner = share[0]
		}
		w.partyNotice(pt, "Partide kimsenin çantasında yer yok: kalan ganimet "+owner.Name+" için sandığa düştü.")
		w.dropChest(owner, m, 0, leftover)
	}
	w.sendPartyState(pt, true) // sıradaki ganimet göstergesi değişti
}

// giveLootInTurn, bir eşya yığınını sıradaki üyenin çantasına koyar; çantası dolu (ya da uzakta) olan atlanır.
// Kalan miktarı döndürür (kimsede yer yoksa > 0).
func (w *World) giveLootInTurn(pt *Party, share []*Player, ic gamedata.ItemCount, monster string) gamedata.ItemCount {
	near := make(map[int64]*Player, len(share))
	for _, p := range share {
		near[p.char.ID] = p
	}
	it := w.data.Items[ic.Item]
	for range len(pt.members) {
		if ic.Count == 0 {
			break
		}
		i := pt.nextLoot % len(pt.members)
		p := near[pt.members[i]]
		pt.nextLoot = (i + 1) % len(pt.members)
		if p == nil {
			continue // uzakta, ölü ya da başka haritada: sıra ona gelmişti ama ganimet sonrakine geçer
		}
		got := int(p.inv.Add(w.data, ic.Item, ic.Count))
		if got == 0 {
			w.sendSystem(p, "Çantan dolu: "+it.Ad+" sıradaki üyeye geçti.")
			continue
		}
		ic.Count -= got
		p.invDirty = true
		label := it.Ad
		if got > 1 {
			label = fmt.Sprintf("%s ×%d", it.Ad, got)
		}
		w.sendSystem(p, "Eşya (parti sırası): "+label)
		for _, o := range share {
			if o != p {
				w.sendSystem(o, p.Name+" aldı: "+label)
			}
		}
		if it.Nadir || it.Unique {
			kind := "nadir"
			if it.Unique {
				kind = "unique"
			}
			w.announceItem(fmt.Sprintf("%s, %s'den %s eşya düşürdü: %s!", p.Name, monster, kind, it.Ad), it.Kod)
			w.log.Info(kind+" eşya", "oyuncu", p.Name, "esya", it.Kod, "canavar", monster, "parti", pt.id)
		}
	}
	return ic
}
