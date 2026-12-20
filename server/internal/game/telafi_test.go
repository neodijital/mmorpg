package game

import (
	"testing"
	"time"

	"mmo/internal/pb"
)

// Ana skill ve telafi (Yavuz isteği 20.12.2026): saniyede bir basılan ana skill'in saniyedeki hasarı eski
// beklemeli hâliyle aynı kalır; başka bir skill basmak kaybettirdiği ana vuruşu telafi olarak geri verir.

func telafiWorld() *World {
	w := detPvPWorld()
	w.data.Genel.Dovus.TelafiSuresi = 3
	return w
}

// 4 sn'de 1 × 1,8'lik Güçlü Darbe ile 20 × 0,09'luk (zırh payı 1/20) Güçlü Darbe zırhlı canavara aynı vurur.
func TestAnaSkillSameDamagePerSecond(t *testing.T) {
	w := detPvPWorld()
	war := fighterOf(t, w, 1, "Savas", 1, pb.CharacterClass_CLASS_WARRIOR, 100, 100)
	m := testMonster(w, "kara_ayi", 101.5, 100)
	m.HP, m.MaxHP = 1_000_000, 1_000_000
	def := foe{m: m}.fighter()
	if def.Armor == 0 {
		t.Fatal("sınama için zırhlı canavar gerekli")
	}
	old, _ := rollHit(w.data, w.rng, war.fighter(), def, 1.8, 0, "")
	hp, mp := m.HP, war.MP
	for range 20 {
		cast(w, war, "guclu_darbe", m.ID)
	}
	if got := hp - m.HP; got < old-10 || got > old+10 { // vuruş başına yuvarlama payı
		t.Fatalf("20 Güçlü Darbe eski tek vuruşa (%d) eşit olmalı, vurdu %d", old, got)
	}
	if spent := mp - war.MP; spent != 8 {
		t.Fatalf("20 Güçlü Darbe (4 sn) eskisi gibi 8 MP harcamalı: %d", spent)
	}
	if lock := war.gcdUntil.Sub(time.Now()).Seconds(); lock > 0.21 {
		t.Fatalf("ana skill yalnız 0,2 sn kilitlemeli: %.2f", lock)
	}
}

// Ana skill dışındaki hasar skill'i kendi vuruşuna bir ana vuruş ekler.
func TestTelafiOnDamageSkill(t *testing.T) {
	w := telafiWorld()
	war := fighterOf(t, w, 1, "Savas", 1, pb.CharacterClass_CLASS_WARRIOR, 100, 100)
	m := testMonster(w, "kara_ayi", 101.5, 100)
	m.HP, m.MaxHP = 1_000_000, 1_000_000
	def := foe{m: m}.fighter()
	ana := w.data.Skills["guclu_darbe"]
	own, _ := rollHit(w.data, w.rng, war.fighter(), def, 3.0, 0, "")
	n := w.data.Genel.Dovus.OrtakBekleme / ana.Bekleme // kilitte kaybedilen ana vuruş sayısı (5)
	extra, _ := rollHitZ(w.data, w.rng, war.fighter(), def, ana.Carpan*n, 0, "", ana.ZirhPayi*n)
	hp := m.HP
	cast(w, war, "kahraman_vurusu", m.ID)
	if got := hp - m.HP; got != own+extra {
		t.Fatalf("Kahraman Vuruşu %d + telafi %d vurmalı, vurdu %d", own, extra, got)
	}
	if war.telafi != 0 {
		t.Fatalf("telafi harcanmalı: %v", war.telafi)
	}
}

// Hasarsız skill'in (buff) telafisi sonraki ana vuruşa eklenir; süre geçince düşer.
func TestTelafiAfterBuff(t *testing.T) {
	w := telafiWorld()
	war := fighterOf(t, w, 1, "Savas", 1, pb.CharacterClass_CLASS_WARRIOR, 100, 100)
	m := testMonster(w, "kara_ayi", 101.5, 100)
	m.HP, m.MaxHP = 1_000_000, 1_000_000
	cast(w, war, "savas_narasi", war.ID)
	if war.telafi != w.data.Genel.Dovus.OrtakBekleme {
		t.Fatalf("buff'tan sonra kilit kadar (1 sn) telafi beklenir: %v", war.telafi)
	}
	def := foe{m: m}.fighter()
	ana := w.data.Skills["guclu_darbe"]
	n := w.data.Genel.Dovus.OrtakBekleme / ana.Bekleme
	one, _ := rollHitZ(w.data, w.rng, war.fighter(), def, ana.Carpan, 0, "", ana.ZirhPayi)
	tel, _ := rollHitZ(w.data, w.rng, war.fighter(), def, ana.Carpan*n, 0, "", ana.ZirhPayi*n)
	hp := m.HP
	cast(w, war, "guclu_darbe", m.ID)
	if got := hp - m.HP; got != one+tel {
		t.Fatalf("buff'tan sonraki Güçlü Darbe 1 + 5 vuruş (%d) etmeli, vurdu %d", one+tel, got)
	}

	cast(w, war, "savas_narasi", war.ID)
	war.telafiUntil = war.telafiUntil.Add(-4e9) // süre geçti
	hp = m.HP
	cast(w, war, "guclu_darbe", m.ID)
	if got := hp - m.HP; got != one {
		t.Fatalf("süresi geçen telafi eklenmemeli: %d beklenir, vurdu %d", one, got)
	}
}

// Ana skill'in kendisi ve hançer Çevik (ana skill'i yok) telafi biriktirmez; Okçu'nun ana skill'i Tekli Ok.
func TestTelafiOnlyWithAnaSkill(t *testing.T) {
	w := telafiWorld()
	rog := fighterOf(t, w, 1, "Hancer", 1, pb.CharacterClass_CLASS_ROGUE, 100, 100)
	equipWeapon(w, rog, "egitim_hanceri")
	if w.anaSkill(rog) != nil {
		t.Fatal("hançer Çevik'in ana skill'i olmamalı")
	}
	cast(w, rog, "golgeye_karis", rog.ID)
	if rog.telafi != 0 {
		t.Fatalf("hançer Çevik telafi biriktirmemeli: %v", rog.telafi)
	}
	equipWeapon(w, rog, "egitim_yayi")
	if a := w.anaSkill(rog); a == nil || a.Kod != "tekli_ok" {
		t.Fatalf("Okçu'nun ana skill'i Tekli Ok olmalı: %v", a)
	}
	war := fighterOf(t, w, 2, "Savas", 1, pb.CharacterClass_CLASS_WARRIOR, 100, 105)
	m := testMonster(w, "kara_ayi", 101.5, 105)
	m.HP, m.MaxHP = 1_000_000, 1_000_000
	cast(w, war, "guclu_darbe", m.ID)
	if war.telafi != 0 {
		t.Fatalf("ana skill telafi biriktirmemeli: %v", war.telafi)
	}
}
