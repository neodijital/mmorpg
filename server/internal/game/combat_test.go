package game

import (
	"encoding/json"
	"testing"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// testMonster, oyuncunun yanına tek bir canavar koyar.
func testMonster(w *World, kod string, x, z float32) *Monster {
	def := w.data.Monsters[kod]
	area := &gamedata.Area{Canavar: kod, X: x, Z: z, Yaricap: 0.1, Adet: 1}
	w.nextID++
	m := &Monster{Entity: Entity{ID: w.nextID, Kind: KindMonster, Name: def.Ad, TypeID: kod, cell: -1},
		def: def, area: area, dmg: map[uint32]int64{}}
	w.monsters[m.ID] = m
	w.respawnMonster(m, time.Now())
	return m
}

func TestStarterKitAndStats(t *testing.T) {
	w := testWorld()
	p, _ := join(t, w, 1, "Ayse", 100, 100)
	if p.inv.Equip[pb.EquipSlot_EQUIP_WEAPON] != "egitim_kilici" || p.inv.Count("kucuk_can_iksiri") != 10 {
		t.Fatalf("başlangıç eşyaları verilmeli: %+v", p.inv)
	}
	if p.gold != w.data.Genel.Envanter.BaslangicGold || p.gold != 100 {
		t.Fatalf("başlangıç Gold'u 100 olmalı: %d", p.gold)
	}
	// Savaşçı 1. seviye: Güç 14 → saldırı 5 (kılıç) + 28 = 33; HP 160 + 12×8 = 256
	if p.dv.Attack != 33 || p.MaxHP != 256 || p.HP != 256 {
		t.Fatalf("saldırı %d, HP %d/%d", p.dv.Attack, p.HP, p.MaxHP)
	}
}

func TestKillMonsterDropsChest(t *testing.T) {
	w := testWorld()
	p, _ := join(t, w, 1, "Ayse", 100, 100)
	m := testMonster(w, "yaban_domuzu", 101, 100)
	w.handleAttack(p, &pb.AttackRequest{TargetId: m.ID})
	for i := 0; i < 200 && !m.Dead; i++ {
		p.nextAttack = time.Time{} // beklemeden vur
		w.doTick()
	}
	if !m.Dead {
		t.Fatal("canavar ölmeli")
	}
	if p.exp == 0 && p.Level == 1 {
		t.Fatal("XP verilmeli")
	}
	if len(w.chests) != 1 {
		t.Fatalf("bir sandık düşmeli, %d", len(w.chests))
	}
	var c *Chest
	for _, x := range w.chests {
		c = x
	}
	gold0 := p.gold
	w.handleTakeChest(p, &pb.TakeChestRequest{ChestId: c.ID, Index: -1})
	if p.gold <= gold0 || len(w.chests) != 0 {
		t.Fatalf("Gold alınmalı ve sandık kaybolmalı: gold %d, sandık %d", p.gold, len(w.chests))
	}

	// Başkası açamaz.
	q, _ := join(t, w, 2, "Bora", 100, 100)
	m2 := testMonster(w, "yaban_domuzu", 101, 100)
	w.killMonster(m2, time.Now()) // kimse vurmadı: ödül yok
	m3 := testMonster(w, "yaban_domuzu", 101, 100)
	w.damageMonster(m3, p, m3.HP, time.Now())
	for _, x := range w.chests {
		c = x
	}
	qGold := q.gold
	w.handleTakeChest(q, &pb.TakeChestRequest{ChestId: c.ID, Index: -1})
	if q.gold != qGold {
		t.Fatal("başkasının sandığı açılmamalı")
	}
}

func TestMonsterKillsPlayerAndRevive(t *testing.T) {
	w := testWorld()
	p, _ := join(t, w, 1, "Ayse", 100, 100)
	m := testMonster(w, "karabasan", 101, 100)
	p.Level = 10
	p.exp = 500
	m.state, m.target = mChase, p.ID
	for i := 0; i < 2000 && !p.Dead; i++ {
		m.nextAttack = time.Time{}
		w.doTick()
	}
	if !p.Dead {
		t.Fatal("oyuncu ölmeli")
	}
	if p.exp >= 500 {
		t.Fatal("XP cezası uygulanmalı")
	}
	w.handleRevive(p)
	if p.Dead || p.HP != p.MaxHP/2 || !w.inSafeZone(p.X, p.Z) {
		t.Fatalf("şehirde yarım canla dirilmeli: hp %d/%d (%v,%v)", p.HP, p.MaxHP, p.X, p.Z)
	}
	w.doTick()
	if m.state != mReturn && m.state != mIdle {
		t.Fatal("canavar ölü/şehirdeki oyuncuyu bırakmalı")
	}
}

func TestLevelUp(t *testing.T) {
	w := testWorld()
	p, _ := join(t, w, 1, "Ayse", 100, 100)
	w.addXP(p, w.data.XPNeeded(1)+w.data.XPNeeded(2)+5)
	if p.Level != 3 || p.exp != 5 || w.freePoints(p) != 8 || p.HP != p.MaxHP {
		t.Fatalf("seviye %d xp %d puan %d", p.Level, p.exp, w.freePoints(p))
	}
	atk := p.dv.Attack
	w.handleAddStat(p, &pb.AddStatRequest{Stat: pb.StatType_STAT_STR, Amount: 8})
	if p.dv.Attack != atk+16 || w.freePoints(p) != 0 {
		t.Fatal("Güç puanı saldırıyı artırmalı")
	}
	w.handleAddStat(p, &pb.AddStatRequest{Stat: pb.StatType_STAT_STR, Amount: 1})
	if p.alloc.Guc != 8 {
		t.Fatal("puan yokken eklenmemeli")
	}
}

func TestSkillsAndPotion(t *testing.T) {
	w := testWorld()
	p, _ := join(t, w, 1, "Ayse", 100, 100)
	m := testMonster(w, "tas_dev", 101, 100)
	mp := p.MP
	gd := w.data.Skills["guclu_darbe"]
	cost := int32(float64(p.dv.MaxMP) * gd.MPYuzde / 100) // azami MP'nin %2,5'i, küsurat birikir
	w.handleUseSkill(p, &pb.UseSkillRequest{SkillId: "guclu_darbe", TargetId: m.ID})
	if p.MP != mp-cost || p.target != m.ID || p.cooldowns["guclu_darbe"].IsZero() {
		t.Fatal("skill MP harcamalı ve hedef seçmeli")
	}
	w.handleUseSkill(p, &pb.UseSkillRequest{SkillId: "guclu_darbe", TargetId: m.ID})
	if p.MP != mp-cost {
		t.Fatal("bekleme süresindeyken skill kullanılmamalı")
	}
	w.handleUseSkill(p, &pb.UseSkillRequest{SkillId: "yarma"})
	if p.MP != mp-cost {
		t.Fatal("seviyesi yetmeyen skill kullanılmamalı")
	}
	w.handleUseSkill(p, &pb.UseSkillRequest{SkillId: "ates_topu", TargetId: m.ID})
	if p.MP != mp-cost {
		t.Fatal("başka sınıfın skill'i kullanılmamalı")
	}

	p.HP = 10
	slot := -1
	for i, s := range p.inv.Slots {
		if s.ID == "kucuk_can_iksiri" {
			slot = i
		}
	}
	w.handleUseItem(p, &pb.UseItemRequest{Slot: int32(slot)})
	if p.HP != min(130, 10+w.data.Items["kucuk_can_iksiri"].HP) || p.inv.Count("kucuk_can_iksiri") != 9 {
		t.Fatalf("iksir: hp %d", p.HP)
	}
	hp := p.HP
	w.handleUseItem(p, &pb.UseItemRequest{Slot: int32(slot)})
	if p.HP != hp || p.inv.Count("kucuk_can_iksiri") != 9 {
		t.Fatal("iksir beklemesi olmalı")
	}
}

func TestShopAndRings(t *testing.T) {
	w := testWorld()
	s := w.data.Genel.Sehir
	p, _ := join(t, w, 1, "Ayse", s.Tuccar.X, s.Tuccar.Z+2)
	p.gold = 1000
	p.Level = 5
	w.recalc(p)
	w.handleShopBuy(p, &pb.ShopBuyRequest{ItemId: "bakir_yuzuk", Count: 2})
	if p.gold != 600 || p.inv.Count("bakir_yuzuk") != 2 {
		t.Fatalf("alış: gold %d", p.gold)
	}
	w.handleShopBuy(p, &pb.ShopBuyRequest{ItemId: "gulyabani_pencesi", Count: 1})
	if p.inv.Count("gulyabani_pencesi") != 0 {
		t.Fatal("nadir eşya dükkânda satılmamalı")
	}
	atk := p.dv.Attack
	for i := 0; i < 2; i++ {
		for j, sl := range p.inv.Slots {
			if sl.ID == "bakir_yuzuk" {
				w.handleUseItem(p, &pb.UseItemRequest{Slot: int32(j)})
				break
			}
		}
	}
	if p.inv.Equip[pb.EquipSlot_EQUIP_RING1] != "bakir_yuzuk" || p.inv.Equip[pb.EquipSlot_EQUIP_RING2] != "bakir_yuzuk" || p.dv.Attack != atk+4 {
		t.Fatalf("iki yüzük takılmalı: %v, saldırı %d", p.inv.Equip, p.dv.Attack)
	}
	w.handleUnequip(p, &pb.UnequipRequest{EquipSlot: pb.EquipSlot_EQUIP_RING2})
	if p.inv.Count("bakir_yuzuk") != 1 || p.dv.Attack != atk+2 {
		t.Fatal("yüzük çıkarılmalı")
	}
	for j, sl := range p.inv.Slots {
		if sl.ID == "bakir_yuzuk" {
			w.handleShopSell(p, &pb.ShopSellRequest{Slot: int32(j), Count: 1})
		}
	}
	if p.gold != 650 {
		t.Fatalf("satış %%25 vermeli: %d", p.gold)
	}
	// Uzaktan alışveriş yok.
	w.teleport(p, 300, 300)
	w.handleShopBuy(p, &pb.ShopBuyRequest{ItemId: "kucuk_can_iksiri", Count: 1})
	if p.gold != 650 {
		t.Fatal("tüccardan uzakken alışveriş olmamalı")
	}
}

func TestInventorySaveLoad(t *testing.T) {
	w := testWorld()
	p, _ := join(t, w, 1, "Ayse", 100, 100)
	p.inv.Add(w.data, "kucuk_can_iksiri", 1500) // 10 + 1500: 1000'lik yığın + 510
	w.saveAsync(p)
	inv, fresh, dropped := LoadInventory(w.data, 30, "", p.char.Inventory, p.char.Equipment)
	if fresh || len(dropped) != 0 || inv.Count("kucuk_can_iksiri") != 1510 || inv.Equip[pb.EquipSlot_EQUIP_WEAPON] != "egitim_kilici" {
		t.Fatalf("envanter geri yüklenemedi: %+v %v", inv, dropped)
	}
}

func TestBossTimes(t *testing.T) {
	w := testWorld()
	day := time.Date(2026, 12, 14, 0, 0, 0, 0, istanbul)
	ts := w.rollBossTimes(day, 3)
	if len(ts) != 3 {
		t.Fatal("3 saat üretilmeli")
	}
	for i, x := range ts {
		h := x.Hour()
		if h < w.data.BossHours[0] || x.Day() != 14 {
			t.Fatalf("saat aralık dışında: %v", x)
		}
		if i > 0 && x.Sub(ts[i-1]) < time.Duration(w.data.BossMinGap)*time.Minute {
			t.Fatalf("aralar çok yakın: %v", ts)
		}
	}
	monday := time.Date(2026, 12, 14, 0, 0, 0, 0, istanbul) // Pazartesi
	for range 50 {
		wk := w.rollBossWeek(monday, 2)
		if len(wk) != 2 || wk[0].YearDay() == wk[1].YearDay() || wk[1].Sub(wk[0]) < 24*time.Hour {
			t.Fatalf("haftada 2: ayrı ve arada boş gün olan iki gün olmalı: %v", wk)
		}
		for _, x := range wk {
			if x.Before(monday) || !x.Before(monday.AddDate(0, 0, 7)) {
				t.Fatalf("hafta dışında: %v", x)
			}
		}
	}
	bs := &bossState{cfg: gamedata.Boss{Haftada: 2}}
	w.planBossDay(bs, time.Date(2026, 12, 20, 23, 59, 0, 0, istanbul)) // Pazar gecesi
	if len(bs.times) == 0 || bs.times[0].Before(time.Date(2026, 12, 21, 0, 0, 0, 0, istanbul)) {
		t.Fatalf("hafta bitince gelecek haftaya planlanmalı: %v", bs.times)
	}
	if d := direction(0, 200); d != "şehrin kuzeyinde" {
		t.Fatal(d)
	}
}

// TestBossDailyLimit: günün son çıkışından sonra saatler aynı gün için yeniden atılmaz (boss günde "gunde"den,
// haftada "haftada"dan çok çıkmaz) ve plan sunucu yeniden açılınca sürer.
func TestBossDailyLimit(t *testing.T) {
	w := testWorld()
	start := time.Date(2026, 12, 14, 0, 0, 0, 0, istanbul) // Pazartesi
	for _, c := range []struct {
		cfg  gamedata.Boss
		want int // iki haftadaki çıkış
	}{{gamedata.Boss{Gunde: 1}, 14}, {gamedata.Boss{Gunde: 3}, 42}, {gamedata.Boss{Haftada: 2}, 4}} {
		bs := &bossState{cfg: c.cfg}
		w.planBossDay(bs, start)
		n := 0
		for now := start; now.Before(start.AddDate(0, 0, 14)); now = now.Add(time.Minute) {
			if len(bs.times) > 0 && !now.Before(bs.times[0]) {
				n++
				bs.times = bs.times[1:]
			}
			if len(bs.times) == 0 {
				w.planBossDay(bs, now)
			}
		}
		if n != c.want {
			t.Errorf("%+v: iki haftada %d çıkış, %d olmalı", c.cfg, n, c.want)
		}
	}
}

func TestBossPlanSurvivesRestart(t *testing.T) {
	w := testWorld()
	w.setupBosses(time.Now())
	if len(w.bosses) == 0 {
		t.Skip("veride boss yok")
	}
	now := time.Date(2026, 12, 16, 15, 0, 0, 0, istanbul)
	bs := w.bosses[0]
	load := func(p bossPlan) {
		v, _ := json.Marshal(map[string]bossPlan{bs.cfg.Canavar: p})
		w.loadBossPlans(map[string][]byte{worldKeyBossPlan: v}, now)
	}
	key, next := bs.periodKey(now), now.AddDate(0, 0, 9)
	load(bossPlan{Day: key, Times: []time.Time{next}})
	if len(bs.times) != 1 || !bs.times[0].Equal(next) {
		t.Fatalf("saklanan saat kullanılmalı: %v", bs.times)
	}
	load(bossPlan{Day: key, Times: []time.Time{next}, Until: now.Add(10 * time.Minute)})
	if len(bs.times) != 2 || !bs.times[0].Equal(now) {
		t.Fatalf("kapanırken haritada olan boss hemen çıkmalı: %v", bs.times)
	}
	load(bossPlan{Day: key})
	if len(bs.times) == 0 || bs.dayKey <= key {
		t.Fatalf("dönemin hakkı bittiyse sonraki dönem planlanmalı: %s %v", bs.dayKey, bs.times)
	}
}

func TestRegionShop(t *testing.T) {
	w := testWorld()
	sh := w.data.MapsByKod["orman"].Tuccar
	if sh == nil {
		t.Fatal("Fısıldayan Orman'da tüccar olmalı")
	}
	p, _ := join(t, w, 1, "Ayse", 500, 500)
	p.X, p.Z = sh.X, sh.Z+2 // test dünyası sadece ilk haritayı kapsar; tüccar denetimi konuma bakar
	p.gold = 1000
	hp0, mp0 := p.inv.Count("kucuk_can_iksiri"), p.inv.Count("kucuk_mana_iksiri")
	w.handleShopBuy(p, &pb.ShopBuyRequest{ItemId: "kucuk_can_iksiri", Count: 10})
	w.handleShopBuy(p, &pb.ShopBuyRequest{ItemId: "kucuk_mana_iksiri", Count: 10})
	if p.inv.Count("kucuk_can_iksiri") != hp0+10 || p.inv.Count("kucuk_mana_iksiri") != mp0+10 || p.gold != 700 {
		t.Fatalf("bölge tüccarından iksir alınmalı (gold %d)", p.gold)
	}
	w.handleShopBuy(p, &pb.ShopBuyRequest{ItemId: "suvari_kilici", Count: 1})
	if p.inv.Count("suvari_kilici") != 0 || p.gold != 700 {
		t.Fatal("bölge tüccarı silah satmamalı")
	}
	slot := -1
	for i, s := range p.inv.Slots {
		if s.ID == "kucuk_can_iksiri" {
			slot = i
		}
	}
	w.handleShopSell(p, &pb.ShopSellRequest{Slot: int32(slot), Count: 4})
	if p.inv.Count("kucuk_can_iksiri") != hp0+6 || p.gold <= 700 {
		t.Fatal("bölge tüccarına eşya satılabilmeli")
	}
	// Tüccardan uzakta alışveriş olmaz.
	p.X, p.Z = sh.X+40, sh.Z+40
	g := p.gold
	w.handleShopBuy(p, &pb.ShopBuyRequest{ItemId: "kucuk_can_iksiri", Count: 1})
	if p.gold != g {
		t.Fatal("uzaktan alışveriş olmamalı")
	}
}

// Ölen canavarın etkisi cesetteyken bitip görünüşü yeniden yollamamalı (istemcide ceset ayağa kalkıyordu).
func TestDeadMonsterLosesEffects(t *testing.T) {
	w := testWorld()
	p, _ := join(t, w, 1, "Ayse", 100, 100)
	m := testMonster(w, "yaban_domuzu", 101, 100)
	now := time.Now()
	if !w.applyEffect(p, &m.Entity, &m.fx, gamedata.SkillEffect{Tur: gamedata.FxSlow, Oran: -0.4, Sure: 1}, now) || len(m.Effects) != 1 {
		t.Fatalf("yavaşlatma tutmalı: %v", m.Effects)
	}
	w.damageMonster(m, p, m.HP, now)
	if !m.Dead || len(m.Effects) != 0 || !m.lookDirty {
		t.Fatalf("ölünce etkiler hemen silinip gönderilmeli: ölü=%v %v", m.Dead, m.Effects)
	}
	m.lookDirty = false
	w.updateMonster(m, now.Add(2*time.Second), 0.1)
	if m.lookDirty {
		t.Fatal("cesedin görünüşü yeniden gönderilmemeli")
	}
}
