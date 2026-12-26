package game

import (
	"fmt"
	"math"
	"sort"
	"strings"
	"time"

	"golang.org/x/text/cases"
	"golang.org/x/text/language"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
	"mmo/internal/store"
)

// Merkezi pazar (kurgu belgesi "11. Merkezi pazar"). Bütün açık ilanlar dünya döngüsünün
// belleğindedir; her işlem anında yapılır ve veritabanına tek bir işlem olarak sırayla yazılır.

var trLower = cases.Lower(language.Turkish)

// LoadMarket, sunucu açılışında veritabanındaki ilanları yükler (Run'dan önce).
func (w *World) LoadMarket(listings []store.Listing, maxID int64) {
	for i := range listings {
		l := listings[i]
		l.ItemID = gamedata.MigrateItemID(l.ItemID) // kalkan silahın ilanı yerine geçen silahla sürer
		w.market[l.ID] = &l
	}
	w.nextListingID = maxID
	w.log.Info("pazar yüklendi", "ilan", len(w.market))
}

func (w *World) snapshot(p *Player) *store.Character {
	p.char.X, p.char.Z, p.char.Yaw = p.X, p.Z, p.Yaw
	p.char.MapID = w.mapID(p.X, p.Z)
	p.char.Level = p.Level
	p.char.Exp, p.char.Gold, p.char.HP, p.char.MP = p.exp, p.gold, p.HP, p.MP
	if p.Dead {
		p.char.HP = 0
	}
	p.char.StatStr, p.char.StatDex, p.char.StatInt, p.char.StatVit = p.alloc.Guc, p.alloc.Cev, p.alloc.Zeka, p.alloc.Day
	p.flushPlayTime(time.Now())
	p.char.Inventory, p.char.Equipment = p.inv.MarshalDB()
	if p.progress != nil {
		p.progress.Cikis = time.Now().Unix()
		p.char.Progress = p.progress.marshal()
	}
	if s := p.duelSaved; s != nil { // Düello maçındayken maçtan önceki yeri ve canı kaydedilir
		p.char.X, p.char.Z, p.char.MapID = s.x, s.z, w.mapID(s.x, s.z)
		p.char.HP, p.char.MP = s.hp, s.mp
	}
	c := *p.char
	return &c
}

func (w *World) marketResp(p *Player, seq uint32, env *pb.Envelope) {
	if p.conn != nil {
		env.Seq = seq
		p.conn.Send(env)
	}
}

func listResp(r pb.ResultCode, msg string) *pb.Envelope {
	return &pb.Envelope{Payload: &pb.Envelope_MarketListResp{MarketListResp: &pb.MarketListResponse{Result: r, Message: msg}}}
}
func buyResp(r pb.ResultCode, msg string) *pb.Envelope {
	return &pb.Envelope{Payload: &pb.Envelope_MarketBuyResp{MarketBuyResp: &pb.MarketBuyResponse{Result: r, Message: msg}}}
}
func cancelResp(r pb.ResultCode, msg string) *pb.Envelope {
	return &pb.Envelope{Payload: &pb.Envelope_MarketCancelResp{MarketCancelResp: &pb.MarketCancelResponse{Result: r, Message: msg}}}
}

func (w *World) countListings(charID int64) int {
	n := 0
	for _, l := range w.market {
		if l.SellerCharID == charID {
			n++
		}
	}
	return n
}

func (w *World) handleMarketList(p *Player, seq uint32, req *pb.MarketListRequest) {
	slot, count := int(req.Slot), int(req.Count)
	pz := w.data.Genel.Pazar
	switch {
	case slot < 0 || slot >= len(p.inv.Slots) || p.inv.Slots[slot].ID == "" || count < 1 || count > p.inv.Slots[slot].Count:
		w.marketResp(p, seq, listResp(pb.ResultCode_ERR_BAD_REQUEST, "geçersiz eşya veya adet"))
		return
	case w.bound(p.inv.Slots[slot].ID):
		w.marketResp(p, seq, listResp(pb.ResultCode_ERR_BAD_REQUEST, boundMsg))
		return
	case p.inv.Slots[slot].Lock:
		w.marketResp(p, seq, listResp(pb.ResultCode_ERR_BAD_REQUEST, lockMsg))
		return
	case p.inv.Slots[slot].Wear > 0:
		w.marketResp(p, seq, listResp(pb.ResultCode_ERR_BAD_REQUEST, wearMsg))
		return
	case req.Price < 1 || req.Price > 1_000_000_000_000:
		w.marketResp(p, seq, listResp(pb.ResultCode_ERR_BAD_REQUEST, "geçersiz fiyat"))
		return
	case w.countListings(p.char.ID) >= pz.EnFazlaIlan:
		w.marketResp(p, seq, listResp(pb.ResultCode_ERR_LIMIT_REACHED, fmt.Sprintf("en fazla %d ilan açabilirsin", pz.EnFazlaIlan)))
		return
	}
	itemID, plus := p.inv.Slots[slot].ID, p.inv.Slots[slot].Plus
	p.inv.Take(slot, count)
	p.invDirty = true
	now := time.Now()
	w.nextListingID++
	l := &store.Listing{
		ID: w.nextListingID, SellerCharID: p.char.ID, SellerName: p.Name, ItemID: itemID, Count: count, Plus: plus,
		Price: req.Price, CreatedAt: now, ExpiresAt: now.Add(time.Duration(pz.IlanSuresiSaat) * time.Hour),
	}
	op := &store.MarketOp{InsertListings: []store.Listing{*l}, Chars: []*store.Character{w.snapshot(p)}}
	if w.countListings(p.char.ID) == 0 {
		// İlk ilan: veritabanında kapanmış bir tezgâhtan kalan tabela sunucu yeniden başlayınca geri gelmesin.
		op.StallTitles = []store.StallTitle{{CharacterID: p.char.ID, Title: w.sellerInfo[p.char.ID].Title}}
	}
	w.market[l.ID] = l
	w.saver.Market(op)
	p.lastSave = now
	hadStall := w.stalls[p.char.ID] != nil
	w.syncStall(p.char.ID)
	name := plusName(w.data.Items[itemID].Ad, plus)
	msg := fmt.Sprintf("%s pazara kondu: %s Gold", name, groupDigits(req.Price))
	if count > 1 {
		msg = fmt.Sprintf("%d × %s pazara kondu: tanesi %s Gold (hepsi %s Gold)", count, name, groupDigits(req.Price/int64(count)), groupDigits(req.Price))
	}
	if !hadStall && w.stalls[p.char.ID] != nil {
		msg += fmt.Sprintf(". Tezgâhın meydanda kuruldu (%s); oyundan çıksan da açık kalır.", w.data.Genel.Pazar.Alan.Ad)
	}
	if w.notable(itemID, plus) {
		line := fmt.Sprintf("%s tezgâhına %s koydu: %s Gold", p.Name, name, groupDigits(req.Price))
		if count > 1 {
			line = fmt.Sprintf("%s tezgâhına %d × %s koydu: tanesi %s Gold", p.Name, count, name, groupDigits(req.Price/int64(count)))
		}
		w.tradeChat(w.data.Genel.Pazar.Alan.Ad, line, itemID)
	}
	w.marketResp(p, seq, listResp(pb.ResultCode_OK, msg))
}

// marketTax, satıştan kesilen vergi (fiyatın VergiYuzde'si, aşağı yuvarlanır).
func marketTax(pz gamedata.Pazar, price int64) int64 {
	return int64(math.Floor(float64(price) * float64(pz.VergiYuzde) / 100))
}

func (w *World) listingPB(l *store.Listing, viewer int64) *pb.MarketListing {
	return &pb.MarketListing{Id: l.ID, ItemId: l.ItemID, Count: int32(l.Count), Price: l.Price,
		SellerName: l.SellerName, ExpiresAtMs: l.ExpiresAt.UnixMilli(), Mine: l.SellerCharID == viewer, Plus: int32(l.Plus)}
}

func (w *World) handleMarketSearch(p *Player, seq uint32, req *pb.MarketSearchRequest) {
	q := trLower.String(strings.TrimSpace(req.Query))
	now := time.Now()
	var found []*store.Listing
	for _, l := range w.market {
		it := w.data.Items[l.ItemID]
		if it == nil || now.After(l.ExpiresAt) {
			continue
		}
		if req.OnlyMine && l.SellerCharID != p.char.ID {
			continue
		}
		if req.SellerName != "" && !sameName(req.SellerName, l.SellerName) {
			continue
		}
		if req.Type != "" && it.Tur != req.Type {
			continue
		}
		if (req.MinLevel > 0 && it.Seviye < req.MinLevel) || (req.MaxLevel > 0 && it.Seviye > req.MaxLevel) {
			continue
		}
		if req.MinPlus > 0 && l.Plus < int(req.MinPlus) {
			continue
		}
		if q != "" && !strings.Contains(trLower.String(it.Ad), q) {
			continue
		}
		found = append(found, l)
	}
	// Ucuzdan pahalıya (adet başı fiyat), eşitse eskiden yeniye.
	sort.Slice(found, func(i, j int) bool {
		a := float64(found[i].Price) / float64(found[i].Count)
		b := float64(found[j].Price) / float64(found[j].Count)
		if a != b {
			return a < b
		}
		return found[i].ID < found[j].ID
	})
	size := w.data.Genel.Pazar.SayfaBoyu
	start := max(int(req.Page), 0) * size
	resp := &pb.MarketSearchResponse{Result: pb.ResultCode_OK}
	typical := map[itemKey]int64{}
	for i := start; i < len(found) && i < start+size; i++ {
		pb := w.listingPB(found[i], p.char.ID)
		k := itemKey{found[i].ItemID, found[i].Plus}
		if _, ok := typical[k]; !ok {
			typical[k] = w.typicalPrice(k.id, k.plus)
		}
		pb.TypicalPrice = typical[k]
		resp.Listings = append(resp.Listings, pb)
	}
	resp.HasMore = len(found) > start+size
	w.marketResp(p, seq, &pb.Envelope{Payload: &pb.Envelope_MarketSearchResp{MarketSearchResp: resp}})
}

// marketPartial, bir ilandan n tane alınabilir mi ve kaça. Kısmi alım (n < adet) yalnız fiyat adede tam
// bölünüyorsa olur (tane fiyatı tam sayı); hepsini almak her ilanda olur. 0 = hepsi.
func marketPartial(l *store.Listing, n int) (count int, cost int64, ok bool) {
	if n <= 0 || n == l.Count {
		return l.Count, l.Price, true
	}
	if n > l.Count || l.Price%int64(l.Count) != 0 {
		return 0, 0, false
	}
	return n, l.Price / int64(l.Count) * int64(n), true
}

func (w *World) handleMarketBuy(p *Player, seq uint32, req *pb.MarketBuyRequest) {
	l := w.market[req.ListingId]
	if l == nil || time.Now().After(l.ExpiresAt) {
		w.marketResp(p, seq, buyResp(pb.ResultCode_ERR_NOT_FOUND, "bu ilan artık yok"))
		return
	}
	n, cost, ok := marketPartial(l, int(req.Count))
	switch {
	case l.SellerCharID == p.char.ID:
		w.marketResp(p, seq, buyResp(pb.ResultCode_ERR_BAD_REQUEST, "kendi ilanını alamazsın; iptal edebilirsin"))
		return
	case !ok && int(req.Count) > l.Count:
		w.marketResp(p, seq, buyResp(pb.ResultCode_ERR_BAD_REQUEST, fmt.Sprintf("bu ilanda %d tane var", l.Count)))
		return
	case !ok:
		w.marketResp(p, seq, buyResp(pb.ResultCode_ERR_BAD_REQUEST, "bu ilan yalnız toptan satılır"))
		return
	case p.gold < cost:
		w.marketResp(p, seq, buyResp(pb.ResultCode_ERR_NOT_ENOUGH_GOLD, "yeterli Gold yok"))
		return
	case !p.inv.Space(w.data, []gamedata.ItemCount{{Item: l.ItemID, Count: n}}):
		w.marketResp(p, seq, buyResp(pb.ResultCode_ERR_INVENTORY_FULL, "envanterinde yer yok"))
		return
	}
	all := n == l.Count
	p.gold -= cost
	w.addSale(l.ItemID, l.Plus, salePrice{l.SellerCharID, p.char.ID, cost / int64(n)})
	p.inv.AddPlus(w.data, l.ItemID, n, l.Plus)
	p.invDirty, p.stateDirty = true, true
	tax := marketTax(w.data.Genel.Pazar, cost)
	earn := cost - tax
	op := &store.MarketOp{
		Sales: []store.Sale{{ListingID: l.ID, SellerCharID: l.SellerCharID, BuyerCharID: p.char.ID,
			ItemID: l.ItemID, Count: n, Plus: l.Plus, Price: cost, Tax: tax}},
		Chars: []*store.Character{w.snapshot(p)},
	}
	if all {
		delete(w.market, l.ID)
		op.DeleteListings = []int64{l.ID}
	} else {
		l.Count -= n
		l.Price -= cost
		op.UpdateListings = []store.ListingQty{{ID: l.ID, Count: l.Count, Price: l.Price}}
	}
	w.castleTax(op, tax) // verginin payı kalenin kasasına
	itemName := plusName(w.data.Items[l.ItemID].Ad, l.Plus)
	left := ""
	if !all {
		left = fmt.Sprintf(", ilanda %d tane kaldı", l.Count)
	}
	if seller := w.byChar[l.SellerCharID]; seller != nil {
		seller.gold += earn
		seller.stateDirty = true
		op.Chars = append(op.Chars, w.snapshot(seller))
		w.sendSystem(seller, fmt.Sprintf("Pazarda %d × %s satıldı: +%s Gold (vergi %s)%s", n, itemName, groupDigits(earn), groupDigits(tax), left))
	} else {
		op.Deliveries = []store.Delivery{{CharacterID: l.SellerCharID, Gold: earn,
			Reason: fmt.Sprintf("Pazarda %d × %s satıldı (vergi %d)", n, itemName, tax)}}
	}
	w.saver.Market(op)
	if all {
		w.listingGone(l.SellerCharID, l.ItemID)
	} else {
		w.syncStall(l.SellerCharID)
	}
	if w.notable(l.ItemID, l.Plus) {
		w.tradeChat(w.data.Genel.Pazar.Alan.Ad, fmt.Sprintf("%s, %s tezgâhından %s aldı!", p.Name, l.SellerName, itemName), l.ItemID)
	}
	w.marketResp(p, seq, buyResp(pb.ResultCode_OK, fmt.Sprintf("%d × %s aldın (−%s Gold)", n, itemName, groupDigits(cost))))
}

func (w *World) handleMarketCancel(p *Player, seq uint32, req *pb.MarketCancelRequest) {
	l := w.market[req.ListingId]
	switch {
	case l == nil || l.SellerCharID != p.char.ID:
		w.marketResp(p, seq, cancelResp(pb.ResultCode_ERR_NOT_FOUND, "ilan bulunamadı"))
		return
	case !p.inv.Space(w.data, []gamedata.ItemCount{{Item: l.ItemID, Count: l.Count}}):
		w.marketResp(p, seq, cancelResp(pb.ResultCode_ERR_INVENTORY_FULL, "envanterinde yer yok"))
		return
	}
	delete(w.market, l.ID)
	p.inv.AddPlus(w.data, l.ItemID, l.Count, l.Plus)
	p.invDirty = true
	w.saver.Market(&store.MarketOp{DeleteListings: []int64{l.ID}, Chars: []*store.Character{w.snapshot(p)}})
	w.listingGone(p.char.ID, l.ItemID)
	w.marketResp(p, seq, cancelResp(pb.ResultCode_OK, "ilan kaldırıldı, eşya envanterine döndü"))
}

// expireListings, süresi dolan ilanları sahibine geri verir (çevrimdışıysa teslimat kutusuna).
func (w *World) expireListings(now time.Time) {
	for id, l := range w.market {
		if now.Before(l.ExpiresAt) {
			continue
		}
		delete(w.market, id)
		op := &store.MarketOp{DeleteListings: []int64{id}}
		name := l.ItemID
		if it := w.data.Items[l.ItemID]; it != nil {
			name = plusName(it.Ad, l.Plus)
		}
		seller := w.byChar[l.SellerCharID]
		if seller != nil && w.data.Items[l.ItemID] != nil &&
			seller.inv.Space(w.data, []gamedata.ItemCount{{Item: l.ItemID, Count: l.Count}}) {
			seller.inv.AddPlus(w.data, l.ItemID, l.Count, l.Plus)
			seller.invDirty = true
			op.Chars = []*store.Character{w.snapshot(seller)}
			w.sendSystem(seller, fmt.Sprintf("Pazardaki %s satılmadı, envanterine döndü.", name))
		} else {
			op.Deliveries = []store.Delivery{{CharacterID: l.SellerCharID, ItemID: l.ItemID, Count: l.Count, Plus: l.Plus,
				Reason: "Pazardaki " + name + " satılmadı"}}
		}
		w.saver.Market(op)
		w.listingGone(l.SellerCharID, l.ItemID)
	}
}

// applyDeliveries, girişte bekleyen Gold/eşyaları karaktere verir. Sığmayan eşyalar sonraki girişe kalır.
func (w *World) applyDeliveries(p *Player, ds []store.Delivery) {
	if len(ds) == 0 {
		return
	}
	var done []int64
	var notes []string
	for _, d := range ds {
		if w.delivered[d.ID] {
			continue // az önceki girişte verildi, silme işlemi daha veritabanına yazılmamış
		}
		if tr, ok := timedDelivery(d); ok {
			w.addTimed(p, tr, time.Now())
		} else if d.ItemID != "" {
			d.ItemID = gamedata.MigrateItemIDFor(d.ItemID, w.data.Classes[p.Class].Kod)
			if w.data.Items[d.ItemID] == nil {
				done = append(done, d.ID) // eşya veri dosyasından silinmiş
				continue
			}
			if !p.inv.Space(w.data, []gamedata.ItemCount{{Item: d.ItemID, Count: d.Count}}) {
				continue
			}
			p.inv.AddPlus(w.data, d.ItemID, d.Count, d.Plus)
		}
		p.gold += d.Gold
		done = append(done, d.ID)
		note := d.Reason
		if d.Gold > 0 {
			note += fmt.Sprintf(": +%s Gold", binlik(d.Gold))
		}
		if note != "" {
			notes = append(notes, note)
		}
	}
	if len(done) == 0 {
		return
	}
	for _, id := range done {
		w.delivered[id] = true
	}
	p.invDirty, p.stateDirty = true, true
	w.saver.Market(&store.MarketOp{DeleteDeliveries: done, Chars: []*store.Character{w.snapshot(p)}})
	p.pendingNotes = append(p.pendingNotes, notes...)
}

// groupDigits: 1250000 → "1.250.000"
func groupDigits(v int64) string {
	s := fmt.Sprint(v)
	neg := strings.HasPrefix(s, "-")
	s = strings.TrimPrefix(s, "-")
	var b strings.Builder
	for i, r := range s {
		if i > 0 && (len(s)-i)%3 == 0 {
			b.WriteByte('.')
		}
		b.WriteRune(r)
	}
	if neg {
		return "-" + b.String()
	}
	return b.String()
}

// plusName, eşya adının başına artısını ekler: "+5 Gladrix".
func plusName(name string, plus int) string {
	if plus > 0 {
		return fmt.Sprintf("+%d %s", plus, name)
	}
	return name
}
