package game

// Önceden görünen büyük saldırılar (saldirilar.yaml → gamedata.SaldiriKitabi): boss ya da bekçi durur, yerde bir alan
// belirir, süre dolunca içinde kalan vurulur. Kaçan vurulmaz. Canavar o sırada normal vuruş yapmaz; hasar kaçan normal
// vuruşların yerine geçer. Kaynağı ölen, sersemleyen ya da dövüşü bırakan alan iptal olur.
//
// Nöbet Kulesi'nin Kor Yağmuru laneti de aynı alanları kullanır (kaynaksız; hasarı azami canın payı).

import (
	"math"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// uyariPay: alanın kenarında bu kadar içeride olan vurulmaz. İstemcinin gördüğü yer sunucudakinin biraz ilerisindedir.
const uyariPay = 0.35

// uyari: yerde bekleyen bir alan.
type uyari struct {
	id     uint32
	m      *Monster // saldıran (nil: kaynaksız)
	kule   *kuleRun // kaynaksız alanın kulesi
	s      *gamedata.BuyukSaldiri
	inst   int32
	x, z   float32
	yaw    float32
	at     time.Time
	carpan float64         // kaynaksızda: azami canın payı
	icinde map[uint32]bool // bir an içinde bulunan oyuncular (kaçan sayılır)
	basla  time.Time
}

func (u *uyari) icerir(x, z, pay float32) bool {
	s := u.s
	return gamedata.AlandaMi(s.SekilNo, u.x, u.z, u.yaw, s.Yaricap, s.Ic, s.Aci, s.En, x, z, pay)
}

// buyukDurum: canavarın büyük saldırı sırası.
type buyukDurum struct {
	at    time.Time              // sıradaki ne zaman başlayabilir (sıfır: dövüş yeni başladı)
	sira  int                    // listede sıradaki
	s     *gamedata.BuyukSaldiri // sürmekte olan
	kalan int                    // daha belirecek alan
	yeni  time.Time              // sonraki alanın belireceği an
	bitis time.Time              // canavar bu ana kadar durur
}

// buyukSaldiri: canavarın büyük saldırısı sürüyorsa ya da şimdi başladıysa true (o tick yürümez, vurmaz).
func (w *World) buyukSaldiri(m *Monster, p *Player, now time.Time) bool {
	k := m.def.Saldirilar
	if k == nil {
		return false
	}
	b := &m.buyuk
	if b.s != nil {
		if b.kalan > 0 && !now.Before(b.yeni) {
			w.uyariKoy(m, p, b.s, now)
			b.kalan--
			b.yeni = b.yeni.Add(sn(b.s.Arayla))
		}
		if now.Before(b.bitis) {
			if m.Moving {
				m.Moving, m.dirty = false, true
			}
			return true
		}
		b.s = nil
		m.nextAttack = now.Add(400 * time.Millisecond)
		return false
	}
	if b.at.IsZero() {
		b.at = now.Add(sn(k.Ilk))
	}
	if now.Before(b.at) {
		return false
	}
	s := &k.Liste[b.sira%len(k.Liste)]
	menzil := float32(16)
	if s.Yer == "kendi" {
		menzil = max(s.Yaricap*0.8, m.def.Menzil+0.4)
	}
	if !within(m.X, m.Z, p.X, p.Z, menzil) {
		return false // yaklaşınca
	}
	b.sira++
	b.at = now.Add(sn(k.Ara))
	b.s, b.kalan = s, s.Adet-1
	b.yeni, b.bitis = now.Add(sn(s.Arayla)), now.Add(sn(s.Sure()))
	w.faceToward(m, p.X, p.Z)
	w.uyariKoy(m, p, s, now)
	return true
}

func sn(s float64) time.Duration { return time.Duration(s * float64(time.Second)) }

// uyariKoy: m'nin s saldırısından bir alan belirir.
func (w *World) uyariKoy(m *Monster, p *Player, s *gamedata.BuyukSaldiri, now time.Time) {
	u := &uyari{m: m, s: s, inst: m.inst, x: m.X, z: m.Z, yaw: m.Yaw, basla: now, at: now.Add(sn(s.Hazirlik))}
	if s.Yer == "hedef" {
		u.x, u.z = p.X, p.Z
	}
	w.uyariEkle(u, m.ID, now)
}

func (w *World) uyariEkle(u *uyari, kaynak uint32, now time.Time) {
	w.nextUyari++
	u.id = w.nextUyari
	u.icinde = map[uint32]bool{}
	w.uyarilar = append(w.uyarilar, u)
	s := u.s
	w.emitUyari(&pb.GroundWarning{Id: u.id, EntityId: kaynak, Shape: s.SekilNo, Pos: &pb.Vec2{X: u.x, Z: u.z}, Yaw: u.yaw, Radius: s.Yaricap,
		Inner: s.Ic, Angle: s.Aci, Width: s.En, Ms: int32(u.at.Sub(now).Milliseconds()), Color: s.Renk, Name: s.Ad}, u.inst)
}

func (w *World) emitUyari(g *pb.GroundWarning, inst int32) {
	w.grid.ForEachNear(inst, g.Pos.X, g.Pos.Z, viewRadiusCells, func(e *Entity) {
		if op := w.players[e.ID]; e.Kind == KindPlayer && op != nil && op.conn != nil {
			op.pendingWarnings = append(op.pendingWarnings, g)
		}
	})
}

// updateUyarilar (her tick): süresi dolan alanları patlatır, kaynağı düşenleri kaldırır.
func (w *World) updateUyarilar(now time.Time) {
	if len(w.uyarilar) == 0 {
		return
	}
	kalan := w.uyarilar[:0:0]
	hepsi := w.uyarilar
	w.uyarilar = nil
	for _, u := range hepsi {
		switch {
		case !w.uyariGecerli(u, now):
			w.grid.ForEachNear(u.inst, u.x, u.z, viewRadiusCells, func(e *Entity) {
				if op := w.players[e.ID]; e.Kind == KindPlayer && op != nil && op.conn != nil {
					op.pendingCancels = append(op.pendingCancels, u.id)
				}
			})
		case !now.Before(u.at):
			w.uyariPatlat(u, now)
		default:
			w.uyaridakiler(u, func(p *Player) { u.icinde[p.ID] = true })
			kalan = append(kalan, u)
		}
	}
	w.uyarilar = append(kalan, w.uyarilar...) // patlarken eklenen olduysa kaybolmasın
}

func (w *World) uyariGecerli(u *uyari, now time.Time) bool {
	if u.kule != nil {
		return u.kule.phase == kuleDovus && !u.kule.closed && !u.kule.durdu(now)
	}
	m := u.m
	if m.event != nil && m.event.kule != nil && m.event.kule.durdu(now) { // dönen oyuncu görmediği alandan vurulmasın
		return false
	}
	if w.monsters[m.ID] != m || m.Dead || m.state != mChase {
		return false
	}
	if m.fx.stunned(now) { // sersemletme hazırlığı keser
		m.buyuk.s, m.buyuk.kalan = nil, 0
		return false
	}
	return true
}

// uyaridakiler: alanın içindeki, vurulabilecek oyuncular.
func (w *World) uyaridakiler(u *uyari, fn func(p *Player)) {
	now := time.Now()
	w.grid.ForEachNear(u.inst, u.x, u.z, int(u.s.Yaricap/w.grid.cellSize)+1, func(e *Entity) {
		if e.Kind != KindPlayer || !u.icerir(e.X, e.Z, uyariPay) {
			return
		}
		if p := w.players[e.ID]; p != nil && !p.Dead && !p.loading(now) && !w.inSafeZone(p.X, p.Z) {
			fn(p)
		}
	})
}

func (w *World) uyariPatlat(u *uyari, now time.Time) {
	var vurulan []*Player
	w.uyaridakiler(u, func(p *Player) { vurulan = append(vurulan, p) })
	for _, p := range vurulan {
		delete(u.icinde, p.ID)
		w.uyariVur(u, p, now)
	}
	for id := range u.icinde { // içindeydi, çıktı
		if p := w.players[id]; p != nil && !p.Dead && p.inst == u.inst {
			w.lutufKacti(p, now)
			p.basarimSay(gamedata.OlcuKacis, 1)
		}
	}
}

func (w *World) uyariVur(u *uyari, p *Player, now time.Time) {
	var amount int32
	kaynak := Entity{Name: u.s.Ad, Level: p.Level}
	kind := pb.CombatKind_HIT
	if u.m == nil {
		amount = max(1, int32(math.Round(float64(p.MaxHP)*u.carpan)))
	} else {
		f := u.m.fighter()
		f.Miss = -1 // kaçmayan mutlaka vurulur
		k := u.s.Hasar
		amount, kind = rollHitZ(w.data, w.rng, f, p.fighter(), k*w.bossOfke(u.m, now), 0, "", k)
		kaynak = u.m.Entity
	}
	amount = p.ozelKoruma(amount)
	w.emitCombat(kaynak.ID, p.ID, "", amount, kind, p.X, p.Z)
	p.lastCombat = now
	p.hasarYaz(&kaynak, u.s.Ad, amount, now)
	w.damagePlayer(p, amount, now)
	if u.m != nil {
		w.lutufDiken(p, u.m, amount, now)
	}
	if u.s.Etki != "" && !p.Dead {
		w.applyEffect(nil, &p.Entity, &p.fx, gamedata.SkillEffect{Tur: u.s.Etki, Sure: u.s.EtkiSn, Oran: u.s.EtkiOran}, now)
	}
}

// kacis: bot tehlikeli bir alanın içindeyse kaçacağı nokta. İnsan gibi, alan belirdikten az sonra fark eder.
func (w *World) kacis(p *Player, now time.Time) (x, z float32, ok bool) {
	for _, u := range w.uyarilar {
		if u.inst != p.inst || now.Sub(u.basla) < 350*time.Millisecond || !u.icerir(p.X, p.Z, -0.5) {
			continue
		}
		dx, dz := float64(p.X-u.x), float64(p.Z-u.z)
		d := math.Hypot(dx, dz)
		a := math.Atan2(dx, dz)
		if d < 0.1 {
			a = float64(p.ID)
		}
		git := float64(u.s.Yaricap) + 1.2
		switch u.s.SekilNo {
		case gamedata.SekilHalka:
			if d-float64(u.s.Ic) < float64(u.s.Yaricap)-d {
				git = float64(u.s.Ic) - 1.2
			}
		case gamedata.SekilKoni, gamedata.SekilCizgi: // yana
			y := float64(u.yaw) * math.Pi / 180
			yan := dx*math.Cos(y) - dz*math.Sin(y)
			isaret := 1.0
			if yan < 0 {
				isaret = -1
			}
			n := (float64(u.s.En)/2 + 1.2 - math.Abs(yan)) * isaret
			x, z = p.X+float32(n*math.Cos(y)), p.Z-float32(n*math.Sin(y))
			if u.s.SekilNo == gamedata.SekilKoni { // koninin kenarını dönerek
				r := max(d, 2.5)
				b := y + isaret*(float64(u.s.Aci)/2*math.Pi/180+math.Asin(1.2/r))
				x, z = u.x+float32(r*math.Sin(b)), u.z+float32(r*math.Cos(b))
			}
			if w.sameMap(p.X, p.Z, x, z) && w.walkable(x, z) {
				return x, z, true
			}
		}
		// En kısa yol; dövüş canavarın yerinden uzağa kaymasın diye onun evine yakın olan yeğlenir.
		en := math.MaxFloat64
		for i := range 8 {
			b := a + float64(i)*math.Pi/4
			cx, cz := u.x+float32(git*math.Sin(b)), u.z+float32(git*math.Cos(b))
			if !w.sameMap(p.X, p.Z, cx, cz) || !w.walkable(cx, cz) {
				continue
			}
			puan := math.Sqrt(float64(dist2(p.X, p.Z, cx, cz)))
			if u.m != nil {
				puan += 0.4 * math.Sqrt(float64(dist2(u.m.homeX, u.m.homeZ, cx, cz)))
			}
			if puan < en {
				en, x, z, ok = puan, cx, cz, true
			}
		}
		if ok {
			return x, z, true
		}
	}
	return 0, 0, false
}
