package game

import (
	"math"
	"math/rand/v2"
	"testing"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// PvP dengesi (Claude önerisi 17.12.2026; genel.yaml → pvp, yetenekler.yaml). Canavara karşı hiçbir şey değişmez.

// detPvPWorld: PvP haritası; vuruşlar hep isabet eder, rastgele sapma yok.
func detPvPWorld() *World {
	w := pvpWorld()
	w.rng = rand.New(rand.NewPCG(1, 2))
	dv := &w.data.Genel.Dovus
	dv.IsabetEnAz, dv.IsabetEnFazla, dv.RastgeleSapma = 1, 1, 0
	dv.TelafiSuresi = 0 // skill'in kendi hasarı ölçülür; telafi ayrı sınanır (telafi_test.go)
	return w
}

// fighterOf: sınıfı, seviyesi 60, MP'si bol, kritiği kapalı, PvP haritasında bir oyuncu.
func fighterOf(t *testing.T, w *World, acc int64, name string, faction int16, class pb.CharacterClass, x, z float32) *Player {
	t.Helper()
	p := pvpPlayer(t, w, acc, name, faction, 60, x, z)
	p.Class = class
	giveIntForBuffs(w, p)
	w.recalc(p)
	p.dv.Crit = 0
	p.HP, p.MP = p.MaxHP, 100_000
	return p
}

func round35(w *World, v int32) int32 {
	return max(1, int32(math.Round(float64(v)*w.data.Genel.PvP.HasarCarpani)))
}

func TestPvPDamageMultiplier(t *testing.T) {
	w := detPvPWorld()
	if k := w.data.Genel.PvP.HasarCarpani; k != 0.35 {
		t.Fatalf("pvp.hasar_carpani 0.35 olmalı: %v", k)
	}
	war := fighterOf(t, w, 1, "Savas", 1, pb.CharacterClass_CLASS_WARRIOR, 100, 100)
	foeP := fighterOf(t, w, 2, "Elif", 2, pb.CharacterClass_CLASS_MAGE, 101.5, 100)
	foeP.HP, foeP.MaxHP = 1_000_000, 1_000_000

	// Fiziksel skill oyuncuya: pvp_carpan ve sonra × 0.35.
	raw, _ := rollHit(w.data, w.rng, war.fighter(), foe{p: foeP}.fighter(), w.data.Skills["kahraman_vurusu"].PvpCarpan, 0, "")
	hp := foeP.HP
	cast(w, war, "kahraman_vurusu", foeP.ID)
	if got, want := hp-foeP.HP, round35(w, raw); got != want {
		t.Fatalf("Kahraman Vuruşu oyuncuya %d vurmalı (pvp_carpan × 0.35), vurdu %d", want, got)
	}

	// Aynı skill canavara: çarpan 3.0, PvP katsayısı yok.
	m := testMonster(w, "kara_ayi", 98.5, 100)
	m.HP, m.MaxHP = 1_000_000, 1_000_000
	raw, _ = rollHit(w.data, w.rng, war.fighter(), foe{m: m}.fighter(), 3.0, 0, "")
	mhp := m.HP
	cast(w, war, "kahraman_vurusu", m.ID)
	if got := mhp - m.HP; got != raw {
		t.Fatalf("Kahraman Vuruşu canavara değişmeden %d vurmalı, vurdu %d", raw, got)
	}

	// Büyü de çarpılır: Kutsal Işık oyuncuya pvp_carpan × 0.35.
	pr := fighterOf(t, w, 3, "Rahip", 1, pb.CharacterClass_CLASS_PRIEST, 100, 102)
	raw, _ = rollHit(w.data, w.rng, pr.fighter(), foe{p: foeP}.fighter(), w.data.Skills["kutsal_isik"].PvpCarpan, 0, gamedata.ElemLightning)
	hp = foeP.HP
	cast(w, pr, "kutsal_isik", foeP.ID)
	if got, want := hp-foeP.HP, round35(w, raw); got != want {
		t.Fatalf("Kutsal Işık oyuncuya %d vurmalı, vurdu %d", want, got)
	}

	// Normal saldırı da çarpılır.
	k := w.normalHitMul(war)
	raw, _ = rollHitZ(w.data, w.rng, war.fighter(), foe{p: foeP}.fighter(), k, 0, "", k)
	war.target, war.nextAttack = foeP.ID, time.Time{}
	hp = foeP.HP
	w.updatePlayerCombat(war, time.Now())
	if got, want := hp-foeP.HP, round35(w, raw); got != want {
		t.Fatalf("normal saldırı oyuncuya %d vurmalı, vurdu %d", want, got)
	}
	if w.pvpScale(foe{m: m}, 100) != 100 || w.pvpScale(foe{p: foeP}, 100) != 35 {
		t.Fatal("pvpScale yalnız oyuncu hedefe uygulanmalı")
	}
}

func TestPvPHealingMultiplierAndAntiHeal(t *testing.T) {
	w := detPvPWorld()
	pr := fighterOf(t, w, 1, "Rahip", 1, pb.CharacterClass_CLASS_PRIEST, 100, 100)
	// Güç topuzlu Atak Sağlıkçısı kendine × 1 alır (pvp.kendine_iyilestirme_guc_silahi).
	pr.gm = true // stat şartı aranmasın
	pr.inv.Equip[pb.EquipSlot_EQUIP_WEAPON] = "goksel_gurz"
	w.recalc(pr)
	pr.HP = 1
	cast(w, pr, "sifa", 0)
	if got, want := pr.HP-1, int32(math.Round(float64(int32(math.Round(float64(pr.dv.HealPower)*2.0)))*0.45*1.0)); got != want {
		t.Fatalf("Güç topuzuyla kendine Şifa × 0.45 × 1 = %d iyileştirmeli, iyileştirdi %d", want, got)
	}
	// Zekâ topuzuyla (Şifa Sağlıkçısı) kendine × 0.55.
	pr.inv.Equip[pb.EquipSlot_EQUIP_WEAPON] = "goksel_topuz"
	w.recalc(pr)
	base := int32(math.Round(float64(pr.dv.HealPower) * 2.0)) // Şifa (şifa gücüyle)
	pr.HP = 1
	cast(w, pr, "sifa", 0)
	// Kendine: iyilestirme_carpani (0.45) × kendine_iyilestirme_carpani (0.55).
	if got, want := pr.HP-1, int32(math.Round(float64(base)*0.45*0.55)); got != want {
		t.Fatalf("PvP haritasında kendine Şifa × 0.45 × 0.55 = %d iyileştirmeli, iyileştirdi %d", want, got)
	}
	// Dosta: yalnız iyilestirme_carpani.
	ally := fighterOf(t, w, 3, "Dost", 1, pb.CharacterClass_CLASS_WARRIOR, 101, 101)
	ally.HP = 1
	cast(w, pr, "sifa", ally.ID)
	if got, want := ally.HP-1, int32(math.Round(float64(base)*0.45)); got != want {
		t.Fatalf("PvP haritasında dosta Şifa × 0.45 = %d iyileştirmeli, iyileştirdi %d", want, got)
	}
	// Şifa Bereketi (%5) PvP haritasında da işler (Yavuz, 26.12.2026).
	pr.inv.Equip[pb.EquipSlot_EQUIP_WEAPON] = "mezar_krali_topuzu"
	w.recalc(pr)
	base = int32(math.Round(float64(pr.dv.HealPower) * 2.0))
	ally.HP = 1
	cast(w, pr, "sifa", ally.ID)
	if got, want := ally.HP-1, int32(math.Round(float64(base)*0.45*1.05)); got != want {
		t.Fatalf("Gravelord Scepter ile dosta Şifa × 0.45 × 1.05 = %d iyileştirmeli, iyileştirdi %d", want, got)
	}
	pr.inv.Equip[pb.EquipSlot_EQUIP_WEAPON] = "goksel_topuz"
	w.recalc(pr)
	base = int32(math.Round(float64(pr.dv.HealPower) * 2.0))
	// Can iksiri PvP haritasında × 0.45 (pvp.iksir_carpani).
	pot := w.data.Items["dev_can_iksiri"]
	ally.HP = 1
	if !w.applyPotion(ally, pot, time.Now()) {
		t.Fatal("iksir içilmeli")
	}
	if got, want := ally.HP-1, int32(math.Round(float64(pot.HP)*0.45)); got != want {
		t.Fatalf("PvP haritasında Dev Can İksiri %d doldurmalı, doldurdu %d", want, got)
	}

	// Zehirli Hançer: hedefin aldığı iyileştirme 8 sn %30 azalır.
	rog := fighterOf(t, w, 2, "Hancer", 2, pb.CharacterClass_CLASS_ROGUE, 101.5, 100)
	pr.HP = pr.MaxHP
	cast(w, rog, "zehirli_hancer", pr.ID)
	if !pr.fx.has(gamedata.FxHealTaken, time.Now()) {
		t.Fatal("Zehirli Hançer iyileştirme azaltma koymalı")
	}
	if e := pr.fx.list[len(pr.fx.list)-1]; e.value != -0.3 || e.until.Sub(time.Now()) > 8*time.Second || e.until.Sub(time.Now()) < 7*time.Second {
		t.Fatalf("iyileştirme azaltma -0.3 ve 8 sn olmalı: %+v", e)
	}
	pr.HP = 1
	cast(w, pr, "sifa", 0)
	if got, want := pr.HP-1, int32(math.Round(float64(base)*0.45*0.55*0.7)); got != want {
		t.Fatalf("Zehirli Hançer'den sonra Şifa %d iyileştirmeli, iyileştirdi %d", want, got)
	}

	// Canavara iyileştirme azaltma konmaz.
	m := testMonster(w, "kara_ayi", 98.5, 100)
	m.HP, m.MaxHP = 1_000_000, 1_000_000
	cast(w, rog, "zehirli_hancer", m.ID)
	if m.fx.has(gamedata.FxHealTaken, time.Now()) {
		t.Fatal("canavara iyileştirme azaltma konmamalı")
	}

	// PvP haritası dışında iyileştirme değişmez.
	w2 := testWorld()
	p2 := skillUser(t, w2, 1, "Rahip", pb.CharacterClass_CLASS_PRIEST, 100, 100)
	p2.HP = 1
	cast(w2, p2, "sifa", 0)
	if got := p2.HP - 1; got != int32(math.Round(float64(p2.dv.HealPower)*2.0)) {
		t.Fatalf("PvP haritası dışında Şifa tam iyileştirmeli, iyileştirdi %d", got)
	}
}

func TestPvPShieldMultiplier(t *testing.T) {
	w := detPvPWorld()
	pr := fighterOf(t, w, 1, "Rahip", 1, pb.CharacterClass_CLASS_PRIEST, 100, 100)
	ally := fighterOf(t, w, 2, "Dost", 1, pb.CharacterClass_CLASS_ROGUE, 101, 100)
	cast(w, pr, "isik_kalkani", ally.ID)
	want := float64(pr.dv.HealPower) * 2 * 0.45 // kalkan şifa gücüyle
	found := false
	for _, e := range ally.fx.list {
		if e.kind == gamedata.FxShield {
			found = true
			if math.Abs(e.value-want) > 1e-6 {
				t.Fatalf("PvP haritasında kalkan saldırı × 2 × 0.45 = %.1f emmeli, %.1f", want, e.value)
			}
		}
	}
	if !found {
		t.Fatal("Işık Kalkanı konmalı")
	}
}

func TestPvPHealDecayInLongFight(t *testing.T) {
	a := gamedata.IyilestirmeAzalmasi{BaslangicDk: 2, DakikaBasina: 0.06}
	for _, c := range []struct {
		el   time.Duration
		want float64
	}{{0, 0}, {119 * time.Second, 0}, {2 * time.Minute, 0.06}, {179 * time.Second, 0.06}, {3 * time.Minute, 0.12},
		{5*time.Minute + 30*time.Second, 0.24}, {time.Hour, 1}} {
		if got := a.Oran(c.el); math.Abs(got-c.want) > 1e-9 {
			t.Errorf("%v dövüşte azalma %v olmalı, %v", c.el, c.want, got)
		}
	}

	w := detPvPWorld()
	if got := w.data.Genel.PvP.IyilestirmeAzalmasi; got != a {
		t.Fatalf("genel.yaml iyilestirme_azalmasi 2 dk / 0.06 olmalı: %+v", got)
	}
	pr := fighterOf(t, w, 1, "Rahip", 1, pb.CharacterClass_CLASS_PRIEST, 100, 100)
	now := time.Now()
	pr.lastCombat = now
	pr.combatSince = now.Add(-150 * time.Second) // 2,5 dk'dır dövüşte
	if got, want := w.pvpHealMul(pr, now), 0.45*(1-0.06); math.Abs(got-want) > 1e-9 {
		t.Fatalf("2,5 dk'lık dövüşte iyileştirme çarpanı %v olmalı, %v", want, got)
	}
	// Dövüş dışına çıkınca sıfırlanır.
	pr.lastCombat = now.Add(-10 * time.Second)
	w.trackCombat(pr, now)
	if !pr.combatSince.IsZero() || w.pvpHealMul(pr, now) != 0.45 {
		t.Fatal("dövüş dışına çıkınca azalma sıfırlanmalı")
	}
	// Yeni dövüş, ilk vuruş anından sayılır.
	pr.lastCombat = now
	w.trackCombat(pr, now)
	if !pr.combatSince.Equal(now) || w.combatElapsed(pr, now.Add(time.Second)) != time.Second {
		t.Fatal("dövüş başlangıcı ilk vuruş anı olmalı")
	}
}

func TestSpellBreakSilences(t *testing.T) {
	w := detPvPWorld()
	rog := fighterOf(t, w, 1, "Hancer", 1, pb.CharacterClass_CLASS_ROGUE, 100, 100)
	mage := fighterOf(t, w, 2, "Buyucu", 2, pb.CharacterClass_CLASS_MAGE, 101.5, 100)
	cast(w, rog, "buyu_kesen_vurus", mage.ID)
	now := time.Now()
	if !mage.fx.has(gamedata.FxSilence, now) || !mage.fx.has(gamedata.FxSpell, now) {
		t.Fatalf("Büyü Kesen Vuruş susturma ve büyü hasarı azaltması koymalı: %v", mage.Effects)
	}
	if mage.fx.has(gamedata.FxSilence, now.Add(2100*time.Millisecond)) {
		t.Fatal("susturma 2 sn sürmeli")
	}
	mp := mage.MP
	cast(w, mage, "ates_topu", rog.ID)
	if mage.MP != mp || !mage.cooldowns["ates_topu"].IsZero() {
		t.Fatal("susturulmuş büyücü skill kullanamamalı")
	}
	if !gamedata.IsControl(gamedata.FxSilence) {
		t.Fatal("susturma kontrol etkisi sayılmalı (Demir İrade, Arındırma kaldırır)")
	}

	// Susturulmuş savaşçı Demir İrade'yi kullanabilir ve susturmayı kaldırır.
	war := fighterOf(t, w, 3, "Savas", 2, pb.CharacterClass_CLASS_WARRIOR, 101.5, 101)
	cast(w, rog, "buyu_kesen_vurus", war.ID)
	if !war.fx.has(gamedata.FxSilence, time.Now()) {
		t.Fatal("savaşçı susturulmalı")
	}
	cast(w, war, "demir_irade", 0)
	if war.fx.has(gamedata.FxSilence, time.Now()) {
		t.Fatal("Demir İrade susturmayı kaldırmalı")
	}

	// Canavara susturma konmaz (PvE değişmez).
	m := testMonster(w, "kara_ayi", 98.5, 100)
	m.HP, m.MaxHP = 1_000_000, 1_000_000
	cast(w, rog, "buyu_kesen_vurus", m.ID)
	if m.fx.has(gamedata.FxSilence, time.Now()) || !m.fx.has(gamedata.FxSpell, time.Now()) {
		t.Fatal("canavara yalnız büyü hasarı azaltması konmalı, susturma konmamalı")
	}
}

// Kontrol azalması kategorilere ayrı: (a) sersem, don, susturma; (b) kök; (c) kör, yavaş.
func TestControlDiminishingCategories(t *testing.T) {
	w := detPvPWorld()
	dv := &w.data.Genel.Dovus
	cat := func(k string) int { return dv.ControlCategory(k) }
	if cat("sersem") != cat("don") || cat("don") != cat("susturma") || cat("kor") != cat("yavas") ||
		cat("sersem") == cat("kok") || cat("kok") == cat("kor") || cat("sersem") == cat("kor") || cat("zirh") != -1 {
		t.Fatalf("kategoriler yanlış: sersem %d don %d susturma %d kok %d kor %d yavas %d",
			cat("sersem"), cat("don"), cat("susturma"), cat("kok"), cat("kor"), cat("yavas"))
	}

	a := fighterOf(t, w, 1, "Ali", 1, pb.CharacterClass_CLASS_WARRIOR, 100, 100)
	b := fighterOf(t, w, 2, "Elif", 2, pb.CharacterClass_CLASS_MAGE, 101, 100)
	now := time.Now()
	dur := func(se gamedata.SkillEffect) time.Duration {
		if !w.applyEffect(a, &b.Entity, &b.fx, se, now) {
			return 0
		}
		for _, e := range b.fx.list {
			if e.kind == se.Tur {
				return e.until.Sub(now)
			}
		}
		return -1
	}
	clearAll := func() { b.fx.list = nil }
	steps := []struct {
		se   gamedata.SkillEffect
		want time.Duration
		why  string
	}{
		{gamedata.SkillEffect{Tur: "sersem", Sure: 2}, 2 * time.Second, "ilk sersemletme tam"},
		{gamedata.SkillEffect{Tur: "kok", Sure: 3}, 3 * time.Second, "kök sersemletmenin hakkını yemez"},
		{gamedata.SkillEffect{Tur: "yavas", Oran: -0.4, Sure: 6}, 6 * time.Second, "yavaşlatma ayrı kategoride"},
		{gamedata.SkillEffect{Tur: "susturma", Sure: 2}, time.Second, "susturma sersemletmeyle aynı kategoride: yarı"},
		{gamedata.SkillEffect{Tur: "kor", Oran: 0.3, Sure: 3}, 1500 * time.Millisecond, "körlük yavaşlatmadan sonra yarı"},
		{gamedata.SkillEffect{Tur: "don", Sure: 2}, 0, "kategorideki üçüncü işlemez"},
		{gamedata.SkillEffect{Tur: "kok", Sure: 3}, 1500 * time.Millisecond, "ikinci kök yarı"},
	}
	for _, s := range steps {
		clearAll()
		if got := dur(s.se); got != s.want {
			t.Fatalf("%s: %v olmalı, %v", s.why, s.want, got)
		}
	}
	// Canavarda azalma yok.
	m := testMonster(w, "kara_ayi", 98.5, 100)
	for range 3 {
		if !w.applyEffect(a, &m.Entity, &m.fx, gamedata.SkillEffect{Tur: "yavas", Oran: -0.4, Sure: 6}, now) {
			t.Fatal("canavarda yavaşlatma azalmamalı")
		}
	}
}

// Buz Kafesi yer hedefli: kendinden 25 m'ye kadar uzaktaki bir noktaya konur.
func TestIceCageGroundRange(t *testing.T) {
	w := detPvPWorld()
	mage := fighterOf(t, w, 1, "Buyucu", 1, pb.CharacterClass_CLASS_MAGE, 100, 100)
	sk := w.data.Skills["buz_kafesi"]
	if sk.Alan != gamedata.AreaGround || sk.Menzil != 25 || sk.Yaricap != 6 || sk.Bekleme != 30 {
		t.Fatalf("Buz Kafesi: yer hedefli, menzil 25, yarıçap 6, bekleme 30 olmalı: %+v", sk)
	}
	enemy := fighterOf(t, w, 2, "Elif", 2, pb.CharacterClass_CLASS_WARRIOR, 125, 100)
	clear(mage.cooldowns)
	mage.gcdUntil = time.Time{}
	w.handleUseSkill(mage, &pb.UseSkillRequest{SkillId: "buz_kafesi", Point: &pb.Vec2{X: 125, Z: 100}})
	if !enemy.fx.has(gamedata.FxRoot, time.Now()) {
		t.Fatal("25 m'deki noktaya kafes konmalı")
	}
	far := fighterOf(t, w, 3, "Uzak", 2, pb.CharacterClass_CLASS_WARRIOR, 100, 128)
	clear(mage.cooldowns)
	mage.gcdUntil = time.Time{}
	w.handleUseSkill(mage, &pb.UseSkillRequest{SkillId: "buz_kafesi", Point: &pb.Vec2{X: 100, Z: 128}})
	if far.fx.has(gamedata.FxRoot, time.Now()) || !mage.cooldowns["buz_kafesi"].IsZero() {
		t.Fatal("28 m'deki nokta menzil dışı olmalı")
	}
}

// Çevik PvP dengesi (17.12.2026): Gölge Vuruşu oyuncuya 2,0 (× 0,35), canavara 2,5 ve değişmez; Zayıflatan Kesik
// oyuncunun zırhını %25, canavarınkini %40 düşürür.
func TestRogueBalancePvPOnly(t *testing.T) {
	w := detPvPWorld()
	rog := fighterOf(t, w, 1, "Hancer", 1, pb.CharacterClass_CLASS_ROGUE, 100, 100)
	foeP := fighterOf(t, w, 2, "Elif", 2, pb.CharacterClass_CLASS_MAGE, 101.5, 100)
	foeP.HP, foeP.MaxHP = 1_000_000, 1_000_000
	m := testMonster(w, "kara_ayi", 98.5, 100)
	m.HP, m.MaxHP = 1_000_000, 1_000_000
	sk := w.data.Skills["golge_vurusu"]

	// Gölge Vuruşu'nun ek kritiği kapansın ki hasar kesin olsun.
	ek := sk.EkKritik
	sk.EkKritik = 0
	defer func() { sk.EkKritik = ek }()

	raw, _ := rollHit(w.data, w.rng, rog.fighter(), foe{p: foeP}.fighter(), sk.PvpCarpan, 0, "")
	hp := foeP.HP
	cast(w, rog, "golge_vurusu", foeP.ID)
	if got, want := hp-foeP.HP, round35(w, raw); got != want {
		t.Fatalf("Gölge Vuruşu oyuncuya %d vurmalı (pvp_carpan × 0.35), vurdu %d", want, got)
	}
	raw, _ = rollHit(w.data, w.rng, rog.fighter(), foe{m: m}.fighter(), 2.5, 0, "")
	mhp := m.HP
	cast(w, rog, "golge_vurusu", m.ID)
	if got := mhp - m.HP; got != raw {
		t.Fatalf("Gölge Vuruşu canavara değişmeden %d (2.5) vurmalı, vurdu %d", raw, got)
	}
	t.Logf("Gölge Vuruşu: canavara %d (saldırı %d × 2,5 − zırh %d × 0,5), oyuncuya %d", raw, rog.dv.Attack, m.armor, hp-foeP.HP)

	now := time.Now()
	cast(w, rog, "zayiflatan_kesik", foeP.ID)
	cast(w, rog, "zayiflatan_kesik", m.ID)
	if v := foeP.fx.sum(gamedata.FxArmor, now); math.Abs(v+0.25) > 1e-9 {
		t.Fatalf("Zayıflatan Kesik oyuncunun zırhını %%25 düşürmeli: %v", v)
	}
	if v := m.fx.sum(gamedata.FxArmor, now); math.Abs(v+0.4) > 1e-9 {
		t.Fatalf("Zayıflatan Kesik canavarın zırhını %%40 düşürmeli: %v", v)
	}
}

// Çevik zırhı: eşya + Dayanıklılık zırhı × 1,10; buff Defans'ı çarpılmaz.
func TestRogueArmorMultiplier(t *testing.T) {
	w := pvpWorld()
	p := pvpPlayer(t, w, 1, "Hancer", 1, 60, 100, 100)
	p.Class = pb.CharacterClass_CLASS_ROGUE
	w.equipBotGear(p, 60, 7, "")
	w.recalc(p)
	with := p.dv.Armor
	w.data.Classes[pb.CharacterClass_CLASS_ROGUE].ZirhCarpani = 0
	w.recalc(p)
	base := p.dv.Armor
	if want := int32(math.Round(float64(base) * 1.1)); with != want {
		t.Fatalf("Çevik zırhı %d × 1,10 = %d olmalı: %d", base, want, with)
	}
	if lv := w.data.Classes[pb.CharacterClass_CLASS_ROGUE]; p.MaxHP != lv.HP+59*25+p.dv.Stats.Day*w.data.HPDayaniklilik {
		t.Fatalf("hançerli Çevik canı seviye başı 25: %d", p.MaxHP)
	}
}
