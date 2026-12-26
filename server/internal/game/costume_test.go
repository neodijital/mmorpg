package game

import (
	"strings"
	"testing"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

func wearCostume(w *World, p *Player, item, bonus string) {
	p.inv.Slots[0] = Slot{ID: item, Count: 1}
	w.handleUseItem(p, &pb.UseItemRequest{Slot: 0, Option: bonus})
}

func costumePlayer(t *testing.T, level int32) (*World, *Player) {
	t.Helper()
	w := pvpWorld()
	p := pvpPlayer(t, w, 1, "Yavuz", 1, level, 100, 100)
	p.Level = level
	w.recalc(p)
	p.HP = p.MaxHP
	return w, p
}

// Tam set (Yavuz kararı 23.12.2026): can 300, defans 40, atak %3.
func TestCostumeFullSetBonuses(t *testing.T) {
	for _, bonus := range gamedata.CostumeBonuses {
		w, p := costumePlayer(t, 60)
		base := p.dv
		wearCostume(w, p, "warie_kaski_7", bonus)
		wearCostume(w, p, "warie_zirhi_7", bonus)
		hp, arm, atk := p.dv.MaxHP-base.MaxHP, p.dv.Armor-base.Armor, float64(p.dv.Attack)/float64(base.Attack)
		switch bonus {
		case "can":
			if hp != 300 || arm != 0 || atk != 1 || p.HP != p.MaxHP {
				t.Fatalf("can: %d %d %v (can %d/%d)", hp, arm, atk, p.HP, p.MaxHP)
			}
		case "defans":
			if hp != 0 || arm != 40 || atk != 1 {
				t.Fatalf("defans: %d %d %v", hp, arm, atk)
			}
		case "atak":
			if hp != 0 || arm != 0 || atk < 1.025 || atk > 1.035 || p.dv.HealPower != base.HealPower {
				t.Fatalf("atak: %d %d %v", hp, arm, atk)
			}
		}
	}
}

func TestCostumeSameAtEveryLevel(t *testing.T) {
	w, p := costumePlayer(t, 1)
	base := p.dv.MaxHP
	wearCostume(w, p, "warie_zirhi_7", "can")
	if got := p.dv.MaxHP - base; got != 200 {
		t.Fatalf("1. seviyede de zırh +200 can vermeli: %d", got)
	}
}

func TestCostumeUseExtendHideExpire(t *testing.T) {
	w, p := costumePlayer(t, 60)
	base := p.dv.MaxHP
	wearCostume(w, p, "warie_zirhi_7", "") // bonus seçilmedi: eşya harcanmaz
	if p.inv.Slots[0].ID == "" || len(p.progress.Kostum) != 0 {
		t.Fatal("bonus seçilmeden kostüm takılmamalı")
	}
	wearCostume(w, p, "warie_zirhi_7", "can")
	if p.inv.Slots[0].ID != "" {
		t.Fatal("eşya harcanmalı")
	}
	o := p.progress.Kostum["zirh"]
	first := o.Until
	wearCostume(w, p, "warie_zirhi_7", "atak") // süre uzar, bonus değişmez
	if o.Bonus != "can" || o.Until-first != (7*24*time.Hour).Milliseconds() {
		t.Fatalf("uzatma yanlış: %+v", o)
	}
	look := func() bool {
		for _, g := range p.Gear {
			if g.Slot == pb.EquipSlot_EQUIP_COSTUME_ARMOR {
				return true
			}
		}
		return false
	}
	if !look() {
		t.Fatal("kostüm görünüşte olmalı")
	}
	w.handleCostumeHide(p, &pb.CostumeHideRequest{Slot: pb.EquipSlot_EQUIP_COSTUME_ARMOR, Hidden: true})
	if look() || p.dv.MaxHP != base+200 {
		t.Fatal("gizli kostüm görünmemeli, bonusu sürmeli")
	}
	p.progress = loadProgress(p.progress.marshal()) // kayıttan dönünce de sürer
	w.recalc(p)
	if p.dv.MaxHP != base+200 {
		t.Fatal("kayıttan sonra bonus kayboldu")
	}
	w.expireCostumes(p, time.UnixMilli(p.progress.Kostum["zirh"].Until+1))
	if len(p.progress.Kostum) != 0 || p.dv.MaxHP != base || p.HP > p.MaxHP {
		t.Fatal("süre dolunca bonus kalkmalı")
	}
}

func TestBoundItemsCannotLeave(t *testing.T) {
	w, p := costumePlayer(t, 60)
	p.inv.Slots[0] = Slot{ID: "warie_kaski_7", Count: 1}
	msg := w.checkMail(p, &pb.MailSendRequest{To: "Biri", Subject: "a", Body: "b", Items: []*pb.MailAttach{{Slot: 0, Count: 1}}})
	if !strings.Contains(msg, "bağlı") {
		t.Fatalf("bağlı eşya postalanmamalı: %q", msg)
	}
	w.handleMarketList(p, 1, &pb.MarketListRequest{Slot: 0, Count: 1, Price: 10})
	if p.inv.Slots[0].ID == "" {
		t.Fatal("bağlı eşya pazara konmamalı")
	}
	if itemSellPrice(w.data, w.data.Items["warie_kaski_7"], 0) != 0 {
		t.Fatal("bağlı eşya tüccara satılmamalı")
	}
}

// Kostüm istendiği an çantaya çıkarılır; baştan seçilen bonus ve süre eşyada kalır (Yavuz kararı 23.12.2026).
func TestCostumeRemoveKeepsBonus(t *testing.T) {
	w, p := costumePlayer(t, 60)
	base := p.dv.MaxHP
	const armor = pb.EquipSlot_EQUIP_COSTUME_ARMOR
	remove := func() { w.handleCostumeRemove(p, &pb.CostumeRemoveRequest{Slot: armor}) }
	wear := func(slot int32, bonus string) { w.handleUseItem(p, &pb.UseItemRequest{Slot: slot, Option: bonus}) }

	wearCostume(w, p, "warie_zirhi_7", "can")
	until := p.progress.Kostum["zirh"].Until
	kept := Slot{ID: "warie_zirhi_7", Count: 1, Bonus: "can", Until: until}
	remove()
	if p.inv.Slots[0] != kept || p.progress.Kostum["zirh"] != nil || p.dv.MaxHP != base || p.HP > p.MaxHP {
		t.Fatalf("çıkarılınca: %+v, azami can %d", p.inv.Slots[0], p.dv.MaxHP)
	}

	// Çantada, bankada ve kayıtta bonusu ile süresi kaybolmaz.
	if msg := w.transfer(p.inv, 0, p.inv, 4, 0); msg != "" || p.inv.Slots[4] != kept {
		t.Fatalf("çantada taşınınca: %q %+v", msg, p.inv.Slots[4])
	}
	bank := NewInventory(3)
	if msg := w.transfer(p.inv, 4, bank, -1, 0); msg != "" || bank.Slots[0] != kept {
		t.Fatalf("bankada: %q %+v", msg, bank.Slots[0])
	}
	bank.Slots[2], bank.Slots[0] = bank.Slots[0], Slot{}
	js, _ := bank.MarshalDB()
	if bank, _, _ = LoadInventory(w.data, 2, "", js, []byte("{}")); bank.Slots[0] != kept { // 3. yuva artık yok
		t.Fatalf("kayıttan sonra: %+v", bank.Slots[0])
	}
	if msg := w.transfer(bank, 0, p.inv, -1, 0); msg != "" || p.inv.Slots[0] != kept {
		t.Fatalf("bankadan alınca: %q %+v", msg, p.inv.Slots[0])
	}

	// Yeniden giyerken istenen bonusa bakılmaz; tak çıkar can doldurmaz.
	p.HP = 100
	wear(0, "atak")
	if o := p.progress.Kostum["zirh"]; o == nil || o.Bonus != "can" || o.Until != until || p.dv.MaxHP != base+200 || p.HP != 100 {
		t.Fatalf("yeniden giyince: %+v, can %d/%d", o, p.HP, p.dv.MaxHP)
	}
	if p.inv.Slots[0].ID != "" {
		t.Fatal("giyilen kostüm çantada kalmamalı")
	}

	// Üstünde kostüm varken çantadaki çıkarılmış olan giyilirse yer değiştirirler.
	remove()
	p.inv.Slots[1] = Slot{ID: "warie_zirhi_7", Count: 1}
	wear(1, "defans")
	wear(0, "")
	if p.progress.Kostum["zirh"].Bonus != "can" || p.inv.Slots[0].Bonus != "defans" || p.inv.Slots[0].Until == 0 {
		t.Fatalf("yer değiştirme: %+v / %+v", p.progress.Kostum["zirh"], p.inv.Slots[0])
	}

	// Çanta doluyken çıkmaz.
	for i := range p.inv.Slots {
		if p.inv.Slots[i].ID == "" {
			p.inv.Slots[i] = Slot{ID: "warie_kaski_7", Count: 1}
		}
	}
	remove()
	if p.progress.Kostum["zirh"] == nil {
		t.Fatal("çanta doluyken kostüm kaybolmamalı")
	}

	// Süresi çantada ve bankada da işler; takılmamış kostüm kalır.
	w.banks[p.char.AccountID] = NewInventory(2)
	w.banks[p.char.AccountID].Slots[1] = Slot{ID: "warie_kaski_7", Count: 1, Bonus: "atak", Until: until}
	w.expireCostumes(p, time.UnixMilli(until).Add(time.Hour))
	if p.inv.Slots[0].ID != "" || p.inv.Slots[1].ID != "warie_kaski_7" || w.banks[p.char.AccountID].Slots[1].ID != "" {
		t.Fatal("süresi dolan çıkarılmış kostüm çantadan ve bankadan silinmeli, takılmamış olan kalmalı")
	}
}

// 30 günlük kostüm takılana kadar satılır; süresi başlayınca bağlanır (yoksa el değiştirince süresi sıfırlanırdı).
func TestStartedCostumeBound(t *testing.T) {
	w, p := costumePlayer(t, 60)
	if w.bound(Slot{ID: "warie_zirhi_30", Count: 1}) || w.bound(Slot{ID: "doru_at_30", Count: 1}) {
		t.Fatal("kullanılmamış mağaza eşyası bağlı olmamalı")
	}
	p.inv.Slots[0] = Slot{ID: "warie_zirhi_30", Count: 1}
	offer := []tradeOffer{{slot: 0, id: "warie_zirhi_30", count: 1}}
	if !offerValid(p.inv, offer) {
		t.Fatal("kullanılmamış kostüm takas edilebilmeli")
	}
	w.useCostume(p, 0, w.data.Items["warie_zirhi_30"], "can")
	w.handleCostumeRemove(p, &pb.CostumeRemoveRequest{Slot: pb.EquipSlot_EQUIP_COSTUME_ARMOR})
	if p.inv.Slots[0].Until == 0 || !w.bound(p.inv.Slots[0]) || offerValid(p.inv, offer) {
		t.Fatalf("süresi başlamış kostüm el değiştirmemeli: %+v", p.inv.Slots[0])
	}
}
