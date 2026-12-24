package game

// Düello Sezonu: haftalık 1'e 1 eleme turnuvası (Yavuz kurgusu 17.12.2026; veri: duello.yaml).
//
// Sezon bir haftadır (PvPWeek: pazartesi 00:00). Kayıt pazartesi açılır, kayit.bitis'te kapanır ve kura çekilir:
// katılımcılar karıştırılır, 2'nin kuvvetine tamamlanır (eksikler "boş" yer: karşısındaki ilk turu otomatik geçer).
// Bütün turlar kurada kurulur; her maçın oyuncuları önceki maçlar bittikçe dolar. Tur saatleri sabittir
// (duelRoundTimes): son iki tur yarı final ve final gününde, öncekiler akşamlara eşit dağıtılır. Her turun iki
// saati vardır, maçlar sırasına göre birinci ve ikinci saate dönüşümlü düşer (sistem atar; oyuncu seçmez).
//
// Maç saati gelince iki oyuncuya davet (EventInvite, event_id "duello") gider. Kabul eden arenanın kendi odasına
// (ayrı örnek, aoi katmanı) ışınlanır; karakterin konumu, canı, MP'si ve etkileri (SC/Şifacı buff'ları) saklanır,
// maçta duello.yaml → degerler ve ortak skill seti geçerlidir (recalc, fighter, handleUseSkill). Maç bitince her şey
// geri yüklenir. Gelmeyen elenir; ikisi de gelmezse ikisi de elenir. 3.lük maçı final saatinde ayrı odada.
//
// Sezon durumu world_state'te ("duello_sezonu") saklanır: sunucu yeniden açılınca kaldığı yerden sürer. Açık maçlar
// (odalar) saklanmaz: yeniden açılışta saati geçmiş ama bitmemiş maçlar hemen yeniden davet edilir.

import (
	"encoding/json"
	"fmt"
	"math"
	"math/bits"
	"os"
	"strconv"
	"strings"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
	"mmo/internal/store"
)

const (
	worldKeyDuel   = "duello_sezonu"
	duelEventID    = "duello" // EventInvite / EventReply
	duelMinClient  = 7        // Düello Sezonu'nu bilen en eski istemci (0.65.0: maçta iksir)
	duelWarnBefore = 5 * time.Minute
)

// Sezonun aşamaları.
const (
	duelReg   = "kayit"
	duelRun   = "turnuva"
	duelDone  = "bitti"
	duelVoid  = "iptal" // yeterli kayıt yok
	duelClose = "kapali"
)

// duelMatch: kuradaki bir maç. A/B karakter numarası (0: boş). Done olunca Winner kazanan (0: ikisi de elendi).
type duelMatch struct {
	A, B   int64
	Slot   int    // 0: turun birinci saati, 1: ikinci saati
	Winner int64  `json:",omitempty"`
	Done   bool   `json:",omitempty"`
	Played bool   `json:",omitempty"` // gerçekten dövüşüldü (galibiyet ödülü)
	Note   string `json:",omitempty"`
	Warned bool   `json:",omitempty"`
}

type duelEntrant struct {
	CharID    int64
	AccountID int64
	Name      string
}

// duelSeason: bir haftanın turnuvası (world_state'te JSON).
type duelSeason struct {
	Week     string
	Phase    string
	Entrants []duelEntrant
	Rounds   [][]*duelMatch // Rounds[r][i]; r = 0 ilk tur, son tur final
	Times    [][2]int64     // tur başına iki saat (Unix ms)
	Third    *duelMatch     `json:",omitempty"`
	Podium   []int64        `json:",omitempty"` // 1., 2., 3. (0: yok)
	Rewarded bool           `json:",omitempty"`
	Last     []string       `json:",omitempty"` // geçen sezonun ilk üçü ("1. Ad")
}

// duelSaved: maça girenin maçtan önceki hâli (maç bitince geri yüklenir).
type duelSaved struct {
	x, z   float32
	hp, mp int32
	fx     effects
	cds    map[string]time.Time
	target uint32
}

// duelSide: açık maçın bir tarafı.
type duelSide struct {
	charID  int64
	p       *Player // arenadaysa
	arrived bool
	invited *Player // davet gönderilen oturum (yeniden bağlanınca yeniden gönderilir)
	dmg     int64
}

// duelLive: açık bir maç (arenada bir oda).
type duelLive struct {
	m        *duelMatch
	round    int // tur (0..); 3.lük maçında final turu
	third    bool
	inst     int32
	phase    string // bekleme | geri_sayim | dovus | sonuc
	phaseEnd time.Time
	side     [2]*duelSide
	result   string
}

type duelRuntime struct {
	s      *duelSeason
	live   []*duelLive
	ready  bool // setupDuel çağrıldı (ilk updateDuel'de)
	test   bool // DIYARLAR_DUELLO_TEST: hızlı sezon (kayıt ve turlar dakikalar içinde)
	testAt time.Time
	dv     *derived // maç değerleri (duelDerived, ilk istekte hesaplanır)
}

// ---------------- Takvim ----------------

func duelWeekStart(week string) time.Time {
	t, err := time.ParseInLocation("2006-01-02", week, istanbul)
	if err != nil {
		return time.Time{}
	}
	return t
}

func duelAt(week time.Time, wd time.Weekday, hm gamedata.DuelHM) time.Time {
	day := (int(wd) + 6) % 7
	return time.Date(week.Year(), week.Month(), week.Day()+day, hm.H, hm.M, 0, 0, istanbul)
}

// duelRegClose: sezonun kayıt kapanışı.
func (w *World) duelRegClose(s *duelSeason) time.Time {
	if w.duel.test {
		return w.duel.testAt
	}
	c := w.data.Duel
	return duelAt(duelWeekStart(s.Week), c.Kayit.BitisDay, c.Kayit.BitisTime)
}

// duelEveningSlots: aksamlar'daki bütün tur saatleri (akşam akşam).
func (w *World) duelCapacity() int {
	t := 0
	for _, a := range w.data.Duel.Aksamlar {
		t += len(a.Times)
	}
	if t+2 >= 30 {
		return 1 << 30
	}
	return 1 << (t + 2)
}

// duelRoundTimes: n tur için her turun iki saati. Son iki tur yarı final ve final günündedir; öncekiler akşamlara
// eşit dağıtılır (her akşam en fazla yazılan kadar tur, sırayla).
func (w *World) duelRoundTimes(week string, rounds int) [][2]int64 {
	c := w.data.Duel
	ws := duelWeekStart(week)
	out := make([][2]int64, 0, rounds)
	early := max(0, rounds-2)
	if w.duel.test {
		// Deneme: kayıt kapanınca her tur DIYARLAR_DUELLO_TEST_TUR_SN arayla, iki saat yarım aralıkla.
		gap := duelTestGap()
		for r := 0; r < rounds; r++ {
			a := w.duel.testAt.Add(time.Duration(r+1) * gap)
			out = append(out, [2]int64{a.UnixMilli(), a.Add(gap / 2).UnixMilli()})
		}
		return out
	}
	count := make([]int, len(c.Aksamlar))
	for k := 0; k < early; k++ {
		best := -1
		for i, a := range c.Aksamlar {
			if count[i] < len(a.Times) && (best < 0 || count[i] < count[best]) {
				best = i
			}
		}
		if best < 0 {
			break
		}
		count[best]++
	}
	for i, a := range c.Aksamlar {
		for k := 0; k < count[i]; k++ {
			t := a.Times[k]
			out = append(out, [2]int64{duelAt(ws, a.Weekday, t[0]).UnixMilli(), duelAt(ws, a.Weekday, t[1]).UnixMilli()})
		}
	}
	for _, f := range []gamedata.DuelFixed{c.YariFinal, c.Final} {
		if len(out) < rounds {
			out = append(out, [2]int64{duelAt(ws, f.Weekday, f.Times[0]).UnixMilli(), duelAt(ws, f.Weekday, f.Times[1]).UnixMilli()})
		}
	}
	if rounds == 1 { // yalnız final (deneme dışında olmaz: en az 4 kişi)
		out = out[len(out)-1:]
	}
	return out
}

func duelTestGap() time.Duration {
	sec := 300
	if v, err := strconv.Atoi(os.Getenv("DIYARLAR_DUELLO_TEST_TUR_SN")); err == nil && v >= 20 {
		sec = v
	}
	return time.Duration(sec) * time.Second
}

// ---------------- Kurulum, yükleme, kayıt ----------------

// setupDuel: açılışta (LoadWorldState'ten sonra) çağrılır. DIYARLAR_DUELLO_TEST=1 ile kayıt ilk oyuncu girdikten
// DIYARLAR_DUELLO_TEST_KAYIT_SN (varsayılan 120) saniye sonra kapanır, turlar DIYARLAR_DUELLO_TEST_TUR_SN arayla
// oynanır, seviye sınırı yoktur (deneme için).
func (w *World) setupDuel(now time.Time) {
	if w.data.Duel == nil {
		return
	}
	if os.Getenv("DIYARLAR_DUELLO_TEST") != "" {
		w.duel.test = true
		w.data.Duel.MinSeviye = 1
		w.data.Duel.Kayit.EnAzKisi = 2
		w.duel.s = nil
		w.log.Warn("DENEME: Düello Sezonu hızlı sezonda (kayıt ilk oyuncudan sonra kapanır, seviye sınırı yok)")
	}
	w.rollDuel(now)
}

func (w *World) loadDuel(kv map[string][]byte) {
	if v := kv[worldKeyDuel]; len(v) > 0 {
		s := &duelSeason{}
		if err := json.Unmarshal(v, s); err == nil {
			w.duel.s = s
		}
	}
}

func (w *World) saveDuel() {
	if w.duel.s == nil || w.duel.test {
		return
	}
	v, _ := json.Marshal(w.duel.s)
	w.saver.Market(&store.MarketOp{WorldState: []store.WorldKV{{Key: worldKeyDuel, Value: v}}})
}

// rollDuel: hafta değiştiyse yeni sezonu açar (önceki bitmediyse elindeki sonuçlarla kapatır).
func (w *World) rollDuel(now time.Time) {
	c := w.data.Duel
	if c == nil {
		return
	}
	week := PvPWeek(now)
	s := w.duel.s
	if s != nil && s.Week == week {
		return
	}
	var last []string
	if s != nil {
		if s.Phase == duelRun {
			w.finishDuelSeason(now) // hafta bitti, final oynanmadı: elindekilerle
		}
		last = w.duelPodiumNames(s)
		if len(last) == 0 {
			last = s.Last
		}
	}
	for _, l := range w.duel.live {
		w.closeDuelLive(l, now)
	}
	w.duel.live = nil
	ns := &duelSeason{Week: week, Phase: duelReg, Last: last}
	if !c.Acik {
		ns.Phase = duelClose
	} else if !w.duel.test && !now.Before(w.duelRegClose(ns)) {
		ns.Phase = duelClose // hafta ortasında açıldı, kayıt kaçtı: sonraki pazartesi
	}
	w.duel.s = ns
	w.saveDuel()
	if ns.Phase == duelReg && s != nil {
		w.duelAnnounce(fmt.Sprintf("%s kaydı açıldı! Menü → Etkinlikler → Düello Sezonu (en az %d. seviye). Kayıt %s kapanır.",
			c.Ad, c.MinSeviye, duelDayTime(w.duelRegClose(ns))))
	}
}

func (w *World) duelEntrant(charID int64) *duelEntrant {
	if w.duel.s == nil {
		return nil
	}
	for i := range w.duel.s.Entrants {
		if w.duel.s.Entrants[i].CharID == charID {
			return &w.duel.s.Entrants[i]
		}
	}
	return nil
}

func (w *World) duelName(charID int64) string {
	if e := w.duelEntrant(charID); e != nil {
		return e.Name
	}
	return ""
}

// duelRegisterCheck: oyuncu kayıt olabilir mi ("" ise olabilir).
func (w *World) duelRegisterCheck(p *Player) string {
	c := w.data.Duel
	s := w.duel.s
	switch {
	case c == nil || s == nil || s.Phase != duelReg:
		return "Şu an kayıt açık değil."
	case w.duelEntrant(p.char.ID) != nil:
		return "Bu sezona zaten kayıtlısın."
	case p.Level < c.MinSeviye:
		return fmt.Sprintf("Katılmak için en az %d. seviye olmalısın.", c.MinSeviye)
	case len(s.Entrants) >= w.duelCapacity():
		return "Bu sezonun kontenjanı doldu."
	case p.clientVer < duelMinClient:
		return "Katılmak için oyunu güncelle."
	}
	for _, e := range s.Entrants {
		if e.AccountID == p.char.AccountID {
			return e.Name + " karakterinle bu sezona kayıtlısın; hesap başına bir karakter katılır."
		}
	}
	return ""
}

func (w *World) handleDuelRegister(p *Player) {
	msg := w.duelRegisterCheck(p)
	if msg == "" {
		s := w.duel.s
		s.Entrants = append(s.Entrants, duelEntrant{CharID: p.char.ID, AccountID: p.char.AccountID, Name: p.Name})
		w.saveDuel()
		msg = fmt.Sprintf("Kaydın alındı. Kura %s çekilecek; maç saatin sohbette ve bu pencerede yazacak.",
			duelDayTime(w.duelRegClose(s)))
		w.log.Info("düello kaydı", "oyuncu", p.Name, "kayitli", len(s.Entrants))
	}
	w.sendDuelInfo(p, msg)
}

// ---------------- Kura ----------------

// drawDuel: kayıt kapandı: kura ve tur saatleri.
func (w *World) drawDuel(now time.Time) {
	s := w.duel.s
	c := w.data.Duel
	n := len(s.Entrants)
	if n < c.Kayit.EnAzKisi {
		s.Phase = duelVoid
		w.saveDuel()
		w.duelAnnounce(fmt.Sprintf("%s bu hafta yapılmayacak: yeterli kayıt yok (%d kişi, en az %d).", c.Ad, n, c.Kayit.EnAzKisi))
		return
	}
	rounds := bits.Len(uint(n - 1)) // ceil(log2 n)
	size := 1 << rounds
	ids := make([]int64, n)
	for i, e := range s.Entrants {
		ids[i] = e.CharID
	}
	w.rng.Shuffle(n, func(i, j int) { ids[i], ids[j] = ids[j], ids[i] })
	// İlk tur: size/2 maç; ilk n - size/2 maçın iki tarafı da dolu, kalanlarda tek oyuncu (tur atlar).
	real := n - size/2
	first := make([]*duelMatch, size/2)
	k := 0
	for i := range first {
		m := &duelMatch{Slot: i % 2, A: ids[k]}
		k++
		if i < real {
			m.B = ids[k]
			k++
		}
		first[i] = m
	}
	// Tur atlayanlar kuranın iki yarısına dağılsın diye maçların sırası karışık.
	w.rng.Shuffle(len(first), func(i, j int) { first[i], first[j] = first[j], first[i] })
	for i, m := range first {
		m.Slot = i % 2
	}
	s.Rounds = [][]*duelMatch{first}
	for r := 1; r < rounds; r++ {
		ms := make([]*duelMatch, size>>(r+1))
		for i := range ms {
			ms[i] = &duelMatch{Slot: i % 2}
		}
		s.Rounds = append(s.Rounds, ms)
	}
	s.Times = w.duelRoundTimes(s.Week, rounds)
	s.Phase = duelRun
	w.duelAnnounce(fmt.Sprintf("%s kurası çekildi: %d kahraman, %d tur. Final %s.", c.Ad, n, rounds,
		duelDayTime(time.UnixMilli(s.Times[rounds-1][0]))))
	w.log.Info("düello kurası", "katilimci", n, "tur", rounds)
	w.resolveDuelReady(now) // tur atlayanlar
	for _, m := range first {
		w.notifyDuelMatch(0, m, false)
	}
	w.saveDuel()
}

func (w *World) duelRoundName(r int, third bool) string {
	n := len(w.duel.s.Rounds)
	switch {
	case third:
		return "3.lük maçı"
	case r == n-1:
		return "Final"
	case r == n-2:
		return "Yarı final"
	}
	return fmt.Sprintf("%d. tur", r+1)
}

// duelFeedersDone: maçın iki tarafını besleyen önceki maçlar bitti mi (ilk turda hep evet).
func (s *duelSeason) feedersDone(r, i int) bool {
	if r == 0 {
		return true
	}
	return s.Rounds[r-1][2*i].Done && s.Rounds[r-1][2*i+1].Done
}

// resolveDuelReady: tarafları belli olmuş ama bir tarafı (ya da ikisi) boş maçları hemen bitirir (tur atlama),
// biten maçların kazananını sonraki tura yazar, yarı finaller bitince 3.lük maçını kurar.
func (w *World) resolveDuelReady(now time.Time) {
	s := w.duel.s
	for changed := true; changed; {
		changed = false
		for r, ms := range s.Rounds {
			for i, m := range ms {
				if m.Done || !s.feedersDone(r, i) || (m.A != 0 && m.B != 0) {
					continue
				}
				w.finishDuelMatch(r, false, m, m.A+m.B, false, "rakibi yok, tur atladı", now)
				changed = true
			}
		}
		if s.Third != nil && !s.Third.Done && (s.Third.A == 0 || s.Third.B == 0) {
			if s.Third.A == 0 && s.Third.B == 0 {
				s.Third.Done = true
				s.Third.Note = "3.lük maçına kimse kalmadı"
			} else {
				w.finishDuelMatch(len(s.Rounds)-1, true, s.Third, s.Third.A+s.Third.B, false, "rakibi yok, 3. oldu", now)
			}
			changed = true
		}
	}
	w.checkDuelEnd(now)
}

// finishDuelMatch: maçın sonucu. winner 0: ikisi de elendi (final ve 3.lükte rastgele biri kazanır).
func (w *World) finishDuelMatch(r int, third bool, m *duelMatch, winner int64, played bool, note string, now time.Time) {
	s := w.duel.s
	final := !third && r == len(s.Rounds)-1
	if winner == 0 && (final || third) && m.A != 0 && m.B != 0 {
		winner = m.A
		if w.rng.IntN(2) == 1 {
			winner = m.B
		}
		note = "ikisi de gelmedi, kura ile " + w.duelName(winner)
	}
	m.Done, m.Winner, m.Played, m.Note = true, winner, played, note
	c := w.data.Duel
	if played && winner != 0 {
		w.duelGive(winner, c.WinItems, c.Ad+" galibiyeti")
	}
	rn := w.duelRoundName(r, third)
	w.log.Info("düello maçı bitti", "tur", rn, "a", w.duelName(m.A), "b", w.duelName(m.B), "kazanan", w.duelName(winner), "not", note)
	if !third && !final {
		next := s.Rounds[r+1][r0(r, s, m)/2]
		if r0(r, s, m)%2 == 0 {
			next.A = winner
		} else {
			next.B = winner
		}
		// Yarı final bittiyse 3.lük maçı kurulur (ikisi de bitince).
		if r+1 == len(s.Rounds)-1 && s.Third == nil && s.Rounds[r][0].Done && s.Rounds[r][1].Done {
			s.Third = &duelMatch{A: w.duelLoser(s.Rounds[r][0]), B: w.duelLoser(s.Rounds[r][1]), Slot: 1}
		}
		if next.A != 0 && next.B != 0 && s.feedersDone(r+1, r0(r, s, m)/2) {
			w.notifyDuelMatch(r+1, next, false)
		}
		if s.Third != nil && s.Third.A != 0 && s.Third.B != 0 && !s.Third.Done {
			w.notifyDuelMatch(len(s.Rounds)-1, s.Third, true)
		}
	}
	w.saveDuel()
}

// r0: m'nin turundaki sırası.
func r0(r int, s *duelSeason, m *duelMatch) int {
	for i, x := range s.Rounds[r] {
		if x == m {
			return i
		}
	}
	return 0
}

// duelLoser: yarı finalin kaybeden tarafı (3.lük maçına). İkisi de gelmediyse ikisinden rastgele biri.
func (w *World) duelLoser(m *duelMatch) int64 {
	switch {
	case m.Winner == m.A:
		return m.B
	case m.Winner == m.B:
		return m.A
	case w.rng.IntN(2) == 0:
		return m.A
	}
	return m.B
}

// checkDuelEnd: final ve 3.lük bittiyse sezonu kapatır.
func (w *World) checkDuelEnd(now time.Time) {
	s := w.duel.s
	if s == nil || s.Phase != duelRun || len(s.Rounds) == 0 {
		return
	}
	fin := s.Rounds[len(s.Rounds)-1][0]
	semisDone := len(s.Rounds) < 2 || (s.Rounds[len(s.Rounds)-2][0].Done && s.Rounds[len(s.Rounds)-2][1].Done)
	if fin.Done && semisDone && (s.Third == nil || s.Third.Done) {
		w.finishDuelSeason(now)
	}
}

// finishDuelSeason: sıralama ve ödüller.
func (w *World) finishDuelSeason(now time.Time) {
	s := w.duel.s
	if s.Rewarded {
		return
	}
	c := w.data.Duel
	podium := make([]int64, 3)
	if n := len(s.Rounds); n > 0 {
		fin := s.Rounds[n-1][0]
		if fin.Done {
			podium[0] = fin.Winner
			if fin.Winner == fin.A {
				podium[1] = fin.B
			} else if fin.Winner == fin.B {
				podium[1] = fin.A
			}
		}
		if s.Third != nil && s.Third.Done {
			podium[2] = s.Third.Winner
		}
	}
	s.Podium, s.Phase, s.Rewarded = podium, duelDone, true
	var names []string
	for i, id := range podium {
		if id == 0 {
			continue
		}
		names = append(names, fmt.Sprintf("%d. %s", i+1, w.duelName(id)))
		if i < len(c.RankItems) {
			w.duelGive(id, c.RankItems[i], fmt.Sprintf("%s %d.lik ödülü", c.Ad, i+1))
		}
	}
	w.saveDuel()
	if len(names) > 0 {
		w.duelAnnounce(c.Ad + " bitti! " + strings.Join(names, ", ") + ". Tebrikler!")
	}
	w.log.Info("düello sezonu bitti", "ilk_uc", strings.Join(names, ", "))
}

func (w *World) duelPodiumNames(s *duelSeason) []string {
	var out []string
	for i, id := range s.Podium {
		if id != 0 {
			out = append(out, fmt.Sprintf("%d. %s", i+1, w.duelName(id)))
		}
	}
	return out
}

// duelGive: ödülü çantaya (çevrimiçiyse) ya da teslimat kutusuna (sonraki girişte) koyar.
func (w *World) duelGive(charID int64, items []gamedata.ItemCount, reason string) {
	if len(items) == 0 {
		return
	}
	if p := w.byChar[charID]; p != nil && w.players[p.ID] == p {
		w.giveOrDeliver(p, items, reason)
		w.saveAsync(p)
		return
	}
	op := &store.MarketOp{}
	for _, ic := range items {
		op.Deliveries = append(op.Deliveries, store.Delivery{CharacterID: charID, ItemID: ic.Item, Count: ic.Count, Reason: reason})
	}
	w.saver.Market(op)
}

// ---------------- Duyurular ----------------

func duelDayTime(t time.Time) string {
	days := []string{"Pazar", "Pazartesi", "Salı", "Çarşamba", "Perşembe", "Cuma", "Cumartesi"}
	l := t.In(istanbul)
	return days[l.Weekday()] + " " + l.Format("15:04")
}

// duelAnnounce: herkese etkinlik duyurusu (yeni istemcide kayan yazı + sarı [Duyuru] satırı).
func (w *World) duelAnnounce(text string) {
	msg := &pb.Envelope{Payload: &pb.Envelope_ChatMsg{ChatMsg: &pb.ChatMessage{Channel: pb.ChatChannel_CHAT_EVENT, Text: text}}}
	old := &pb.Envelope{Payload: &pb.Envelope_ChatMsg{ChatMsg: &pb.ChatMessage{Channel: pb.ChatChannel_CHAT_ANNOUNCE, Text: text}}}
	for _, op := range w.players {
		if op.conn == nil {
			continue
		}
		if op.clientVer >= duyuruMinClient {
			op.conn.Send(msg)
		} else {
			op.conn.Send(old)
		}
	}
}

func (w *World) duelMatchTime(r int, m *duelMatch) time.Time {
	t := w.duel.s.Times[r]
	return time.UnixMilli(t[m.Slot])
}

// notifyDuelMatch: maçın iki tarafı da belli olunca oyunculara saatini ve rakibini yazar.
func (w *World) notifyDuelMatch(r int, m *duelMatch, third bool) {
	if m.Done || m.A == 0 || m.B == 0 {
		return
	}
	when := duelDayTime(w.duelMatchTime(r, m))
	rn := w.duelRoundName(r, third)
	for _, pair := range [][2]int64{{m.A, m.B}, {m.B, m.A}} {
		if p := w.byChar[pair[0]]; p != nil && w.players[p.ID] == p {
			w.sendNews(p, fmt.Sprintf("%s: %s maçın %s, rakibin %s. Saatinde davet gelecek; gelmezsen elenirsin.",
				w.data.Duel.Ad, rn, when, w.duelName(pair[1])))
		}
	}
}

// duelLoginNote: girişte sıradaki maçını hatırlatır.
func (w *World) duelLoginNote(p *Player) {
	r, m, third := w.duelNextMatch(p.char.ID)
	if m == nil || m.A == 0 || m.B == 0 {
		return
	}
	opp := m.A
	if opp == p.char.ID {
		opp = m.B
	}
	w.sendNews(p, fmt.Sprintf("%s: %s maçın %s, rakibin %s.", w.data.Duel.Ad, w.duelRoundName(r, third),
		duelDayTime(w.duelMatchTime(r, m)), w.duelName(opp)))
}

// duelNextMatch: oyuncunun bitmemiş maçı (yoksa nil).
func (w *World) duelNextMatch(charID int64) (int, *duelMatch, bool) {
	s := w.duel.s
	if s == nil || s.Phase != duelRun {
		return 0, nil, false
	}
	for r, ms := range s.Rounds {
		for _, m := range ms {
			if !m.Done && (m.A == charID || m.B == charID) {
				return r, m, false
			}
		}
	}
	if t := s.Third; t != nil && !t.Done && (t.A == charID || t.B == charID) {
		return len(s.Rounds) - 1, t, true
	}
	return 0, nil, false
}

// ---------------- Her saniye ----------------

func (w *World) updateDuel(now time.Time) {
	if w.data.Duel == nil {
		return
	}
	if !w.duel.ready {
		w.duel.ready = true
		w.setupDuel(now)
	}
	if w.duel.test && w.duel.testAt.IsZero() {
		if len(w.players) == 0 {
			return
		}
		sec := 120
		if v, err := strconv.Atoi(os.Getenv("DIYARLAR_DUELLO_TEST_KAYIT_SN")); err == nil && v > 0 {
			sec = v
		}
		w.duel.testAt = now.Add(time.Duration(sec) * time.Second)
	}
	if !w.duel.test {
		w.rollDuel(now)
	}
	s := w.duel.s
	if s == nil {
		return
	}
	if s.Phase == duelReg && !now.Before(w.duelRegClose(s)) {
		w.drawDuel(now)
	}
	if s.Phase == duelRun {
		w.startDueMatches(now)
	}
	for i := 0; i < len(w.duel.live); i++ {
		if w.runDuelLive(w.duel.live[i], now) {
			w.duel.live = append(w.duel.live[:i], w.duel.live[i+1:]...)
			i--
		}
	}
	if s.Phase == duelRun {
		w.checkDuelEnd(now)
	}
}

// startDueMatches: saati gelmiş, tarafları belli maçları açar; 5 dk önce oyunculara hatırlatır.
func (w *World) startDueMatches(now time.Time) {
	s := w.duel.s
	each := func(r int, m *duelMatch, third bool) {
		if m.Done || m.A == 0 || m.B == 0 || w.duelLiveOf(m) != nil {
			return
		}
		if third {
			if !s.feedersDone(len(s.Rounds)-1, 0) { // yarı finaller
				return
			}
		} else if !s.feedersDone(r, r0(r, s, m)) {
			return
		}
		at := w.duelMatchTime(r, m)
		if !m.Warned && !now.Before(at.Add(-duelWarnBefore)) && now.Before(at) {
			m.Warned = true
			for _, id := range []int64{m.A, m.B} {
				if p := w.byChar[id]; p != nil && w.players[p.ID] == p {
					w.sendNews(p, fmt.Sprintf("%s: %s maçın %d dakika sonra (%s). Hazır ol!", w.data.Duel.Ad,
						w.duelRoundName(r, third), int(math.Ceil(at.Sub(now).Minutes())), at.In(istanbul).Format("15:04")))
				}
			}
		}
		if !now.Before(at) {
			w.openDuelLive(r, m, third, now)
		}
	}
	for r, ms := range s.Rounds {
		for _, m := range ms {
			each(r, m, false)
		}
	}
	if s.Third != nil {
		each(len(s.Rounds)-1, s.Third, true)
	}
}

func (w *World) duelLiveOf(m *duelMatch) *duelLive {
	for _, l := range w.duel.live {
		if l.m == m {
			return l
		}
	}
	return nil
}

// ---------------- Maç odası ----------------

func (w *World) openDuelLive(r int, m *duelMatch, third bool, now time.Time) {
	c := w.data.Duel
	h := c.Map
	w.nextInst++
	if w.nextInst <= 0 {
		w.nextInst = 1
	}
	l := &duelLive{m: m, round: r, third: third, inst: w.nextInst, phase: "bekleme",
		phaseEnd: now.Add(time.Duration(c.GirisSn) * time.Second),
		side:     [2]*duelSide{{charID: m.A}, {charID: m.B}}}
	w.grid.AddLayer(l.inst, h.OffX, 0, h.OffX+h.Size, h.Size)
	w.duel.live = append(w.duel.live, l)
	w.inviteDuel(l, now)
	w.log.Info("düello maçı açıldı", "tur", w.duelRoundName(r, third), "a", w.duelName(m.A), "b", w.duelName(m.B))
}

// inviteDuel: bekleme aşamasında arenaya gelmemiş, çevrimiçi taraflara davet (yeniden bağlanana yeniden).
func (w *World) inviteDuel(l *duelLive, now time.Time) {
	if l.phase != "bekleme" {
		return
	}
	c := w.data.Duel
	for i, sd := range l.side {
		p := w.byChar[sd.charID]
		if sd.arrived || p == nil || w.players[p.ID] != p || p.conn == nil || !p.ready || sd.invited == p {
			continue
		}
		sd.invited = p
		opp := w.duelName(l.side[1-i].charID)
		p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_EventInvite{EventInvite: &pb.EventInvite{
			EventId: duelEventID, Name: c.Ad + " · " + w.duelRoundName(l.round, l.third),
			Description: "Rakibin " + opp + ". Kabul edince Düello Arenası'na ışınlanırsın; maçta herkes aynı değerlerle ve aynı skill'lerle dövüşür.",
			MapName:     c.Map.Ad, AcceptUntilMs: l.phaseEnd.UnixMilli(), DurationMin: int32((c.MacSn + 59) / 60),
		}}})
		p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_ChatMsg{ChatMsg: &pb.ChatMessage{Channel: pb.ChatChannel_CHAT_EVENT,
			EventId: duelEventID, Text: fmt.Sprintf("%s maçın başladı! Rakibin %s. %s'e kadar arenaya gel, yoksa elenirsin.",
				w.duelRoundName(l.round, l.third), opp, l.phaseEnd.In(istanbul).Format("15:04:05"))}}})
	}
}

func (l *duelLive) sideOf(p *Player) *duelSide {
	for _, sd := range l.side {
		if sd.charID == p.char.ID {
			return sd
		}
	}
	return nil
}

// duelAccept: davete Kabul.
func (w *World) duelAccept(p *Player) {
	var l *duelLive
	for _, x := range w.duel.live {
		if x.sideOf(p) != nil {
			l = x
		}
	}
	switch {
	case l == nil || l.phase != "bekleme":
		w.sendSystem(p, "Şu an girebileceğin bir düello maçı yok.")
		return
	case p.duel != nil:
		return
	case p.Dead:
		w.sendSystem(p, "Ölüyken arenaya giremezsin; dirilip yeniden dene (davet süresi bitmeden).")
		return
	case p.event != nil:
		w.sendSystem(p, "Önce etkinlikten çık (Dönüş), sonra yeniden dene.")
		return
	}
	sd := l.sideOf(p)
	w.tradeOnRemove(p)
	now := time.Now()
	p.duelSaved = &duelSaved{x: p.X, z: p.Z, hp: p.HP, mp: p.MP, fx: p.fx, cds: p.cooldowns, target: p.target}
	p.fx = effects{}
	syncFx(&p.Entity, &p.fx, now)
	w.dismount(p, now)
	p.duel = l
	sd.p, sd.arrived = p, true
	w.setInst(&p.Entity, l.inst)
	x, z := w.duelStart(l, p)
	w.teleport(p, x, z)
	w.resetDuelFighter(p)
	w.sendNews(p, "Düello Arenası'na geldin. Rakibin gelince geri sayım başlar.")
	if l.side[0].arrived && l.side[1].arrived {
		w.duelCountdown(l, now)
	}
	w.sendDuelState(l)
}

// duelStart: oyuncunun başlangıç yeri (birinci taraf batıda, ikinci doğuda).
func (w *World) duelStart(l *duelLive, p *Player) (float32, float32) {
	c := w.data.Duel
	h := c.Map
	d := -c.Arena.Mesafe
	if l.side[1].charID == p.char.ID {
		d = c.Arena.Mesafe
	}
	return h.OffX + c.Arena.X + d, c.Arena.Z
}

// resetDuelFighter: turnuva değerleri, tam can/MP, boş bekleme süreleri.
func (w *World) resetDuelFighter(p *Player) {
	p.fx = effects{}
	syncFx(&p.Entity, &p.fx, time.Now())
	w.recalc(p)
	p.HP, p.MP = p.MaxHP, p.dv.MaxMP
	p.Dead = false
	p.cooldowns = map[string]time.Time{}
	p.gcdUntil = time.Time{}
	p.target = 0
	p.hpDirty, p.stateDirty, p.lookDirty = true, true, true
	p.pvpFight = pvpFight{}
	ik := w.data.Duel.Iksir
	p.duelPots = [2]int32{ik.CanAdet, ik.ManaAdet}
	p.potionUntil = time.Time{}
}

func (w *World) duelCountdown(l *duelLive, now time.Time) {
	c := w.data.Duel
	l.phase = "geri_sayim"
	l.phaseEnd = now.Add(time.Duration(c.HazirlikSn) * time.Second)
	for _, sd := range l.side {
		if p := sd.p; p != nil {
			x, z := w.duelStart(l, p)
			w.teleport(p, x, z)
			w.resetDuelFighter(p)
			ox, oz := w.duelStart(l, w.duelOpp(l, sd).p)
			p.Yaw = yawDeg(ox-x, oz-z)
			p.dirty = true
		}
	}
}

func (w *World) duelOpp(l *duelLive, sd *duelSide) *duelSide {
	if l.side[0] == sd {
		return l.side[1]
	}
	return l.side[0]
}

// runDuelLive: aşamaları ilerletir; oda kapandıysa true.
func (w *World) runDuelLive(l *duelLive, now time.Time) bool {
	c := w.data.Duel
	switch l.phase {
	case "bekleme":
		w.inviteDuel(l, now)
		if now.Before(l.phaseEnd) {
			return false
		}
		a, b := l.side[0].arrived, l.side[1].arrived
		switch {
		case a && b:
			w.duelCountdown(l, now) // (kabulde başlar; güvenlik)
		case a || b:
			win := l.side[0]
			if b {
				win = l.side[1]
			}
			w.endDuel(l, win, false, w.duelName(w.duelOpp(l, win).charID)+" gelmedi", now)
		default:
			w.endDuel(l, nil, false, "ikisi de gelmedi", now)
		}
		w.sendDuelState(l)
	case "geri_sayim":
		if !now.Before(l.phaseEnd) {
			l.phase = "dovus"
			l.phaseEnd = now.Add(time.Duration(c.MacSn) * time.Second)
			for _, sd := range l.side {
				if sd.p != nil {
					w.sendNews(sd.p, "Dövüş başladı!")
				}
			}
			w.sendDuelState(l)
		}
	case "dovus":
		if !now.Before(l.phaseEnd) {
			w.duelTimeUp(l, now)
			w.sendDuelState(l)
		}
	case "sonuc":
		if !now.Before(l.phaseEnd) {
			w.closeDuelLive(l, now)
			return true
		}
	}
	return false
}

// duelTimeUp: süre doldu: canı yüzde olarak çok kalan; eşitse çok hasar veren; o da eşitse rastgele.
func (w *World) duelTimeUp(l *duelLive, now time.Time) {
	pct := func(sd *duelSide) float64 {
		if sd.p == nil || sd.p.MaxHP <= 0 {
			return 0
		}
		return float64(sd.p.HP) / float64(sd.p.MaxHP)
	}
	a, b := l.side[0], l.side[1]
	pa, pb2 := pct(a), pct(b)
	var win *duelSide
	why := "süre doldu, canı daha çok kalan kazandı"
	switch {
	case math.Abs(pa-pb2) > 1e-9:
		win = a
		if pb2 > pa {
			win = b
		}
	case a.dmg != b.dmg:
		win = a
		if b.dmg > a.dmg {
			win = b
		}
		why = "süre doldu, can eşit; daha çok hasar veren kazandı"
	default:
		win = l.side[w.rng.IntN(2)]
		why = "süre doldu, her şey eşit; kura ile"
	}
	w.endDuel(l, win, true, why, now)
}

// endDuel: maçın sonucu yazılır, sonuç aşamasına geçilir (sonuc_sn sonra oda kapanır).
func (w *World) endDuel(l *duelLive, win *duelSide, played bool, why string, now time.Time) {
	if l.phase == "sonuc" {
		return
	}
	var id int64
	if win != nil {
		id = win.charID
	}
	l.phase = "sonuc"
	l.phaseEnd = now.Add(time.Duration(w.data.Duel.SonucSn) * time.Second)
	switch {
	case id != 0:
		l.result = w.duelName(id) + " kazandı (" + why + ")"
	default:
		l.result = "Kazanan yok (" + why + ")"
	}
	w.finishDuelMatch(l.round, l.third, l.m, id, played, why, now)
	if l.m.Winner != id { // final/3.lük kurası
		l.result = w.duelName(l.m.Winner) + " kazandı (" + l.m.Note + ")"
	}
	for _, sd := range l.side {
		if p := sd.p; p != nil {
			p.target = 0
			w.sendNews(p, w.data.Duel.Ad+": "+l.result)
		}
	}
	w.resolveDuelReady(now)
}

// closeDuelLive: odadakileri geldikleri yere, maçtan önceki hâlleriyle döndürür; odayı kapatır.
func (w *World) closeDuelLive(l *duelLive, now time.Time) {
	for _, sd := range l.side {
		if p := sd.p; p != nil && p.duel == l {
			w.leaveDuel(p, now)
		}
	}
	for _, p := range w.players { // güvenlik
		if p.inst == l.inst {
			w.setInst(&p.Entity, 0)
		}
	}
	w.grid.RemoveLayer(l.inst)
}

// leaveDuel: oyuncuyu maçtan çıkarır ve maçtan önceki hâline döndürür.
func (w *World) leaveDuel(p *Player, now time.Time) {
	l := p.duel
	s := p.duelSaved
	p.duel, p.duelSaved = nil, nil
	if l != nil {
		if sd := l.sideOf(p); sd != nil {
			sd.p = nil
		}
	}
	if s == nil {
		return
	}
	p.fx = s.fx
	p.fx.expire(now)
	syncFx(&p.Entity, &p.fx, now)
	p.cooldowns = s.cds
	if p.cooldowns == nil {
		p.cooldowns = map[string]time.Time{}
	}
	p.Dead = false
	w.recalc(p)
	p.HP, p.MP = min(max(1, s.hp), p.MaxHP), min(s.mp, p.dv.MaxMP)
	p.target = 0
	p.pvpFight = pvpFight{}
	p.hpDirty, p.stateDirty, p.lookDirty = true, true, true
	w.setInst(&p.Entity, 0)
	if w.players[p.ID] == p {
		x, z := w.unstuck(s.x, s.z)
		w.teleport(p, x, z)
		if p.conn != nil {
			p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_DuelState{DuelState: &pb.DuelState{Active: false}}})
		}
	} else {
		p.X, p.Z = s.x, s.z
	}
}

// duelOnRemove: oyundan tamamen çıkan (bağlantı süresi doldu) oyuncu maçtaysa maçı bırakmış sayılır ve
// kaydedilmeden önce maçtan önceki hâline döner.
func (w *World) duelOnRemove(p *Player) {
	l := p.duel
	if l == nil {
		return
	}
	now := time.Now()
	sd := l.sideOf(p)
	switch l.phase {
	case "bekleme", "geri_sayim", "dovus":
		opp := w.duelOpp(l, sd)
		if opp.arrived && opp.p != nil {
			w.endDuel(l, opp, l.phase == "dovus", w.duelName(sd.charID)+" maçı bıraktı", now)
		} else {
			sd.arrived = false // bekleme süresi dolunca gelmemiş sayılır
		}
		w.sendDuelState(l)
	}
	w.leaveDuel(p, now)
}

// duelKO: maçtaki oyuncunun canı bitti (damagePlayer). Ölüm cezası ve PvP puanı yok.
func (w *World) duelKO(p *Player) {
	l := p.duel
	p.Dead = true
	p.Moving = false
	p.dirty, p.hpDirty, p.stateDirty = true, true, true
	p.target = 0
	if l == nil || l.phase != "dovus" {
		return
	}
	w.endDuel(l, w.duelOpp(l, l.sideOf(p)), true, w.duelName(p.char.ID)+" yenildi", time.Now())
	w.sendDuelState(l)
}

// duelHit: maçta verilen hasarı sayar (süre dolunca eşitlikte kullanılır).
func (w *World) duelHit(att *Player, amount int32) {
	if l := att.duel; l != nil && l.phase == "dovus" {
		if sd := l.sideOf(att); sd != nil {
			sd.dmg += int64(amount)
		}
	}
}

// duelFighting: iki oyuncu aynı maçta ve dövüş aşamasında mı (canHurtPlayer).
func duelFighting(a, b *Player) bool {
	return a.duel != nil && a.duel == b.duel && a.duel.phase == "dovus"
}

// duelAllows: maçtaki oyuncu yalnız arenanın dairesinde yürür.
func (w *World) duelAllows(p *Player, nx, nz float32) bool {
	if p.duel == nil {
		return true
	}
	c := w.data.Duel
	cx, cz := c.Map.OffX+c.Arena.X, c.Arena.Z
	if within(nx, nz, cx, cz, c.Arena.Yaricap) {
		return true
	}
	return !within(p.X, p.Z, cx, cz, c.Arena.Yaricap) // dışarıda kalmışsa her yöne
}

// ---------------- İstemciye ----------------

func (w *World) sendDuelState(l *duelLive) {
	skills := w.data.Duel.Skiller
	for i, sd := range l.side {
		p := sd.p
		if p == nil || p.conn == nil || p.duel != l {
			continue
		}
		opp := l.side[1-i]
		st := &pb.DuelState{Active: true, Phase: l.phase, PhaseEndsMs: l.phaseEnd.UnixMilli(),
			Opponent: w.duelName(opp.charID), RoundName: w.duelRoundName(l.round, l.third), Skills: skills,
			HpPotions: p.duelPots[0], MpPotions: p.duelPots[1], HpPotion: w.data.Duel.Iksir.Can, MpPotion: w.data.Duel.Iksir.Mana}
		if opp.p != nil {
			st.OpponentId = opp.p.ID
		}
		switch l.phase {
		case "bekleme":
			st.Text = "Rakibin bekleniyor"
		case "geri_sayim":
			st.Text = "Hazırlan!"
		case "dovus":
			st.Text = "Dövüş!"
		case "sonuc":
			st.Text = l.result
		}
		p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_DuelState{DuelState: st}})
	}
}

func (w *World) handleDuelInfo(p *Player) { w.sendDuelInfo(p, "") }

func (w *World) duelMatchPB(r int, m *duelMatch, third bool) *pb.DuelMatchInfo {
	mi := &pb.DuelMatchInfo{Round: int32(r + 1), RoundName: w.duelRoundName(r, third), A: w.duelName(m.A), B: w.duelName(m.B),
		TimeMs: w.duelMatchTime(r, m).UnixMilli(), Note: m.Note}
	if m.Done {
		mi.Winner = w.duelName(m.Winner)
		if m.Winner == 0 {
			mi.Winner = "-"
		}
	}
	return mi
}

func (w *World) sendDuelInfo(p *Player, msg string) {
	if p.conn == nil {
		return
	}
	c := w.data.Duel
	info := &pb.DuelInfo{Message: msg}
	if c == nil {
		info.Name, info.Phase, info.PhaseText = "Düello Sezonu", duelClose, "Düello Sezonu kapalı."
		p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_DuelInfo{DuelInfo: info}})
		return
	}
	s := w.duel.s
	info.Name, info.MinLevel = c.Ad, c.MinSeviye
	info.Rules = w.duelRules()
	if s == nil {
		info.Phase, info.PhaseText = duelClose, "Sezon henüz başlamadı."
		p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_DuelInfo{DuelInfo: info}})
		return
	}
	next := duelWeekStart(s.Week).AddDate(0, 0, 7)
	info.Phase, info.Entrants, info.NextSeasonMs = s.Phase, int32(len(s.Entrants)), next.UnixMilli()
	info.Registered = w.duelEntrant(p.char.ID) != nil
	info.CanRegister = w.duelRegisterCheck(p) == ""
	info.RegCloseMs = w.duelRegClose(s).UnixMilli()
	switch s.Phase {
	case duelReg:
		info.PhaseText = fmt.Sprintf("Kayıt açık: %s kapanır. Kayıtlı %d kişi.", duelDayTime(w.duelRegClose(s)), len(s.Entrants))
	case duelRun:
		info.PhaseText = fmt.Sprintf("Turnuva sürüyor: %d kişi, %d tur. Final %s.", len(s.Entrants), len(s.Rounds),
			duelDayTime(time.UnixMilli(s.Times[len(s.Times)-1][0])))
	case duelDone:
		info.PhaseText = "Bu haftanın sezonu bitti. Yeni sezonun kaydı " + duelDayTime(next) + " açılır."
	case duelVoid:
		info.PhaseText = "Bu hafta yeterli kayıt olmadığı için sezon yapılmadı. Yeni kayıt " + duelDayTime(next) + " açılır."
	default:
		info.PhaseText = "Bu haftanın kaydı kaçtı. Yeni sezonun kaydı " + duelDayTime(next) + " açılır."
	}
	if s.Phase == duelRun || s.Phase == duelDone {
		cur := -1 // oyunda olan tur: bitmemiş maçı olan ilk tur
		for r, ms := range s.Rounds {
			for _, m := range ms {
				if m.A == p.char.ID || m.B == p.char.ID {
					info.MyMatches = append(info.MyMatches, w.duelMatchPB(r, m, false))
				}
				if cur < 0 && !m.Done {
					cur = r
				}
			}
		}
		if t := s.Third; t != nil && (t.A == p.char.ID || t.B == p.char.ID) {
			info.MyMatches = append(info.MyMatches, w.duelMatchPB(len(s.Rounds)-1, t, true))
		}
		if cur < 0 {
			cur = len(s.Rounds) - 1
		}
		for _, m := range s.Rounds[cur] {
			if len(info.RoundMatches) >= 30 {
				break
			}
			if m.A != 0 || m.B != 0 {
				info.RoundMatches = append(info.RoundMatches, w.duelMatchPB(cur, m, false))
			}
		}
		if cur == len(s.Rounds)-1 && s.Third != nil {
			info.RoundMatches = append(info.RoundMatches, w.duelMatchPB(cur, s.Third, true))
		}
	}
	info.Podium = w.duelPodiumNames(s)
	if len(info.Podium) == 0 {
		info.Podium = s.Last
	}
	p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_DuelInfo{DuelInfo: info}})
}

func (w *World) duelRules() string {
	c := w.data.Duel
	desc := func(items []gamedata.ItemCount) string { return describeReward(w.data, 0, items) }
	rank := []string{}
	for i, it := range c.RankItems {
		rank = append(rank, fmt.Sprintf("%d. %s", i+1, desc(it)))
	}
	pots := ""
	if ik := c.Iksir; ik.CanAdet > 0 || ik.ManaAdet > 0 {
		pots = fmt.Sprintf(" Maçta herkese %s verilir.", desc([]gamedata.ItemCount{{Item: ik.Can, Count: int(ik.CanAdet)}, {Item: ik.Mana, Count: int(ik.ManaAdet)}}))
	}
	// Her satır "Başlık: metin": istemci başlıkları ayrı sütunda gösterir (UiKit.Kurallar).
	return fmt.Sprintf("Turnuva: haftalık 1'e 1 eleme. En az %d. seviye.\n"+
		"Eşitlik: herkes %d. seviyede, aynı değerlerle ve aynı 6 skill'le dövüşür. Kendi puanların, ekipmanın, buff'ların "+
		"ve çantandaki iksirler kullanılmaz.%s\n"+
		"Saat: maç saatini sistem verir, saatinde gelmeyen elenir.\n"+
		"Süre: en fazla %d dakika. Süre dolarsa canı yüzde olarak çok kalan kazanır.\n"+
		"Galibiyet: %s.\n"+
		"Sezon sonu: %s.",
		c.MinSeviye, c.Degerler.Seviye, pots, (c.MacSn+59)/60, desc(c.WinItems), strings.Join(rank, ", "))
}
