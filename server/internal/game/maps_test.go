package game

import (
	"strings"
	"testing"
	"time"

	"mmo/internal/pb"
	"mmo/internal/session"
	"mmo/internal/store"
)

func TestMapsLayoutAndAreas(t *testing.T) {
	d := loadTestData()
	if len(d.Maps) < 4 || d.Maps[0].ID != 1 {
		t.Fatalf("en az 4 harita olmalı, ilki şehrin haritası: %d", len(d.Maps))
	}
	orman := d.MapsByKod["orman"]
	if orman == nil || orman.OffX != 1536 {
		t.Fatalf("orman haritası 1536'dan başlamalı: %+v", orman)
	}
	if !d.Maps[0].Contains(d.Genel.Sehir.X, d.Genel.Sehir.Z) {
		t.Fatal("şehir ilk haritada olmalı")
	}
	perMap := map[string]int{}
	for _, a := range d.Areas {
		h := d.MapAt(a.X, a.Z)
		if h == nil || h.Kod != a.Harita {
			t.Fatalf("%s bölgesi kendi haritasının içinde değil: %+v", a.Canavar, a)
		}
		perMap[a.Harita]++
	}
	for _, kod := range []string{"cayirlar", "orman", "bataklik", "kanyon", "kul"} {
		if perMap[kod] < 8 {
			t.Fatalf("%s haritasında canavar bölgesi az: %d", kod, perMap[kod])
		}
	}
	for _, b := range d.Bosses {
		if h := d.MapAt(b.X, b.Z); h == nil || h.Kod != b.Harita {
			t.Fatalf("%s bossu kendi haritasında değil", b.Canavar)
		}
	}
	for _, kod := range []string{"normal_k15", "normal_k20", "normal_k25", "normal_k30",
		"normal_k35", "normal_k40", "normal_k45", "normal_k50", "normal_k55", "normal_k60"} {
		// 4 sınıf × (silah + 4 zırh parçası) + Çevik'in yayı (Okçu yolu, 18.12.2026) + Sağlıkçı'nın Güç topuzu
		// (Atak Sağlıkçısı, 18.12.2026; Zekâ topuzuyla ağırlığı paylaşır).
		if p := d.Pools[kod]; p == nil || len(p.Esyalar) != 22 {
			t.Fatalf("%s havuzunda 22 eşya olmalı", kod)
		}
	}
	// Kül Dağları (34-60): şehirden ve Kanyon'un sonundan geçit, üç dünya bossu, iki unique set.
	kul := d.MapsByKod["kul"]
	if kul == nil || kul.Seviye.Min != 34 || kul.Seviye.Max != 60 {
		t.Fatalf("Kül Dağları haritası yok ya da seviyesi yanlış: %+v", kul)
	}
	// Her (etkinlik dışı) haritada geçit taşı var; taşa dokununca bütün haritaların listesi açılır.
	for _, h := range d.Maps {
		if !d.IsEventMap(h) && len(h.Gecitler) == 0 {
			t.Fatalf("%s haritasında geçit yok", h.Ad)
		}
		if !h.PvP && len(h.Gecitler) > 1 {
			t.Fatalf("%s haritasında tek geçit olmalı", h.Ad)
		}
	}
	kulBoss := 0
	for _, b := range d.Bosses {
		if b.Harita == "kul" {
			kulBoss++
		}
	}
	if kulBoss != 3 {
		t.Fatalf("Kül Dağları'nda 3 dünya bossu olmalı: %d", kulBoss)
	}
	for _, kod := range []string{"unique_kahraman_1", "unique_kahraman_2", "unique_kahraman_3",
		"unique_efsane_1", "unique_efsane_2", "unique_efsane_3"} {
		// 3. kademede Çevik'in silahı hançer ya da Okçu yayı (18.12.2026): 9 eşya; 21.12.2026'dan beri
		// her sınıfın miğferi, eldiveni ve çizmesi de (4 × 3): 21 eşya.
		want := 8
		if strings.HasSuffix(kod, "_3") {
			want = 21
		}
		if p := d.Pools[kod]; p == nil || len(p.Esyalar) != want {
			t.Fatalf("%s havuzunda %d eşya (4 sınıf × 2, 3. kademede + Okçu yayı) olmalı (3. kademede ayrıca 12 miğfer/eldiven/çizme)", kod, want)
		}
	}
}

func TestGateTeleportsToOtherMap(t *testing.T) {
	w := testWorld()
	w.placeGates()
	d := w.data
	var g *gate
	for i := range w.gates {
		if w.gates[i].from.ID == 1 {
			g = &w.gates[i]
		}
	}
	if g == nil {
		t.Fatal("şehirde geçit yok")
	}
	p, c := join(t, w, 1, "Gezgin", g.cfg.X, g.cfg.Z-3)
	w.doTick()
	c.drain()

	// Eski istemci (0.40.0 ve öncesi) listeyi bilmez: taşa gelince güncelleme uyarısı alır, ışınlanmaz.
	time.Sleep(100 * time.Millisecond)
	w.handleMove(p, &pb.MoveRequest{Position: &pb.Vec2{X: g.cfg.X, Z: g.cfg.Z - 1}, Moving: true})
	if !w.onCityMap(p.X, p.Z) {
		t.Fatal("eski istemci geçitten geçmemeli")
	}
	c.drain()

	// Liste: bulunulan harita dışındaki haritalar; etkinlik haritaları (savaş yokken) listede değil.
	p.clientVer = gateListMinClient
	w.handleGateList(p, 3)
	var list *pb.GateListResponse
	for list == nil {
		list = c.next(t).GetGateListResp()
	}
	names := map[string]*pb.GateListEntry{}
	for _, e := range list.Entries {
		names[e.Name] = e
	}
	if names["Agora"] != nil || names["Fısıldayan Orman"] == nil || names["Kül Dağları"] == nil {
		t.Fatalf("liste yanlış: %v", list.Entries)
	}
	if names["Er Meydanı"] != nil || names["War Camp Area"] != nil {
		t.Fatal("etkinlik haritaları listede olmamalı")
	}
	if e := names["Savaş Ovası"]; e == nil || !e.Pvp || e.Available {
		t.Fatalf("PvP haritası 35 altına kapalı görünmeli: %v", e)
	}

	// Taştan uzakta liste açılmaz.
	w.teleport(p, g.cfg.X+20, g.cfg.Z)
	c.drain()
	w.handleGateTravel(p, &pb.GateTravelRequest{MapId: 2})
	if !w.onCityMap(p.X, p.Z) {
		t.Fatal("taştan uzakta gidilmemeli")
	}
	w.teleport(p, g.cfg.X, g.cfg.Z-3)
	c.drain()
	w.handleGateTravel(p, &pb.GateTravelRequest{MapId: 2})
	ex, ez := d.MapsByKod["orman"].Entry()
	if !within(p.X, p.Z, ex, ez, 3) {
		t.Fatalf("oyuncu orman girişine ışınlanmalıydı: (%.0f, %.0f)", p.X, p.Z)
	}
	var corr *pb.PositionCorrection
	for corr == nil {
		corr = c.next(t).GetCorrection()
	}
	if corr.Position.X != p.X {
		t.Fatalf("istemciye yeni konum gitmeli: %v", corr)
	}
	if s := w.snapshot(p); s.MapID != 2 {
		t.Fatalf("kayıtta harita 2 olmalı: %d", s.MapID)
	}

	// Haritanın kenarından boşluğa (başka haritaya) yürünemez.
	edge := d.MapsByKod["orman"].OffX
	w.teleport(p, edge+0.2, 300)
	c.drain()
	time.Sleep(100 * time.Millisecond)
	w.handleMove(p, &pb.MoveRequest{Position: &pb.Vec2{X: edge - 0.3, Z: 300}, Moving: true})
	if p.X < edge {
		t.Fatalf("harita dışına çıkılmamalı: %.1f", p.X)
	}
}

func TestRecallToMapEntry(t *testing.T) {
	w := testWorld()
	p, c := join(t, w, 1, "Donen", 0, 0)
	p.clientVer = gateMinClient
	far := w.data.MapsByKod["kanyon"]
	w.teleport(p, far.OffX+500, 500)
	c.drain()
	ex, ez := far.Entry()

	// Dövüşteyken dönülmez.
	p.lastCombat = time.Now()
	w.handleChat(p, &pb.ChatSend{Channel: pb.ChatChannel_CHAT_LOCAL, Text: "/sehir"})
	if within(p.X, p.Z, ex, ez, 3) {
		t.Fatal("dövüşteyken dönülmemeli")
	}
	p.lastCombat = time.Time{}
	p.lastChat = time.Time{}
	w.handleChat(p, &pb.ChatSend{Channel: pb.ChatChannel_CHAT_LOCAL, Text: "/Şehir"})
	// Bölgedeyken şehre değil, o bölgenin girişine dönülür.
	if !within(p.X, p.Z, ex, ez, 3) {
		t.Fatalf("kanyonun girişine dönmeliydi: (%.0f, %.0f)", p.X, p.Z)
	}
	var corr *pb.PositionCorrection
	for corr == nil {
		env := c.next(t)
		if m := env.GetChatMsg(); m != nil && m.Text == "/Şehir" {
			t.Fatal("komut sohbete yazılmamalı")
		}
		corr = env.GetCorrection()
	}
	// Bekleme süresi.
	w.teleport(p, far.OffX+500, 500)
	p.lastChat = time.Time{}
	w.handleChat(p, &pb.ChatSend{Channel: pb.ChatChannel_CHAT_LOCAL, Text: "/sehir"})
	if within(p.X, p.Z, ex, ez, 3) {
		t.Fatal("bekleme süresi dolmadan dönülmemeli")
	}

	// Şehrin haritasındayken şehre dönülür.
	s := w.data.Genel.Sehir
	p.lastRecall, p.lastChat = time.Time{}, time.Time{}
	w.teleport(p, s.X+200, s.Z+200)
	w.handleChat(p, &pb.ChatSend{Channel: pb.ChatChannel_CHAT_LOCAL, Text: "/sehir"})
	if !within(p.X, p.Z, s.X, s.Z, 3) {
		t.Fatalf("şehre dönmeliydi: (%.0f, %.0f)", p.X, p.Z)
	}
}

func TestReviveAtMapEntry(t *testing.T) {
	w := testWorld()
	p, _ := join(t, w, 1, "Olen", 0, 0)
	p.clientVer = gateMinClient
	orman := w.data.MapsByKod["orman"]
	w.teleport(p, orman.OffX+300, 600)
	w.killPlayer(p)
	w.handleRevive(p)
	ex, ez := orman.Entry()
	if p.Dead || !within(p.X, p.Z, ex, ez, 3) {
		t.Fatalf("ormanın girişinde dirilmeli: (%.0f, %.0f)", p.X, p.Z)
	}
}

func TestOldClientOnOtherMapStartsInCity(t *testing.T) {
	w := testWorld()
	tc := newTestClient(t)
	h := w.data.MapsByKod["orman"]
	res := w.join(evJoin{conn: tc.conn, ticket: session.WorldTicket{AccountID: 8, CharacterID: 8},
		char: &store.Character{ID: 8, AccountID: 8, Name: "Eski", MapID: h.ID, X: h.OffX + 500, Z: 500, Level: 10,
			Class: int16(pb.CharacterClass_CLASS_WARRIOR), Faction: 1, HP: 100}, clientVer: 1})
	if res.player == nil || !w.onCityMap(res.player.X, res.player.Z) {
		t.Fatal("eski istemci şehirde başlamalı")
	}
}

// Yontulan arazileri (Kızıl Kanyon, Kül Dağları) bilmeyen istemci oraya geçemez, oradaysa şehirde başlar; öbür bölgelerde kalır.
func TestOldClientStaysOutOfSculptedMaps(t *testing.T) {
	w := testWorld()
	for i, c := range []struct {
		kod   string
		ver   int32
		sehir bool
	}{{"kanyon", yontuMinClient - 1, true}, {"kul", yontuMinClient - 1, true}, {"kanyon", yontuMinClient, false}, {"orman", yontuMinClient - 1, false}} {
		tc := newTestClient(t)
		h, id := w.data.MapsByKod[c.kod], int64(20+i)
		x, z := h.Entry()
		res := w.join(evJoin{conn: tc.conn, ticket: session.WorldTicket{AccountID: id, CharacterID: id},
			char: &store.Character{ID: id, AccountID: id, Name: "Surum", MapID: h.ID, X: x, Z: z, Level: 40,
				Class: int16(pb.CharacterClass_CLASS_WARRIOR), Faction: 1, HP: 100}, clientVer: c.ver})
		if res.player == nil || w.onCityMap(res.player.X, res.player.Z) != c.sehir {
			t.Fatalf("%s, istemci %d: şehirde mi başlamalı: %v", c.kod, c.ver, c.sehir)
		}
	}
	p, _ := join(t, w, 40, "Gezgin", 0, 0)
	w.placeGates()
	g := w.gates[0].cfg
	for _, ver := range []int32{yontuMinClient - 1, yontuMinClient} {
		p.clientVer = ver
		w.teleport(p, g.X, g.Z)
		w.handleGateTravel(p, &pb.GateTravelRequest{MapId: w.data.MapsByKod["kanyon"].ID})
		if gecti := !w.onCityMap(p.X, p.Z); gecti != (ver >= yontuMinClient) {
			t.Fatalf("istemci %d kanyona geçti mi: %v", ver, gecti)
		}
	}
}

func TestJoinWithWrongMapStartsInCity(t *testing.T) {
	w := testWorld()
	tc := newTestClient(t)
	// Kayıtta harita 3 yazıyor ama konum şehrin haritasında: tutarsız → şehir.
	res := w.join(evJoin{conn: tc.conn, ticket: session.WorldTicket{AccountID: 9, CharacterID: 9},
		char: &store.Character{ID: 9, AccountID: 9, Name: "Kayip", MapID: 3, X: 100, Z: 100, Level: 1,
			Class: int16(pb.CharacterClass_CLASS_WARRIOR), Faction: 1, HP: 100}})
	if res.player == nil {
		t.Fatal("giriş başarısız")
	}
	s := w.data.Genel.Sehir
	if res.player.X != s.X || res.player.Z != s.Z {
		t.Fatalf("şehirde başlamalı: (%.0f, %.0f)", res.player.X, res.player.Z)
	}
	ew := res.resp.GetEnterWorldResp()
	if ew.Character.MapId != 1 || ew.MapMax.X != 1024 {
		t.Fatalf("şehrin haritası bildirilmeli: %v", ew)
	}
}

func TestPopulateAllMaps(t *testing.T) {
	w := testWorld()
	w.data = loadTestData() // bölgelerle birlikte
	w.Populate()
	perMap := map[int32]int{}
	for _, m := range w.monsters {
		if m.isBoss {
			continue
		}
		if h := w.data.MapAt(m.X, m.Z); h != nil {
			perMap[h.ID]++
		} else {
			t.Fatalf("%s haritaların dışında doğdu: (%.0f, %.0f)", m.Name, m.X, m.Z)
		}
	}
	for id := int32(1); id <= 4; id++ {
		if perMap[id] < 50 {
			t.Fatalf("%d. haritada canavar az: %d", id, perMap[id])
		}
	}
	if len(w.gates) < 7 {
		t.Fatalf("geçit taşları eksik: %d", len(w.gates))
	}
	for range 40 {
		w.doTick()
	}
}
