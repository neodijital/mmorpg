package game

import (
	"strings"
	"testing"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
	"mmo/internal/session"
	"mmo/internal/store"
)

// Stat kuralı (oyun tarzları, Yavuz 18.12.2026): seviye başı toplam aynı, 200 sınırı, önizleme, sıfırlama, tek seferlik iade.

// Her sınıfta seviye başı otomatik + serbest toplamı eskisiyle (otomatik eski + 2 serbest) aynı kalmalı.
func TestStatKurali_SeviyeBasiToplam(t *testing.T) {
	d := loadTestData()
	eski := map[pb.CharacterClass]int32{ // eski otomatik artış toplamları (2/1/0/2, 1/2/0/1, 0/1/2/1, 1/0/2/1)
		pb.CharacterClass_CLASS_WARRIOR: 5, pb.CharacterClass_CLASS_ROGUE: 4,
		pb.CharacterClass_CLASS_MAGE: 4, pb.CharacterClass_CLASS_PRIEST: 4,
	}
	yeni := map[pb.CharacterClass]gamedata.Stats{
		pb.CharacterClass_CLASS_WARRIOR: {Guc: 1, Cev: 1, Zeka: 0, Day: 1},
		pb.CharacterClass_CLASS_ROGUE:   {Guc: 0, Cev: 1, Zeka: 0, Day: 1},
		pb.CharacterClass_CLASS_MAGE:    {Guc: 0, Cev: 0, Zeka: 1, Day: 1},
		pb.CharacterClass_CLASS_PRIEST:  {Guc: 0, Cev: 0, Zeka: 1, Day: 1},
	}
	if d.SerbestPuan != 4 {
		t.Fatalf("serbest puan seviye başı 4 olmalı: %d", d.SerbestPuan)
	}
	for c, old := range eski {
		sb := d.Classes[c].SeviyeBasi
		if sb != yeni[c] {
			t.Errorf("%v otomatik artış %+v olmalı: %+v", c, yeni[c], sb)
		}
		if got := sb.Guc + sb.Cev + sb.Zeka + sb.Day + d.SerbestPuan; got != old+2 {
			t.Errorf("%v seviye başı toplam %d olmalı: %d", c, old+2, got)
		}
	}
	if s := d.Genel.Stat; s.Sinir != 200 || s.Surum < 1 {
		t.Errorf("stat_sinir 200, stat_kurali_surumu en az 1 olmalı: %+v", s)
	}
}

func statPlayer(t *testing.T, w *World, level int32, x, z float32) *Player {
	t.Helper()
	p, _ := join(t, w, 1, "Ayse", x, z)
	p.Level = level
	p.alloc = gamedata.Stats{}
	w.recalc(p)
	return p
}

// 200 sınırı: taban + otomatik + serbest geçemez, eşya bonusu sayılmaz; önizleme Güç +1 → Saldırı +2.
func TestStatKurali_Sinir(t *testing.T) {
	w := testWorld()
	p := statPlayer(t, w, 60, 100, 100)
	base := w.data.BaseStats(p.Class, 60).Guc
	room := w.data.Genel.Stat.Sinir - base
	if w.freePoints(p) <= room {
		t.Fatalf("test için serbest puan sınırdan fazla olmalı: %d / %d", w.freePoints(p), room)
	}
	w.handleAddStat(p, &pb.AddStatRequest{Stat: pb.StatType_STAT_STR, Amount: room + 1})
	if p.alloc.Guc != 0 {
		t.Fatal("sınırı aşan puan basılmamalı")
	}
	if pi := p.statInfo[0]; pi.Base != base || pi.DAttack != 2 {
		t.Fatalf("önizleme: Güç %d, Saldırı +2 olmalı: %+v", base, pi)
	}
	w.handleAddStat(p, &pb.AddStatRequest{Stat: pb.StatType_STAT_STR, Amount: room})
	if own := ownStats(w.data, p).Guc; own != 200 || w.statRoom(p, pb.StatType_STAT_STR) != 0 {
		t.Fatalf("Güç 200'e gelmeli: %d", own)
	}
	w.handleAddStat(p, &pb.AddStatRequest{Stat: pb.StatType_STAT_STR, Amount: 1})
	if ownStats(w.data, p).Guc != 200 {
		t.Fatal("200'deki stata puan basılmamalı")
	}
	// Eşyadan gelen Güç sınıra sayılmaz.
	p.inv.Equip[pb.EquipSlot_EQUIP_WEAPON] = "alp_kilici" // +10 Güç
	w.recalc(p)
	if p.dv.Stats.Guc != 210 || p.statInfo[0].Base != 200 {
		t.Fatalf("eşyayla Güç 210, eşyasız 200 olmalı: %d / %d", p.dv.Stats.Guc, p.statInfo[0].Base)
	}
	// Dayanıklılık önizlemesi Can ve Defans gösterir.
	if pi := p.statInfo[3]; pi.DMaxHp != w.data.HPDayaniklilik || pi.DArmor < 1 {
		t.Fatalf("Dayanıklılık önizlemesi: %+v", pi)
	}
}

// Kâhya'da sıfırlama: Gold düşer (seviye² × katsayı), puanlar geri gelir; uzakta ve Gold yetmezken olmaz.
func TestStatKurali_Sifirlama(t *testing.T) {
	w := testWorld()
	k := w.data.Genel.Sehir.Kahya
	p := statPlayer(t, w, 30, 100, 100)
	w.handleAddStat(p, &pb.AddStatRequest{Stat: pb.StatType_STAT_DEX, Amount: 10})
	price := w.data.Genel.Stat.ResetPrice(30)
	if price != 30*30*w.data.Genel.Stat.SifirlamaKatsayi || price <= 0 {
		t.Fatalf("fiyat seviye² × katsayı olmalı: %d", price)
	}
	p.gold = price
	w.handleStatReset(p) // uzakta
	if p.alloc.Cev != 10 || p.gold != price {
		t.Fatal("Kâhya'dan uzakta sıfırlanmamalı")
	}
	p.X, p.Z = k.X, k.Z
	p.gold = price - 1
	w.handleStatReset(p)
	if p.alloc.Cev != 10 {
		t.Fatal("Gold yetmezken sıfırlanmamalı")
	}
	p.gold = price + 5
	w.handleStatReset(p)
	if p.alloc != (gamedata.Stats{}) || p.gold != 5 || w.freePoints(p) != w.data.FreePointsTotal(30) {
		t.Fatalf("sıfırlanmalı: alloc %+v gold %d puan %d", p.alloc, p.gold, w.freePoints(p))
	}
	if w.data.Genel.Stat.ResetPrice(60) <= w.data.Genel.Stat.ResetPrice(30) {
		t.Fatal("fiyat seviyeyle artmalı")
	}
}

// Eski kuralla dağıtılmış karakter: puanları girişte bir kere bedava iade edilir, ikinci girişte edilmez.
func TestStatKurali_TekSeferlikIade(t *testing.T) {
	w := testWorld()
	ch := &store.Character{ID: 7, AccountID: 7, Name: "Eski", MapID: 1, X: 100, Z: 100, Level: 30,
		Class: int16(pb.CharacterClass_CLASS_WARRIOR), Faction: 1, HP: 1_000_000, MP: 1_000_000,
		StatStr: 40, StatVit: 18, Inventory: []byte("[]"), Equipment: []byte("[]")}
	enter := func() (*Player, *testClient) {
		tc := newTestClient(t)
		res := w.join(evJoin{conn: tc.conn, ticket: session.WorldTicket{AccountID: 7, CharacterID: 7}, char: ch})
		if res.player == nil {
			t.Fatalf("giriş başarısız: %v", res.resp)
		}
		w.handle(evReady{player: res.player, conn: tc.conn})
		return res.player, tc
	}
	p, tc := enter()
	if p.alloc != (gamedata.Stats{}) || w.freePoints(p) != w.data.FreePointsTotal(30) || p.progress.StatSurum != w.data.Genel.Stat.Surum {
		t.Fatalf("puanlar iade edilmeli: alloc %+v puan %d sürüm %d", p.alloc, w.freePoints(p), p.progress.StatSurum)
	}
	if len(p.pendingNotes) != 1 || !strings.Contains(p.pendingNotes[0], "bedava iade") {
		t.Fatalf("girişte iade mesajı yazılmalı: %q", p.pendingNotes)
	}
	w.doTick()
	found := false
	deadline := time.After(2 * time.Second)
	for !found {
		select {
		case env := <-tc.in:
			if m := env.GetChatMsg(); m != nil && strings.Contains(m.Text, "bedava iade") {
				found = true
			}
		case <-deadline:
			t.Fatal("iade mesajı gelmeli")
		}
	}
	// Yeni kuralla dağıt, kaydet, çık ve yeniden gir: iade tekrarlanmamalı.
	w.handleAddStat(p, &pb.AddStatRequest{Stat: pb.StatType_STAT_STR, Amount: 20})
	p.char.StatStr, p.char.StatDex, p.char.StatInt, p.char.StatVit = p.alloc.Guc, p.alloc.Cev, p.alloc.Zeka, p.alloc.Day
	p.char.Progress = p.progress.marshal()
	w.removePlayer(p, "test")
	p2, _ := enter()
	if p2.alloc.Guc != 20 || len(p2.pendingNotes) != 0 {
		t.Fatalf("ikinci girişte puanlar iade edilmemeli: %+v", p2.alloc)
	}
}

// Yeni karakter doğrudan güncel sürümle başlar (iade mesajı yok).
func TestStatKurali_YeniKarakter(t *testing.T) {
	w := testWorld()
	p, _ := join(t, w, 1, "Yeni", 100, 100)
	if p.progress.StatSurum != w.data.Genel.Stat.Surum || len(p.pendingNotes) != 0 {
		t.Fatalf("yeni karakter güncel sürümle başlamalı: %d", p.progress.StatSurum)
	}
}

// Test botları sınırı aşmaz.
func TestStatKurali_BotSinir(t *testing.T) {
	w := testWorld()
	gm, _ := join(t, w, 1, "Yavuz", 100, 100)
	for _, c := range duelClasses {
		b := w.spawnTestBot(gm, false, 0, c, pb.Faction(2), 60, 120, 120, 0, 1)
		own := ownStats(w.data, b)
		for _, st := range statTypes {
			if v := statOf(own, st); v > w.data.Genel.Stat.Sinir {
				t.Errorf("%v botunun %v statı %d > sınır", c, st, v)
			}
		}
	}
}
