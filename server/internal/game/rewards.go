package game

// Kâhya: 7 günlük giriş ödülü, günlük görevler ve ödül kutuları (veri: gorevler.yaml, kutular.yaml).
// Gün değişimi İstanbul saatiyle gorevler.yaml'daki sifirlama_saati'nde olur.

import (
	"encoding/json"
	"fmt"
	"math"
	"slices"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
	"mmo/internal/store"
)

// Progress, karakterin veritabanında JSON olarak saklanan ödül/görev durumu.
type Progress struct {
	LoginDay  int             `json:"giris_gun"`   // en son alınan giriş ödülünün günü (1..7)
	LoginDate string          `json:"giris_tarih"` // o ödülün alındığı oyun günü
	QuestDate string          `json:"gorev_tarih"` // görevlerin verildiği oyun günü
	Quests    []QuestProgress `json:"gorevler"`
	// EskiBinekler, EskiYardimcilar: 0.301.0'dan önceki kalıcılar; girişte 30 güne döner (surelendir). Binildi: şimdiye dek
	// süresi başlatılmış binekler (Seyis başarımı).
	EskiBinekler    []string `json:"binekler,omitempty"`
	EskiYardimcilar []string `json:"yardimcilar,omitempty"`
	Binildi         []string `json:"binildi,omitempty"`
	// Süreli binek/yardımcı: "binek:at" / "yardimci:peri" → son aktif an (Unix ms) (companion.go).
	Sureli map[string]int64 `json:"sureli,omitempty"`
	// Denenen: giriş ödülündeki denemesi kullanılmış binek/yardımcı (anahtar Sureli'deki gibi) → verildiği oyun günü.
	Denenen   map[string]string `json:"denenen,omitempty"`
	Yardimci  string            `json:"yardimci,omitempty"`     // çağrılı yardımcı (girişte yine yanında olur)
	PvP       *PvPProgress      `json:"pvp,omitempty"`          // PvP puanı (pvp.go)
	MapQuests *MapQuestProgress `json:"harita_gorev,omitempty"` // tek seferlik harita görevleri (mapquest.go)
	// StatSurum: karakterin puanlarının dağıtıldığı stat kuralı sürümü (genel.yaml → stat.stat_kurali_surumu; stats.go).
	StatSurum int32          `json:"stat_surum,omitempty"`
	Klan      *ClanProgress  `json:"klan,omitempty"`    // klan parası, günlük bağış, haftalık dükkân (clan.go)
	Cark      *WheelProgress `json:"cark,omitempty"`    // Şans Çarkı'nın günlük hakları (wheel.go)
	Kiralik   []*hire        `json:"kiralik,omitempty"` // kiraladığı parti botları (kiralik.go)
	// Kostum: üstündeki süreli kostümler, "kask" / "zirh" → parça (costume.go).
	Kostum map[string]*CostumeOwn `json:"kostum,omitempty"`
	Zindan *ZindanProgress        `json:"zindan,omitempty"` // günlük ödül hakkı ve en iyi süre (zindan.go)
	Kule   *KuleProgress          `json:"kule,omitempty"`   // Nöbet Kulesi (kule.go)
	Hazine *HazineProgress        `json:"hazine,omitempty"` // Hazine Haritası (hazine.go)
	Hedef  *HedefProgress         `json:"hedef,omitempty"`  // haftalık hedefler (hedef.go)
	// Dinlenme: kalan dinlenme payı (XP); Cikis: son kaydın anı (Unix sn), oyun dışı süre buradan sayılır (hedef.go).
	Dinlenme int64 `json:"dinlenme,omitempty"`
	Cikis    int64 `json:"cikis,omitempty"`
	// Basarim: başarım basamakları, sayaçları ve seçili unvan (basarim.go).
	Basarim *BasarimProgress `json:"basarim,omitempty"`
	// Hediyeler: alınmış mevsim hediyeleri, "yilbasi-2027" (basarim.go).
	Hediyeler []string `json:"hediyeler,omitempty"`
}

type QuestProgress struct {
	ID      string `json:"kod"`
	Have    int32  `json:"sayi"`
	Claimed bool   `json:"teslim"`
}

func loadProgress(b []byte) *Progress {
	pr := &Progress{}
	if len(b) > 0 {
		_ = json.Unmarshal(b, pr)
	}
	return pr
}

func (pr *Progress) marshal() []byte {
	b, _ := json.Marshal(pr)
	return b
}

// gameDay, verilen anın oyun günü ("2006-01-02"); gün sifirlama_saati'nde değişir.
func (w *World) gameDay(t time.Time) string {
	return t.In(istanbul).Add(-time.Duration(w.data.ResetHour) * time.Hour).Format("2006-01-02")
}

func dayBefore(day string) string {
	t, err := time.Parse("2006-01-02", day)
	if err != nil {
		return ""
	}
	return t.AddDate(0, 0, -1).Format("2006-01-02")
}

// nextReset, bir sonraki gün değişiminin anı.
func (w *World) nextReset(now time.Time) time.Time {
	l := now.In(istanbul)
	r := time.Date(l.Year(), l.Month(), l.Day(), w.data.ResetHour, 0, 0, 0, istanbul)
	if !r.After(l) {
		r = r.AddDate(0, 0, 1)
	}
	return r
}

// loginStatus: bugün hangi günün ödülü (1..N) ve alınmış mı.
func (w *World) loginStatus(p *Player, now time.Time) (day int, claimed bool) {
	n := len(w.data.LoginDays)
	if n == 0 {
		return 0, true
	}
	pr, today := p.progress, w.gameDay(now)
	switch {
	case pr.LoginDate == today:
		return min(max(pr.LoginDay, 1), n), true
	case pr.LoginDate == dayBefore(today) && pr.LoginDay >= 1 && pr.LoginDay < n:
		return pr.LoginDay + 1, false
	default:
		return 1, false // ilk kez, bir gün kaçırıldı ya da 7 gün tamamlandı
	}
}

// refreshQuests, gün değiştiyse oyuncuya yeni günlük görevler verir.
func (w *World) refreshQuests(p *Player, now time.Time) {
	today := w.gameDay(now)
	if p.progress.QuestDate == today {
		return
	}
	var pool []*gamedata.Quest
	for _, q := range w.data.QuestOrder {
		if p.Level >= q.Seviye.Min && p.Level <= q.Seviye.Max {
			pool = append(pool, q)
		}
	}
	w.rng.Shuffle(len(pool), func(i, j int) { pool[i], pool[j] = pool[j], pool[i] })
	p.progress.Quests = p.progress.Quests[:0]
	for i := 0; i < len(pool) && i < w.data.DailyQuests; i++ {
		p.progress.Quests = append(p.progress.Quests, QuestProgress{ID: pool[i].Kod})
	}
	p.progress.QuestDate = today
	p.rewardsDirty = true
}

func itemStacks(items []gamedata.ItemCount) []*pb.ItemStack {
	out := make([]*pb.ItemStack, 0, len(items))
	for i, ic := range items {
		out = append(out, &pb.ItemStack{Slot: int32(i), ItemId: ic.Item, Count: int32(ic.Count)})
	}
	return out
}

// questItems: görevin teslimde vereceği eşyalar. Günün son teslim edilmemiş göreviyse günlük bitirme ödülü de eklenir;
// istemci listeyi olduğu gibi gösterdiği için oyuncu kutuyu almadan önce görür.
func (w *World) questItems(p *Player, qp *QuestProgress, q *gamedata.Quest) []gamedata.ItemCount {
	if qp.Claimed || w.questsLeft(p) != 1 {
		return q.Odul.Items
	}
	return slices.Concat(q.Odul.Items, w.data.DailyBonusFor(p.Level))
}

// questsLeft: bugün teslim edilmemiş görev sayısı.
func (w *World) questsLeft(p *Player) (n int) {
	for _, qp := range p.progress.Quests {
		if !qp.Claimed && w.data.Quests[qp.ID] != nil {
			n++
		}
	}
	return
}

func (w *World) rewardStateMsg(p *Player, now time.Time) *pb.Envelope {
	st := &pb.RewardState{NextResetMs: w.nextReset(now).UnixMilli()}
	for _, d := range w.data.LoginDays {
		st.LoginDays = append(st.LoginDays, &pb.LoginRewardDay{Day: int32(d.Gun), Gold: d.GoldFor(p.Level), Items: itemStacks(d.Items),
			Timed: timedRewardsPB(w.shownTrials(p, d, now))})
	}
	day, claimed := w.loginStatus(p, now)
	st.LoginDay, st.LoginClaimed = int32(day), claimed
	for i := range p.progress.Quests {
		qp := &p.progress.Quests[i]
		q := w.data.Quests[qp.ID]
		if q == nil {
			continue
		}
		st.Quests = append(st.Quests, &pb.QuestInfo{
			Id: q.Kod, Name: q.Ad, MonsterId: q.Canavar, Need: q.Adet, Have: min(qp.Have, q.Adet), Claimed: qp.Claimed,
			RewardGold: q.Odul.Gold, RewardXp: q.Odul.XP, RewardItems: itemStacks(w.questItems(p, qp, q)),
		})
	}
	st.MapQuests = w.mapQuestInfos(p)
	st.StorySeen = p.progress.mapQuests().Story
	return &pb.Envelope{Payload: &pb.Envelope_RewardState{RewardState: st}}
}

// questKill, ödülü alan oyuncunun görev sayacını ilerletir.
func (w *World) questKill(p *Player, monster string) {
	w.beastKill(p, monster)
	w.mapQuestKill(p, monster)
	for i := range p.progress.Quests {
		qp := &p.progress.Quests[i]
		q := w.data.Quests[qp.ID]
		if q == nil || q.Canavar != monster || qp.Claimed || qp.Have >= q.Adet {
			continue
		}
		qp.Have++
		p.rewardsDirty = true
		if qp.Have == q.Adet {
			w.sendSystem(p, fmt.Sprintf("Görev tamamlandı: %s. Ödülünü %s'den al.", q.Ad, w.data.Genel.Sehir.Kahya.Ad))
		}
	}
}

// give, Gold ve eşyaları verir; çantada yer yoksa hiçbir şey vermez ve false döner.
func (w *World) give(p *Player, gold int64, items []gamedata.ItemCount) bool {
	if !p.inv.Space(w.data, items) {
		w.sendError(p, pb.ResultCode_ERR_INVENTORY_FULL, "çantanda yer yok")
		return false
	}
	for _, ic := range items {
		p.inv.Add(w.data, ic.Item, ic.Count)
	}
	if len(items) > 0 {
		p.invDirty = true
	}
	p.gold += gold
	p.stateDirty = true
	return true
}

func describeReward(d *gamedata.Data, gold int64, items []gamedata.ItemCount) string {
	s := ""
	if gold > 0 {
		s = fmt.Sprintf("+%s Gold", binlik(gold))
	}
	for _, ic := range items {
		if s != "" {
			s += ", "
		}
		s += d.Items[ic.Item].Ad
		if ic.Count > 1 {
			s += fmt.Sprintf(" x%d", ic.Count)
		}
	}
	return s
}

func (w *World) handleClaimLogin(p *Player) {
	now := time.Now()
	if !w.nearNPC(p, w.data.Genel.Sehir.Kahya) {
		w.sendError(p, pb.ResultCode_ERR_OUT_OF_RANGE, w.data.Genel.Sehir.Kahya.Ad+"'e yaklaş")
		return
	}
	day, claimed := w.loginStatus(p, now)
	if claimed || day == 0 {
		w.sendError(p, pb.ResultCode_ERR_LIMIT_REACHED, "bugünün ödülünü zaten aldın")
		return
	}
	r := w.data.LoginDays[day-1]
	gold := r.GoldFor(p.Level)
	if !w.give(p, gold, r.Items) {
		return
	}
	p.progress.LoginDay, p.progress.LoginDate = day, w.gameDay(now)
	p.rewardsDirty = true
	w.sendSystem(p, fmt.Sprintf("%d. gün giriş ödülü: %s", day, describeReward(w.data, gold, r.Items)))
	granted := false
	for _, tr := range r.Timed {
		if !w.trialUsed(p, tr, now) {
			w.grantTimed(p, tr, now)
			granted = true
		}
	}
	if granted {
		w.saveAsync(p)
	}
}

func (w *World) handleClaimQuest(p *Player, req *pb.ClaimQuestRequest) {
	if !w.nearNPC(p, w.data.Genel.Sehir.Kahya) {
		w.sendError(p, pb.ResultCode_ERR_OUT_OF_RANGE, w.data.Genel.Sehir.Kahya.Ad+"'e yaklaş")
		return
	}
	for i := range p.progress.Quests {
		qp := &p.progress.Quests[i]
		q := w.data.Quests[qp.ID]
		if qp.ID != req.QuestId || q == nil {
			continue
		}
		if qp.Claimed || qp.Have < q.Adet {
			w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "görev henüz bitmedi")
			return
		}
		items := w.questItems(p, qp, q)
		if !w.give(p, q.Odul.Gold, items) {
			return
		}
		qp.Claimed = true
		w.hedefSay(p, gamedata.HedefGorev, 1)
		p.rewardsDirty = true
		w.sendSystem(p, fmt.Sprintf("%s teslim edildi: %s", q.Ad, describeReward(w.data, q.Odul.Gold, items)))
		if bonus := w.data.DailyBonusFor(p.Level); len(bonus) > 0 {
			if n := w.questsLeft(p); n > 0 {
				w.sendSystem(p, fmt.Sprintf("Bugün %d görevin kaldı. Hepsini teslim edince: %s", n, describeReward(w.data, 0, bonus)))
			} else {
				w.sendSystem(p, "Bugünün bütün görevlerini bitirdin!")
			}
		}
		if q.Odul.XP > 0 {
			w.sendSystem(p, fmt.Sprintf("+%d XP", q.Odul.XP))
			w.addXP(p, q.Odul.XP)
		}
		return
	}
	w.sendError(p, pb.ResultCode_ERR_NOT_FOUND, "böyle bir görevin yok")
}

// openBox, çantadaki bir kutuyu açar. Kutular yalnızca Hazinedar'ın yanında açılır (çantadan açılmaz).
// Çanta doluysa açılmaz ve bu, içinden ne çıkacağına bakılmadan söylenir: önceden önce zar atılıyor, çıkan eşya sığmayınca
// kutu geri konuyordu; çantası dolu oyuncu böylece yalnız boş çıkan kutuları açabiliyordu. Birden çok eşya çıkar da
// hepsi sığmazsa kalanı bir sonraki girişte verilir. Sonuç (BoxOpened) hemen gider ama istemci onu ~1,6 sn'lik açılış
// efektinden sonra gösterir; sohbet satırı ve duyuru da efekt bitince düşsün diye geciktirilir.
func (w *World) openBox(p *Player, slot int, it *gamedata.Item) {
	box := w.data.Boxes[it.Kod]
	if box == nil {
		return
	}
	if !w.nearNPC(p, w.data.Genel.Sehir.Hazinedar) {
		w.sendError(p, pb.ResultCode_ERR_OUT_OF_RANGE, "kutular Hazinedar'da açılır")
		return
	}
	// Yığının son kutusuysa kendi yuvası boşalır.
	if p.inv.Slots[slot].Count > 1 && p.inv.FreeSlot() < 0 {
		w.sendError(p, pb.ResultCode_ERR_INVENTORY_FULL, "kutuyu açmak için çantanda yer aç")
		return
	}
	if !p.inv.Take(slot, 1) {
		return
	}
	gold := box.Gold[0]
	if box.Gold[1] > box.Gold[0] {
		gold += w.rng.Int64N(box.Gold[1] - box.Gold[0] + 1)
	}
	if k := box.SeviyeGold; k[1] > 0 {
		gold += int64(math.Round((k[0] + w.rng.Float64()*(k[1]-k[0])) * gamedata.CanavarGold(p.Level)))
	}
	var got []gamedata.ItemCount
	for _, r := range box.Icerik {
		if w.rng.Float64()*100 < r.Sans {
			got = append(got, r.Items[w.rng.IntN(len(r.Items))])
		}
	}
	if r := box.Rastgele; r != nil && r.Total > 0 { // Jungle taşları: listeden kesin bir eşya
		got = append(got, gamedata.ItemCount{Item: w.pickWeighted(r).Kod, Count: 1})
	}
	w.give(p, gold, nil)
	op := &store.MarketOp{}
	onemli := false // nadir eşya ya da teslimat: hemen kaydedilir
	for _, ic := range got {
		x := w.data.Items[ic.Item]
		onemli = onemli || x.Nadir || x.Unique
		if one := []gamedata.ItemCount{ic}; p.inv.Space(w.data, one) {
			w.give(p, 0, one)
		} else {
			op.Deliveries = append(op.Deliveries, store.Delivery{CharacterID: p.char.ID, ItemID: ic.Item, Count: ic.Count, Reason: it.Ad})
		}
	}
	p.basarimSay(gamedata.OlcuKutu, 1)
	p.invDirty = true
	if len(op.Deliveries) > 0 {
		w.saver.Market(op)
		w.after(revealDelay, func() {
			w.sendSystem(p, "Kutudan çıkanların hepsi çantana sığmadı; kalanı bir sonraki girişinde verilecek.")
		})
	}
	if onemli || len(op.Deliveries) > 0 {
		w.saveAsync(p)
	}
	msg := &pb.BoxOpened{BoxId: it.Kod, Gold: gold}
	for i, ic := range got {
		msg.Items = append(msg.Items, &pb.ItemStack{Slot: int32(i), ItemId: ic.Item, Count: int32(ic.Count)})
		if x := w.data.Items[ic.Item]; x.Nadir || x.Unique {
			text := fmt.Sprintf("%s, %s'dan değerli eşya çıkardı: %s!", p.Name, it.Ad, x.Ad)
			w.after(revealDelay, func() { w.announce(text) })
			w.log.Info("kutudan nadir eşya", "oyuncu", p.Name, "kutu", it.Kod, "esya", x.Kod)
		}
	}
	if p.conn != nil {
		p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_BoxOpened{BoxOpened: msg}})
	}
	verb := " açıldı: "
	if box.Rastgele != nil {
		verb = " kırıldı: "
	}
	line := it.Ad + verb + describeReward(w.data, gold, got)
	w.after(revealDelay, func() { w.sendSystem(p, line) })
}

// updateDay, gün değişince çevrimiçi herkese yeni görevleri ve giriş ödülünü bildirir (dakikada bir çağrılır).
func (w *World) updateDay(now time.Time) {
	day := w.gameDay(now)
	if day == w.lastDay {
		return
	}
	w.lastDay = day
	for _, p := range w.players {
		w.refreshQuests(p, now)
		p.rewardsDirty = true
	}
}

// pickWeighted, rastgele kutunun listesinden ağırlığına göre bir eşya seçer.
func (w *World) pickWeighted(r *gamedata.BoxRastgele) *gamedata.Item {
	x := w.rng.Float64() * r.Total
	for i, wgt := range r.Weights {
		if x < wgt {
			return r.Items[i]
		}
		x -= wgt
	}
	return r.Items[len(r.Items)-1]
}
