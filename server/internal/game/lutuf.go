package game

// Nöbet Kulesi'nin lütufları (kule.yaml → lutuflar): o çıkış boyunca birikir, kuleden çıkınca biter. Hasar kancaları
// ozel_bonus.go, player.go ve uyari.go'dan çağrılır; kulede olmayan oyuncuda hepsi etkisizdir.

import (
	"math"
	"math/rand/v2"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

const (
	infazEsik    = 0.35
	ofkeEsik     = 0.5
	camCanKaybi  = 0.15 // Cam Kılıç: her alışta azami canın kaybı
	dansSure     = 6 * time.Second
	patlamaCap   = 4.5
	zincirCap    = 9
	zincirVurus  = 4
	zincirHedef  = 3
	gunesCap     = 7
	gunesAra     = 8 * time.Second
	lutufSecenek = 3
)

// lutufGuc: seçilmiş lütufların toplamı.
type lutufGuc struct {
	deger    map[string]float64 // tür → birikmiş değer
	camSayi  int
	dans     time.Time // Kor Dansı bu ana kadar
	vurus    int       // Zincir Yıldırım sayacı
	gunes    time.Time // sıradaki Güneş Mührü halkası
	sonNefes bool      // kullanıldı
	icte     bool      // lütfun kendi vuruşu: yeniden lütuf tetiklemesin
}

func (g *lutufGuc) d(tur string) float64 { return g.deger[tur] }

// lutfu: p kuledeyse lütuflarının gücü, değilse nil.
func (p *Player) lutfu() *lutufGuc {
	if p.event == nil || p.event.kule == nil {
		return nil
	}
	return &p.event.kule.guc
}

// lutufHasar: p'nin m'ye vereceği hasara eklenen yüzde.
func (p *Player) lutufHasar(m *Monster, now time.Time) float64 {
	g := p.lutfu()
	if g == nil {
		return 0
	}
	ek := g.d(gamedata.LutufHasar) + g.d(gamedata.LutufCam)
	if m == p.event.kule.boss {
		ek += g.d(gamedata.LutufBekci)
	}
	if float64(m.HP) < float64(m.MaxHP)*infazEsik {
		ek += g.d(gamedata.LutufInfaz)
	}
	if float64(p.HP) < float64(p.MaxHP)*ofkeEsik {
		ek += g.d(gamedata.LutufOfke)
	}
	if now.Before(g.dans) {
		ek += g.d(gamedata.LutufDans)
	}
	return ek
}

// lutufVurdu: p yaratığa vurdu (skill ya da normal). Zincir Yıldırım burada sıçrar.
func (w *World) lutufVurdu(p *Player, m *Monster, amount int32, now time.Time) {
	g := p.lutfu()
	if g == nil || g.icte || amount <= 0 {
		return
	}
	if d := g.d(gamedata.LutufZincir); d > 0 {
		if g.vurus++; g.vurus%zincirVurus == 0 {
			n := 0
			for _, o := range w.kuleYakin(p, m.X, m.Z, zincirCap) {
				if o == m || n == zincirHedef {
					continue
				}
				n++
				w.lutufEtki(p, o.X, o.Z, 1.6, "Zincir Yıldırım", "buz")
				w.lutufVur(p, o, float64(amount)*d/100, now)
			}
		}
	}
}

// kuleYakin: (x, z) çevresindeki canlı kule yaratıkları, yakından uzağa.
func (w *World) kuleYakin(p *Player, x, z, r float32) []*Monster {
	var out []*Monster
	for _, m := range p.event.kule.mobs {
		if m.Dead || !within(x, z, m.X, m.Z, r+m.radius()) {
			continue
		}
		i := len(out)
		for i > 0 && dist2(x, z, out[i-1].X, out[i-1].Z) > dist2(x, z, m.X, m.Z) {
			i--
		}
		out = append(out[:i], append([]*Monster{m}, out[i:]...)...)
	}
	return out
}

// lutufVur: lütfun kendi hasarı (zırh azaltır, başka lütuf tetiklemez).
func (w *World) lutufVur(p *Player, m *Monster, hasar float64, now time.Time) {
	g := p.lutfu()
	if g == nil || m.Dead {
		return
	}
	amount := max(1, int32(math.Round(hasar*(0.9+w.rng.Float64()*0.2))))
	w.emitCombat(p.ID, m.ID, "", amount, pb.CombatKind_HIT, m.X, m.Z)
	eski := g.icte
	g.icte = true
	w.damageMonster(m, p, amount, now)
	g.icte = eski
}

// lutufEtki: oyuncunun kendi patlaması (yalnız görsel).
func (w *World) lutufEtki(p *Player, x, z, r float32, ad, renk string) {
	w.nextUyari++
	w.emitUyari(&pb.GroundWarning{Id: w.nextUyari, EntityId: p.ID, Pos: &pb.Vec2{X: x, Z: z}, Radius: r, Color: renk, Name: ad, Friendly: true}, p.inst)
}

// lutufPatla: ölen yaratık patlar (Kor Çekirdeği). Patlamanın öldürdüğü de patlar.
func (w *World) lutufPatla(p *Player, m *Monster, now time.Time) {
	g := p.lutfu()
	if g == nil || g.d(gamedata.LutufPatlama) == 0 {
		return
	}
	w.lutufEtki(p, m.X, m.Z, patlamaCap, "Kor Çekirdeği", "gunes")
	for _, o := range w.kuleYakin(p, m.X, m.Z, patlamaCap) {
		w.lutufVur(p, o, float64(p.dv.Attack)*g.d(gamedata.LutufPatlama)/100, now)
	}
}

// lutufGunes (her tick, dövüşte): Güneş Mührü'nün ışık halkası.
func (w *World) lutufGunes(p *Player, now time.Time) {
	g := p.lutfu()
	d := g.d(gamedata.LutufGunes)
	if d == 0 || now.Before(g.gunes) {
		return
	}
	g.gunes = now.Add(gunesAra)
	w.lutufEtki(p, p.X, p.Z, gunesCap, "Güneş Mührü", "gunes")
	for _, o := range w.kuleYakin(p, p.X, p.Z, gunesCap) {
		w.lutufVur(p, o, float64(p.dv.Attack)*d/100, now)
	}
}

// lutufKacti: oyuncu dolan bir alandan kaçtı (Kor Dansı).
func (w *World) lutufKacti(p *Player, now time.Time) {
	if g := p.lutfu(); g != nil && g.d(gamedata.LutufDans) > 0 {
		g.dans = now.Add(dansSure)
	}
}

// lutufDiken: vuran yaratığa geri dönen hasar.
func (w *World) lutufDiken(p *Player, m *Monster, amount int32, now time.Time) {
	if g := p.lutfu(); g != nil && g.d(gamedata.LutufDiken) > 0 && !p.Dead {
		w.lutufVur(p, m, float64(amount)*g.d(gamedata.LutufDiken)/100, now)
	}
}

// lutufSonNefes: ölmek üzere olan oyuncu bir kez canının yarısıyla kalır.
func (w *World) lutufSonNefes(p *Player) bool {
	g := p.lutfu()
	if g == nil || g.sonNefes || g.d(gamedata.LutufSonNefes) == 0 {
		return false
	}
	g.sonNefes = true
	p.HP = max(1, p.MaxHP/2)
	p.hpDirty, p.stateDirty = true, true
	w.lutufEtki(p, p.X, p.Z, 5, "Son Nefes", "gunes")
	w.kuleDuyur(p.event.kule, "Son Nefes! Bir daha düşersen nöbet biter.", 3)
	return true
}

// lutufHiz: yürüme hızının katı.
func (p *Player) lutufHiz() float64 {
	if g := p.lutfu(); g != nil {
		return 1 + g.d(gamedata.LutufHiz)/100
	}
	return 1
}

// lutufBekleme: skill bekleme süresinin katı.
func (p *Player) lutufBekleme() float64 {
	if g := p.lutfu(); g != nil {
		return max(0.4, 1-g.d(gamedata.LutufBekleme)/100)
	}
	return 1
}

// can: azami canın çarpanı (recalc).
func (g *lutufGuc) can() float64 {
	return (1 + g.d(gamedata.LutufCan)/100) * (1 - camCanKaybi*float64(g.camSayi))
}

// lutufDagit: k'nin üç yeni seçeneği. Nadirliğe göre ağırlıklı, tekrarsız; en çok alınmış olan çıkmaz.
func (w *World) lutufDagit(k *kuleRun, rng *rand.Rand) []string {
	c := w.data.Kule
	enAz := 0
	if k.cleared%gamedata.KuleKusakKat == 0 {
		enAz = 1 // bekçiden sonra sıradan çıkmaz
	}
	var out []string
	var havuz []*gamedata.Lutuf
	for i := range c.Lutuflar {
		if l := &c.Lutuflar[i]; k.boons[l.Kod] < l.EnCok {
			havuz = append(havuz, l)
		}
	}
	for len(out) < lutufSecenek && len(havuz) > 0 {
		var toplam float64
		agirlik := func(l *gamedata.Lutuf) float64 {
			if l.Seviye < enAz {
				return 0
			}
			n := 0
			for _, o := range havuz {
				if o.Seviye == l.Seviye {
					n++
				}
			}
			return c.NadirlikSans[l.Nadirlik] / float64(n)
		}
		for _, l := range havuz {
			toplam += agirlik(l)
		}
		if toplam == 0 { // nadirler bitti
			if enAz == 0 {
				break
			}
			enAz = 0
			continue
		}
		r := rng.Float64() * toplam
		sec := len(havuz) - 1
		for i, l := range havuz {
			a := agirlik(l)
			if a > 0 {
				sec = i
			}
			if r -= a; r < 0 && a > 0 {
				break
			}
		}
		out = append(out, havuz[sec].Kod)
		havuz = append(havuz[:sec:sec], havuz[sec+1:]...)
	}
	return out
}

// lutufAl: lütfu çıkışa ekler.
func (w *World) lutufAl(k *kuleRun, kod string) {
	l := w.data.Kule.LutufByKod[kod]
	if l == nil || k.boons[kod] >= l.EnCok {
		return
	}
	if k.boons[kod] == 0 {
		k.sira = append(k.sira, kod)
	}
	k.boons[kod]++
	if k.guc.deger == nil {
		k.guc.deger = map[string]float64{}
	}
	k.guc.deger[l.Tur] += l.Deger
	if l.Tur == gamedata.LutufCam {
		k.guc.camSayi++
	}
	if l.Tur == gamedata.LutufCan || l.Tur == gamedata.LutufCam {
		w.buffStatsChanged(k.p) // azami can artınca can da artar
	}
	k.p.stateDirty = true
}
