package game

import (
	"fmt"
	"math"
	"math/rand/v2"
	"os"
	"slices"
	"strings"
	"testing"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// Atak Sağlıkçısı'nın normal Güç topuzları (Yavuz kararı 18.12.2026): her 10 seviyede bir, saldırısı aynı kademedeki
// Şifacı Zekâ topuzununki; Savaşçı'nın normal kılıcının altında kalır.

// gucTopuzTablosu: kademe → (kod, Güç şartı, saldırı, aynı kademenin Zekâ topuzu, Savaşçı normal kılıcı).
var gucTopuzTablosu = []struct {
	sv                   int32
	kod                  string
	sart, saldiri        int32
	zekaTopuzu, savKilic string
}{
	{10, "tunc_gurz", 45, 23, "kutsal_topuz", "suvari_kilici"},
	{20, "demir_gurz", 80, 46, "gumus_topuz", "gumus_kilic"},
	{30, "celik_gurz", 115, 69, "mithril_topuz", "mithril_kilic"},
	{40, "runlu_gurz", 150, 92, "runlu_topuz", "runlu_kilic"},
	{50, "yildiz_gurz", 185, 115, "yildiz_topuz", "yildiz_kilic"},
	{60, "goksel_gurz", 200, 138, "goksel_topuz", "goksel_kilic"},
}

// normalSaglikciGucTopuzu: kademede Sağlıkçı'nın Güç şartlı normal (nadir/unique/boss olmayan) topuzları.
func normalSaglikciGucTopuzu(d *gamedata.Data, sv int32) []*gamedata.Item {
	var out []*gamedata.Item
	for _, it := range d.ItemOrder {
		if it.IsWeapon() && it.Seviye == sv && it.Req.Stat == "guc" && it.AllowedFor(pb.CharacterClass_CLASS_PRIEST) &&
			!it.Nadir && !it.Unique && it.Kaynak == "" {
			out = append(out, it)
		}
	}
	return out
}

// a) Her kademede (10-60) Sağlıkçı için Güç şartlı tam bir normal topuz; şart ve saldırı tablodaki gibi, Zekâ
// topuzuna eşit ve Savaşçı'nın normal kılıcından küçük.
func TestStrMaceTiers(t *testing.T) {
	d := loadTestData()
	for _, r := range gucTopuzTablosu {
		got := normalSaglikciGucTopuzu(d, r.sv)
		if len(got) != 1 || got[0].Kod != r.kod {
			t.Errorf("sv%d: tam bir normal Güç topuzu (%s) olmalı, bulunan %d", r.sv, r.kod, len(got))
			continue
		}
		it := got[0]
		if it.Req.Value != r.sart || it.Saldiri != r.saldiri {
			t.Errorf("%s: şart %d Güç, saldırı %d olmalı; %d / %d", it.Kod, r.sart, r.saldiri, it.Req.Value, it.Saldiri)
		}
		// Model: aynı ya da (0.81.0, Yavuz kararı) geçici modelde Zekâ topuzu ozel_topuz iken Güç topuzu ozel_gurz
		// (Zekâ topuzundan ayrı görünsün diye çekiç).
		z := d.Items[r.zekaTopuzu]
		modelUyar := z.Model == it.Model || (z.Model == "ozel_topuz" && it.Model == "ozel_gurz")
		if z.Saldiri != it.Saldiri || z.Seviye != it.Seviye || z.Fiyat != it.Fiyat ||
			z.Dukkanda != it.Dukkanda || z.Renk != it.Renk || !modelUyar {
			t.Errorf("%s: saldırı, fiyat, dükkân, renk ve model %s ile aynı olmalı", it.Kod, z.Kod)
		}
		if k := d.Items[r.savKilic]; it.Saldiri >= k.Saldiri {
			t.Errorf("%s: saldırı %d, Savaşçı kılıcının (%s %d) altında olmalı", it.Kod, it.Saldiri, k.Ad, k.Saldiri)
		}
		if !slices.Equal(it.Siniflar, []string{"saglikci"}) || it.Guc+it.Cev+it.Zeka+it.Day != 0 {
			t.Errorf("%s: yalnız Sağlıkçı taşır, ek stat yok", it.Kod)
		}
	}
	// 1. seviyede Güç topuzu yok (Cudgel'in şartı Zekâ 0, herkes takar).
	if got := normalSaglikciGucTopuzu(d, 1); len(got) != 0 {
		t.Errorf("1. seviyede Güç topuzu olmamalı: %v", got[0].Kod)
	}
}

// b) Her nadir ve unique Sağlıkçı silahının saldırısı, seviyesine eşit ya da altındaki en yakın normal Güç topuzununkinden
// büyük ya da eşit.
func TestRareHealerWeaponsAboveStrMace(t *testing.T) {
	d := loadTestData()
	n := 0
	for _, it := range d.ItemOrder {
		if !it.IsWeapon() || !it.AllowedFor(pb.CharacterClass_CLASS_PRIEST) || !(it.Nadir || it.Unique || it.Kaynak != "") {
			continue
		}
		var ref *gamedata.Item
		for _, r := range gucTopuzTablosu {
			if r.sv <= it.Seviye {
				ref = d.Items[r.kod]
			}
		}
		if ref == nil {
			continue
		}
		n++
		if it.Saldiri < ref.Saldiri {
			t.Errorf("%s (sv%d, %d) normal Güç topuzu %s'in (sv%d, %d) altında", it.Ad, it.Seviye, it.Saldiri, ref.Ad, ref.Seviye, ref.Saldiri)
		}
	}
	if n < 10 {
		t.Fatalf("yalnız %d nadir/unique Sağlıkçı silahı bulundu", n)
	}
}

// Havuzlarda Güç topuzu aynı kademenin Zekâ topuzuyla ağırlığı yarı yarıya paylaşır (10 → 5 + 5); toplam değişmez.
func TestStrMacePools(t *testing.T) {
	d := loadTestData()
	pairs := map[string]string{}
	for _, r := range gucTopuzTablosu {
		pairs[r.zekaTopuzu] = r.kod
	}
	seen := 0
	for _, h := range d.Pools {
		w := map[string]float64{}
		var total float64
		for _, e := range h.Esyalar {
			w[e.Esya] += e.Agirlik
			total += e.Agirlik
		}
		for z, g := range pairs {
			if w[z] == 0 && w[g] == 0 {
				continue
			}
			seen++
			if w[z] != 5 || w[g] != 5 {
				t.Errorf("%s: %s %v, %s %v; ikisi de 5 olmalı", h.Kod, z, w[z], g, w[g])
			}
		}
		if math.Mod(total, 10) != 0 {
			t.Errorf("%s: toplam ağırlık %v (10'un katı kalmalı)", h.Kod, total)
		}
	}
	if seen != 19 {
		t.Errorf("Güç topuzu 19 havuzda olmalı, %d", seen)
	}
}

// d) Bruxor 45 Güç ister (kendi statı); Güç topuzuyla Kutsal Darbe çalışır, Zekâ topuzuyla çalışmaz.
func TestBruxorStatReq(t *testing.T) {
	w := testWorld()
	p, tc := join(t, w, 1, "Rahip", 100, 100)
	p.Class, p.Level = pb.CharacterClass_CLASS_PRIEST, 25
	p.alloc = gamedata.Stats{}
	p.alloc.Guc = 44 - ownStats(w.data, p).Guc
	w.recalc(p)
	p.inv.Add(w.data, "tunc_gurz", 1)
	tc.drain()
	w.handleUseItem(p, &pb.UseItemRequest{Slot: slotOf(p, "tunc_gurz")})
	if e := errorReply(t, tc); e.Result != pb.ResultCode_ERR_STAT_TOO_LOW || !strings.Contains(e.Message, "45 Güç") {
		t.Fatalf("44 Güç'le ERR_STAT_TOO_LOW gelmeli: %v", e)
	}
	if p.inv.Equip[pb.EquipSlot_EQUIP_WEAPON] == "tunc_gurz" {
		t.Fatal("44 Güç'le Bruxor takılmamalı")
	}
	p.alloc.Guc++
	w.handleUseItem(p, &pb.UseItemRequest{Slot: slotOf(p, "tunc_gurz")})
	if p.inv.Equip[pb.EquipSlot_EQUIP_WEAPON] != "tunc_gurz" {
		t.Fatal("45 Güç'le Bruxor takılmalı")
	}

	// Kutsal Darbe: Bruxor'la vurur, Tusk'la (Zekâ topuzu) çalışmaz.
	w2 := detPvPWorld()
	r := fighterOf(t, w2, 1, "Rahip", 1, pb.CharacterClass_CLASS_PRIEST, 100, 100)
	foe := fighterOf(t, w2, 2, "Elif", 2, pb.CharacterClass_CLASS_WARRIOR, 101.5, 100)
	equipWeapon(w2, r, "kutsal_topuz")
	r.MP = 1000
	hp := foe.HP
	cast(w2, r, "kutsal_darbe", foe.ID)
	if foe.HP != hp || r.MP != 1000 {
		t.Fatal("Tusk'la Kutsal Darbe çalışmamalı, MP harcanmamalı")
	}
	equipWeapon(w2, r, "tunc_gurz")
	if w2.meleeRange(r) != 2.5 {
		t.Fatal("Bruxor'la yakın dövüş (2,5 m) olmalı")
	}
	cast(w2, r, "kutsal_darbe", foe.ID)
	if foe.HP >= hp || r.MP >= 1000 {
		t.Fatal("Bruxor'la Kutsal Darbe vurmalı")
	}
}

// Test botu: Güç'e puan vermiş Sağlıkçı, seviyesine uygun Güç topuzunu seçer (Zekâ'ya veren Zekâ topuzunu).
func TestBotPicksStrMace(t *testing.T) {
	w := testWorld()
	for _, r := range gucTopuzTablosu[1:] {
		p, _ := join(t, w, int64(r.sv), fmt.Sprintf("Bot%d", r.sv), 100, 100)
		p.Class, p.Level = pb.CharacterClass_CLASS_PRIEST, r.sv
		p.alloc = gamedata.Stats{Guc: allStr(w.data, pb.CharacterClass_CLASS_PRIEST, r.sv)}
		w.equipBotGear(p, r.sv, 0, botAtak)
		if got := p.inv.Equip[pb.EquipSlot_EQUIP_WEAPON]; got != r.kod {
			t.Errorf("sv%d Güç'lü Sağlıkçı botu %s almalı, aldı %s", r.sv, r.kod, got)
		}
		p.alloc = gamedata.Stats{Zeka: 200}
		w.equipBotGear(p, r.sv, 0, "")
		if got := p.inv.Equip[pb.EquipSlot_EQUIP_WEAPON]; got != r.zekaTopuzu {
			t.Errorf("sv%d Zekâ'lı Sağlıkçı botu %s almalı, aldı %s", r.sv, r.zekaTopuzu, got)
		}
	}
}

// allStr: bütün serbest puan Güç'e (stat sınırına kadar).
func allStr(d *gamedata.Data, c pb.CharacterClass, lv int32) int32 {
	return min(d.FreePointsTotal(lv), max(0, d.Genel.Stat.Sinir-d.BaseStats(c, lv).Guc))
}

// c) DENGE ÖLÇÜMÜ (Yavuz kararı 18.12.2026: ölçüm testi, yalnız istenince çalışır):
//
//	DENGE_OLCUM=1 go test -run TestStrMaceBalance -v ./internal/game
//
// 10, 20, ..., 60 her seviyede: bütün serbest puanı Güç'te Savaşçı + kademenin normal kılıcı ile bütün serbest puanı
// Güç'te Sağlıkçı + kademenin Güç topuzu (şartı tutmuyorsa bir alt kademe, hiç yoksa Cudgel) aynı zırhlı kuklaya 60 sn
// tek hedef vurur. Gerçek computeDerived, rollHit, saldırı aralığı, skill çarpanı/MP/bekleme, ortak bekleme, PvP'de
// pvp_carpan ve pvp.hasar_carpani. Skill sırası test botlarınınki: çarpanı büyük önce; Savaş Narası hazır olunca basılır.
// MP savaşın başında dolu, dövüşte dolmaz. Karşılaştırma için Zekâ'ya puan vermiş Şifacı (Zekâ topuzu) da ölçülür.
// Kutsal Işık'sız Atak oranı: aynı Atak Sağlıkçısı Kutsal Işık'ı hiç basmasa (sebebi görmek için).
// Oran %95'i geçerse "RAPOR" yazar; değer değiştirmez, testi düşürmez.
func TestStrMaceBalance(t *testing.T) {
	if os.Getenv("DENGE_OLCUM") == "" {
		t.Skip("ölçüm: DENGE_OLCUM=1 ile çalışır")
	}
	const runs = 200
	var sb strings.Builder
	sb.WriteString("\nSv | Mod | Savaşçı | Atak Sağlıkçısı (silah) | Oran | Kutsal Işık'sız Atak oranı | Şifacı (Zekâ) | Oran\n")
	for _, r := range gucTopuzTablosu {
		for _, pvp := range []bool{false, true} {
			war, _ := balanceDamage(t, pb.CharacterClass_CLASS_WARRIOR, r.sv, "guc", pvp, runs)
			atk, wk := balanceDamage(t, pb.CharacterClass_CLASS_PRIEST, r.sv, "guc", pvp, runs)
			heal, _ := balanceDamage(t, pb.CharacterClass_CLASS_PRIEST, r.sv, "zeka", pvp, runs)
			isiksiz, _ := balanceDamage(t, pb.CharacterClass_CLASS_PRIEST, r.sv, "guc", pvp, runs, "kutsal_isik")
			mod := "PvE"
			if pvp {
				mod = "PvP"
			}
			ratio := atk / war
			note := ""
			if ratio > 0.95 {
				note = "  RAPOR: %95 üstü"
			}
			fmt.Fprintf(&sb, "%d | %s | %.0f | %.0f (%s) | %.0f%% | %.0f%% | %.0f | %.0f%%%s\n", r.sv, mod, war, atk, wk, ratio*100,
				isiksiz/war*100, heal, heal/war*100, note)
		}
	}
	t.Log(sb.String())
}

// balanceDamage: sınıfın bütün serbest puanı stat'a vermiş karakterinin aynı kuklaya 60 sn'de ortalama hasarı.
func balanceDamage(t *testing.T, class pb.CharacterClass, lv int32, stat string, pvp bool, runs int, skip ...string) (float64, string) {
	t.Helper()
	w := testWorld()
	d := w.data
	p, _ := join(t, w, 1, "Olcum", 100, 100)
	p.Class, p.Level = class, lv
	base := d.BaseStats(class, lv)
	free := d.FreePointsTotal(lv)
	p.alloc = gamedata.Stats{}
	if stat == "guc" {
		p.alloc.Guc = min(free, max(0, d.Genel.Stat.Sinir-base.Guc))
		p.alloc.Day = free - p.alloc.Guc // sınırdan taşan (test botları gibi)
	} else {
		p.alloc.Zeka = min(free, max(0, d.Genel.Stat.Sinir-base.Zeka))
		p.alloc.Day = free - p.alloc.Zeka
	}
	// Silah: seviyeyi geçmeyen, şartı tutan en yüksek kademe normal silahı (yay hariç), şart statı istenen stat.
	own := ownStats(d, p)
	var weapon *gamedata.Item
	for _, it := range d.ItemOrder {
		if !it.IsWeapon() || !it.AllowedFor(class) || it.Nadir || it.Unique || it.Kaynak != "" || it.IsBow() ||
			it.Seviye > lv || !it.MeetsStatReq(own) {
			continue
		}
		if it.Req.Stat != stat && it.Seviye > 1 {
			continue
		}
		if weapon == nil || it.Seviye > weapon.Seviye || (it.Seviye == weapon.Seviye && it.Req.Stat == stat) {
			weapon = it
		}
	}
	if weapon == nil {
		t.Fatalf("%v sv%d: silah yok", class, lv)
	}
	p.inv.Equip[pb.EquipSlot_EQUIP_WEAPON] = weapon.Kod
	w.recalc(p)
	act := w.activeWeapon(p)

	var skills []*gamedata.Skill
	var nara *gamedata.Skill
	for _, sk := range d.SkillOrder {
		if sk.Class != class || sk.Seviye > lv || !sk.WeaponOK(act) || slices.Contains(skip, sk.Kod) {
			continue
		}
		switch {
		case sk.Tur == gamedata.SkillDamage:
			skills = append(skills, sk)
		case sk.Kod == "savas_narasi":
			nara = sk
		}
	}
	slices.SortStableFunc(skills, func(a, c *gamedata.Skill) int {
		switch {
		case a.Carpan > c.Carpan:
			return -1
		case a.Carpan < c.Carpan:
			return 1
		}
		return 0
	})
	var naraOran, naraSure float64
	if nara != nil {
		for _, e := range nara.Etkiler {
			if e.Tur == gamedata.FxAttack {
				naraOran, naraSure = e.Oran, e.Sure
			}
		}
	}

	dv := d.Genel.Dovus
	// Kukla: o seviyenin canavarının zırhı ve çevikliği (kurgu 13.1: zırh 2,2 × sv), direnç yok.
	dummy := fighter{Level: lv, Armor: int32(math.Round(2.2 * float64(lv))),
		Dex: int32(math.Round(float64(lv) * dv.CanavarCeviklik))}
	interval := w.attackInterval(p)
	const dt, limit = 0.05, 60.0
	total := 0.0
	for run := 0; run < runs; run++ {
		rng := rand.New(rand.NewPCG(uint64(run)+1, uint64(lv)))
		mp := float64(p.dv.MaxMP)
		ready := map[string]float64{}
		var nextAtk, gcd, naraEnd float64
		var dmg float64
		hit := func(mult, extra float64, elem string, now float64) {
			att := p.fighter()
			if now < naraEnd {
				att.Attack = int32(math.Round(float64(att.Attack) * (1 + naraOran)))
			}
			v, kind := rollHit(d, rng, att, dummy, mult, extra, elem)
			if kind == pb.CombatKind_MISS {
				return
			}
			if pvp {
				v = max(1, int32(math.Round(float64(v)*d.Genel.PvP.HasarCarpani)))
			}
			dmg += float64(v)
		}
		for now := 0.0; now < limit; now += dt {
			if now >= nextAtk {
				hit(1, 0, "", now)
				nextAtk = now + interval
			}
			if now < gcd {
				continue
			}
			if nara != nil && now >= ready[nara.Kod] && mp >= float64(nara.MP) {
				mp -= float64(nara.MP)
				ready[nara.Kod], gcd, naraEnd = now+nara.Bekleme, now+dv.OrtakBekleme, now+naraSure
				continue
			}
			for _, sk := range skills {
				if now < ready[sk.Kod] || mp < float64(sk.MP) {
					continue
				}
				mp -= float64(sk.MP)
				ready[sk.Kod], gcd = now+sk.Bekleme, now+dv.OrtakBekleme
				mult := sk.Carpan
				if pvp && sk.PvpCarpan > 0 {
					mult = sk.PvpCarpan
				}
				hit(mult, sk.EkKritik, sk.Element, now)
				break
			}
		}
		total += dmg
	}
	return total / float64(runs), weapon.Ad
}
