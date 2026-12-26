package game

// Nöbet Kulesi (kule.yaml → gamedata.Kule): tek kişilik, günün her saatinde. Etkinlikler → Nöbet Kulesi'nden girilir.
// Zindan gibi her oyuncu haritanın ayrı bir örneğinde oynar ve kendi eventRun'ı vardır (Player.event dolu olduğu için
// takas, davet, ışınlanma ve kiralık üye kuralları etkinliktekiyle aynıdır).
//
// Akış: hazırlık → kat (yaratıklar gelir) → temizlenince üç lütuftan biri (lutuf.go) → sonraki kat. Kat süresi dolunca ya
// da oyuncu yenilince çıkış biter; ölüm cezası yoktur. Temizlenen katın ödülü o an verilir, Gold sonda. Bağlantısı kopan
// oyuncunun kulesi durur; dönmezse o ana kadarki kat sayılır.
//
// Haftalık sıralama world_state'te durur (worldKeyKule); pazartesi 00.00'da ödülü posta ile gider.

import (
	"encoding/json"
	"fmt"
	"math"
	"slices"
	"sort"
	"strings"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
	"mmo/internal/store"
)

const (
	kuleEventID   = "kule"
	worldKeyKule  = "kule_haftasi"
	kuleSonSn     = 25  // sonuç ekranından sonra kendiliğinden dönüş
	kuleSiraEnCok = 300 // saklanan sıralama satırı
	kuleYagmurR   = 3.2
)

// Kulenin evresi; sayılar TowerState.phase ile istemciye gider.
const (
	kuleHazirlik = iota
	kuleDovus
	kuleSecim
	kuleAra
	kuleBitti
)

// KuleProgress: karakterin kule kaydı (Progress içinde).
type KuleProgress struct {
	EnIyi    int    `json:"en_iyi,omitempty"`
	Gun      string `json:"gun,omitempty"` // GunKat'ın oyun günü
	GunKat   int    `json:"gun_kat,omitempty"`
	Hafta    string `json:"hafta,omitempty"`
	HaftaKat int    `json:"hafta_kat,omitempty"`
	HaftaSn  int    `json:"hafta_sn,omitempty"` // o kata kadar dövüşülen süre
}

// kuleSira: haftalık sıralamada bir oyuncu.
type kuleSira struct {
	ID    int64  `json:"id"`
	Ad    string `json:"ad"`
	Sv    int32  `json:"sv"`
	Sinif int32  `json:"sinif"`
	Irk   int32  `json:"irk"`
	Kat   int    `json:"kat"`
	Sn    int    `json:"sn"`
	GM    bool   `json:"gm,omitempty"` // sıralamada görünür, ödül almaz
}

// kuleHaftasi: sıralamanın kalıcı hâli.
type kuleHaftasi struct {
	Hafta  string           `json:"hafta"`
	Sira   []kuleSira       `json:"sira"`
	Gecen  []kuleSira       `json:"gecen,omitempty"` // geçen haftanın ilk üçü
	Unvan  map[int64]string `json:"unvan,omitempty"`
	Bitis  time.Time        `json:"bitis"` // unvanlar bu ana kadar
	yuklu  bool
	kirli  bool
	yazili time.Time
}

// kuleRun: bir oyuncunun çıkışı.
type kuleRun struct {
	ev         *eventRun
	p          *Player
	inst       int32
	level      int32
	phase      int
	until      time.Time // evrenin sonu
	floor      int       // sürmekte olan (ya da az önce biten) kat
	cleared    int
	mobs       []*Monster
	boss       *Monster
	boons      map[string]int
	sira       []string // lütufların alınış sırası
	guc        lutufGuc
	options    []string
	hak        int // kalan yenileme
	lanet      *gamedata.KuleLanet
	yagmur     time.Time
	basla      time.Time     // sürmekte olan katın başı
	sure       time.Duration // dövüşülen toplam süre (bitmiş katlar)
	kills      int
	xp         int64
	gold       float64
	rekor      int // çıkıştan önceki
	items      []gamedata.ItemCount
	son        time.Time // son güncelleme
	bildir     time.Time // son TowerState
	closed     bool
	neden      string        // çıkışın neden bittiği
	kopuk      time.Duration // bağlantı yokken ve dönünce yüklenirken beklenen toplam süre
	kopmaEnCok time.Duration // kopma_sn
	gun        string        // çıkışın başladığı oyun günü: gece yarısını geçse de o günün sandıkları sayılır
	gunKat     int           // o günün en yüksek katı
}

func (w *World) kuleOf(p *Player) *kuleRun {
	if p == nil || p.event == nil {
		return nil
	}
	return p.event.kule
}

// kuleEngel: oyuncu şu an kuleye giremiyorsa nedeni.
func (w *World) kuleEngel(p *Player, now time.Time) string {
	c := w.data.Kule
	switch {
	case c == nil:
		return "Nöbet Kulesi şu an kapalı."
	case p.Level < c.MinSeviye:
		return fmt.Sprintf("%s için en az %d. seviye olmalısın.", c.Ad, c.MinSeviye)
	case w.kuleOf(p) != nil:
		return "Zaten kuledesin."
	case p.Dead:
		return "Ölüyken kuleye girilmez."
	case p.duel != nil || p.event != nil || p.castle != nil || p.inst != 0:
		return "Etkinlikteyken, zindandayken ya da düelloda kuleye girilmez."
	case p.loading(now):
		return "Harita yükleniyor."
	case now.Sub(p.lastCombat) < recallCombat:
		return "Dövüşteyken kuleye girilmez."
	}
	if h := w.data.MapAt(p.X, p.Z); h != nil && (h.PvP || w.data.IsEventMap(h)) {
		return "PvP haritasından kuleye girilmez."
	}
	return ""
}

func (w *World) handleTowerEnter(p *Player) {
	now := time.Now()
	if k := w.kuleOf(p); k != nil && k.phase == kuleBitti {
		w.kuleYeniden(k, now)
		return
	}
	if why := w.kuleEngel(p, now); why != "" {
		w.sendSystem(p, why)
		w.sendTowerInfo(p)
		return
	}
	c := w.data.Kule
	w.nextInst++
	if w.nextInst <= 0 {
		w.nextInst = 1
	}
	k := w.kuleBaslat(p, w.nextInst, now)
	k.ev = &eventRun{cfg: c.Event, phase: evRunning, joined: map[int64]*eventEntry{}, score: map[int64]int64{}, kule: k}
	h := c.Map
	w.grid.AddLayer(k.inst, h.OffX, 0, h.OffX+h.Size, h.Size)
	w.kuleler = append(w.kuleler, k)
	x, z := h.Entry()
	w.setInst(&p.Entity, k.inst)
	p.Yaw = 0
	w.enterEvent(p, k.ev, x, z)
	p.HP, p.MP = p.MaxHP, p.dv.MaxMP
	p.hpDirty = true
	w.log.Info("kuleye girildi", "oyuncu", p.Name, "seviye", p.Level, "sinif", p.Class.String())
	w.sendTowerState(k, now)
}

func (w *World) kuleBaslat(p *Player, inst int32, now time.Time) *kuleRun {
	c, pr := w.data.Kule, w.kuleProgress(p, now)
	return &kuleRun{gun: pr.Gun, gunKat: pr.GunKat, kopmaEnCok: time.Duration(c.KopmaSn) * time.Second, p: p, inst: inst, level: p.Level, boons: map[string]int{}, hak: c.Yenileme, lanet: w.kuleLaneti(now),
		rekor: pr.EnIyi, son: now, until: now.Add(time.Duration(c.HazirlikSn) * time.Second)}
}

// kuleYeniden: sonuç ekranındaki "Yeniden çık". Oyuncu kulenin tepesinde kalır, harita yeniden yüklenmez.
func (w *World) kuleYeniden(eski *kuleRun, now time.Time) {
	p := eski.p
	for id, m := range w.monsters {
		if m.inst == eski.inst {
			w.zindanSil(m)
			delete(w.monsters, id)
		}
	}
	eski.closed = true // listeden düşer; katmanı yenisi kullanır
	k := w.kuleBaslat(p, eski.inst, now)
	k.ev = eski.ev
	k.ev.kule = k
	w.kuleler = append(w.kuleler, k)
	p.HP, p.MP = p.MaxHP, p.dv.MaxMP
	p.hpDirty = true
	w.sendTowerState(k, now)
}

// handleTowerLeave: sürüyorsa çıkışı bitirir (sonuç ekranı gelir), bittiyse geldiği yere gönderir.
func (w *World) handleTowerLeave(p *Player) {
	k := w.kuleOf(p)
	if k == nil {
		return
	}
	if k.phase != kuleBitti {
		w.kuleBitir(k, "Nöbeti bıraktın.", time.Now())
		return
	}
	w.kuleCikar(k)
}

func (w *World) handleTowerChoose(p *Player, req *pb.TowerChooseRequest) {
	k := w.kuleOf(p)
	if k == nil || k.phase != kuleSecim {
		return
	}
	now := time.Now()
	if req.Reroll {
		if k.hak <= 0 {
			w.sendSystem(p, "Yenileme hakkın kalmadı.")
			return
		}
		k.hak--
		k.options = w.lutufDagit(k, w.rng)
		w.sendTowerChoice(k, now)
		return
	}
	if slices.Contains(k.options, req.Id) {
		w.kuleSecti(k, req.Id, now)
	}
}

func (w *World) kuleSecti(k *kuleRun, kod string, now time.Time) {
	w.lutufAl(k, kod)
	k.options = nil
	k.phase, k.until = kuleAra, now.Add(time.Duration(w.data.Kule.AraSn)*time.Second)
	w.sendTowerState(k, now)
}

// ---------------- Akış ----------------

// updateKuleler her tick.
func (w *World) updateKuleler(now time.Time) {
	if len(w.kuleler) == 0 {
		return
	}
	kept := w.kuleler[:0:0]
	for _, k := range w.kuleler {
		w.updateKule(k, now)
		if !k.closed {
			kept = append(kept, k)
		}
	}
	w.kuleler = kept
}

// durdu: oyuncunun bağlantısı koptu ya da haritası daha yükleniyor; kule bekler. Bir çıkışta toplam kopma_sn kadar beklenir,
// yoksa bağlantıyı kesip bekleme sürelerini doldurmak bir oyun yolu olurdu.
func (k *kuleRun) durdu(now time.Time) bool {
	return k.kopuk < k.kopmaEnCok && (k.p.conn == nil && !k.p.linkdeadAt.IsZero() || k.p.loading(now))
}

func (w *World) updateKule(k *kuleRun, now time.Time) {
	if k.closed {
		return
	}
	p, c := k.p, w.data.Kule
	gecen := now.Sub(k.son)
	k.son = now
	if w.players[p.ID] != p || p.event != k.ev {
		w.kuleKapat(k)
		return
	}
	if w.data.MapAt(p.X, p.Z) != c.Map { // başka bir yolla çıktı
		w.kuleBitir(k, "Kuleden ayrıldın.", now)
		w.kuleCikar(k)
		return
	}
	if k.durdu(now) && k.phase != kuleBitti {
		if k.phase != kuleHazirlik { // kulenin ilk yüklenmesi sayılmaz
			k.kopuk += gecen
		}
		k.until = k.until.Add(gecen)
		k.basla = k.basla.Add(gecen)
		k.yagmur = k.yagmur.Add(gecen)
		return
	}
	switch k.phase {
	case kuleHazirlik, kuleAra:
		if !now.Before(k.until) {
			w.kuleKat(k, now)
		}
	case kuleDovus:
		if allDead(k.mobs) {
			w.kuleTemizlendi(k, now)
			break
		}
		if !now.Before(k.until) {
			w.kuleBitir(k, "Süre doldu.", now)
			break
		}
		w.lutufGunes(p, now)
		for _, m := range k.mobs {
			if !m.Dead && m.state == mIdle && !p.fx.has(gamedata.FxInvisible, now) {
				m.state, m.target = mChase, p.ID
			}
		}
		if l := k.lanet; l.Tur == gamedata.LanetYagmur && !now.Before(k.yagmur) {
			k.yagmur = now.Add(sn(l.Ara))
			w.uyariEkle(&uyari{kule: k, s: &kuleYagmuru, inst: k.inst, x: p.X, z: p.Z, basla: now, at: now.Add(sn(kuleYagmuru.Hazirlik)),
				carpan: l.Deger}, 0, now)
		}
	case kuleSecim:
		if !now.Before(k.until) {
			w.kuleSecti(k, k.options[w.rng.IntN(len(k.options))], now)
		}
	case kuleBitti:
		if !now.Before(k.until) {
			w.kuleCikar(k)
			return
		}
	}
	if now.Sub(k.bildir) >= time.Second {
		w.sendTowerState(k, now)
	}
}

var kuleYagmuru = gamedata.BuyukSaldiri{Ad: "Kor Yağmuru", Sekil: "daire", SekilNo: gamedata.SekilDaire, Yaricap: kuleYagmurR, Hazirlik: 1.5, Adet: 1, Renk: "kor"}

// kuleKat: sıradaki kat başlar.
func (w *World) kuleKat(k *kuleRun, now time.Time) {
	c, p := w.data.Kule, k.p
	k.floor++
	kusak, bekci := c.Kusak(k.floor)
	k.phase, k.basla = kuleDovus, now
	sure := c.KatSn
	if bekci {
		sure = c.BekciSn
	}
	k.until = now.Add(time.Duration(sure) * time.Second)
	k.yagmur = now.Add(sn(k.lanet.Ara))
	k.guc.gunes = now.Add(2 * time.Second)
	k.mobs, k.boss = nil, nil
	pay := 1.0
	if k.floor <= k.gunKat {
		pay = c.TekrarPay
	}
	k.ev.monsters = nil // önceki katın cesetleri kendiliğinden silinir
	if bekci {
		k.boss = w.kuleDogur(k, kusak.Bekli, true, 0, c.BekciXP*pay, c.BekciGold*pay, now)
		k.mobs = append(k.mobs, k.boss)
	} else {
		n := min(c.Adet.Taban+(k.floor-1)/c.Adet.KatBasina, c.Adet.EnCok)
		for i := range n {
			def := kusak.Mobs[(i+k.floor)%len(kusak.Mobs)]
			k.mobs = append(k.mobs, w.kuleDogur(k, def, false, float64(i)/float64(n), c.KatXP*pay/float64(n), c.KatGold*pay/float64(n), now))
		}
	}
	if d := k.guc.d(gamedata.LutufKalkan); d > 0 {
		p.fx.remove(func(kind string) bool { return kind == gamedata.FxShield })
		p.fx.add(effect{kind: gamedata.FxShield, until: k.until, value: float64(p.MaxHP) * d / 100})
		syncFx(&p.Entity, &p.fx, now)
	}
	w.sendTowerState(k, now)
}

// egriDeger: yaratığın canı ve saldırısı türünden değil seviye eğrisinden gelir (kule ve hazine nöbetçileri).
func (w *World) egriDeger(m *Monster, level int32, can, atk float64) {
	L := float64(level)
	atk *= m.def.SaldiriAraligi / 2 // vuruş sıklığı türden türe değişir; saniyedeki hasar değişmesin
	m.Level = level
	m.MaxHP = max(1, int32(math.Round((2.5*L*L+10*L+40)*can)))
	m.HP = m.MaxHP
	m.atk = max(1, int32(math.Round((4.6*L+3)*atk)))
	m.armor = int32(math.Round(2.2 * L))
	m.dex = int32(math.Round(L * w.data.Genel.Dovus.CanavarCeviklik))
}

// kuleDogur: yaratık dairenin kenarında belirir ve hemen saldırır. Canı, saldırısı ve XP'si türün kendi değerinden değil
// seviye eğrisinden gelir: bütün kuşaklar aynı zorluktan başlasın.
func (w *World) kuleDogur(k *kuleRun, def *gamedata.Monster, bekci bool, aci, xpKat, goldKat float64, now time.Time) *Monster {
	c, p := w.data.Kule, k.p
	ox, oz := c.Map.Entry()
	r := float64(c.Yaricap) - 4
	a := (aci + w.rng.Float64()*0.1) * 2 * math.Pi
	if bekci { // oyuncunun karşısında
		a = math.Atan2(float64(ox-p.X), float64(oz-p.Z))
		r *= 0.7
	}
	m := w.newEventMonster(k.ev, def, ox, oz, c.Yaricap, k.inst)
	w.respawnMonster(m, now)
	m.X, m.Z = ox+float32(r*math.Sin(a)), oz+float32(r*math.Cos(a))
	m.homeX, m.homeZ = m.X, m.Z
	m.Yaw = yawDeg(p.X-m.X, p.Z-m.Z)
	w.grid.Moved(&m.Entity)
	can, atk := c.Pay(k.level)
	can *= math.Pow(1+c.CanArtis, float64(k.floor-1))
	atk *= math.Pow(1+c.SaldiriArtis, float64(k.floor-1)) * c.SinifSaldiri[w.data.Classes[p.Class].Kod]
	if k.lanet.Tur == gamedata.LanetZirh {
		can *= 1 + k.lanet.Deger
	}
	if def.Menzil > 5 { // uzaktan vuran daha kırılgan
		can *= 0.75
	}
	if bekci {
		can *= c.BekciCan
		atk *= c.BekciSaldiri
	}
	w.egriDeger(m, k.level, can, atk)
	m.xp = int64(math.Round(gamedata.CanavarXP(k.level) * xpKat))
	m.goldMul = gamedata.CanavarGold(k.level) * goldKat // killMonster yolundan geçmez: doğrudan Gold
	if k.lanet.Tur == gamedata.LanetHiz {
		m.hizMul = 1 + float32(k.lanet.Deger)
	}
	m.state, m.target = mChase, p.ID
	return m
}

// kuleKill: kule yaratığı öldü (killMonster'dan): sandık, görev ve başarım sayımı yok.
func (w *World) kuleKill(m *Monster, now time.Time) {
	k := m.event.kule
	p := k.p
	if k.phase != kuleDovus {
		return
	}
	k.kills++
	xp := w.xpWithBonus(p, m.xp, now)
	k.xp += xp
	k.gold += m.goldMul
	w.addXP(p, xp)
	w.lutufPatla(p, m, now)
}

// kuleTemizlendi: kat bitti; ödülleri verilir, lütuf seçimi başlar.
func (w *World) kuleTemizlendi(k *kuleRun, now time.Time) {
	c, p := w.data.Kule, k.p
	k.cleared = k.floor
	k.sure += now.Sub(k.basla)
	pr := w.kuleProgress(p, now)
	yeni := k.cleared > pr.EnIyi
	var items []gamedata.ItemCount
	for _, o := range c.Gunluk {
		if o.Kat == k.cleared && o.Kat > k.gunKat {
			items = append(items, o.Items...)
			w.sendNews(p, fmt.Sprintf("Bugünün %d. kat sandığı senin.", o.Kat))
		}
	}
	for _, o := range c.Ilk {
		if o.Kat == k.cleared && yeni {
			items = append(items, o.Items...)
			g := seviyeGold(o.SeviyeGold, p.Level)
			p.gold += g
			w.sendNews(p, fmt.Sprintf("İlk kez %d. katı temizledin: +%s Gold.", o.Kat, binlik(g)))
		}
	}
	if yeni {
		for _, s := range c.GunlukSayfasi {
			if s.Kat == k.cleared {
				w.sendNews(p, "Nöbetçinin Günlüğü'nden bir sayfa buldun. Kule penceresinden okuyabilirsin.")
			}
		}
	}
	pr.EnIyi, k.gunKat = max(pr.EnIyi, k.cleared), max(k.gunKat, k.cleared)
	if pr.Gun == k.gun { // gece yarısını geçen çıkış yeni günün hakkını harcamaz
		pr.GunKat = max(pr.GunKat, k.cleared)
	}
	p.basarimEn(gamedata.OlcuKule, int64(k.cleared))
	w.hedefSay(p, gamedata.HedefKule, 1)
	if sec := int(k.sure.Seconds()); k.cleared > pr.HaftaKat || k.cleared == pr.HaftaKat && sec < pr.HaftaSn {
		pr.HaftaKat, pr.HaftaSn = k.cleared, sec
		w.kuleSiraya(p, pr)
	}
	if len(items) > 0 {
		k.items = append(k.items, items...)
		w.giveOrDeliver(p, items, c.Ad)
		w.saveAsync(p) // hak ile ödül birlikte yazılsın
	}
	sifa := c.KatSifa + k.guc.d(gamedata.LutufPinar)/100
	p.HP = min(p.MaxHP, p.HP+int32(math.Round(float64(p.MaxHP)*sifa)))
	p.MP = min(p.dv.MaxMP, p.MP+int32(math.Round(float64(p.dv.MaxMP)*sifa)))
	p.hpDirty, p.stateDirty = true, true
	p.target = 0
	k.options = w.lutufDagit(k, w.rng)
	if len(k.options) == 0 { // bütün lütuflar alınmış
		k.phase, k.until = kuleAra, now.Add(time.Duration(c.AraSn)*time.Second)
		w.sendTowerState(k, now)
		return
	}
	k.phase, k.until = kuleSecim, now.Add(time.Duration(c.SecimSn)*time.Second)
	w.sendTowerState(k, now)
	w.sendTowerChoice(k, now)
}

// kuleYenildi: oyuncunun canı bitti (damagePlayer'dan). Kulede ölüm yoktur: çıkış biter.
func (w *World) kuleYenildi(p *Player, now time.Time) {
	k := p.event.kule
	p.HP = 1
	why := "Yenildin."
	if n := len(p.alinan); n > 0 {
		why = p.alinan[n-1].source + " seni yendi."
	}
	w.kuleBitir(k, why, now)
}

// kuleBitir: çıkış sona erdi; Gold verilir, sonuç ekranı gider, yaratıklar kalkar.
func (w *World) kuleBitir(k *kuleRun, neden string, now time.Time) {
	if k.phase == kuleBitti {
		return
	}
	p := k.p
	k.neden = neden
	k.phase, k.until = kuleBitti, now.Add(kuleSonSn*time.Second)
	k.options = nil
	for _, m := range k.mobs {
		if !m.Dead {
			w.zindanSil(m)
		}
	}
	gold := int64(math.Round(k.gold))
	p.gold += gold
	p.target = 0
	p.alinan = nil
	p.fx.remove(func(kind string) bool {
		return kind == gamedata.FxShield || gamedata.IsControl(kind) || kind == gamedata.FxSlow
	})
	syncFx(&p.Entity, &p.fx, now)
	k.guc = lutufGuc{}
	w.recalc(p)
	p.HP, p.MP = p.MaxHP, p.dv.MaxMP
	p.hpDirty, p.stateDirty = true, true
	res := &pb.TowerResult{Floor: int32(k.cleared), Seconds: int32(k.sure.Seconds()), Kills: int32(k.kills), Xp: k.xp, Gold: gold,
		NewBest: k.cleared > k.rekor, WeekRank: int32(w.kuleSirasi(p.char.ID)), Boons: k.stacks(), Reason: neden, LeftMs: kuleSonSn * 1000}
	for _, ic := range k.items {
		res.Items = append(res.Items, fmt.Sprintf("%s x%d", ic.Item, ic.Count))
	}
	for _, s := range w.data.Kule.GunlukSayfasi {
		if s.Kat > k.rekor && s.Kat <= k.cleared {
			res.Pages = append(res.Pages, &pb.TowerPage{Floor: int32(s.Kat), Text: s.Yazi})
		}
	}
	w.sendTowerState(k, now)
	if p.conn != nil {
		p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_TowerResult{TowerResult: res}})
	}
	w.saveAsync(p)
	if k.cleared > k.rekor && k.cleared >= 10 && k.cleared%gamedata.KuleKusakKat == 0 && !p.gm {
		w.announce(fmt.Sprintf("%s, %s'nde %d. kata ulaştı!", p.Name, w.data.Kule.Ad, k.cleared))
	}
	w.log.Info("kule bitti", "oyuncu", p.Name, "seviye", p.Level, "sinif", p.Class.String(), "kat", k.cleared, "sure", int(k.sure.Seconds()),
		"neden", neden, "xp", k.xp, "gold", gold, "lutuf", strings.Join(k.sira, ","))
}

// kuleCikar: oyuncuyu geldiği yere gönderir ve kuleyi kapatır.
func (w *World) kuleCikar(k *kuleRun) {
	p := k.p
	e := k.ev.joined[p.char.ID]
	delete(k.ev.joined, p.char.ID)
	if p.event == k.ev {
		p.event = nil
	}
	if p.conn != nil {
		p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_TowerState{TowerState: &pb.TowerState{}}})
	}
	if e != nil {
		w.sendBack(k.ev.cfg.Map, e)
	}
	w.recalc(p)
	w.kuleKapat(k)
}

func (w *World) kuleKapat(k *kuleRun) {
	if k.closed {
		return
	}
	k.closed = true
	w.clearRules(k.ev)
	for _, m := range k.mobs {
		w.zindanSil(m)
	}
	for id, m := range w.monsters { // önceki katların cesetleri
		if m.inst == k.inst {
			w.zindanSil(m)
			delete(w.monsters, id)
		}
	}
	if k.p.inst == k.inst {
		w.setInst(&k.p.Entity, 0)
	}
	w.grid.RemoveLayer(k.inst)
}

// kuleOnRemove: oyuncu oyundan çıkıyor; o ana kadarki kat sayılır, geldiği yerde kaydedilir.
func (w *World) kuleOnRemove(p *Player) {
	if k := w.kuleOf(p); k != nil {
		w.kuleBitir(k, "Bağlantın koptu.", time.Now())
		w.kuleCikar(k)
	}
}

// ---------------- Kayıt ve sıralama ----------------

func (w *World) kuleProgress(p *Player, now time.Time) *KuleProgress {
	if p.progress == nil {
		return &KuleProgress{}
	}
	if p.progress.Kule == nil {
		p.progress.Kule = &KuleProgress{}
	}
	pr := p.progress.Kule
	if day := w.gameDay(now); pr.Gun != day {
		pr.Gun, pr.GunKat = day, 0
	}
	if wk := PvPWeek(now); pr.Hafta != wk {
		pr.Hafta, pr.HaftaKat, pr.HaftaSn = wk, 0, 0
	}
	return pr
}

// kuleLaneti: haftanın laneti; hafta numarasına göre sırayla döner.
func (w *World) kuleLaneti(now time.Time) *gamedata.KuleLanet {
	c := w.data.Kule
	t, err := time.Parse("2006-01-02", PvPWeek(now))
	if err != nil {
		return &c.Lanetler[0]
	}
	return &c.Lanetler[int(t.Unix()/(7*24*3600))%len(c.Lanetler)]
}

func (w *World) loadKule(kv map[string][]byte) {
	if v := kv[worldKeyKule]; len(v) > 0 {
		_ = json.Unmarshal(v, &w.kuleHafta)
	}
}

func (w *World) kuleSiraya(p *Player, pr *KuleProgress) {
	if p.bot != nil {
		return
	}
	h := &w.kuleHafta
	w.kuleHaftaDegis(time.Now())
	e := kuleSira{ID: p.char.ID, Ad: p.Name, Sv: p.Level, Sinif: int32(p.Class), Irk: int32(p.Faction), Kat: pr.HaftaKat, Sn: pr.HaftaSn, GM: p.gm}
	h.Sira = append(slices.DeleteFunc(h.Sira, func(o kuleSira) bool { return o.ID == e.ID }), e)
	sort.SliceStable(h.Sira, func(i, j int) bool {
		if h.Sira[i].Kat != h.Sira[j].Kat {
			return h.Sira[i].Kat > h.Sira[j].Kat
		}
		return h.Sira[i].Sn < h.Sira[j].Sn
	})
	h.Sira = h.Sira[:min(len(h.Sira), kuleSiraEnCok)]
	h.kirli = true
}

// kuleSirasi: oyuncunun bu haftaki sırası (1'den; yoksa 0).
func (w *World) kuleSirasi(id int64) int {
	for i, e := range w.kuleHafta.Sira {
		if e.ID == id {
			return i + 1
		}
	}
	return 0
}

// updateKuleHafta (saniyede bir): hafta değiştiyse ödüller, değişen sıralamanın kaydı.
func (w *World) updateKuleHafta(now time.Time) {
	if w.data.Kule == nil {
		return
	}
	w.kuleHaftaDegis(now)
	h := &w.kuleHafta
	if len(h.Unvan) > 0 && !now.Before(h.Bitis) {
		old := h.Unvan
		h.Unvan, h.kirli = nil, true
		for id := range old {
			w.refreshTitle(id)
		}
	}
	if h.kirli && now.Sub(h.yazili) >= 10*time.Second {
		w.saver.Market(&store.MarketOp{WorldState: []store.WorldKV{w.kuleKV(now)}})
	}
}

func (w *World) kuleKV(now time.Time) store.WorldKV {
	h := &w.kuleHafta
	h.kirli, h.yazili = false, now
	v, _ := json.Marshal(h)
	return store.WorldKV{Key: worldKeyKule, Value: v}
}

// kuleHaftaDegis: hafta bittiyse ilk sıralara posta ile ödül ve birinciye unvan; sıralama sıfırlanır. Ödül ile yeni
// haftanın kaydı aynı veritabanı işleminde yazılır: sunucu o an kapansa da iki kez gitmez.
func (w *World) kuleHaftaDegis(now time.Time) {
	h := &w.kuleHafta
	wk := PvPWeek(now)
	if h.Hafta == wk {
		return
	}
	c := w.data.Kule
	eski := h.Unvan
	op := &store.MarketOp{}
	if h.Hafta != "" {
		h.Gecen, h.Unvan = nil, nil
		sira := 0
		for _, e := range h.Sira {
			if len(h.Gecen) < 3 {
				h.Gecen = append(h.Gecen, e)
			}
			if e.GM || e.Kat < c.Haftalik.EnAzKat || sira >= len(c.Haftalik.Items) {
				continue
			}
			var items []store.MailItem
			for _, ic := range c.Haftalik.Items[sira] {
				items = append(items, store.MailItem{ID: ic.Item, Count: ic.Count})
			}
			sira++
			w.systemMailItems(op, e.ID, "Kâhya Theodora", c.Ad, fmt.Sprintf("Geçen hafta %s'nde %d. kata çıktın ve sıralamada %d. oldun. Ödülün ekte.",
				c.Ad, e.Kat, sira), 0, items, now)
			if sira == 1 && c.Haftalik.Unvan != "" {
				h.Unvan = map[int64]string{e.ID: c.Haftalik.Unvan}
				h.Bitis = now.Add(7 * 24 * time.Hour)
			}
		}
		w.log.Info("kulenin haftası bitti", "hafta", h.Hafta, "oyuncu", len(h.Sira), "odul", sira)
	}
	h.Hafta, h.Sira = wk, nil
	op.WorldState = append(op.WorldState, w.kuleKV(now))
	w.saver.Market(op)
	for id := range eski {
		w.refreshTitle(id)
	}
	for id := range h.Unvan {
		w.refreshTitle(id)
	}
}

// ---------------- Mesajlar ----------------

func (w *World) kuleDuyur(k *kuleRun, text string, seconds int32) {
	if k.p.conn != nil {
		k.p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_EventNotice{EventNotice: &pb.EventNotice{Text: text, Seconds: seconds}}})
	}
}

func (k *kuleRun) stacks() []*pb.TowerStack {
	var out []*pb.TowerStack
	for _, kod := range k.sira {
		out = append(out, &pb.TowerStack{Id: kod, Count: int32(k.boons[kod])})
	}
	return out
}

func (w *World) sendTowerState(k *kuleRun, now time.Time) {
	k.bildir = now
	if k.p.conn == nil {
		return
	}
	kusak, bekci := w.data.Kule.Kusak(max(1, k.floor))
	if k.phase == kuleAra {
		kusak, bekci = w.data.Kule.Kusak(k.floor + 1)
	}
	st := &pb.TowerState{Active: true, Phase: int32(k.phase), Floor: int32(k.floor), LeftMs: int32(max(0, k.until.Sub(now).Milliseconds())),
		Total: int32(len(k.mobs)), Boss: bekci, Belt: kusak.Ad, Sky: kusak.Gok, Boons: k.stacks(), Curse: k.lanet.Ad, CurseText: k.lanet.Aciklama,
		BestFloor: int32(k.rekor)}
	for _, m := range k.mobs {
		if !m.Dead {
			st.Alive++
		}
	}
	if k.boss != nil && !k.boss.Dead {
		st.BossEntity = k.boss.ID
	}
	k.p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_TowerState{TowerState: st}})
}

func (w *World) sendTowerChoice(k *kuleRun, now time.Time) {
	if k.p.conn == nil {
		return
	}
	k.p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_TowerChoice{TowerChoice: &pb.TowerChoice{Floor: int32(k.cleared), Options: k.options,
		LeftMs: int32(max(0, k.until.Sub(now).Milliseconds())), Rerolls: int32(k.hak)}}})
}

// kuleInit: yeniden bağlanan oyuncuya göstergeyi ve bekleyen seçimi yollar.
func (w *World) kuleInit(p *Player, now time.Time) {
	if k := w.kuleOf(p); k != nil {
		w.sendTowerState(k, now)
		if k.phase == kuleSecim {
			w.sendTowerChoice(k, now)
		}
	}
}

func (w *World) sendTowerInfo(p *Player) {
	c := w.data.Kule
	if p.conn == nil || c == nil {
		return
	}
	now := time.Now()
	w.kuleHaftaDegis(now)
	pr := w.kuleProgress(p, now)
	l := w.kuleLaneti(now)
	hafta, _ := time.ParseInLocation("2006-01-02", PvPWeek(now), istanbul)
	info := &pb.TowerInfo{Inside: w.kuleOf(p) != nil, BestFloor: int32(pr.EnIyi), TodayFloor: int32(pr.GunKat), WeekFloor: int32(pr.HaftaKat),
		WeekSeconds: int32(pr.HaftaSn), WeekRank: int32(w.kuleSirasi(p.char.ID)), Curse: l.Ad, CurseText: l.Aciklama,
		WeekEndsMs: hafta.AddDate(0, 0, 7).UnixMilli(), PageCount: int32(len(c.GunlukSayfasi))}
	if !info.Inside {
		info.Blocked = w.kuleEngel(p, now)
	}
	satir := func(i int, e kuleSira) *pb.TowerRank {
		return &pb.TowerRank{Rank: int32(i + 1), Name: e.Ad, Level: e.Sv, Class: pb.CharacterClass(e.Sinif), Faction: pb.Faction(e.Irk), Floor: int32(e.Kat),
			Seconds: int32(e.Sn), Me: e.ID == p.char.ID}
	}
	for i, e := range w.kuleHafta.Sira {
		if i < c.Haftalik.Gosterilen || e.ID == p.char.ID {
			info.Ranking = append(info.Ranking, satir(i, e))
		}
	}
	for i, e := range w.kuleHafta.Gecen {
		info.LastWeek = append(info.LastWeek, satir(i, e))
	}
	for _, s := range c.GunlukSayfasi {
		if s.Kat <= pr.EnIyi {
			info.Pages = append(info.Pages, &pb.TowerPage{Floor: int32(s.Kat), Text: s.Yazi})
		}
	}
	p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_TowerInfo{TowerInfo: info}})
}

// towerDefMsg: kulenin değişmeyen bilgisi (GameData). Gold ödülleri oyuncunun seviyesine göre yazılır.
func (w *World) towerDefMsg(p *Player) *pb.TowerDef {
	c := w.data.Kule
	if c == nil {
		return nil
	}
	odul := func(list []gamedata.ItemCount) []string {
		var out []string
		for _, ic := range list {
			out = append(out, fmt.Sprintf("%s x%d", ic.Item, ic.Count))
		}
		return out
	}
	d := &pb.TowerDef{MapId: c.Map.ID, Name: c.Ad, Description: strings.TrimSpace(c.Aciklama), MinLevel: c.MinSeviye, Radius: c.Yaricap,
		WeeklyMinFloor: int32(c.Haftalik.EnAzKat), WeeklyTitle: c.Haftalik.Unvan, FloorSeconds: int32(c.KatSn), BossSeconds: int32(c.BekciSn)}
	for _, l := range c.Lutuflar {
		d.Boons = append(d.Boons, &pb.TowerBoon{Id: l.Kod, Name: l.Ad, Description: l.Aciklama, Kind: l.Tur, Value: float32(l.Deger), Max: int32(l.EnCok),
			Rarity: int32(l.Seviye), Family: l.Aile})
	}
	for _, s := range c.Kusaklar {
		d.Belts = append(d.Belts, &pb.TowerBelt{Name: s.Ad, Sky: s.Gok, BossId: s.Bekci, Monsters: s.Canavarlar})
	}
	for _, o := range c.Gunluk {
		d.Daily = append(d.Daily, &pb.TowerPrize{Floor: int32(o.Kat), Items: odul(o.Items)})
	}
	for _, o := range c.Ilk {
		d.First = append(d.First, &pb.TowerPrize{Floor: int32(o.Kat), Items: odul(o.Items), Gold: seviyeGold(o.SeviyeGold, p.Level)})
	}
	for i, o := range c.Haftalik.Items {
		d.Weekly = append(d.Weekly, &pb.TowerPrize{Floor: int32(i + 1), Items: odul(o)})
	}
	return d
}

// kuleListEntry: Etkinlikler penceresindeki satır (saati yok, her an girilir).
func (w *World) kuleListEntry(p *Player, now time.Time) *pb.EventListEntry {
	c := w.data.Kule
	if c == nil {
		return nil
	}
	e := &pb.EventListEntry{Id: kuleEventID, Name: c.Ad, Description: strings.TrimSpace(c.Aciklama), MapName: "Tek kişilik", MinLevel: c.MinSeviye,
		Days: "Haftalık sıralama"}
	if n := w.kuleProgress(p, now).EnIyi; n > 0 {
		e.Days = fmt.Sprintf("Rekorun %d. kat", n)
	}
	if w.kuleOf(p) != nil {
		e.Joined, e.Running, e.Info = true, true, "Şu an içindesin"
	}
	return e
}

// gmKule (/kule [kat]): denemek için açık katı temizler ya da verilen kata atlar.
func (w *World) gmKule(p *Player, args []string) {
	k := w.kuleOf(p)
	if k == nil || k.phase == kuleBitti {
		w.sendSystem(p, "Önce kuleye gir (Etkinlikler → Nöbet Kulesi).")
		return
	}
	now := time.Now()
	n := 0
	if len(args) > 0 {
		fmt.Sscan(args[0], &n)
	}
	if n > 0 {
		for _, m := range k.mobs {
			if !m.Dead {
				w.zindanSil(m)
			}
		}
		k.floor, k.options = n-1, nil
		w.kuleKat(k, now)
		return
	}
	for _, m := range slices.Clone(k.mobs) {
		if !m.Dead {
			w.damageMonster(m, p, m.HP, now)
		}
	}
}
