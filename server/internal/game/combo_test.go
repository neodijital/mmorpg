package game

import (
	"os"
	"strconv"
	"testing"
	"time"

	"mmo/internal/pb"
)

// Seri basma ve combo (Yavuz isteği 24.12.2026; genel.yaml → dovus.combo, combo.go).

// botAdimSn: botlar combo adımına skill'den kaç saniye sonra başlar (COMBO_ADIM_SN; yazılmazsa en erken an, kusursuz el).
var botAdimSn, _ = strconv.ParseFloat(os.Getenv("COMBO_ADIM_SN"), 64)

// botCombo: bot, kilit sürerken vuruşu çıkan skill'den sonra yana kısa bir adım atıp durur (sim ve ölçümlerde).
func botCombo(w *World, p *Player) {
	c := &p.combo
	d := w.data.Genel.Dovus
	gecen := time.Since(c.bas).Seconds()
	if p.Dead || gecen > d.OrtakBekleme || gecen < max(botAdimSn, d.Combo.EnErken+0.05) || c.skill == nil && !(c.yapti && p.Moving) {
		return
	}
	if c.skill != nil && !c.basla {
		d := float32(0.35)
		if c.toplam%2 == 1 {
			d = -d
		}
		w.handleMove(p, &pb.MoveRequest{Position: &pb.Vec2{X: p.X + d, Z: p.Z}, Yaw: p.Yaw, Moving: true})
		return
	}
	w.handleMove(p, &pb.MoveRequest{Position: &pb.Vec2{X: p.X, Z: p.Z}, Yaw: p.Yaw})
}

type seriTarz struct {
	ad, silah, skill string
	sinif            pb.CharacterClass
}

var seriTarzlar = []seriTarz{
	{"Savaşçı", "", "guclu_darbe", pb.CharacterClass_CLASS_WARRIOR},
	{"Okçu", "egitim_yayi", "tekli_ok", pb.CharacterClass_CLASS_ROGUE},
	{"Büyücü", "", "ates_topu", pb.CharacterClass_CLASS_MAGE},
	{"Sağlıkçı", "", "kutsal_isik", pb.CharacterClass_CLASS_PRIEST},
}

// seriBas: secs saniye boyunca 20 ms'de bir skill'e basar; sunucunun kabul ettiği basışların aralıklarını döndürür.
func seriBas(t *testing.T, s seriTarz, secs float64, combo bool) []float64 {
	w := detPvPWorld()
	p := fighterOf(t, w, 1, "Seri", 1, s.sinif, 100, 100)
	if s.silah != "" {
		equipWeapon(w, p, s.silah)
	}
	m := testMonster(w, "kara_ayi", 101.5, 100)
	m.HP, m.MaxHP = 1<<30, 1<<30
	var gaps []float64
	var last time.Time
	for start := time.Now(); time.Since(start).Seconds() < secs; time.Sleep(20 * time.Millisecond) {
		p.MP = p.dv.MaxMP
		w.handleUseSkill(p, &pb.UseSkillRequest{SkillId: s.skill, TargetId: m.ID})
		if at := p.combo.bas; !at.Equal(last) {
			if !last.IsZero() {
				gaps = append(gaps, at.Sub(last).Seconds())
			}
			last = at
		}
		if combo {
			botCombo(w, p)
		}
	}
	return gaps
}

// Tuşa ne kadar seri basılırsa basılsın iki skill arası animasyon kilidinden (1 sn) kısa olmaz; combo adımıyla
// 0,3 sn'ye iner, daha aşağı inmez.
func TestSeriBasmaVeCombo(t *testing.T) {
	d := loadTestData().Genel.Dovus
	for _, s := range seriTarzlar {
		for _, combo := range []bool{false, true} {
			// Sanal saat: canlı sunucu güncellemeden önce bu testi oyun açıkken çalıştırır, gerçek saatte yoğun makinenin
			// gecikmesi aralıkları uzatıp güncellemeyi durduruyordu (26.12.2026).
			simSaati(t, func(t *testing.T) {
				lo, hi := d.OrtakBekleme, d.OrtakBekleme+0.15
				if combo {
					lo, hi = d.Combo.Sure, d.Combo.Sure+0.2
				}
				gaps := seriBas(t, s, 4.5, combo)
				t.Logf("%s combo=%v: %.2f", s.ad, combo, gaps)
				if len(gaps) < 3 {
					t.Errorf("%s combo=%v: yalnız %d aralık", s.ad, combo, len(gaps))
				}
				for _, g := range gaps {
					if g < lo-0.001 || g > hi {
						t.Errorf("%s combo=%v: aralık %.3f sn, %.2f-%.2f olmalı", s.ad, combo, g, lo, hi)
					}
				}
			})
		}
	}
}

// Combo şartları: erken adım, kısa adım ve koşarken basılan skill kilidi kısaltmaz; doğru adım kısaltır.
func TestComboSartlari(t *testing.T) {
	type adim struct {
		at, dx float64 // skill'den kaç sn sonra, kaç m
		moving bool
	}
	for _, c := range []struct {
		ad       string
		okcu     bool
		kosarken bool
		adimlar  []adim
		want     float64 // kilidin bittiği an (sn); 1: combo olmadı
	}{
		{"doğru adım", false, false, []adim{{0.4, 0.2, true}, {0.5, 0.2, false}}, 0.5},
		{"en erken adım", false, false, []adim{{0.12, 0.2, true}, {0.2, 0.2, false}}, 0.3},
		{"erken adım", false, false, []adim{{0.05, 0.2, true}, {0.5, 0.4, false}}, 1},
		{"kısa adım", false, false, []adim{{0.4, 0.1, true}, {0.5, 0.1, false}}, 1},
		{"yürümeye devam", false, false, []adim{{0.4, 0.3, true}, {0.5, 0.3, true}}, 1},
		{"koşarken basıldı", false, true, []adim{{0.4, 0.3, true}, {0.5, 0.3, false}}, 1},
		{"yalnız döndü", false, false, []adim{{0.4, 0, false}}, 1},
		{"Okçu durdu", true, false, []adim{{0.2, 0.3, true}, {0.35, 0.3, false}}, 0.35},
		{"Okçu durmadı", true, false, []adim{{0.4, 0.3, true}, {0.5, 0.3, true}}, 1},
	} {
		w := detPvPWorld()
		p := fighterOf(t, w, 1, "Combo", 1, pb.CharacterClass_CLASS_WARRIOR, 100, 100)
		sk := w.data.Skills["guclu_darbe"]
		if c.okcu {
			p = fighterOf(t, w, 2, "Yay", 1, pb.CharacterClass_CLASS_ROGUE, 100, 100)
			equipWeapon(w, p, "egitim_yayi")
			sk = w.data.Skills["tekli_ok"]
		}
		bas := time.Now()
		p.Moving = c.kosarken
		w.spendSkill(p, sk, bas, 0)
		for _, a := range c.adimlar {
			at := bas.Add(time.Duration(a.at * float64(time.Second)))
			p.Moving, p.lastStep = a.moving, at
			w.comboAdim(p, float32(a.dx), a.moving, at)
		}
		if got := p.gcdUntil.Sub(bas).Seconds(); got < c.want-0.001 || got > c.want+0.001 {
			t.Errorf("%s: kilit %.3f sn, %.2f olmalı", c.ad, got, c.want)
		}
		if c.okcu { // combo'dan sonra duran Okçu yay.durma_suresi beklemez, koşan bekler
			if kosuyor := w.bowOnTheRun(p, p.lastStep.Add(10*time.Millisecond)); kosuyor != (c.want == 1) {
				t.Errorf("%s: bowOnTheRun %v", c.ad, kosuyor)
			}
		}
		// Combo'dan sonraki ana skill combo.mana katı kadar harcar; ondan sonraki yine tam.
		oran := w.data.Genel.Dovus.Combo.Mana
		if c.want == 1 {
			oran = 1
		}
		tam := float64(p.dv.MaxMP) * sk.MPYuzde / 100
		for i, k := range []float64{oran, 1} {
			mp := p.MP
			w.spendSkill(p, sk, bas.Add(time.Duration(i+2)*time.Second), 0)
			if h := float64(mp - p.MP); h < tam*k-1 || h > tam*k+1 {
				t.Errorf("%s: %d. sonraki basış %.0f mana harcadı, %.1f olmalı", c.ad, i+1, h, tam*k)
			}
		}
	}
}

// Yavuz 25.12.2026: Okçu'nun yürürken ya da adımın hemen ardından bastığı ok kaybolmaz, durunca atılır.
func TestOkcuYururkenBasilanOk(t *testing.T) {
	kur := func() (*World, *Player, *Monster) {
		w := detPvPWorld()
		p := fighterOf(t, w, 1, "Yay", 1, pb.CharacterClass_CLASS_ROGUE, 100, 100)
		equipWeapon(w, p, "egitim_yayi")
		m := testMonster(w, "kara_ayi", 106, 100)
		m.HP, m.MaxHP = 1<<30, 1<<30
		return w, p, m
	}
	bas := func(w *World, p *Player, m *Monster) {
		w.handleUseSkill(p, &pb.UseSkillRequest{SkillId: "tekli_ok", TargetId: m.ID})
	}
	atildi := func(p *Player) bool { return !p.combo.bas.IsZero() }

	w, p, m := kur()
	p.Moving, p.lastStep = true, time.Now()
	bas(w, p, m)
	w.okBekleyen(p, time.Now())
	if atildi(p) {
		t.Fatal("yürürken ok atılmamalı")
	}
	p.Moving = false
	w.okBekleyen(p, time.Now())
	if atildi(p) {
		t.Fatal("durduktan sonra yay.durma_suresi dolmadan atılmamalı")
	}
	p.lastStep = time.Now().Add(-400 * time.Millisecond)
	w.okBekleyen(p, time.Now())
	if !atildi(p) || p.okBekle.req != nil {
		t.Fatal("duran Okçu'nun bekleyen oku atılmalı")
	}

	// Uzun süre yürüyenin oku unutulur.
	w, p, m = kur()
	p.Moving, p.lastStep = true, time.Now()
	bas(w, p, m)
	w.okBekleyen(p, time.Now().Add(okBekleSure+time.Millisecond))
	p.Moving, p.lastStep = false, time.Time{}
	w.okBekleyen(p, time.Now())
	if atildi(p) {
		t.Fatal("eski basış unutulmalı")
	}

	// Combo adımını kilidin sonunda atan Okçu beklemeden atar.
	w, p, m = kur()
	p.combo.bas, p.combo.yapti = time.Now().Add(-1050*time.Millisecond), true
	p.lastStep = time.Now().Add(-50 * time.Millisecond)
	once := p.combo.bas
	bas(w, p, m)
	if p.combo.bas.Equal(once) {
		t.Fatal("geç combo adımından sonra ok hemen atılmalı")
	}
}

// Yavuz 26.12.2026: Büyücü koşarken hasar/zayıflatma büyüsü atamaz; basılan büyü durunca atılır. Işınlanma, Mana Kalkanı,
// düello skill'leri serbest.
func TestBuyucuKosarkenBuyuAtamaz(t *testing.T) {
	kur := func() (*World, *Player, *Monster) {
		w := detPvPWorld()
		p := fighterOf(t, w, 1, "Büyücü", 60, pb.CharacterClass_CLASS_MAGE, 100, 100)
		p.HP, p.MP = p.MaxHP, p.dv.MaxMP
		m := testMonster(w, "kara_ayi", 106, 100)
		m.HP, m.MaxHP = 1<<30, 1<<30
		p.Moving, p.lastStep = true, time.Now()
		return w, p, m
	}
	bas := func(w *World, p *Player, m *Monster, kod string) {
		w.handleUseSkill(p, &pb.UseSkillRequest{SkillId: kod, TargetId: m.ID, Point: &pb.Vec2{X: m.X, Z: m.Z}})
	}
	atildi := func(p *Player) bool { return !p.combo.bas.IsZero() }

	for _, kod := range []string{"ates_topu", "buz_mizragi", "alev_yagmuru", "zirh_eritme", "buz_kafesi", "meteor"} {
		w, p, m := kur()
		bas(w, p, m, kod)
		w.okBekleyen(p, time.Now())
		if atildi(p) {
			t.Fatalf("%s koşarken atılmamalı", kod)
		}
		p.Moving, p.lastStep = false, time.Now().Add(-400*time.Millisecond)
		w.okBekleyen(p, time.Now())
		if !atildi(p) || p.okBekle.req != nil {
			t.Fatalf("%s durunca atılmalı", kod)
		}
	}
	for _, kod := range []string{"isinlanma", "mana_kalkani"} {
		w, p, m := kur()
		bas(w, p, m, kod)
		if !atildi(p) {
			t.Errorf("%s koşarken de atılmalı", kod)
		}
	}

	// Durmadan koşanın büyüsü unutulur.
	w, p, m := kur()
	bas(w, p, m, "meteor")
	w.okBekleyen(p, time.Now().Add(okBekleSure+time.Millisecond))
	if atildi(p) || p.okBekle.req != nil || !p.okBekle.uyarildi {
		t.Error("koşmaya devam edenin büyüsü unutulmalı ve uyarı gitmeli")
	}

	// Kural bütün sınıfların saldırı skill'lerine işler; hareketli olanlara, güçlendirmeye, iyileştirmeye ve düelloya işlemez.
	serbest := map[string]bool{"atilim": true, "arkadan_vurus": true, "kacis_atisi": true}
	for _, sk := range w.data.Skills {
		want := !sk.Duel && !serbest[sk.Kod] && (sk.Tur == "hasar" || sk.Tur == "zayiflatma")
		q := fighterOf(t, w, 9, "Sınıf", 60, max(sk.Class, 1), 100, 100)
		if w.durmali(q, sk) != want {
			t.Errorf("%s: durmali %v", sk.Kod, w.durmali(q, sk))
		}
	}

	// Combo: Büyücü adımdan sonra durunca olur, durma süresini beklemez; koşmaya devam ederse olmaz.
	for _, durdu := range []bool{true, false} {
		w, p, _ := kur()
		p.Moving = false
		at := time.Now()
		w.spendSkill(p, w.data.Skills["ates_topu"], at, 0)
		for _, moving := range []bool{true, !durdu} {
			at = at.Add(200 * time.Millisecond)
			p.Moving, p.lastStep = moving, at
			w.comboAdim(p, 0.3, moving, at)
		}
		if p.combo.yapti != durdu || w.kosarkenOlmaz(p, w.data.Skills["ates_topu"], at) == durdu {
			t.Errorf("durdu=%v: combo %v", durdu, p.combo.yapti)
		}
	}
}

// Yavuz 26.12.2026: aynı kural Savaşçı, Hançer Çevik ve Sağlıkçı'da da var. Yakın dövüş skill'i durunca 0,1 sn'de çıkar.
func TestHerSinifKosarkenSaldiramaz(t *testing.T) {
	for _, c := range []struct {
		sinif pb.CharacterClass
		skill string
		dur   float64
	}{
		{pb.CharacterClass_CLASS_WARRIOR, "guclu_darbe", 0.1},
		{pb.CharacterClass_CLASS_WARRIOR, "yarma", 0.1},
		{pb.CharacterClass_CLASS_ROGUE, "zayiflatan_kesik", 0.1},
		{pb.CharacterClass_CLASS_PRIEST, "kutsal_isik", 0.3},
		{pb.CharacterClass_CLASS_PRIEST, "lanet", 0.3},
	} {
		w := detPvPWorld()
		p := fighterOf(t, w, 1, "Koşan", 60, c.sinif, 100, 100)
		p.MP = p.dv.MaxMP
		m := testMonster(w, "kara_ayi", 101.5, 100)
		m.HP, m.MaxHP = 1<<30, 1<<30
		now := time.Now()
		p.Moving, p.lastStep = true, now
		w.handleUseSkill(p, &pb.UseSkillRequest{SkillId: c.skill, TargetId: m.ID})
		if !p.combo.bas.IsZero() || p.okBekle.req == nil {
			t.Fatalf("%s koşarken atılmamalı, beklemeli", c.skill)
		}
		p.Moving = false
		sk := w.data.Skills[c.skill]
		if at := now.Add(time.Duration((c.dur - 0.02) * float64(time.Second))); !w.kosarkenOlmaz(p, sk, at) {
			t.Errorf("%s: %.2f sn dolmadan atılmamalı", c.skill, c.dur)
		}
		if at := now.Add(time.Duration((c.dur + 0.01) * float64(time.Second))); w.kosarkenOlmaz(p, sk, at) {
			t.Errorf("%s: %.2f sn dolunca atılmalı", c.skill, c.dur)
		}
		p.lastStep = now.Add(-time.Second)
		w.okBekleyen(p, time.Now())
		if p.combo.bas.IsZero() {
			t.Errorf("%s durunca atılmalı", c.skill)
		}
	}
}
