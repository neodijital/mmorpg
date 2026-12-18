package game

import (
	"math"
	"testing"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// Buff katmanı (Yavuz isteği 17.12.2026; genel.yaml → buff): SC'ler ve Şifacı'nın Can/Defans buff'ları.

// readScroll: çantaya SC koyup kullanır.
func readScroll(t *testing.T, w *World, p *Player, kod string) {
	t.Helper()
	if p.inv.Add(w.data, kod, 1) != 1 {
		t.Fatalf("%s çantaya konamadı", kod)
	}
	for i, s := range p.inv.Slots {
		if s.ID == kod {
			w.handleUseItem(p, &pb.UseItemRequest{Slot: int32(i)})
			return
		}
	}
}

func countItem(p *Player, kod string) int {
	n := 0
	for _, s := range p.inv.Slots {
		if s.ID == kod {
			n += s.Count
		}
	}
	return n
}

func TestBuffConfig(t *testing.T) {
	b := testWorld().data.Genel.Buff
	if b.ScSureDk != 60 || b.SkillSureDk != 10 || b.AtakOrani != 0.10 || b.Can != 1800 || b.Defans != 150 {
		t.Fatalf("genel.yaml buff: SC 60 dk, Şifacı 10 dk, %%10, 1800 can, 150 defans olmalı: %+v", b)
	}
	if b.Duration(gamedata.FxScCan) != 3600 || b.Duration(gamedata.FxScAtak) != 3600 || b.Duration(gamedata.FxSifaciDefans) != 600 {
		t.Fatalf("süreler: SC 3600 sn, Şifacı 600 sn olmalı")
	}
	d := testWorld().data
	for kod, fx := range map[string]string{"atak_sc": gamedata.FxScAtak, "defans_sc": gamedata.FxScDefans, "can_sc": gamedata.FxScCan} {
		it := d.Items[kod]
		if it == nil || !it.IsBuffScroll() || it.Buff != fx || it.Yigin < 100 || it.Dukkanda {
			t.Fatalf("%s: tur sc, buff %s, yığılır, dükkânda yok olmalı: %+v", kod, fx, it)
		}
	}
}

func TestScrollsStackAllThreeAndExpire(t *testing.T) {
	w := detPvPWorld()
	p := fighterOf(t, w, 1, "Ali", 1, pb.CharacterClass_CLASS_WARRIOR, 100, 100)
	hp0, arm0, max0 := p.HP, p.dv.Armor, p.MaxHP
	readScroll(t, w, p, "atak_sc")
	readScroll(t, w, p, "defans_sc")
	readScroll(t, w, p, "can_sc")
	now := time.Now()
	for _, fx := range []string{gamedata.FxScAtak, gamedata.FxScDefans, gamedata.FxScCan} {
		if !p.fx.has(fx, now) {
			t.Fatalf("%s üstünde olmalı: %v", fx, p.Effects)
		}
	}
	if p.MaxHP != max0+1800 || p.HP != hp0+1800 || p.dv.Armor != arm0+150 {
		t.Fatalf("Can SC +1800 azami ve can, Defans SC +150 defans: azami %d→%d, can %d→%d, defans %d→%d",
			max0, p.MaxHP, hp0, p.HP, arm0, p.dv.Armor)
	}
	if countItem(p, "atak_sc")+countItem(p, "defans_sc")+countItem(p, "can_sc") != 0 {
		t.Fatal("kullanılan SC çantadan düşmeli")
	}
	if len(p.EffectEnds) == 0 || p.EffectEnds[0].Sub(now) < 3599*time.Second || p.EffectEnds[0].Sub(now) > 3600*time.Second {
		t.Fatalf("süre 60 dk olmalı (istemciye kalan süre gider): %v", p.EffectEnds)
	}
	// Aynı SC'yi tekrar okumak üst üste bindirmez, süreyi yeniler.
	readScroll(t, w, p, "can_sc")
	if p.MaxHP != max0+1800 {
		t.Fatalf("aynı SC iki kez binmemeli: azami can %d", p.MaxHP)
	}
	// 10 dk'da durur, 60 dk dolunca düşer, azami can geri iner.
	if !p.fx.has(gamedata.FxScCan, now.Add(601*time.Second)) {
		t.Fatal("SC 10 dk sonra hâlâ üstte olmalı")
	}
	w.updatePlayerEffects(p, now.Add(3601*time.Second))
	if p.fx.has(gamedata.FxScCan, now.Add(3601*time.Second)) || p.MaxHP != max0 || p.HP > p.MaxHP || p.dv.Armor != arm0 {
		t.Fatalf("60 dk sonra buff'lar düşmeli: azami %d, defans %d", p.MaxHP, p.dv.Armor)
	}
}

func TestAttackScrollOnlyPhysical(t *testing.T) {
	w := detPvPWorld()
	war := fighterOf(t, w, 1, "Savas", 1, pb.CharacterClass_CLASS_WARRIOR, 100, 100)
	mage := fighterOf(t, w, 2, "Buyucu", 1, pb.CharacterClass_CLASS_MAGE, 100, 102)
	m := testMonster(w, "kara_ayi", 98.5, 100)
	m.HP, m.MaxHP = 1_000_000, 1_000_000

	phys := func() int32 {
		v, _ := rollHit(w.data, w.rng, war.fighter(), m.fighter(), 1.8, 0, "")
		return v
	}
	spell := func() int32 {
		v, _ := rollHit(w.data, w.rng, mage.fighter(), m.fighter(), 1.8, 0, gamedata.ElemFire)
		return v
	}
	p0, s0 := phys(), spell()
	readScroll(t, w, war, "atak_sc")
	readScroll(t, w, mage, "atak_sc")
	want := float64(war.dv.Attack)*1.8*1.1 - float64(m.fighter().Armor)*w.data.Genel.Dovus.ZirhEtkisi
	if got := phys(); got <= p0 || math.Abs(float64(got)-want) > 1 {
		t.Fatalf("Atak SC fiziksel vuruşu %%10 artırmalı: %d → %d (beklenen %.0f)", p0, got, want)
	}
	if got := spell(); got != s0 {
		t.Fatalf("Atak SC büyü hasarını artırmamalı: %d → %d", s0, got)
	}
}

func TestBuffsDropOnDeath(t *testing.T) {
	w := detPvPWorld()
	p := fighterOf(t, w, 1, "Ali", 1, pb.CharacterClass_CLASS_WARRIOR, 100, 100)
	max0 := p.MaxHP
	readScroll(t, w, p, "atak_sc")
	readScroll(t, w, p, "can_sc")
	readScroll(t, w, p, "defans_sc")
	pr := fighterOf(t, w, 2, "Rahip", 1, pb.CharacterClass_CLASS_PRIEST, 102, 100)
	cast(w, pr, "koruma_duasi", p.ID) // Defans SC'li hedefe basılmaz
	q := fighterOf(t, w, 3, "Veli", 1, pb.CharacterClass_CLASS_WARRIOR, 101, 100)
	cast(w, pr, "kutsama", q.ID)
	w.killPlayer(q)
	if len(q.fx.list) != 0 {
		t.Fatalf("ölünce Şifacı buff'ı da düşmeli: %v", q.fx.list)
	}
	w.killPlayer(p)
	if len(p.fx.list) != 0 || p.MaxHP != max0 {
		t.Fatalf("ölünce bütün buff'lar düşmeli, azami can %d olmalı: %d %v", max0, p.MaxHP, p.fx.list)
	}
	// Ölüyken SC okunmaz, harcanmaz.
	readScroll(t, w, p, "can_sc")
	if countItem(p, "can_sc") != 1 || p.fx.has(gamedata.FxScCan, time.Now()) {
		t.Fatal("ölüyken SC kullanılmamalı")
	}
}

// Aynı tip üst üste binmez: en yüksek kalır, eşitse yenisi süreyi yeniler.
func TestSameTypeBuffsDoNotStack(t *testing.T) {
	var fx effects
	now := time.Now()
	add := func(kind string, v float64, d time.Duration) bool {
		return fx.addBuff(effect{kind: kind, value: v, until: now.Add(d)}, now)
	}
	if !add(gamedata.FxScCan, 1800, time.Minute) || !add(gamedata.FxScAtak, 0.1, time.Minute) {
		t.Fatal("ilk buff'lar eklenmeli")
	}
	if !add(gamedata.FxSifaciCan, 1800, 10*time.Minute) {
		t.Fatal("eşit değerde Şifacı buff'ı SC'nin yerine geçmeli (süre yenilenir)")
	}
	if fx.has(gamedata.FxScCan, now) || fx.buffSum(gamedata.BuffCan, now) != 1800 {
		t.Fatalf("can tipinde tek buff kalmalı: %+v", fx.list)
	}
	if add(gamedata.FxScCan, 1000, time.Minute) {
		t.Fatal("daha zayıf aynı tip buff eklenmemeli")
	}
	if !add(gamedata.FxScCan, 2000, time.Minute) || fx.has(gamedata.FxSifaciCan, now) {
		t.Fatal("daha güçlüsü eskisinin yerine geçmeli")
	}
	if fx.buffSum(gamedata.BuffAtak, now) != 0.1 {
		t.Fatal("Atak SC'ye dokunulmamalı")
	}
}

func TestScrollRefusedWhenStrongerSameType(t *testing.T) {
	w := detPvPWorld()
	p := fighterOf(t, w, 1, "Ali", 1, pb.CharacterClass_CLASS_WARRIOR, 100, 100)
	p.fx.addBuff(effect{kind: gamedata.FxSifaciCan, value: 5000, until: time.Now().Add(time.Minute)}, time.Now())
	readScroll(t, w, p, "can_sc")
	if countItem(p, "can_sc") != 1 {
		t.Fatal("daha güçlü aynı tip buff varken SC harcanmamalı")
	}
}

func TestGMGivesScrolls(t *testing.T) {
	w := testWorld()
	p := skillUser(t, w, 1, "Yavuz", pb.CharacterClass_CLASS_WARRIOR, 100, 100)
	p.gm = true
	w.handleGMCommand(p, "/ver sc 50")
	for _, k := range []string{"atak_sc", "defans_sc", "can_sc"} {
		if countItem(p, k) != 50 {
			t.Fatalf("/ver sc 50: %s 50 tane olmalı, %d", k, countItem(p, k))
		}
	}
}

// Şifacı: Kutsama (Can buff'ı) ve Koruma Duası (Defans buff'ı) SC'lerle aynı değerde, aynı tipte üst üste binmez.
func TestPriestBuffsMatchScrolls(t *testing.T) {
	w := detPvPWorld()
	pr := fighterOf(t, w, 1, "Rahip", 1, pb.CharacterClass_CLASS_PRIEST, 100, 100)
	ally := fighterOf(t, w, 2, "Dost", 1, pb.CharacterClass_CLASS_WARRIOR, 103, 100)
	b := w.data.Genel.Buff
	for kod, fx := range map[string]string{"kutsama": gamedata.FxSifaciCan, "koruma_duasi": gamedata.FxSifaciDefans} {
		sk := w.data.Skills[kod]
		if sk == nil || sk.Class != pb.CharacterClass_CLASS_PRIEST || len(sk.Etkiler) != 1 || sk.Etkiler[0].Tur != fx ||
			sk.Etkiler[0].Sure != b.SkillSureDk*60 || sk.TargetKind() != "dost" {
			t.Fatalf("%s: Şifacı'nın dosta %s buff'ı (%v dk) olmalı: %+v", kod, fx, b.SkillSureDk, sk)
		}
	}
	// Şifacı'nın atak buff'ı yok.
	for _, sk := range w.data.SkillsByClass[pb.CharacterClass_CLASS_PRIEST] {
		for _, e := range sk.Etkiler {
			if e.Tur == gamedata.FxScAtak || (e.Tur == gamedata.FxAttack && e.Oran > 0) {
				t.Fatalf("Şifacı atak buff'ı veremez: %s", sk.Kod)
			}
		}
	}

	max0, arm0 := ally.MaxHP, ally.dv.Armor
	cast(w, pr, "kutsama", ally.ID)
	cast(w, pr, "koruma_duasi", ally.ID)
	now := time.Now()
	if ally.MaxHP != max0+b.Can || ally.dv.Armor != arm0+b.Defans {
		t.Fatalf("Kutsama +%d can, Koruma Duası +%d defans: azami %d → %d, defans %d → %d", b.Can, b.Defans, max0, ally.MaxHP, arm0, ally.dv.Armor)
	}
	// Şifacı buff'ları 10 dk sürer.
	if len(ally.EffectEnds) != 2 || ally.EffectEnds[0].Sub(now) < 599*time.Second || ally.EffectEnds[0].Sub(now) > 600*time.Second {
		t.Fatalf("Şifacı buff'ı 10 dk sürmeli: %v", ally.EffectEnds)
	}
	w.updatePlayerEffects(ally, now.Add(601*time.Second))
	if len(ally.fx.list) != 0 || ally.MaxHP != max0 || ally.dv.Armor != arm0 {
		t.Fatalf("10 dk sonra Şifacı buff'ları düşmeli: %v", ally.fx.list)
	}
}

// errorClient: oyuncuya yeni bir test bağlantısı takar; gelen hata mesajlarını okumak için.
func errorClient(t *testing.T, p *Player) *testClient {
	tc := newTestClient(t)
	p.conn = tc.conn
	return tc
}

// gotError: kuyruktaki paketlerde bu hata mesajı var mı.
func gotError(tc *testClient, msg string) bool {
	for {
		select {
		case env := <-tc.in:
			if e := env.GetError(); e != nil && e.Message == msg {
				return true
			}
		case <-time.After(200 * time.Millisecond):
			return false
		}
	}
}

const (
	msgTargetHasScroll = "Hedefte parşömen etkisi var, buff verilemedi"
	msgHasPriestBuff   = "Üzerinde Şifacı buff'ı var, parşömen kullanılamadı"
)

// Hedefte aynı türden SC varken Şifacı buff'ı basılmaz: uyarı çıkar, MP ve bekleme harcanmaz, SC kalır
// (Yavuz isteği 18.12.2026). Düello SC'leri de aynı türden sayılır.
func TestScrollBlocksPriestBuff(t *testing.T) {
	cases := []struct{ scroll, skill, scFx string }{
		{"can_sc", "kutsama", gamedata.FxScCan},
		{"defans_sc", "koruma_duasi", gamedata.FxScDefans},
		{"duello_can_sc", "kutsama", gamedata.FxScCan},
		{"duello_defans_sc", "koruma_duasi", gamedata.FxScDefans},
	}
	for _, c := range cases {
		w := detPvPWorld()
		pr := fighterOf(t, w, 1, "Rahip", 1, pb.CharacterClass_CLASS_PRIEST, 100, 100)
		ally := fighterOf(t, w, 2, "Dost", 1, pb.CharacterClass_CLASS_WARRIOR, 103, 100)
		readScroll(t, w, ally, c.scroll)
		before := ally.fx.buffSum(gamedata.BuffGroup(c.scFx), time.Now())
		tc := errorClient(t, pr)
		mp := pr.MP
		cast(w, pr, c.skill, ally.ID)
		if !gotError(tc, msgTargetHasScroll) {
			t.Fatalf("%s → %s: Şifacı'ya uyarı gitmeli", c.scroll, c.skill)
		}
		if pr.MP != mp || !pr.cooldowns[c.skill].IsZero() || !pr.gcdUntil.IsZero() {
			t.Fatalf("%s → %s: MP ve bekleme harcanmamalı (MP %d → %d, bekleme %v)", c.scroll, c.skill, mp, pr.MP, pr.cooldowns[c.skill])
		}
		if !ally.fx.has(c.scFx, time.Now()) || ally.fx.buffSum(gamedata.BuffGroup(c.scFx), time.Now()) != before ||
			ally.fx.has(gamedata.BuffLockedBy(c.scFx), time.Now()) {
			t.Fatalf("%s → %s: SC kalmalı, Şifacı buff'ı eklenmemeli: %v", c.scroll, c.skill, ally.Effects)
		}
	}
}

// Üzerinde aynı türden Şifacı buff'ı varken SC okunmaz: uyarı çıkar, parşömen çantada kalır, buff silinmez.
func TestPriestBuffBlocksScroll(t *testing.T) {
	cases := []struct{ skill, scroll, priestFx string }{
		{"kutsama", "can_sc", gamedata.FxSifaciCan},
		{"koruma_duasi", "defans_sc", gamedata.FxSifaciDefans},
		{"kutsama", "duello_can_sc", gamedata.FxSifaciCan},
		{"koruma_duasi", "duello_defans_sc", gamedata.FxSifaciDefans},
	}
	for _, c := range cases {
		w := detPvPWorld()
		pr := fighterOf(t, w, 1, "Rahip", 1, pb.CharacterClass_CLASS_PRIEST, 100, 100)
		ally := fighterOf(t, w, 2, "Dost", 1, pb.CharacterClass_CLASS_WARRIOR, 103, 100)
		cast(w, pr, c.skill, ally.ID)
		max0, arm0 := ally.MaxHP, ally.dv.Armor
		tc := errorClient(t, ally)
		readScroll(t, w, ally, c.scroll)
		if !gotError(tc, msgHasPriestBuff) {
			t.Fatalf("%s → %s: oyuncuya uyarı gitmeli", c.skill, c.scroll)
		}
		if countItem(ally, c.scroll) != 1 {
			t.Fatalf("%s → %s: parşömen çantadan düşmemeli", c.skill, c.scroll)
		}
		if !ally.fx.has(c.priestFx, time.Now()) || ally.MaxHP != max0 || ally.dv.Armor != arm0 {
			t.Fatalf("%s → %s: Şifacı buff'ı silinmemeli, değerler değişmemeli: %v", c.skill, c.scroll, ally.Effects)
		}
	}
}

// Atak SC'nin Şifacı karşılığı yok: Kutsama ve Koruma Duası üstteyken de okunur; öbür kilitler türe göredir
// (Can buff'ı Defans SC'yi, Defans buff'ı Can SC'yi engellemez).
func TestAttackScrollNeverBlocked(t *testing.T) {
	w := detPvPWorld()
	pr := fighterOf(t, w, 1, "Rahip", 1, pb.CharacterClass_CLASS_PRIEST, 100, 100)
	ally := fighterOf(t, w, 2, "Dost", 1, pb.CharacterClass_CLASS_WARRIOR, 103, 100)
	other := fighterOf(t, w, 3, "Oteki", 1, pb.CharacterClass_CLASS_WARRIOR, 101, 100)
	cast(w, pr, "kutsama", ally.ID)
	cast(w, pr, "koruma_duasi", ally.ID)
	readScroll(t, w, ally, "atak_sc")
	if countItem(ally, "atak_sc") != 0 || !ally.fx.has(gamedata.FxScAtak, time.Now()) {
		t.Fatal("Atak SC Şifacı buff'ları üstteyken de okunmalı")
	}
	cast(w, pr, "kutsama", other.ID)
	readScroll(t, w, other, "defans_sc")
	if !other.fx.has(gamedata.FxScDefans, time.Now()) || !other.fx.has(gamedata.FxSifaciCan, time.Now()) {
		t.Fatalf("Kutsama Defans SC'yi engellememeli: %v", other.Effects)
	}
	cast(w, pr, "koruma_duasi", ally.ID) // aynı türden Şifacı buff'ı yenilenebilir
	if !ally.fx.has(gamedata.FxSifaciDefans, time.Now()) {
		t.Fatal("Şifacı kendi buff'ını yenileyebilmeli")
	}
}

// Savaş Narası ile Atak SC üst üste binmez: ikisi birlikteyken fiziksel saldırı yalnız %10 artar; Narası Atak SC'li
// oyuncuya da basılır, hiçbir şey silinmez (Yavuz isteği 18.12.2026).
func TestWarCryAndAttackScrollDoNotStack(t *testing.T) {
	w := detPvPWorld()
	war := fighterOf(t, w, 1, "Savas", 1, pb.CharacterClass_CLASS_WARRIOR, 100, 100)
	ally := fighterOf(t, w, 2, "Dost", 1, pb.CharacterClass_CLASS_WARRIOR, 102, 100)
	m := testMonster(w, "kara_ayi", 98.5, 100)
	m.HP, m.MaxHP = 1_000_000, 1_000_000
	phys := func(p *Player) float64 {
		f := p.fighter()
		return float64(f.Attack) * f.PhysMul
	}
	base := phys(ally)
	want := base * 1.1
	readScroll(t, w, ally, "atak_sc")
	if got := phys(ally); math.Abs(got-want) > 1 {
		t.Fatalf("yalnız Atak SC: %.0f → %.0f (beklenen %.0f)", base, got, want)
	}
	tc := errorClient(t, war)
	cast(w, war, "savas_narasi", 0)
	if gotError(tc, msgTargetHasScroll) || gotError(tc, msgHasPriestBuff) {
		t.Fatal("Narası için uyarı çıkmamalı")
	}
	now := time.Now()
	if !ally.fx.has(gamedata.FxScAtak, now) || ally.fx.sumPos(gamedata.FxAttack, now) == 0 {
		t.Fatalf("Narası Atak SC'li oyuncuya basılmalı, ikisi de üstte kalmalı: %v", ally.Effects)
	}
	if got := phys(ally); math.Abs(got-want) > 1 {
		t.Fatalf("Narası + Atak SC: fiziksel saldırı %%10'u geçmemeli: %.0f → %.0f (beklenen %.0f)", base, got, want)
	}
	if got := phys(war); math.Abs(got-want) > 1 {
		t.Fatalf("yalnız Narası: %.0f (beklenen %.0f)", got, want)
	}
	// Narası bitince Atak SC yine %10 verir.
	later := now.Add(21 * time.Second)
	if f := ally.fx.buffSum(gamedata.BuffAtak, later) - ally.fx.sumPos(gamedata.FxAttack, later); math.Abs(f-0.1) > 1e-9 {
		t.Fatalf("Narası düşünce Atak SC'nin %%10'u kalmalı: %v", f)
	}
	// Vuruş hesabında da aynı: Narası + Atak SC'li vuruş yalnız Narası'lı vuruşa eşit.
	a, _ := rollHit(w.data, w.rng, ally.fighter(), m.fighter(), 1.8, 0, "")
	b, _ := rollHit(w.data, w.rng, war.fighter(), m.fighter(), 1.8, 0, "")
	if a != b {
		t.Fatalf("Narası + Atak SC (%d) ile yalnız Narası (%d) aynı vurmalı", a, b)
	}
}

// Test botları: buff'lı modda SC okur, Şifacı botu dostlarına Can/Defans buff'ı verir; buff'sız modda hiçbiri.
func TestBotsBuffMode(t *testing.T) {
	w, gm := botWorld(t)
	w.data.Genel.GM.TestBotlari.Buff = true
	w.handleBotCommand(gm, []string{"buffli"})
	now := time.Now()
	for _, b := range w.testBots {
		if b.fx.buffSum(gamedata.BuffAtak, now) == 0 || b.fx.buffSum(gamedata.BuffCan, now) == 0 || b.fx.buffSum(gamedata.BuffDefans, now) == 0 {
			t.Fatalf("%s üç SC'yi de okumalı: %v", b.Name, b.Effects)
		}
	}
	// Şifacı botu SC'si olmayan dosta Can buff'ı verir.
	var pr *Player
	for _, b := range w.testBots {
		if b.bot.friendly && b.Class == pb.CharacterClass_CLASS_PRIEST {
			pr = b
		}
	}
	gm.X, gm.Z = pr.X+2, pr.Z
	w.botsPaused = false
	h := w.pvpMap(pr.X, pr.Z)
	if !w.botBuffAllies(pr, h, time.Now()) || !gm.fx.has(gamedata.FxSifaciCan, time.Now()) {
		t.Fatalf("Şifacı botu GM'e Can buff'ı vermeli: %v", gm.Effects)
	}

	w.handleBotCommand(gm, []string{"buffsuz"})
	for _, b := range w.testBots {
		if len(b.fx.list) != 0 || countItem(b, "can_sc") != 0 {
			t.Fatalf("buff'sız botta buff/SC olmamalı: %s %v", b.Name, b.Effects)
		}
	}
	for _, b := range w.testBots {
		if b.Class == pb.CharacterClass_CLASS_PRIEST && w.botBuffAllies(b, h, time.Now()) {
			t.Fatal("buff'sız modda Şifacı botu buff vermemeli")
		}
	}
}
