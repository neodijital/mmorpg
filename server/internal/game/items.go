package game

import (
	"fmt"
	"math"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
	"mmo/internal/terrain"
)

func (w *World) nearNPC(p *Player, npc gamedata.NPC) bool {
	r := w.data.Genel.Sehir.IslemMesafesi + float32(w.data.Genel.Dovus.MenzilPayi)
	return within(p.X, p.Z, npc.X, npc.Z, r)
}

// placeShops, bölgelerdeki tüccarları haritaya koyar ve şehirdeki Tüccar'la birlikte listeler (Populate içinde).
// Bölge tüccarları şehirdekiyle aynı türdendir ("tuccar"), istemci aynı modeli ve dükkân penceresini kullanır.
func (w *World) placeShops() {
	for _, h := range w.data.Maps {
		t := h.Tuccar
		if t == nil {
			continue
		}
		w.nextID++
		e := &Entity{ID: w.nextID, Kind: KindNPC, Name: t.Ad, TypeID: "tuccar", X: t.X, Z: t.Z,
			HP: 1, MaxHP: 1, Level: 1, cell: -1}
		w.npcs[e.ID] = e
		w.grid.Add(e)
	}
}

// shopList, şehirdeki Tüccar ve bölge tüccarları (ilk çağrıda kurulur).
func (w *World) shopList() []*gamedata.Dukkan {
	if w.shops == nil {
		c := w.data.Genel.Sehir.Tuccar
		w.shops = []*gamedata.Dukkan{{Ad: c.Ad, X: c.X, Z: c.Z}}
		for _, h := range w.data.Maps {
			if h.Tuccar != nil {
				w.shops = append(w.shops, h.Tuccar)
			}
		}
	}
	return w.shops
}

// nearShop, oyuncunun alışveriş yapabileceği kadar yakın olduğu tüccar (yoksa nil).
func (w *World) nearShop(p *Player) *gamedata.Dukkan {
	r := w.data.Genel.Sehir.IslemMesafesi + float32(w.data.Genel.Dovus.MenzilPayi)
	for _, s := range w.shopList() {
		if within(p.X, p.Z, s.X, s.Z, r) {
			return s
		}
	}
	return nil
}

// giveStarterKit, yeni karakterin başlangıç Gold'unu ve eşyalarını verir ve silah/zırhı giydirir.
func (w *World) giveStarterKit(p *Player) {
	p.gold += w.data.Genel.Envanter.BaslangicGold
	for _, ic := range w.data.Classes[p.Class].StartItems {
		it := w.data.Items[ic.Item]
		if it.Slot != pb.EquipSlot_EQUIP_NONE && it.AllowedFor(p.Class) {
			if es := freeEquipSlot(p.inv, it); es != pb.EquipSlot_EQUIP_NONE && ic.Count == 1 {
				p.inv.Equip[es] = it.Kod
				continue
			}
		}
		p.inv.Add(w.data, ic.Item, ic.Count)
	}
}

func (w *World) handleUseItem(p *Player, req *pb.UseItemRequest) {
	slot := int(req.Slot)
	if slot < 0 || slot >= len(p.inv.Slots) || p.inv.Slots[slot].ID == "" {
		return
	}
	it := w.data.Items[p.inv.Slots[slot].ID]
	if p.duel != nil && (it.IsPotion() || it.IsBuffScroll() || it.Slot != pb.EquipSlot_EQUIP_NONE || it.Timed != nil || it.IsBox()) {
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "düello maçında eşya kullanılamaz")
		return
	}
	if p.castle != nil && it.IsBuffScroll() {
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "Kale Savaşı'nda buff parşömeni kullanılmaz; herkese aynı buff verilir")
		return
	}
	switch {
	case it.IsPotion():
		w.drinkPotion(p, slot, it)
	case it.Slot != pb.EquipSlot_EQUIP_NONE:
		w.equip(p, slot, it, req.Option)
	case it.IsBox():
		w.openBox(p, slot, it)
	case it.Timed != nil:
		w.useTimedItem(p, slot, it)
	case it.IsCostume():
		w.useCostume(p, slot, it, req.Option)
	case it.IsBuffScroll():
		w.useBuffScroll(p, slot, it)
	default:
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, it.Ad+" kullanılamaz")
	}
}

func (w *World) drinkPotion(p *Player, slot int, it *gamedata.Item) {
	if w.applyPotion(p, it, time.Now()) {
		p.inv.Take(slot, 1)
		p.invDirty = true
	}
}

// applyPotion: iksirin etkisi (çantadan ya da düello maçının iksirlerinden). İçilemezse nedenini söyler, false döner.
func (w *World) applyPotion(p *Player, it *gamedata.Item, now time.Time) bool {
	if p.Dead {
		w.sendError(p, pb.ResultCode_ERR_DEAD, "ölüyken iksir içilemez")
		return false
	}
	if now.Before(p.potionUntil) {
		w.sendError(p, pb.ResultCode_ERR_COOLDOWN, "iksir henüz hazır değil")
		return false
	}
	if (it.HP <= 0 || p.HP >= p.MaxHP) && (it.MP <= 0 || p.MP >= p.dv.MaxMP) {
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "zaten dolu")
		return false
	}
	p.potionUntil = now.Add(time.Duration(w.data.Genel.Envanter.IksirBekleme * float64(time.Second)))
	w.emitCast(p, "", it.Kod, 0)
	if it.HP > 0 {
		hp := it.HP
		if k := w.data.Genel.PvP.IksirCarpani; k != 1 && w.pvpMap(p.X, p.Z) != nil {
			hp = max(1, int32(math.Round(float64(hp)*k))) // PvP haritasında can iksiri zayıf (pvp.iksir_carpani)
		}
		if k := w.kuleOf(p); k != nil && k.lanet.Tur == gamedata.LanetIksir {
			hp = max(1, int32(math.Round(float64(hp)*(1-k.lanet.Deger))))
		}
		w.pvpHealed(p, min(hp, p.MaxHP-p.HP), now)
		p.HP = min(p.MaxHP, p.HP+hp)
		p.hpDirty = true
		w.emitCombat(p.ID, p.ID, "", hp, pb.CombatKind_HEAL, p.X, p.Z)
	}
	if it.MP > 0 {
		p.MP = min(p.dv.MaxMP, p.MP+it.MP)
	}
	p.stateDirty = true
	return true
}

// useBuffScroll: buff parşömeni (SC) okunur: genel.yaml → buff.sc_sure_dk süresince Atak, Defans ya da Can buff'ı.
// Üç tip aynı anda olur. Üstünde aynı türden Şifacı buff'ı varsa (Kutsama, Koruma Duası) ya da daha güçlü bir SC
// varsa parşömen harcanmaz, var olan buff kalır.
func (w *World) useBuffScroll(p *Player, slot int, it *gamedata.Item) {
	if p.Dead {
		w.sendError(p, pb.ResultCode_ERR_DEAD, "ölüyken Scroll okunamaz")
		return
	}
	now := time.Now()
	if left := p.fx.pausedLeft(it.Buff, now); left > 0 {
		// Aynı tipten buff Büyü Bozma ile etkisiz: SC boşa gitmesin diye basılmaz.
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, fmt.Sprintf("Bu tipteki buff'ın %.0f sn etkisiz, parşömen kullanılamadı", left.Seconds()))
		return
	}
	if p.fx.buffLocked(it.Buff, now) {
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "Üzerinde Sağlıkçı buff'ı var, Scroll kullanılamadı")
		return
	}
	se := gamedata.SkillEffect{Tur: it.Buff, Sure: w.data.Genel.Buff.Duration(it.Buff), Oran: it.Deger} // Deger 0: genel.yaml → buff
	if !w.applyEffect(p, &p.Entity, &p.fx, se, now) {
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "üstünde daha güçlü bir aynı tip buff var")
		return
	}
	p.inv.Take(slot, 1)
	p.invDirty = true
	w.emitCast(p, "", it.Kod, 0) // istemci: animasyonsuz altın ışıma
	if statFx(it.Buff) {
		w.buffStatsChanged(p)
	}
	p.stateDirty = true
}

// equip, çantadaki eşyayı takar. yuva: yüzük ve küpede "1" ya da "2" o yuvayı seçer (0.228.0+ istemci); boşsa ilk boş
// yuva, o da yoksa ilki.
func (w *World) equip(p *Player, slot int, it *gamedata.Item, yuva string) {
	if !it.AllowedFor(p.Class) && !p.gm { // GM her şeyi takar (gm.go)
		w.sendError(p, pb.ResultCode_ERR_WRONG_CLASS, it.Ad+" senin sınıfın için değil")
		return
	}
	// Hiçbir eşyada seviye şartı yok; silah ve zırhta karakterin kendi statına bakılır (eşya ve buff/SC sayılmaz).
	if !p.gm && !it.MeetsStatReq(ownStats(w.data, p)) {
		w.sendError(p, pb.ResultCode_ERR_STAT_TOO_LOW, fmt.Sprintf("%s için %s gerekli", it.Ad, it.StatReqText()))
		return
	}
	es := freeEquipSlot(p.inv, it)
	if es == pb.EquipSlot_EQUIP_NONE {
		es = gamedata.SlotsFor(it.Slot)[0] // hepsi doluysa ilkinin yerine
	}
	if slots := gamedata.SlotsFor(it.Slot); len(slots) == 2 {
		switch yuva {
		case "1":
			es = slots[0]
		case "2":
			es = slots[1]
		}
	}
	old, oldPlus, oldWear, oldLock := p.inv.Equip[es], p.inv.EquipPlus[es], p.inv.EquipWear[es], p.inv.EquipLock[es]
	p.inv.Equip[es], p.inv.EquipPlus[es], p.inv.EquipWear[es] = it.Kod, p.inv.Slots[slot].Plus, p.inv.Slots[slot].Wear
	p.inv.EquipLock[es] = p.inv.Slots[slot].Lock
	p.inv.Slots[slot] = Slot{}
	if old != "" {
		p.inv.Slots[slot] = Slot{ID: old, Count: 1, Plus: oldPlus, Wear: oldWear, Lock: oldLock} // eskisi aynı yuvaya
	}
	p.invDirty = true
	w.recalc(p)
}

// freeEquipSlot, eşyanın takılabileceği boş yuva (yoksa EQUIP_NONE).
func freeEquipSlot(inv *Inventory, it *gamedata.Item) pb.EquipSlot {
	for _, s := range gamedata.SlotsFor(it.Slot) {
		if inv.Equip[s] == "" {
			return s
		}
	}
	return pb.EquipSlot_EQUIP_NONE
}

func (w *World) handleUnequip(p *Player, req *pb.UnequipRequest) {
	es := req.EquipSlot
	if es <= pb.EquipSlot_EQUIP_NONE || int(es) >= len(p.inv.Equip) || p.inv.Equip[es] == "" {
		return
	}
	free := p.inv.FreeSlot()
	if free < 0 {
		w.sendError(p, pb.ResultCode_ERR_INVENTORY_FULL, "envanterin dolu")
		return
	}
	p.inv.Slots[free] = Slot{ID: p.inv.Equip[es], Count: 1, Plus: p.inv.EquipPlus[es], Wear: p.inv.EquipWear[es], Lock: p.inv.EquipLock[es]}
	p.inv.Equip[es], p.inv.EquipPlus[es], p.inv.EquipWear[es], p.inv.EquipLock[es] = "", 0, 0, false
	p.invDirty = true
	w.recalc(p)
}

func (w *World) handleShopBuy(p *Player, req *pb.ShopBuyRequest) {
	it := w.data.Items[req.ItemId]
	count := int(req.Count)
	shop := w.nearShop(p)
	switch {
	case shop == nil:
		w.sendError(p, pb.ResultCode_ERR_OUT_OF_RANGE, "tüccara yaklaş")
		return
	case !shop.Sells(it):
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "bu tüccar bunu satmıyor (şehirdeki Tüccar'a bak)")
		return
	case count < 1 || count > 1000:
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "geçersiz adet")
		return
	}
	cost := it.Fiyat * int64(count)
	if p.gold < cost {
		w.sendError(p, pb.ResultCode_ERR_NOT_ENOUGH_GOLD, "yeterli Gold yok")
		return
	}
	if !p.inv.Space(w.data, []gamedata.ItemCount{{Item: it.Kod, Count: count}}) {
		w.sendError(p, pb.ResultCode_ERR_INVENTORY_FULL, "envanterinde yer yok")
		return
	}
	p.inv.Add(w.data, it.Kod, count)
	p.gold -= cost
	p.invDirty, p.stateDirty = true, true
	w.sendSystem(p, fmt.Sprintf("%d × %s aldın (−%s Gold)", count, it.Ad, binlik(cost)))
}

func (w *World) sellPrice(it *gamedata.Item) int64 { return itemSellPrice(w.data, it, 0) }

func (w *World) handleShopSell(p *Player, req *pb.ShopSellRequest) {
	slot, count := int(req.Slot), int(req.Count)
	if slot < 0 || slot >= len(p.inv.Slots) || p.inv.Slots[slot].ID == "" {
		return
	}
	if w.nearShop(p) == nil {
		w.sendError(p, pb.ResultCode_ERR_OUT_OF_RANGE, "tüccara yaklaş")
		return
	}
	it, plus := w.data.Items[p.inv.Slots[slot].ID], p.inv.Slots[slot].Plus
	price := itemSellPrice(w.data, it, plus)
	if price <= 0 {
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "tüccar "+it.Ad+" almıyor")
		return
	}
	if p.inv.Slots[slot].Lock {
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, lockMsg)
		return
	}
	sold := p.inv.Slots[slot]
	if count < 1 || !p.inv.Take(slot, count) {
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "geçersiz adet")
		return
	}
	gain := price * int64(count)
	p.gold += gain
	p.invDirty, p.stateDirty = true, true
	sold.Count = count
	w.rememberSold(p, sold, gain)
	w.sendSystem(p, fmt.Sprintf("%d × %s sattın (+%s Gold)", count, plusName(it.Ad, plus), binlik(gain)))
}

// gameDataMsg, istemciye girişte gönderilen oyun verisi (isimler, skill'ler, eşyalar).
func (w *World) gameDataMsg(p *Player) *pb.Envelope {
	d := w.data
	gd := &pb.GameData{
		ShopRange:           d.Genel.Sehir.IslemMesafesi,
		MarketTaxPercent:    int32(d.Genel.Pazar.VergiYuzde),
		MarketMaxListings:   int32(d.Genel.Pazar.EnFazlaIlan),
		BankSize:            int32(d.Genel.Envanter.BankaYuva),
		Mounts:              w.mountDefs(),
		Companions:          w.companionDefs(),
		IntReqPerLevel:      float32(d.Genel.Sifa.ZekaSartiSeviyeCarpani),
		BowRange:            float32(d.Genel.Yay.Menzil),
		BowAttackIntervalMs: int32(d.Genel.Yay.SaldiriAraligi * 1000),
		GlobalCooldownMs:    int32(d.Genel.Dovus.OrtakBekleme * 1000),
		Story:               d.Story.For(p.Faction),
	}
	sh, pa := d.Genel.Sehir, d.Genel.Pazar.Alan
	gd.City = &pb.CityDef{Name: sh.Ad, Center: &pb.Vec2{X: sh.X, Z: sh.Z}, BazaarName: pa.Ad,
		BazaarCenter: &pb.Vec2{X: pa.X, Z: pa.Z}, BazaarWidth: pa.Genislik, BazaarDepth: pa.Derinlik,
		StallTitleMax: int32(d.Genel.Pazar.TabelaUzunlugu)}
	for _, n := range cityNPCs(d) {
		gd.City.Npcs = append(gd.City.Npcs, &pb.CityNpc{Type: n.typ, Name: n.npc.Ad, Pos: &pb.Vec2{X: n.npc.X, Z: n.npc.Z}})
	}
	for _, it := range d.ItemOrder {
		gd.Items = append(gd.Items, &pb.ItemDef{
			Id: it.Kod, Name: it.Ad, Type: it.Tur, EquipSlot: it.Slot, Level: it.Seviye, Classes: it.Classes,
			Attack: it.Saldiri, Armor: it.Zirh, Str: it.Guc, Dex: it.Cev, Int: it.Zeka, Vit: it.Day,
			HealHp: it.HP, HealMp: it.MP, Price: it.Fiyat, SellPrice: w.sellPrice(it), Rare: it.Nadir,
			MaxStack: int32(it.Yigin), Description: it.Aciklama, Color: it.Renk, Unique: it.Unique,
			Model: it.Model, Source: it.Kaynak,
			FireResist: it.AlevDirenci, IceResist: it.BuzDirenci, LightningResist: it.YildirimDirenci,
			SwordDefense: it.KilicSavunmasi, DaggerDefense: it.HancerSavunmasi,
			ReqStat: it.Req.Stat, ReqValue: it.Req.Value, ReqVit: it.ReqDay, WeaponKind: it.SilahTuru, Grade: itemGrade(d, it),
			Bound: it.Bagli, Costume: costumeDef(d, it), BonusTexts: it.Ozel.Yazilar(zindanAdi(d)),
		})
		if it.Timed != nil {
			gd.Items[len(gd.Items)-1].Timed = timedRewardsPB([]gamedata.TimedReward{*it.Timed})[0]
		}
		if d.Upgradable(it) {
			if t := d.TierOf(it); t != nil {
				gd.Items[len(gd.Items)-1].Tier = t.Kod
			}
		}
		if it.Dukkanda {
			gd.ShopItems = append(gd.ShopItems, it.Kod)
		}
	}
	for _, s := range d.SkillOrder {
		gd.Skills = append(gd.Skills, &pb.SkillDef{
			Id: s.Kod, Name: s.Ad, Class: s.Class, Level: s.Seviye, Mp: s.MP,
			CooldownMs: int32(s.Bekleme * 1000), Range: float32(s.Menzil), Kind: s.Tur, Area: s.Alan,
			Radius: float32(s.Yaricap), Description: s.Aciklama, Element: s.Element,
			Target: s.TargetKind(), IconType: s.IkonTipi, Icon: s.Ikon, PowerTier: s.GucCentigi,
			Multiplier: float32(s.Carpan), PvpMultiplier: float32(s.PvpCarpan), Duel: s.Duel,
			WeaponStat: s.SilahStat, IntReq: s.ZekaSarti, WeaponKind: s.SilahTuru, ArrowCount: s.OkSayisi,
			FanAngle: float32(s.YelpazeAci), Anim: s.Anim, MpPercent: float32(s.MPYuzde),
		})
	}
	for _, m := range d.MonsterOrder {
		gd.Monsters = append(gd.Monsters, &pb.MonsterDef{
			Id: m.Kod, Name: m.Ad, Color: m.Renk, Scale: m.Boyut, Boss: m.Boss, Shape: m.Gorunum})
	}
	for _, h := range d.Maps {
		md := &pb.MapDef{
			Id: h.ID, Name: h.Ad, Min: &pb.Vec2{X: h.OffX, Z: 0}, Max: &pb.Vec2{X: h.OffX + h.Size, Z: h.Size},
			MinLevel: h.Seviye.Min, MaxLevel: h.Seviye.Max, GroundColor: h.Zemin, TreeColor: h.Agac,
			RockColor: h.Kaya, FogColor: h.Sis, Density: h.Sik,
		}
		// Mini harita: sürekli doğan canavar bölgeleri (bosslar bosslar.yaml'da, burada yok), geçitler, şehir.
		for _, a := range d.Areas {
			if a.Harita != h.Kod {
				continue
			}
			for _, mb := range a.Mobs() { // karışık bölgede her tür ayrı satır (aynı yer)
				sp := &pb.MapSpawn{MonsterId: mb.Canavar, Center: &pb.Vec2{X: a.X, Z: a.Z}, Radius: a.Yaricap, Count: int32(mb.Adet)}
				if m := d.Monsters[mb.Canavar]; m != nil {
					sp.MinLevel, sp.MaxLevel = m.Seviye.Min, m.Seviye.Max
				}
				md.Spawns = append(md.Spawns, sp)
			}
		}
		if h.PvP {
			md.Pvp, md.PvpMinLevel = true, d.Genel.PvP.MinSeviye
		}
		if m := h.Model; m != nil {
			md.Model = &pb.MapModel{Name: m.Ad, Pos: &pb.Vec2{X: h.OffX + m.X, Z: m.Z}, Y: m.Y}
		}
		if s := h.KampSuru; s.Yari > 0 {
			for _, k := range h.Kamplar {
				md.Camps = append(md.Camps, &pb.CastleDef{Center: &pb.Vec2{X: h.OffX + k[0], Z: k[1]},
					Half: s.Yari, Gate: s.Kapi, Thickness: s.Kalinlik, Height: s.Yukseklik})
			}
		}
		for _, g := range h.Gecitler {
			mg := &pb.MapGate{Pos: &pb.Vec2{X: g.X, Z: g.Z}, TargetName: "Geçit"} // g.X zaten dünya koordinatı; liste açar
			md.Gates = append(md.Gates, mg)
		}
		if h.Contains(d.Genel.Sehir.X, d.Genel.Sehir.Z) {
			md.City = &pb.Vec2{X: d.Genel.Sehir.X, Z: d.Genel.Sehir.Z}
			md.CityRadius = d.Genel.Sehir.GuvenliYaricap
			if sur := d.Genel.Sehir.Sur; sur.Yari > 0 {
				md.Castle = &pb.CastleDef{Center: &pb.Vec2{X: d.Genel.Sehir.X, Z: d.Genel.Sehir.Z},
					Half: sur.Yari, Gate: sur.Kapi, Thickness: sur.Kalinlik, Height: sur.Yukseklik}
			}
		}
		for _, sh := range w.shopList() {
			if h.Contains(sh.X, sh.Z) {
				md.Shops = append(md.Shops, &pb.MapShop{Pos: &pb.Vec2{X: sh.X, Z: sh.Z}, Name: sh.Ad, Types: sh.Mallar})
			}
		}
		md.Terrain = terrainProto(h.TerrainDef)
		for _, l := range h.IsaretYerleri {
			if md.Terrain == nil {
				break
			}
			md.Terrain.Landmarks = append(md.Terrain.Landmarks, &pb.Landmark{Kind: l.Yapi, Model: l.Model, X: l.X, Z: l.Z,
				Yaw: l.Yon, Scale: l.Olcek, R: l.Yaricap, Sink: l.Gom})
		}
		gd.Maps = append(gd.Maps, md)
	}
	for _, c := range []pb.CharacterClass{pb.CharacterClass_CLASS_WARRIOR, pb.CharacterClass_CLASS_ROGUE,
		pb.CharacterClass_CLASS_MAGE, pb.CharacterClass_CLASS_PRIEST} {
		cl := d.Classes[c]
		gd.Classes = append(gd.Classes, &pb.ClassDef{Class: c, AttackRange: float32(cl.Menzil),
			AttackIntervalMs: int32(cl.SaldiriAraligi * 1000), Name: cl.Ad, Description: cl.Aciklama,
			StrWeaponRange: float32(cl.GucSilahiMenzil)})
	}
	u := d.Upgrade
	gd.Upgrade = &pb.UpgradeConfig{MaxPlus: int32(u.EnYuksek), SuccessPercent: u.Basari, BonusPercent: u.Kazanc,
		BurnFrom: int32(u.YanmaBaslangici), FeeRatio: u.UcretOrani, Types: u.Turler,
		CharmItem: u.KorumaTilsimi}
	if u.KorumaTilsimi != "" {
		for t := 1; t <= u.EnYuksek; t++ {
			gd.Upgrade.CharmSuccessPercent = append(gd.Upgrade.CharmSuccessPercent, u.Chance(t, true))
		}
	}
	gd.Castle = w.castleLayoutMsg()
	gd.Dungeon, gd.Tower = w.dungeonDefMsg(), w.towerDefMsg(p)
	if t := d.Genel.Tamir; t.Acik {
		gd.Repair = &pb.RepairConfig{Enabled: true, FeeRatio: t.UcretOrani, PlusFactor: t.ArtiCarpani,
			MaxWear: gamedata.MaxWear, WarnWear: int32(t.UyariEsigi)}
	}
	for _, t := range u.Kademeler {
		gd.Upgrade.Tiers = append(gd.Upgrade.Tiers, &pb.UpgradeTier{Id: t.Kod, Name: t.Ad, MinLevel: t.EnAzSeviye,
			Scrolls: t.Parsomenler})
	}
	m := &d.Merge
	gd.Merge = &pb.MergeConfig{ScrollItem: m.Parsomen, Count: int32(m.Adet), Types: m.Turler,
		UniqueMax: int32(m.UniqueEnYuksek), RareMax: int32(m.NadirEnYuksek), StatPercent: m.StatSaldiriZirh,
		ElementPercent: m.ElementDirenci, DefensePercent: m.KilicHancerSavunmasi, SellMultiplier: m.SatisCarpani}
	for _, s := range d.Sets {
		sd := &pb.ItemSetDef{Id: s.Kod, Name: s.Ad, Items: s.Parcalar}
		for _, t := range s.Basamaklar {
			sd.Tiers = append(sd.Tiers, &pb.ItemSetTier{Pieces: int32(t.Parca), Vit: t.Day, MainStat: t.AnaStat,
				Resist: t.Direnc, Attack: t.Saldiri, DefensePercent: t.Savunma})
		}
		gd.Sets = append(gd.Sets, sd)
	}
	gd.Achievements, gd.Emotes = d.BasarimlarPB(), d.HareketlerPB()
	now := time.Now().In(istanbul)
	if m := d.MevsimAt(now); m != nil {
		gd.Season = m.PB(now)
	}
	return &pb.Envelope{Payload: &pb.Envelope_GameData{GameData: gd}}
}

// terrainProto, arazi tarifini ağ mesajına çevirir (istemci aynı tariften aynı araziyi kurar).
func terrainProto(t *terrain.Def) *pb.TerrainDef {
	if t == nil {
		return nil
	}
	o := &pb.TerrainDef{Seed: t.Seed, Size: t.Size, Rough: t.Rough, Mount: t.Mount, MountWidth: t.MountWidth, MaxSlope: t.MaxSlope}
	if t.HM != nil {
		o.Heightmap, o.HeightmapCrc = t.HM.Name, t.HM.CRC
	}
	for _, f := range t.Features {
		o.Features = append(o.Features, &pb.TerrainFeature{Kind: f.Kind, X: f.X, Z: f.Z, R: f.R, H: f.H})
	}
	for _, f := range t.Flats {
		o.Flats = append(o.Flats, &pb.TerrainFlat{X: f.X, Z: f.Z, R: f.R, Blend: f.Blend})
	}
	for _, r := range t.Roads {
		o.Roads = append(o.Roads, &pb.TerrainRoad{X0: r.X0, Z0: r.Z0, X1: r.X1, Z1: r.Z1, W: r.W, Blend: r.Blend})
	}
	for _, b := range t.Blocks {
		o.Blocks = append(o.Blocks, &pb.TerrainBox{MinX: b.MinX, MinZ: b.MinZ, MaxX: b.MaxX, MaxZ: b.MaxZ})
	}
	return o
}

// itemGrade: kutunun zemin rengi için eşyanın derecesi: esyalar.yaml → derece, yoksa unique setin kademesi
// (temel, kahraman, efsane), o da yoksa boş.
func itemGrade(d *gamedata.Data, it *gamedata.Item) string {
	if it.Derece != "" {
		return it.Derece
	}
	if s := d.SetOf[it.Kod]; s != nil {
		return s.Kademe
	}
	return ""
}
