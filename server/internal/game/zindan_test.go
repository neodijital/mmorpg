package game

import (
	"testing"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

func zindanPlayer(t *testing.T, w *World, acc int64, name string, lvl int32) *Player {
	p, tc := joinFaction(t, w, acc, name, 1, 590, 600)
	t.Cleanup(func() { tc.conn.Close(); tc.drain() })
	p.Level = lvl
	w.recalc(p)
	p.HP = p.MaxHP
	return p
}

// zindanSn: zindanı n saniye ilerletir (saniyede bir güncelleme); dönüş yeni an.
func zindanSn(w *World, now time.Time, n int) time.Time {
	for range n {
		now = now.Add(time.Second)
		w.updateZindan(now)
	}
	return now
}

func zindanTemizle(w *World, z *zindanRun, p *Player, now time.Time) {
	for _, m := range z.mobs {
		w.damageMonster(m, p, m.HP, now)
	}
}

func TestZindanTekKisi(t *testing.T) {
	w := testWorld()
	c := w.data.Zindan
	p := zindanPlayer(t, w, 1, "Tek", 30)
	x0, z0 := p.X, p.Z
	low := zindanPlayer(t, w, 2, "Cirak", c.MinSeviye-1)
	w.handleDungeonEnter(low)
	if len(w.zindanlar) != 0 {
		t.Fatal("seviyesi yetmeyen giremez")
	}
	w.handleDungeonEnter(p)
	z := w.zindanOf(p)
	if z == nil || !z.solo || p.inst != z.inst || w.data.MapAt(p.X, p.Z) != c.Map {
		t.Fatalf("zindana girmeli: %+v", z)
	}
	if !w.zindanAllows(p, c.Kapilar[0].Z-3) || w.zindanAllows(p, c.Kapilar[0].Z+3) {
		t.Fatal("ilk kapı kapalıyken ötesine geçilmemeli")
	}
	now := zindanSn(w, time.Now(), c.HazirlikSn+1)
	if z.opened != 1 || len(z.mobs) == 0 || z.level != 30 {
		t.Fatalf("ilk kapı açılmalı: açık %d, yaratık %d, seviye %d", z.opened, len(z.mobs), z.level)
	}
	for _, m := range z.mobs {
		a := c.Odalar[1].Alan
		if x := m.X - c.Map.OffX; m.inst != z.inst || m.Level != 30 || x < a[0] || x > a[2] || m.Z < a[1] || m.Z > a[3] {
			t.Fatalf("yaratık odasında ve oyuncunun seviyesinde doğmalı: sv %d (%.0f, %.0f)", m.Level, x, m.Z)
		}
	}
	now = zindanSn(w, now, 3)
	if z.opened != 1 || w.zindanAllows(p, c.Kapilar[1].Z+3) {
		t.Fatal("yaratıklar ölmeden sonraki kapı açılmamalı")
	}

	// Ölen girişte dirilir, zindanda kalır.
	p.Dead, p.HP = true, 0
	w.handleRevive(p)
	ex, ez := c.Map.Entry()
	if p.Dead || w.zindanOf(p) != z || p.inst != z.inst || !within(p.X, p.Z, ex, ez, 6) {
		t.Fatalf("ölen zindanın girişinde dirilmeli: (%.0f, %.0f) inst %d", p.X, p.Z, p.inst)
	}

	for i := 1; i < len(c.Odalar)-1; i++ {
		zindanTemizle(w, z, p, now)
		now = zindanSn(w, now, 1)
		if z.opened != i+1 {
			t.Fatalf("%d. oda temizlenince sonraki kapı açılmalı: açık %d", i, z.opened)
		}
	}
	if z.boss == nil {
		t.Fatal("son odada boss doğmalı")
	}
	once := len(z.ev.monsters)
	w.damageMonster(z.boss, p, int32(float64(z.boss.MaxHP)*0.5), now)
	now = zindanSn(w, now, 1)
	if z.called != 1 || len(z.ev.monsters) != once+c.Cagri[0].Mobs[0].Count {
		t.Fatalf("boss yardımcı çağırmalı: %d dalga", z.called)
	}
	kutu := func() (n int32) {
		for _, ic := range append(append([]gamedata.ItemCount(nil), c.Items...), c.FastItems...) {
			n += int32(p.inv.Count(ic.Item))
		}
		return
	}
	pre := kutu()
	w.damageMonster(z.boss, p, z.boss.HP, now)
	now = zindanSn(w, now, 1)
	if !z.won || kutu() != pre+int32(len(c.Items)+len(c.FastItems)) || p.progress.Zindan.Sayi != 1 || p.progress.Zindan.EnIyi <= 0 {
		t.Fatalf("hızlı bitirişte iki ödül ve kayıt: kazandı %v, kutu %d→%d, %+v", z.won, pre, kutu(), p.progress.Zindan)
	}
	zindanSn(w, now, c.ToplanmaSn+1)
	if p.event != nil || p.inst != 0 || !within(p.X, p.Z, x0, z0, 8) || len(w.zindanlar) != 0 {
		t.Fatalf("geldiği yere dönmeli: (%.0f, %.0f) inst %d, açık zindan %d", p.X, p.Z, p.inst, len(w.zindanlar))
	}
	for _, m := range w.monsters {
		if m.inst == z.inst {
			t.Fatal("zindan kapanınca yaratık kalmamalı")
		}
	}
	for _, e := range w.npcs {
		if e.inst == z.inst {
			t.Fatal("zindan kapanınca kapı kalmamalı")
		}
	}
}

func TestZindanGunlukHakVeSure(t *testing.T) {
	w := testWorld()
	c := w.data.Zindan
	p := zindanPlayer(t, w, 1, "Tek", 20)
	now := time.Now()
	w.zindanProgress(p, now).Sayi = c.GunlukOdul
	w.handleDungeonEnter(p)
	z := w.zindanOf(p)
	now = zindanSn(w, now, c.HazirlikSn+1)
	for z.boss == nil {
		zindanTemizle(w, z, p, now)
		now = zindanSn(w, now, 1)
	}
	pre := p.inv.Count(c.Items[0].Item)
	w.damageMonster(z.boss, p, z.boss.HP, now)
	now = zindanSn(w, now, 1)
	if !z.won || p.inv.Count(c.Items[0].Item) != pre {
		t.Fatal("günlük hakkı dolan kutu almamalı")
	}
	w.handleDungeonLeave(p)
	if p.event != nil || p.inst != 0 {
		t.Fatal("bitince çıkabilmeli")
	}
	zindanSn(w, now, 1)

	// Süre dolunca ödülsüz biter.
	p.lastCombat = time.Time{}
	p.loadingUntil = time.Time{}
	w.handleDungeonEnter(p)
	if z = w.zindanOf(p); z == nil {
		t.Fatal("yeniden girebilmeli")
	}
	zindanSn(w, time.Now(), c.HazirlikSn+c.SureDk*60+2)
	if z.won || p.event != nil || len(w.zindanlar) != 0 {
		t.Fatal("süre dolunca zindan kapanmalı")
	}
}

func TestZindanParti(t *testing.T) {
	w := testWorld()
	c := w.data.Zindan
	a, b, d := zindanPlayer(t, w, 1, "Ali", 30), zindanPlayer(t, w, 2, "Veli", 34), zindanPlayer(t, w, 3, "Can", 32)
	makeParty(t, w, a, b, d)
	w.handleDungeonEnter(b)
	if len(w.zindanlar) != 0 {
		t.Fatal("yalnız lider başlatır")
	}
	w.handleDungeonEnter(a)
	z := w.zindanOf(a)
	if z == nil || len(z.pending) != 2 {
		t.Fatalf("üyelere davet gitmeli: %+v", z)
	}
	now := zindanSn(w, time.Now(), 3)
	if z.ev.phase != evInvite {
		t.Fatal("davet sürerken başlamamalı")
	}
	w.handleEventReply(b, &pb.EventReply{EventId: zindanEventID, Accept: true})
	w.handleEventReply(d, &pb.EventReply{EventId: zindanEventID, Accept: false})
	if w.zindanOf(b) != z || w.zindanOf(d) != nil || b.inst != z.inst {
		t.Fatal("kabul eden girmeli, reddeden girmemeli")
	}
	now = zindanSn(w, now, c.HazirlikSn+2) // herkes yanıtladı: davet süresinin kalanı beklenmez
	pay, _ := c.Pay(32)
	if z.opened != 1 || z.level != 32 || z.canMul != pay*(1+c.KisiCan) {
		t.Fatalf("iki kişilik zindan başlamalı: açık %d, sv %d, can ×%.2f", z.opened, z.level, z.canMul)
	}
	w.handleEventReply(d, &pb.EventReply{EventId: zindanEventID, Accept: true})
	if w.zindanOf(d) != nil {
		t.Fatal("başladıktan sonra girilemez")
	}
	w.handleDungeonLeave(b)
	zindanSn(w, now, 1)
	if w.zindanOf(b) != nil || b.inst != 0 || z.closed || w.zindanOf(a) != z {
		t.Fatal("biri çıkınca öbürü sürdürmeli")
	}
	w.removePlayer(a, "çıktı")
	zindanSn(w, now, 2)
	if !z.closed || len(w.zindanlar) != 0 {
		t.Fatal("kimse kalmayınca kapanmalı")
	}
}

func TestZindanKiralik(t *testing.T) {
	w := testWorld()
	c := w.data.Zindan
	p := zindanPlayer(t, w, 1, "Tek", 30)
	p.gold = 1 << 40
	w.handleHire(p, &pb.HireRequest{Kind: "savasci"})
	w.handleHire(p, &pb.HireRequest{Kind: "saglikci"})
	w.updateHires(time.Now())
	w.handleDungeonEnter(p)
	z := w.zindanOf(p)
	w.updateHires(time.Now())
	for _, k := range p.progress.Kiralik {
		if k.bot == nil || k.bot.inst != z.inst || w.data.MapAt(k.bot.X, k.bot.Z) != c.Map {
			t.Fatal("kiralık üyeler zindana birlikte gelmeli")
		}
		if w.zindanAllows(k.bot, c.Kapilar[0].Z+3) {
			t.Fatal("kapı kiralık üyeye de kapalı")
		}
	}
	w.handleHire(p, &pb.HireRequest{Kind: "okcu"})
	if len(p.progress.Kiralik) != 2 {
		t.Fatal("zindandayken kiralanmamalı")
	}
	zindanSn(w, time.Now(), c.HazirlikSn+1)
	if z.canMul != 1+2*c.BotCan {
		t.Fatalf("can payı iki bota göre olmalı: %.2f", z.canMul)
	}
	p.target = z.mobs[0].ID
	w.teleport(p, z.mobs[0].X, z.mobs[0].Z)
	if w.hireTarget(p.progress.Kiralik[0]) != z.mobs[0] {
		t.Fatal("bot zindan yaratığına saldırmalı")
	}
	w.handleDungeonLeave(p)
	w.updateZindan(time.Now())
	w.updateHires(time.Now())
	for _, k := range p.progress.Kiralik {
		if k.bot == nil || k.bot.inst != 0 || !within(k.bot.X, k.bot.Z, p.X, p.Z, 10) {
			t.Fatal("çıkınca kiralık üyeler de dönmeli")
		}
	}
}

// Kapılar açıkken girişten boss'a yürünebilmeli; her dekorun ve duvarın engeli yolu kapatmamalı.
func TestZindanYol(t *testing.T) {
	c := loadTestData().Zindan
	h := c.Map
	ulasir := func(x0, z0, x1, z1 float32) bool {
		_, ok := h.Terrain.FindPath(x0, z0, x1, z1, 40000)
		return ok
	}
	for _, o := range c.Odalar {
		if x, z := (o.Alan[0]+o.Alan[2])/2, (o.Alan[1]+o.Alan[3])/2; !ulasir(c.Giris[0], c.Giris[1], x, z) {
			t.Errorf("%s: girişten ulaşılamıyor", o.Ad)
		}
		if h.Terrain.Walkable(o.Alan[0]-1, (o.Alan[1]+o.Alan[3])/2) || h.Terrain.Walkable(o.Alan[2]+1, (o.Alan[1]+o.Alan[3])/2) {
			t.Errorf("%s: duvarın içi yürünür", o.Ad)
		}
		if !h.Terrain.Walkable(o.Alan[0]+0.5, (o.Alan[1]+o.Alan[3])/2) {
			t.Errorf("%s: duvar dibi yürünmez", o.Ad)
		}
	}
	t.Logf("%d yürünmez kutu", len(h.TerrainDef.Blocks))
}

// Kapalı kapılar zindanın her yerinden görünür; istemciye giden kalkış yalnız kapı açılınca olur (istemci açılışı oynatır).
func TestZindanKapiGorunur(t *testing.T) {
	w := testWorld()
	c := w.data.Zindan
	p, tc := joinFaction(t, w, 1, "Tek", 1, 590, 600)
	defer tc.conn.Close()
	p.Level = 30
	w.recalc(p)
	p.HP = p.MaxHP
	w.handleDungeonEnter(p)
	z := w.zindanOf(p)
	if z == nil {
		t.Fatal("zindana girmeli")
	}
	son := z.gates[len(z.gates)-1]
	bak := func(x, zz float32) {
		tc.drain()
		p.X, p.Z = c.Map.OffX+x, zz
		w.grid.Moved(&p.Entity)
		w.doTick()
	}
	bak(c.Giris[0], c.Giris[1])
	for i, g := range z.gates {
		if _, ok := p.known[g.ID]; !ok {
			t.Fatalf("girişten %d. kapı bilinmeli", i+1)
		}
	}
	a := c.Odalar[3].Alan
	bak(a[2]-1, a[1]+1)
	bak(a[0]+1, a[3]-1)
	if _, ok := p.known[son.ID]; !ok {
		t.Fatal("kapalı kapı uzaklaşınca kalkmamalı")
	}
	ilk := z.gates[0].ID
	w.zindanBasla(z, time.Now())
	w.doTick()
	if _, ok := p.known[ilk]; ok {
		t.Fatal("açılan kapı kalkmalı")
	}
}
