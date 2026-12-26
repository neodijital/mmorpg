package game

import (
	"fmt"
	"math"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// Skill kullanımı. Kurgu belgesi "4. Skill'ler" ve "4.1 Skill genişletmesi": hasar, iyileştirme, güçlendirme
// (kendine/dosta), zayıflatma (düşmana), hareket (ileri/geri), diriltme; süreli etkiler effects.go'da.

func (w *World) handleUseSkill(p *Player, req *pb.UseSkillRequest) {
	now := time.Now()
	sk := w.data.Skills[req.SkillId]
	switch {
	case p.Dead:
		w.sendError(p, pb.ResultCode_ERR_DEAD, "ölüyken skill kullanılamaz")
		return
	case sk != nil && p.duel != nil && !sk.Duel:
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "düello maçında yalnız turnuvanın skill'leri kullanılır")
		return
	case sk != nil && sk.Duel && p.duel == nil:
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "bu skill yalnız düello maçında kullanılır")
		return
	case sk != nil && sk.Duel && p.duel.phase != "dovus":
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "dövüş henüz başlamadı")
		return
	case sk == nil || (sk.Class != p.Class && !sk.Duel):
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "bu skill senin sınıfına ait değil")
		return
	case p.Level < sk.Seviye && !sk.Duel:
		w.sendError(p, pb.ResultCode_ERR_LEVEL_TOO_LOW, fmt.Sprintf("%s için %d. seviye gerekli", sk.Ad, sk.Seviye))
		return
	case !sk.Duel && !sk.WeaponOK(w.activeWeapon(p)):
		// Silah şartlı skill (Kutsal Darbe, Arındıran Vuruş: Güç topuzu; Okçu yolu: yay ya da hançer).
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, fmt.Sprintf("%s için %s gerekli", sk.Ad, weaponNeed(sk)))
		return
	case !sk.Duel && sk.SilahTuru == gamedata.WeaponBow && sk.Hareket != "geri" && w.bowOnTheRun(p, now) && !now.Before(p.gcdUntil) && !now.Before(p.cooldowns[sk.Kod]):
		// Okçu koşarken ok atamaz (genel.yaml → yay.durma_suresi): ok durunca atılır. Kaçış Atışı geri sıçrarken
		// atıldığı için hariç.
		w.okBeklet(p, sk, req, now)
		return
	case !sk.Duel && !p.gm && ownStats(w.data, p).Zeka < w.data.Genel.Sifa.IntReq(sk, p.Level):
		// Zekâ şartlı skill (Kutsama, Koruma Duası, Toplu Şifa, Kutsal Alan): karakterin kendi Zekâ'sı.
		w.sendError(p, pb.ResultCode_ERR_STAT_TOO_LOW, fmt.Sprintf("%s için %d Zekâ gerekli", sk.Ad, w.data.Genel.Sifa.IntReq(sk, p.Level)))
		return
	case now.Before(p.gcdUntil) || now.Before(p.cooldowns[sk.Kod]):
		w.sendError(p, pb.ResultCode_ERR_COOLDOWN, sk.Ad+" henüz hazır değil")
		return
	case p.MP < w.skillMPNeed(p, sk):
		w.sendError(p, pb.ResultCode_ERR_NOT_ENOUGH_MP, "yeterli MP yok")
		return
	case p.fx.stunned(now) && !(sk.Temizle && sk.TargetKind() == "kendi"):
		// Sersemken yalnız kendindeki kontrolü kaldıran skill (Demir İrade) kullanılabilir.
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "sersemken skill kullanılamaz")
		return
	case p.fx.has(gamedata.FxSilence, now) && !(sk.Temizle && sk.TargetKind() == "kendi"):
		// Susturulmuşken (Büyü Kesen Vuruş) skill kullanılamaz; normal saldırı ve iksir serbest.
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "susturulmuşken skill kullanılamaz")
		return
	case sk.Hareket != "" && p.fx.rooted(now):
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "şu an hareket edemezsin")
		return
	}
	targetID := req.TargetId
	if targetID == 0 {
		targetID = p.target
	}
	rng := float32(sk.Menzil + w.data.Genel.Dovus.MenzilPayi)

	switch sk.Tur {
	case gamedata.SkillDamage, gamedata.SkillDebuff:
		if sk.Alan == gamedata.AreaGround {
			w.groundSkill(p, sk, req.Point, targetID, rng, now)
			return
		}
		if sk.Volley() {
			w.volleySkill(p, sk, targetID, now)
			return
		}
		w.offensiveSkill(p, sk, targetID, rng, now)
	case gamedata.SkillHeal:
		w.healSkill(p, sk, targetID, rng, now)
	case gamedata.SkillBuff:
		w.buffSkill(p, sk, targetID, rng, now)
	case gamedata.SkillMove:
		w.spendSkill(p, sk, now, 0)
		dir := float32(1)
		if sk.Hareket == "geri" {
			dir = -1
		}
		yaw := float64(p.Yaw) * math.Pi / 180
		d := float32(sk.Mesafe) * dir
		w.skillMove(p, p.X+d*float32(math.Sin(yaw)), p.Z+d*float32(math.Cos(yaw)))
	case gamedata.SkillRevive:
		w.reviveSkill(p, sk, targetID, rng, now)
	}
}

// offensiveSkill: düşmana hasar ve/veya zayıflatma (tek hedef, kendi çevresi ya da hedefin çevresi).
func (w *World) offensiveSkill(p *Player, sk *gamedata.Skill, targetID uint32, rng float32, now time.Time) {
	var cf foe
	var center *Entity
	if sk.Alan != gamedata.AreaAroundSelf || sk.Hareket != "" {
		cf = w.foeByID(p, targetID, now)
		if !cf.ok() {
			w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, "önce bir hedef seç")
			return
		}
		center = cf.ent()
		if !within(p.X, p.Z, center.X, center.Z, rng+cf.radius()) {
			w.sendError(p, pb.ResultCode_ERR_OUT_OF_RANGE, "hedef çok uzak")
			return
		}
	}
	// Büyü Bozma: hedefte etkisiz bırakılacak can/defans buff'ı yoksa MP ve bekleme harcanmaz.
	if sk.BuffBozma && (cf.p == nil || !cf.p.fx.canPause(now)) {
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, "hedefte etkisiz bırakılacak can ya da defans buff'ı yok")
		return
	}
	w.spendSkill(p, sk, now, entID(center))
	w.breakInvisibility(p) // saldırınca görünmezlik bozulur

	// Atılım: hedefe atılır. Arkadan Vuruş: hedefin arkasına geçer. (Kaçış Atışı vurduktan sonra geri sıçrar.)
	if center != nil && sk.Hareket != "" && sk.Hareket != "geri" {
		gap := cf.radius() + 1.2
		tx, tz := center.X, center.Z
		switch sk.Hareket {
		case "atil":
			dx, dz := p.X-center.X, p.Z-center.Z
			if l := float32(math.Hypot(float64(dx), float64(dz))); l > 0.01 {
				tx, tz = center.X+dx/l*gap, center.Z+dz/l*gap
			}
		case "arkasina":
			yaw := float64(center.Yaw) * math.Pi / 180
			tx, tz = center.X-gap*float32(math.Sin(yaw)), center.Z-gap*float32(math.Cos(yaw))
		}
		w.skillMove(p, tx, tz)
		p.Yaw = yawDeg(center.X-p.X, center.Z-p.Z)
		p.dirty = true
	}

	if sk.SilahTuru == gamedata.WeaponBow && center != nil {
		w.emitArrow(p, sk.Kod, center.X, center.Z, center.ID)
	}
	w.hitArea(p, sk, cf, center, now)
	w.selfEffects(p, sk, now)
	if center != nil {
		p.target = center.ID
		p.stateDirty = true
		// Kaçış Atışı: vurduktan sonra hedeften uzağa (hedef–oyuncu doğrultusunda) mesafe kadar sıçrar.
		if sk.Hareket == "geri" {
			dx, dz := p.X-center.X, p.Z-center.Z
			l := float32(math.Hypot(float64(dx), float64(dz)))
			if l < 0.01 {
				yaw := float64(p.Yaw) * math.Pi / 180
				dx, dz, l = -float32(math.Sin(yaw)), -float32(math.Cos(yaw)), 1
			}
			d := float32(sk.Mesafe)
			w.skillMove(p, p.X+dx/l*d, p.Z+dz/l*d)
			p.Yaw = yawDeg(center.X-p.X, center.Z-p.Z)
			p.dirty = true
		}
	}
}

// weaponNeed: silah şartlı skill'in uyarıdaki şartı ("yay", "hançer", "Güç şartlı silah").
func weaponNeed(sk *gamedata.Skill) string {
	switch {
	case sk.SilahStat != "":
		return gamedata.StatNames[sk.SilahStat] + " şartlı silah"
	case sk.SilahTuru == gamedata.WeaponBow:
		return "yay"
	case sk.SilahTuru == gamedata.WeaponDagger:
		return "hançer"
	}
	return "silah"
}

// volleySkill: yelpaze atışı (Üçlü Ok, Beşli Ok; kurgu 4.1). Oklar hedefe doğru (hedef seçili ve menzildeyse; yoksa
// baktığı yöne) yelpaze_aci derecelik yelpazeye eşit aralıkla dağılır. Her ok ayrı bir ışındır: menzil içinde
// gövdesine (yarıçap + genel.yaml → yay.ok_yaricapi) değdiği ilk düşmana skillHit ile ayrı vurur; kritik ve PvP
// çarpanı her oka ayrı uygulanır. Hedef yakınsa birden çok ok aynı kişiye değebilir. Kimseye değmeyen ok boşa gider.
func (w *World) volleySkill(p *Player, sk *gamedata.Skill, targetID uint32, now time.Time) {
	yaw := float64(p.Yaw)
	if cf := w.foeByID(p, targetID, now); cf.ok() {
		t := cf.ent()
		if within(p.X, p.Z, t.X, t.Z, float32(sk.Menzil+w.data.Genel.Dovus.MenzilPayi)+cf.radius()) {
			yaw = float64(yawDeg(t.X-p.X, t.Z-p.Z))
			p.target = t.ID
		}
	}
	w.spendSkill(p, sk, now, 0)
	w.breakInvisibility(p)
	p.Yaw = float32(yaw)
	p.dirty = true

	rng := float32(sk.Menzil)
	foes := w.foesAround(p, rng+5, now)
	n := int(sk.OkSayisi)
	for i := 0; i < n; i++ {
		a := (yaw - sk.YelpazeAci/2 + sk.YelpazeAci*float64(i)/float64(n-1)) * math.Pi / 180
		dx, dz := float32(math.Sin(a)), float32(math.Cos(a))
		f, dist := arrowHit(p.X, p.Z, dx, dz, rng, float32(w.data.Genel.Yay.OkYaricapi), foes)
		if !f.ok() {
			w.emitArrow(p, sk.Kod, p.X+dx*rng, p.Z+dz*rng, 0)
			continue
		}
		w.emitArrow(p, sk.Kod, p.X+dx*dist, p.Z+dz*dist, f.ent().ID)
		if f.ent().Dead {
			continue // önceki ok öldürdü: bu ok cesede değer, boşa gider
		}
		w.skillHit(p, sk, f, now)
	}
}

// foesAround: oyuncunun r metre çevresinde vurabileceği düşmanlar (canlı canavarlar ve vurulabilen oyuncular).
func (w *World) foesAround(p *Player, r float32, now time.Time) []foe {
	cells := int(math.Ceil(float64(r/w.grid.cellSize))) + 1
	var out []foe
	w.grid.ForEachNear(p.inst, p.X, p.Z, cells, func(e *Entity) {
		var f foe
		switch e.Kind {
		case KindMonster:
			if m := w.monsters[e.ID]; m != nil && !m.Dead {
				f.m = m
			}
		case KindPlayer:
			if op := w.players[e.ID]; w.canHurtPlayer(p, op, now) {
				f.p = op
			}
		}
		if f.ok() && within(p.X, p.Z, e.X, e.Z, r) {
			out = append(out, f)
		}
	})
	return out
}

// arrowHit: (x, z)'den (dx, dz) birim yönünde rng metre giden okun ilk değdiği düşman ve değdiği uzaklık. Ok,
// gövdesinin merkezine dik uzaklığı yarıçap + okR'den küçük olan düşmana değer.
func arrowHit(x, z, dx, dz, rng, okR float32, foes []foe) (foe, float32) {
	var best foe
	bestT := float32(math.MaxFloat32)
	for _, f := range foes {
		e := f.ent()
		ox, oz := e.X-x, e.Z-z
		t := ox*dx + oz*dz                                // ok doğrultusundaki izdüşüm
		perp := float32(math.Abs(float64(ox*dz - oz*dx))) // doğrultuya dik uzaklık
		r := f.radius() + okR
		if perp > r || t < -r {
			continue
		}
		// Değme noktası: dairenin ok doğrultusuyla ilk kesiştiği yer.
		hit := t - float32(math.Sqrt(float64(r*r-perp*perp)))
		if hit < 0 {
			hit = 0
		}
		if hit > rng || hit >= bestT {
			continue
		}
		best, bestT = f, hit
	}
	return best, bestT
}

// groundSkill: oyuncunun yere işaretlediği dairenin içindeki düşmanlara vurur (alan: yer). Dairenin merkezi
// menzilden uzaksa skill atılmaz (MP ve bekleme harcanmaz). Nokta gelmezse (eski istemci) seçili hedefin yeri.
func (w *World) groundSkill(p *Player, sk *gamedata.Skill, pt *pb.Vec2, targetID uint32, rng float32, now time.Time) {
	var x, z float32
	if pt != nil {
		x, z = pt.X, pt.Z
		if math.IsNaN(float64(x)) || math.IsNaN(float64(z)) || math.IsInf(float64(x), 0) || math.IsInf(float64(z), 0) {
			w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "geçersiz yer")
			return
		}
	} else {
		cf := w.foeByID(p, targetID, now)
		if !cf.ok() {
			w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, "önce bir yer seç")
			return
		}
		x, z = cf.ent().X, cf.ent().Z
		rng += cf.radius()
	}
	if !within(p.X, p.Z, x, z, rng) {
		w.sendError(p, pb.ResultCode_ERR_OUT_OF_RANGE, fmt.Sprintf("%s için seçtiğin yer çok uzak (en fazla %.0f m)", sk.Ad, sk.Menzil))
		return
	}
	w.spendSkill(p, sk, now, 0)
	w.breakInvisibility(p)
	if x != p.X || z != p.Z {
		p.Yaw = yawDeg(x-p.X, z-p.Z)
		p.dirty = true
	}
	w.emitArea(p.ID, sk.Kod, x, z)
	w.hitAt(p, sk, x, z, now)
	w.selfEffects(p, sk, now)
}

// hitArea: tek hedefe ya da alana (kendi çevresi / hedefin çevresi) vurur.
func (w *World) hitArea(p *Player, sk *gamedata.Skill, cf foe, center *Entity, now time.Time) {
	if sk.Alan == gamedata.AreaSingle {
		w.skillHit(p, sk, cf, now)
		return
	}
	cx, cz := p.X, p.Z
	if center != nil && sk.Alan == gamedata.AreaAroundTarget {
		cx, cz = center.X, center.Z
	}
	w.hitAt(p, sk, cx, cz, now)
}

// hitAt: (cx, cz) çevresindeki skill yarıçapı içindeki bütün düşmanlara vurur.
func (w *World) hitAt(p *Player, sk *gamedata.Skill, cx, cz float32, now time.Time) {
	r := float32(sk.Yaricap)
	var hits []foe
	w.grid.ForEachNear(p.inst, cx, cz, 1, func(e *Entity) {
		var f foe
		switch e.Kind {
		case KindMonster:
			if m := w.monsters[e.ID]; m != nil && !m.Dead {
				f.m = m
			}
		case KindPlayer:
			if op := w.players[e.ID]; w.canHurtPlayer(p, op, now) {
				f.p = op
			}
		}
		if f.ok() && within(cx, cz, e.X, e.Z, r+f.radius()) {
			hits = append(hits, f)
		}
	})
	for _, f := range hits {
		if f.ent().Dead {
			continue // kulede önceki vuruşun patlaması öldürdü
		}
		w.skillHit(p, sk, f, now)
	}
}

// skillHit: skill'in tek bir düşmana vuruşu (hasar, sonra zayıflatma etkileri).
func (w *World) skillHit(p *Player, sk *gamedata.Skill, f foe, now time.Time) {
	t := f.ent()
	w.castSlow(p, sk, f, now)
	landed := true
	if sk.Tur == gamedata.SkillDamage && sk.Carpan > 0 {
		mult := sk.Carpan
		if f.p != nil && sk.PvpCarpan > 0 {
			mult = sk.PvpCarpan // oyuncuya karşı ayrı çarpan (Kahraman Vuruşu, Kutsal Işık)
		}
		if sk.DusukCanEsik > 0 && float64(t.HP) < float64(t.MaxHP)*sk.DusukCanEsik {
			mult = sk.DusukCanCarpan // Ölüm Darbesi
		}
		def := f.fighter()
		amount, kind := rollHitZ(w.data, w.rng, p.fighter(), def, mult, sk.EkKritik, sk.Element, sk.ArmorShare())
		if kind != pb.CombatKind_MISS {
			if extra, crit := w.takeTelafi(p, f, def, now); extra > 0 {
				amount += extra
				if crit {
					kind = pb.CombatKind_CRIT
				}
			}
		}
		amount = p.ozelHasar(f, w.pvpSpellScale(p, sk, f, w.pvpScale(f, amount)))
		w.emitCombatEv(&pb.CombatEvent{AttackerId: p.ID, TargetId: t.ID, SkillId: sk.Kod, Amount: amount, Kind: kind,
			Resisted: kind != pb.CombatKind_MISS && resistShown(w.data, def.Res.of(sk.Element))}, t.X, t.Z)
		landed = kind != pb.CombatKind_MISS
		if landed {
			w.strike(p, f, sk.Kod, amount, now)
		}
	}
	provoke(f, p)
	if !landed || t.Dead {
		return
	}
	if sk.BuffBozma && f.p != nil {
		w.pauseBuffs(p, f.p, sk, now)
	}
	for _, se := range sk.Etkiler {
		if se.Kime == "kendi" || (f.m != nil && !monsterEffect(se.Tur)) {
			continue
		}
		w.applyEffect(p, t, f.fx(), se, now)
	}
}

// skillMPNeed: skill'i basmak için gereken MP: sabit mp, yüzdeyle harcayanda (mp_yuzde) bu basışta düşecek tam MP
// (birikmiş küsurat düşülür); hangisi büyükse.
func (w *World) skillMPNeed(p *Player, sk *gamedata.Skill) int32 {
	need := sk.MP
	if sk.MPYuzde > 0 {
		need = max(need, int32(math.Floor(float64(p.dv.MaxMP)*sk.MPYuzde/100*w.comboMana(p, sk)+p.mpFrac)))
	}
	return need
}

// anaSkill: oyuncunun şu an basabildiği ana skill (yetenekler.yaml → ana: seviyesi ve silahı tutan); yoksa nil.
// Düello maçında yok.
func (w *World) anaSkill(p *Player) *gamedata.Skill {
	if p.duel != nil {
		return nil
	}
	weapon := w.activeWeapon(p)
	for _, sk := range w.data.SkillsByClass[p.Class] {
		if sk.Ana && p.Level >= sk.Seviye && sk.WeaponOK(weapon) {
			return sk
		}
	}
	return nil
}

// takeTelafi: bekleyen telafi vuruşlarını (spendSkill) ana skill'in değerleriyle (çarpan, PvP çarpanı, element,
// zırh payı) ayrı zar atarak hesaplar ve sıfırlar: kaybedilen süre / animasyon kilidi kadar ana vuruş, tek zarla.
// Iskalanırsa 0 verir (ana skill de ıskalardı).
func (w *World) takeTelafi(p *Player, f foe, def fighter, now time.Time) (int32, bool) {
	if p.telafi <= 0 {
		return 0, false
	}
	secs := p.telafi
	p.telafi = 0
	ana := w.anaSkill(p)
	if ana == nil || now.After(p.telafiUntil) {
		return 0, false
	}
	hits := secs / w.data.Genel.Dovus.OrtakBekleme
	mult := ana.Carpan
	if f.p != nil && ana.PvpCarpan > 0 {
		mult = ana.PvpCarpan
	}
	a, k := rollHitZ(w.data, w.rng, p.fighter(), def, mult*hits, ana.EkKritik, ana.Element, ana.ArmorShare()*hits)
	if k == pb.CombatKind_MISS {
		return 0, false
	}
	return a, k == pb.CombatKind_CRIT
}

// selfEffects: skill'in kullanana koyduğu etkiler (kime: kendi).
func (w *World) selfEffects(p *Player, sk *gamedata.Skill, now time.Time) {
	for _, se := range sk.Etkiler {
		if se.Kime == "kendi" {
			w.applyEffect(p, &p.Entity, &p.fx, se, now)
		}
	}
}

// friendlyTarget: dost skill'inin hedefi; dost oyuncu seçili değilse kendisi.
func (w *World) friendlyTarget(p *Player, targetID uint32, rng float32) (*Player, bool) {
	if p.duel != nil {
		return p, true // düelloda dost yok: iyileştirme ve kalkan hep kendine
	}
	t := w.players[targetID]
	if t == nil || t.Dead || !ally(t, p) || t.inst != p.inst {
		return p, true
	}
	if !within(p.X, p.Z, t.X, t.Z, rng) {
		w.sendError(p, pb.ResultCode_ERR_OUT_OF_RANGE, "hedef çok uzak")
		return nil, false
	}
	return t, true
}

// alliesAround: (x, z) çevresindeki r metre içindeki, aynı ırktan, ölü olmayan oyuncular.
func (w *World) alliesAround(p *Player, x, z, r float32) []*Player {
	if p.duel != nil {
		return []*Player{p}
	}
	var out []*Player
	w.grid.ForEachNear(p.inst, x, z, 1, func(e *Entity) {
		if e.Kind == KindPlayer {
			if t := w.players[e.ID]; t != nil && !t.Dead && ally(t, p) && within(x, z, t.X, t.Z, r) {
				out = append(out, t)
			}
		}
	})
	return out
}

func (w *World) healSkill(p *Player, sk *gamedata.Skill, targetID uint32, rng float32, now time.Time) {
	var targets []*Player
	if sk.Alan == gamedata.AreaSingle {
		t, ok := w.friendlyTarget(p, targetID, rng)
		if !ok {
			return
		}
		targets = []*Player{t}
	} else if sk.Tekrar <= 0 {
		targets = w.alliesAround(p, p.X, p.Z, float32(sk.Yaricap))
	}
	w.spendSkill(p, sk, now, tekHedef(targets))
	amount := max(1, int32(math.Round(float64(p.dv.HealPower)*sk.Carpan))) // şifa gücü (Zekâ'yla)
	if sk.Tekrar > 0 {
		// Kutsal Alan: kullanıldığı yerde, süre boyunca her "tekrar" saniyede çevredeki dostlar iyileşir.
		w.zones = append(w.zones, &healZone{owner: p, x: p.X, z: p.Z, r: float32(sk.Yaricap), amount: amount,
			skill: sk.Kod, every: time.Duration(sk.Tekrar * float64(time.Second)), next: now,
			until: now.Add(time.Duration(sk.Sure * float64(time.Second)))})
		return
	}
	for _, t := range targets {
		w.healPlayer(p, t, amount, sk.Kod)
	}
}

func (w *World) healPlayer(from, t *Player, amount int32, skill string) {
	now := time.Now()
	k := w.pvpHealMul(t, now) * t.fx.mul(gamedata.FxHealTaken, now) * ozelSifa(from)
	if from == t {
		k *= w.pvpSelfHealMul(t) // PvP haritasında kendine şifa daha zayıf
	}
	if k != 1 {
		amount = max(0, int32(math.Round(float64(amount)*k)))
	}
	healed := min(amount, t.MaxHP-t.HP)
	t.HP += healed
	w.pvpHealed(t, healed, now)
	t.hpDirty, t.stateDirty = true, true
	w.emitCombat(from.ID, t.ID, skill, amount, pb.CombatKind_HEAL, t.X, t.Z)
}

// buffSkill: kendine ya da dosta güçlendirme (Kalkan Duruşu, Savaş Narası, Kutsama, Işık Kalkanı...),
// temizle ile kontrol etkilerini kaldırma (Demir İrade, Arındırma).
func (w *World) buffSkill(p *Player, sk *gamedata.Skill, targetID uint32, rng float32, now time.Time) {
	var targets []*Player
	switch {
	case sk.Alan != gamedata.AreaSingle:
		targets = w.alliesAround(p, p.X, p.Z, float32(sk.Yaricap))
	case sk.TargetKind() == "kendi":
		targets = []*Player{p}
	default:
		t, ok := w.friendlyTarget(p, targetID, rng)
		if !ok {
			return
		}
		targets = []*Player{t}
	}
	// Hedefte aynı türden SC varken Şifacı buff'ı basılmaz; MP ve bekleme harcanmaz (Yavuz isteği 18.12.2026).
	if len(targets) == 1 {
		for _, se := range sk.Etkiler {
			if left := targets[0].fx.pausedLeft(se.Tur, now); left > 0 {
				w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, fmt.Sprintf("Hedefin bu tipteki buff'ı %.0f sn etkisiz, buff verilemedi", left.Seconds()))
				return
			}
			if targets[0].fx.buffLocked(se.Tur, now) {
				w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "Hedefte Scroll etkisi var, buff verilemedi")
				return
			}
		}
	}
	w.spendSkill(p, sk, now, tekHedef(targets))
	for _, t := range targets {
		if sk.Temizle {
			clearControl(&t.Entity, &t.fx)
		}
		stat, refused := false, false
		for _, se := range sk.Etkiler {
			if w.applyEffect(p, &t.Entity, &t.fx, se, now) {
				stat = stat || statFx(se.Tur)
			} else if gamedata.BuffGroup(se.Tur) != "" {
				refused = true
			}
		}
		if stat {
			w.buffStatsChanged(t)
		}
		t.stateDirty = true
		if refused {
			w.sendSystem(p, fmt.Sprintf("%s üstünde daha güçlü bir aynı tip buff var; %s eklenmedi.", t.Name, sk.Ad))
			continue
		}
		if t != p {
			w.sendSystem(t, fmt.Sprintf("%s sana %s uyguladı.", p.Name, sk.Ad))
		}
	}
}

// reviveSkill: son diriltme_suresi saniyede ölen dost oyuncuyu olduğu yerde diriltir (kaybettiği XP geri gelmez).
func (w *World) reviveSkill(p *Player, sk *gamedata.Skill, targetID uint32, rng float32, now time.Time) {
	t := w.players[targetID]
	switch {
	case t == nil || t == p || !t.Dead || !ally(t, p) || t.inst != p.inst:
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, "ölmüş bir dost oyuncu seç")
		return
	case now.Sub(t.diedAt) > time.Duration(sk.DiriltmeSuresi*float64(time.Second)):
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, fmt.Sprintf("%s çok uzun süre önce öldü", t.Name))
		return
	case !within(p.X, p.Z, t.X, t.Z, rng):
		w.sendError(p, pb.ResultCode_ERR_OUT_OF_RANGE, "hedef çok uzak")
		return
	}
	w.spendSkill(p, sk, now, t.ID)
	t.Dead = false
	t.HP = max(1, int32(math.Round(float64(t.MaxHP)*sk.DiriltmeCan)))
	t.hpDirty, t.stateDirty = true, true
	t.lastMove = now
	w.emitCombat(p.ID, t.ID, sk.Kod, t.HP, pb.CombatKind_HEAL, t.X, t.Z)
	w.sendSystem(t, p.Name+" seni diriltti.")
}

// skillMove: oyuncuyu (tx, tz)'ye doğru, yürünebilir son noktaya kadar taşır (Atılım, Işınlanma, Geri Sıçrama).
func (w *World) skillMove(p *Player, tx, tz float32) {
	dx, dz := tx-p.X, tz-p.Z
	steps := int(math.Hypot(float64(dx), float64(dz))/0.5) + 1
	lx, lz := p.X, p.Z
	for i := 1; i <= steps; i++ {
		f := float32(i) / float32(steps)
		x, z := p.X+dx*f, p.Z+dz*f
		if !w.sameMap(p.X, p.Z, x, z) || !w.canWalk(p, x, z) || !w.jungleAllows(p, x, z) || !w.zindanAllows(p, z) || !w.duelAllows(p, x, z) || !w.castleAllows(p, x, z) {
			break
		}
		lx, lz = x, z
	}
	if lx != p.X || lz != p.Z {
		w.dismount(p, time.Now())
		w.teleport(p, lx, lz)
	}
}

// healZone: Kutsal Alan (kurgu 4.1).
type healZone struct {
	owner       *Player
	x, z, r     float32
	amount      int32
	skill       string
	every       time.Duration
	next, until time.Time
}

func (w *World) updateZones(now time.Time) {
	kept := w.zones[:0]
	for _, z := range w.zones {
		if now.After(z.until) || w.players[z.owner.ID] != z.owner {
			continue
		}
		if !now.Before(z.next) {
			z.next = now.Add(z.every)
			for _, t := range w.alliesAround(z.owner, z.x, z.z, z.r) {
				w.healPlayer(z.owner, t, z.amount, z.skill)
			}
		}
		kept = append(kept, z)
	}
	w.zones = kept
}

// pauseBuffs: Büyü Bozma: hedefin can ve defans veren bütün buff'ları (SC ve Şifacı) genel.yaml → buff.bozma_sure_sn
// kadar etkisiz kalır. Kalan süreleri durur; sonra kaldığı yerden devam eder (Yavuz kararı 18.12.2026). Azami can
// düşer, can yeni azamiye kırpılır.
func (w *World) pauseBuffs(p, t *Player, sk *gamedata.Skill, now time.Time) {
	d := time.Duration(w.data.Genel.Buff.BozmaSureSn * float64(time.Second))
	if t.fx.pauseBuffs(d, now) == 0 {
		return
	}
	syncFx(&t.Entity, &t.fx, now)
	w.recalc(t)
	t.stateDirty = true
	w.sendSystem(t, fmt.Sprintf("%s sana %s yaptı: can ve defans buff'ların %.0f sn etkisiz.", p.Name, sk.Ad, d.Seconds()))
}

// entID: varlığın kimliği (nil: 0).
func entID(e *Entity) uint32 {
	if e == nil {
		return 0
	}
	return e.ID
}

// tekHedef: tek hedefli dost skill'inin hedefi (SkillCast.target_id); birden çok ya da hiç hedef yoksa 0.
func tekHedef(ts []*Player) uint32 {
	if len(ts) != 1 {
		return 0
	}
	return ts[0].ID
}
