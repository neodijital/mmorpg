package game

import (
	"encoding/json"
	"testing"
	"testing/synctest"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

func hirePlayer(t *testing.T, w *World, acc int64, name string, lvl int32, gold int64) *Player {
	t.Helper()
	p, _ := joinFaction(t, w, acc, name, 1, 500, 500)
	p.Level, p.gold = lvl, gold
	w.recalc(p)
	p.HP = p.MaxHP
	return p
}

func hireBots(p *Player) (bs []*Player) {
	for _, c := range p.progress.Kiralik {
		if c.bot != nil {
			bs = append(bs, c.bot)
		}
	}
	return
}

func TestHirePriceMaxAndLevelLimit(t *testing.T) {
	w := testWorld()
	k := w.hireCfg()
	p := hirePlayer(t, w, 1, "Oyuncu", 20, 0)
	w.handleHire(p, &pb.HireRequest{Kind: "savasci"})
	if len(p.progress.Kiralik) != 0 {
		t.Fatal("Gold yokken kiralanmamalı")
	}
	price := k.Price(20, w.data.MaxLevel)
	if low, top := k.Price(5, w.data.MaxLevel), k.Price(w.data.MaxLevel, w.data.MaxLevel); low <= 0 || low >= price || top != k.Fiyat {
		t.Fatalf("fiyat seviyeyle artmalı: %d, %d, %d", low, price, top)
	}
	p.gold = price*4 + 5
	w.handleHire(p, &pb.HireRequest{Kind: "olmayan"})
	for range 4 { // dördüncüsü reddedilir
		w.handleHire(p, &pb.HireRequest{Kind: "savasci"})
	}
	bs := hireBots(p)
	if len(bs) != 3 || p.gold != price+5 {
		t.Fatalf("en fazla 3 bot, bot başına %d Gold: %d bot, kalan %d", price, len(bs), p.gold)
	}
	for _, b := range bs {
		if b.Level != 20 || b.Faction != p.Faction || b.conn != nil {
			t.Fatalf("bot oyuncunun seviyesinde ve ırkında olmalı: %+v", b.Entity)
		}
	}
	p.Level = 21
	w.updateHiresOf(p, time.Now())
	if bs[0].Level != 21 {
		t.Fatal("oyuncu seviye atlayınca bot da atlamalı")
	}

	// Her seviyede kiralanır; botun seviyesi ve fiyatı sınırda durur.
	w.data.Genel.Kiralik.BotEnFazlaSv = 30
	for i, lvl := range []int32{29, 30, 60} {
		q := hirePlayer(t, w, int64(10+i), "Sinir"+string(rune('A'+i)), lvl, 1<<40)
		w.handleHire(q, &pb.HireRequest{Kind: "okcu"})
		want := min(lvl, 30)
		bs := hireBots(q)
		if len(bs) != 1 || bs[0].Level != want || 1<<40-q.gold != k.Price(want, w.data.MaxLevel) {
			t.Fatalf("seviye %d: bot %d. seviyede ve o seviyenin fiyatında olmalı", lvl, want)
		}
		if w.updateHiresOf(q, time.Now()); bs[0].Level != want {
			t.Fatalf("seviye %d: bot sınırı geçmemeli", lvl)
		}
	}
}

func TestHireWeakerThanSameBuild(t *testing.T) {
	w := testWorld()
	p := hirePlayer(t, w, 1, "Oyuncu", 30, 1<<40)
	w.handleHire(p, &pb.HireRequest{Kind: "savasci"})
	b := hireBots(p)[0]
	atk, hp := b.dv.Attack, b.MaxHP
	b.hire = nil
	w.recalc(b)
	if atk >= b.dv.Attack || hp >= b.MaxHP {
		t.Fatalf("bot aynı eşyalı oyuncudan zayıf olmalı: saldırı %d/%d, can %d/%d", atk, b.dv.Attack, hp, b.MaxHP)
	}
}

// Gerçek partide, etkinlikte ve PvP haritasında bot kiralanmaz; kiralanmışlar gider, koşul bitince geri gelir.
func TestHireOnlySoloOnNormalMaps(t *testing.T) {
	w := testWorld()
	p := hirePlayer(t, w, 1, "Oyuncu", 20, 1<<40)
	q := hirePlayer(t, w, 2, "Bora", 20, 1<<40)
	w.handleHire(p, &pb.HireRequest{Kind: "savasci"})
	w.handleHire(p, &pb.HireRequest{Kind: "saglikci"})

	check := func(ne string, want int) {
		t.Helper()
		w.updateHires(time.Now())
		if n := len(hireBots(p)); n != want || w.hiredBots != want {
			t.Fatalf("%s: %d bot olmalı, %d (sayaç %d)", ne, want, n, w.hiredBots)
		}
		if want == 0 {
			w.handleHire(p, &pb.HireRequest{Kind: "okcu"})
			if len(p.progress.Kiralik) != 2 {
				t.Fatalf("%s: kiralanmamalı", ne)
			}
		}
	}
	check("tek başına", 2)
	makeParty(t, w, p, q)
	check("gerçek parti", 0)
	w.handlePartyLeave(p)
	check("partiden ayrılınca", 2)
	// Bot sahibi, başkasının partisine botla giremez; botun kendisi de partiye alınamaz.
	w.handlePartyInvite(q, &pb.PartyInviteRequest{TargetId: hireBots(p)[0].ID})
	if len(w.partyInvites) != 0 {
		t.Fatal("bot gerçek partiye davet edilememeli")
	}

	p.event = &eventRun{}
	check("etkinlik", 0)
	p.event = nil
	p.duel = &duelLive{}
	check("düello", 0)
	p.duel = nil
	p.castle = &castleSide{}
	check("Kale Savaşı", 0)
	p.castle = nil
	home := w.data.MapAt(p.X, p.Z)
	home.PvP = true
	check("PvP haritası", 0)
	home.PvP = false
	check("normal harita", 2)
}

// Botlar yalnız oyuncu Saldır'a basmışken saldırır, bırakınca durur; hasarları ve ödül oyuncunundur.
func TestHireAttacksOnlyWithOwner(t *testing.T) {
	synctest.Test(t, hireAttacksOnlyWithOwner) // sahte saat: yürüyüş gerçek zamana göre denetleniyor
}

func hireAttacksOnlyWithOwner(t *testing.T) {
	w := testWorld()
	p, tc := joinFaction(t, w, 1, "Oyuncu", 1, 500, 500)
	defer func() { w.removePlayer(p, "bitti"); tc.conn.Close(); tc.drain() }()
	p.Level, p.gold = 20, 1<<40
	w.recalc(p)
	p.HP = p.MaxHP
	w.handleHire(p, &pb.HireRequest{Kind: "savasci"})
	w.handleHire(p, &pb.HireRequest{Kind: "buyucu"})
	m := testMonster(w, "tepegoz", p.X+3, p.Z)
	bs := hireBots(p)
	run := func(n int) {
		for range n {
			time.Sleep(100 * time.Millisecond)
			now := time.Now()
			w.updateHires(now)
			for _, b := range bs {
				w.updatePlayerCombat(b, now)
			}
		}
	}
	dmg := func() (d int64) {
		for _, b := range bs {
			d += m.dmg[b.ID]
		}
		return
	}
	run(50)
	if dmg() != 0 || bs[0].target != 0 {
		t.Fatal("oyuncu saldırmadan bot saldırmamalı")
	}
	p.target = m.ID
	run(100)
	d := dmg()
	if d == 0 {
		t.Fatal("oyuncu saldırınca bot da saldırmalı")
	}
	p.target = 0
	run(1)
	for _, b := range bs {
		if b.target != 0 {
			t.Fatal("oyuncu bırakınca bot aynı adımda bırakmalı")
		}
	}

	xp := p.exp
	m.dmg = map[uint32]int64{bs[0].ID: 1000, p.ID: 1}
	gold := bs[0].gold
	w.killMonster(m, time.Now())
	if p.exp == xp && p.Level == 20 {
		t.Fatal("bossun XP'si oyuncuya gelmeli")
	}
	if bs[0].gold != gold || bs[0].exp != 0 {
		t.Fatal("bot ödül almamalı")
	}
}

func TestHireDeathReturnExpiryAndRelog(t *testing.T) {
	w := testWorld()
	p := hirePlayer(t, w, 1, "Oyuncu", 20, 1<<40)
	w.handleHire(p, &pb.HireRequest{Kind: "savasci"})
	c := p.progress.Kiralik[0]
	now := time.Now()
	c.bot.Dead, c.bot.HP, c.bot.diedAt = true, 0, now
	w.updateHiresOf(p, now.Add(time.Second))
	// Beklemeye alıp çağırmak 60 saniyeyi atlatmaz.
	w.handlePartyLeave(p)
	w.handleHireWait(p, &pb.HireWaitRequest{Waiting: false})
	w.updateHiresOf(p, now.Add(59*time.Second))
	if c.bot != nil && !c.bot.Dead {
		t.Fatal("ölen bot 60 saniye dolmadan dönmemeli")
	}
	w.updateHiresOf(p, now.Add(61*time.Second))
	if c.bot == nil || c.bot.Dead || c.bot.HP != c.bot.MaxHP {
		t.Fatal("ölen bot 60 saniye sonra dönmeli")
	}

	// Kayıt: kiralama kalır, bot dünyadan gider ve kaydedilmez.
	b, err := json.Marshal(p.progress)
	if err != nil {
		t.Fatal(err)
	}
	var pr Progress
	if err := json.Unmarshal(b, &pr); err != nil || len(pr.Kiralik) != 1 || pr.Kiralik[0].Tur != "savasci" || pr.Kiralik[0].Bitis != c.Bitis {
		t.Fatalf("kiralama kaydedilmeli: %v %s", err, b)
	}
	w.removePlayer(p, "test")
	if len(w.players) != 0 || w.hiredBots != 0 {
		t.Fatal("oyuncu çıkınca botları da gitmeli")
	}

	p = hirePlayer(t, w, 1, "Oyuncu", 20, 0)
	p.progress.Kiralik = pr.Kiralik
	w.updateHiresOf(p, now.Add(23*time.Hour))
	if len(hireBots(p)) != 1 {
		t.Fatal("yeniden girince bot gelmeli")
	}
	w.updateHiresOf(p, now.Add(25*time.Hour))
	if len(p.progress.Kiralik) != 0 || len(w.players) != 1 {
		t.Fatal("24 saat dolunca kiralama bitmeli")
	}
}

func TestHiredBotsDontUseCapacity(t *testing.T) {
	w := testWorld()
	w.cfg.MaxPlayers = 2
	p := hirePlayer(t, w, 1, "Oyuncu", 20, 1<<40)
	for range 3 {
		w.handleHire(p, &pb.HireRequest{Kind: "okcu"})
	}
	hirePlayer(t, w, 2, "Bora", 20, 0) // sığmazsa testi düşürür
}

func TestHireConfig(t *testing.T) {
	d, err := gamedata.Load("../../data")
	if err != nil {
		t.Fatal(err)
	}
	k := d.Genel.Kiralik
	if !k.Acik || k.EnFazla != 3 || k.SureSaat != 24 || k.DonusSn != 60 || k.BotEnFazlaSv != 45 {
		t.Fatalf("Yavuz'un kuralları: 3 bot, 24 saat, 60 sn, en çok 45. seviye: %+v", k)
	}
}
