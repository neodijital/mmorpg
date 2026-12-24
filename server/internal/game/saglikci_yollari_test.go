package game

import (
	"math"
	"testing"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// Sağlıkçı'nın iki yolu (kurgu 4.1, Yavuz isteği 18.12.2026): takılı topuzun stat şartı Güç ise Atak Sağlıkçısı.

// equipWeapon: silahı takar ve şartını tutacak kadar dağıtılmış puan verir.
func equipWeapon(w *World, p *Player, kod string) {
	it := w.data.Items[kod]
	p.inv.Equip[pb.EquipSlot_EQUIP_WEAPON] = kod
	if need := it.Req.Value - ownStats(w.data, p).Get(it.Req.Stat); need > 0 {
		addToStat(&p.alloc, statTypeOf(it.Req.Stat), need)
	}
	w.recalc(p)
}

func statTypeOf(key string) pb.StatType {
	switch key {
	case "guc":
		return pb.StatType_STAT_STR
	case "cev":
		return pb.StatType_STAT_DEX
	case "zeka":
		return pb.StatType_STAT_INT
	}
	return pb.StatType_STAT_VIT
}

func TestStrMaceHealer(t *testing.T) {
	w := testWorld()
	p := skillUser(t, w, 1, "Rahip", pb.CharacterClass_CLASS_PRIEST, 100, 100)
	d := w.data
	if it := d.Items["trol_sefi_topuzu"]; it.Req.Stat != "guc" || !it.AllowedFor(pb.CharacterClass_CLASS_WARRIOR) ||
		!it.AllowedFor(pb.CharacterClass_CLASS_PRIEST) || d.Items["usta_cekici_topuz"].Req.Stat != "guc" {
		t.Fatal("Grimmaul ve Forgemaul Güç topuzu olmalı, Savaşçı ile Sağlıkçı ortak taşımalı")
	}
	if it := d.Items["karabasan_asasi"]; !it.AllowedFor(pb.CharacterClass_CLASS_MAGE) || !it.AllowedFor(pb.CharacterClass_CLASS_PRIEST) {
		t.Fatal("İblis Asası (Fiendrod) Büyücü ve Sağlıkçı'ya açık kalmalı")
	}

	// Zekâ topuzu: uzak (12 m), saldırı Zekâ'yla.
	equipWeapon(w, p, "kutsal_topuz")
	if r := w.meleeRange(p); r != 12 {
		t.Fatalf("Zekâ topuzunda menzil %v, beklenen 12", r)
	}
	// Güç topuzu: yakın (2,5 m), saldırı Güç'le; şifa gücü yine Zekâ'yla.
	equipWeapon(w, p, "trol_sefi_topuzu")
	if r := w.meleeRange(p); r != 2.5 {
		t.Fatalf("Güç topuzunda menzil %v, beklenen 2,5", r)
	}
	k := d.Genel.Dovus.AnaOzellikCarpani
	atk, _ := PlusStats(d, d.Items["trol_sefi_topuzu"], 0)
	if want := atk + int32(math.Round(float64(p.dv.Stats.Guc)*k)); p.dv.Attack != want {
		t.Errorf("saldırı %d, beklenen silah + Güç × 2 = %d", p.dv.Attack, want)
	}
	if want := atk + int32(math.Round(float64(p.dv.Stats.Zeka)*d.Genel.Sifa.ZekaCarpani)); p.dv.HealPower != want {
		t.Errorf("şifa gücü %d, beklenen silah + Zekâ × 2 = %d", p.dv.HealPower, want)
	}
	p.HP = 1
	cast(w, p, "sifa", 0)
	if got, want := p.HP-1, int32(math.Round(float64(p.dv.HealPower)*d.Skills["sifa"].Carpan)); got != want {
		t.Errorf("Şifa şifa gücüyle %d iyileştirmeli, iyileştirdi %d", want, got)
	}

	// Şartı tutmayan Güç topuzu sayılmaz: menzil yine uzak.
	p.alloc.Guc = 0
	w.recalc(p)
	if r := w.meleeRange(p); r != 12 {
		t.Fatalf("şartı tutmayan Güç topuzunda menzil %v, beklenen 12", r)
	}
}

// Kutsama, Koruma Duası, Toplu Şifa, Kutsal Alan: kendi Zekâ ≥ 2,5 × seviye; eşyadan gelen Zekâ sayılmaz.
func TestIntRequirementSkills(t *testing.T) {
	w := testWorld()
	p := skillUser(t, w, 1, "Rahip", pb.CharacterClass_CLASS_PRIEST, 100, 100)
	for _, kod := range []string{"kutsama", "koruma_duasi", "toplu_sifa", "kutsal_alan"} {
		if !w.data.Skills[kod].ZekaSarti {
			t.Errorf("%s Zekâ şartlı olmalı", kod)
		}
	}
	if w.data.Genel.Sifa.IntReq(w.data.Skills["kutsama"], 60) != 150 {
		t.Fatal("60. seviyede şart 150 Zekâ olmalı")
	}
	p.alloc.Zeka -= 1                                    // 149
	p.inv.Equip[pb.EquipSlot_EQUIP_RING1] = "kam_yuzugu" // +5 Zekâ: sayılmamalı
	w.recalc(p)
	mp := p.MP
	cast(w, p, "kutsama", 0)
	if p.fx.has(gamedata.FxSifaciCan, time.Now()) || p.MP != mp {
		t.Fatal("Zekâ 149 iken Kutsama çalışmamalı, MP harcanmamalı")
	}
	p.alloc.Zeka++
	cast(w, p, "kutsama", 0)
	if !p.fx.has(gamedata.FxSifaciCan, time.Now()) {
		t.Fatal("Zekâ 150 ile Kutsama çalışmalı")
	}
}

// Kutsal Darbe ve Arındıran Vuruş yalnız Güç topuzuyla, yakın ve fiziksel; buff silmez.
func TestStrMaceSkills(t *testing.T) {
	w := detPvPWorld()
	p := fighterOf(t, w, 1, "Rahip", 1, pb.CharacterClass_CLASS_PRIEST, 100, 100)
	foe := fighterOf(t, w, 2, "Elif", 2, pb.CharacterClass_CLASS_WARRIOR, 101.5, 100)
	now := time.Now()
	w.applyEffect(nil, &foe.Entity, &foe.fx, gamedata.SkillEffect{Tur: gamedata.FxScCan, Sure: 3600}, now)
	w.applyEffect(nil, &foe.Entity, &foe.fx, gamedata.SkillEffect{Tur: gamedata.FxScAtak, Sure: 3600}, now)
	for _, kod := range []string{"kutsal_darbe", "arindiran_vurus"} {
		sk := w.data.Skills[kod]
		if sk.SilahStat != "guc" || sk.Element != "" || sk.Menzil != 2.5 {
			t.Fatalf("%s: Güç topuzu şartlı, fiziksel ve yakın olmalı", kod)
		}
	}
	equipWeapon(w, p, "kutsal_topuz")
	p.MP = 1000
	hp := foe.HP
	cast(w, p, "kutsal_darbe", foe.ID)
	if foe.HP != hp || p.MP != 1000 {
		t.Fatal("Zekâ topuzuyla Kutsal Darbe çalışmamalı, MP harcanmamalı")
	}
	equipWeapon(w, p, "trol_sefi_topuzu")
	raw, _ := rollHit(w.data, w.rng, p.fighter(), foe.fighter(), 4.2, 0, "")
	cast(w, p, "kutsal_darbe", foe.ID)
	if got, want := hp-foe.HP, round35(w, raw); got != want {
		t.Fatalf("Kutsal Darbe saldırı × 4,2 fiziksel = %d vurmalı (PvP çarpanıyla), vurdu %d", want, got)
	}
	cast(w, p, "arindiran_vurus", foe.ID)
	if foe.HP >= hp-round35(w, raw) {
		t.Fatal("Arındıran Vuruş vurmalı")
	}
	if !foe.fx.has(gamedata.FxScCan, time.Now()) || !foe.fx.has(gamedata.FxScAtak, time.Now()) {
		t.Fatal("saldırı skill'leri buff silmemeli")
	}
	// Uzaktan çalışmaz (yakın).
	foe.X = 108
	hp = foe.HP
	cast(w, p, "kutsal_darbe", foe.ID)
	if foe.HP != hp {
		t.Fatal("Kutsal Darbe 8 m'den vurmamalı")
	}
}

// Büyü Bozma: can ve defans veren bütün buff'lar 60 sn etkisiz; kalan süreleri durur ve kaldığı yerden devam eder.
// Atak SC'ye dokunmaz; hiçbir SC boşa gitmez.
func TestSpellbreakPausesBuffs(t *testing.T) {
	w := detPvPWorld()
	pr := fighterOf(t, w, 1, "Rahip", 1, pb.CharacterClass_CLASS_PRIEST, 100, 100)
	foe := fighterOf(t, w, 2, "Elif", 2, pb.CharacterClass_CLASS_WARRIOR, 105, 100)
	sk := w.data.Skills["buyu_bozma"]
	if !sk.BuffBozma || sk.Seviye != 30 || w.data.Genel.Buff.BozmaSureSn != 60 {
		t.Fatal("Büyü Bozma 30. seviye, 60 sn olmalı")
	}

	// Buff'sız hedef: çalışmaz, MP harcanmaz.
	pr.MP = 1000
	cast(w, pr, "buyu_bozma", foe.ID)
	if pr.MP != 1000 {
		t.Fatal("hedefte buff yokken MP harcanmamalı")
	}

	now := time.Now()
	for _, fx := range []string{gamedata.FxScCan, gamedata.FxSifaciDefans, gamedata.FxScAtak} {
		w.applyEffect(nil, &foe.Entity, &foe.fx, gamedata.SkillEffect{Tur: fx, Sure: 1800}, now)
	}
	w.recalc(foe)
	foe.HP = foe.MaxHP
	maxHP, armor := foe.MaxHP, foe.dv.Armor
	left := func(kind string) time.Duration {
		for _, e := range foe.fx.list {
			if e.kind == kind {
				return time.Until(e.until)
			}
		}
		return -1
	}
	before := left(gamedata.FxScCan)

	cast(w, pr, "buyu_bozma", foe.ID)
	if pr.MP != 1000-sk.MP {
		t.Fatal("Büyü Bozma MP harcamalı")
	}
	now = time.Now()
	buff := w.data.Genel.Buff
	if foe.MaxHP != maxHP-buff.Can || foe.dv.Armor != armor-buff.Defans || foe.HP != foe.MaxHP {
		t.Fatalf("can ve defans buff'ları etkisiz olmalı: can %d → %d, defans %d → %d", maxHP, foe.MaxHP, armor, foe.dv.Armor)
	}
	if foe.fx.has(gamedata.FxScCan, now) || foe.fx.has(gamedata.FxSifaciDefans, now) || !foe.fx.has(gamedata.FxScAtak, now) {
		t.Fatal("Can SC ve Şifacı Defans etkisiz, Atak SC işler olmalı")
	}
	if got := left(gamedata.FxScCan); math.Abs((got - before - time.Minute).Seconds()) > 1 {
		t.Fatalf("kalan süre bozma süresi kadar ileri gitmeli: %v → %v", before, got)
	}
	if len(foe.Effects) != 3 || len(foe.EffectPaused) != 3 {
		t.Fatalf("etkisiz buff'lar listede kalmalı ve istemciye gri gitmeli: %v %v", foe.Effects, foe.EffectPaused)
	}
	// Sıra: sc_atak, sc_can, sifaci_defans. Atak işler (0), ötekiler ~60 sn etkisiz.
	if ps := w.playerStateMsg(foe).GetPlayerState(); len(ps.EffectPausedMs) != 3 || ps.EffectPausedMs[0] != 0 ||
		ps.EffectPausedMs[1] < 59_000 || ps.EffectPausedMs[2] < 59_000 {
		t.Fatalf("PlayerState.effect_paused_ms: %v", ps.EffectPausedMs)
	}

	// Etkisizken aynı tipten SC ve Şifacı buff'ı basılamaz; parşömen harcanmaz.
	foe.inv.Add(w.data, "can_sc", 1)
	w.handleUseItem(foe, &pb.UseItemRequest{Slot: slotOf(foe, "can_sc")})
	if foe.inv.Count("can_sc") != 1 {
		t.Fatal("Can SC etkisizken yeni Can SC harcanmamalı")
	}
	// İkinci Büyü Bozma: etkisiz bırakılacak can/defans buff'ı yok.
	mp := pr.MP
	cast(w, pr, "buyu_bozma", foe.ID)
	if pr.MP != mp {
		t.Fatal("bütün can/defans buff'ları etkisizken MP harcanmamalı")
	}

	// 60 sn sonra: buff'lar kaldığı yerden sürer, azami can geri gelir, can bedavadan dolmaz.
	for i := range foe.fx.list {
		if !foe.fx.list[i].paused.IsZero() {
			shift := time.Until(foe.fx.list[i].paused) + time.Millisecond
			foe.fx.list[i].paused = foe.fx.list[i].paused.Add(-shift)
			foe.fx.list[i].until = foe.fx.list[i].until.Add(-shift)
		}
	}
	foe.fx.resumeAt = time.Now().Add(-time.Millisecond)
	hp := foe.HP
	w.updatePlayerEffects(foe, time.Now())
	if foe.MaxHP != maxHP || foe.dv.Armor != armor || foe.HP != hp {
		t.Fatalf("buff'lar geri gelmeli (can %d/%d, defans %d), can dolmamalı (%d → %d)", foe.MaxHP, maxHP, foe.dv.Armor, hp, foe.HP)
	}
	if got := left(gamedata.FxScCan); math.Abs((got - before).Seconds()) > 1 {
		t.Fatalf("kalan süre bozmadan önceki gibi olmalı: %v, şimdi %v", before, got)
	}
	if foe.EffectPaused != nil {
		t.Fatal("geri gelince simge gri kalmamalı")
	}

	// Canavara çalışmaz.
	m := testMonster(w, "kara_ayi", 104, 100)
	mp = pr.MP
	cast(w, pr, "buyu_bozma", m.ID)
	if pr.MP != mp {
		t.Fatal("Büyü Bozma canavara çalışmamalı")
	}
}
