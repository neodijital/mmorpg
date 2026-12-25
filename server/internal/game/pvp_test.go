package game

import (
	"fmt"
	"math"
	"testing"
	"time"

	"mmo/internal/pb"
)

// pvpWorld: şehrin haritası testte PvP haritası yapılır (gerçek veride henüz PvP haritası yok).
func pvpWorld() *World {
	w := testWorld()
	h := w.data.Maps[0]
	h.PvP = true
	h.Kamplar = [][2]float32{{200, 200}, {800, 800}}
	return w
}

// pvpPlayer: verilen ırkta ve seviyede, canı bol bir oyuncu.
func pvpPlayer(t *testing.T, w *World, acc int64, name string, faction int16, level int32, x, z float32) *Player {
	t.Helper()
	p, _ := joinFaction(t, w, acc, name, faction, x, z)
	p.Level = level
	w.recalc(p)
	p.HP = p.MaxHP
	return p
}

func pvpKill(w *World, a, b *Player, now time.Time) {
	w.pvpDamage(a, b, b.HP, now)
}

func TestPvPOnlyOnPvPMapAgainstOtherRace(t *testing.T) {
	w := testWorld()
	a := pvpPlayer(t, w, 1, "Ali", 1, 40, 100, 100)
	b := pvpPlayer(t, w, 2, "Elif", 2, 40, 101, 100)
	now := time.Now()
	if w.canHurtPlayer(a, b, now) {
		t.Fatal("PvP haritası değilken öbür ırka saldırılmamalı (bölgeler güvenli)")
	}
	w.handleAttack(a, &pb.AttackRequest{TargetId: b.ID})
	if a.target != 0 {
		t.Fatal("güvenli haritada oyuncu hedef alınmamalı")
	}

	w = pvpWorld()
	a = pvpPlayer(t, w, 1, "Ali", 1, 40, 100, 100)
	b = pvpPlayer(t, w, 2, "Elif", 2, 40, 101, 100)
	c := pvpPlayer(t, w, 3, "Can", 1, 40, 102, 100)
	low := pvpPlayer(t, w, 4, "Ece", 2, 34, 103, 100)
	if !w.canHurtPlayer(a, b, now) {
		t.Fatal("PvP haritasında öbür ırka saldırılabilmeli")
	}
	if w.canHurtPlayer(a, c, now) {
		t.Fatal("aynı ırk PvP haritasında da saldıramaz")
	}
	if w.canHurtPlayer(a, low, now) || w.canHurtPlayer(low, a, now) {
		t.Fatal("35. seviyenin altı PvP yapamaz")
	}
	w.handleAttack(a, &pb.AttackRequest{TargetId: b.ID})
	if a.target != b.ID {
		t.Fatal("öbür ırktan oyuncu hedef alınmalı")
	}
	hp := b.HP
	a.nextAttack = time.Time{}
	for i := 0; i < 20 && b.HP == hp; i++ {
		a.nextAttack = time.Time{}
		w.updatePlayerCombat(a, time.Now())
	}
	if b.HP >= hp {
		t.Fatal("otomatik saldırı öbür ırktan oyuncuya vurmalı")
	}
}

func TestPvPKillPointsAndNoLoss(t *testing.T) {
	w := pvpWorld()
	a := pvpPlayer(t, w, 1, "Ali", 1, 40, 100, 100)
	b := pvpPlayer(t, w, 2, "Elif", 2, 40, 101, 100)
	b.exp, b.gold = 5000, 7000
	now := time.Now()
	pvpKill(w, a, b, now)
	if !b.Dead {
		t.Fatal("ölmeli")
	}
	if b.exp != 5000 || b.gold != 7000 {
		t.Fatalf("PvP ölümünde XP/Gold kaybı olmamalı: xp %d gold %d", b.exp, b.gold)
	}
	if pv := w.pvpOf(a, now); pv.WeekPoints != 10 || pv.Total != 10 {
		t.Fatalf("öldüren 10 puan almalı: %+v", pv)
	}
	if pv := w.pvpOf(b, now); pv.WeekPoints != 0 || pv.Total != 0 {
		t.Fatalf("puan 0'ın altına düşmemeli: %+v", pv)
	}

	// Ölen 5 puan kaybeder.
	w.handleRevive(b)
	b.pvpSafeUntil = time.Time{}
	pvpKill(w, b, a, now)
	if pv := w.pvpOf(a, now); pv.WeekPoints != 5 || pv.Total != 5 {
		t.Fatalf("ölen 5 puan kaybetmeli: %+v", pv)
	}
}

// Zindan eşyalarının dolum bonusları oyuncuya karşı da işler (Yavuz, 26.12.2026): Can Emme ve Ruh Emme öldürünce, Can
// Çalma her vuruşta.
func TestPvPKillRingHeal(t *testing.T) {
	w := pvpWorld()
	a := pvpPlayer(t, w, 1, "Ali", 1, 40, 100, 100)
	b := pvpPlayer(t, w, 2, "Elif", 2, 40, 101, 100)
	a.inv.Equip[pb.EquipSlot_EQUIP_RING1] = "mezar_krali_yuzugu"
	w.recalc(a)
	a.HP = 1
	now := time.Now()
	w.pvpDamage(a, b, 1, now)
	if a.HP != 1 {
		t.Fatalf("yaralayınca can dolmamalı: %d", a.HP)
	}
	w.pvpDamage(a, b, b.HP, now)
	if want := 1 + int32(math.Round(float64(a.MaxHP)*0.01)); !b.Dead || a.HP != want {
		t.Fatalf("öldürünce can %d, beklenen %d (öldü %v)", a.HP, want, b.Dead)
	}
	c := pvpPlayer(t, w, 3, "Naz", 2, 40, 101, 100)
	a.gm = true // stat şartına takılmasın
	a.inv.Equip[pb.EquipSlot_EQUIP_RING1] = ""
	a.inv.Equip[pb.EquipSlot_EQUIP_WEAPON] = "mezar_krali_kilici"
	w.recalc(a)
	a.HP = 1
	w.pvpDamage(a, c, 200, now)
	if a.HP != 4 {
		t.Fatalf("Can Çalma: can %d, beklenen 1+3", a.HP)
	}
	a.inv.Equip[pb.EquipSlot_EQUIP_WEAPON] = "mezar_krali_asasi"
	w.recalc(a)
	a.MP = 0
	w.pvpDamage(a, c, c.HP, now)
	if want := int32(math.Round(float64(a.dv.MaxMP) * 0.02)); !c.Dead || a.MP != want {
		t.Fatalf("Ruh Emme: mana %d, beklenen %d (öldü %v)", a.MP, want, c.Dead)
	}
}

func TestPvPLevelGapPoints(t *testing.T) {
	c := loadTestData().Genel.PvP
	cases := []struct {
		killer, victim int32
		want           int64
	}{{40, 40, 10}, {40, 35, 10}, {41, 35, 5}, {35, 40, 10}, {35, 41, 15}}
	for _, tc := range cases {
		if got := pvpKillPoints(c, tc.killer, tc.victim); got != tc.want {
			t.Errorf("%d → %d: %d puan, belge %d", tc.killer, tc.victim, got, tc.want)
		}
	}
}

func TestPvPSameTargetLimit(t *testing.T) {
	w := pvpWorld()
	a := pvpPlayer(t, w, 1, "Ali", 1, 40, 100, 100)
	b := pvpPlayer(t, w, 2, "Elif", 2, 40, 101, 100)
	now := time.Now()
	for i := 0; i < 4; i++ {
		b.Dead, b.HP = false, b.MaxHP
		pvpKill(w, a, b, now)
	}
	if pv := w.pvpOf(a, now); pv.WeekPoints != 30 {
		t.Fatalf("10 dakikada aynı oyuncudan en fazla 3 kez puan: %d", pv.WeekPoints)
	}
	for i := range a.pvpKills[b.char.ID] { // 10 dakika geçmiş say
		a.pvpKills[b.char.ID][i] = a.pvpKills[b.char.ID][i].Add(-10 * time.Minute)
	}
	b.Dead, b.HP = false, b.MaxHP
	pvpKill(w, a, b, now)
	if pv := w.pvpOf(a, now); pv.WeekPoints != 40 {
		t.Fatalf("10 dakika geçince yine puan vermeli: %d", pv.WeekPoints)
	}
}

// Ölen ırkının kampında doğar; koruma yok, doğduğu gibi başlar (Yavuz kararı 16.12.2026).
func TestPvPReviveAtCampNoProtection(t *testing.T) {
	w := pvpWorld()
	a := pvpPlayer(t, w, 1, "Ali", 1, 40, 500, 500)
	b := pvpPlayer(t, w, 2, "Elif", 2, 40, 501, 500)
	pvpKill(w, a, b, time.Now())
	w.handleRevive(b)
	cx, cz := w.data.Maps[0].Camp(2)
	if !within(b.X, b.Z, cx, cz, 4) {
		t.Fatalf("ırkının kampında doğmalı: (%.0f, %.0f), kamp (%.0f, %.0f)", b.X, b.Z, cx, cz)
	}
	a.X, a.Z = b.X+1, b.Z
	if !w.canHurtPlayer(a, b, time.Now()) {
		t.Fatal("doğma koruması olmamalı")
	}
}

func TestPvPMonsterDeathStillCostsXP(t *testing.T) {
	w := pvpWorld()
	b := pvpPlayer(t, w, 2, "Elif", 2, 40, 101, 100)
	b.exp = 1_000_000
	w.damagePlayer(b, b.HP, time.Now())
	if b.exp == 1_000_000 {
		t.Fatal("canavara ölünce XP kaybı sürmeli")
	}
}

func TestPvPWeek(t *testing.T) {
	cases := map[string]string{
		"2026-12-14T00:30:00+03:00": "2026-12-14", // pazartesi
		"2026-12-20T23:59:00+03:00": "2026-12-14", // pazar
		"2026-12-21T00:00:00+03:00": "2026-12-21",
		"2026-12-20T21:30:00Z":      "2026-12-21", // UTC pazar akşamı = İstanbul pazartesi
	}
	for in, want := range cases {
		tm, _ := time.Parse(time.RFC3339, in)
		if got := PvPWeek(tm); got != want {
			t.Errorf("%s: %s, beklenen %s", in, got, want)
		}
	}
	w := pvpWorld()
	a := pvpPlayer(t, w, 1, "Ali", 1, 40, 100, 100)
	a.progress.PvP = &PvPProgress{Week: "2026-12-07", WeekPoints: 50, Total: 80}
	if pv := w.pvpOf(a, time.Now()); pv.WeekPoints != 0 || pv.Total != 80 {
		t.Fatalf("yeni haftada haftalık puan sıfırlanmalı, toplam kalmalı: %+v", pv)
	}
}

func TestPvPRanking(t *testing.T) {
	w := pvpWorld()
	a := pvpPlayer(t, w, 1, "Ali", 1, 40, 100, 100)
	b := pvpPlayer(t, w, 2, "Elif", 2, 40, 101, 100)
	c := pvpPlayer(t, w, 3, "Can", 1, 40, 102, 100)
	now := time.Now()
	pvpKill(w, a, b, now)
	b.Dead, b.HP = false, b.MaxHP
	pvpKill(w, a, b, now)
	b.Dead, b.HP = false, b.MaxHP
	pvpKill(w, c, b, now)
	viewer, tc := joinFaction(t, w, 9, "Bakan", 1, 300, 300)
	w.handlePvpRanking(viewer, 7)
	var resp *pb.PvpRankingResponse
	deadline := time.After(2 * time.Second)
	for resp == nil {
		select {
		case env := <-tc.in:
			resp = env.GetPvpRankingResp()
		case <-deadline:
			t.Fatal("sıralama yanıtı gelmedi")
		}
	}
	if len(resp.Top) != 2 || resp.Top[0].Name != "Ali" || resp.Top[0].Points != 20 || resp.Top[1].Name != "Can" {
		t.Fatalf("sıralama yanlış: %+v", resp.Top)
	}
	if resp.MyRank != 0 || resp.Week != PvPWeek(now) {
		t.Fatalf("puanı olmayan sıralamada değil: %+v", resp)
	}
}

func TestPvPGateLevel(t *testing.T) {
	w := pvpWorld()
	low := pvpPlayer(t, w, 1, "Ali", 1, 34, 100, 100)
	ok := pvpPlayer(t, w, 2, "Can", 1, 35, 100, 100)
	h := w.data.Maps[0]
	if !w.pvpGateBlocked(low, h) || w.pvpGateBlocked(ok, h) {
		t.Fatal("PvP haritasına giriş en az 35. seviye")
	}
	if w.pvpGateBlocked(low, w.data.Maps[1]) {
		t.Fatal("PvP olmayan haritada seviye engeli yok")
	}
}

// Alan skill'i öbür ırktan oyuncuya vurur, aynı ırka vurmaz.
func TestPvPAreaSkill(t *testing.T) {
	w := pvpWorld()
	w.data.Genel.Dovus.IsabetEnAz, w.data.Genel.Dovus.IsabetEnFazla = 1, 1
	var area string
	var class pb.CharacterClass
	for _, s := range w.data.SkillOrder {
		if s.Alan == "kendi_cevresi" && s.Tur == "hasar" && s.Carpan > 0 {
			area, class = s.Kod, s.Class
			break
		}
	}
	if area == "" {
		t.Fatal("kendi çevresine vuran skill yok")
	}
	mage := pvpPlayer(t, w, 1, "Ali", 1, 60, 100, 100)
	mage.Class = class
	w.recalc(mage)
	mage.MP = 100_000
	enemy := pvpPlayer(t, w, 2, "Elif", 2, 60, 102, 100)
	friend := pvpPlayer(t, w, 3, "Can", 1, 60, 101, 101)
	eh, fh := enemy.HP, friend.HP
	cast(w, mage, area, 0)
	if enemy.HP >= eh {
		t.Fatalf("%s öbür ırka vurmalı", area)
	}
	if friend.HP != fh {
		t.Fatal("aynı ırka vurmamalı")
	}
}

// Hafta bitince ilk 10 Gold (10M, 3M, 2M, 1M ×4, 500K ×3) ve unvan alır; çevrimdışıya teslimat.
func TestPvPWeeklyAwards(t *testing.T) {
	w := pvpWorld()
	online := pvpPlayer(t, w, 1, "Ali", 1, 40, 100, 100)
	gold := online.gold
	prev := "2026-12-07"
	w.pvpRankWeek = prev
	w.pvpRank[online.char.ID] = &pvpRankEntry{charID: online.char.ID, name: "Ali", points: 500}
	for i := int64(0); i < 11; i++ {
		id := 100 + i
		w.pvpRank[id] = &pvpRankEntry{charID: id, name: fmt.Sprintf("Oyuncu%02d", i), points: 400 - i}
	}
	now := time.Date(2026, 12, 14, 0, 1, 0, 0, istanbul)
	w.rollPvPWeek(now)
	if online.gold-gold != 10_000_000 || online.Title != "Savaş Şampiyonu" {
		t.Fatalf("birinci 10M Gold ve unvan almalı: +%d %q", online.gold-gold, online.Title)
	}
	if w.pvpRankWeek != "2026-12-14" || len(w.pvpRank) != 0 {
		t.Fatal("yeni haftada sıralama sıfırlanmalı")
	}
	if w.pvpAwards.Week != prev || len(w.pvpAwards.Titles) != 10 || w.pvpAwards.Titles[100] != "Savaş Kahramanı" {
		t.Fatalf("ilk 10'a unvan: %+v", w.pvpAwards)
	}
	if _, ok := w.pvpAwards.Titles[110]; ok {
		t.Fatal("11. oyuncu ödül almamalı")
	}
	// Aynı hafta ikinci kez verilmez.
	before := online.gold
	w.awardPvPWeek(prev, []*pvpRankEntry{{charID: online.char.ID, name: "Ali", points: 1}}, now)
	if online.gold != before {
		t.Fatal("aynı haftanın ödülü iki kez verilmemeli")
	}
	// Unvan bir hafta sonra düşer.
	w.rollPvPWeek(now.Add(7*24*time.Hour + time.Hour))
	if online.Title != "" {
		t.Fatal("unvan bir hafta sonra düşmeli")
	}
	want := []int64{10_000_000, 3_000_000, 2_000_000, 1_000_000, 1_000_000, 1_000_000, 1_000_000, 500_000, 500_000, 500_000}
	if got := w.data.Genel.PvP.HaftalikOdul; fmt.Sprint(got) != fmt.Sprint(want) {
		t.Fatalf("haftalık ödül Yavuz'un kararından farklı: %v", got)
	}
}

func TestPvPMerchant(t *testing.T) {
	w := pvpWorld()
	w.Populate()
	n := w.data.Genel.Sehir.PvPTuccar
	price := map[string]int64{}
	for _, m := range w.data.Genel.PvP.Tuccar {
		price[m.Esya] = m.Puan
	}
	if price["koruma_tilsimi"] != 3500 || price["yuce_parsomen"] != 1000 || len(price) != 2 {
		t.Fatalf("Ares: Koruma Tılsımı 3500, Yüce Parşömen 1000 olmalı (Yavuz kararı 17.12.2026): %v", price)
	}
	p := pvpPlayer(t, w, 1, "Ali", 1, 40, n.X+1, n.Z)
	p.progress.PvP = &PvPProgress{Week: PvPWeek(time.Now()), WeekPoints: 50, Total: 999}
	w.handlePvpBuy(p, 1, &pb.PvpBuyRequest{ItemId: "yuce_parsomen", Count: 1})
	if p.inv.Count("yuce_parsomen") != 0 || p.progress.PvP.Total != 999 {
		t.Fatal("puan yetmezse alınmamalı")
	}
	// 3499 puanla Tılsım alınamaz, 3500 ile alınır.
	p.progress.PvP.Total = 3499
	w.handlePvpBuy(p, 1, &pb.PvpBuyRequest{ItemId: "koruma_tilsimi", Count: 1})
	if p.inv.Count("koruma_tilsimi") != 0 || p.progress.PvP.Total != 3499 {
		t.Fatal("3499 puanla Koruma Tılsımı alınmamalı")
	}
	t.Log("3499 puan: Koruma Tılsımı alımı reddedildi")
	p.progress.PvP.Total = 3500
	w.handlePvpBuy(p, 1, &pb.PvpBuyRequest{ItemId: "koruma_tilsimi", Count: 1})
	if p.inv.Count("koruma_tilsimi") != 1 || p.progress.PvP.Total != 0 || p.progress.PvP.WeekPoints != 50 {
		t.Fatalf("Tılsım 3500 puan, toplamdan düşer (haftalık sıralama değişmez): %+v", p.progress.PvP)
	}
	t.Log("3500 puan: Koruma Tılsımı alındı, kalan puan 0")
	// Pencere fiyatı sunucudan gelir (istemcide sabit yazılmaz).
	for _, it := range w.pvpRanking(p).Shop {
		if it.ItemId == "koruma_tilsimi" && it.Price != 3500 {
			t.Fatalf("Ares penceresine giden fiyat 3500 olmalı: %d", it.Price)
		}
	}
	w.handlePvpBuy(p, 1, &pb.PvpBuyRequest{ItemId: "hafif_parsomen", Count: 1})
	if p.inv.Count("hafif_parsomen") != 0 {
		t.Fatal("tüccarda olmayan eşya alınmamalı")
	}
	w.teleport(p, n.X+30, n.Z)
	p.progress.PvP.Total = 5000
	w.handlePvpBuy(p, 1, &pb.PvpBuyRequest{ItemId: "koruma_tilsimi", Count: 1})
	if p.inv.Count("koruma_tilsimi") != 1 {
		t.Fatal("tüccardan uzakta alınmamalı")
	}
}

// Gerçek veride PvP haritası Savaş Ovası: geçitten ırkının kampına gidilir.
func TestPvPMapThroughGate(t *testing.T) {
	w := testWorld()
	w.placeGates()
	so := w.data.MapsByKod["savas_ovasi"]
	if so == nil || !so.PvP || len(so.Kamplar) != 2 || len(so.Gecitler) != 2 {
		t.Fatal("Savaş Ovası PvP haritası, iki kamp ve her kampta geçit olmalı")
	}
	c1, c2 := so.Kamplar[0], so.Kamplar[1]
	// Kamplar adanın karşılıklı iki ucunda (Meshy adası; köşeler boşluk ya da kaya olduğu için tam köşede değil).
	if dx, dz := c2[0]-c1[0], c2[1]-c1[1]; dx*dx+dz*dz < (so.Size/2)*(so.Size/2) {
		t.Fatalf("kamplar birbirinden uzak olmalı: %v %v", c1, c2)
	}
	p := cityGatePlayer(t, w, 1, "Elif", 2, 35)
	w.handleGateTravel(p, &pb.GateTravelRequest{MapId: so.ID})
	cx, cz := so.Camp(2)
	if !within(p.X, p.Z, cx, cz, 4) {
		t.Fatalf("elf kendi kampında çıkmalı: (%.0f, %.0f)", p.X, p.Z)
	}
	if !w.nearGate(p, 30) {
		t.Fatal("kampın yanında dönüş geçidi olmalı")
	}
}

// Savaş Ovası'nda her kampın geçidi yalnız o ırkındır; kampların çevresinde dört kapılı sur var (Yavuz kararı 16.12.2026).
func TestPvPCampGatesAndWalls(t *testing.T) {
	w := testWorld()
	w.placeGates()
	so := w.data.MapsByKod["savas_ovasi"]
	if so.KampSuru.Yari <= 0 {
		t.Fatal("kampların suru olmalı")
	}
	city := w.data.MapsByID[1]
	for i, g := range so.Gecitler {
		own := pb.Faction(i + 1)
		other := pb.Faction(2 - i)
		// Öbür ırk bu geçitten şehre dönemez.
		foe := pvpPlayer(t, w, int64(10+i), fmt.Sprintf("Yabanci%d", i), int16(other), 40, g.X, g.Z-1)
		foe.clientVer = gateListMinClient
		w.teleport(foe, g.X, g.Z-1) // düşük seviyede girişte şehre alınır; 40 olunca kampa
		w.handleGateTravel(foe, &pb.GateTravelRequest{MapId: city.ID})
		if w.data.MapAt(foe.X, foe.Z) != so {
			t.Fatalf("%v ırkı %d. kampın geçidini kullanmamalı", other, i+1)
		}
		// Kendi ırkı kullanır.
		me := pvpPlayer(t, w, int64(20+i), fmt.Sprintf("Yerli%d", i), int16(own), 40, g.X, g.Z-1)
		me.clientVer = gateListMinClient
		w.teleport(me, g.X, g.Z-1)
		if w.gateBlockedFor(me) != "" {
			t.Fatalf("%v ırkı kendi kampının geçidini kullanabilmeli", own)
		}
		w.handleGateTravel(me, &pb.GateTravelRequest{MapId: city.ID})
		if w.data.MapAt(me.X, me.Z) != city {
			t.Fatalf("%v ırkı kendi geçidinden şehre dönmeli", own)
		}
		// Sur: duvarın ortası (kapı ile köşe arası) yürünmez, dört kapı açık ve dışı yürünür.
		k, s := so.Kamplar[i], so.KampSuru
		mid := (s.Yari + s.Kapi/2 + 3) / 2
		mid = (mid + s.Yari) / 2
		for _, d := range [][2]float32{{0, 1}, {0, -1}, {1, 0}, {-1, 0}} {
			gx, gz := k[0]+d[0]*s.Yari, k[1]+d[1]*s.Yari
			if !so.Terrain.Walkable(gx, gz) || !so.Terrain.Walkable(k[0]+d[0]*(s.Yari+6), k[1]+d[1]*(s.Yari+6)) {
				t.Fatalf("%d. kampın (%v) kapısı yürünebilir olmalı", i+1, d)
			}
			wx, wz := gx+d[1]*mid, gz+d[0]*mid
			if so.Terrain.Walkable(wx, wz) {
				t.Fatalf("%d. kampın suru (%.0f, %.0f) yürünmemeli", i+1, wx, wz)
			}
		}
	}
}

// Öldürme satırı: PvP haritasındaki herkese (seyirci dahil) kim kimi yendiği, ırk ve seviyeyle.
func TestPvPKillFeedToMap(t *testing.T) {
	w := pvpWorld()
	a := pvpPlayer(t, w, 1, "Ali", 1, 45, 100, 100)
	b := pvpPlayer(t, w, 2, "Elif", 2, 40, 101, 100)
	_, seyirci := joinFaction(t, w, 3, "Can", 2, 300, 300)
	seyirci.drain()
	pvpKill(w, a, b, time.Now())
	for {
		m := seyirci.next(t).GetChatMsg()
		if m == nil || m.Channel != pb.ChatChannel_CHAT_KILL {
			continue
		}
		k := m.Kill
		if k == nil || k.Killer != "Ali" || k.Victim != "Elif" || k.KillerLevel != 45 || k.VictimLevel != 40 ||
			k.KillerFaction != a.Faction || k.VictimFaction != b.Faction {
			t.Fatalf("öldürme satırı yanlış: %+v", m)
		}
		if !k.HasPos || k.X != int32(b.X-w.data.Maps[0].OffX) || k.Z != int32(b.Z) {
			t.Fatalf("öldürme satırında ölenin yeri olmalı: %+v", k)
		}
		if m.Text == "" {
			t.Fatal("eski istemci için düz metin de olmalı")
		}
		return
	}
}
