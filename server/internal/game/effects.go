package game

import (
	"math"
	"slices"
	"time"

	"mmo/internal/gamedata"
)

// Süreli etkiler (kurgu 4.1): sersemletme, dondurma, kök, körlük, yavaşlatma, görünmezlik, güçlendirme ve
// zayıflatmalar, kalkanlar. Oyuncu ve canavar aynı yapıyı kullanır.

type effect struct {
	kind   string
	until  time.Time
	value  float64 // oran (0.2 = %20) ya da kalkanda kalan emilecek hasar
	source uint32
	// paused: Büyü Bozma'nın bu buff'ı etkisiz bıraktığı sürenin sonu. O ana kadar etki sayılmaz; until de bozma
	// süresi kadar ileri alındığı için kalan süresi durmuş olur ve sonra kaldığı yerden devam eder.
	paused time.Time
}

// live: etki şu an işliyor mu (süresi dolmamış ve Büyü Bozma ile etkisiz değil).
func (e *effect) live(now time.Time) bool { return now.Before(e.until) && !e.isPaused(now) }

// isPaused: Büyü Bozma ile şu an etkisiz mi.
func (e *effect) isPaused(now time.Time) bool { return now.Before(e.paused) }

type effects struct {
	list []effect
	// resumeAt: Büyü Bozma ile etkisiz kalan buff'lardan ilkinin geri geleceği an (o an recalc gerekir); yoksa sıfır.
	resumeAt time.Time
	// PvP'de kontrol etkilerinin art arda zayıflaması (kurgu 4.1): her kategoride son kontrol etkilerinin geliş
	// anları (genel.yaml → dovus.kontrol_azalma_kategorileri).
	ccHist map[int][]time.Time
}

// active, türün süresi dolmamış etkileri üzerinde f'yi çağırır.
func (fx *effects) has(kind string, now time.Time) bool {
	for _, e := range fx.list {
		if e.kind == kind && e.live(now) {
			return true
		}
	}
	return false
}

// sum, türün etkilerindeki oranların toplamı (aynı türden birden çok etki üst üste biner).
func (fx *effects) sum(kind string, now time.Time) float64 {
	var s float64
	for _, e := range fx.list {
		if e.kind == kind && e.live(now) {
			s += e.value
		}
	}
	return s
}

// add, etkiyi ekler; aynı kaynaktan aynı tür varsa yeniler (üst üste binmez).
func (fx *effects) add(e effect) {
	for i := range fx.list {
		if fx.list[i].kind == e.kind && fx.list[i].source == e.source {
			fx.list[i] = e
			return
		}
	}
	fx.list = append(fx.list, e)
}

// addBuff: buff tipi (atak, can, defans) olan etkiyi ekler. Aynı tipten bir buff varken (SC ya da Şifacı'nınki)
// üst üste binmez: üstteki daha yüksekse yenisi eklenmez (false), değilse yenisi onun yerine geçer (eşitse süre yenilenir).
func (fx *effects) addBuff(e effect, now time.Time) bool {
	g := gamedata.BuffGroup(e.kind)
	for _, o := range fx.list {
		if now.Before(o.until) && gamedata.BuffGroup(o.kind) == g && (o.value > e.value || o.isPaused(now)) {
			return false // daha güçlüsü var ya da aynı tipten buff Büyü Bozma ile etkisiz (boşa gitmesin diye kalır)
		}
	}
	fx.list = slices.DeleteFunc(fx.list, func(o effect) bool { return gamedata.BuffGroup(o.kind) == g })
	fx.list = append(fx.list, e)
	return true
}

// buffLocked: aynı türden SC ile Şifacı buff'ı birbirini kilitler (Can SC ↔ Kutsama, Defans SC ↔ Koruma Duası;
// Yavuz isteği 18.12.2026). Karşı etki üstteyse kind basılamaz.
func (fx *effects) buffLocked(kind string, now time.Time) bool {
	o := gamedata.BuffLockedBy(kind)
	if o == "" {
		return false
	}
	for _, e := range fx.list {
		if e.kind == o && now.Before(e.until) { // Büyü Bozma ile etkisiz olan da kilitler
			return true
		}
	}
	return false
}

// pausedLeft: kind'ın buff tipinden Büyü Bozma ile etkisiz kalan bir buff varsa geri gelmesine kalan süre.
func (fx *effects) pausedLeft(kind string, now time.Time) time.Duration {
	g := gamedata.BuffGroup(kind)
	var left time.Duration
	for _, e := range fx.list {
		if g != "" && gamedata.BuffGroup(e.kind) == g && now.Before(e.until) && e.isPaused(now) {
			left = max(left, e.paused.Sub(now))
		}
	}
	return left
}

// pausable: Büyü Bozma'nın etkisiz bırakabileceği buff (can ve defans veren SC ya da Şifacı buff'ı; Atak SC değil).
func pausable(kind string) bool {
	g := gamedata.BuffGroup(kind)
	return g == gamedata.BuffCan || g == gamedata.BuffDefans
}

// canPause: hedefte şu an işleyen, etkisiz bırakılabilecek buff var mı.
func (fx *effects) canPause(now time.Time) bool {
	for i := range fx.list {
		if pausable(fx.list[i].kind) && fx.list[i].live(now) {
			return true
		}
	}
	return false
}

// pauseBuffs: işleyen bütün can ve defans buff'larını d kadar etkisiz bırakır (Büyü Bozma); kalan süreleri durur.
// Kaç buff'ın etkisiz kaldığını döner.
func (fx *effects) pauseBuffs(d time.Duration, now time.Time) int {
	n := 0
	for i := range fx.list {
		e := &fx.list[i]
		if !pausable(e.kind) || !e.live(now) {
			continue
		}
		e.paused = now.Add(d)
		e.until = e.until.Add(d)
		if fx.resumeAt.IsZero() || e.paused.Before(fx.resumeAt) {
			fx.resumeAt = e.paused
		}
		n++
	}
	return n
}

// resumed: etkisiz kalan bir buff geri geldiyse true (bir sonraki geri gelişi kurar).
func (fx *effects) resumed(now time.Time) bool {
	if fx.resumeAt.IsZero() || now.Before(fx.resumeAt) {
		return false
	}
	fx.resumeAt = time.Time{}
	for _, e := range fx.list {
		if e.isPaused(now) && (fx.resumeAt.IsZero() || e.paused.Before(fx.resumeAt)) {
			fx.resumeAt = e.paused
		}
	}
	return true
}

// sumPos: türün artı değerli etkilerinin toplamı (Savaş Narası; Lanet gibi eksi etkiler sayılmaz).
func (fx *effects) sumPos(kind string, now time.Time) float64 {
	var s float64
	for _, e := range fx.list {
		if e.kind == kind && e.value > 0 && e.live(now) {
			s += e.value
		}
	}
	return s
}

// buffSum: bir buff tipinin üstteki değeri (tip başına en fazla bir buff olur).
func (fx *effects) buffSum(group string, now time.Time) float64 {
	var s float64
	for _, k := range gamedata.BuffKinds(group) {
		s += fx.sum(k, now)
	}
	return s
}

// statSig: listedeki (süresi dolmuş olsa da) azami can ve defansı değiştiren etkilerin özeti (Kutsama'nın
// Dayanıklılık'ı, Can ve Defans buff'ları). expire'dan önce ve sonra farklıysa recalc gerekir.
func (fx *effects) statSig() [3]float64 {
	var s [3]float64
	for _, e := range fx.list {
		switch {
		case e.kind == gamedata.FxVitality:
			s[0] += e.value
		case gamedata.BuffGroup(e.kind) == gamedata.BuffCan:
			s[1] += e.value
		case gamedata.BuffGroup(e.kind) == gamedata.BuffDefans:
			s[2] += e.value
		}
	}
	return s
}

// statFx: tür azami canı ya da defansı değiştirir mi (recalc gerekir).
func statFx(kind string) bool {
	g := gamedata.BuffGroup(kind)
	return kind == gamedata.FxVitality || g == gamedata.BuffCan || g == gamedata.BuffDefans
}

func (fx *effects) remove(pred func(kind string) bool) bool {
	n := len(fx.list)
	fx.list = slices.DeleteFunc(fx.list, func(e effect) bool { return pred(e.kind) })
	return len(fx.list) != n
}

// expire, süresi dolanları atar; bir şey değiştiyse true.
func (fx *effects) expire(now time.Time) bool {
	n := len(fx.list)
	fx.list = slices.DeleteFunc(fx.list, func(e effect) bool { return !now.Before(e.until) || (e.kind == gamedata.FxShield && e.value <= 0) })
	return len(fx.list) != n
}

// names, istemciye gönderilen etkin etki adları (sıralı, tekrarsız).
func (fx *effects) names(now time.Time) []string {
	var out []string
	for _, e := range fx.list {
		if now.Before(e.until) && !slices.Contains(out, e.kind) {
			out = append(out, e.kind)
		}
	}
	slices.Sort(out)
	return out
}

// ends: names ile aynı sırada her etkinin bitiş zamanı (aynı türden birkaç kaynak varsa en geç biteni).
func (fx *effects) ends(names []string, now time.Time) []time.Time {
	out := make([]time.Time, len(names))
	for _, e := range fx.list {
		if !now.Before(e.until) {
			continue
		}
		if i := slices.Index(names, e.kind); i >= 0 && e.until.After(out[i]) {
			out[i] = e.until
		}
	}
	return out
}

// endsMoved: bitiş zamanlarından biri çeyrek saniyeden çok değişti mi (etki tazelendi).
func endsMoved(a, b []time.Time) bool {
	if len(a) != len(b) {
		return true
	}
	for i := range a {
		if d := a[i].Sub(b[i]); d > 250*time.Millisecond || d < -250*time.Millisecond {
			return true
		}
	}
	return false
}

// pauseEnds: names ile aynı sırada Büyü Bozma ile etkisiz kalan etkinin geri geleceği an (işliyorsa sıfır; hiçbiri
// etkisiz değilse nil). İstemciye kalan ms olarak gider: simge gri çizilir ve bu süre geri sayılır.
func (fx *effects) pauseEnds(names []string, now time.Time) []time.Time {
	var out []time.Time
	for _, e := range fx.list {
		if !now.Before(e.until) || !e.isPaused(now) {
			continue
		}
		if i := slices.Index(names, e.kind); i >= 0 {
			if out == nil {
				out = make([]time.Time, len(names))
			}
			if e.paused.After(out[i]) {
				out[i] = e.paused
			}
		}
	}
	return out
}

// msLeft: bitiş zamanlarından şimdiye kalan süreler (ms), istemciye gider (EntityInfo/PlayerState.effect_ms).
func msLeft(ends []time.Time) []int32 {
	if len(ends) == 0 {
		return nil
	}
	now := time.Now()
	out := make([]int32, len(ends))
	for i, t := range ends {
		out[i] = int32(max(0, t.Sub(now).Milliseconds()))
	}
	return out
}

func (fx *effects) stunned(now time.Time) bool {
	return fx.has(gamedata.FxStun, now) || fx.has(gamedata.FxFreeze, now)
}

func (fx *effects) rooted(now time.Time) bool { return fx.stunned(now) || fx.has(gamedata.FxRoot, now) }

// mul, 1 + oranların toplamı (en az 0).
func (fx *effects) mul(kind string, now time.Time) float64 { return max(0, 1+fx.sum(kind, now)) }

// ccDuration, kontrol etkisinin gerçek süresi. PvP'de (oyuncu oyuncuya) aynı kategoride 15 sn içinde ikinci etki
// yarı sürer, üçüncüsü hiç işlemez (genel.yaml → dovus.kontrol_azalma_penceresi, kontrol_azalma_kategorileri).
// Kategoriler birbirinden ayrı sayılır: sersemletme körleştirmenin hakkını yemez. 0 dönerse etki işlemez.
func (fx *effects) ccDuration(cat int, d time.Duration, pvp bool, window time.Duration, now time.Time) time.Duration {
	if !pvp || cat < 0 {
		return d
	}
	if fx.ccHist == nil {
		fx.ccHist = map[int][]time.Time{}
	}
	h := slices.DeleteFunc(fx.ccHist[cat], func(t time.Time) bool { return now.Sub(t) >= window })
	n := len(h)
	if n >= 2 {
		fx.ccHist[cat] = h
		return 0
	}
	fx.ccHist[cat] = append(h, now)
	if n == 1 {
		return d / 2
	}
	return d
}

// ---- Oyuncu ve canavara uygulama ----

// applyEffect, skill etkisini hedefe koyar. Kontrol etkisine bağışıklık (Demir İrade) ve PvP azalması burada.
// caster: etkiyi koyan oyuncu (kalkanın gücü onun saldırısından). Etki tuttuysa true.
func (w *World) applyEffect(caster *Player, target *Entity, fx *effects, se gamedata.SkillEffect, now time.Time) bool {
	d := time.Duration(se.Sure * float64(time.Second))
	if gamedata.IsControl(se.Tur) && fx.has(gamedata.FxCCImmune, now) {
		return false
	}
	// PvP azalması: kontrol etkileri ve yavaşlatma, kendi kategorisinde sayılır.
	dv := &w.data.Genel.Dovus
	if cat := dv.ControlCategory(se.Tur); cat >= 0 {
		pvp := target.Kind == KindPlayer && caster != nil && caster.ID != target.ID
		if d = fx.ccDuration(cat, d, pvp, time.Duration(dv.KontrolAzalmaPenceresi*float64(time.Second)), now); d <= 0 {
			return false
		}
	}
	e := effect{kind: se.Tur, until: now.Add(d), value: se.Oran}
	if se.PvpOran != 0 && target.Kind == KindPlayer && caster != nil && caster.ID != target.ID {
		e.value = se.PvpOran // oyuncuya karşı ayrı oran (Zayıflatan Kesik)
	}
	if gamedata.BuffGroup(se.Tur) != "" {
		// SC ve Şifacı buff'ları: değer genel.yaml → buff'tan; aynı tipten olanlar üst üste binmez.
		e.value = w.data.Genel.Buff.Value(se.Tur)
		if se.Oran > 0 && gamedata.BuffGroup(se.Tur) != gamedata.BuffAtak {
			e.value = se.Oran // eşyanın kendi değeri (Düello Can/Defans SC)
		}
		if caster != nil {
			e.source = caster.ID
		}
		if fx.buffLocked(se.Tur, now) || !fx.addBuff(e, now) {
			return false
		}
		syncFx(target, fx, now)
		return true
	}
	if caster != nil {
		e.source = caster.ID
		if se.Tur == gamedata.FxShield {
			e.value = float64(caster.dv.HealPower) * se.Carpan // kalkanlar şifa gücüyle (Zekâ)
			if t := w.players[target.ID]; t != nil && target.Kind == KindPlayer {
				e.value *= w.pvpHealMul(t, now) // PvP haritasında kalkanlar da zayıf
				if caster.ID == target.ID {
					e.value *= w.pvpSelfHealMul(t) // kendine kalkan daha da zayıf
				}
			}
		}
	}
	fx.add(e)
	if se.Tur == gamedata.FxStun || se.Tur == gamedata.FxFreeze || se.Tur == gamedata.FxRoot {
		target.Moving = false
		target.dirty = true
	}
	syncFx(target, fx, now)
	if se.Tur == gamedata.FxSlow {
		// İkinci yavaşlatma etki listesini değiştirmeyebilir (daha uzunu sürüyorsa), ama PlayerState.slow_pct değişir.
		if t := w.players[target.ID]; t != nil && target.Kind == KindPlayer {
			t.stateDirty = true
		}
	}
	return true
}

// syncFx: varlığın istemciye giden etki listesini yeniler (değiştiyse görenlere yeniden gönderilir).
func syncFx(e *Entity, fx *effects, now time.Time) {
	names := fx.names(now)
	ends := fx.ends(names, now)
	paused := fx.pauseEnds(names, now)
	if !slices.Equal(names, e.Effects) || endsMoved(ends, e.EffectEnds) || len(paused) != len(e.EffectPaused) ||
		endsMoved(paused, e.EffectPaused) {
		e.Effects = names
		e.EffectEnds = ends
		e.EffectPaused = paused
		e.lookDirty = true
	}
}

// clearControl, kontrol etkilerini kaldırır (Demir İrade, Arındırma).
func clearControl(e *Entity, fx *effects) {
	if fx.remove(gamedata.IsControl) {
		syncFx(e, fx, time.Now())
	}
}

// breakInvisibility: saldırınca görünmezlik bozulur (Gölgeye Karış).
func (w *World) breakInvisibility(p *Player) {
	if p.fx.remove(func(k string) bool { return k == gamedata.FxInvisible }) {
		syncFx(&p.Entity, &p.fx, time.Now())
		p.stateDirty = true
	}
}

// updateEffects: süresi dolan etkileri atar (her tick).
func (w *World) updatePlayerEffects(p *Player, now time.Time) {
	if p.fx.resumed(now) {
		// Büyü Bozma bitti: buff kaldığı yerden sürer. Azami can geri gelir ama can bedavadan dolmaz.
		syncFx(&p.Entity, &p.fx, now)
		w.recalc(p)
	}
	sig := p.fx.statSig()
	if p.fx.expire(now) {
		syncFx(&p.Entity, &p.fx, now)
		p.stateDirty = true
		if sig != p.fx.statSig() {
			w.recalc(p)
		}
	}
}

// buffStatsChanged: azami can/defans buff'ı geldi ya da gitti. Azami can artınca can da o kadar artar (buff canı
// "ekler"); azalınca can yeni azamiye kırpılır.
func (w *World) buffStatsChanged(p *Player) {
	old, hp := p.MaxHP, p.HP
	w.recalc(p)
	if p.MaxHP > old && !p.Dead {
		p.HP = min(p.MaxHP, hp+(p.MaxHP-old))
		p.hpDirty = true
	}
	p.stateDirty = true
}

func (w *World) updateMonsterEffects(m *Monster, now time.Time) {
	if m.fx.expire(now) {
		syncFx(&m.Entity, &m.fx, now)
	}
}

// absorbDamage: oyuncuya gelen hasara güçlendirmeler uygulanır: alınan hasar azalması (Kalkan Duruşu),
// emici kalkan (Işık Kalkanı), Mana Kalkanı (hasarın bir kısmı MP'den düşer). HP'ye düşecek kalanı döner.
func (w *World) absorbDamage(p *Player, amount int32, now time.Time) int32 {
	dmg := float64(amount) * p.fx.mul(gamedata.FxDamageTaken, now)
	for i := range p.fx.list {
		e := &p.fx.list[i]
		if e.kind == gamedata.FxShield && now.Before(e.until) && e.value > 0 && dmg > 0 {
			took := min(e.value, dmg)
			e.value -= took
			dmg -= took
		}
	}
	if share := p.fx.sum(gamedata.FxManaShield, now); share > 0 && dmg > 0 && p.MP > 0 {
		fromMP := min(float64(p.MP), dmg*min(share, 1))
		p.MP -= int32(math.Round(fromMP))
		dmg -= fromMP
		p.stateDirty = true
	}
	return int32(math.Round(max(0, dmg)))
}
