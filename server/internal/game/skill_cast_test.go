package game

import (
	"testing"
	"time"

	"mmo/internal/pb"
)

// Her kullanılan skill (buff, debuff, hareket dahil) ve içilen iksir çevredekilere SkillCast olarak gider: istemci
// buff/hareket skill'lerinin klibini ve mana iksirinin efektini yalnız bu haberle oynatabilir (21.12.2026).
func TestSkillCastEvents(t *testing.T) {
	w := detPvPWorld()
	p := fighterOf(t, w, 1, "Asker", 1, pb.CharacterClass_CLASS_WARRIOR, 100, 100)
	other := fighterOf(t, w, 2, "Bakan", 1, pb.CharacterClass_CLASS_MAGE, 103, 100)
	if p.conn == nil || other.conn == nil {
		t.Skip("olaylar için bağlantı gerekli")
	}
	has := func(q *Player, skill, item string) bool {
		for _, ev := range q.pendingCasts {
			if ev.CasterId == p.ID && ev.SkillId == skill && ev.ItemId == item {
				return true
			}
		}
		return false
	}
	// Savaş Narası: hasarsız buff, eskiden hiçbir olay üretmiyordu.
	p.pendingCasts, other.pendingCasts = nil, nil
	cast(w, p, "savas_narasi", 0)
	if !has(p, "savas_narasi", "") || !has(other, "savas_narasi", "") {
		t.Fatal("Savaş Narası kullanana ve yakındakine SkillCast olarak gitmeli")
	}
	// Mana iksiri: can değişmediği için CombatEvent yok; yalnız SkillCast.
	var mana string
	for kod, it := range w.data.Items {
		if it.MP > 0 && it.HP == 0 {
			mana = kod
			break
		}
	}
	p.MP = 0
	p.pendingCasts, other.pendingCasts = nil, nil
	if !w.applyPotion(p, w.data.Items[mana], time.Now()) {
		t.Fatal("mana iksiri içilemedi")
	}
	if !has(p, "", mana) || !has(other, "", mana) {
		t.Fatalf("%s içilince SkillCast (item_id) gitmeli", mana)
	}
	// SC (buff parşömeni): animasyonsuz ışıma için SkillCast.
	var sc string
	for kod, it := range w.data.Items {
		if it.IsBuffScroll() {
			sc = kod
			break
		}
	}
	p.inv.Slots[0] = Slot{ID: sc, Count: 1}
	p.pendingCasts, other.pendingCasts = nil, nil
	w.useBuffScroll(p, 0, w.data.Items[sc])
	if !has(p, "", sc) || !has(other, "", sc) {
		t.Fatalf("%s okununca SkillCast (item_id) gitmeli", sc)
	}
	// Reddedilen skill haber üretmez (bekleme dolmadı).
	p.pendingCasts = nil
	w.handleUseSkill(p, &pb.UseSkillRequest{SkillId: "savas_narasi"})
	if len(p.pendingCasts) != 0 {
		t.Fatal("beklemesi dolmamış skill SkillCast üretmemeli")
	}
}
