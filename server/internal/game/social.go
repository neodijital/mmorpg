package game

import (
	"context"
	"errors"
	"fmt"
	"sort"
	"strings"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
	"mmo/internal/store"
)

// Arkadaş listesi ve engelleme (genel.yaml → arkadas).
//
//   - İstek yalnız çevrimiçi ve aynı ırktan oyuncuya gider (menüde ad yazarak ya da oyuncuya dokunup). Karşı taraf
//     kabul edince arkadaşlık iki tarafa da kalıcı yazılır; listeden çıkarmak ikisinden de siler.
//   - Listede çevrimiçi durumu, seviye, sınıf ve harita görünür (çevrimdışıysa son bilinen hâli). Arkadaş oyuna
//     girince ya da çıkınca listesinde olanlara sistem satırı düşer ve listeleri yenilenir.
//   - Engellenen oyuncu engelleyene özel mesaj, parti daveti, takas isteği, arkadaşlık isteği ve posta gönderemez;
//     ona yalnız "gönderilemedi" denir. Engellemek arkadaşlığı da siler.
//
// Arkadaşlar ve engeller girişte veritabanından okunur (Server.enterWorld) ve oyuncunun üstünde tutulur;
// değişiklikler saver'dan MarketOp ile yazılır.

// socialMinClient: arkadaş listesini ve postayı bilen en eski istemci (Settings.ClientVersion, 0.89.0).
// Daha eskilere istek ve posta bildirimi gönderilmez; onlara gelen posta kutuda bekler.
const socialMinClient = 10

// friendInfo: arkadaşın çevrimdışıyken gösterilen son bilinen hâli.
type friendInfo struct {
	name  string
	class int16
	level int32
	mapID int32
}

// errNoLookup: veritabanı yok (testte charLookup verilmedi).
var errNoLookup = errors.New("karakter araması yok")

func (w *World) friendCfg() gamedata.Arkadas { return w.data.Genel.Arkadas }

// SetCharLookup, ada göre karakter arayan işlevi verir (sunucuda store.LookupChar).
func (w *World) SetCharLookup(fn func(ctx context.Context, name string, asker int64) (*store.CharBrief, error)) {
	w.charLookup = fn
}

// evCall: arka planda biten bir işin dünya döngüsünde çalışacak devamı.
type evCall struct{ fn func() }

// lookupChar, adı verilen karakteri veritabanında arar ve cb'yi dünya döngüsünde çağırır. Arama ağ/veritabanı
// beklediği için arka planda yapılır (testte lookupSync ile hemen).
func (w *World) lookupChar(name string, asker int64, cb func(*store.CharBrief, error)) {
	if cleanText(name, false) != name || name == "" { // böyle bir ad olamaz; veritabanı da 0 baytını reddeder
		cb(nil, store.ErrNotFound)
		return
	}
	fn := w.charLookup
	if fn == nil {
		cb(nil, errNoLookup)
		return
	}
	if w.lookupSync {
		cb(fn(context.Background(), name, asker))
		return
	}
	go func() {
		ctx, cancel := context.WithTimeout(context.Background(), 5*time.Second)
		b, err := fn(ctx, name, asker)
		cancel()
		w.Post(evCall{fn: func() { cb(b, err) }})
	}()
}

// loadSocial, girişte okunan arkadaş ve engel listelerini oyuncuya koyar.
func (p *Player) loadSocial(friends []store.FriendRow, blocks []store.BlockRow) {
	p.friends = make(map[int64]*friendInfo, len(friends))
	for _, f := range friends {
		p.friends[f.ID] = &friendInfo{name: f.Name, class: f.Class, level: f.Level, mapID: f.MapID}
	}
	p.blocks = make(map[int64]string, len(blocks))
	for _, b := range blocks {
		p.blocks[b.ID] = b.Name
	}
}

// blocks, owner from'u engellemiş mi.
func (owner *Player) blocksChar(from int64) bool {
	_, ok := owner.blocks[from]
	return ok
}

// blockedBy, t oyuncusu p'yi engellemişse true döner (özel mesaj, davet, takas, istek için).
func blockedBy(t, p *Player) bool {
	return t != nil && p != nil && p.char != nil && t.blocksChar(p.char.ID)
}

func (w *World) mapName(id int32) string {
	for _, h := range w.data.Maps {
		if h.ID == id {
			return h.Ad
		}
	}
	return ""
}

// friendListMsg, oyuncunun arkadaş listesini (çevrimiçiler önce, sonra ada göre) hazırlar.
func (w *World) friendListMsg(p *Player) *pb.Envelope {
	fl := &pb.FriendList{MaxFriends: int32(w.friendCfg().EnFazla), MaxBlocked: int32(w.friendCfg().EnFazlaEngel)}
	for id, f := range p.friends {
		e := &pb.FriendEntry{CharacterId: id, Name: f.name, Class: pb.CharacterClass(f.class), Level: f.level,
			MapName: w.mapName(f.mapID)}
		if o := w.byChar[id]; o != nil && o.conn != nil {
			e.Online, e.Level, e.Class = true, o.Level, o.Class
			if h := w.data.MapAt(o.X, o.Z); h != nil {
				e.MapName = h.Ad
			}
		}
		fl.Friends = append(fl.Friends, e)
	}
	sort.Slice(fl.Friends, func(i, j int) bool {
		a, b := fl.Friends[i], fl.Friends[j]
		if a.Online != b.Online {
			return a.Online
		}
		return strings.ToLower(a.Name) < strings.ToLower(b.Name)
	})
	for id, name := range p.blocks {
		fl.Blocked = append(fl.Blocked, &pb.BlockedEntry{CharacterId: id, Name: name})
	}
	sort.Slice(fl.Blocked, func(i, j int) bool { return strings.ToLower(fl.Blocked[i].Name) < strings.ToLower(fl.Blocked[j].Name) })
	now := time.Now()
	for from, exp := range w.friendInvites[p.char.ID] {
		if now.Before(exp) {
			if o := w.byChar[from]; o != nil {
				fl.Requests = append(fl.Requests, o.Name)
			}
		}
	}
	sort.Strings(fl.Requests)
	return &pb.Envelope{Payload: &pb.Envelope_FriendList{FriendList: fl}}
}

func (w *World) sendFriendList(p *Player) {
	if p != nil && p.conn != nil && p.clientVer >= socialMinClient {
		p.conn.Send(w.friendListMsg(p))
	}
}

func (w *World) handleFriendAdd(p *Player, req *pb.FriendAddRequest) {
	var t *Player
	if req.TargetId != 0 {
		t = w.players[req.TargetId]
	} else {
		t = w.byName[strings.ToLower(strings.TrimSpace(req.Name))]
	}
	cfg := w.friendCfg()
	switch {
	case t == nil || t.conn == nil || t.bot != nil:
		w.sendError(p, pb.ResultCode_ERR_CHARACTER_NOT_FOUND, "Oyuncu çevrimiçi değil. Arkadaşlık isteği yalnız çevrimiçi oyuncuya gider.")
		return
	case t == p:
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, "Kendini arkadaş ekleyemezsin.")
		return
	case t.Faction != p.Faction:
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, "Yalnız kendi ırkından oyuncularla arkadaş olabilirsin.")
		return
	case p.friends[t.char.ID] != nil:
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, t.Name+" zaten arkadaş listende.")
		return
	case p.blocksChar(t.char.ID):
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, t.Name+" engelleme listende; önce engeli kaldır.")
		return
	case len(p.friends) >= cfg.EnFazla:
		w.sendError(p, pb.ResultCode_ERR_LIMIT_REACHED, fmt.Sprintf("Arkadaş listen dolu (en fazla %d kişi).", cfg.EnFazla))
		return
	case blockedBy(t, p) || t.clientVer < socialMinClient:
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, "Arkadaşlık isteği gönderilemedi.")
		return
	case len(t.friends) >= cfg.EnFazla:
		w.sendError(p, pb.ResultCode_ERR_LIMIT_REACHED, t.Name+" adlı oyuncunun arkadaş listesi dolu.")
		return
	}
	// Karşı taraf zaten bize istek atmışsa bu istek onu kabul etmek demektir.
	if exp, ok := w.friendInvites[p.char.ID][t.char.ID]; ok && time.Now().Before(exp) {
		w.acceptFriend(p, t)
		return
	}
	exp := time.Now().Add(time.Duration(cfg.DavetSuresi * float64(time.Second)))
	if w.friendInvites[t.char.ID] == nil {
		w.friendInvites[t.char.ID] = make(map[int64]time.Time)
	}
	w.friendInvites[t.char.ID][p.char.ID] = exp
	t.conn.Send(&pb.Envelope{Payload: &pb.Envelope_FriendInvite{FriendInvite: &pb.FriendInvite{
		FromName: p.Name, ExpiresMs: exp.UnixMilli()}}})
	w.sendFriendList(t)
	w.sendSystem(p, t.Name+" adlı oyuncuya arkadaşlık isteği gönderildi.")
}

func (w *World) handleFriendInviteReply(p *Player, req *pb.FriendInviteReply) {
	from := w.byName[strings.ToLower(strings.TrimSpace(req.FromName))]
	if from == nil {
		w.dropFriendInviteByName(p, req.FromName)
		w.sendError(p, pb.ResultCode_ERR_CHARACTER_NOT_FOUND, "İsteği gönderen oyundan çıkmış.")
		w.sendFriendList(p)
		return
	}
	exp, ok := w.friendInvites[p.char.ID][from.char.ID]
	delete(w.friendInvites[p.char.ID], from.char.ID)
	if !ok || time.Now().After(exp) {
		w.sendError(p, pb.ResultCode_ERR_NOT_FOUND, "Arkadaşlık isteğinin süresi doldu.")
		w.sendFriendList(p)
		return
	}
	if !req.Accept {
		w.sendSystem(from, p.Name+" arkadaşlık isteğini reddetti.")
		w.sendFriendList(p)
		return
	}
	w.acceptFriend(p, from)
}

func (w *World) dropFriendInviteByName(p *Player, name string) {
	name = strings.ToLower(strings.TrimSpace(name))
	for id := range w.friendInvites[p.char.ID] {
		if o := w.byChar[id]; o == nil || strings.ToLower(o.Name) == name {
			delete(w.friendInvites[p.char.ID], id)
		}
	}
}

// acceptFriend, p ile o'yu arkadaş yapar (sınırlar yeniden denetlenir).
func (w *World) acceptFriend(p, o *Player) {
	cfg := w.friendCfg()
	switch {
	case p.friends[o.char.ID] != nil:
		w.sendFriendList(p)
		return
	case len(p.friends) >= cfg.EnFazla:
		w.sendError(p, pb.ResultCode_ERR_LIMIT_REACHED, fmt.Sprintf("Arkadaş listen dolu (en fazla %d kişi).", cfg.EnFazla))
		return
	case len(o.friends) >= cfg.EnFazla:
		w.sendError(p, pb.ResultCode_ERR_LIMIT_REACHED, o.Name+" adlı oyuncunun arkadaş listesi dolu.")
		return
	case p.Faction != o.Faction || blockedBy(p, o) || blockedBy(o, p):
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, "Arkadaş eklenemedi.")
		return
	}
	delete(w.friendInvites[p.char.ID], o.char.ID)
	delete(w.friendInvites[o.char.ID], p.char.ID)
	p.friends[o.char.ID] = w.friendOf(o)
	o.friends[p.char.ID] = w.friendOf(p)
	w.saver.Market(&store.MarketOp{FriendAdds: []store.FriendPair{{A: p.char.ID, B: o.char.ID}}})
	w.sendSystem(p, o.Name+" artık arkadaşın.")
	w.sendSystem(o, p.Name+" artık arkadaşın.")
	w.sendFriendList(p)
	w.sendFriendList(o)
}

func (w *World) friendOf(o *Player) *friendInfo {
	return &friendInfo{name: o.Name, class: int16(o.Class), level: o.Level, mapID: w.mapID(o.X, o.Z)}
}

func (w *World) handleFriendRemove(p *Player, req *pb.FriendRemoveRequest) {
	f := p.friends[req.CharacterId]
	if f == nil {
		w.sendFriendList(p)
		return
	}
	w.unfriend(p.char.ID, req.CharacterId)
	w.sendSystem(p, f.name+" arkadaş listenden çıkarıldı.")
}

// unfriend, iki karakterin arkadaşlığını iki taraftan da siler (biri çevrimdışı olabilir).
func (w *World) unfriend(a, b int64) {
	w.saver.Market(&store.MarketOp{FriendDels: []store.FriendPair{{A: a, B: b}}})
	for _, pair := range [2][2]int64{{a, b}, {b, a}} {
		if o := w.byChar[pair[0]]; o != nil && o.friends != nil {
			if _, ok := o.friends[pair[1]]; ok {
				delete(o.friends, pair[1])
				w.sendFriendList(o)
			}
		}
	}
}

func (w *World) handleBlock(p *Player, req *pb.BlockRequest) {
	if req.Unblock {
		name, ok := p.blocks[req.CharacterId]
		if !ok {
			w.sendFriendList(p)
			return
		}
		delete(p.blocks, req.CharacterId)
		w.saver.Market(&store.MarketOp{BlockDels: []store.BlockPair{{Owner: p.char.ID, Blocked: req.CharacterId}}})
		w.sendSystem(p, name+" adlı oyuncunun engeli kaldırıldı.")
		w.sendFriendList(p)
		return
	}
	if req.CharacterId != 0 { // listedeki arkadaşı engelle
		if f := p.friends[req.CharacterId]; f != nil {
			w.block(p, req.CharacterId, f.name)
			return
		}
	}
	name := strings.TrimSpace(req.Name)
	if name == "" {
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "Engellenecek oyuncunun adını yaz.")
		return
	}
	if o := w.byName[strings.ToLower(name)]; o != nil && o.bot == nil {
		w.block(p, o.char.ID, o.Name)
		return
	}
	charID := p.char.ID
	w.lookupChar(name, charID, func(b *store.CharBrief, err error) {
		if w.byChar[charID] != p {
			return // bu arada oyundan çıktı
		}
		if err != nil {
			if !errors.Is(err, store.ErrNotFound) {
				w.log.Error("karakter aranamadı", "hata", err)
			}
			w.sendError(p, pb.ResultCode_ERR_CHARACTER_NOT_FOUND, "Bu adda bir oyuncu yok.")
			return
		}
		w.block(p, b.ID, b.Name)
	})
}

// block, p'nin engelleme listesine id'yi ekler; arkadaşsa arkadaşlığı siler, bekleyen istekleri düşürür.
func (w *World) block(p *Player, id int64, name string) {
	switch {
	case id == p.char.ID:
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, "Kendini engelleyemezsin.")
		return
	case p.blocksChar(id):
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, name+" zaten engelli.")
		return
	case len(p.blocks) >= w.friendCfg().EnFazlaEngel:
		w.sendError(p, pb.ResultCode_ERR_LIMIT_REACHED, fmt.Sprintf("Engelleme listen dolu (en fazla %d kişi).", w.friendCfg().EnFazlaEngel))
		return
	}
	p.blocks[id] = name
	w.saver.Market(&store.MarketOp{BlockAdds: []store.BlockPair{{Owner: p.char.ID, Blocked: id}}})
	delete(w.friendInvites[p.char.ID], id)
	delete(w.friendInvites[id], p.char.ID)
	if _, ok := p.friends[id]; ok {
		w.unfriend(p.char.ID, id)
	}
	w.sendSystem(p, name+" engellendi. Yazdıklarını görmezsin; sana özel mesaj, davet ve posta gönderemez.")
	w.sendFriendList(p)
}

// socialOnJoin, oyuncu girince arkadaş listesinde onu tutan çevrimiçi arkadaşlarına haber verir.
func (w *World) socialOnJoin(p *Player) {
	w.friendStatus(p, " oyuna girdi.")
}

// socialOnRemove, oyuncu çıkınca arkadaşlarına haber verir ve bekleyen isteklerini düşürür.
func (w *World) socialOnRemove(p *Player) {
	delete(w.friendInvites, p.char.ID)
	for _, m := range w.friendInvites {
		delete(m, p.char.ID)
	}
	w.friendStatus(p, " oyundan çıktı.")
}

func (w *World) friendStatus(p *Player, what string) {
	if p.bot != nil {
		return
	}
	for id := range p.friends {
		o := w.byChar[id]
		if o == nil || o == p || o.friends == nil {
			continue
		}
		if f := o.friends[p.char.ID]; f != nil {
			*f = *w.friendOf(p)
			if o.clientVer >= socialMinClient {
				w.sendSystem(o, "Arkadaşın "+p.Name+what)
			}
			w.sendFriendList(o)
		}
	}
}

// friendsRefresh, p'yi listesinde tutan çevrimiçi arkadaşlarına listeyi yeniden gönderir (bağlantısı koptu ya da
// geri geldi: çevrimiçi noktası hemen değişsin; "oyundan çıktı" satırı oyuncu gerçekten çıkınca düşer).
func (w *World) friendsRefresh(p *Player) {
	for id := range p.friends {
		if o := w.byChar[id]; o != nil && o != p && o.friends != nil && o.friends[p.char.ID] != nil {
			w.sendFriendList(o)
		}
	}
}

// updateFriendInvites, süresi dolan arkadaşlık isteklerini siler (saniyede bir).
func (w *World) updateFriendInvites(now time.Time) {
	for to, m := range w.friendInvites {
		changed := false
		for from, exp := range m {
			if now.After(exp) {
				delete(m, from)
				changed = true
			}
		}
		if len(m) == 0 {
			delete(w.friendInvites, to)
		}
		if changed {
			w.sendFriendList(w.byChar[to])
		}
	}
}
