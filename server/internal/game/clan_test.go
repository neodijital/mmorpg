package game

import (
	"testing"
	"time"

	"mmo/internal/pb"
	"mmo/internal/store"
)

// clanPlayer: klan testleri için yeni istemcili, istenen seviye ve Gold'lu oyuncu.
func clanPlayer(t *testing.T, w *World, id int64, name string, level int32, gold int64) (*Player, *testClient) {
	t.Helper()
	p, tc := join(t, w, id, name, 100, 100)
	p.clientVer = clanMinClient
	p.Level, p.gold = level, gold
	return p, tc
}

// lastClanOp: kuyruğa giren son veritabanı işlemi (yoksa nil).
func lastClanOp(w *World) *store.MarketOp {
	w.saver.mu.Lock()
	defer w.saver.mu.Unlock()
	for i := len(w.saver.order) - 1; i >= 0; i-- {
		if op := w.saver.order[i].op; op != nil {
			return op
		}
	}
	return nil
}

// lastError: istemciye giden son hata mesajı (yoksa boş).
func lastError(tc *testClient) string {
	msg := ""
	for {
		select {
		case env := <-tc.in:
			if e := env.GetError(); e != nil {
				msg = e.Message
			}
		case <-time.After(30 * time.Millisecond):
			return msg
		}
	}
}

func mustCreateClan(t *testing.T, w *World, p *Player, name string) *Clan {
	t.Helper()
	w.handleClanCreate(p, &pb.ClanCreateRequest{Name: name})
	c := w.clanOf(p)
	if c == nil {
		t.Fatalf("%s klanı kurulamadı", name)
	}
	return c
}

func inviteAndAccept(t *testing.T, w *World, from, to *Player) {
	t.Helper()
	w.handleClanInvite(from, &pb.ClanInviteRequest{TargetName: to.Name})
	w.handleClanInviteReply(to, &pb.ClanInviteReply{Accept: true})
}

func TestClanCreate(t *testing.T) {
	w := testWorld()
	cfg := w.clanCfg()
	if cfg.Kurma.Seviye != 20 || cfg.Kurma.Gold != 1_000_000 {
		t.Fatalf("klanlar.yaml kurma değerleri (Yavuz onayı 19.12.2026): %+v", cfg.Kurma)
	}
	p, tc := clanPlayer(t, w, 1, "Kurucu", 19, 5_000_000)

	w.handleClanCreate(p, &pb.ClanCreateRequest{Name: "Kurt Ordusu"})
	if w.clanOf(p) != nil || p.gold != 5_000_000 {
		t.Fatal("20. seviyenin altında klan kurulmamalı")
	}
	p.Level, p.gold = 20, 999_999
	w.handleClanCreate(p, &pb.ClanCreateRequest{Name: "Kurt Ordusu"})
	if w.clanOf(p) != nil || p.gold != 999_999 {
		t.Fatal("1.000.000 Gold'dan azla klan kurulmamalı")
	}
	p.gold = 1_500_000
	for _, bad := range []string{"ab", "Kurt  Ordusu", "Kurt_Ordusu", "x!y", "Çokuzunbirklanadı1", ""} {
		w.handleClanCreate(p, &pb.ClanCreateRequest{Name: bad})
		if w.clanOf(p) != nil {
			t.Fatalf("geçersiz ad kabul edildi: %q", bad)
		}
	}
	tc.drain()

	c := mustCreateClan(t, w, p, "  Kurt Ordusu ")
	if c.name != "Kurt Ordusu" || c.faction != p.Faction || p.gold != 500_000 {
		t.Fatalf("klan: %q ırk %v, kalan Gold %d (500.000 olmalı)", c.name, c.faction, p.gold)
	}
	if m := c.members[p.char.ID]; m == nil || m.role != pb.ClanRole_CLAN_LEADER {
		t.Fatal("kuran Lider olmalı")
	}
	if p.Clan != "Kurt Ordusu" || !p.lookDirty || p.info().Clan != "Kurt Ordusu" {
		t.Fatal("klan adı oyuncunun varlık bilgisinde görünmeli")
	}
	op := lastClanOp(w)
	if op == nil || len(op.ClanSaves) != 1 || len(op.ClanMemberSaves) != 1 || len(op.Chars) != 1 || op.Chars[0].Gold != 500_000 {
		t.Fatalf("klan ve düşen Gold aynı işlemde yazılmalı: %+v", op)
	}
	if lv := w.clanLevel(c); lv.Seviye != 1 || lv.Uye != 20 {
		t.Fatalf("yeni klan 1. seviye, 20 üye yeri: %+v", lv)
	}

	// Zaten klandayken yeni klan kurulamaz.
	w.handleClanCreate(p, &pb.ClanCreateRequest{Name: "Baska"})
	if len(w.clans) != 1 || p.gold != 500_000 {
		t.Fatal("klandayken ikinci klan kurulmamalı")
	}
	// Ad benzersiz (büyük/küçük harf ve Türkçe harf farkı sayılmaz).
	q, qc := clanPlayer(t, w, 2, "Ikinci", 30, 3_000_000)
	for _, same := range []string{"kurt ordusu", "KURT ORDUSU", "Kürt Ordusu"} {
		w.handleClanCreate(q, &pb.ClanCreateRequest{Name: same})
		if w.clanOf(q) != nil {
			t.Fatalf("%q aynı ad sayılmalı", same)
		}
	}
	if e := lastError(qc); e != "Bu adda bir klan var." {
		t.Fatalf("hata: %q", e)
	}
}

func TestClanInviteAndJoin(t *testing.T) {
	w := testWorld()
	lead, _ := clanPlayer(t, w, 1, "Lider", 30, 2_000_000)
	c := mustCreateClan(t, w, lead, "Demir Yumruk")

	other, _ := clanPlayer(t, w, 2, "Oteki", 30, 0)
	other.Faction = pb.Faction_FACTION_SECOND
	w.handleClanInvite(lead, &pb.ClanInviteRequest{TargetName: "Oteki"})
	if _, ok := w.clanInvites[other.char.ID]; ok {
		t.Fatal("başka ırktan oyuncu davet edilmemeli")
	}

	old, _ := clanPlayer(t, w, 3, "Eski", 30, 0)
	old.clientVer = clanMinClient - 1
	w.handleClanInvite(lead, &pb.ClanInviteRequest{TargetName: "Eski"})
	if _, ok := w.clanInvites[old.char.ID]; ok {
		t.Fatal("eski istemcili oyuncu davet edilmemeli")
	}

	a, ac := clanPlayer(t, w, 4, "Aday", 5, 0)
	w.handleClanInvite(lead, &pb.ClanInviteRequest{TargetName: "aday"})
	var got *pb.ClanInvite
	for got == nil {
		got = ac.next(t).GetClanInvite()
	}
	if got.ClanName != "Demir Yumruk" || got.FromName != "Lider" {
		t.Fatalf("davet: %+v", got)
	}
	// Reddedince katılmaz.
	w.handleClanInviteReply(a, &pb.ClanInviteReply{Accept: false})
	if w.clanOf(a) != nil {
		t.Fatal("reddeden katılmamalı")
	}
	// Davetsiz kabul işe yaramaz.
	w.handleClanInviteReply(a, &pb.ClanInviteReply{Accept: true})
	if w.clanOf(a) != nil {
		t.Fatal("davet yokken katılmamalı")
	}
	inviteAndAccept(t, w, lead, a)
	if w.clanOf(a) != c || c.members[a.char.ID].role != pb.ClanRole_CLAN_MEMBER || a.Clan != "Demir Yumruk" {
		t.Fatal("davet kabul edilince Üye olarak katılmalı")
	}
	// Üye davet edemez.
	b, _ := clanPlayer(t, w, 5, "Bekci", 5, 0)
	w.handleClanInvite(a, &pb.ClanInviteRequest{TargetName: "Bekci"})
	if _, ok := w.clanInvites[b.char.ID]; ok {
		t.Fatal("Üye davet edememeli")
	}
	// Süresi dolan davet.
	w.handleClanInvite(lead, &pb.ClanInviteRequest{TargetName: "Bekci"})
	inv := w.clanInvites[b.char.ID]
	inv.expires = time.Now().Add(-time.Second)
	w.clanInvites[b.char.ID] = inv
	w.handleClanInviteReply(b, &pb.ClanInviteReply{Accept: true})
	if w.clanOf(b) != nil {
		t.Fatal("süresi dolan davetle katılmamalı")
	}
	// Klan dolunca davet edilemez (1. seviye: 20 kişi).
	for i := int64(100); int32(len(c.members)) < w.clanLevel(c).Uye; i++ {
		c.members[i] = &clanMember{charID: i, name: "Dolgu", role: pb.ClanRole_CLAN_MEMBER}
	}
	w.handleClanInvite(lead, &pb.ClanInviteRequest{TargetName: "Bekci"})
	if _, ok := w.clanInvites[b.char.ID]; ok {
		t.Fatal("dolu klana davet gitmemeli")
	}
	// Başka klandaki oyuncu davet edilemez.
	x, _ := clanPlayer(t, w, 6, "Xkurucu", 30, 2_000_000)
	mustCreateClan(t, w, x, "Baska Klan")
	delete(c.members, 100)
	w.handleClanInvite(lead, &pb.ClanInviteRequest{TargetName: "Xkurucu"})
	if _, ok := w.clanInvites[x.char.ID]; ok {
		t.Fatal("başka klandaki oyuncu davet edilmemeli")
	}
}

func TestClanLeaveAndWait(t *testing.T) {
	w := testWorld()
	lead, _ := clanPlayer(t, w, 1, "Lider", 30, 2_000_000)
	c := mustCreateClan(t, w, lead, "Gece Bekcileri")
	a, _ := clanPlayer(t, w, 2, "Ayrilan", 25, 2_000_000)
	inviteAndAccept(t, w, lead, a)

	// Lider devretmeden ayrılamaz.
	w.handleClanLeave(lead)
	if w.clanOf(lead) != c {
		t.Fatal("Lider ayrılamamalı")
	}
	w.handleClanLeave(a)
	if w.clanOf(a) != nil || c.members[a.char.ID] != nil || a.Clan != "" {
		t.Fatal("üye ayrılabilmeli")
	}
	if op := lastClanOp(w); op == nil || len(op.ClanMemberDeletes) != 1 || len(op.Chars) != 1 {
		t.Fatalf("ayrılma ve ayrılma zamanı aynı işlemde yazılmalı: %+v", op)
	}
	// 24 saat ne davet edilir ne klan kurar.
	w.handleClanInvite(lead, &pb.ClanInviteRequest{TargetName: "Ayrilan"})
	if _, ok := w.clanInvites[a.char.ID]; ok {
		t.Fatal("ayrılan 24 saat davet edilmemeli")
	}
	w.handleClanCreate(a, &pb.ClanCreateRequest{Name: "Yeni Ev"})
	if w.clanOf(a) != nil {
		t.Fatal("ayrılan 24 saat klan kurmamalı")
	}
	if d := w.clanJoinWait(a, time.Now()); d < 23*time.Hour || d > 24*time.Hour {
		t.Fatalf("bekleme 24 saat olmalı: %v", d)
	}
	// Süre dolunca girebilir.
	a.progress.Klan.AyrilmaMs = time.Now().Add(-24*time.Hour - time.Minute).UnixMilli()
	inviteAndAccept(t, w, lead, a)
	if w.clanOf(a) != c {
		t.Fatal("24 saat sonra yeniden girebilmeli")
	}
	// Çıkarılana bekleme yok.
	w.handleClanKick(lead, &pb.ClanKickRequest{CharacterId: a.char.ID})
	if w.clanOf(a) != nil || w.clanJoinWait(a, time.Now()) != 0 {
		t.Fatal("çıkarılan klandan düşmeli, beklemesi olmamalı")
	}
	inviteAndAccept(t, w, lead, a)
	if w.clanOf(a) != c {
		t.Fatal("çıkarılan hemen yeniden girebilmeli")
	}

	// Tek kalan lider klanı dağıtır; ad boşa çıkar.
	w.handleClanDisband(lead)
	if w.clans[c.id] == nil {
		t.Fatal("üye varken klan dağıtılmamalı")
	}
	w.handleClanKick(lead, &pb.ClanKickRequest{CharacterId: a.char.ID})
	w.handleClanDisband(lead)
	if w.clans[c.id] != nil || w.clanOf(lead) != nil || lead.Clan != "" || w.clanJoinWait(lead, time.Now()) != 0 {
		t.Fatal("tek kalan lider klanı dağıtabilmeli, beklemesi olmamalı")
	}
	if op := lastClanOp(w); op == nil || len(op.ClanDeletes) != 1 {
		t.Fatalf("dağılan klan silinmeli: %+v", op)
	}
	mustCreateClan(t, w, a, "Gece Bekcileri")
}

func TestClanRolesAndKick(t *testing.T) {
	w := testWorld()
	lead, _ := clanPlayer(t, w, 1, "Lider", 30, 2_000_000)
	c := mustCreateClan(t, w, lead, "Kartal")
	var ps []*Player
	for i, n := range []string{"Bir", "Iki", "Uc", "Dort", "Bes"} {
		p, _ := clanPlayer(t, w, int64(10+i), n, 20, 0)
		inviteAndAccept(t, w, lead, p)
		ps = append(ps, p)
	}
	bir, iki, uc, dort, bes := ps[0], ps[1], ps[2], ps[3], ps[4]
	role := func(p *Player) pb.ClanRole { return c.members[p.char.ID].role }

	// Üye rol veremez, çıkaramaz.
	w.handleClanRole(bir, &pb.ClanRoleRequest{CharacterId: iki.char.ID, Role: pb.ClanRole_CLAN_OFFICER})
	w.handleClanKick(bir, &pb.ClanKickRequest{CharacterId: iki.char.ID})
	if role(iki) != pb.ClanRole_CLAN_MEMBER || w.clanOf(iki) != c {
		t.Fatal("Üye rol verememeli ve çıkaramamalı")
	}
	// En çok 3 Yardımcı.
	for _, p := range []*Player{bir, iki, uc, dort} {
		w.handleClanRole(lead, &pb.ClanRoleRequest{CharacterId: p.char.ID, Role: pb.ClanRole_CLAN_OFFICER})
	}
	if role(bir) != pb.ClanRole_CLAN_OFFICER || role(uc) != pb.ClanRole_CLAN_OFFICER || role(dort) != pb.ClanRole_CLAN_MEMBER {
		t.Fatal("ilk 3 Yardımcı olmalı, 4.'sü olmamalı")
	}
	// Yardımcı davet edebilir, Üyeyi çıkarır, Yardımcıyı ve Lideri çıkaramaz.
	w.handleClanKick(bir, &pb.ClanKickRequest{CharacterId: iki.char.ID})
	w.handleClanKick(bir, &pb.ClanKickRequest{CharacterId: lead.char.ID})
	if w.clanOf(iki) != c || w.clanOf(lead) != c {
		t.Fatal("Yardımcı Yardımcıyı ya da Lideri çıkaramamalı")
	}
	w.handleClanKick(bir, &pb.ClanKickRequest{CharacterId: bes.char.ID})
	if w.clanOf(bes) != nil {
		t.Fatal("Yardımcı Üyeyi çıkarabilmeli")
	}
	inviteAndAccept(t, w, bir, bes)
	if w.clanOf(bes) != c {
		t.Fatal("Yardımcı davet edebilmeli")
	}
	// Yardımcı rol veremez.
	w.handleClanRole(bir, &pb.ClanRoleRequest{CharacterId: dort.char.ID, Role: pb.ClanRole_CLAN_OFFICER})
	if role(dort) != pb.ClanRole_CLAN_MEMBER {
		t.Fatal("Yardımcı rol verememeli")
	}
	// Lider Yardımcıyı indirir ve çevrimdışı üyeyi de çıkarabilir.
	w.handleClanRole(lead, &pb.ClanRoleRequest{CharacterId: uc.char.ID, Role: pb.ClanRole_CLAN_MEMBER})
	if role(uc) != pb.ClanRole_CLAN_MEMBER {
		t.Fatal("Lider Yardımcıyı Üye yapabilmeli")
	}
	w.removePlayer(dort, "test")
	w.handleClanKick(lead, &pb.ClanKickRequest{CharacterId: dort.char.ID})
	if c.members[dort.char.ID] != nil {
		t.Fatal("çevrimdışı üye çıkarılabilmeli")
	}
	// Liderliği devret: yeni lider, eski lider Yardımcı (yer varsa).
	w.handleClanRole(lead, &pb.ClanRoleRequest{CharacterId: bes.char.ID, Role: pb.ClanRole_CLAN_LEADER})
	if role(bes) != pb.ClanRole_CLAN_LEADER || role(lead) != pb.ClanRole_CLAN_OFFICER {
		t.Fatalf("devir: yeni %v eski %v", role(bes), role(lead))
	}
	leaders := 0
	for _, m := range c.members {
		if m.role == pb.ClanRole_CLAN_LEADER {
			leaders++
		}
	}
	if leaders != 1 {
		t.Fatalf("klanda tek Lider olmalı: %d", leaders)
	}
	// Eski lider artık ayrılabilir.
	w.handleClanLeave(lead)
	if w.clanOf(lead) != nil {
		t.Fatal("devrettikten sonra ayrılabilmeli")
	}
}

func TestClanDonationLimit(t *testing.T) {
	w := testWorld()
	cfg := w.clanCfg()
	lead, _ := clanPlayer(t, w, 1, "Bagisci", 30, 1_000_000+3_000_000)
	c := mustCreateClan(t, w, lead, "Altin Kese")

	w.handleClanDonate(lead, &pb.ClanDonateRequest{Tier: 9})
	if lead.gold != 3_000_000 {
		t.Fatal("geçersiz kademe Gold almamalı")
	}
	tiers := []int32{2, 1, 0}
	var gold, xp, para int64
	for _, i := range tiers {
		w.handleClanDonate(lead, &pb.ClanDonateRequest{Tier: i})
		k := cfg.Bagis.Kademeler[i]
		gold, xp, para = gold+k.Gold, xp+k.XP, para+k.Para
	}
	if lead.gold != 3_000_000-gold || c.xp != xp || lead.progress.Klan.Para != para || c.members[lead.char.ID].donated != gold {
		t.Fatalf("bağış: Gold %d, XP %d, para %d, bağış %d", lead.gold, c.xp, lead.progress.Klan.Para, c.members[lead.char.ID].donated)
	}
	if gold != 260_000 || xp != 260 || para != 305 {
		t.Fatalf("kademeler (10k/50k/200k → XP 10/50/200, para 10/55/240) değişmiş: %d %d %d", gold, xp, para)
	}
	op := lastClanOp(w)
	if op == nil || len(op.ClanSaves) != 1 || op.ClanSaves[0].XP != xp || len(op.Chars) != 1 || op.Chars[0].Gold != lead.gold {
		t.Fatalf("bağış Gold'la aynı işlemde yazılmalı: %+v", op)
	}
	// 4. bağış olmaz.
	w.handleClanDonate(lead, &pb.ClanDonateRequest{Tier: 0})
	if lead.gold != 3_000_000-gold || c.xp != xp {
		t.Fatal("günde 3'ten fazla bağış olmamalı")
	}
	if ci := w.clanInfo(lead, time.Now()); ci.DonationsLeft != 0 || ci.Points != para {
		t.Fatalf("ClanInfo: kalan %d, para %d", ci.DonationsLeft, ci.Points)
	}
	// Ertesi gün yine 3 hak.
	lead.progress.Klan.BagisGun = "2000-01-01"
	w.handleClanDonate(lead, &pb.ClanDonateRequest{Tier: 0})
	if c.xp != xp+10 {
		t.Fatal("yeni günde bağış yapılabilmeli")
	}
	// Gold yetmezse olmaz.
	lead.gold = 9_999
	w.handleClanDonate(lead, &pb.ClanDonateRequest{Tier: 0})
	if lead.gold != 9_999 || c.xp != xp+10 {
		t.Fatal("Gold yetmezken bağış olmamalı")
	}
	// Üye bağışı klanı seviye atlatır.
	if w.clanLevel(c).Seviye != 1 {
		t.Fatal("henüz 1. seviye olmalı")
	}
	c.xp = 1_990
	lead.gold, lead.progress.Klan.BagisGun = 100_000, "2000-01-01"
	w.handleClanDonate(lead, &pb.ClanDonateRequest{Tier: 0})
	if lv := w.clanLevel(c); lv.Seviye != 2 || lv.Uye != 25 {
		t.Fatalf("2.000 XP'de 2. seviye, 25 üye: %+v", lv)
	}
	// Klansız bağış olmaz.
	q, _ := clanPlayer(t, w, 2, "Klansiz", 30, 100_000)
	w.handleClanDonate(q, &pb.ClanDonateRequest{Tier: 0})
	if q.gold != 100_000 {
		t.Fatal("klansız bağış olmamalı")
	}
}

func TestClanShopLimit(t *testing.T) {
	w := testWorld()
	lead, lc := clanPlayer(t, w, 1, "Alici", 30, 1_000_000)
	c := mustCreateClan(t, w, lead, "Pazar Yeri")
	lead.inv = NewInventory(30)
	pr := w.clanProg(lead, time.Now())
	pr.Para = 1_000

	// Seviye kilidi: Altın Kutu 5. seviyede açılır.
	w.handleClanShopBuy(lead, &pb.ClanShopBuyRequest{Id: "altin_kutu"})
	if lead.inv.Count("altin_kutu") != 0 || pr.Para != 1_000 {
		t.Fatal("klan seviyesi yetmezken alınmamalı")
	}
	// Bilinmeyen satır.
	w.handleClanShopBuy(lead, &pb.ClanShopBuyRequest{Id: "koruma_tilsimi"})
	if pr.Para != 1_000 {
		t.Fatal("dükkânda olmayan eşya alınmamalı")
	}
	// Haftalık sınır: Büyük Can İksiri ×50, 20 para, haftada 5.
	s := w.clanCfg().ShopItem("buyuk_can")
	for range s.Sinir + 2 {
		w.handleClanShopBuy(lead, &pb.ClanShopBuyRequest{Id: "buyuk_can"})
	}
	if got := lead.inv.Count("buyuk_can_iksiri"); got != int(s.Adet*s.Sinir) {
		t.Fatalf("haftada %d kez alınmalı: %d iksir", s.Sinir, got)
	}
	if pr.Para != 1_000-s.Fiyat*int64(s.Sinir) || pr.Alinan["buyuk_can"] != s.Sinir {
		t.Fatalf("para %d, alınan %d", pr.Para, pr.Alinan["buyuk_can"])
	}
	if e := lastError(lc); e == "" {
		t.Fatal("sınır aşılınca hata gelmeli")
	}
	// Yeni hafta sınırı sıfırlar.
	pr.Hafta = "2000-01-03"
	w.handleClanShopBuy(lead, &pb.ClanShopBuyRequest{Id: "buyuk_can"})
	if lead.inv.Count("buyuk_can_iksiri") != int(s.Adet*(s.Sinir+1)) {
		t.Fatal("yeni haftada yine alınabilmeli")
	}
	// Klan 5. seviyede Altın Kutu açılır; para yetmezse alınmaz.
	c.xp = 60_000
	pr.Para = 249
	w.handleClanShopBuy(lead, &pb.ClanShopBuyRequest{Id: "altin_kutu"})
	if lead.inv.Count("altin_kutu") != 0 {
		t.Fatal("para yetmezken alınmamalı")
	}
	pr.Para = 500
	w.handleClanShopBuy(lead, &pb.ClanShopBuyRequest{Id: "altin_kutu"})
	w.handleClanShopBuy(lead, &pb.ClanShopBuyRequest{Id: "altin_kutu"})
	if lead.inv.Count("altin_kutu") != 1 || pr.Para != 250 {
		t.Fatalf("Altın Kutu haftada 1: %d kutu, para %d", lead.inv.Count("altin_kutu"), pr.Para)
	}
	// Çanta doluysa alınmaz, para gitmez.
	for i := range lead.inv.Slots {
		lead.inv.Slots[i] = Slot{ID: "gulyabani_pencesi", Count: 1}
	}
	w.handleClanShopBuy(lead, &pb.ClanShopBuyRequest{Id: "bronz_kutu"})
	if pr.Para != 250 {
		t.Fatal("çanta doluyken para düşmemeli")
	}
	// Klandan ayrılınca para kalır ama dükkân kapanır.
	q, _ := clanPlayer(t, w, 2, "Uye", 30, 0)
	inviteAndAccept(t, w, lead, q)
	w.clanProg(q, time.Now()).Para = 100
	w.handleClanLeave(q)
	q.inv = NewInventory(30)
	w.handleClanShopBuy(q, &pb.ClanShopBuyRequest{Id: "buyuk_can"})
	if q.progress.Klan.Para != 100 || q.inv.Count("buyuk_can_iksiri") != 0 {
		t.Fatal("ayrılınca klan parası kalmalı, dükkân kapanmalı")
	}
}

// Klan dükkânında parşömen, Koruma Tılsımı ve SC olmamalı (Yavuz isteği 19.12.2026).
func TestClanShopNoScrolls(t *testing.T) {
	w := testWorld()
	for _, s := range w.clanCfg().Dukkan {
		it := w.data.Items[s.Esya]
		if it.Tur == "parsomen" || it.Tur == "sc" || s.Esya == w.data.Upgrade.KorumaTilsimi {
			t.Fatalf("klan dükkânında %s satılmamalı", it.Ad)
		}
	}
}

func TestClanChat(t *testing.T) {
	w := testWorld()
	lead, lc := clanPlayer(t, w, 1, "Lider", 30, 1_000_000)
	mustCreateClan(t, w, lead, "Sohbet")
	a, ac := clanPlayer(t, w, 2, "Uye", 30, 0)
	inviteAndAccept(t, w, lead, a)
	_, oc := clanPlayer(t, w, 3, "Yabanci", 30, 0)
	lc.drain()
	ac.drain()
	oc.drain()

	w.handleChat(a, &pb.ChatSend{Channel: pb.ChatChannel_CHAT_CLAN, Text: "selam klan"})
	got := func(tc *testClient) bool {
		for {
			select {
			case env := <-tc.in:
				if m := env.GetChatMsg(); m != nil && m.Channel == pb.ChatChannel_CHAT_CLAN && m.Text == "selam klan" {
					return true
				}
			case <-time.After(50 * time.Millisecond):
				return false
			}
		}
	}
	if !got(lc) || !got(ac) {
		t.Fatal("klan mesajı üyelere gitmeli")
	}
	if got(oc) {
		t.Fatal("klan mesajı klan dışına gitmemeli")
	}
}

func TestLoadClans(t *testing.T) {
	w := testWorld()
	now := time.Now()
	w.LoadClans([]store.ClanRow{
		{ID: 3, Name: "Liderli", Faction: 1, XP: 8_000},
		{ID: 7, Name: "Lidersiz", Faction: 1},
		{ID: 9, Name: "Bos", Faction: 2},
	}, []store.ClanMemberInfo{
		{ClanMemberRow: store.ClanMemberRow{CharacterID: 1, ClanID: 3, Role: 2, JoinedAt: now}, Name: "Ayse", Level: 40},
		{ClanMemberRow: store.ClanMemberRow{CharacterID: 2, ClanID: 7, Role: 0, JoinedAt: now.Add(-time.Hour)}, Name: "Eski"},
		{ClanMemberRow: store.ClanMemberRow{CharacterID: 3, ClanID: 7, Role: 1, JoinedAt: now}, Name: "Yardimci"},
		{ClanMemberRow: store.ClanMemberRow{CharacterID: 4, ClanID: 99, Role: 0, JoinedAt: now}, Name: "Kayip"},
	}, []int64{5})
	if w.clans[9] != nil || w.clans[3] == nil || w.clans[7] == nil || w.nextClanID != 9 {
		t.Fatalf("boş klan silinmeli: %v, sıradaki numara %d", len(w.clans), w.nextClanID)
	}
	if w.clans[7].members[3].role != pb.ClanRole_CLAN_LEADER || w.clans[7].members[2].role != pb.ClanRole_CLAN_MEMBER {
		t.Fatal("lidersiz klanda Yardımcı lider olmalı")
	}
	op := lastClanOp(w)
	if op == nil || len(op.ClanMemberDeletes) != 2 || len(op.ClanDeletes) != 1 || len(op.ClanMemberSaves) != 1 {
		t.Fatalf("düzeltmeler yazılmalı: %+v", op)
	}
	// Giren üye klan adını taşır, seviyesi listede tazelenir.
	p, _ := join(t, w, 1, "Ayse", 100, 100)
	if p.Clan != "Liderli" || w.clanLevel(w.clanOf(p)).Seviye != 3 {
		t.Fatalf("girişte klan adı: %q", p.Clan)
	}
}
