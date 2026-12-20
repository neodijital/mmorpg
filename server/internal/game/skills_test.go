package game

import (
	"math"
	"math/rand/v2"
	"testing"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// skillUser: istenen sınıfta, en üst seviyede, MP'si bol bir oyuncu.
func skillUser(t *testing.T, w *World, acc int64, name string, class pb.CharacterClass, x, z float32) *Player {
	t.Helper()
	p, _ := join(t, w, acc, name, x, z)
	p.Class, p.Level = class, 60
	giveIntForBuffs(w, p)
	w.recalc(p)
	p.HP, p.MP = p.MaxHP, 100_000
	return p
}

// cast: bekleme sürelerini sıfırlayıp skill'i kullanır.
func cast(w *World, p *Player, skill string, target uint32) {
	clear(p.cooldowns)
	p.gcdUntil = time.Time{}
	w.handleUseSkill(p, &pb.UseSkillRequest{SkillId: skill, TargetId: target})
}

func TestNewSkillCounts(t *testing.T) {
	d := loadTestData()
	count := map[pb.CharacterClass]int{}
	levels := map[pb.CharacterClass][]int32{}
	for _, s := range d.SkillOrder {
		count[s.Class]++
		levels[s.Class] = append(levels[s.Class], s.Seviye)
	}
	want := map[pb.CharacterClass]int{pb.CharacterClass_CLASS_WARRIOR: 9, pb.CharacterClass_CLASS_ROGUE: 15,
		pb.CharacterClass_CLASS_MAGE: 10, pb.CharacterClass_CLASS_PRIEST: 14} // Şifacı +Koruma Duası (17.12.2026), +Kutsal Darbe, Arındıran Vuruş, Büyü Bozma (18.12.2026); Çevik +4 yay skill (18.12.2026), +Tekli Ok (20.12.2026)
	for c, n := range want {
		if count[c] != n {
			t.Errorf("%v: %d skill, beklenen %d (Savaşçı'da Son Direniş yok, Şifacı'da Koruma Duası var)", c, count[c], n)
		}
	}
	if d.Skills["son_direnis"] != nil {
		t.Error("Son Direniş iptal edildi")
	}
}

// Sersemletme Darbesi: sersemleyen canavar vuramaz ve yürüyemez; süre bitince devam eder.
func TestStunStopsMonster(t *testing.T) {
	w := testWorld()
	w.rng = rand.New(rand.NewPCG(1, 2))
	w.data.Genel.Dovus.IsabetEnAz, w.data.Genel.Dovus.IsabetEnFazla = 1, 1
	p := skillUser(t, w, 1, "Ayse", pb.CharacterClass_CLASS_WARRIOR, 100, 100)
	m := testMonster(w, "kara_ayi", 101.5, 100)
	m.HP, m.MaxHP = 1_000_000, 1_000_000
	cast(w, p, "sersemletme_darbesi", m.ID)
	now := time.Now()
	if !m.fx.stunned(now) || len(m.Effects) == 0 || m.Effects[0] != "sersem" {
		t.Fatalf("canavar sersemlemeli: %+v", m.Effects)
	}
	hp := p.HP
	for range 15 { // 1,5 sn
		w.updateMonster(m, time.Now(), 0.1)
	}
	if p.HP != hp {
		t.Fatal("sersemleyen canavar vurmamalı")
	}
	w.updateMonster(m, now.Add(2100*time.Millisecond), 0.1)
	if m.fx.stunned(now.Add(2100*time.Millisecond)) || len(m.Effects) != 0 {
		t.Fatal("2 sn sonra sersemlik geçmeli")
	}
}

// PvP'de kontrol etkileri 15 sn içinde art arda zayıflar: ikincisi yarı sürer, üçüncüsü işlemez.
func TestControlDiminishingInPvP(t *testing.T) {
	var fx effects
	now := time.Now()
	win := 15 * time.Second
	if d := fx.ccDuration(0, 2*time.Second, true, win, now); d != 2*time.Second {
		t.Fatalf("ilk etki tam sürmeli: %v", d)
	}
	if d := fx.ccDuration(0, 2*time.Second, true, win, now.Add(3*time.Second)); d != time.Second {
		t.Fatalf("ikinci etki yarı sürmeli: %v", d)
	}
	if d := fx.ccDuration(0, 2*time.Second, true, win, now.Add(6*time.Second)); d != 0 {
		t.Fatalf("üçüncü etki işlememeli: %v", d)
	}
	if d := fx.ccDuration(0, 2*time.Second, true, win, now.Add(16*time.Second)); d != time.Second {
		t.Fatalf("ilk etki pencereden çıkınca ikinci sayılmalı: %v", d)
	}
	var mon effects
	for range 5 {
		if d := mon.ccDuration(0, 2*time.Second, false, win, now); d != 2*time.Second {
			t.Fatal("canavarlarda (PvP dışı) azalma olmamalı")
		}
	}
}

// Kalkan Duruşu %20 azaltır; Işık Kalkanı saldırı × 2 emer; Mana Kalkanı hasarın yarısını MP'den düşer.
func TestDefensiveBuffs(t *testing.T) {
	w := testWorld()
	war := skillUser(t, w, 1, "Savas", pb.CharacterClass_CLASS_WARRIOR, 100, 100)
	cast(w, war, "kalkan_durusu", 0)
	hp := war.HP
	w.damagePlayer(war, 100, time.Now())
	if hp-war.HP != 80 {
		t.Fatalf("Kalkan Duruşu: 100 hasardan 80 düşmeli, düştü %d", hp-war.HP)
	}

	priest := skillUser(t, w, 2, "Rahip", pb.CharacterClass_CLASS_PRIEST, 102, 100)
	ally := skillUser(t, w, 3, "Dost", pb.CharacterClass_CLASS_ROGUE, 103, 100)
	cast(w, priest, "isik_kalkani", ally.ID)
	shield := 2 * priest.dv.HealPower // kalkan şifa gücüyle
	hp = ally.HP
	w.damagePlayer(ally, shield+50, time.Now())
	if hp-ally.HP != 50 {
		t.Fatalf("Işık Kalkanı %d emmeli: düşen %d", shield, hp-ally.HP)
	}

	mage := skillUser(t, w, 4, "Buyucu", pb.CharacterClass_CLASS_MAGE, 104, 100)
	cast(w, mage, "mana_kalkani", 0)
	hp, mp := mage.HP, mage.MP
	w.damagePlayer(mage, 100, time.Now())
	if hp-mage.HP != 50 || mp-mage.MP != 50 {
		t.Fatalf("Mana Kalkanı: HP %d, MP %d düşmeli 50/50", hp-mage.HP, mp-mage.MP)
	}
}

// Gölgeye Karış: saldırgan canavar görünmez oyuncuyu fark etmez; saldırınca görünmezlik bozulur.
func TestInvisibility(t *testing.T) {
	w := testWorld()
	p := skillUser(t, w, 1, "Golge", pb.CharacterClass_CLASS_ROGUE, 100, 100)
	m := testMonster(w, "boz_kurt", 104, 100)
	cast(w, p, "golgeye_karis", 0)
	for range 10 {
		m.nextScan = time.Time{}
		w.updateMonster(m, time.Now(), 0.1)
	}
	if m.state != mIdle {
		t.Fatal("görünmez oyuncu fark edilmemeli")
	}
	cast(w, p, "hizli_bicak", m.ID)
	if p.fx.has(gamedata.FxInvisible, time.Now()) {
		t.Fatal("saldırınca görünmezlik bozulmalı")
	}
}

// Geri Sıçrama baktığı yönün tersine 6 m; Atılım hedefin yanına götürür.
func TestMovementSkills(t *testing.T) {
	w := testWorld()
	p := skillUser(t, w, 1, "Cevik", pb.CharacterClass_CLASS_ROGUE, 100, 100)
	p.Yaw = 0 // +Z'ye bakıyor
	cast(w, p, "geri_sicrama", 0)
	if p.X != 100 || p.Z < 93.9 || p.Z > 94.1 {
		t.Fatalf("6 m geri sıçramalı: (%.1f, %.1f)", p.X, p.Z)
	}
	war := skillUser(t, w, 2, "Savas", pb.CharacterClass_CLASS_WARRIOR, 100, 120)
	m := testMonster(w, "kara_ayi", 109, 120)
	m.HP, m.MaxHP = 1_000_000, 1_000_000
	cast(w, war, "atilim", m.ID)
	if !within(war.X, war.Z, m.X, m.Z, m.radius()+1.5) {
		t.Fatalf("Atılım hedefin yanına götürmeli: (%.1f, %.1f) → (%.1f, %.1f)", war.X, war.Z, m.X, m.Z)
	}
	// Sersemken hareket skill'i kullanılamaz; Demir İrade kullanılır ve kontrolü kaldırır.
	war.fx.add(effect{kind: gamedata.FxStun, until: time.Now().Add(5 * time.Second)})
	x := war.X
	cast(w, war, "atilim", m.ID)
	if war.X != x {
		t.Fatal("sersemken atılamaz")
	}
	cast(w, war, "demir_irade", 0)
	if war.fx.stunned(time.Now()) || !war.fx.has(gamedata.FxCCImmune, time.Now()) {
		t.Fatal("Demir İrade sersemliği kaldırıp bağışıklık vermeli")
	}
	w.applyEffect(nil, &war.Entity, &war.fx, gamedata.SkillEffect{Tur: gamedata.FxStun, Sure: 2}, time.Now())
	if war.fx.stunned(time.Now()) {
		t.Fatal("bağışıklıkta yeni kontrol işlememeli")
	}
}

// Diriltme: son 60 sn içinde ölen dostu %30 canla diriltir; daha eskisini diriltmez.
func TestRevive(t *testing.T) {
	w := testWorld()
	priest := skillUser(t, w, 1, "Rahip", pb.CharacterClass_CLASS_PRIEST, 100, 100)
	dead := skillUser(t, w, 2, "Olu", pb.CharacterClass_CLASS_WARRIOR, 103, 100)
	w.damagePlayer(dead, dead.HP, time.Now())
	if !dead.Dead {
		t.Fatal("ölmeli")
	}
	dead.diedAt = time.Now().Add(-61 * time.Second)
	cast(w, priest, "diriltme", dead.ID)
	if !dead.Dead {
		t.Fatal("61 sn önce ölen dirilmemeli")
	}
	dead.diedAt = time.Now().Add(-30 * time.Second)
	cast(w, priest, "diriltme", dead.ID)
	if dead.Dead || dead.HP != int32(float64(dead.MaxHP)*0.3+0.5) {
		t.Fatalf("%%30 canla dirilmeli: dead=%v hp=%d/%d", dead.Dead, dead.HP, dead.MaxHP)
	}
}

// Kutsama Can buff'ı verir (azami can +1800, genel.yaml → buff); Kutsal Alan süre boyunca 2 sn'de bir iyileştirir.
func TestPriestBuffs(t *testing.T) {
	w := testWorld()
	priest := skillUser(t, w, 1, "Rahip", pb.CharacterClass_CLASS_PRIEST, 100, 100)
	ally := skillUser(t, w, 2, "Dost", pb.CharacterClass_CLASS_WARRIOR, 103, 100)
	hp := ally.MaxHP
	cast(w, priest, "kutsama", ally.ID)
	if ally.MaxHP != hp+w.data.Genel.Buff.Can {
		t.Fatalf("Kutsama azami canı %d artırmalı: %d → %d", w.data.Genel.Buff.Can, hp, ally.MaxHP)
	}
	ally.HP = 10
	cast(w, priest, "kutsal_alan", 0)
	start := time.Now()
	heals := 0
	for i := range 120 { // 12 sn
		before := ally.HP
		w.updateZones(start.Add(time.Duration(i) * 100 * time.Millisecond))
		if ally.HP > before {
			heals++
		}
	}
	if heals < 5 || heals > 6 {
		t.Fatalf("10 sn boyunca 2 sn'de bir iyileşmeli: %d kez", heals)
	}
}

// Ölüm Darbesi canı %30'un altındaki hedefe saldırı × 2,0 vurur (normalde × 1,5).
func TestExecute(t *testing.T) {
	w := testWorld()
	w.rng = rand.New(rand.NewPCG(3, 4))
	w.data.Genel.Dovus.IsabetEnAz, w.data.Genel.Dovus.IsabetEnFazla = 1, 1
	w.data.Genel.Dovus.KritikEnFazla, w.data.Genel.Dovus.KritikTaban, w.data.Genel.Dovus.KritikCeviklikBasina = 0, 0, 0
	w.data.Genel.Dovus.RastgeleSapma = 0
	p := skillUser(t, w, 1, "Cevik", pb.CharacterClass_CLASS_ROGUE, 100, 100)
	m := testMonster(w, "kara_ayi", 101.5, 100)
	m.armor = 0
	m.HP, m.MaxHP = 1_000_000, 1_000_000
	cast(w, p, "olum_darbesi", m.ID)
	full := 1_000_000 - m.HP
	m.HP = 200_000
	cast(w, p, "olum_darbesi", m.ID)
	low := 200_000 - m.HP
	// saldırı × 1,5 yerine saldırı × 2,0: oran 4/3
	if want := full * 4 / 3; full == 0 || low < want-2 || low > want+2 {
		t.Fatalf("düşük canda saldırı × 2,0 vurmalı (1,5'e göre 4/3 kat): %d ve %d", full, low)
	}
}

// Meteor (alan: yer): oyuncunun işaretlediği dairenin içindeki düşmanlara vurur; menzil dışına atılamaz.
func TestGroundSkill(t *testing.T) {
	w := testWorld()
	w.rng = rand.New(rand.NewPCG(1, 2))
	w.data.Genel.Dovus.IsabetEnAz, w.data.Genel.Dovus.IsabetEnFazla = 1, 1
	sk := w.data.Skills["meteor"]
	if sk.Alan != "yer" || sk.TargetKind() != "yer" {
		t.Fatalf("meteor yere atılmalı: alan %q, hedef %q", sk.Alan, sk.TargetKind())
	}
	p := skillUser(t, w, 1, "Ayse", pb.CharacterClass_CLASS_MAGE, 100, 100)
	near := testMonster(w, "kara_ayi", 110, 100) // dairenin içinde
	far := testMonster(w, "kara_ayi", 120, 100)  // dairenin dışında
	for _, m := range []*Monster{near, far} {
		m.HP, m.MaxHP = 1_000_000, 1_000_000
	}

	use := func(x, z float32) {
		clear(p.cooldowns)
		p.gcdUntil = time.Time{}
		w.handleUseSkill(p, &pb.UseSkillRequest{SkillId: "meteor", Point: &pb.Vec2{X: x, Z: z}})
	}
	use(111, 100)
	if near.HP == near.MaxHP {
		t.Error("dairedeki canavar vurulmalı")
	}
	if far.HP != far.MaxHP {
		t.Error("dairenin dışındaki canavar vurulmamalı")
	}
	if p.target != 0 {
		t.Error("yere atılan skill hedef seçmemeli")
	}

	// Menzil dışı: MP ve bekleme harcanmaz, kimse vurulmaz.
	mp, hp := p.MP, far.HP
	limit := float32(sk.Menzil + w.data.Genel.Dovus.MenzilPayi)
	use(100+limit+0.5, 100)
	if p.MP != mp || far.HP != hp || !p.cooldowns["meteor"].IsZero() {
		t.Error("menzil dışına atılmamalı")
	}
	use(100+limit-0.5, 100)
	if p.MP == mp {
		t.Error("menzilin içine atılabilmeli")
	}

	// Eski istemci (nokta yok): seçili hedefin yerine düşer.
	hp = near.HP
	clear(p.cooldowns)
	p.gcdUntil = time.Time{}
	w.handleUseSkill(p, &pb.UseSkillRequest{SkillId: "meteor", TargetId: near.ID})
	if near.HP == hp {
		t.Error("nokta gelmezse hedefin yerine düşmeli")
	}
}

// giveIntForBuffs: Sağlıkçı'ya Zekâ şartlı skill'leri (Kutsama, Koruma Duası, Toplu Şifa, Kutsal Alan) açacak kadar
// dağıtılmış Zekâ verir (kendi Zekâ ≥ seviye × sifa.zeka_sarti_seviye_carpani).
func giveIntForBuffs(w *World, p *Player) {
	if p.Class != pb.CharacterClass_CLASS_PRIEST {
		return
	}
	need := int32(math.Ceil(float64(p.Level) * w.data.Genel.Sifa.ZekaSartiSeviyeCarpani))
	if own := ownStats(w.data, p).Zeka; own < need {
		p.alloc.Zeka += need - own
	}
}
