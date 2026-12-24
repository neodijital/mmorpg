package game

import (
	"fmt"
	"math"
	"os"
	"slices"
	"strings"
	"sync"
	"testing"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// Okçu'nun nadir ve unique yayları (Yavuz isteği 18.12.2026): her yay aynı seviyedeki nadir/unique Çevik hançerinin
// karşılığı (saldırı × 1,1; şart, ek stat, fiyat, nadirlik aynı), hançerle aynı kaynaktan düşer (hançerin payı ikiye
// bölünür) ve Çevik setinde silah parçası olarak hançerin alternatifi sayılır.

// yay → (hançer, ad)
var rareBows = []struct{ bow, dagger, ad string }{
	{"haydut_yayi", "haydut_hanceri", "Thornshot"},
	{"gulyabani_yayi", "gulyabani_pencesi", "Gravestring"},
	{"gece_yayi", "gece_hancerleri", "Duskwing"},
	{"akrep_yayi", "akrep_ignesi_hancer", "Venomarc"},
	{"kara_cam_yayi", "kara_cam_hanceri", "Obsidarc"},
	{"akinci_yayi", "akinci_hanceri", "Valor Bow"},
	{"kahraman_akinci_yayi", "kahraman_akinci_silahi", "Titan Bow"},
	{"efsane_akinci_yayi", "efsane_akinci_silahi", "Dragonlord Bow"},
}

// Gerçek yay modelleri: Yavuz'un Tripo yayları (20.12.2026) ve nadir yaylar (Tripo, 22.12.2026).
func gercekYayModeli(kod string) string {
	m := map[string]string{"akinci_yayi": "yay_valor", "kahraman_akinci_yayi": "yay_titan", "efsane_akinci_yayi": "yay_dragonlord",
		"haydut_yayi": "yay_haydut", "gulyabani_yayi": "yay_gulyabani", "gece_yayi": "yay_gece", "akrep_yayi": "yay_akrep",
		"kara_cam_yayi": "yay_kara_cam"}
	if v, ok := m[kod]; ok {
		return v
	}
	return "yay_yer_tutucu"
}

// a) Veri: 8 yay tablodaki gibi.
func TestRareBowData(t *testing.T) {
	d := loadTestData()
	want := map[string]int32{"haydut_yayi": 14, "gulyabani_yayi": 37, "gece_yayi": 51, "akrep_yayi": 78,
		"kara_cam_yayi": 125, "akinci_yayi": 79, "kahraman_akinci_yayi": 145, "efsane_akinci_yayi": 190}
	for _, r := range rareBows {
		b, h := d.Items[r.bow], d.Items[r.dagger]
		if b == nil || h == nil {
			t.Fatalf("%s ya da %s yok", r.bow, r.dagger)
		}
		if !b.IsBow() || b.Ad != r.ad || b.Tur != "silah" || !b.AllowedFor(pb.CharacterClass_CLASS_ROGUE) ||
			b.AllowedFor(pb.CharacterClass_CLASS_WARRIOR) || b.Model != gercekYayModeli(r.bow) {
			t.Errorf("%s: Çevik'e ait, doğru modelli %q adlı yay olmalı: %+v", r.bow, r.ad, b)
		}
		if b.Saldiri != want[r.bow] || b.Saldiri != int32(math.Round(float64(h.Saldiri)*1.1)) {
			t.Errorf("%s: saldırı %d, beklenen %d (hançer %d × 1,1)", r.bow, b.Saldiri, want[r.bow], h.Saldiri)
		}
		if b.Req != h.Req || b.Seviye != h.Seviye || b.Fiyat != h.Fiyat || b.Nadir != h.Nadir || b.Unique != h.Unique ||
			b.Cev != h.Cev || b.Guc != h.Guc || b.Zeka != h.Zeka || b.Day != h.Day || b.Renk != h.Renk ||
			b.Aciklama != h.Aciklama || b.Kaynak != h.Kaynak {
			t.Errorf("%s: şart, seviye, ek stat, fiyat, nadirlik, renk ve açıklama %s ile aynı olmalı\nyay    %+v\nhançer %+v",
				r.bow, r.dagger, b, h)
		}
	}
}

// b) Düşme: hançer + yay şansı eski hançer şansına eşit; havuz toplamları değişmedi.
func TestRareBowDrops(t *testing.T) {
	d := loadTestData()
	// canavar → hançer → eski şans
	old := map[string]map[string]float64{
		"haydut_ciragi": {"haydut_hanceri": 0.4}, "gulyabani": {"gulyabani_pencesi": 0.3},
		"karabasan": {"gece_hancerleri": 0.25}, "kertenkele_savascisi": {"gece_hancerleri": 0.25},
		"kum_akrebi": {"akrep_ignesi_hancer": 0.4}, "kara_cam_akrebi": {"kara_cam_hanceri": 0.4},
	}
	bowOf := map[string]string{}
	for _, r := range rareBows {
		bowOf[r.dagger] = r.bow
	}
	for mk, hs := range old {
		m := d.Monsters[mk]
		if m == nil {
			t.Fatalf("%s yok", mk)
		}
		for h, s := range hs {
			var sh, sb float64
			for _, dr := range m.Dusenler {
				switch dr.Esya {
				case h:
					sh += dr.Sans
				case bowOf[h]:
					sb += dr.Sans
				}
			}
			if math.Abs(sh-s/2) > 1e-9 || math.Abs(sb-s/2) > 1e-9 {
				t.Errorf("%s: %s %v + %s %v, beklenen %v + %v (eski %v)", mk, h, sh, bowOf[h], sb, s/2, s/2, s)
			}
		}
	}
	// Yay başka hiçbir canavardan düşmez.
	for _, m := range d.MonsterOrder {
		for _, dr := range m.Dusenler {
			for _, r := range rareBows {
				if dr.Esya == r.bow && old[m.Kod][r.dagger] == 0 {
					t.Errorf("%s: %s düşürmemeli", m.Kod, r.bow)
				}
			}
		}
	}
	// havuz → (hançer, eski toplam); Çayırlar ve Kanyon 23.12.2026: kalkan nadir zırhlarla 40 → 20, 70 → 60
	pools := map[string]struct {
		dagger string
		total  float64
	}{
		"nadir_cayirlar": {"haydut_hanceri", 20}, "nadir_kanyon": {"akrep_ignesi_hancer", 60},
		"nadir_kul": {"kara_cam_hanceri", 220}, "unique_k3": {"akinci_hanceri", 270},
		"unique_kahraman_3": {"kahraman_akinci_silahi", 200}, "unique_efsane_3": {"efsane_akinci_silahi", 200},
	}
	for pk, want := range pools {
		h := d.Pools[pk]
		if h == nil {
			t.Fatalf("havuz %s yok", pk)
		}
		var total, wh, wb float64
		for _, e := range h.Esyalar {
			total += e.Agirlik
			switch e.Esya {
			case want.dagger:
				wh = e.Agirlik
			case bowOf[want.dagger]:
				wb = e.Agirlik
			default:
				if e.Agirlik != 10 {
					t.Errorf("%s: %s ağırlığı %v, değişmemeliydi (10)", pk, e.Esya, e.Agirlik)
				}
			}
		}
		if total != want.total || wh != 5 || wb != 5 {
			t.Errorf("%s: toplam %v (beklenen %v), hançer %v, yay %v (beklenen 5 + 5)", pk, total, want.total, wh, wb)
		}
	}
	// Yaylar başka havuzda yok; kutu ve boss hançerlerine yay eklenmedi.
	for _, h := range d.Pools {
		if _, ok := pools[h.Kod]; ok {
			continue
		}
		for _, e := range h.Esyalar {
			for _, r := range rareBows {
				if e.Esya == r.bow {
					t.Errorf("%s: %s bu havuzda olmamalı", h.Kod, r.bow)
				}
			}
		}
	}
}

// c) Set: Valor seti yayla da hançerle de 5 parça; ikisi aynı anda takılamaz; set bonusu aynı.
func TestBowSetAlternative(t *testing.T) {
	d := loadTestData()
	for _, pre := range []string{"", "kahraman_", "efsane_"} {
		h, y := pre+"akinci_silahi", pre+"akinci_yayi"
		if pre == "" {
			h = "akinci_hanceri"
		}
		set := d.SetOf[y]
		if set == nil || set != d.SetOf[h] {
			t.Fatalf("%s, %s ile aynı sette olmalı", y, h)
		}
		// 6 asıl parça + miğfer, eldiven, çizme (21.12.2026).
		if len(set.Yuvalar) != 9 {
			t.Fatalf("%s: %d parça yuvası, beklenen 9", set.Ad, len(set.Yuvalar))
		}
		four := []string{pre + "akinci_kemeri", pre + "akinci_kupesi", pre + "akinci_yuzugu", pre + "akinci_gerdanligi"}
		withH, withY := append(slices.Clone(four), h), append(slices.Clone(four), y)
		if set.Count(withH) != 5 || set.Count(withY) != 5 {
			t.Fatalf("%s: hançerle %d, yayla %d parça; ikisi de 5 olmalı", set.Ad, set.Count(withH), set.Count(withY))
		}
		if bh, by := d.SetBonuses(withH, "cev"), d.SetBonuses(withY, "cev"); bh != by || bh.Saldiri == 0 {
			t.Fatalf("%s: set bonusu hançerle %+v, yayla %+v; aynı olmalı", set.Ad, bh, by)
		}
		// Kod listesinde ikisi birden olsa bile tek parça sayılır.
		if n := set.Count(append(slices.Clone(withH), y)); n != 5 {
			t.Fatalf("%s: hançer + yay %d parça sayıldı, 5 olmalı", set.Ad, n)
		}
	}
	// Valor seti oyunda: hançer takılıyken yay takılınca hançer çantaya döner, set 5 parça kalır.
	w := testWorld()
	p := skillUser(t, w, 1, "Okcu", pb.CharacterClass_CLASS_ROGUE, 100, 100)
	p.Level = 30
	equipWeapon(w, p, "akinci_hanceri")
	for s, k := range map[pb.EquipSlot]string{pb.EquipSlot_EQUIP_BELT: "akinci_kemeri", pb.EquipSlot_EQUIP_EARRING1: "akinci_kupesi",
		pb.EquipSlot_EQUIP_RING1: "akinci_yuzugu", pb.EquipSlot_EQUIP_NECKLACE: "akinci_gerdanligi"} {
		p.inv.Equip[s] = k
	}
	w.recalc(p)
	withDagger := p.dv
	p.inv.Slots[5] = Slot{ID: "akinci_yayi", Count: 1}
	w.equip(p, 5, w.data.Items["akinci_yayi"], "")
	if p.inv.Equip[pb.EquipSlot_EQUIP_WEAPON] != "akinci_yayi" || p.inv.Slots[5].ID != "akinci_hanceri" {
		t.Fatalf("yay takılınca hançer çantaya dönmeli: silah %q, yuva %+v", p.inv.Equip[pb.EquipSlot_EQUIP_WEAPON], p.inv.Slots[5])
	}
	worn := []string{}
	for _, k := range p.inv.Equip {
		if k != "" {
			worn = append(worn, k)
		}
	}
	if n := d.SetOf["akinci_yayi"].Count(worn); n != 5 {
		t.Fatalf("yayla Valor seti %d parça, beklenen 5", n)
	}
	// Set bonusu aynı: saldırı farkı yalnız silahın kendi saldırı farkı kadar.
	diff := p.dv.Attack - withDagger.Attack
	if p.dv.Stats != withDagger.Stats || diff <= 0 {
		t.Fatalf("yayla statlar %+v, hançerle %+v; saldırı farkı %d", p.dv.Stats, withDagger.Stats, diff)
	}
}

// d) Denge ölçümü (değer değiştirmez, yalnız ölçer; Yavuz isteği 18.12.2026):
//
//	DENGE_OLCUM=1 go test -run TestRareBowBalance -v -timeout 30m ./internal/game
//
// 20, 27, 43, 46 ve 60. seviyede bütün serbest puanı Çeviklik'e vermiş (sınırdan taşanı Dayanıklılık'a) iki Çevik:
// biri nadir/unique hançerle (hançer skill'leri), öbürü aynı kademenin yayıyla (Okçu skill'leri). Kalan eşya o
// seviyeye kadarki en iyi normal eşya (+0), buff ve iksir yok. Gerçek oyun döngüsü: skill bekleme süreleri, ortak
// bekleme, saldırı aralığı, MP ve PvP çarpanları sunucunun kendi kodu. Hareketli skill'ler (Atılım, Kaçış Atışı)
// kullanılmaz. Hedef 60 sn boyunca ölmez (canı her adımda dolar), vuranın canı da dolar.
// PvE hedefi: o seviyeye en yakın normal canavar (kıpırdamaz). PvP hedefi: aynı seviyede, normal eşyalı Savaşçı
// (karşılık vermez, canı her adımda dolar). Zırh ve dirençler gerçek. PvP en az seviyesi ölçüm için 1.
// Gerçek zamanlı, bütün dövüşler aynı anda: ~2-3 dk. DENGE_OLCUM_TEKRAR (varsayılan 3).
func TestRareBowBalance(t *testing.T) {
	if os.Getenv("DENGE_OLCUM") == "" {
		t.Skip("ölçüm: DENGE_OLCUM=1 ile çalışır")
	}
	rep := 3
	fmt.Sscan(os.Getenv("DENGE_OLCUM_TEKRAR"), &rep)
	d := loadTestData()
	cases := []struct {
		lvl         int32
		dagger, bow string
	}{
		{20, "gece_hancerleri", "gece_yayi"}, {27, "akrep_ignesi_hancer", "akrep_yayi"},
		{43, "kara_cam_hanceri", "kara_cam_yayi"}, {46, "kahraman_akinci_silahi", "kahraman_akinci_yayi"},
		{60, "efsane_akinci_silahi", "efsane_akinci_yayi"},
	}
	type key struct {
		ci       int
		bow, pvp bool
	}
	res := map[key][]float64{}
	var mu sync.Mutex
	var wg sync.WaitGroup
	for ci, c := range cases {
		for _, bow := range []bool{false, true} {
			for _, pvp := range []bool{false, true} {
				for run := 0; run < rep; run++ {
					wg.Add(1)
					go func() {
						defer wg.Done()
						kod := c.dagger
						if bow {
							kod = c.bow
						}
						v := rareWeaponDamage(t, c.lvl, kod, bow, pvp, 60*time.Second)
						mu.Lock()
						res[key{ci, bow, pvp}] = append(res[key{ci, bow, pvp}], v)
						mu.Unlock()
					}()
				}
			}
		}
	}
	wg.Wait()
	avg := func(v []float64) float64 {
		s := 0.0
		for _, x := range v {
			s += x
		}
		return s / float64(max(1, len(v)))
	}
	var sb strings.Builder
	sb.WriteString(fmt.Sprintf("\n60 sn tek hedef hasarı (ortalama, %d tekrar), bütün serbest puan Çeviklik'te, +0 eşya\n", rep))
	sb.WriteString("sv | hançer (saldırı) | yay (saldırı) | PvE hançer | PvE yay | PvE yay/hançer | PvP hançer | PvP yay | PvP yay/hançer\n")
	var over []string
	for ci, c := range cases {
		h, b := d.Items[c.dagger], d.Items[c.bow]
		pe, pb_ := avg(res[key{ci, false, false}]), avg(res[key{ci, true, false}])
		ve, vb := avg(res[key{ci, false, true}]), avg(res[key{ci, true, true}])
		sb.WriteString(fmt.Sprintf("%d | %s (%d) | %s (%d) | %.0f | %.0f | %%%.0f | %.0f | %.0f | %%%.0f\n", c.lvl,
			h.Ad, h.Saldiri, b.Ad, b.Saldiri, pe, pb_, 100*pb_/pe, ve, vb, 100*vb/ve))
		if pb_ > 1.1*pe || vb > 1.1*ve {
			over = append(over, fmt.Sprintf("sv%d", c.lvl))
		}
	}
	if len(over) > 0 {
		sb.WriteString("UYARI: yaylı Okçu hançerli Çevik'in %110'unu geçiyor: " + strings.Join(over, ", ") + " (değer değiştirilmedi)\n")
	}
	var top *gamedata.Item
	for _, it := range d.ItemOrder {
		if it.IsWeapon() && (top == nil || it.Saldiri > top.Saldiri) {
			top = it
		}
	}
	sb.WriteString(fmt.Sprintf("En yüksek saldırılı silah: %s (%d)\n", top.Ad, top.Saldiri))
	t.Log(sb.String())
}

// rareWeaponDamage: lvl seviyesinde, bütün serbest puanı Çeviklik'te, kod silahlı Çevik'in lim süresinde tek hedefe
// verdiği toplam hasar.
func rareWeaponDamage(t *testing.T, lvl int32, kod string, bow, pvp bool, lim time.Duration) float64 {
	w := pvpWorld()
	w.data.Maps[0].PvP = pvp
	d := w.data
	d.Genel.PvP.MinSeviye = 1 // ölçüm: 20 ve 27. seviyede de PvP hasarı ölçülsün (oyunda PvP en az pvp.min_seviye)
	cfg := &w.data.Genel.GM.TestBotlari
	cfg.Acik, cfg.Buff, cfg.EsyaSeviyesi, cfg.Arti, cfg.Iksir, cfg.DirilmeSn = true, false, lvl, 0, 0, 1e6
	gm := pvpPlayer(t, w, 1, "Yavuz", 1, 60, 950, 950)
	gm.gm = true
	yol := botHancer
	if bow {
		yol = botOkcu
	}
	p := w.spawnBuildBot(gm, true, 0, botBuild{pb.CharacterClass_CLASS_ROGUE, yol}, pb.Faction(1), lvl, 300, 300, 0, 1)
	p.bot.noBuff = true
	// Bütün serbest puan Çeviklik'e (sınırdan taşan Dayanıklılık'a).
	base := d.BaseStats(p.Class, lvl)
	free := d.FreePointsTotal(lvl)
	p.alloc = gamedata.Stats{Cev: min(free, max(0, d.Genel.Stat.Sinir-base.Cev))}
	p.alloc.Day = free - p.alloc.Cev
	it := d.Items[kod]
	if !it.MeetsStatReq(ownStats(d, p)) {
		t.Errorf("sv%d: %s şartı (%s) tutmuyor", lvl, it.Ad, it.StatReqText())
	}
	p.inv.Equip[pb.EquipSlot_EQUIP_WEAPON] = kod
	w.recalc(p)
	p.HP, p.MP = p.MaxHP, p.dv.MaxMP

	var tID uint32
	var tpos func() (float32, float32)
	var tRadius float32
	var hp func() (int32, int32, bool)
	var heal func()
	if pvp {
		tg := w.spawnBuildBot(gm, false, 1, botBuild{pb.CharacterClass_CLASS_WARRIOR, ""}, pb.Faction(2), lvl, 300, 306, 0, 1)
		tg.bot.noBuff = true
		tID, tRadius = tg.ID, 0.5
		tpos = func() (float32, float32) { return tg.X, tg.Z }
		// Hasar: PvP dövüş özetindeki vuruş toplamı (pvpDamage; can her adımda dolar, recalc canı azami cana kırptığı
		// için büyük can verilemez).
		var raw, seen int64
		hp = func() (int32, int32, bool) {
			r := tg.pvpFight.raw
			if r < seen { // yeni dövüş başladı
				seen = 0
			}
			raw += r - seen
			seen = r
			return 0, int32(min(raw, math.MaxInt32)), tg.Dead
		}
		heal = func() { tg.HP = tg.MaxHP }
	} else {
		n, _, _ := pveMonsters(d, lvl)
		m := testMonster(w, n, 300, 306)
		// Kukla: yerinden kıpırdamaz (kovalayıp evine dönerken canı dolmasın), canı çok büyük.
		def := *m.def
		def.Hiz = 0
		m.def = &def
		m.MaxHP, m.HP = 1<<30, 1<<30
		tID, tRadius = m.ID, m.radius()
		tpos = func() (float32, float32) { return m.X, m.Z }
		hp = func() (int32, int32, bool) { return m.HP, m.MaxHP, m.Dead }
		heal = func() { m.HP = m.MaxHP }
	}
	w.testBots = nil // ikisinin de yapay zekâsını bu test sürer (hedef karşılık vermez)
	total := 0.0
	start := time.Now()
	for time.Since(start) < lim {
		time.Sleep(50 * time.Millisecond)
		now := time.Now()
		tx, tz := tpos()
		w.balanceStep(p, tID, tx, tz, tRadius, now)
		w.doTick()
		h, mx, dead := hp()
		if dead {
			t.Errorf("sv%d %s: hedef öldü (tek adımda canından fazla hasar)", lvl, it.Ad)
			break
		}
		if pvp {
			total = float64(mx)
		} else {
			total += float64(mx - h)
		}
		heal()
		p.HP = p.MaxHP
	}
	return total * lim.Seconds() / max(0.001, time.Since(start).Seconds())
}

// balanceStep: pveBotStep gibi, ama hedef canavar ya da oyuncu olabilir: menzilin %80'inde durur, hazır olan en güçlü
// hasar skill'ini kullanır (hareketli ve buff bozan skill'ler hariç); normal saldırı sunucunun.
func (w *World) balanceStep(p *Player, tID uint32, tx, tz, tRadius float32, now time.Time) {
	if p.Dead {
		return
	}
	reach := float32(w.meleeRange(p))
	keep := max(reach*0.8, 1.5)
	d := float32(math.Sqrt(float64(dist2(p.X, p.Z, tx, tz))))
	if d > reach {
		dx, dz := p.X-tx, p.Z-tz
		l := max(d, 0.01)
		w.teleport(p, tx+dx/l*keep, tz+dz/l*keep)
		d = keep
	}
	p.target = tID
	if now.Before(p.gcdUntil) {
		return
	}
	for _, sk := range p.bot.skills {
		if sk.Tur != gamedata.SkillDamage || !w.skillReady(p, sk, now) || sk.BuffBozma || sk.Hareket != "" {
			continue
		}
		r := w.skillRange(p, sk) + float32(w.data.Genel.Dovus.MenzilPayi) + tRadius
		if sk.Alan == gamedata.AreaAroundSelf {
			r = float32(sk.Yaricap) + tRadius
		}
		if d > r {
			continue
		}
		var pt *pb.Vec2
		if sk.Alan == gamedata.AreaGround {
			pt = &pb.Vec2{X: tx, Z: tz}
		}
		w.castBot(p, sk, tID, pt)
		return
	}
}
