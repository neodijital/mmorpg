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
