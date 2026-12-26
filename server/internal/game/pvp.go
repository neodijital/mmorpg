package game

import (
	"fmt"
	"math"
	"sort"
	"strings"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
	"mmo/internal/store"
)

// Irklar arası PvP (kurgu 16, Yavuz kararı 16.12.2026; değerler genel.yaml → pvp).
// Şehir ve bütün bölgeler güvenlidir. Öbür ırka yalnız haritalar.yaml'da "pvp: true" yazan haritada,
// iki taraf da en az pvp.min_seviye iken saldırılır. Aynı ırk orada da birbirine saldıramaz.
// Öldüren puan alır, ölen puan kaybeder; ölüm XP/Gold/eşya kaybettirmez; ölen ırkının kampında
// korumalı doğar. Haftalık sıralama pazartesi sıfırlanır, toplam puan harcamak için ayrıca saklanır.
// Belgede henüz değeri olmayanlar kodda yok: PvP tüccarı, haftanın ilk 10'unun ödülü ve unvanı,
// Sınır Savaşı (War Camp Area, bayraklar) ve hangi haritanın PvP haritası olacağı.

// PvPProgress, karakterin PvP puanı (Progress içinde JSON olarak saklanır).
type PvPProgress struct {
	Week       string `json:"hafta"`      // WeekPoints'in ait olduğu hafta (pazartesi, YYYY-AA-GG)
	WeekPoints int64  `json:"hafta_puan"` // bu haftanın puanı (sıralama)
	Total      int64  `json:"toplam"`     // harcanabilir toplam puan
}

type pvpRankEntry struct {
	charID  int64
	name    string
	class   pb.CharacterClass
	faction pb.Faction
	level   int32
	points  int64
}

// pvpWeek, now'ın haftası: Türkiye saatiyle o haftanın pazartesi günü.
func PvPWeek(now time.Time) string {
	t := now.In(istanbul)
	back := (int(t.Weekday()) + 6) % 7 // pazartesi 0, pazar 6
	return t.AddDate(0, 0, -back).Format("2006-01-02")
}

// LoadPvPRanking, açılışta bu haftanın PvP puanlarını yükler (Run'dan önce).
func (w *World) LoadPvPRanking(week string, entries []store.PvPEntry) {
	w.pvpRankWeek = week
	for _, e := range entries {
		w.pvpRank[e.CharID] = &pvpRankEntry{charID: e.CharID, name: e.Name, class: pb.CharacterClass(e.Class),
			faction: pb.Faction(e.Faction), level: e.Level, points: e.Points}
	}
}

// pvpOf, oyuncunun bu haftaya getirilmiş PvP puanı (hafta değiştiyse haftalık puan sıfırlanır).
func (w *World) pvpOf(p *Player, now time.Time) *PvPProgress {
	if p.progress == nil {
		p.progress = &Progress{}
	}
	pv := p.progress.PvP
	if pv == nil {
		pv = &PvPProgress{}
		p.progress.PvP = pv
	}
	if wk := PvPWeek(now); pv.Week != wk {
		pv.Week, pv.WeekPoints = wk, 0
	}
	return pv
}

// rankFor, sıralamayı bu haftaya getirir ve oyuncunun satırını günceller (puanı yoksa siler).
func (w *World) rankFor(p *Player, pv *PvPProgress, now time.Time) {
	w.rollPvPWeek(now)
	if p.char == nil {
		return
	}
	if pv.WeekPoints <= 0 {
		delete(w.pvpRank, p.char.ID)
		return
	}
	w.pvpRank[p.char.ID] = &pvpRankEntry{charID: p.char.ID, name: p.Name, class: p.Class, faction: p.Faction,
		level: p.Level, points: pv.WeekPoints}
}

// pvpMap, (x, z)'deki harita PvP haritasıysa onu döner.
func (w *World) pvpMap(x, z float32) *gamedata.Harita {
	if h := w.data.MapAt(x, z); h != nil && h.PvP {
		return h
	}
	return nil
}

// canHurtPlayer: a, b'ye saldırabilir mi (ikisi de aynı PvP haritasında, ayrı ırktan, yeterli seviyede;
// b ölü, görünmez, doğma korumasında ya da haritayı yüklüyor değil).
func (w *World) canHurtPlayer(a, b *Player, now time.Time) bool {
	if a == nil || b == nil || a == b || a.Dead || b.Dead {
		return false
	}
	if a.duel != nil || b.duel != nil { // Düello Sezonu: yalnız aynı maçın rakibine, dövüş aşamasında (ırk fark etmez)
		return duelFighting(a, b)
	}
	if a.castle != nil || b.castle != nil { // Kale Savaşı: dostluk klana bağlı, ırk fark etmez (castle_war.go)
		return castleFight(a, b) && !b.loading(now) && !b.fx.has(gamedata.FxInvisible, now)
	}
	if a.Faction == pb.Faction_FACTION_NONE || b.Faction == pb.Faction_FACTION_NONE || a.Faction == b.Faction || a.inst != b.inst {
		return false
	}
	h := w.pvpMap(a.X, a.Z)
	if h == nil || !h.Contains(b.X, b.Z) {
		return false
	}
	min := w.data.Genel.PvP.MinSeviye
	if a.Level < min || b.Level < min {
		return false
	}
	return !now.Before(b.pvpSafeUntil) && !b.loading(now) && !b.fx.has(gamedata.FxInvisible, now)
}

// pvpDamage, oyuncunun oyuncuya vuruşu. Ölürse ölüm PvP sayılır (killPlayer → pvpDeath).
func (w *World) pvpDamage(att, v *Player, amount int32, now time.Time) {
	f := &v.pvpFight
	if f.start.IsZero() || now.Sub(f.last) >= w.combatOut() { // yeni dövüş
		*f = pvpFight{start: now, by: map[string]int32{}}
	}
	f.last = now
	f.hits++
	f.raw += int64(amount)
	hp := v.HP
	f.hpBefore = hp
	f.by[att.Name] += amount
	v.pvpKiller = att
	w.duelHit(att, amount)
	w.damagePlayer(v, amount, now) // ölürse killPlayer → pvpDeath ölüm logunu yazar
	v.pvpKiller = nil
	att.ozelDolum(hp-v.HP, v.Dead)
	if !v.Dead {
		f.lost += int64(hp - v.HP)
	}
	att.lastCombat = now
}

// pvpFight: oyuncunun içinde olduğu PvP dövüşünün özeti (dövüş dışı süre geçince sıfırlanır). Ölünce sunucu
// loguna "PvP ölüm" satırı olarak yazılır: kim kimi öldürdü, dövüş kaç saniye sürdü, toplam hasar.
type pvpFight struct {
	start, last time.Time
	hits        int
	hpBefore    int32            // son vuruştan önceki can (öldüren vuruşun candan götürdüğü)
	raw         int64            // vuruşların toplamı (kalkan emmeden önce)
	lost        int64            // candan giden (kalkan emdikten sonra; öldüren vuruş hariç, logda eklenir)
	healed      int64            // dövüş sırasında aldığı iyileştirme (iksir dahil)
	by          map[string]int32 // vuran → vuruşlarının toplamı
}

// logPvPDeath: killPlayer'dan, PvP ölümünde. Süre ilk vuruştan öldüren vuruşa kadardır (v.HP 0, öldüren vuruş dahil hasar pvpDamage'da sayıldı).
func (w *World) logPvPDeath(killer, v *Player, lastHP int32) {
	f := &v.pvpFight
	if f.start.IsZero() {
		return
	}
	f.lost += int64(lastHP)
	var by []string
	for n, d := range f.by {
		by = append(by, fmt.Sprintf("%s:%d", n, d))
	}
	sort.Strings(by)
	w.log.Info("PvP ölüm",
		"olduren", killer.Name, "olduren_sinif", w.data.Classes[killer.Class].Kod, "olduren_seviye", killer.Level,
		"olduren_can", fmt.Sprintf("%d/%d", killer.HP, killer.MaxHP), "olduren_bot", killer.bot != nil,
		"olen", v.Name, "olen_sinif", w.data.Classes[v.Class].Kod, "olen_seviye", v.Level, "olen_azami_can", v.MaxHP,
		"olen_bot", v.bot != nil,
		"sure_sn", fmt.Sprintf("%.1f", f.last.Sub(f.start).Seconds()), "vurus", f.hits,
		"toplam_hasar", f.raw, "candan_giden", f.lost, "iyilestirme", f.healed, "vuranlar", strings.Join(by, " "))
	*f = pvpFight{}
}

// pvpHealed: PvP dövüşündeki oyuncunun aldığı iyileştirme (ölüm logu için).
func (w *World) pvpHealed(t *Player, amount int32, now time.Time) {
	if f := &t.pvpFight; !f.start.IsZero() && now.Sub(f.last) < w.combatOut() && amount > 0 {
		f.healed += int64(amount)
	}
}

// pvpKillPoints, öldürenin alacağı puan (seviye farkına göre).
func pvpKillPoints(c gamedata.PvPKurali, killerLv, victimLv int32) int64 {
	pts := float64(c.OldurmePuani)
	switch d := victimLv - killerLv; {
	case d < -c.SeviyeFarki:
		pts *= c.DusukCarpan
	case d > c.SeviyeFarki:
		pts *= c.YuksekCarpan
	}
	return int64(math.Round(pts))
}

// pvpDeath, killPlayer'dan: PvP ölümünde puanları dağıtır (XP/Gold kaybı yoktur).
func (w *World) pvpDeath(killer, v *Player, now time.Time) {
	if v.castle != nil {
		w.castleDeath(killer, v)
		return
	}
	c := w.data.Genel.PvP
	w.killFeed(killer, v)
	// Sohbete "seni yendi / yendin / puan" satırı yazılmaz (Yavuz isteği 17.12.2026): herkes öldürme satırını
	// (killFeed) görür, puan PvP penceresinde.
	if killer.bot != nil || v.bot != nil {
		// Test botu (testbots.go): puan verilmez, alınmaz; sıralamaya girmez.
		return
	}

	// Ölen puan kaybeder (haftalık ve toplam; 0'ın altına düşmez).
	vp := w.pvpOf(v, now)
	lost := min(c.OlumPuani, vp.WeekPoints)
	vp.WeekPoints -= lost
	vp.Total = max(0, vp.Total-c.OlumPuani)
	w.rankFor(v, vp, now)
	v.stateDirty = true

	// Öldüren: aynı hedefi pencere içinde sınırdan fazla öldürmek puan vermez.
	var pts int64
	if v.char != nil {
		if killer.pvpKills == nil {
			killer.pvpKills = make(map[int64][]time.Time)
		}
		win := time.Duration(c.AyniHedefPencereDk * float64(time.Minute))
		log := killer.pvpKills[v.char.ID][:0:0]
		for _, t := range killer.pvpKills[v.char.ID] {
			if now.Sub(t) < win {
				log = append(log, t)
			}
		}
		if c.AyniHedefSinir <= 0 || len(log) < c.AyniHedefSinir {
			pts = pvpKillPoints(c, killer.Level, v.Level)
			log = append(log, now)
		}
		killer.pvpKills[v.char.ID] = log
	}
	kp := w.pvpOf(killer, now)
	kp.WeekPoints += pts
	kp.Total += pts
	w.rankFor(killer, kp, now)
	killer.stateDirty = true

}

// killFeed: PvP haritasındaki herkesin sohbetine "kim kimi yendi" satırı (CHAT_KILL). Ölen haritanın içindeyse
// o haritadakilere gider; harita bulunamazsa (sınırda) yalnız ikisine.
func (w *World) killFeed(killer, v *Player) {
	text := fmt.Sprintf("%s, %s'i yendi.", killer.Name, v.Name)
	msg := &pb.Envelope{Payload: &pb.Envelope_ChatMsg{ChatMsg: &pb.ChatMessage{
		Channel: pb.ChatChannel_CHAT_KILL, FromName: "PvP", Text: text,
		Kill: &pb.KillInfo{
			Killer: killer.Name, KillerFaction: killer.Faction, KillerLevel: killer.Level,
			Victim: v.Name, VictimFaction: v.Faction, VictimLevel: v.Level,
		}}}}
	h := w.pvpMap(v.X, v.Z)
	if h != nil {
		k := msg.GetChatMsg().Kill
		k.X, k.Z, k.HasPos = int32(v.X-h.OffX), int32(v.Z), true
	}
	for _, op := range w.players {
		if op.conn == nil {
			continue
		}
		if op == killer || op == v || (h != nil && h.Contains(op.X, op.Z) && op.inst == v.inst) {
			op.conn.Send(msg)
		}
	}
}

// pvpRevive: PvP haritasında ölen ırkının kampında, korumalı doğar. Harita PvP değilse false.
func (w *World) pvpRevive(p *Player, now time.Time) bool {
	h := w.pvpMap(p.X, p.Z)
	if h == nil {
		return false
	}
	x, z := h.Camp(int32(p.Faction))
	w.teleport(p, x+float32(w.rng.Float64()*4-2), z+float32(w.rng.Float64()*4-2))
	p.pvpSafeUntil = now.Add(time.Duration(w.data.Genel.PvP.DogmaKorumasiSn * float64(time.Second)))
	return true
}

// handlePvpRanking: haftanın ilk 10'u ve oyuncunun kendi puanı.
func (w *World) handlePvpRanking(p *Player, seq uint32) {
	if p.conn != nil {
		p.conn.Send(&pb.Envelope{Seq: seq, Payload: &pb.Envelope_PvpRankingResp{PvpRankingResp: w.pvpRanking(p)}})
	}
}

// isPvPCommand: sohbete yazılan sıralama komutu (/pvp).
func isPvPCommand(text string) bool { return strings.EqualFold(strings.TrimSpace(text), "/pvp") }

// pvpRankingChat: /pvp → sıralama ve puanım sohbette (istemcide henüz pencere yok).
func (w *World) pvpRankingChat(p *Player) {
	r := w.pvpRanking(p)
	var b strings.Builder
	fmt.Fprintf(&b, "PvP sıralaması (%s haftası):", r.Week)
	if len(r.Top) == 0 {
		b.WriteString(" bu hafta henüz puan yok.")
	}
	for _, e := range r.Top {
		fmt.Fprintf(&b, "\n%d. %s (%d. sv) %d puan", e.Rank, e.Name, e.Level, e.Points)
	}
	fmt.Fprintf(&b, "\nBu hafta: %d puan", r.MyWeek)
	if r.MyRank > 0 {
		fmt.Fprintf(&b, " (%d. sıra)", r.MyRank)
	}
	fmt.Fprintf(&b, ". Toplam (harcanabilir): %d.", r.MyTotal)
	w.sendSystem(p, b.String())
}

func (w *World) pvpRanking(p *Player) *pb.PvpRankingResponse {
	now := time.Now()
	pv := w.pvpOf(p, now)
	w.rankFor(p, pv, now)
	list := make([]*pvpRankEntry, 0, len(w.pvpRank))
	for _, e := range w.pvpRank {
		list = append(list, e)
	}
	sort.Slice(list, func(i, j int) bool {
		if list[i].points != list[j].points {
			return list[i].points > list[j].points
		}
		return list[i].name < list[j].name
	})
	resp := &pb.PvpRankingResponse{Week: w.pvpRankWeek, MyWeek: pv.WeekPoints, MyTotal: pv.Total}
	for _, m := range w.data.Genel.PvP.Tuccar {
		resp.Shop = append(resp.Shop, &pb.PvpShopItem{ItemId: m.Esya, Price: m.Puan})
	}
	for i, e := range list {
		if i < 10 {
			resp.Top = append(resp.Top, &pb.PvpRankEntry{Rank: int32(i + 1), Name: e.name, Class: e.class,
				Faction: e.faction, Level: e.level, Points: e.points})
		}
		if p.char != nil && e.charID == p.char.ID {
			resp.MyRank = int32(i + 1)
		}
	}
	return resp
}

// pvpGateBlocked: PvP haritasına giden geçitte seviye yetmiyorsa uyarır ve true döner.
func (w *World) pvpGateBlocked(p *Player, to *gamedata.Harita) bool {
	if !to.PvP || p.Level >= w.data.Genel.PvP.MinSeviye {
		return false
	}
	if time.Since(p.lastGateWarn) > 5*time.Second {
		p.lastGateWarn = time.Now()
		w.sendSystem(p, fmt.Sprintf("%s için en az %d. seviye olmalısın.", to.Ad, w.data.Genel.PvP.MinSeviye))
	}
	return true
}

// ---- Saldırı hedefi: canavar ya da (PvP haritasında) öbür ırktan oyuncu ----

const playerRadius = 0.4

// foe, saldırılabilir bir hedef: m ya da p doludur.
type foe struct {
	m *Monster
	p *Player
}

func (f foe) ok() bool { return f.m != nil || f.p != nil }

func (f foe) ent() *Entity {
	if f.m != nil {
		return &f.m.Entity
	}
	return &f.p.Entity
}

func (f foe) radius() float32 {
	if f.m != nil {
		return f.m.radius()
	}
	return playerRadius
}

func (f foe) fighter() fighter {
	if f.m != nil {
		return f.m.fighter()
	}
	return f.p.fighter()
}

func (f foe) fx() *effects {
	if f.m != nil {
		return &f.m.fx
	}
	return &f.p.fx
}

func (f foe) dead() bool { return f.ent().Dead }

// foeByID, p'nin saldırabileceği hedef (yoksa boş foe).
func (w *World) foeByID(p *Player, id uint32, now time.Time) foe {
	if m := w.monsters[id]; m != nil && !m.Dead && m.inst == p.inst {
		return foe{m: m}
	}
	if op := w.players[id]; op != nil && w.canHurtPlayer(p, op, now) {
		return foe{p: op}
	}
	return foe{}
}

// strike, p'nin f'ye isabet eden vuruşunu (skill boşsa normal vuruş) uygular.
func (w *World) strike(p *Player, f foe, skill string, amount int32, now time.Time) {
	if f.m != nil {
		w.ozelVurus(p, f.m, amount, now)
		return
	}
	f.p.hasarYaz(&p.Entity, skill, amount, now)
	w.pvpDamage(p, f.p, amount, now)
}

// provoke: canavar boştaysa vurana döner (oyuncu hedefte bir şey yapmaz).
func provoke(f foe, p *Player) {
	if m := f.m; m != nil && m.state == mIdle && !m.Dead {
		m.state, m.target, m.wandering = mChase, p.ID, false
	}
}

// handlePvpBuy: PvP tüccarından toplam PvP puanıyla eşya alır.
func (w *World) handlePvpBuy(p *Player, seq uint32, req *pb.PvpBuyRequest) {
	var mal *gamedata.PvPMal
	for i := range w.data.Genel.PvP.Tuccar {
		if w.data.Genel.PvP.Tuccar[i].Esya == req.ItemId {
			mal = &w.data.Genel.PvP.Tuccar[i]
		}
	}
	n := max(1, req.Count)
	now := time.Now()
	pv := w.pvpOf(p, now)
	switch {
	case p.Dead:
		return
	case !w.nearNPC(p, w.data.Genel.Sehir.PvPTuccar):
		w.sendError(p, pb.ResultCode_ERR_OUT_OF_RANGE, "PvP tüccarının yanına git")
		return
	case mal == nil || n > 100:
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "bu eşya satılmıyor")
		return
	case pv.Total < mal.Puan*int64(n):
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, fmt.Sprintf("yeterli PvP puanın yok (%d gerekli)", mal.Puan*int64(n)))
		return
	}
	items := []gamedata.ItemCount{{Item: mal.Esya, Count: int(n)}}
	if !p.inv.Space(w.data, items) {
		w.sendError(p, pb.ResultCode_ERR_INVENTORY_FULL, "çantada yer yok")
		return
	}
	pv.Total -= mal.Puan * int64(n)
	p.inv.Add(w.data, mal.Esya, int(n))
	p.invDirty, p.stateDirty = true, true
	w.sendSystem(p, fmt.Sprintf("%d %s aldın (-%d PvP puanı).", n, w.data.Items[mal.Esya].Ad, mal.Puan*int64(n)))
	w.saveAsync(p)
	w.handlePvpRanking(p, seq)
}

// ---- PvP dengesi (Claude önerisi 17.12.2026; değerler genel.yaml → pvp) ----

// pvpScale: oyuncunun öbür ırktan oyuncuya vuruşu pvp.hasar_carpani ile çarpılır (fiziksel ve büyü).
// Canavara vuruş değişmez.
func (w *World) pvpScale(f foe, amount int32) int32 {
	k := w.data.Genel.PvP.HasarCarpani
	if f.p == nil || amount <= 0 || k == 1 {
		return amount
	}
	return max(1, int32(math.Round(float64(amount)*k)))
}

// castSlow: öbür ırktan oyuncuya büyü (elementli hasar skill'i) atan kısa süre yavaş yürür (pvp.buyu_yavaslama).
// Herkes aynı hızda koştuğu için yakın dövüşçü, büyüsünü koşarak atanı hiç yakalayamıyordu. Canavara büyü atarken
// ve düello maçında yavaşlama yok.
func (w *World) castSlow(p *Player, sk *gamedata.Skill, f foe, now time.Time) {
	c := &w.data.Genel.PvP
	if f.p == nil || sk.Duel || sk.Tur != gamedata.SkillDamage || sk.Element == "" || c.BuyuYavaslama <= 0 || c.BuyuYavaslamaSn <= 0 {
		return
	}
	w.applyEffect(p, &p.Entity, &p.fx, gamedata.SkillEffect{Tur: gamedata.FxSlow, Oran: -c.BuyuYavaslama, Sure: c.BuyuYavaslamaSn}, now)
}

// pvpSpellScale: skill'in öbür ırktan oyuncuya vuruşunu düşük seviyede dengeler. SC'lerin sabit defansı fiziksel vuruşu düşük
// seviyede çok daha fazla keser, büyüyü hiç kesmez: en üst seviyenin altındaki her seviye için Büyücü'nün büyüsü
// pvp.buyu_seviye_azalma kadar zayıflar, yay skill'leri pvp.yay_seviye_artis kadar güçlenir. Öbürleri ölçümde dengeliydi.
func (w *World) pvpSpellScale(p *Player, sk *gamedata.Skill, f foe, amount int32) int32 {
	gap := w.data.MaxLevel - p.Level
	if f.p == nil || sk.Duel || amount <= 0 || gap <= 0 {
		return amount
	}
	k := 0.0
	switch {
	case p.Class == pb.CharacterClass_CLASS_MAGE && sk.Element != "":
		k = -w.data.Genel.PvP.BuyuSeviyeAzalma
	case sk.SilahTuru == gamedata.WeaponBow:
		k = w.data.Genel.PvP.YaySeviyeArtis
	}
	if k == 0 {
		return amount
	}
	return max(1, int32(math.Round(float64(amount)*max(0, 1+k*float64(gap)))))
}

// pvpHealMul: PvP haritasındaki oyuncuya yapılan iyileştirmenin ve kalkanın çarpanı: pvp.iyilestirme_carpani ×
// (1 − uzun dövüş azalması). PvP haritası dışında 1.
func (w *World) pvpHealMul(t *Player, now time.Time) float64 {
	if t == nil || w.pvpMap(t.X, t.Z) == nil {
		return 1
	}
	c := w.data.Genel.PvP
	return c.IyilestirmeCarpani * (1 - c.IyilestirmeAzalmasi.Oran(w.combatElapsed(t, now)))
}

// pvpSelfHealMul: PvP haritasında oyuncunun kendine yaptığı iyileştirme ve kalkanın ek çarpanı
// (pvp.kendine_iyilestirme_carpani; Güç silahlı Atak Sağlıkçısı'nda pvp.kendine_iyilestirme_guc_silahi).
// PvP haritası dışında 1.
func (w *World) pvpSelfHealMul(p *Player) float64 {
	if p == nil || w.pvpMap(p.X, p.Z) == nil {
		return 1
	}
	c := w.data.Genel.PvP
	if cl, wp := w.data.Classes[p.Class], w.activeWeapon(p); cl != nil && cl.AnaOzellik != "guc" && wp != nil && wp.Req.Stat == "guc" {
		return c.KendineIyilestirmeGucSilahi
	}
	return c.KendineIyilestirmeCarpani
}

// combatOut: bu kadar süredir vurmayan ve vurulmayan dövüş dışı sayılır (genel.yaml → yenilenme.dovus_disi_sure).
func (w *World) combatOut() time.Duration {
	return time.Duration(w.data.Genel.Yenilenme.DovusDisiSure * float64(time.Second))
}

// trackCombat (her tick): dövüşün başladığı anı tutar; dövüş dışına çıkınca sıfırlar.
func (w *World) trackCombat(p *Player, now time.Time) {
	switch {
	case p.lastCombat.IsZero() || now.Sub(p.lastCombat) >= w.combatOut():
		p.combatSince = time.Time{}
	case p.combatSince.IsZero():
		p.combatSince = p.lastCombat
	}
}

// combatElapsed: oyuncu ne zamandır dövüşte (dövüş dışındaysa 0).
func (w *World) combatElapsed(p *Player, now time.Time) time.Duration {
	if p.combatSince.IsZero() || p.lastCombat.IsZero() || now.Sub(p.lastCombat) >= w.combatOut() {
		return 0
	}
	return now.Sub(p.combatSince)
}

// monsterEffect: canavara konabilen etki mi. Susturma ve iyileştirme azaltma yalnız oyunculara işler
// (canavarlar skill kullanmaz ve iyileşmez; PvE değişmesin diye konmaz).
func monsterEffect(kind string) bool {
	return kind != gamedata.FxSilence && kind != gamedata.FxHealTaken
}
