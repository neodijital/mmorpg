package game

import (
	"fmt"
	"math"
	"sort"
	"strings"
	"time"
	"unicode/utf8"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
	"mmo/internal/store"
	"mmo/internal/suzgec"
)

// Pazar meydanı (genel.yaml → pazar.alan). Pazarda ilanı olan her oyuncunun şehrin pazar meydanında
// bir tezgâhı (pazar karakteri) durur; oyuncu oyundan çıksa da tezgâh yerinde kalır. Tezgâha dokunan,
// o satıcının ilanlarını görür ve alır. Pazar ayrıca menüden her yerden açılır; meydan alışverişin
// canlı göründüğü, insanların toplandığı yerdir.

// KindStall: pazar tezgâhı varlığı (EntityInfo.kind = 5).
const KindStall = 5

// Stall, bir satıcının meydandaki tezgâhı.
type Stall struct {
	Entity
	charID int64
	title  string
	slot   int // meydandaki yerinin sırası (pazar.alan.Slots), -1 = yer yok (meydan dolu)
	since  time.Time
	nextAd time.Time // tabelasının Pazar sohbetinde bir sonraki duyurusu (sıfır: ilk fırsatta)
}

// SellerInfo, satıcının tezgâhta görünen bilgisi (sınıf, ırk, seviye). Sunucu açılışında veritabanından,
// sonra oyundaki karakterden gelir.
type SellerInfo struct {
	Class   int16
	Faction int16
	Level   int32
	Title   string
}

// LoadStalls, açılışta satıcıların bilgilerini ve tabelalarını alır, tezgâhları kurar (LoadMarket'ten sonra).
func (w *World) LoadStalls(info map[int64]SellerInfo) {
	for id, si := range info {
		w.sellerInfo[id] = si
	}
	w.syncAllStalls()
	w.stallsLoaded = true
	w.log.Info("pazar meydanı kuruldu", "tezgah", len(w.stalls), "meydan", w.data.Genel.Pazar.Alan.Ad)
}

// SellerIDs, ilanı olan bütün satıcılar (açılışta bilgilerini okumak için).
func (w *World) SellerIDs() []int64 {
	seen := map[int64]bool{}
	var out []int64
	for _, l := range w.market {
		if !seen[l.SellerCharID] {
			seen[l.SellerCharID] = true
			out = append(out, l.SellerCharID)
		}
	}
	return out
}

// stallShowcase: tezgâhın üstünde gösterilen mal sayısı (vitrin).
const stallShowcase = 4

// sellerListings, satıcının süresi dolmamış ilanlarının sayısı, ilk ilanının adı (satıcının adı) ve
// vitrini: en eski ilk 4 ilanın malı.
func (w *World) sellerListings(charID int64) (n int, name string, wares []*pb.StallWare) {
	now := time.Now()
	var live []*store.Listing
	for _, l := range w.market {
		if l.SellerCharID == charID && now.Before(l.ExpiresAt) {
			n++
			if name == "" {
				name = l.SellerName
			}
			live = append(live, l)
		}
	}
	sort.Slice(live, func(i, j int) bool { return live[i].ID < live[j].ID })
	for _, l := range live[:min(len(live), stallShowcase)] {
		wares = append(wares, &pb.StallWare{ItemId: l.ItemID, Count: int32(l.Count), Plus: int32(l.Plus), Price: l.Price})
	}
	return
}

func sameWares(a, b []*pb.StallWare) bool {
	if len(a) != len(b) {
		return false
	}
	for i := range a {
		if a[i].ItemId != b[i].ItemId || a[i].Count != b[i].Count || a[i].Plus != b[i].Plus || a[i].Price != b[i].Price {
			return false
		}
	}
	return true
}

// syncAllStalls, bütün satıcıların tezgâhlarını ilanlarla eşitler.
func (w *World) syncAllStalls() {
	ids := w.SellerIDs()
	sort.Slice(ids, func(i, j int) bool { return ids[i] < ids[j] })
	for _, id := range ids {
		w.syncStall(id)
	}
	for id := range w.stalls {
		w.syncStall(id)
	}
}

// syncStall, satıcının tezgâhını ilanlarına göre kurar, günceller ya da kaldırır.
func (w *World) syncStall(charID int64) {
	n, name, wares := w.sellerListings(charID)
	st := w.stalls[charID]
	if n == 0 {
		if st != nil {
			w.removeStall(st)
		}
		return
	}
	info := w.sellerInfo[charID]
	if p := w.byChar[charID]; p != nil {
		info.Class, info.Faction, info.Level = int16(p.Class), int16(p.Faction), p.Level
		name = p.Name
		w.sellerInfo[charID] = info
	}
	if st == nil {
		slot := w.freeStallSlot()
		if slot < 0 {
			return // meydan dolu: ilanlar yine de menüdeki pazarda görünür
		}
		st = &Stall{charID: charID, slot: slot, since: time.Now()}
		if !w.stallsLoaded {
			// Açılışta bütün tezgâhlar aynı anda duyurulmasın: ilk duyuruları aralığa yayılır.
			if iv := w.stallAdInterval(); iv > 0 {
				st.nextAd = st.since.Add(time.Duration(w.rng.Int64N(int64(iv))))
			}
		}
		w.stalls[charID] = st
	} else if st.Name == name && st.title == info.Title && st.HP == int32(n) && st.Level == info.Level &&
		sameWares(st.Wares, wares) {
		return // değişen bir şey yok
	} else {
		// Bilgisi değişti: varlığı yeniden kur (görenler yenisini alır).
		w.grid.Remove(&st.Entity)
	}
	slot := w.data.Genel.Pazar.Alan.Slots()[st.slot]
	w.nextID++
	st.Entity = Entity{ID: w.nextID, Kind: KindStall, Name: name, Class: pb.CharacterClass(info.Class),
		Faction: pb.Faction(info.Faction), Level: info.Level, X: slot.X, Z: slot.Z, Yaw: slot.Yaw,
		HP: int32(n), MaxHP: int32(n), TypeID: "tezgah", Title: info.Title, Wares: wares, cell: -1}
	st.title = info.Title
	w.grid.Add(&st.Entity)
}

// listingGone, satıcının bir ilanı tamamen bitince (satıldı, kaldırıldı, süresi doldu) çağrılır. Tabela eskidiyse
// (hiç ilan kalmadı ya da tabelada adı geçen mal artık tezgâhta yok) silinir: yoksa sohbette dönmeye devam eder,
// sonra kurulan tezgâhta da eski yazı çıkardı.
func (w *World) listingGone(charID int64, itemID string) {
	info := w.sellerInfo[charID]
	if info.Title != "" && w.stallTitleStale(charID, info.Title, itemID) {
		info.Title = ""
		w.sellerInfo[charID] = info
		w.saver.Market(&store.MarketOp{StallTitles: []store.StallTitle{{CharacterID: charID}}})
		if p := w.byChar[charID]; p != nil {
			w.sendSystem(p, "Tezgâhının tabelası kaldırıldı: tabeladaki mal artık satışta değil ya da tezgâhında mal kalmadı.")
		}
	}
	w.syncStall(charID)
}

func (w *World) stallTitleStale(charID int64, title, goneItem string) bool {
	now := time.Now()
	left := false
	mentioned := w.titleMentions(title, goneItem)
	for _, l := range w.market {
		if l.SellerCharID != charID || !now.Before(l.ExpiresAt) {
			continue
		}
		left = true
		if mentioned && w.titleMentions(title, l.ItemID) {
			return false // aynı adla anılan başka bir mal hâlâ satışta
		}
	}
	return !left || mentioned
}

// titleMentions: tabelada eşyanın adı geçiyor mu. Oyuncular kademeyi yazmaz ("Gümüş Pullu Çizme" için
// "Pullu Çizme satışta"), bu yüzden adın son iki kelimesi yeter.
func (w *World) titleMentions(title, itemID string) bool {
	it := w.data.Items[itemID]
	if it == nil {
		return false
	}
	words := strings.Fields(trLower.String(it.Ad))
	words = words[max(0, len(words)-2):]
	return strings.Contains(strings.Join(strings.Fields(trLower.String(title)), " "), strings.Join(words, " "))
}

func (w *World) removeStall(st *Stall) {
	w.grid.Remove(&st.Entity)
	delete(w.stalls, st.charID)
	// Meydan dolu olduğu için yeri olmayan bir satıcı varsa boşalan yere geçsin.
	for _, id := range w.SellerIDs() {
		if w.stalls[id] == nil {
			w.syncStall(id)
			if w.stalls[id] != nil {
				break
			}
		}
	}
}

func (w *World) freeStallSlot() int {
	used := map[int]bool{}
	for _, st := range w.stalls {
		used[st.slot] = true
	}
	for i := range w.data.Genel.Pazar.Alan.Slots() {
		if !used[i] {
			return i
		}
	}
	return -1
}

func stallTitleResp(r pb.ResultCode, msg, title string) *pb.Envelope {
	return &pb.Envelope{Payload: &pb.Envelope_StallTitleResp{StallTitleResp: &pb.StallTitleResponse{Result: r, Message: msg, Title: title}}}
}

// handleStallTitle: oyuncu tezgâhının tabelasını yazar.
func (w *World) handleStallTitle(p *Player, seq uint32, req *pb.StallTitleRequest) {
	title := sanitizeChat(req.Title)
	max := w.data.Genel.Pazar.TabelaUzunlugu
	if utf8.RuneCountInString(title) > max {
		w.marketResp(p, seq, stallTitleResp(pb.ResultCode_ERR_BAD_REQUEST, fmt.Sprintf("tabela en fazla %d harf olabilir", max), ""))
		return
	}
	if m := p.muteText(time.Now()); m != "" && title != "" {
		w.marketResp(p, seq, stallTitleResp(pb.ResultCode_ERR_BAD_REQUEST, m, ""))
		return
	}
	if suzgec.Reklam(title) || suzgec.Yildizla(title) != title {
		w.marketResp(p, seq, stallTitleResp(pb.ResultCode_ERR_BAD_REQUEST, "Tabelaya küfür, site adresi ve telefon numarası yazılamaz.", ""))
		return
	}
	info := w.sellerInfo[p.char.ID]
	info.Class, info.Faction, info.Level, info.Title = int16(p.Class), int16(p.Faction), p.Level, title
	w.sellerInfo[p.char.ID] = info
	w.saver.Market(&store.MarketOp{StallTitles: []store.StallTitle{{CharacterID: p.char.ID, Title: title}}})
	w.syncStall(p.char.ID)
	if st := w.stalls[p.char.ID]; st != nil && title != "" {
		st.nextAd = time.Time{} // yeni tabela hemen duyurulsun
	}
	msg := "Tabelan kaldırıldı."
	if title != "" {
		msg = fmt.Sprintf("Tabelan: \"%s\"", title)
		if w.stalls[p.char.ID] == nil {
			msg += " (pazara bir eşya koyunca tezgâhın meydanda kurulur)"
		} else if w.stallAdInterval() > 0 {
			msg += fmt.Sprintf(" · Pazar sohbetinde %g dakikada bir, tezgâhının yeriyle duyurulur.", w.data.Genel.Pazar.TabelaDuyuruDk)
		}
	}
	w.marketResp(p, seq, stallTitleResp(pb.ResultCode_OK, msg, title))
}

// marketMap, pazar meydanının bulunduğu harita.
func (w *World) marketMap() *gamedata.Harita {
	a := w.data.Genel.Pazar.Alan
	return w.mapAt(a.X, a.Z)
}

// onMarketMap: oyuncu pazarın haritasında mı (Pazar kanalını yalnız oradakiler okur ve yazar).
func (w *World) onMarketMap(p *Player) bool {
	return p.inst == 0 && w.mapAt(p.X, p.Z) == w.marketMap()
}

// sendTrade, Pazar kanalı mesajını pazarın haritasındaki oyunculara yollar (Yavuz kararı, 22.12.2026:
// PvP'de ya da başka haritada görünmez).
// from: yazan oyuncu (duyuruda nil); onu engelleyenlere gitmez.
func (w *World) sendTrade(msg *pb.Envelope, from *Player) {
	for _, op := range w.players {
		if op.conn != nil && w.onMarketMap(op) && !blockedBy(op, from) {
			op.conn.Send(msg)
		}
	}
}

// tradeChat, Pazar kanalına sunucudan bir duyuru yazar.
func (w *World) tradeChat(from string, text, itemID string) {
	msg := &pb.Envelope{Payload: &pb.Envelope_ChatMsg{ChatMsg: &pb.ChatMessage{
		Channel: pb.ChatChannel_CHAT_TRADE, FromName: from, Text: text, ItemId: itemID}}}
	w.sendTrade(msg, nil)
}

// notable: Pazar kanalında duyurulacak kadar değerli bir mal mı (nadir/unique ya da yüksek artı).
func (w *World) notable(itemID string, plus int) bool {
	it := w.data.Items[itemID]
	if it == nil {
		return false
	}
	da := w.data.Genel.Pazar.DuyuruArti
	return it.Nadir || it.Unique || (da > 0 && plus >= da)
}

// ---- Tellal ----

// Meydanda tezgâh yokken duyuracak mal da yoktur: tellal bu kadar kat seyrek seslenir, yeni oyuncunun sohbeti
// reklamla dolmaz.
const tellalBosKat = 5

// tellalShout: tellal meydandakilere (yakın sohbet) pazarın durumunu seslenir.
func (w *World) tellalShout(now time.Time) {
	t := w.tellal
	if t == nil || len(w.players) == 0 {
		return
	}
	text := w.tellalLine(now)
	if text == "" {
		return
	}
	msg := &pb.Envelope{Payload: &pb.Envelope_ChatMsg{ChatMsg: &pb.ChatMessage{
		Channel: pb.ChatChannel_CHAT_LOCAL, FromName: t.Name, FromEntityId: t.ID, Text: text}}}
	w.grid.ForEachNear(t.inst, t.X, t.Z, viewRadiusCells+1, func(e *Entity) {
		if e.Kind == KindPlayer {
			if op := w.players[e.ID]; op != nil && op.conn != nil {
				op.conn.Send(msg)
			}
		}
	})
}

// tellalLine: sırayla değişen tellal sözleri; içinde meydandaki gerçek tezgâhlar ve mallar geçer.
func (w *World) tellalLine(now time.Time) string {
	w.tellalTurn++
	pa := w.data.Genel.Pazar.Alan
	city := w.data.Genel.Sehir.Ad
	n := len(w.stalls)
	// En yeni değerli mal
	var best *store.Listing
	for _, l := range w.market {
		if now.After(l.ExpiresAt) || !w.notable(l.ItemID, l.Plus) {
			continue
		}
		if best == nil || l.CreatedAt.After(best.CreatedAt) {
			best = l
		}
	}
	// En kalabalık tezgâh
	var busy *Stall
	for _, st := range w.stalls {
		if busy == nil || st.HP > busy.HP || (st.HP == busy.HP && st.since.Before(busy.since)) {
			busy = st
		}
	}
	switch w.tellalTurn % 4 {
	case 0:
		if n == 0 {
			return fmt.Sprintf("Duyduk duymadık demeyin! %s boş kalmasın: çantandaki malı Menü → Pazar'dan sat, tezgâhın burada kurulsun!", pa.Ad)
		}
		return fmt.Sprintf("Duyduk duymadık demeyin! %s şenlikli: tam %d tezgâh açık, buyurun bakmaya!", pa.Ad, n)
	case 1:
		if best != nil {
			return fmt.Sprintf("Meydanda %s satılıyor! Satıcısı %s, kaçıran üzülür!", plusName(w.data.Items[best.ItemID].Ad, best.Plus), best.SellerName)
		}
		return fmt.Sprintf("Kendi tezgâhına bir tabela as, müşteri uzaktan görsün! (Pazar → İlanlarım → Tabela)")
	case 2:
		if busy != nil {
			title := ""
			if busy.title != "" {
				title = fmt.Sprintf(" Tabelasında \"%s\" yazıyor.", busy.title)
			}
			return fmt.Sprintf("En dolu tezgâh %s tezgâhı: %d çeşit mal!%s", busy.Name, busy.HP, title)
		}
		return fmt.Sprintf("%s kapılarını tüccara açtı! Alan da satan da kazanır.", city)
	default:
		return "Pazarlığı Pazar kanalında yapın, satıcıya fısıldamak için tezgâhına dokunun!"
	}
}

// isStallName: aranan satıcı adı ile ilan sahibinin adı aynı mı (Türkçe küçük harfle).
func sameName(a, b string) bool {
	return trLower.String(strings.TrimSpace(a)) == trLower.String(strings.TrimSpace(b))
}

func (w *World) stallAdInterval() time.Duration {
	return time.Duration(w.data.Genel.Pazar.TabelaDuyuruDk * float64(time.Minute))
}

// stallAdText: tezgâhın Pazar sohbetindeki duyurusu: satıcı, tabelası, meydanın adı ve koordinatı.
func (w *World) stallAdText(st *Stall) string {
	return fmt.Sprintf("%s tezgâhı: \"%s\" · %s (%d, %d)", st.Name, st.title, w.data.Genel.Pazar.Alan.Ad,
		int(math.Round(float64(st.X))), int(math.Round(float64(st.Z))))
}

// stallAds: tabelası olan tezgâhların tabelasını sırası gelince Pazar sohbetine yazar (meydanın duyurusu olarak).
// Satıcı oyunda olmasa da tezgâhı durduğu sürece duyurulur. Bir tikte en fazla 3 duyuru (sohbet taşmasın).
func (w *World) stallAds(now time.Time) {
	iv := w.stallAdInterval()
	if iv <= 0 {
		return
	}
	ids := make([]int64, 0, len(w.stalls))
	for id := range w.stalls {
		ids = append(ids, id)
	}
	sort.Slice(ids, func(i, j int) bool { return w.stalls[ids[i]].nextAd.Before(w.stalls[ids[j]].nextAd) })
	sent := 0
	for _, id := range ids {
		st := w.stalls[id]
		if st.title == "" || now.Before(st.nextAd) {
			continue
		}
		if sent == 3 {
			break
		}
		w.tradeChat(w.data.Genel.Pazar.Alan.Ad, w.stallAdText(st), "")
		st.nextAd = now.Add(iv)
		sent++
	}
}
