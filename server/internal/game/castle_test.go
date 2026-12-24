package game

import (
	"fmt"
	"math"
	"testing"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
	"mmo/internal/store"
)

// castleTestClan: n üyeli, kaleye girebilecek seviyede ve kıdemde klan. İlk üye liderdir; hepsi çevrimiçi.
func castleTestClan(t *testing.T, w *World, first int64, name string, n int, faction int16) (*Clan, []*Player) {
	t.Helper()
	k := &w.castleEvent().cfg.Kale
	old := time.Now().Add(-30 * 24 * time.Hour)
	c := &Clan{id: first, name: name, faction: pb.Faction(faction), members: map[int64]*clanMember{}, xp: 10_000_000}
	var ps []*Player
	for i := range n {
		id := first + int64(i)
		p := pvpPlayer(t, w, id, fmt.Sprintf("%s%d", name, i), faction, 60, 300, 300)
		p.clientVer = castleMinClient
		p.gold = 5_000_000
		role := pb.ClanRole_CLAN_MEMBER
		if i == 0 {
			role = pb.ClanRole_CLAN_LEADER
		}
		c.members[id] = &clanMember{charID: id, name: p.Name, class: p.Class, level: 60, role: role, joined: old}
		w.clanByChar[id] = c
		ps = append(ps, p)
	}
	w.clans[c.id] = c
	if lv := w.clanLevel(c).Seviye; lv < k.KlanSeviye {
		t.Fatalf("deneme klanı %d. seviye", lv)
	}
	return c, ps
}

// castleSoon: savaşı d sonraya kurar.
func castleSoon(ev *eventRun, d time.Duration) time.Time {
	now := time.Now()
	ev.next = now.Add(d)
	return now
}

func goldMail(w *World, id int64) int64 {
	var g int64
	for _, m := range w.mail[id] {
		g += m.Gold
	}
	return g
}

func TestCastleRegisterAndRefund(t *testing.T) {
	w, ev := castleWorld(t)
	k := &ev.cfg.Kale
	now := castleSoon(ev, 24*time.Hour)
	var clans []*Clan
	var leads []*Player
	for i := range 5 {
		c, ps := castleTestClan(t, w, int64(100*(i+1)), fmt.Sprintf("Klan%c", 'A'+i), k.EnAzUye, int16(1+i%2))
		clans, leads = append(clans, c), append(leads, ps[0])
		// Son klan en zayıf: PvP puanı yok.
		if i < 4 {
			w.pvpRank[ps[1].char.ID] = &pvpRankEntry{points: int64(100 * (i + 1))}
		}
		if i == 0 { // sıradan üye kaydettiremez
			w.handleCastleRegister(ps[1])
			if w.castle.entry(c.id) != nil {
				t.Fatal("üye klanı kaydettirememeli")
			}
		}
		w.handleCastleRegister(ps[0])
		w.handleCastleRegister(ps[0]) // ikinci basış ücret almaz
		if w.castle.entry(c.id) == nil || ps[0].gold != 5_000_000-k.KayitUcreti {
			t.Fatalf("%s: kayıt ya da ücret yanlış (Gold %d)", c.name, ps[0].gold)
		}
	}
	small, sp := castleTestClan(t, w, 900, "Az", k.EnAzUye-1, 1)
	w.handleCastleRegister(sp[0])
	if w.castle.entry(small.id) != nil || sp[0].gold != 5_000_000 {
		t.Fatal("üyesi az klan kaydolmamalı")
	}
	poor := clans[4]
	castleSoon(ev, k.Dk(k.KayitKapanisDk)-time.Second)
	w.updateCastle(ev, now)
	if !w.castle.Kesin || len(w.castle.Kayitli) != k.EnFazlaRakip {
		t.Fatalf("kayıt kapanınca en çok %d rakip kalmalı: %d", k.EnFazlaRakip, len(w.castle.Kayitli))
	}
	if w.castle.entry(poor.id) != nil || goldMail(w, leads[4].char.ID) != k.KayitUcreti {
		t.Fatal("en düşük puanlı klan elenmeli ve ücretini geri almalı")
	}
	if goldMail(w, leads[3].char.ID) != 0 {
		t.Fatal("savaşa giren klana iade olmaz")
	}
	if n := len(w.castle.entry(clans[3].id).Asil); n != k.EnAzUye {
		t.Fatalf("kadro kendiliğinden dolmalı: %d", n)
	}
	w.handleCastleRegister(sp[0])
	if w.castle.entry(small.id) != nil {
		t.Fatal("kayıt kapandıktan sonra kaydolunmamalı")
	}

	// Sunucu savaş sürerken kapandı: sahip değişmez, giren herkes ücretini geri alır.
	w.castle.Suruyor = true
	ev.kaleHazir = false
	w.setupCastle(ev, now)
	if w.castle.Suruyor || len(w.castle.Kayitli) != 0 || w.castle.Sahip != 0 || goldMail(w, leads[3].char.ID) != k.KayitUcreti {
		t.Fatal("yarım kalan savaş iptal edilip ücretler iade edilmeli")
	}
	ev.kaleHazir = false
	w.setupCastle(ev, now)
	if goldMail(w, leads[3].char.ID) != k.KayitUcreti {
		t.Fatal("iade bir kez yapılmalı")
	}
}

func TestCastleNoRival(t *testing.T) {
	w, ev := castleWorld(t)
	k := &ev.cfg.Kale
	c, ps := castleTestClan(t, w, 100, "Tek", k.EnAzUye, 1)
	castleSoon(ev, 24*time.Hour)
	w.handleCastleRegister(ps[0])
	now := castleSoon(ev, time.Hour)
	at := ev.next
	w.updateCastle(ev, now)
	if w.castle.Kesin || w.castle.Sahip == c.id || goldMail(w, ps[0].char.ID) != k.KayitUcreti {
		t.Fatal("tek başvuruyla savaş yapılmaz, ücret iade edilir, kale verilmez")
	}
	if !ev.next.After(at) {
		t.Fatal("sıradaki savaş haftaya kurulmalı")
	}
}

// castleDuel: iki klanın savaşı başlamış hâli: a iç avluda (sahip), b kampta. ps[klan][oyuncu].
func castleDuel(t *testing.T, w *World, ev *eventRun, owner int) (ps [2][]*Player) {
	t.Helper()
	k := &ev.cfg.Kale
	var cs []*Clan
	var es []*castleClan
	for i := range 2 {
		c, p := castleTestClan(t, w, int64(100*(i+1)), fmt.Sprintf("Kl%c", 'A'+i), k.EnAzUye, 1) // aynı ırk
		e := &castleClan{Klan: c.id, Zaman: time.Now()}
		w.fillRoster(ev, e)
		cs, es, ps[i] = append(cs, c), append(es, e), p
	}
	w.castle.Kayitli, w.castle.Kesin = es, true
	ev.next = time.Now()
	w.castle.Savas = ev.next
	w.openCastleWar(ev, cs, es, owner, false)
	for i := range ps {
		for _, p := range ps[i] {
			w.handleCastleEnter(p)
			if p.castle != ev.castle.sides[i] {
				t.Fatalf("%s savaşa giremedi: %s", p.Name, w.castleEnterCheck(p, ev, time.Now()))
			}
		}
	}
	return ps
}

func put(w *World, p *Player, c [2]float32, dx, dz float32) {
	p.X, p.Z = c[0]+dx, c[1]+dz
	p.loadingUntil = time.Time{}
	w.grid.Moved(&p.Entity)
}

func TestCastleSidesAndZones(t *testing.T) {
	w, ev := castleWorld(t)
	k := &ev.cfg.Kale
	ps := castleDuel(t, w, ev, 0)
	a, a2, b := ps[0][0], ps[0][1], ps[1][0]
	now := time.Now()
	if a.HP != a.MaxHP || !a.fx.has(gamedata.FxScCan, now) || !a.fx.has(gamedata.FxScDefans, now) {
		t.Fatal("herkes dolu canla ve aynı buff'larla başlamalı")
	}
	camp := k.Kamplar[b.castle.base-1]
	if !within(b.X, b.Z, camp[0], camp[1], k.KampYaricap) || !castleSafe(a) {
		t.Fatal("sahip iç avluda, rakip kampta doğmalı")
	}
	if w.castleAllows(b, camp[0], camp[1]+k.KampYaricap+2) {
		t.Fatal("savaş başlamadan kamptan çıkılmaz")
	}
	w.startCastle(ev, now)
	if !w.castleAllows(b, camp[0], camp[1]+k.KampYaricap+2) {
		t.Fatal("savaş başlayınca kamptan çıkılmalı")
	}
	put(w, a, k.Orta, 0, 5)
	put(w, a2, k.Orta, 2, 5)
	put(w, b, k.Orta, 1, 6)
	if !w.canHurtPlayer(a, b, now) || !w.canHurtPlayer(b, a, now) {
		t.Fatal("aynı ırktan iki klan birbirine vurabilmeli")
	}
	if w.canHurtPlayer(a, a2, now) || !ally(a, a2) || ally(a, b) {
		t.Fatal("klan arkadaşı dost kalmalı")
	}
	put(w, a, k.Orta, 0, k.IcAvlu[3]-4)
	if w.canHurtPlayer(a, b, now) || w.canHurtPlayer(b, a, now) {
		t.Fatal("iç avluda olan vurmaz, vurulmaz")
	}
	put(w, b, k.Orta, 0, k.IcAvlu[3]+1)
	if w.castleAllows(b, k.Orta[0], k.Orta[1]+k.IcAvlu[3]-1) {
		t.Fatal("rakip iç avluya girememeli")
	}

	// Kapı: rakibe kapalı, sahibe açık; kırılınca herkese açık.
	g := ev.castle.gates[0]
	at := func(d float32) (float32, float32) { return g.pos[0] + g.n[0]*d, g.pos[1] + g.n[1]*d }
	x0, z0 := at(1)
	x1, z1 := at(-1)
	put(w, b, [2]float32{}, x0, z0)
	put(w, a, [2]float32{}, x0, z0)
	if w.castleAllows(b, x1, z1) || !w.castleAllows(a, x1, z1) {
		t.Fatal("kapalı kapıdan yalnız tahtı tutan klan geçmeli")
	}
	w.handleAttack(a, &pb.AttackRequest{TargetId: g.ent.ID})
	if a.target == g.ent.ID {
		t.Fatal("sahip kendi kapısına vuramaz")
	}
	w.handleAttack(b, &pb.AttackRequest{TargetId: g.ent.ID})
	if b.target != g.ent.ID {
		t.Fatal("rakip kapıyı hedef alabilmeli")
	}
	w.updatePlayerCombat(b, now)
	w.updatePlayerCombat(b, now) // bekleme dolmadan ikinci vuruş yok
	if g.ent.HP != k.KapiCani-1 {
		t.Fatalf("her vuruş 1 can: %d", g.ent.HP)
	}
	g.ent.HP = 1
	b.nextAttack = time.Time{}
	w.updatePlayerCombat(b, now)
	if !g.open() || !w.castleAllows(b, x1, z1) {
		t.Fatal("kırılan kapıdan herkes geçmeli")
	}
}

func TestCastleCaptureAndThrone(t *testing.T) {
	w, ev := castleWorld(t)
	k := &ev.cfg.Kale
	ps := castleDuel(t, w, ev, 0)
	now := time.Now()
	w.startCastle(ev, now)
	cw := ev.castle
	a, b := cw.sides[0], cw.sides[1]
	camp := b.base
	step := func(n int) {
		for range n {
			w.runCastle(ev, now)
		}
	}
	// Dairede kimse yokken sahibin puanı artmaz, kule ise başında beklemeden verir.
	put(w, ps[1][1], k.Kuleler[0], 0, 0)
	step(k.KuleSn)
	if cw.towers[0].owner != b {
		t.Fatalf("kule %d saniyede alınmalı", k.KuleSn)
	}
	put(w, ps[1][1], k.Kamplar[camp-1], 0, 0)
	p0 := b.points
	step(k.PuanAralikSn * 5)
	if a.points != 0 || b.points != p0+5*k.KulePuani {
		t.Fatalf("puanlar: sahip %d, rakip %d", a.points, b.points)
	}
	// İki klan dairedeyken sayaç durur.
	put(w, ps[1][0], k.Orta, 0, 3)
	put(w, ps[0][0], k.Orta, 3, 0)
	step(k.TahtSn + 5)
	if cw.throne.owner != a || !cw.throne.contested || a.points == 0 {
		t.Fatal("çekişmeli taht el değiştirmemeli, sahibi dairedeyken puan almalı")
	}
	// Sahip ölünce rakip tahtı alır; klanların yeri değişir, iç avluda kalan sahip taşınır.
	ps[0][0].Dead = true
	step(k.TahtSn)
	if cw.throne.owner != b || b.base != castleInner || a.base != camp {
		t.Fatalf("taht ve yerler değişmeli: b.base %d a.base %d", b.base, a.base)
	}
	if q := ps[0][2]; !inBase(k, camp, q.X, q.Z) {
		t.Fatal("iç avluda bekleyen eski sahip kampa taşınmalı")
	}
	if q := ps[1][2]; !inBase(k, castleInner, q.X, q.Z) {
		t.Fatal("kampta bekleyen yeni sahip iç avluya taşınmalı")
	}
	// Dirilme süresi ve yeri.
	d := ps[0][0]
	d.diedAt = now
	w.castleRevive(d, now.Add(k.Sn(k.DirilmeSn)-time.Second))
	if !d.Dead {
		t.Fatal("süre dolmadan dirilmemeli")
	}
	w.castleRevive(d, now.Add(k.Sn(k.DirilmeSn)))
	if d.Dead || d.HP != d.MaxHP || !inBase(k, camp, d.X, d.Z) {
		t.Fatal("kampta dolu canla dirilmeli")
	}
}

func TestCastleEndRewards(t *testing.T) {
	w, ev := castleWorld(t)
	k := &ev.cfg.Kale
	ps := castleDuel(t, w, ev, 0)
	now := time.Now()
	w.startCastle(ev, now)
	cw := ev.castle
	w.castle.Sahip, w.castle.Seri, w.castle.Kasa = 100, 2, 999
	cw.tickSec, cw.sides[0].in, cw.sides[1].in = 100, k.EnAzUye, k.EnAzUye
	cw.sides[1].points = 50
	for i := range ps {
		for _, p := range ps[i][:3] {
			cw.fighters[p.char.ID].active = 60
		}
	}
	cw.fighters[ps[1][3].char.ID].active = 10 // az kaldı: kalenin sahibi sayılır, ödül almaz
	off := ps[1][2]                           // savaşta savaştı ama bitişte oyunda değil
	delete(w.byChar, off.char.ID)
	xp := w.clans[200].xp
	scroll := ps[1][0].fx.has(gamedata.FxScCan, now)
	w.endCastle(ev, now)

	if w.castle.Sahip != 200 || w.castle.Seri != 1 || w.castle.Kasa != 0 || w.castle.Kesin || w.castle.Suruyor || len(w.castle.Kayitli) != 0 {
		t.Fatalf("kale el değiştirmeli: %+v", w.castle)
	}
	if ev.castle != nil || ev.phase != evIdle || !ev.next.After(now) || ps[0][0].castle != nil {
		t.Fatal("savaş kapanmalı ve sıradaki kurulmalı")
	}
	if !scroll || ps[1][0].fx.has(gamedata.FxScCan, now) {
		t.Fatal("savaşın buff'ı çıkışta silinmeli")
	}
	if got := w.clanProg(ps[1][0], now).Para; got != k.KazananPara {
		t.Fatalf("kazananın klan parası %d", got)
	}
	if got := w.clanProg(ps[0][0], now).Para; got != k.KatilanPara {
		t.Fatalf("katılanın klan parası %d", got)
	}
	if got := w.clanProg(ps[1][3], now).Para; got != 0 {
		t.Fatalf("savaşın yarısında olmayan ödül almamalı: %d", got)
	}
	if ps[1][0].inv.Count(ev.cfg.Odul.Kazanan[0]) != len(ev.cfg.Odul.Kazanan) || ps[0][0].inv.Count(ev.cfg.Odul.Herkes) != 1 {
		t.Fatal("kutular verilmeli")
	}
	if w.castle.Para[off.char.ID] != k.KazananPara {
		t.Fatal("oyunda olmayanın klan parası beklemeli")
	}
	if w.clans[200].xp != xp+k.KazananXP {
		t.Fatal("kazanan klan XP almalı")
	}
	if w.playerTitle(200, now) != titleCastleLord || w.playerTitle(203, now) != titleCastleGuard || w.playerTitle(100, now) != "" {
		t.Fatal("unvanlar kazanan kadroya verilmeli")
	}

	// Kasa: pazar vergisinden pay, sınır, paylaşım.
	op := &store.MarketOp{}
	w.castleTax(op, 1000)
	if w.castle.Kasa != int64(1000*k.KasaPayi) || len(op.WorldState) != 1 {
		t.Fatalf("kasa %d", w.castle.Kasa)
	}
	w.castleTax(op, 1<<40)
	if w.castle.Kasa != k.KasaSiniri {
		t.Fatalf("kasa sınırı aşılmamalı: %d", w.castle.Kasa)
	}
	n := int64(len(w.castle.Kadro))
	delete(w.clans[200].members, 201) // klandan ayrılanın payı silinir, öbürlerine geçmez
	w.payTreasury(op, now)
	if n != 4 || goldMail(w, 200) != k.KasaSiniri/n || goldMail(w, 201) != 0 || w.castle.Kasa != 0 {
		t.Fatalf("kasa %d kişiye bölünmeli: %d %d", n, goldMail(w, 200), goldMail(w, 201))
	}

	// Klan dağılırsa kale boşa çıkar.
	delete(w.clans, 200)
	w.castleClanGone(200, now)
	if w.castle.Sahip != 0 || w.playerTitle(200, now) != "" {
		t.Fatal("dağılan klanın kalesi boşa çıkmalı")
	}
}

// Kampların kapılara, kapıların tahta, kampların kulelere yolu açık olmalı; surun içinden geçilmemeli.
func TestCastleMapWalkable(t *testing.T) {
	w, ev := castleWorld(t)
	k := &ev.cfg.Kale
	walk := func(a, b [2]float32) bool {
		n := int(math.Sqrt(float64(dist2(a[0], a[1], b[0], b[1]))))
		for i := range n + 1 {
			f := float32(i) / float32(max(n, 1))
			if !w.data.Walkable(a[0]+(b[0]-a[0])*f, a[1]+(b[1]-a[1])*f) {
				return false
			}
		}
		return true
	}
	for i, g := range k.Kapilar {
		in := k.Aci(k.KapiAcilari[i], k.TahtYaricap*0.7)
		if !walk(k.Kamplar[i], g) || !walk(g, in) {
			t.Errorf("%.0f° kapısının yolu kapalı", k.KapiAcilari[i])
		}
		if s := k.Aci(k.KapiAcilari[i]+30, 40); walk(s, k.Aci(k.KapiAcilari[i]+30, 90)) {
			t.Errorf("%.0f° köşesinde surun içinden geçiliyor", k.KapiAcilari[i]+30)
		}
	}
	for i := range k.Kuleler {
		near := k.Aci(k.KuleAcilari[i], k.Uzaklik-k.KuleYaricap*0.8)
		if !w.data.Walkable(near[0], near[1]) {
			t.Errorf("%.0f° kulesinin dairesi kapalı", k.KuleAcilari[i])
		}
	}
}
