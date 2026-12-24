package game

import (
	"math"
	"testing"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// Çevik'in Okçu yolu (kurgu 4.1, Yavuz isteği 18.12.2026, 4. aşama).

func TestBowRangeAndInterval(t *testing.T) {
	w := testWorld()
	p := skillUser(t, w, 1, "Okcu", pb.CharacterClass_CLASS_ROGUE, 100, 100)
	y := w.data.Genel.Yay
	if y.Menzil != 21 || y.SaldiriAraligi != 1.6 {
		t.Fatalf("genel.yaml → yay: menzil 21, saldiri_araligi 1.6 olmalı (%v, %v)", y.Menzil, y.SaldiriAraligi)
	}
	equipWeapon(w, p, "goksel_yay")
	if r, a := w.meleeRange(p), w.attackInterval(p); r != 21 || a != 1.6 {
		t.Fatalf("yayla menzil %v, aralık %v; beklenen 21 ve 1,6", r, a)
	}
	equipWeapon(w, p, "goksel_hancer")
	if r, a := w.meleeRange(p), w.attackInterval(p); r != 2.5 || a != 1.3 {
		t.Fatalf("hançerle menzil %v, aralık %v; beklenen 2,5 ve 1,3", r, a)
	}
	// Şartı tutmayan yay sayılmaz: yakın dövüş.
	equipWeapon(w, p, "goksel_yay")
	p.alloc.Cev = 0
	w.recalc(p)
	if r := w.meleeRange(p); r != 2.5 {
		t.Fatalf("şartı tutmayan yayda menzil %v, beklenen 2,5", r)
	}

	// 7 normal yay: kademe 1-60, Çeviklik şartı 0/45/.../200, saldırı aynı kademedeki hançerin × 1,1.
	bows := map[string]string{"egitim_yayi": "egitim_hanceri", "avci_yayi": "keskin_hancer", "gumus_yay": "gumus_hancer",
		"mithril_yay": "mithril_hancer", "runlu_yay": "runlu_hancer", "yildiz_yay": "yildiz_hancer", "goksel_yay": "goksel_hancer"}
	n := 0
	for _, it := range w.data.ItemOrder {
		if it.IsBow() && !it.Nadir && !it.Unique { // nadir ve unique yaylar: okcu_nadir_test.go
			n++
		}
	}
	if n != len(bows) {
		t.Errorf("%d yay var, beklenen %d", n, len(bows))
	}
	for bow, dagger := range bows {
		b, d := w.data.Items[bow], w.data.Items[dagger]
		if !b.IsBow() || b.Req != d.Req || b.Seviye != d.Seviye || !b.AllowedFor(pb.CharacterClass_CLASS_ROGUE) {
			t.Errorf("%s: %s ile aynı kademe ve Çeviklik şartında, Çevik'e ait bir yay olmalı", bow, dagger)
		}
		if want := int32(math.Round(float64(d.Saldiri) * 1.1)); b.Saldiri != want {
			t.Errorf("%s: saldırı %d, beklenen %d (hançer × 1,1)", bow, b.Saldiri, want)
		}
	}
}

func TestBowSkillWeaponLock(t *testing.T) {
	w := detPvPWorld()
	p := fighterOf(t, w, 1, "Okcu", 1, pb.CharacterClass_CLASS_ROGUE, 100, 100)
	near := fighterOf(t, w, 2, "Elif", 2, pb.CharacterClass_CLASS_WARRIOR, 101.5, 100)
	far := fighterOf(t, w, 3, "Zeyn", 2, pb.CharacterClass_CLASS_WARRIOR, 100, 108)
	for _, f := range []*Player{near, far} {
		f.HP, f.MaxHP = 1_000_000, 1_000_000
	}
	d := w.data
	for _, kod := range []string{"hizli_bicak", "zehirli_hancer", "golge_vurusu", "arkadan_vurus", "olum_darbesi"} {
		if d.Skills[kod].SilahTuru != gamedata.WeaponDagger {
			t.Errorf("%s yalnız hançerle çalışmalı", kod)
		}
	}
	for _, kod := range []string{"golgeye_karis", "zayiflatan_kesik", "geri_sicrama", "buyu_kesen_vurus", "kor_eden_toz"} {
		if d.Skills[kod].SilahTuru != "" || d.Skills[kod].SilahStat != "" {
			t.Errorf("%s iki yolda da çalışmalı", kod)
		}
	}
	for _, kod := range []string{"tekli_ok", "nisanci_atisi", "uclu_ok", "besli_ok", "kacis_atisi"} {
		if sk := d.Skills[kod]; sk.SilahTuru != gamedata.WeaponBow || sk.Menzil != 21 {
			t.Errorf("%s yalnız yayla ve 21 m'den çalışmalı", kod)
		}
	}

	// Hançerle yay skill'i çalışmaz, MP harcanmaz.
	equipWeapon(w, p, "goksel_hancer")
	p.MP = 1000
	cast(w, p, "nisanci_atisi", far.ID)
	if far.HP != far.MaxHP || p.MP != 1000 {
		t.Fatal("hançerle Nişancı Atışı çalışmamalı")
	}
	cast(w, p, "golge_vurusu", near.ID)
	if near.HP == near.MaxHP {
		t.Fatal("hançerle Gölge Vuruşu çalışmalı")
	}

	// Yayla hançer skill'i (Hızlı Bıçak da: 20.12.2026'dan beri Okçu'nun ana skill'i Tekli Ok) çalışmaz.
	equipWeapon(w, p, "goksel_yay")
	near.HP = near.MaxHP
	p.MP = 1000
	cast(w, p, "golge_vurusu", near.ID)
	if near.HP != near.MaxHP || p.MP != 1000 {
		t.Fatal("yayla Gölge Vuruşu çalışmamalı")
	}
	cast(w, p, "hizli_bicak", near.ID)
	if near.HP != near.MaxHP {
		t.Fatal("yayla Hızlı Bıçak çalışmamalı")
	}
	cast(w, p, "tekli_ok", near.ID)
	if near.HP == near.MaxHP {
		t.Fatal("yayla Tekli Ok çalışmalı")
	}
	raw, _ := rollHit(d, w.rng, p.fighter(), far.fighter(), 3.3, 0, "") // oyuncuya pvp_carpan
	cast(w, p, "nisanci_atisi", far.ID)
	if got, want := far.MaxHP-far.HP, round35(w, raw); got != want {
		t.Fatalf("Nişancı Atışı 8 m'den saldırı × 3,3 = %d vurmalı (PvP çarpanıyla), vurdu %d", want, got)
	}
}

// Üçlü ve Beşli Ok: her ok ayrı ışın, değdiği ilk düşmana ayrı vurur; yakındaki hedefe hepsi değebilir.
func TestVolleyPerArrowDamage(t *testing.T) {
	cases := []struct {
		skill string
		n     int
		mult  float64
		pvp   float64 // oyuncuya karşı ok başına (pvp_carpan)
	}{{"uclu_ok", 3, 0.6, 0.65}, {"besli_ok", 5, 0.4, 0.4}}
	for _, c := range cases {
		w := detPvPWorld()
		p := fighterOf(t, w, 1, "Okcu", 1, pb.CharacterClass_CLASS_ROGUE, 100, 100)
		foeP := fighterOf(t, w, 2, "Elif", 2, pb.CharacterClass_CLASS_WARRIOR, 101.2, 100)
		foeP.HP, foeP.MaxHP = 1_000_000, 1_000_000
		equipWeapon(w, p, "goksel_yay")
		p.dv.Crit = 0 // silah takınca değerler yeniden hesaplanır; kritik, rastgele sıraya bağlı sonuç verirdi
		sk := w.data.Skills[c.skill]
		if int(sk.OkSayisi) != c.n || sk.Carpan != c.mult {
			t.Fatalf("%s: %d ok × %v olmalı", c.skill, c.n, c.mult)
		}
		per, _ := rollHit(w.data, w.rng, p.fighter(), foeP.fighter(), c.pvp, 0, "")
		single, _ := rollHit(w.data, w.rng, p.fighter(), foeP.fighter(), 2.2, 0, "")
		p.pendingArrows = nil
		cast(w, p, c.skill, foeP.ID)
		got := foeP.MaxHP - foeP.HP
		if want := int32(c.n) * round35(w, per); got != want {
			t.Fatalf("%s: 1,2 m'deki hedefe %d okun hepsi değmeli (ok başına %d), vurdu %d", c.skill, c.n, round35(w, per), got)
		}
		if got > round35(w, single) {
			t.Fatalf("%s: bütün oklar tek hedefe değince %d, Nişancı Atışı'nı (%d) geçmemeli", c.skill, got, round35(w, single))
		}
		if p.conn != nil && len(p.pendingArrows) != c.n {
			t.Errorf("%s: %d ok efekti gitmeli, giden %d", c.skill, c.n, len(p.pendingArrows))
		}

		// Uzaktaki hedefe yalnız ortadaki ok değer; diğerleri boşa gider.
		foeP.HP = foeP.MaxHP
		w.teleport(foeP, 111, 100)
		cast(w, p, c.skill, foeP.ID)
		if got := foeP.MaxHP - foeP.HP; got != round35(w, per) {
			t.Fatalf("%s: 11 m'deki hedefe yalnız 1 ok değmeli (%d), vurdu %d", c.skill, round35(w, per), got)
		}
	}
}

// Yelpazedeki ok, yolundaki ilk düşmana değer: iki hedef yan yanaysa oklar ikisine dağılır.
func TestVolleyHitsFirstAlongEachArrow(t *testing.T) {
	w := detPvPWorld()
	p := fighterOf(t, w, 1, "Okcu", 1, pb.CharacterClass_CLASS_ROGUE, 100, 100)
	a := fighterOf(t, w, 2, "Elif", 2, pb.CharacterClass_CLASS_WARRIOR, 100, 106)
	// Ortadaki okun 15° sağında (yaw = 15°: x += sin, z += cos), 6 m ötede.
	r15 := 15 * math.Pi / 180
	b := fighterOf(t, w, 3, "Zeyn", 2, pb.CharacterClass_CLASS_WARRIOR, 100+6*float32(math.Sin(r15)), 100+6*float32(math.Cos(r15)))
	behind := fighterOf(t, w, 4, "Arka", 2, pb.CharacterClass_CLASS_WARRIOR, 100, 109)
	for _, f := range []*Player{a, b, behind} {
		f.HP, f.MaxHP = 1_000_000, 1_000_000
	}
	equipWeapon(w, p, "goksel_yay")
	cast(w, p, "uclu_ok", a.ID)
	if a.HP == a.MaxHP || b.HP == b.MaxHP {
		t.Fatal("ortadaki ok A'ya, sağdaki ok B'ye değmeli")
	}
	if behind.HP != behind.MaxHP {
		t.Fatal("A'nın arkasındaki hedefe ok değmemeli (ilk hedefte durur)")
	}
	if a.MaxHP-a.HP != b.MaxHP-b.HP {
		t.Fatal("A ve B birer ok almalı")
	}
}

// Yelpaze atışlarının toplamı, tek oklu en güçlü yay skill'ini (Nişancı Atışı) geçmez; yükleme bunu denetler.
func TestVolleyTotalCap(t *testing.T) {
	d := loadTestData()
	best := 0.0
	for _, s := range d.SkillsByClass[pb.CharacterClass_CLASS_ROGUE] {
		if s.SilahTuru == gamedata.WeaponBow && !s.Volley() && s.Tur == gamedata.SkillDamage {
			best = math.Max(best, s.Carpan)
		}
	}
	if best != 2.2 {
		t.Fatalf("Nişancı Atışı × 2,2 olmalı (%v)", best)
	}
	for _, kod := range []string{"uclu_ok", "besli_ok"} {
		s := d.Skills[kod]
		if tot := float64(s.OkSayisi) * s.Carpan; tot > best+1e-9 {
			t.Errorf("%s: toplam × %.2f, Nişancı'yı geçiyor", kod, tot)
		}
	}
	if d.Skills["uclu_ok"].YelpazeAci != 30 || d.Skills["besli_ok"].YelpazeAci != 50 ||
		d.Skills["uclu_ok"].Bekleme != 8 || d.Skills["besli_ok"].Bekleme != 15 {
		t.Error("Üçlü Ok 30° / 8 sn, Beşli Ok 50° / 15 sn olmalı")
	}
}

// Kaçış Atışı: saldırı × 1,2 vurur, sonra hedeften 5 m uzağa sıçrar.
func TestEscapeShot(t *testing.T) {
	w := detPvPWorld()
	p := fighterOf(t, w, 1, "Okcu", 1, pb.CharacterClass_CLASS_ROGUE, 100, 100)
	foeP := fighterOf(t, w, 2, "Elif", 2, pb.CharacterClass_CLASS_WARRIOR, 103, 100)
	foeP.HP, foeP.MaxHP = 1_000_000, 1_000_000
	equipWeapon(w, p, "goksel_yay")
	raw, _ := rollHit(w.data, w.rng, p.fighter(), foeP.fighter(), 1.2, 0, "")
	cast(w, p, "kacis_atisi", foeP.ID)
	if got, want := foeP.MaxHP-foeP.HP, round35(w, raw); got != want {
		t.Fatalf("Kaçış Atışı saldırı × 1,2 = %d vurmalı, vurdu %d", want, got)
	}
	if math.Abs(float64(p.X-95)) > 0.01 || math.Abs(float64(p.Z-100)) > 0.01 {
		t.Fatalf("hedeften 5 m uzağa (95, 100) sıçramalı, yeri (%.2f, %.2f)", p.X, p.Z)
	}
}

// Kritik her oka ayrı atılır: bir yelpazede bazı oklar kritik, bazıları değil olabilir; oran kritik şansına uyar.
func TestVolleyCritPerArrow(t *testing.T) {
	w := detPvPWorld()
	p := fighterOf(t, w, 1, "Okcu", 1, pb.CharacterClass_CLASS_ROGUE, 100, 100)
	foeP := fighterOf(t, w, 2, "Elif", 2, pb.CharacterClass_CLASS_WARRIOR, 101.2, 100)
	equipWeapon(w, p, "goksel_yay")
	if p.conn == nil {
		t.Skip("vuruş olayları için bağlantı gerekli")
	}
	mixed, crits, arrows := 0, 0, 0
	const volleys = 300
	for range volleys {
		foeP.HP, foeP.MaxHP = 1_000_000, 1_000_000
		p.dv.Crit, p.MP = 0.5, 100_000
		p.pendingCombat = nil
		cast(w, p, "uclu_ok", foeP.ID)
		n := 0
		for _, ev := range p.pendingCombat {
			if ev.AttackerId == p.ID && ev.SkillId == "uclu_ok" {
				arrows++
				if ev.Kind == pb.CombatKind_CRIT {
					n++
				}
			}
		}
		crits += n
		if n > 0 && n < 3 {
			mixed++
		}
	}
	if arrows != 3*volleys {
		t.Fatalf("%d ok olayı, beklenen %d", arrows, 3*volleys)
	}
	if mixed < volleys/2 {
		t.Fatalf("kritik her oka ayrı atılmalı: yalnız %d/%d yelpazede kritik karışık", mixed, volleys)
	}
	if r := float64(crits) / float64(arrows); r < 0.44 || r > 0.56 {
		t.Fatalf("ok başına kritik oranı %.2f, kritik şansı 0,5", r)
	}
}

// PvP çarpanı yayla ve hançerle normal saldırıda aynı yoldan uygulanır.
func TestBowAutoAttackPvPMultiplier(t *testing.T) {
	for _, kod := range []string{"goksel_yay", "goksel_hancer"} {
		w := detPvPWorld()
		p := fighterOf(t, w, 1, "Okcu", 1, pb.CharacterClass_CLASS_ROGUE, 100, 100)
		foeP := fighterOf(t, w, 2, "Elif", 2, pb.CharacterClass_CLASS_WARRIOR, 102, 100)
		foeP.HP, foeP.MaxHP = 1_000_000, 1_000_000
		equipWeapon(w, p, kod)
		k := w.normalHitMul(p)
		raw, _ := rollHitZ(w.data, w.rng, p.fighter(), foeP.fighter(), k, 0, "", k)
		p.target = foeP.ID
		w.updatePlayerCombat(p, time.Now())
		if got, want := foeP.MaxHP-foeP.HP, round35(w, raw); got != want {
			t.Fatalf("%s: normal saldırı oyuncuya %d vurmalı (PvP çarpanıyla), vurdu %d", kod, want, got)
		}
	}
}

// Okçu koşarken ok atamaz (Yavuz kararı 19.12.2026; genel.yaml → yay.durma_suresi): son adımından beri süre dolmadan
// normal yay vuruşu ve yay skill'i atılmaz; hançerle koşarken vurulur; Kaçış Atışı hariçtir.
func TestBowCannotShootOnTheRun(t *testing.T) {
	w := detPvPWorld()
	if w.data.Genel.Yay.DurmaSuresi != 0.3 {
		t.Fatalf("yay.durma_suresi 0.3 olmalı: %v", w.data.Genel.Yay.DurmaSuresi)
	}
	p := fighterOf(t, w, 1, "Okcu", 1, pb.CharacterClass_CLASS_ROGUE, 100, 100)
	foeP := fighterOf(t, w, 2, "Elif", 2, pb.CharacterClass_CLASS_WARRIOR, 104, 100)
	foeP.HP, foeP.MaxHP = 1_000_000, 1_000_000
	equipWeapon(w, p, "goksel_yay")
	p.target = foeP.ID
	now := time.Now()

	p.lastStep = now // az önce adım attı
	w.updatePlayerCombat(p, now)
	cast(w, p, "nisanci_atisi", foeP.ID)
	if foeP.HP != foeP.MaxHP {
		t.Fatalf("koşan Okçu vuramamalı, vurdu %d", foeP.MaxHP-foeP.HP)
	}
	cast(w, p, "kacis_atisi", foeP.ID)
	if foeP.HP == foeP.MaxHP {
		t.Fatal("Kaçış Atışı koşarken de atılmalı")
	}

	p.lastStep = now.Add(-time.Second) // durdu
	hp := foeP.HP
	w.updatePlayerCombat(p, now)
	if foeP.HP == hp {
		t.Fatal("duran Okçu normal vuruş yapmalı")
	}
	hp = foeP.HP
	cast(w, p, "nisanci_atisi", foeP.ID)
	if foeP.HP == hp {
		t.Fatal("duran Okçu Nişancı Atışı atmalı")
	}

	// Hançerle koşarken vurulur.
	equipWeapon(w, p, "goksel_hancer")
	foeP.X = 101.5
	p.X, p.Z = 100, 100
	p.lastStep, p.nextAttack = time.Now(), time.Time{}
	hp = foeP.HP
	w.updatePlayerCombat(p, time.Now())
	if foeP.HP == hp {
		t.Fatal("hançerli Çevik koşarken de vurmalı")
	}
}
