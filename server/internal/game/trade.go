package game

import (
	"fmt"
	"strconv"
	"strings"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
	"mmo/internal/store"
)

// Takas: iki oyuncu pazar kurmadan, yüz yüze eşya ve Gold değiş tokuşu yapar.
//
//  1. A, B'ye takas ister (B'ye dokunup "Takas" ya da sohbette /takas B). B'nin ekranına istek gelir.
//  2. B kabul edince ikisinde de takas penceresi açılır.
//  3. Her biri çantasından eşya (yığının tamamı ya da bir kısmı) ve Gold koyar. Teklif her değişince
//     iki tarafın "Kabul ediyorum"u düşer: karşı taraf son anda teklifi değiştirip kandıramaz.
//  4. İkisi de kabul edince takas sunucuda tek seferde yapılır: eşyalar ve Gold yer değiştirir, iki
//     karakter aynı veritabanı işleminde yazılır (eşya çoğalmaz, kaybolmaz).
//
// Takas bellekte durur; biri uzaklaşırsa, ölürse, bağlantısı koparsa, haritadan çıkarsa ya da oyundan
// çıkarsa kapanır ve kimseden bir şey eksilmez (eşyalar takas bitene kadar çantada kalır).
// Ana şehirde ve geçitle gidilen ortak haritalarda yapılır; etkinlik haritalarında ve etkinlikteyken yapılmaz.
//
// Güven şartı (genel.yaml → takas.guven): en_az_seviye altındaki karakter hiç takas yapamaz (istek gönderemez,
// kabul edemez). en_az_oyun_saati'ni doldurmamış karakter takasa eşya koyabilir ama Gold koyamaz ve takasta Gold
// varsa kabul edemez; nedeni pencerede yazar (TradeState.gold_lock). Büyük takaslar (buyuk_takas_gold ya da
// nadir/unique/+buyuk_takas_arti eşya) sunucu loguna "BÜYÜK TAKAS" satırıyla düşer. Ortak banka bu kurallara girmez.

// tradeMinClient: güven şartını (gold_lock) gösterebilen en eski istemci (Settings.ClientVersion, 0.86.0).
const tradeMinClient = 8

// tradeLookTime: karşı teklif değişince kabul bu kadar beklenir. Yoksa tam kabul edilirken eşyasını çeken, eski teklife
// bakıp basılan "Kabul Ediyorum"u yeni teklifle tamamlatabilirdi.
const tradeLookTime = 1200 * time.Millisecond

type tradeOffer struct {
	slot  int // sahibinin çantasındaki yuva
	id    string
	count int
	plus  int
}

type Trade struct {
	chars    [2]int64 // 0: isteyen, 1: kabul eden (karakter numaraları)
	offers   [2][]tradeOffer
	gold     [2]int64
	accepted [2]bool
	changed  [2]time.Time // tarafın teklifini son değiştirdiği an
}

type tradeInvite struct {
	from    int64 // isteyenin karakter numarası
	expires time.Time
}

func (w *World) tradeCfg() gamedata.Takas { return w.data.Genel.Takas }

func (w *World) tradeOf(p *Player) *Trade {
	if p == nil || p.char == nil {
		return nil
	}
	return w.trades[p.char.ID]
}

// side, oyuncunun takastaki tarafı (0 ya da 1).
func (t *Trade) side(charID int64) int {
	if t.chars[1] == charID {
		return 1
	}
	return 0
}

// tradeMapOK, bu konumda takas yapılabilir mi: şehrin haritası ya da geçitle gidilen ortak haritalar
// (geçitsiz haritalar etkinlik meydanlarıdır).
func (w *World) tradeMapOK(x, z float32) bool {
	h := w.data.MapAt(x, z)
	if h == nil || w.onCityMap(x, z) {
		return true
	}
	return len(h.Gecitler) > 0
}

// tradeBlock, p ile o arasında takas olamıyorsa nedenini döndürür ("" ise olur). p'nin gözünden yazılır.
func (w *World) tradeBlock(p, o *Player) string {
	r := float32(w.tradeCfg().Mesafe)
	switch {
	case o == nil || o.conn == nil:
		return "Oyuncu çevrimiçi değil."
	case p.clientVer < tradeMinClient:
		return "Takas için oyunu güncellemen gerekiyor."
	case o.clientVer < tradeMinClient:
		return o.Name + " oyununu güncellemeden takas yapamaz."
	case p.Level < w.tradeCfg().Guven.EnAzSeviye:
		return fmt.Sprintf("Takas için en az %d. seviye olmalısın.", w.tradeCfg().Guven.EnAzSeviye)
	case o.Level < w.tradeCfg().Guven.EnAzSeviye:
		return fmt.Sprintf("%s henüz %d. seviye değil; takas yapamaz.", o.Name, w.tradeCfg().Guven.EnAzSeviye)
	case p.Dead:
		return "Ölüyken takas yapamazsın."
	case o.Dead:
		return o.Name + " ölü."
	case p.event != nil || o.event != nil || !w.tradeMapOK(p.X, p.Z):
		return "Etkinlik sırasında takas yapılamaz."
	case !w.sameMap(p.X, p.Z, o.X, o.Z) || !within(p.X, p.Z, o.X, o.Z, r):
		return fmt.Sprintf("Takas için %s'e yaklaş (en fazla %.0f m).", o.Name, r)
	}
	return ""
}

func (w *World) handleTradeRequest(p *Player, req *pb.TradeRequest) {
	if p.duel != nil {
		return
	}
	var t *Player
	if req.TargetId != 0 {
		t = w.players[req.TargetId]
	} else {
		t = w.byName[strings.ToLower(strings.TrimSpace(req.TargetName))]
	}
	if t == p {
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, "Kendinle takas yapamazsın.")
		return
	}
	if blockedBy(t, p) {
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, "Takas isteği gönderilemedi.")
		return
	}
	if msg := w.tradeBlock(p, t); msg != "" {
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, msg)
		return
	}
	switch {
	case w.tradeOf(p) != nil:
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, "Zaten bir takastasın.")
		return
	case w.tradeOf(t) != nil:
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, t.Name+" şu an başka biriyle takas yapıyor.")
		return
	}
	if inv, ok := w.tradeInvites[t.char.ID]; ok && inv.from != p.char.ID && time.Now().Before(inv.expires) {
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, t.Name+" başka bir takas isteğine bakıyor, biraz sonra dene.")
		return
	}
	exp := time.Now().Add(time.Duration(w.tradeCfg().DavetSuresi * float64(time.Second)))
	w.tradeInvites[t.char.ID] = tradeInvite{from: p.char.ID, expires: exp}
	t.conn.Send(&pb.Envelope{Payload: &pb.Envelope_TradeInvite{TradeInvite: &pb.TradeInvite{
		FromName: p.Name, FromId: p.ID, ExpiresMs: exp.UnixMilli()}}})
	w.sendSystem(p, t.Name+" adlı oyuncuya takas isteği gönderildi.")
}

func (w *World) handleTradeInviteReply(p *Player, req *pb.TradeInviteReply) {
	inv, ok := w.tradeInvites[p.char.ID]
	delete(w.tradeInvites, p.char.ID)
	from := w.byChar[inv.from]
	if !ok || time.Now().After(inv.expires) || from == nil ||
		(req.FromName != "" && !strings.EqualFold(req.FromName, from.Name)) {
		if req.Accept {
			w.sendError(p, pb.ResultCode_ERR_NOT_FOUND, "Takas isteğinin süresi doldu.")
		}
		return
	}
	if !req.Accept {
		w.sendSystem(from, p.Name+" takas isteğini reddetti.")
		return
	}
	if msg := w.tradeBlock(p, from); msg != "" {
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, msg)
		return
	}
	if w.tradeOf(p) != nil || w.tradeOf(from) != nil {
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, from.Name+" şu an başka biriyle takas yapıyor.")
		return
	}
	tr := &Trade{chars: [2]int64{from.char.ID, p.char.ID}}
	w.trades[from.char.ID] = tr
	w.trades[p.char.ID] = tr
	w.sendTradeState(tr, "")
}

// handleTradeOffer, oyuncunun teklifini baştan kurar. Teklif değişince iki tarafın kabulü de düşer.
func (w *World) handleTradeOffer(p *Player, req *pb.TradeSetOffer) {
	tr := w.tradeOf(p)
	if tr == nil {
		return
	}
	s := tr.side(p.char.ID)
	if len(req.Items) > w.tradeCfg().EnFazlaEsya {
		w.sendError(p, pb.ResultCode_ERR_LIMIT_REACHED, fmt.Sprintf("Takasa en fazla %d eşya koyabilirsin.", w.tradeCfg().EnFazlaEsya))
		return
	}
	if req.Gold < 0 || req.Gold > p.gold {
		w.sendError(p, pb.ResultCode_ERR_NOT_ENOUGH_GOLD, "Bu kadar Gold'un yok.")
		return
	}
	if lock := w.goldLock(p); req.Gold > 0 && lock != "" {
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, lock)
		return
	}
	offers := make([]tradeOffer, 0, len(req.Items))
	used := map[int]bool{}
	for _, it := range req.Items {
		slot, count := int(it.Slot), int(it.Count)
		if slot < 0 || slot >= len(p.inv.Slots) || used[slot] {
			w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "Geçersiz yuva.")
			return
		}
		st := p.inv.Slots[slot]
		if st.ID == "" || w.data.Items[st.ID] == nil {
			w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "O yuva boş.")
			return
		}
		if w.bound(st) {
			w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, boundMsg)
			return
		}
		if st.Lock {
			w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, lockMsg)
			return
		}
		if st.Wear > 0 {
			w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, wearMsg)
			return
		}
		if count <= 0 || count > st.Count {
			count = st.Count
		}
		used[slot] = true
		offers = append(offers, tradeOffer{slot: slot, id: st.ID, count: count, plus: st.Plus})
	}
	tr.offers[s] = offers
	tr.gold[s] = req.Gold
	tr.accepted = [2]bool{}
	tr.changed[s] = time.Now()
	w.sendTradeState(tr, "")
}

func (w *World) handleTradeAccept(p *Player, req *pb.TradeAccept) {
	tr := w.tradeOf(p)
	if tr == nil {
		return
	}
	s := tr.side(p.char.ID)
	if req.Accept && len(tr.offers[0]) == 0 && len(tr.offers[1]) == 0 && tr.gold[0] == 0 && tr.gold[1] == 0 {
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "Takasta hiçbir şey yok.")
		return
	}
	if lock := w.goldLock(p); req.Accept && tr.hasGold() && lock != "" {
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, lock)
		return
	}
	if req.Accept && time.Since(tr.changed[1-s]) < tradeLookTime {
		w.sendError(p, pb.ResultCode_ERR_COOLDOWN, "Karşı teklif az önce değişti. Bir daha bak, sonra kabul et.")
		return
	}
	tr.accepted[s] = req.Accept
	if tr.accepted[0] && tr.accepted[1] {
		w.completeTrade(tr)
		return
	}
	w.sendTradeState(tr, "")
}

func (w *World) handleTradeCancel(p *Player) {
	if tr := w.tradeOf(p); tr != nil {
		w.closeTrade(tr, p.Name+" takası iptal etti.", false)
	}
}

// offerValid, teklif edilen eşyalar hâlâ çantada aynen duruyor mu (yeri değişmiş, satılmış, kullanılmış olabilir).
func offerValid(inv *Inventory, offers []tradeOffer) bool {
	for _, o := range offers {
		if o.slot < 0 || o.slot >= len(inv.Slots) {
			return false
		}
		s := inv.Slots[o.slot]
		if s.ID != o.id || s.Plus != o.plus || s.Count < o.count || s.Wear > 0 || s.Until > 0 || s.Lock {
			return false
		}
	}
	return true
}

// completeTrade, iki taraf da kabul ettiğinde takası yapar. Bir şey tutmazsa (eşya yerinde yok, Gold yetmiyor,
// çantada yer yok) takas açık kalır, kabuller düşer ve iki tarafa da nedeni yazılır.
func (w *World) completeTrade(tr *Trade) {
	var ps [2]*Player
	for i, id := range tr.chars {
		ps[i] = w.byChar[id]
		if ps[i] == nil {
			w.closeTrade(tr, "Karşı taraf oyundan çıktı.", false)
			return
		}
	}
	fail := func(msg string) {
		tr.accepted = [2]bool{}
		w.sendTradeState(tr, msg)
	}
	if msg := w.tradeBlock(ps[0], ps[1]); msg != "" {
		w.closeTrade(tr, msg, false)
		return
	}
	for i, p := range ps {
		if !offerValid(p.inv, tr.offers[i]) {
			fail(p.Name + " tarafındaki eşyalar değişti; teklife tekrar bakıp yeniden kabul edin.")
			return
		}
		if tr.gold[i] > p.gold {
			fail(p.Name + " tarafında yeterli Gold yok.")
			return
		}
		if tr.hasGold() && w.goldLock(p) != "" {
			fail(p.Name + " Gold takası yapamaz: " + w.goldLock(p))
			return
		}
	}

	// Önce kopyalarda dene: ikisinden de çıkar, karşılığını koy; sığmazsa hiçbir şey değişmez.
	var after [2]*Inventory
	for i, p := range ps {
		after[i] = &Inventory{Slots: append([]Slot(nil), p.inv.Slots...)}
		for _, o := range tr.offers[i] {
			after[i].Take(o.slot, o.count)
		}
	}
	for i := range ps {
		dst := after[1-i]
		for _, o := range tr.offers[i] {
			if dst.AddPlus(w.data, o.id, o.count, o.plus) != o.count {
				fail(ps[1-i].Name + " adlı oyuncunun çantasında yer yok.")
				return
			}
		}
	}

	for i, p := range ps {
		p.inv.Slots = after[i].Slots
		p.gold += tr.gold[1-i] - tr.gold[i]
		p.invDirty, p.stateDirty = true, true
	}
	w.saver.Market(&store.MarketOp{Chars: []*store.Character{w.snapshot(ps[0]), w.snapshot(ps[1])}})
	now := time.Now()
	ps[0].lastSave, ps[1].lastSave = now, now

	for i, p := range ps {
		w.sendSystem(p, fmt.Sprintf("%s ile takas tamamlandı. %s", ps[1-i].Name, w.tradeSummary(tr, 1-i)))
	}
	w.log.Info("takas", "a", ps[0].Name, "b", ps[1].Name,
		"a_verdi", w.tradeSummary(tr, 0), "b_verdi", w.tradeSummary(tr, 1))
	if w.bigTrade(tr) {
		age := func(p *Player) int {
			if p.char.AccountCreatedAt.IsZero() {
				return -1
			}
			return int(now.Sub(p.char.AccountCreatedAt).Hours() / 24)
		}
		w.log.Warn("BÜYÜK TAKAS",
			"a", ps[0].Name, "a_karakter", ps[0].char.ID, "a_hesap_yasi_gun", age(ps[0]), "a_seviye", ps[0].Level,
			"b", ps[1].Name, "b_karakter", ps[1].char.ID, "b_hesap_yasi_gun", age(ps[1]), "b_seviye", ps[1].Level,
			"a_gold", tr.gold[0], "b_gold", tr.gold[1],
			"a_esyalar", w.tradeItems(tr, 0), "b_esyalar", w.tradeItems(tr, 1))
	}
	w.closeTrade(tr, "Takas tamamlandı.", true)
}

func (t *Trade) hasGold() bool { return t.gold[0] > 0 || t.gold[1] > 0 }

// goldLock, oyuncu güven şartının oyun süresi kısmını doldurmadıysa nedenini döndürür ("" ise Gold takası yapabilir).
func (w *World) goldLock(p *Player) string {
	h := w.tradeCfg().Guven.EnAzOyunSaati
	if h <= 0 || p.playSeconds(time.Now()) >= int64(h*3600) {
		return ""
	}
	return fmt.Sprintf("Gold takası için en az %s saat oynamış olmalısın (sende %s saat). Eşya takası yapabilirsin.",
		strconv.FormatFloat(h, 'f', -1, 64), strconv.FormatFloat(float64(p.playSeconds(time.Now())/360)/10, 'f', 1, 64))
}

// bigTrade, takas "büyük" mü: bir tarafın verdiği Gold buyuk_takas_gold ya da üstü, veya nadir/unique ya da
// +buyuk_takas_arti ve üstü bir eşya geçiyor.
func (w *World) bigTrade(tr *Trade) bool {
	cfg := w.tradeCfg()
	for i := range 2 {
		if cfg.BuyukTakasGold > 0 && tr.gold[i] >= cfg.BuyukTakasGold {
			return true
		}
		for _, o := range tr.offers[i] {
			if it := w.data.Items[o.id]; it != nil && (it.Nadir || it.Unique) {
				return true
			}
			if cfg.BuyukTakasArti > 0 && o.plus >= cfg.BuyukTakasArti {
				return true
			}
		}
	}
	return false
}

// tradeItems, i tarafının verdiği eşyaları log için yazar ("id+artı×adet" virgülle).
func (w *World) tradeItems(tr *Trade, i int) string {
	var parts []string
	for _, o := range tr.offers[i] {
		s := o.id
		if o.plus > 0 {
			s += fmt.Sprintf("+%d", o.plus)
		}
		if it := w.data.Items[o.id]; it != nil && it.Unique {
			s += "(unique)"
		} else if it != nil && it.Nadir {
			s += "(nadir)"
		}
		parts = append(parts, fmt.Sprintf("%s×%d", s, o.count))
	}
	return strings.Join(parts, ", ")
}

// tradeSummary, i tarafının verdiklerini okunur yazar ("Aldıkların: ...").
func (w *World) tradeSummary(tr *Trade, i int) string {
	var parts []string
	for _, o := range tr.offers[i] {
		name := o.id
		if it := w.data.Items[o.id]; it != nil {
			name = plusName(it.Ad, o.plus)
		}
		if o.count > 1 {
			name = fmt.Sprintf("%d × %s", o.count, name)
		}
		parts = append(parts, name)
	}
	if tr.gold[i] > 0 {
		parts = append(parts, groupDigits(tr.gold[i])+" Gold")
	}
	if len(parts) == 0 {
		return "Aldığın: hiçbir şey."
	}
	return "Aldıkların: " + strings.Join(parts, ", ") + "."
}

// closeTrade, takası kapatır; iki tarafa da kapanış durumu ve nedeni gider.
func (w *World) closeTrade(tr *Trade, msg string, done bool) {
	for _, id := range tr.chars {
		if w.trades[id] == tr {
			delete(w.trades, id)
		}
		if p := w.byChar[id]; p != nil && p.conn != nil {
			p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_TradeState{TradeState: &pb.TradeState{
				Open: false, Message: msg, Done: done}}})
		}
	}
}

func (w *World) tradeSidePB(tr *Trade, i int, own bool) *pb.TradeSide {
	sd := &pb.TradeSide{Gold: tr.gold[i], Accepted: tr.accepted[i]}
	if p := w.byChar[tr.chars[i]]; p != nil {
		sd.Name, sd.EntityId = p.Name, p.ID
	}
	for n, o := range tr.offers[i] {
		slot := int32(n)
		if own {
			slot = int32(o.slot)
		}
		sd.Items = append(sd.Items, &pb.ItemStack{Slot: slot, ItemId: o.id, Count: int32(o.count), Plus: int32(o.plus)})
	}
	return sd
}

// sendTradeState, takasın güncel hâlini iki tarafa da (kendi gözünden) gönderir.
func (w *World) sendTradeState(tr *Trade, msg string) {
	for i, id := range tr.chars {
		p := w.byChar[id]
		if p == nil || p.conn == nil {
			continue
		}
		p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_TradeState{TradeState: &pb.TradeState{
			Open: true, Me: w.tradeSidePB(tr, i, true), Other: w.tradeSidePB(tr, 1-i, false),
			Message: msg, MaxItems: int32(w.tradeCfg().EnFazlaEsya), GoldLock: w.goldLock(p)}}})
	}
}

// updateTrades (saniyede bir): süresi dolan istekleri siler; uzaklaşan, ölen, bağlantısı kopan
// oyuncuların takasını kapatır.
func (w *World) updateTrades(now time.Time) {
	for id, inv := range w.tradeInvites {
		if now.After(inv.expires) {
			delete(w.tradeInvites, id)
		}
	}
	seen := map[*Trade]bool{}
	for _, tr := range w.trades {
		if seen[tr] {
			continue
		}
		seen[tr] = true
		a, b := w.byChar[tr.chars[0]], w.byChar[tr.chars[1]]
		switch {
		case a == nil || a.conn == nil:
			w.closeTrade(tr, "Karşı tarafın bağlantısı koptu; takas iptal edildi.", false)
		case b == nil || b.conn == nil:
			w.closeTrade(tr, "Karşı tarafın bağlantısı koptu; takas iptal edildi.", false)
		default:
			if msg := w.tradeBlock(a, b); msg != "" {
				w.closeTrade(tr, "Takas iptal edildi: "+msg, false)
			}
		}
	}
}

// tradeOnRemove: oyuncu oyundan tamamen çıkınca takası kapanır, isteği düşer.
func (w *World) tradeOnRemove(p *Player) {
	delete(w.tradeInvites, p.char.ID)
	if tr := w.tradeOf(p); tr != nil {
		w.closeTrade(tr, p.Name+" oyundan çıktı; takas iptal edildi.", false)
	}
}

// isTradeCommand, sohbete yazılan "/takas Ad" komutu mu; öyleyse oyuncunun adını döndürür.
func isTradeCommand(text string) (string, bool) {
	cmd, rest, _ := strings.Cut(strings.TrimSpace(text), " ")
	switch strings.ToLower(cmd) {
	case "/takas", "/trade":
		return strings.TrimSpace(rest), true
	}
	return "", false
}

// playSeconds, karakterin şu ana kadarki toplam oyun süresi (kayıtlı süre + bu oturumda henüz eklenmemiş kısım).
func (p *Player) playSeconds(now time.Time) int64 {
	s := p.char.PlaySeconds
	if !p.playMark.IsZero() && now.After(p.playMark) {
		s += int64(now.Sub(p.playMark) / time.Second)
	}
	return s
}

// flushPlayTime, oturumda geçen tam saniyeleri char.PlaySeconds'a ekler (her kayıtta, snapshot'tan çağrılır);
// küsurat bir sonraki kayda kalır.
func (p *Player) flushPlayTime(now time.Time) {
	if p.playMark.IsZero() || !now.After(p.playMark) {
		return
	}
	secs := int64(now.Sub(p.playMark) / time.Second)
	p.char.PlaySeconds += secs
	p.playMark = p.playMark.Add(time.Duration(secs) * time.Second)
}
