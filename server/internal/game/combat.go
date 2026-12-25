package game

import (
	"math"
	"math/rand/v2"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// derived, oyuncunun özellik ve ekipmanından hesaplanan dövüş değerleri.
type derived struct {
	Stats  gamedata.Stats
	MaxHP  int32
	MaxMP  int32
	Attack int32
	Armor  int32
	Crit   float64
	Res    resists
	// HealPower: şifa gücü = silah (eşya) saldırısı + Zekâ × genel.yaml → sifa.zeka_carpani. Şifa, Toplu Şifa,
	// Kutsal Alan ve Işık Kalkanı bununla hesaplanır (Güç topuzlu Atak Sağlıkçısında da Zekâ'yla; kurgu 4.1).
	HealPower int32
	// Ozel: giyili zindan eşyalarının özel bonusları (ozel_bonus.go).
	Ozel gamedata.OzelBonus
}

// resists: takılardan gelen dirençler ve savunmalar (kurgu 3.4).
type resists struct {
	Fire, Ice, Lightning int32
	Sword, Dagger        int32 // yüzde
}

// scaled: bütün dirençler k katı (Sınır Savaşı savunma bonusu).
func (r resists) scaled(k float64) resists {
	if k == 1 {
		return r
	}
	f := func(v int32) int32 { return int32(math.Round(float64(v) * k)) }
	return resists{f(r.Fire), f(r.Ice), f(r.Lightning), f(r.Sword), f(r.Dagger)}
}

func (r resists) of(elem string) int32 {
	switch elem {
	case gamedata.ElemFire:
		return r.Fire
	case gamedata.ElemIce:
		return r.Ice
	case gamedata.ElemLightning:
		return r.Lightning
	}
	return 0
}

// computeDerived: kurgu belgesi "2. Karakter özellikleri" ve "3.2 Hasar formülü".
// vitMul: Dayanıklılık çarpanı (Kutsama, kurgu 4.1); etkisizken 1.
// statMods: etkilerden gelen değişiklikler: Dayanıklılık çarpanı (Kutsama), Can ve Defans buff'ları (sabit).
type statMods struct {
	vitMul          float64
	hpAdd, armorAdd int32
	atkRate         float64 // kostüm: saldırı bu oranda artar (şifa gücü artmaz)
	// gm: GM'in silahı stat şartını tutmasa da sayılır (GM her şeyi takar).
	gm bool
}

func computeDerived(d *gamedata.Data, class pb.CharacterClass, level int32, alloc gamedata.Stats, inv *Inventory, mods statMods) derived {
	vitMul := mods.vitMul
	cl := d.Classes[class]
	dv := d.Genel.Dovus
	own := d.BaseStats(class, level).Add(alloc) // karakterin kendi statı: stat şartı buna bakar
	st := own
	var weaponAtk, gearArmor int32
	var worn []string         // giyili eşya kodları (set sayımı)
	var weapon *gamedata.Item // takılı ve şartı tutan silah
	var r derived
	// Saldırıyı büyüten stat: takılı silahın stat şartının statı (Güç şartlı topuz Güç'le), silahsızken ya da silah
	// şartı tutmuyorken sınıfın ana statı.
	scale := cl.AnaOzellik
	for slot := 1; slot < len(inv.Equip); slot++ {
		if it := d.Items[inv.Equip[slot]]; it != nil {
			if it.IsWeapon() && !mods.gm && !it.MeetsStatReq(own) {
				// Kendi statı şartın altına inmiş (puan sıfırlama vb.): silah elde kalır, saldırısı sayılmaz.
				st = st.Add(it.Bonus())
				worn = append(worn, it.Kod) // set parçası olarak yine sayılır
				continue
			}
			if it.IsWeapon() {
				weapon = it
				if it.Req.Stat != "" {
					scale = it.Req.Stat
				}
			}
			worn = append(worn, it.Kod)
			if kirik := inv.EquipWear[slot] >= gamedata.MaxWear && d.Genel.Tamir.Acik; !kirik || it.IsAccessory() {
				r.Ozel = r.Ozel.Add(it.Ozel)
			}
			if it.IsAccessory() {
				// Takı: birleştirme artısı (birlestirme.yaml) stat, saldırı, zırh ve dirençleri büyütür.
				a := d.AccessoryPlus(it, inv.EquipPlus[slot])
				st = st.Add(a.Bonus)
				r.Res.Fire += a.Alev
				r.Res.Ice += a.Buz
				r.Res.Lightning += a.Yildirim
				r.Res.Sword += a.Kilic
				r.Res.Dagger += a.Hancer
				weaponAtk += a.Saldiri
				gearArmor += a.Zirh
				continue
			}
			st = st.Add(it.Bonus())
			r.Res.Fire += it.AlevDirenci
			r.Res.Ice += it.BuzDirenci
			r.Res.Lightning += it.YildirimDirenci
			r.Res.Sword += it.KilicSavunmasi
			r.Res.Dagger += it.HancerSavunmasi
			if inv.EquipWear[slot] >= gamedata.MaxWear && d.Genel.Tamir.Acik {
				continue // kırık eşya: saldırısı ve zırhı sayılmaz (stat bonusu ve set sayımı kalır)
			}
			atk, arm := PlusStats(d, it, inv.EquipPlus[slot])
			weaponAtk += atk
			gearArmor += arm
		}
	}
	// Set bonusu (setler.yaml): giyili farklı parça sayısına göre, basamaklar birikir. Stat şartına sayılmaz (own).
	sb := d.SetBonuses(worn, cl.AnaOzellik)
	st = st.Add(sb.Stats)
	weaponAtk += sb.Saldiri
	r.Res.Fire += sb.Direnc
	r.Res.Ice += sb.Direnc
	r.Res.Lightning += sb.Direnc
	r.Res.Sword += sb.Savunma
	r.Res.Dagger += sb.Savunma
	if vitMul != 1 {
		st.Day = int32(math.Round(float64(st.Day) * vitMul))
	}
	r.Stats = st
	r.MaxHP = max(1, cl.HP+(level-1)*cl.HPPerLevel(weapon)+st.Day*d.HPDayaniklilik+mods.hpAdd)
	r.MaxMP = max(0, cl.MP+(level-1)*cl.MPSeviyeBasi+st.Zeka*d.MPZeka)
	r.Attack = max(1, weaponAtk+int32(math.Round(float64(st.Get(scale))*dv.AnaOzellikCarpani)))
	r.Attack += int32(math.Round(float64(r.Attack) * mods.atkRate))
	r.HealPower = max(1, weaponAtk+int32(math.Round(float64(st.Zeka)*d.Genel.Sifa.ZekaCarpani)))
	armor := float64(gearArmor) + math.Round(float64(st.Day)*dv.DayaniklilikZirhCarpan)
	if cl.ZirhCarpani > 0 {
		armor *= cl.ZirhCarpani // Çevik: hafif defans
	}
	r.Armor = max(0, int32(math.Round(armor))+mods.armorAdd)
	if cl.ZirhBuyuDirenci > 0 {
		// Savaşçı: ağır zırh büyüyü de bir ölçüde keser (zırhın bir oranı üç elementin direncine eklenir).
		add := int32(math.Round(float64(r.Armor) * cl.ZirhBuyuDirenci))
		r.Res.Fire += add
		r.Res.Ice += add
		r.Res.Lightning += add
	}
	r.Crit = min(dv.KritikTaban+float64(st.Cev)*dv.KritikCeviklikBasina, dv.KritikEnFazla)
	return r
}

// fighter, bir vuruşun iki tarafının hesaba giren değerleri.
type fighter struct {
	Level  int32
	Attack int32
	Armor  int32
	Dex    int32
	Crit   float64
	Class  pb.CharacterClass // oyuncunun sınıfı (canavarda CLASS_NONE)
	Res    resists
	// Etkilerden: Miss saldıranın ek ıskalama şansı (körlük), SpellMul saldıranın büyü hasarı çarpanı.
	Miss     float64
	SpellMul float64
	// PhysMul: fiziksel vuruşun saldırı çarpanı (Atak SC: 1.10). Büyüye etki etmez. 0 = 1.
	PhysMul float64
}

// rollHit, bir vuruşun sonucunu hesaplar. mult: skill çarpanı (normal saldırıda 1). elem: büyünün elementi
// (alev, buz, yildirim); boşsa fiziksel vuruş. Kurgu 3.2 ve 3.4.
func rollHit(d *gamedata.Data, rng *rand.Rand, att, def fighter, mult, extraCrit float64, elem string) (int32, pb.CombatKind) {
	return rollHitZ(d, rng, att, def, mult, extraCrit, elem, 1)
}

// rollHitZ: rollHit, zırhın fiziksel vuruştan düşen payı zirhPayi katıyla (1 = tam). Saniyede bir basılan ana
// skill'de (yetenekler.yaml → zirh_payi) zırh vuruş başına orantılı düşer: bekleme 4 sn'den 1 sn'ye inince 4 vuruşun
// toplamı eski tek vuruşla aynı kalsın (yoksa zırh 4 kez düşer).
func rollHitZ(d *gamedata.Data, rng *rand.Rand, att, def fighter, mult, extraCrit float64, elem string, zirhPayi float64) (int32, pb.CombatKind) {
	dv := d.Genel.Dovus
	hit := dv.IsabetTaban - float64(def.Level-att.Level)*dv.SeviyeFarkiBasina - float64(def.Dex)*dv.KacinmaCeviklikBasina
	hit = min(max(hit, dv.IsabetEnAz), dv.IsabetEnFazla) - att.Miss
	if rng.Float64() >= hit {
		return 0, pb.CombatKind_MISS
	}
	atk := float64(att.Attack) * mult
	roll := 1 + (rng.Float64()*2-1)*dv.RastgeleSapma
	var dmg float64
	if elem != "" {
		// Büyü: zırh etkilemez, hedefin o elementteki direnci azaltır.
		dmg = atk * dv.BuyuCarpani * roll * dv.DirencOlcegi / (dv.DirencOlcegi + float64(max(0, def.Res.of(elem))))
		if att.SpellMul > 0 {
			dmg *= att.SpellMul // Büyü Kesen Vuruş
		}
	} else {
		if att.PhysMul > 0 {
			atk *= att.PhysMul // Atak SC yalnız fiziksel saldırıyı artırır
		}
		dmg = atk*roll - float64(def.Armor)*dv.ZirhEtkisi*zirhPayi
		dmg = max(dmg, atk*dv.EnAzHasarOrani)
		// Kılıç Savunması Savaşçı'nın, Hançer Savunması Çevik'in fiziksel vuruşunu yüzde azaltır.
		switch att.Class {
		case pb.CharacterClass_CLASS_WARRIOR:
			dmg *= 1 - float64(min(def.Res.Sword, 90))/100
		case pb.CharacterClass_CLASS_ROGUE:
			dmg *= 1 - float64(min(def.Res.Dagger, 90))/100
		}
	}
	kind := pb.CombatKind_HIT
	if rng.Float64() < min(att.Crit+extraCrit, 1) {
		dmg *= dv.KritikCarpani
		kind = pb.CombatKind_CRIT
	}
	return max(1, int32(math.Round(dmg))), kind
}

// resistShown: büyünün hasarının en az direnc_gosterge_orani kadarı dirençle emildi mi (istemci kalkan gösterir).
func resistShown(d *gamedata.Data, res int32) bool {
	dv := d.Genel.Dovus
	if res <= 0 || dv.DirencOlcegi <= 0 {
		return false
	}
	k := dv.DirencGostergeOrani
	if k <= 0 {
		k = 0.2
	}
	return float64(res)/(dv.DirencOlcegi+float64(res)) >= k
}

// greyXP: kendinden çok düşük seviyeli canavarlar daha az XP verir.
func greyXP(d *gamedata.Data, xp int64, playerLevel, monsterLevel int32) int64 {
	k := d.Genel.XP
	diff := playerLevel - monsterLevel
	if diff < k.GriSeviyeFarki {
		return xp
	}
	f := max(1-k.GriAzalma*float64(diff-k.GriSeviyeFarki+1), k.GriEnAz)
	return max(1, int64(math.Round(float64(xp)*f)))
}

func dist2(ax, az, bx, bz float32) float32 {
	dx, dz := ax-bx, az-bz
	return dx*dx + dz*dz
}

func within(ax, az, bx, bz, r float32) bool { return dist2(ax, az, bx, bz) <= r*r }

// PlusStats, artılı eşyanın saldırı ve zırhı: taban × (1 + artıların toplam yüzdesi).
// Kurgu belgesi "10.4": silahta saldırı, diğerlerinde zırh artar.
func PlusStats(d *gamedata.Data, it *gamedata.Item, plus int) (atk, arm int32) {
	atk, arm = it.Saldiri, it.Zirh
	if plus <= 0 {
		return
	}
	if it.IsAccessory() {
		// Takılar yükseltilmez, birleştirilir (birlestirme.yaml).
		a := d.AccessoryPlus(it, plus)
		return a.Saldiri, a.Zirh
	}
	pct := float64(d.PlusBonus(plus)) / 100
	if it.Tur == "silah" {
		atk = int32(math.Round(float64(atk) * (1 + pct)))
	} else {
		arm = int32(math.Round(float64(arm) * (1 + pct)))
	}
	return
}
