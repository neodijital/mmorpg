package game

import (
	"slices"
	"testing"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// kuleGir: oyuncuyu kuleye sokar ve ilk katı başlatır.
func kuleGir(t *testing.T, w *World, p *Player) (*kuleRun, time.Time) {
	t.Helper()
	w.handleTowerEnter(p)
	k := w.kuleOf(p)
	if k == nil || p.inst != k.inst {
		t.Fatal("kuleye girmeli")
	}
	p.loadingUntil = time.Time{}
	now := time.Now().Add(time.Duration(w.data.Kule.HazirlikSn+1) * time.Second)
	k.son = now
	w.updateKuleler(now)
	if k.phase != kuleDovus || k.floor != 1 || len(k.mobs) == 0 {
		t.Fatalf("ilk kat başlamalı: evre %d kat %d", k.phase, k.floor)
	}
	return k, now
}

func kuleTemizle(w *World, k *kuleRun, now time.Time) {
	for _, m := range slices.Clone(k.mobs) {
		if !m.Dead {
			w.damageMonster(m, k.p, m.HP, now)
		}
	}
	w.updateKuleler(now)
}

func TestKuleAkisi(t *testing.T) {
	w := testWorld()
	c := w.data.Kule
	p := zindanPlayer(t, w, 1, "Nobetci", 30)
	low := zindanPlayer(t, w, 2, "Cirak", c.MinSeviye-1)
	w.handleTowerEnter(low)
	if w.kuleOf(low) != nil {
		t.Fatal("düşük seviye girmemeli")
	}
	x0, z0, gold0, dayak := p.X, p.Z, p.gold, p.inv.EquipWear
	k, now := kuleGir(t, w, p)
	for _, m := range k.mobs {
		if m.Level != 30 || m.inst != k.inst || !w.walkable(m.X, m.Z) {
			t.Fatalf("yaratık oyuncunun seviyesinde ve kulenin içinde olmalı: %+v", m.Entity)
		}
	}
	ex, ez := c.Map.Entry()
	if w.walkable(ex+c.Yaricap+2, ez) || !w.walkable(ex+c.Yaricap-3, ez) {
		t.Error("yürünen yer kulenin dairesi olmalı")
	}
	kesim := len(w.beasts(p))
	kuleTemizle(w, k, now)
	if k.phase != kuleSecim || k.cleared != 1 || len(k.options) != 3 || k.xp == 0 {
		t.Fatalf("kat temizlenince lütuf seçilmeli: %+v", k)
	}
	if len(w.beasts(p)) != kesim || len(w.chests) != 0 {
		t.Error("kule yaratığı deftere yazılmaz, sandık düşürmez")
	}
	old := slices.Clone(k.options)
	w.handleTowerChoose(p, &pb.TowerChooseRequest{Reroll: true})
	if k.hak != c.Yenileme-1 || len(k.options) != 3 {
		t.Errorf("yenileme: hak %d, seçenek %v → %v", k.hak, old, k.options)
	}
	w.handleTowerChoose(p, &pb.TowerChooseRequest{Id: "yok"})
	if k.phase != kuleSecim {
		t.Fatal("sunulmayan lütuf alınmamalı")
	}
	w.handleTowerChoose(p, &pb.TowerChooseRequest{Id: k.options[0]})
	if k.phase != kuleAra || len(k.sira) != 1 {
		t.Fatal("seçince ara başlamalı")
	}
	// Beşinci katta bekçi; seçim süresi dolunca sunucu seçer.
	for k.floor < 5 {
		now = now.Add(time.Duration(c.SecimSn+c.AraSn+1) * time.Second)
		w.updateKuleler(now)
		if k.phase == kuleAra {
			now = now.Add(time.Duration(c.AraSn+1) * time.Second)
			w.updateKuleler(now)
		}
		if k.phase != kuleDovus {
			t.Fatalf("kat başlamalı: evre %d", k.phase)
		}
		if (k.boss != nil) != (k.floor == 5) {
			t.Fatalf("%d. katta bekçi: %v", k.floor, k.boss != nil)
		}
		if k.floor < 5 {
			kuleTemizle(w, k, now)
		}
	}
	kuleTemizle(w, k, now)
	for _, kod := range k.options {
		if c.LutufByKod[kod].Seviye == 0 {
			t.Errorf("bekçiden sonra sıradan lütuf çıkmamalı: %s", kod)
		}
	}
	bronz := func() (n int) {
		for _, s := range p.inv.Slots {
			if s.ID == "bronz_kutu" {
				n += s.Count
			}
		}
		return
	}
	if bronz() != 1 || p.progress.Kule.EnIyi != 5 || p.progress.Kule.GunKat != 5 {
		t.Fatalf("5. katın günlük sandığı: %d, kayıt %+v", bronz(), p.progress.Kule)
	}
	// Yenilgi: ölüm yok, ceza yok, Gold gelir, can dolar.
	now = now.Add(time.Duration(c.SecimSn+1) * time.Second)
	w.updateKuleler(now)
	now = now.Add(time.Duration(c.AraSn+1) * time.Second)
	w.updateKuleler(now)
	exp := p.exp
	w.damagePlayer(p, 1<<30, now)
	if k.phase == kuleDovus {
		// Lütuflar rastgele: Son Nefes çıktıysa ilk ölümcül vuruşu o tüketir.
		w.damagePlayer(p, 1<<30, now)
	}
	if p.Dead || k.phase != kuleBitti || p.HP != p.MaxHP || p.exp != exp || p.gold <= gold0 || p.inv.EquipWear != dayak {
		t.Fatalf("yenilgi cezasız bitmeli: ölü %v evre %d can %d/%d", p.Dead, k.phase, p.HP, p.MaxHP)
	}
	w.handleTowerLeave(p)
	if p.event != nil || p.inst != 0 || !within(p.X, p.Z, x0, z0, 8) || !k.closed {
		t.Fatalf("geldiği yere dönmeli: (%.0f, %.0f) inst %d", p.X, p.Z, p.inst)
	}
	w.updateKuleler(now)
	for _, m := range w.monsters {
		if m.inst == k.inst {
			t.Fatal("kule kapanınca yaratık kalmamalı")
		}
	}
	// Aynı gün ikinci çıkış: 5. kat sandığı yeniden gelmez.
	p.lastCombat = time.Time{}
	p.loadingUntil = time.Time{}
	k, now = kuleGir(t, w, p)
	w.gmKule(p, []string{"5"})
	kuleTemizle(w, k, now)
	if k.cleared != 5 || bronz() != 1 {
		t.Errorf("günlük sandık günde bir kez: %d", bronz())
	}
	if r := w.kuleHafta.Sira; len(r) != 1 || r[0].Kat != 5 || w.kuleSirasi(p.char.ID) != 1 {
		t.Errorf("haftalık sıralama: %+v", r)
	}
	w.removePlayer(p, "test")
	if len(p.char.Progress) == 0 || p.char.MapID == c.Map.ID {
		t.Error("kuleden çıkan geldiği haritada kaydedilmeli")
	}
}

func TestKuleYeniden(t *testing.T) {
	w := testWorld()
	p := zindanPlayer(t, w, 1, "Nobetci", 30)
	x0, z0 := p.X, p.Z
	k, now := kuleGir(t, w, p)
	kuleTemizle(w, k, now)
	w.handleTowerLeave(p) // sonuç ekranı
	w.handleTowerEnter(p) // yeniden çık
	k2 := w.kuleOf(p)
	if k2 == nil || k2 == k || k2.inst != p.inst || k2.phase != kuleHazirlik || len(k2.boons) != 0 || k2.rekor != 1 {
		t.Fatalf("aynı yerde baştan başlamalı: %+v", k2)
	}
	now = time.Now().Add(time.Duration(w.data.Kule.HazirlikSn+1) * time.Second)
	k2.son = now
	w.updateKuleler(now)
	if len(w.kuleler) != 1 || k2.phase != kuleDovus || len(k2.mobs) == 0 || !w.walkable(k2.mobs[0].X, k2.mobs[0].Z) {
		t.Fatalf("ikinci çıkış sürmeli: %d kule, evre %d", len(w.kuleler), k2.phase)
	}
	kuleTemizle(w, k2, now)
	if k2.cleared != 1 {
		t.Fatal("ikinci çıkışta kat temizlenmeli")
	}
	w.handleTowerLeave(p)
	w.handleTowerLeave(p)
	if w.kuleOf(p) != nil || p.inst != 0 || dist2(p.X, p.Z, x0, z0) > 25 {
		t.Error("geldiği yere dönmeli")
	}
}

func TestKuleKopma(t *testing.T) {
	w := testWorld()
	p := zindanPlayer(t, w, 1, "Kopan", 30)
	k, now := kuleGir(t, w, p)
	conn := p.conn
	p.conn, p.linkdeadAt = nil, now
	w.uyariKoy(k.mobs[0], p, &kuleYagmuru, now)
	for range w.data.Kule.KopmaSn - 5 {
		now = now.Add(time.Second)
		w.updateKuleler(now)
	}
	w.updateUyarilar(now)
	if len(w.uyarilar) != 0 {
		t.Error("kopan oyuncunun altındaki alan kalkmalı")
	}
	x := k.mobs[0].X
	w.updateMonster(k.mobs[0], now, 0.1)
	if k.phase != kuleDovus || k.mobs[0].X != x {
		t.Fatal("bağlantı kopunca kule beklemeli")
	}
	son := k.until
	for range 60 { // hak bitti: süre artık işler
		now = now.Add(time.Second)
		w.updateKuleler(now)
	}
	if ek := k.until.Sub(son); ek > 6*time.Second || k.durdu(now) {
		t.Fatalf("bekleme hakkı bitince kule sürmeli: %v uzadı", ek)
	}
	p.conn, p.linkdeadAt = conn, time.Time{}
	now = now.Add(time.Duration(w.data.Kule.KatSn+1) * time.Second)
	w.updateKuleler(now)
	if k.phase != kuleBitti {
		t.Fatal("süre dolunca çıkış bitmeli")
	}
}

// TestKuleGeceYarisi: gece yarısını geçen çıkış başladığı günün sandıklarını verir, yeni günün hakkına dokunmaz; bugün
// geçilmiş katlar az kazandırır.
func TestKuleGeceYarisi(t *testing.T) {
	w := testWorld()
	p := zindanPlayer(t, w, 1, "Gececi", 30)
	k, now := kuleGir(t, w, p)
	c := w.data.Kule
	k.cleared, k.floor, k.gunKat = c.Gunluk[0].Kat-1, c.Gunluk[0].Kat, c.Gunluk[0].Kat-1
	w.kuleProgress(p, now).GunKat = k.gunKat
	now = now.Add(24 * time.Hour)
	k.son = now
	w.kuleTemizlendi(k, now)
	if pr := w.kuleProgress(p, now); len(k.items) == 0 || pr.GunKat != 0 {
		t.Fatalf("sandık verilmeli (%v), yeni gün sıfırdan başlamalı (%d)", k.items, pr.GunKat)
	}
	xp := func(gunKat int) (s float64) {
		k.floor, k.gunKat = 0, gunKat
		w.kuleKat(k, now)
		for _, m := range k.mobs {
			s += float64(m.xp)
		}
		return s
	}
	if a, b := xp(0), xp(5); b/a < c.TekrarPay-0.02 || b/a > c.TekrarPay+0.02 {
		t.Errorf("geçilmiş kat %v, yeni kat %v XP", b, a)
	}
}

func TestKuleHaftasi(t *testing.T) {
	w := testWorld()
	c := w.data.Kule
	now := time.Now()
	w.kuleHaftaDegis(now)
	w.kuleHafta.Sira = []kuleSira{{ID: 90, Ad: "Yonetici", Kat: 60, GM: true}, {ID: 91, Ad: "Bir", Kat: 30}, {ID: 92, Ad: "Iki", Kat: 20}, {ID: 93, Ad: "Az", Kat: 3}}
	w.kuleHaftaDegis(now.AddDate(0, 0, 7))
	h := &w.kuleHafta
	if len(h.Sira) != 0 || len(h.Gecen) != 3 || h.Unvan[91] != c.Haftalik.Unvan || w.playerTitle(91, now) != c.Haftalik.Unvan {
		t.Fatalf("hafta: %+v", h)
	}
	if len(w.mail[90]) != 0 || len(w.mail[91]) != 1 || len(w.mail[92]) != 1 || len(w.mail[93]) != 0 {
		t.Fatal("ödül postası yalnız sıraya giren ve GM olmayanlara gitmeli")
	}
	kv := w.kuleKV(now)
	w2 := testWorld()
	w2.loadKule(map[string][]byte{kv.Key: kv.Value})
	if w2.kuleHafta.Unvan[91] == "" || w2.kuleHafta.Hafta != h.Hafta {
		t.Error("haftanın kaydı geri okunmalı")
	}
}

func lutuflu(t *testing.T, kodlar ...string) (*World, *Player, *kuleRun, time.Time) {
	w := testWorld()
	p := zindanPlayer(t, w, 1, "Lutuf", 30)
	k, now := kuleGir(t, w, p)
	for _, kod := range kodlar {
		w.lutufAl(k, kod)
	}
	return w, p, k, now
}

func TestLutuflar(t *testing.T) {
	w, p, k, now := lutuflu(t, "keskin", "keskin", "infaz", "kabuk", "carklar", "ruzgar")
	m := k.mobs[0]
	if got := p.ozelHasar(foe{m: m}, 1000); got != 1360 {
		t.Errorf("Keskin Çelik ×2: %d", got)
	}
	m.HP = m.MaxHP / 5
	if got := p.ozelHasar(foe{m: m}, 1000); got != 1860 {
		t.Errorf("Son Söz: %d", got)
	}
	if got := p.ozelKoruma(1000); got != 920 {
		t.Errorf("Ağaç Kabuğu: %d", got)
	}
	if p.lutufBekleme() != 0.88 || p.lutufHiz() != 1.12 {
		t.Errorf("bekleme %.2f hız %.2f", p.lutufBekleme(), p.lutufHiz())
	}
	can := p.MaxHP
	w.lutufAl(k, "govde")
	if got := float64(p.MaxHP) / float64(can); got < 1.17 || got > 1.19 {
		t.Errorf("Meşe Gövdesi: %.3f", got)
	}
	govdeli := p.MaxHP
	w.lutufAl(k, "cam")
	if p.MaxHP >= govdeli {
		t.Errorf("Cam Kılıç canı azaltmalı: %d", p.MaxHP)
	}
	// Son Nefes: bir kez.
	w.lutufAl(k, "son_nefes")
	w.damagePlayer(p, 1<<30, now)
	if k.phase != kuleDovus || p.HP != p.MaxHP/2 {
		t.Fatalf("Son Nefes: evre %d can %d/%d", k.phase, p.HP, p.MaxHP)
	}
	w.damagePlayer(p, 1<<30, now)
	if k.phase != kuleBitti || p.MaxHP != can || p.lutufHiz() != 1 {
		t.Fatalf("çıkış bitince lütuflar kalkmalı: can %d/%d", p.MaxHP, can)
	}

	// Kor Çekirdeği: yan yana yaratıklar zincirleme patlar.
	w, p, k, now = lutuflu(t, "patlama", "patlama", "patlama")
	p.dv.Attack = 1 << 20
	for _, m := range k.mobs {
		m.X, m.Z = k.mobs[0].X, k.mobs[0].Z
	}
	w.ozelVurus(p, k.mobs[0], k.mobs[0].HP, now)
	if !allDead(k.mobs) {
		t.Error("patlama yanındakileri öldürmeli")
	}

	// Zincir Yıldırım: her 4. vuruş sıçrar. Diken: vuran geri yer.
	w, p, k, now = lutuflu(t, "zincir", "diken")
	for _, m := range k.mobs {
		m.X, m.Z = k.mobs[0].X, k.mobs[0].Z
	}
	for range 4 {
		w.ozelVurus(p, k.mobs[0], 10, now)
	}
	if k.mobs[1].HP == k.mobs[1].MaxHP {
		t.Error("yıldırım sıçramalı")
	}
	hp := k.mobs[2].HP
	w.lutufDiken(p, k.mobs[2], 100, now)
	// %120 geri döner, hasar ±%10 oynar.
	if d := hp - k.mobs[2].HP; d < 107 || d > 133 {
		t.Errorf("Dikenli Dal: %d", d)
	}

	// Seçenekler: en çok alınmış lütuf bir daha çıkmaz.
	w, _, k, _ = lutuflu(t, "son_nefes")
	k.cleared = 5
	for range 300 {
		o := w.lutufDagit(k, w.rng)
		if len(o) != 3 || slices.Contains(o, "son_nefes") || o[0] == o[1] || o[1] == o[2] || o[0] == o[2] {
			t.Fatalf("seçenekler: %v", o)
		}
	}
}

func TestBuyukSaldiri(t *testing.T) {
	w := testWorld()
	p := zindanPlayer(t, w, 1, "Kacan", 20)
	x, z := p.X, p.Z
	ev := &eventRun{cfg: &gamedata.Event{Kod: "deneme", Tur: "dalga", Map: w.data.MapAt(x, z)}, joined: map[int64]*eventEntry{}, score: map[int64]int64{}}
	def := w.data.Monsters["haydut_reisi"]
	kur := func() (*Monster, time.Time) {
		w.uyarilar = nil
		now := time.Now()
		m := w.newEventMonster(ev, def, x, z, 1, 0)
		w.respawnMonster(m, now)
		m.X, m.Z, m.homeX, m.homeZ = x+2, z, x+2, z
		w.grid.Moved(&m.Entity)
		p.X, p.Z, p.HP = x, z, p.MaxHP
		p.MaxHP, p.HP = 1<<20, 1<<20
		w.grid.Moved(&p.Entity)
		m.state, m.target = mChase, p.ID
		m.nextAttack = now.Add(time.Hour) // yalnız büyük saldırı ölçülsün
		m.buyuk.at = now
		if !w.buyukSaldiri(m, p, now) || len(w.uyarilar) != 1 {
			t.Fatal("büyük saldırı başlamalı")
		}
		return m, now
	}
	s := def.Saldirilar.Liste[0]
	m, now := kur()
	if !w.buyukSaldiri(m, p, now.Add(sn(s.Hazirlik)/2)) {
		t.Error("hazırlanırken durmalı")
	}
	w.updateUyarilar(now.Add(sn(s.Hazirlik) / 2))
	if p.HP != p.MaxHP {
		t.Fatal("alan dolmadan vurmamalı")
	}
	w.updateUyarilar(now.Add(sn(s.Hazirlik)))
	if p.HP == p.MaxHP || len(w.uyarilar) != 0 {
		t.Fatal("alanda kalan vurulmalı")
	}
	kacis := p.progress.basarim().Sayac[gamedata.OlcuKacis]
	_, now = kur()
	w.updateUyarilar(now.Add(100 * time.Millisecond))
	p.X = x - 12
	w.grid.Moved(&p.Entity)
	w.updateUyarilar(now.Add(sn(s.Hazirlik)))
	if p.HP != p.MaxHP || p.progress.basarim().Sayac[gamedata.OlcuKacis] != kacis+1 {
		t.Fatal("kaçan vurulmamalı ve sayılmalı")
	}
	m, now = kur()
	w.applyEffect(p, &m.Entity, &m.fx, gamedata.SkillEffect{Tur: gamedata.FxStun, Sure: 1}, now)
	p.pendingCancels = nil
	w.updateUyarilar(now.Add(200 * time.Millisecond))
	if len(w.uyarilar) != 0 || len(p.pendingCancels) != 1 || m.buyuk.s != nil {
		t.Fatal("sersemletme hazırlığı kesmeli")
	}
	// Botlar her şekilden kaçabilmeli.
	for _, mk := range w.data.Monsters {
		if mk.Saldirilar == nil {
			continue
		}
		for i := range mk.Saldirilar.Liste {
			s := &mk.Saldirilar.Liste[i]
			for _, d := range [][2]float32{{0, 1}, {2, 3}, {-1, 6}, {4, -2}} {
				u := &uyari{m: m, s: s, x: x, z: z, basla: now.Add(-time.Second)}
				p.X, p.Z = x+d[0], z+d[1]
				w.uyarilar = []*uyari{u}
				if ex, ez, ok := w.kacis(p, now); ok && u.icerir(ex, ez, 0) {
					t.Errorf("%s: %s: (%v) kaçış noktası (%.1f, %.1f) hâlâ içeride", mk.Kod, s.Ad, d, ex-x, ez-z)
				}
			}
		}
	}
}

func TestHaftalikHedefler(t *testing.T) {
	w := testWorld()
	p := zindanPlayer(t, w, 1, "Hedefci", 30)
	d := w.data.Hedef
	for i := range d.Hedefler {
		o := &d.Hedefler[i]
		w.handleHedefAl(p, &pb.WeeklyGoalClaimRequest{Id: o.Kod})
		w.hedefSay(p, o.Olcu, o.Adet-1)
		w.hedefSay(p, o.Olcu, 5)
		if h := p.progress.Hedef; h.Sayi[o.Kod] != o.Adet || slices.Contains(h.Alinan, o.Kod) {
			t.Fatalf("%s: %+v", o.Kod, h)
		}
	}
	gold := p.gold
	w.handleHedefAl(p, &pb.WeeklyGoalClaimRequest{})
	if p.progress.Hedef.Buyuk {
		t.Fatal("büyük ödül hedefler alınmadan verilmemeli")
	}
	for range 2 {
		for _, o := range d.Hedefler {
			w.handleHedefAl(p, &pb.WeeklyGoalClaimRequest{Id: o.Kod})
		}
	}
	w.handleHedefAl(p, &pb.WeeklyGoalClaimRequest{})
	w.handleHedefAl(p, &pb.WeeklyGoalClaimRequest{})
	n := 0
	for _, s := range p.inv.Slots {
		if s.ID == d.Items[0].Item {
			n += s.Count
		}
	}
	if !p.progress.Hedef.Buyuk || n != d.Items[0].Count || p.gold <= gold {
		t.Fatalf("ödüller bir kez: kutu %d, Gold +%d", n, p.gold-gold)
	}
	if h := w.hedefProgress(p, time.Now().AddDate(0, 0, 7)); h.Buyuk || len(h.Sayi) != 0 {
		t.Error("yeni hafta sıfırdan başlamalı")
	}
}

func TestDinlenme(t *testing.T) {
	w := testWorld()
	p := zindanPlayer(t, w, 1, "Uykucu", 30)
	g := w.data.Genel.Dinlenme
	now := time.Now()
	need := float64(w.data.XPNeeded(30))
	kur := func(saat float64) int64 {
		p.progress.Dinlenme, p.progress.Cikis = 0, now.Add(-time.Duration(saat*float64(time.Hour))).Unix()
		w.dinlen(p, now)
		return p.progress.Dinlenme
	}
	if kur(0.2) != 0 {
		t.Error("kısa ayrılık sayılmaz")
	}
	if got := kur(8); got < int64(need*g.SaatOrani*7.9) || got > int64(need*g.SaatOrani*8.1) {
		t.Errorf("8 saat: %d", got)
	}
	if got := kur(1000); got != int64(need*g.EnCok) {
		t.Errorf("tavan: %d", got)
	}
	p.progress.Dinlenme = 150
	if a, b, c := w.xpWithBonus(p, 100, now), w.xpWithBonus(p, 100, now), w.xpWithBonus(p, 100, now); a != 200 || b != 150 || c != 100 {
		t.Errorf("pay bitene dek ek XP: %d %d %d", a, b, c)
	}
	p.progress.Cikis = 0 // eski kayıt
	w.dinlen(p, now)
	if p.progress.Dinlenme != 0 {
		t.Error("eski kayıtta pay birikmez")
	}
}
