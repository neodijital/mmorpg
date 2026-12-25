package store

import (
	"context"
	"time"

	"github.com/jackc/pgx/v5"
)

type Listing struct {
	ID           int64
	SellerCharID int64
	SellerName   string
	ItemID       string
	Count        int
	Plus         int
	Price        int64
	CreatedAt    time.Time
	ExpiresAt    time.Time
}

type Sale struct {
	ListingID    int64
	SellerCharID int64
	BuyerCharID  int64
	ItemID       string
	Count        int
	Plus         int
	Price        int64
	Tax          int64
}

// ListingQty, kısmi alımdan sonra bir ilanın kalan adedi ve toplam fiyatı.
type ListingQty struct {
	ID    int64
	Count int
	Price int64
}

type Delivery struct {
	ID          int64
	CharacterID int64
	ItemID      string // boşsa sadece Gold
	Count       int
	Plus        int
	Gold        int64
	Reason      string
}

// MarketOp, oyun sunucusunun bellekte yaptığı bir pazar/teslimat işleminin veritabanı karşılığı.
// Hepsi tek bir işlemde (transaction) yazılır; böylece eşya ya ilanda ya envanterde olur, ikisinde birden değil.
type MarketOp struct {
	InsertListings   []Listing
	DeleteListings   []int64
	UpdateListings   []ListingQty // kısmi alımdan sonra ilanda kalan adet ve fiyat
	Sales            []Sale
	Deliveries       []Delivery
	DeleteDeliveries []int64
	Chars            []*Character // etkilenen çevrimiçi karakterlerin güncel hâli
	Banks            []BankSave   // değişen ortak bankalar (bankaya koy/al karakterle aynı işlemde yazılır)
	StallTitles      []StallTitle
	WorldState       []WorldKV // kalıcı dünya durumu (world_state tablosu)
	// Arkadaş, engel ve posta (social.go): posta gönderme/alma, göndericinin/alıcının karakteriyle aynı işlemde yazılır.
	FriendAdds  []FriendPair
	FriendDels  []FriendPair
	BlockAdds   []BlockPair
	BlockDels   []BlockPair
	Mails       []Mail // eklenen ya da değişen postalar (tam hâli)
	DeleteMails []int64
	// Klanlar (clan.go): eklenen/değişen klanlar ve üyelikler, silinen üyelikler (karakter numarası) ve dağılan klanlar.
	ClanSaves         []ClanRow
	ClanMemberSaves   []ClanMemberRow
	ClanMemberDeletes []int64
	ClanDeletes       []int64
	// Şikâyet, destek ve cezalar (report.go).
	Reports      []Report
	ReportCloses []ReportClose
	Sanctions    []Sanction
	PanelJobs    []int64 // biten panel işleri (panel.go): aynı işlemde silinir
}

// WorldKV: world_state tablosunda bir anahtar ve JSON değeri.
type WorldKV struct {
	Key   string
	Value []byte
}

// StallTitle: satıcının pazar meydanındaki tezgâhının tabelası.
type StallTitle struct {
	CharacterID int64
	Title       string
}

// SellerBrief: tezgâhta görünen satıcı bilgisi.
type SellerBrief struct {
	Class, Faction int16
	Level          int32
	Title          string
}

// SellerBriefs, verilen karakterlerin sınıfını, ırkını, seviyesini ve tezgâh tabelasını okur.
func (s *Store) SellerBriefs(ctx context.Context, ids []int64) (map[int64]SellerBrief, error) {
	out := make(map[int64]SellerBrief, len(ids))
	if len(ids) == 0 {
		return out, nil
	}
	rows, err := s.db.Query(ctx, `SELECT c.id, c.class, c.faction, c.level, COALESCE(m.title, '')
		FROM characters c LEFT JOIN market_stalls m ON m.character_id = c.id WHERE c.id = ANY($1)`, ids)
	if err != nil {
		return nil, err
	}
	defer rows.Close()
	for rows.Next() {
		var id int64
		var b SellerBrief
		if err := rows.Scan(&id, &b.Class, &b.Faction, &b.Level, &b.Title); err != nil {
			return nil, err
		}
		out[id] = b
	}
	return out, rows.Err()
}

func (s *Store) ApplyMarketOp(ctx context.Context, op *MarketOp) error {
	return pgx.BeginFunc(ctx, s.db, func(tx pgx.Tx) error {
		for _, l := range op.InsertListings {
			if _, err := tx.Exec(ctx, `INSERT INTO market_listings
				(id, seller_char_id, seller_name, item_id, count, price, created_at, expires_at, plus)
				VALUES ($1,$2,$3,$4,$5,$6,$7,$8,$9)`,
				l.ID, l.SellerCharID, l.SellerName, l.ItemID, l.Count, l.Price, l.CreatedAt, l.ExpiresAt, l.Plus); err != nil {
				return err
			}
		}
		for _, st := range op.StallTitles {
			if _, err := tx.Exec(ctx, `INSERT INTO market_stalls (character_id, title, updated_at) VALUES ($1, $2, now())
				ON CONFLICT (character_id) DO UPDATE SET title = EXCLUDED.title, updated_at = now()`, st.CharacterID, st.Title); err != nil {
				return err
			}
		}
		for _, id := range op.DeleteListings {
			if _, err := tx.Exec(ctx, `DELETE FROM market_listings WHERE id = $1`, id); err != nil {
				return err
			}
		}
		for _, u := range op.UpdateListings {
			if _, err := tx.Exec(ctx, `UPDATE market_listings SET count = $2, price = $3 WHERE id = $1`, u.ID, u.Count, u.Price); err != nil {
				return err
			}
		}
		for _, sl := range op.Sales {
			if _, err := tx.Exec(ctx, `INSERT INTO market_sales
				(listing_id, seller_char_id, buyer_char_id, item_id, count, price, tax, plus) VALUES ($1,$2,$3,$4,$5,$6,$7,$8)`,
				sl.ListingID, sl.SellerCharID, sl.BuyerCharID, sl.ItemID, sl.Count, sl.Price, sl.Tax, sl.Plus); err != nil {
				return err
			}
		}
		for _, d := range op.Deliveries {
			var item any
			if d.ItemID != "" {
				item = d.ItemID
			}
			if _, err := tx.Exec(ctx, `INSERT INTO character_deliveries (character_id, item_id, count, gold, reason, plus)
				VALUES ($1,$2,$3,$4,$5,$6)`, d.CharacterID, item, d.Count, d.Gold, d.Reason, d.Plus); err != nil {
				return err
			}
		}
		for _, id := range op.DeleteDeliveries {
			if _, err := tx.Exec(ctx, `DELETE FROM character_deliveries WHERE id = $1`, id); err != nil {
				return err
			}
		}
		for _, c := range op.Chars {
			if _, err := tx.Exec(ctx, saveCharSQL, saveCharArgs(c)...); err != nil {
				return err
			}
		}
		for _, kv := range op.WorldState {
			if _, err := tx.Exec(ctx, `INSERT INTO world_state (key, value, updated_at) VALUES ($1, $2, now())
				ON CONFLICT (key) DO UPDATE SET value = EXCLUDED.value, updated_at = now()`, kv.Key, string(kv.Value)); err != nil {
				return err
			}
		}
		for _, b := range op.Banks {
			if err := saveBank(ctx, tx, b); err != nil {
				return err
			}
		}
		if err := applySocial(ctx, tx, op); err != nil {
			return err
		}
		if err := applyModeration(ctx, tx, op); err != nil {
			return err
		}
		return applyClanOp(ctx, tx, op)
	})
}

// LoadMarket, açık ilanları ve şimdiye kadar kullanılmış en büyük ilan numarasını okur.
func (s *Store) LoadMarket(ctx context.Context) ([]Listing, int64, error) {
	rows, err := s.db.Query(ctx, `SELECT id, seller_char_id, seller_name, item_id, count, price, created_at, expires_at, plus
		FROM market_listings ORDER BY id`)
	if err != nil {
		return nil, 0, err
	}
	var out []Listing
	for rows.Next() {
		var l Listing
		if err := rows.Scan(&l.ID, &l.SellerCharID, &l.SellerName, &l.ItemID, &l.Count, &l.Price, &l.CreatedAt, &l.ExpiresAt, &l.Plus); err != nil {
			rows.Close()
			return nil, 0, err
		}
		out = append(out, l)
	}
	rows.Close()
	if err := rows.Err(); err != nil {
		return nil, 0, err
	}
	var maxID int64
	err = s.db.QueryRow(ctx, `SELECT GREATEST(
		(SELECT COALESCE(MAX(id), 0) FROM market_listings),
		(SELECT COALESCE(MAX(listing_id), 0) FROM market_sales))`).Scan(&maxID)
	return out, maxID, err
}

// RecentSales, son 30 günün satışları (eskiden yeniye, en çok limit): pazardaki tipik fiyat için.
func (s *Store) RecentSales(ctx context.Context, limit int) ([]Sale, error) {
	rows, err := s.db.Query(ctx, `SELECT listing_id, seller_char_id, buyer_char_id, item_id, count, plus, price, tax FROM (
		SELECT * FROM market_sales WHERE sold_at > now() - interval '30 days' ORDER BY id DESC LIMIT $1) x ORDER BY id`, limit)
	if err != nil {
		return nil, err
	}
	defer rows.Close()
	var out []Sale
	for rows.Next() {
		var x Sale
		if err := rows.Scan(&x.ListingID, &x.SellerCharID, &x.BuyerCharID, &x.ItemID, &x.Count, &x.Plus, &x.Price, &x.Tax); err != nil {
			return nil, err
		}
		out = append(out, x)
	}
	return out, rows.Err()
}

func (s *Store) DeliveriesFor(ctx context.Context, charID int64) ([]Delivery, error) {
	rows, err := s.db.Query(ctx, `SELECT id, character_id, COALESCE(item_id, ''), count, gold, reason, plus
		FROM character_deliveries WHERE character_id = $1 ORDER BY id`, charID)
	if err != nil {
		return nil, err
	}
	defer rows.Close()
	var out []Delivery
	for rows.Next() {
		var d Delivery
		if err := rows.Scan(&d.ID, &d.CharacterID, &d.ItemID, &d.Count, &d.Gold, &d.Reason, &d.Plus); err != nil {
			return nil, err
		}
		out = append(out, d)
	}
	return out, rows.Err()
}
