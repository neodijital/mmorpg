package game

import (
	"slices"
	"time"

	"mmo/internal/pb"
	"mmo/internal/store"
)

// Pazarda fiyat bilgisi: oyuncu fazladan sıfır yazılmış ilanı fark etmeden almasın, kendisi de ucuza koymasın.
// Tipik fiyat son satışların tane fiyatının ortancasıdır. Aynı alıcı ve satıcı çifti bir kez sayılır: iki hesabı arasında
// alıp satan biri fiyatı şişiremesin. Yeterli satış yoksa açık ilanlara bakılır (satıcı başına bir ilan).

const (
	priceKeep  = 40 // eşya başına bellekte tutulan satış
	priceLeast = 3  // tipik fiyat için en az kayıt
)

type itemKey struct {
	id   string
	plus int
}

type salePrice struct {
	seller, buyer, unit int64
}

func (w *World) addSale(id string, plus int, s salePrice) {
	k := itemKey{id, plus}
	l := append(w.sales[k], s)
	if len(l) > priceKeep {
		l = slices.Delete(l, 0, len(l)-priceKeep)
	}
	w.sales[k] = l
}

// LoadSales, açılışta son satışları yükler (eskiden yeniye).
func (w *World) LoadSales(sales []store.Sale) {
	for _, s := range sales {
		if s.Count > 0 {
			w.addSale(s.ItemID, s.Plus, salePrice{s.SellerCharID, s.BuyerCharID, s.Price / int64(s.Count)})
		}
	}
}

func median(v []int64) int64 {
	if len(v) < priceLeast {
		return 0
	}
	slices.Sort(v)
	return v[len(v)/2]
}

// typicalPrice, eşyanın tane fiyatı; bilinmiyorsa 0.
func (w *World) typicalPrice(id string, plus int) int64 {
	pairs := map[[2]int64]int64{}
	for _, s := range w.sales[itemKey{id, plus}] {
		pairs[[2]int64{s.seller, s.buyer}] = s.unit
	}
	units := make([]int64, 0, len(pairs))
	for _, u := range pairs {
		units = append(units, u)
	}
	if m := median(units); m > 0 {
		return m
	}
	sellers := map[int64]int64{}
	for _, l := range w.market {
		if l.ItemID != id || l.Plus != plus {
			continue
		}
		u := l.Price / int64(l.Count)
		if old, ok := sellers[l.SellerCharID]; !ok || u < old {
			sellers[l.SellerCharID] = u
		}
	}
	units = units[:0]
	for _, u := range sellers {
		units = append(units, u)
	}
	return median(units)
}

func (w *World) handleMarketPrice(p *Player, seq uint32, req *pb.MarketPriceRequest) {
	info := &pb.MarketPriceInfo{}
	if w.data.Items[req.ItemId] != nil {
		info.Typical = w.typicalPrice(req.ItemId, int(req.Plus))
		now := time.Now()
		for _, l := range w.market {
			if l.ItemID != req.ItemId || l.Plus != int(req.Plus) || l.SellerCharID == p.char.ID || now.After(l.ExpiresAt) {
				continue
			}
			info.Listings++
			if u := l.Price / int64(l.Count); info.Lowest == 0 || u < info.Lowest {
				info.Lowest = u
			}
		}
	}
	w.marketResp(p, seq, &pb.Envelope{Payload: &pb.Envelope_MarketPriceInfo{MarketPriceInfo: info}})
}
