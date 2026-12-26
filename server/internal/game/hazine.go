package game

// Hazine Haritaları (hazine.yaml): yaratıklardan arada bir harita çıkar; oyuncu ipucunu ve pusulayı izleyip açık dünyada
// bir yer kazar, nöbetçileri yener, sandığı alır. Sandıktan yeni harita çıkabilir (yol). Harita eşya değildir: karakterin
// kaydında durur, satılmaz. Kesin yer istemciye ancak oyuncu üstüne gelince yollanır.

import (
	"fmt"
	"math"
	"slices"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
	"mmo/internal/terrain"
)

// HazineProgress: karakterin haritası ve sayaçları (Progress içinde).
type HazineProgress struct {
	Gun     string        `json:"gun,omitempty"`
	Bugun   int           `json:"bugun,omitempty"`   // bugün yaratıktan bulunan
	Kesim   int           `json:"kesim,omitempty"`   // son haritadan beri yenen yaratık
	Toplam  int           `json:"toplam,omitempty"`  // kazılan hazine
	Bulunan int           `json:"bulunan,omitempty"` // yaratıktan bulunan harita (hepsi)
	Harita  *HazineHarita `json:"harita,omitempty"`
}

// HazineHarita: üstündeki harita. Yerler haritanın kendi koordinatındadır (dünyadaki dizilişi değişebilir).
type HazineHarita struct {
	Harita string  `json:"h"`
	X      float32 `json:"x"`
	Z      float32 `json:"z"`
	CX     float32 `json:"cx"` // arama çemberinin ortası
	CZ     float32 `json:"cz"`
	Yer    string  `json:"yer"` // ipucu
	Yol    string  `json:"yol"`
	Durak  int     `json:"durak"`
	Kadim  bool    `json:"kadim,omitempty"`
}

const (
	hazineArama = iota
	hazineKazi
	hazineDovus
)

// Pusula (TreasureState.heat).
const (
	pusulaUzak = iota // başka haritada ya da çemberin dışında
	pusulaSoguk
	pusulaIlik
	pusulaSicak
	pusulaKaz
)

// hazineIs: o anki iş (kaydedilmez): pusula, kazı ve nöbetçiler.
type hazineIs struct {
	evre       int
	isi        int
	until      time.Time
	kazX, kazZ float32
	mobs       []*Monster
	bak        time.Time // pusulaya son bakış
	bildir     time.Time // son TreasureState
}

func (w *World) hazineProgress(p *Player, now time.Time) *HazineProgress {
	if p.progress.Hazine == nil {
		p.progress.Hazine = &HazineProgress{}
	}
	h := p.progress.Hazine
	if day := w.gameDay(now); h.Gun != day {
		h.Gun, h.Bugun = day, 0
	}
	return h
}

// hazineHaritasi: üstündeki harita (yoksa nil).
func (p *Player) hazineHaritasi() *HazineHarita {
	if p.progress == nil || p.progress.Hazine == nil {
		return nil
	}
	return p.progress.Hazine.Harita
}

// ---------------- Bulma ----------------

// hazineKesim: p'nin ödül aldığı her yaratıkta çağrılır.
func (w *World) hazineKesim(p *Player, m *Monster, now time.Time) {
	c := w.data.Hazine
	if c == nil || p.bot != nil || p.conn == nil || p.progress == nil || m.event != nil || p.event != nil || p.Level < c.MinSeviye ||
		m.Level < p.Level-c.SeviyeFarki {
		return
	}
	h := w.hazineProgress(p, now)
	if h.Harita != nil || h.Bugun >= c.Gunluk {
		return
	}
	h.Kesim++
	if h.Bulunan == 0 && h.Kesim >= c.IlkKesim || h.Kesim >= c.Kesin || w.rng.Float64() < c.Sans {
		kadim := h.Bulunan > 0 && w.rng.Float64() < c.KadimSans // ilk harita sade olsun
		if w.hazineVer(p, 1, kadim, now) {
			h.Kesim = 0
			h.Bugun++
			h.Bulunan++
			w.sendTreasureState(p, true, now)
		}
	}
}

// hazineVer: oyuncuya durak. duraktaki haritayı verir. Uygun yer bulunamazsa false.
func (w *World) hazineVer(p *Player, durak int, kadim bool, now time.Time) bool {
	h := w.hazineProgress(p, now)
	yeni := w.hazineYeri(p, h.Harita)
	if yeni == nil {
		w.log.Warn("hazineye yer bulunamadı", "oyuncu", p.Name, "seviye", p.Level)
		return false
	}
	yeni.Durak, yeni.Kadim = durak, kadim
	h.Harita = yeni
	w.hazineBirak(p)
	w.saveAsync(p)
	return true
}

// hazineYeri: oyuncunun gidebildiği bir haritada yürünen, ulaşılan, yanında çok güçlü yaratık olmayan bir yer.
func (w *World) hazineYeri(p *Player, onceki *HazineHarita) *HazineHarita {
	c := w.data.Hazine
	var acik []*gamedata.Harita
	for _, h := range c.Maps {
		if h.Seviye.Min <= p.Level && h.Terrain != nil {
			acik = append(acik, h)
		}
	}
	if len(acik) > c.KacHarita {
		acik = acik[len(acik)-c.KacHarita:]
	}
	if len(acik) == 0 {
		return nil
	}
	const kenar = 45
	for range 400 {
		h := acik[w.rng.IntN(len(acik))]
		x, z := kenar+w.rng.Float32()*(h.Size-2*kenar), kenar+w.rng.Float32()*(h.Size-2*kenar)
		if onceki != nil && onceki.Harita == h.Kod && within(x, z, onceki.X, onceki.Z, 150) || !w.hazineYeriUygun(h, x, z, p.Level) {
			continue
		}
		yer := &HazineHarita{Harita: h.Kod, X: x, Z: z}
		// Çemberin ortası gerçek yer değil: yer çemberin içinde herhangi bir noktada olabilir.
		a, r := w.rng.Float64()*2*math.Pi, float64(c.AramaYaricap-8)*math.Sqrt(w.rng.Float64())
		yer.CX, yer.CZ = x+float32(r*math.Cos(a)), z+float32(r*math.Sin(a))
		yer.Yer, yer.Yol = w.hazineIpucu(h, x, z)
		return yer
	}
	return nil
}

func (w *World) hazineYeriUygun(h *gamedata.Harita, x, z float32, seviye int32) bool {
	dx, yuk := x+h.OffX, h.Terrain.Def.Height(float64(x), float64(z))
	for i := range 9 { // çevresi de açık olsun: nöbetçiler ve oyuncu sığsın
		a := float64(i) * math.Pi / 4
		r := 5.0
		if i == 8 {
			r = 0
		}
		cx, cz := float32(r*math.Cos(a)), float32(r*math.Sin(a))
		if !w.walkable(dx+cx, z+cz) || math.Abs(h.Terrain.Def.Height(float64(x+cx), float64(z+cz))-yuk) > 1.8 { // dik yamaçta sandık havada durur
			return false
		}
	}
	s := w.data.Genel.Sehir
	if within(dx, z, s.X, s.Z, s.GuvenliYaricap+25) || w.data.NearLava(dx, z, 6) {
		return false
	}
	for _, g := range h.Gecitler {
		if within(x, z, g.X, g.Z, 40) {
			return false
		}
	}
	if t := h.Tuccar; t != nil && within(x, z, t.X, t.Z, 30) {
		return false
	}
	for i := range w.data.Areas { // bekçinin yuvasında ya da oyuncuyu ezecek bir sürünün dibinde olmasın
		if a := &w.data.Areas[i]; a.Harita == h.Kod {
			if m := w.data.Monsters[a.Canavar]; (m.Bekci || m.Seviye.Min > seviye+4) && within(dx, z, a.X, a.Z, a.Yaricap+35) {
				return false
			}
		}
	}
	for i := range w.data.Bosses {
		if b := &w.data.Bosses[i]; within(dx, z, b.X, b.Z, 45) {
			return false
		}
	}
	return w.hazineUlasilir(h, x, z)
}

// hazineUlasilir: haritanın girişinden yürüyerek varılır mı. Girişten yayılan kareler bir kez bulunur, sonra saklanır
// (her seferinde uzun yol aramak dünyayı bekletirdi).
func (w *World) hazineUlasilir(h *gamedata.Harita, x, z float32) bool {
	const kare = terrain.CellSize
	n := h.Terrain.N
	g := w.hazineAcik[h.Kod]
	if g == nil {
		g = make([]bool, n*n)
		if gx, gz, ok := h.Terrain.Nearest(h.Giris[0], h.Giris[1], 12); ok {
			bas := int(gz/kare)*n + int(gx/kare)
			g[bas] = true
			for sira := []int{bas}; len(sira) > 0; {
				k := sira[len(sira)-1]
				sira = sira[:len(sira)-1]
				for _, d := range [4][2]int{{1, 0}, {-1, 0}, {0, 1}, {0, -1}} {
					i, j := k%n+d[0], k/n+d[1]
					if i < 0 || j < 0 || i >= n || j >= n || g[j*n+i] || !h.Terrain.Walkable((float32(i)+0.5)*kare, (float32(j)+0.5)*kare) {
						continue
					}
					g[j*n+i] = true
					sira = append(sira, j*n+i)
				}
			}
		}
		if w.hazineAcik == nil {
			w.hazineAcik = map[string][]bool{}
		}
		w.hazineAcik[h.Kod] = g
	}
	i, j := int(x/kare), int(z/kare)
	return i >= 0 && j >= 0 && i < n && j < n && g[j*n+i]
}

var yonler = [8]string{"doğuya", "güneydoğuya", "güneye", "güneybatıya", "batıya", "kuzeybatıya", "kuzeye", "kuzeydoğuya"}

// hazineIpucu: yakındaki tanınır bir yer ve oradan yön ile uzaklık. Harita kuzey yukarı çizilir (-Z kuzey, +X doğu).
func (w *World) hazineIpucu(h *gamedata.Harita, x, z float32) (yer, yol string) {
	type aday struct {
		ad   string
		x, z float32
	}
	enYakin := func(list []aday, r float32) (aday, bool) {
		best, ok := aday{}, false
		for _, a := range list {
			if within(a.x, a.z, x, z, r) {
				best, r, ok = a, float32(math.Sqrt(float64(dist2(a.x, a.z, x, z)))), true
			}
		}
		return best, ok
	}
	var yapilar, surekli, suruler []aday
	for _, i := range h.IsaretYerleri {
		yapilar = append(yapilar, aday{w.data.IsaretYapilari[i.Yapi].Ad, i.X, i.Z})
	}
	for _, g := range h.Gecitler {
		surekli = append(surekli, aday{"Geçit Taşı", g.X, g.Z})
	}
	if t := h.Tuccar; t != nil {
		surekli = append(surekli, aday{"Tüccar " + t.Ad, t.X, t.Z})
	}
	for i := range w.data.Areas {
		if a := &w.data.Areas[i]; a.Harita == h.Kod && a.Adet > 1 {
			suruler = append(suruler, aday{w.data.Monsters[a.Canavar].Ad + " sürüsü", a.X - h.OffX, a.Z})
		}
	}
	a, ok := enYakin(yapilar, 200)
	if !ok {
		a, ok = enYakin(surekli, 160)
	}
	if !ok {
		a, ok = enYakin(suruler, h.Size)
	}
	if !ok {
		a = aday{h.Ad + " girişi", h.Giris[0], h.Giris[1]}
	}
	uz := math.Sqrt(float64(dist2(a.x, a.z, x, z)))
	aci := math.Atan2(float64(z-a.z), float64(x-a.x))
	i := (int(math.Round(aci/(math.Pi/4))) + 8) % 8
	return a.ad, fmt.Sprintf("Oradan %s, yaklaşık %d adım", yonler[i], max(10, int(math.Round(uz/10))*10))
}

// ---------------- Arama, kazı, dövüş ----------------

// updateHazineler her tick.
func (w *World) updateHazineler(now time.Time) {
	if w.data.Hazine == nil {
		return
	}
	for _, p := range w.players {
		if p.bot == nil && p.hazineHaritasi() != nil {
			w.updateHazine(p, now)
		}
	}
}

// hazineUzaklik: oyuncunun hazineye uzaklığı; başka haritada, etkinlikte ya da maçtaysa ok = false.
func (w *World) hazineUzaklik(p *Player, y *HazineHarita) (float32, bool) {
	h := w.data.MapsByKod[y.Harita]
	if h == nil || p.inst != 0 || p.event != nil || p.duel != nil || !h.Contains(p.X, p.Z) {
		return 0, false
	}
	return float32(math.Sqrt(float64(dist2(p.X, p.Z, y.X+h.OffX, y.Z)))), true
}

func (w *World) updateHazine(p *Player, now time.Time) {
	c, y := w.data.Hazine, p.hazineHaritasi()
	if p.hazine == nil {
		p.hazine = &hazineIs{}
	}
	s := p.hazine
	uz, burada := w.hazineUzaklik(p, y)
	switch s.evre {
	case hazineArama:
		if now.Sub(s.bak) < 250*time.Millisecond {
			return
		}
		s.bak = now
		isi := pusulaUzak
		if burada {
			for i, esik := range c.Pusula {
				if uz <= esik {
					isi = i + 1
				}
			}
		}
		if isi != s.isi {
			s.isi = isi
			w.sendTreasureState(p, false, now)
		}
	case hazineKazi:
		switch {
		case p.Dead || !burada || !within(p.X, p.Z, s.kazX, s.kazZ, 1.2):
			s.evre = hazineArama
			w.sendTreasureState(p, false, now)
		case !now.Before(s.until):
			w.hazineNobetciler(p, y, now)
		}
	case hazineDovus:
		switch {
		case p.Dead || !burada || uz > c.Birakma:
			w.hazineBirak(p)
			w.sendNews(p, "Nöbetçiler toprağa döndü. Haritan duruyor, yeniden kazabilirsin.")
			w.sendTreasureState(p, false, now)
		case !now.Before(s.until):
			w.hazineBirak(p)
			w.sendNews(p, "Süre doldu, nöbetçiler toprağa döndü. Haritan duruyor, yeniden kazabilirsin.")
			w.sendTreasureState(p, false, now)
		case allDead(s.mobs):
			w.hazineAcildi(p, y, now)
		default:
			for _, m := range s.mobs {
				if !m.Dead && m.state == mIdle && w.validMonsterTarget(m, p) {
					m.state, m.target = mChase, p.ID
				}
			}
			if now.Sub(s.bildir) >= time.Second {
				w.sendTreasureState(p, false, now)
			}
		}
	}
}

func (w *World) handleTreasureDig(p *Player) {
	c, y := w.data.Hazine, p.hazineHaritasi()
	if c == nil || y == nil || p.Dead || p.hazine != nil && p.hazine.evre != hazineArama {
		return
	}
	uz, burada := w.hazineUzaklik(p, y)
	if !burada || uz > c.Pusula[3]+1 { // hareket payı
		w.sendError(p, pb.ResultCode_ERR_OUT_OF_RANGE, "burada bir şey yok, pusulayı izle")
		return
	}
	now := time.Now()
	w.dismount(p, now)
	if p.hazine == nil {
		p.hazine = &hazineIs{}
	}
	s := p.hazine
	s.evre, s.isi, s.until, s.kazX, s.kazZ = hazineKazi, pusulaKaz, now.Add(sn(c.KaziSn)), p.X, p.Z
	w.sendTreasureState(p, false, now)
}

// hazineBirak: nöbetçiler kalkar, iş baştan başlar (harita kalır). Oyuncu çıkarken de çağrılır.
func (w *World) hazineBirak(p *Player) {
	if s := p.hazine; s != nil {
		for _, m := range s.mobs {
			if !m.Dead {
				w.zindanSil(m)
			}
		}
	}
	p.hazine = nil
}

func (w *World) hazineNobetciler(p *Player, y *HazineHarita, now time.Time) {
	c, k, s := w.data.Hazine, w.data.Kule, p.hazine
	h, yerli := w.data.MapsByKod[y.Harita], c.Yerliler[y.Harita]
	can, atk := k.Pay(p.Level)
	atk *= k.SinifSaldiri[w.data.Classes[p.Class].Kod]
	dogur := func(def *gamedata.Monster, aci float64, canKat, atkKat float64) {
		x, z := p.X, p.Z
		for r := 6.0; r > 1; r-- { // yer hep açıktır ama oyuncu kıyısında duruyor olabilir
			if a, b := p.X+float32(r*math.Sin(aci)), p.Z+float32(r*math.Cos(aci)); w.walkable(a, b) {
				x, z = a, b
				break
			}
		}
		w.nextID++
		m := &Monster{Entity: Entity{ID: w.nextID, Kind: KindMonster, Name: def.Ad, TypeID: def.Kod, cell: -1}, def: def, hazine: s,
			area: &gamedata.Area{Canavar: def.Kod, Harita: h.Kod, X: y.X + h.OffX, Z: y.Z, Yaricap: 20, Adet: 1}, dmg: map[uint32]int64{}}
		w.monsters[m.ID] = m
		w.respawnMonster(m, now)
		m.X, m.Z, m.homeX, m.homeZ = x, z, x, z
		m.Yaw = yawDeg(p.X-x, p.Z-z)
		w.grid.Moved(&m.Entity)
		w.egriDeger(m, p.Level, can*canKat, atk*atkKat)
		m.state, m.target = mChase, p.ID
		m.nextAttack = now.Add(1200 * time.Millisecond) // topraktan çıkışı görülsün
		m.dirty, m.hpDirty = true, true
		s.mobs = append(s.mobs, m)
	}
	s.evre, s.mobs = hazineDovus, nil
	s.until = now.Add(time.Duration(c.SureSn) * time.Second)
	bas := w.rng.Float64() * 2 * math.Pi
	n := c.BekciAdet
	if y.Kadim {
		dogur(yerli.ReisMob, bas, c.ReisCan, c.ReisSaldiri)
		n = max(1, n-1)
	}
	for i := range n {
		dogur(yerli.Mobs[i%len(yerli.Mobs)], bas+2*math.Pi*float64(i+1)/float64(n+1), c.BekciCan, c.BekciSaldiri)
	}
	w.sendTreasureState(p, false, now)
}

// hazineAcildi: nöbetçiler bitti, sandık açıldı. Ödül hemen verilir (yerde bekleyen eşya kaybolmasın).
func (w *World) hazineAcildi(p *Player, y *HazineHarita, now time.Time) {
	c := w.data.Hazine
	pr := w.hazineProgress(p, now)
	kat := 1 + c.YolArtisi*float64(y.Durak-1)
	items := slices.Clone(c.Items)
	if y.Kadim {
		kat *= c.KadimKat
		items = slices.Clone(c.KadimItems)
	}
	gold := int64(math.Round(c.Gold * kat * gamedata.CanavarGold(p.Level)))
	xp := w.xpWithBonus(p, int64(math.Round(c.XP*kat*gamedata.CanavarXP(p.Level))), now)
	pr.Toplam++
	h := w.data.MapsByKod[y.Harita]
	res := &pb.TreasureResult{Pos: &pb.Vec2{X: y.X + h.OffX, Z: y.Z}, Ancient: y.Kadim, Gold: gold, Xp: xp, Items: odulKodlari(items), Step: int32(y.Durak), Total: int32(pr.Toplam)}
	w.log.Info("hazine", "oyuncu", p.Name, "seviye", p.Level, "harita", y.Harita, "durak", y.Durak, "kadim", y.Kadim)

	w.hazineBirak(p)
	devam := y.Durak < c.EnUzunYol && w.rng.Float64() < c.DevamSans
	if devam {
		devam = w.hazineVer(p, y.Durak+1, y.Durak+1 == c.EnUzunYol || w.rng.Float64() < c.KadimSans, now)
	}
	if !devam {
		pr.Harita = nil
	}
	res.NextMap = devam
	p.gold += gold
	w.sendSystem(p, fmt.Sprintf("Hazineyi buldun: +%s Gold, +%s XP", binlik(gold), binlik(xp)))
	w.giveOrDeliver(p, items, "Hazine")
	w.addXP(p, xp)
	p.basarimSay(gamedata.OlcuHazine, 1)
	if y.Kadim {
		w.announce(fmt.Sprintf("%s, %s haritasında kadim bir hazine buldu!", p.Name, h.Ad))
	}
	if p.conn != nil {
		p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_TreasureResult{TreasureResult: res}})
	}
	w.sendTreasureState(p, devam, now)
	w.saveAsync(p) // harita ve ödül birlikte yazılsın
}

func odulKodlari(items []gamedata.ItemCount) (s []string) {
	for _, ic := range items {
		s = append(s, fmt.Sprintf("%s x%d", ic.Item, ic.Count))
	}
	return s
}

// ---------------- Mesajlar ----------------

// hazineInit: giriş ve yeniden bağlanma. Arazi değiştiyse yeri artık uygun olmayan harita yenisiyle değişir.
func (w *World) hazineInit(p *Player, now time.Time) {
	y := p.hazineHaritasi()
	if w.data.Hazine == nil || y == nil {
		return
	}
	if h := w.data.MapsByKod[y.Harita]; h == nil || !slices.Contains(w.data.Hazine.Maps, h) || !w.walkable(y.X+h.OffX, y.Z) {
		if !w.hazineVer(p, y.Durak, y.Kadim, now) {
			p.progress.Hazine.Harita = nil
			return
		}
	}
	w.sendTreasureState(p, false, now)
}

func (w *World) sendTreasureState(p *Player, yeni bool, now time.Time) {
	c := w.data.Hazine
	if p.conn == nil || c == nil {
		return
	}
	m := &pb.TreasureState{}
	if y := p.hazineHaritasi(); y != nil {
		h, pr := w.data.MapsByKod[y.Harita], w.hazineProgress(p, now)
		*m = pb.TreasureState{Active: true, Name: c.Ad, Ancient: y.Kadim, MapId: h.ID, Center: &pb.Vec2{X: y.CX + h.OffX, Z: y.CZ}, Radius: c.AramaYaricap,
			CluePlace: y.Yer, ClueWay: y.Yol, Step: int32(y.Durak), MaxSteps: int32(c.EnUzunYol), FoundNow: yeni, Today: int32(pr.Bugun), Daily: int32(c.Gunluk)}
		if y.Kadim {
			m.Name = c.KadimAd
		}
		if s := p.hazine; s != nil {
			s.bildir = now
			m.Heat, m.Phase, m.Total = int32(s.isi), int32(s.evre), int32(len(s.mobs))
			if s.isi == pusulaKaz || s.evre != hazineArama {
				m.Heat, m.Spot = pusulaKaz, &pb.Vec2{X: y.X + h.OffX, Z: y.Z}
			}
			if s.evre != hazineArama {
				m.LeftMs = int32(max(0, s.until.Sub(now).Milliseconds()))
			}
			for _, mb := range s.mobs {
				if !mb.Dead {
					m.Alive++
				}
			}
		}
	}
	p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_TreasureState{TreasureState: m}})
}

// gmHazine: /hazine [kadim|git|yen]
func (w *World) gmHazine(p *Player, args []string) {
	now := time.Now()
	if w.data.Hazine == nil || p.progress == nil {
		return
	}
	if len(args) > 0 && args[0] == "yen" {
		if s := p.hazine; s != nil {
			for _, m := range s.mobs {
				if !m.Dead {
					w.damageMonster(m, p, m.HP, now)
				}
			}
		}
		return
	}
	if len(args) > 0 && args[0] == "git" {
		if y := p.hazineHaritasi(); y != nil {
			w.teleport(p, y.X+w.data.MapsByKod[y.Harita].OffX, y.Z)
		}
		return
	}
	if w.hazineVer(p, 1, len(args) > 0 && args[0] == "kadim", now) {
		w.sendTreasureState(p, true, now)
	}
}
