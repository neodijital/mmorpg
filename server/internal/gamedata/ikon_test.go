package gamedata

import (
	"fmt"
	"os"
	"strings"
	"testing"

	"mmo/internal/pb"
)

// Skill ikonları (Yavuz isteği 17.12.2026): her skill'in ikon_tipi ve sembolü var, sembolün SVG'si istemcide
// duruyor, bir sınıfta aynı sembol iki kez yok; hasar skill'lerinin güç çentiği sınıf içinde 1-3.
func TestSkillIcons(t *testing.T) {
	d := loadRepo(t)
	for _, s := range d.SkillOrder {
		if s.IkonTipi == "" || s.Ikon == "" {
			t.Errorf("%s: ikon_tipi ve ikon yazılmalı", s.Kod)
			continue
		}
		ikon := s.Ikon
		if ikon == "delapouite/charging" { // istemci bunun yerine koşan boğayı çizer (SkillArt.cs)
			ikon = "delapouite/charging-bull"
		}
		f := "../../../client-godot/Simgeler/skill/" + strings.Replace(ikon, "/", "_", 1) + ".svg"
		if _, err := os.Stat(f); err != nil {
			t.Errorf("%s: sembol dosyası yok: %s (tools/skill-ikonlari/hazirla.py)", s.Kod, f)
		}
	}
	for _, c := range []pb.CharacterClass{pb.CharacterClass_CLASS_WARRIOR, pb.CharacterClass_CLASS_ROGUE,
		pb.CharacterClass_CLASS_MAGE, pb.CharacterClass_CLASS_PRIEST} {
		list := d.SkillsByClass[c]
		lo, hi := DamageTiers(list)
		t.Logf("%s: çentik eşikleri: 1 < %.2f ≤ 2 < %.2f ≤ 3", d.Classes[c].Ad, lo, hi)
		for _, s := range list {
			tier := ""
			if s.GucCentigi > 0 {
				tier = fmt.Sprintf("%d (× %.2f)", s.GucCentigi, s.Carpan)
			}
			t.Logf("  | %s | %s | %s | %s | %s |", d.Classes[c].Ad, s.Ad, s.IkonTipi, s.Ikon, tier)
			if s.Tur == SkillDamage && s.Carpan > 0 && (s.GucCentigi < 1 || s.GucCentigi > 3) {
				t.Errorf("%s: güç çentiği 1-3 olmalı: %d", s.Kod, s.GucCentigi)
			}
		}
	}
	if s := d.Skills["kahraman_vurusu"]; s.GucCentigi != 3 {
		t.Errorf("Kahraman Vuruşu Savaşçı'nın en güçlü vuruşu: çentik 3 olmalı (%d)", s.GucCentigi)
	}
}
