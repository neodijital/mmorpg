package game

import (
	"fmt"
	"os"
	"strconv"
	"strings"
	"sync"
	"testing"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// Öldürme süresi tablosu (Çevik PvP dengesi, 17.12.2026): 60. seviye, Göksel set +7, buff'lar açık (Can, Defans;
// Savaşçı ve Çevik'te Atak SC). Saldıran gerçek bot yapay zekâsıyla vurur, hedef karşılık vermez, iksir içmez,
// iyileşmez; süre ilk hasardan ölüme. Saat sahtedir (sim_saat_test.go); yalnız PVP_TTK=1 ile çalışır:
//
//	PVP_TTK=1 go test -run TestPvPKillTimes -v -timeout 20m ./internal/game
//
// PVP_TTK_ONCE=1: Çevik dengesinden önceki değerlerle (Çevik can/sv 16, zırh çarpanı yok, Gölge Vuruşu oyunculara
// da 2,5, Zayıflatan Kesik oyunculara da -%40). PVP_TTK_TEKRAR: her eşleşme kaç kez (varsayılan 24).
// PVP_TTK_YOLLAR=1: altı oyun tarzı (Hançer/Okçu Çevik, Şifa/Atak Sağlıkçı; botBuilds), 6 × 6 tablo.

// oldRogueBalance: Çevik dengesinden önceki değerler (karşılaştırma için).
func oldRogueBalance(d *gamedata.Data) {
	c := d.Classes[pb.CharacterClass_CLASS_ROGUE]
	c.HPSeviyeBasi, c.ZirhCarpani = 16, 0
	d.Skills["golge_vurusu"].PvpCarpan = 0
	for i := range d.Skills["zayiflatan_kesik"].Etkiler {
		d.Skills["zayiflatan_kesik"].Etkiler[i].PvpOran = 0
	}
}

func killTime(t *testing.T, attB, defB botBuild, old bool) (secs float64) {
	simSaati(t, func(t *testing.T) { secs = killTimeSim(t, attB, defB, old) })
	return
}

func killTimeSim(t *testing.T, attB, defB botBuild, old bool) float64 {
	att := attB.class
	w := pvpWorld()
	simHazirla(w)
	if old {
		oldRogueBalance(w.data)
	}
	cfg := &w.data.Genel.GM.TestBotlari
	cfg.Acik, cfg.Buff, cfg.EsyaSeviyesi, cfg.Arti, cfg.Iksir, cfg.DirilmeSn = true, true, 60, 7, 0, 1e6
	gm := simOyuncu(t, w, "Yavuz", 950, 950)
	gm.gm = true
	gm.pvpSafeUntil = time.Now().Add(time.Hour)
	a := w.spawnBuildBot(gm, false, 0, attB, pb.Faction(2), 60, 500, 500, 0, 1)
	tg := w.spawnBuildBot(gm, true, 0, defB, pb.Faction(1), 60, 500, 503, 0, 1)
	for _, p := range []*Player{a, tg} {
		ttkAccessories(t, w, p, os.Getenv("PVP_TTK_TAKI"), os.Getenv("PVP_TTK_TAKI_ARTISIZ") != "")
	}
	// Hedef pasif: bot döngüsünden çıkar.
	w.testBots = w.testBots[:1]
	now := time.Now()
	for _, p := range []*Player{a, tg} {
		p.fx = effects{}
		for _, fx := range []string{gamedata.FxSifaciCan, gamedata.FxSifaciDefans, gamedata.FxScAtak} {
			// Atak SC yalnız fiziksel vuran saldırana: Savaşçı, Çevik, Atak Sağlıkçı.
			if fx == gamedata.FxScAtak && (p != a || (att != pb.CharacterClass_CLASS_WARRIOR && att != pb.CharacterClass_CLASS_ROGUE && attB.yol != botAtak)) {
				continue
			}
			w.applyEffect(nil, &p.Entity, &p.fx, gamedata.SkillEffect{Tur: fx, Sure: 600}, now)
		}
		for k := range p.inv.Slots {
			if it := w.data.Items[p.inv.Slots[k].ID]; it != nil && it.IsBuffScroll() {
				p.inv.Slots[k] = Slot{}
			}
		}
		w.recalc(p)
		p.HP, p.MP = p.MaxHP, p.dv.MaxMP
	}
	var start time.Time
	deadline := time.Now().Add(150 * time.Second)
	for time.Now().Before(deadline) {
		time.Sleep(100*time.Millisecond + simAdim)
		w.doTick()
		if start.IsZero() && tg.HP < tg.MaxHP {
			start = time.Now()
		}
		if tg.Dead {
			return time.Since(start).Seconds()
		}
	}
	return -1
}

// ttkAccessories: PVP_TTK_TAKI ile takı senaryosu (takı birleştirme ve set bonusu ölçümü, 18.12.2026).
//
//	nadir2:  2 Kadim Kor Yüzüğü, 2 Lav Taşı Küpe, Kor Kalbi Kolye, Volkan Kemeri, hepsi +2
//	efsane3: sınıfın Efsane seti: kemer, kolye, 2 küpe, 2 yüzük +3, silah +7 (5 farklı parça); zırh Göksel +7 kalır
//
// artisiz: takıların artısı 0 (birleştirmeden önceki durum).
func ttkAccessories(t *testing.T, w *World, p *Player, mode string, artisiz bool) {
	if mode == "" {
		return
	}
	put := func(s pb.EquipSlot, kod string, plus int) {
		if w.data.Items[kod] == nil {
			t.Fatalf("eşya yok: %s", kod)
		}
		if artisiz && s != pb.EquipSlot_EQUIP_WEAPON {
			plus = 0
		}
		p.inv.Equip[s], p.inv.EquipPlus[s] = kod, plus
	}
	switch mode {
	case "nadir2":
		put(pb.EquipSlot_EQUIP_RING1, "kadim_kor_yuzugu", 2)
		put(pb.EquipSlot_EQUIP_RING2, "kadim_kor_yuzugu", 2)
		put(pb.EquipSlot_EQUIP_EARRING1, "lav_tasi_kupe", 2)
		put(pb.EquipSlot_EQUIP_EARRING2, "lav_tasi_kupe", 2)
		put(pb.EquipSlot_EQUIP_NECKLACE, "kor_kalbi_kolye", 2)
		put(pb.EquipSlot_EQUIP_BELT, "volkan_kemeri", 2)
	case "efsane3":
		pre := map[pb.CharacterClass]string{pb.CharacterClass_CLASS_WARRIOR: "alp", pb.CharacterClass_CLASS_ROGUE: "akinci",
			pb.CharacterClass_CLASS_MAGE: "kam", pb.CharacterClass_CLASS_PRIEST: "otaci"}[p.Class]
		e := "efsane_" + pre + "_"
		put(pb.EquipSlot_EQUIP_RING1, e+"yuzugu", 3)
		put(pb.EquipSlot_EQUIP_RING2, e+"yuzugu", 3)
		put(pb.EquipSlot_EQUIP_EARRING1, e+"kupesi", 3)
		put(pb.EquipSlot_EQUIP_EARRING2, e+"kupesi", 3)
		put(pb.EquipSlot_EQUIP_NECKLACE, e+"gerdanligi", 3)
		put(pb.EquipSlot_EQUIP_BELT, e+"kemeri", 3)
		if !w.data.Items[e+"silahi"].MeetsStatReq(ownStats(w.data, p)) {
			t.Logf("%s: Efsane silahın stat şartı tutmuyor", p.Name)
		}
		put(pb.EquipSlot_EQUIP_WEAPON, e+"silahi", 7)
	case "zindan", "zindan_bonussuz": // Gravelord silahları; ikincisinde özel bonusları kapalı (etkinin ölçümü, 26.12.2026)
		kod := map[pb.CharacterClass]string{pb.CharacterClass_CLASS_WARRIOR: "kilici", pb.CharacterClass_CLASS_ROGUE: "hanceri",
			pb.CharacterClass_CLASS_MAGE: "asasi", pb.CharacterClass_CLASS_PRIEST: "topuzu"}[p.Class]
		if eski := w.data.Items[p.inv.Equip[pb.EquipSlot_EQUIP_WEAPON]]; eski.IsBow() {
			kod = "yayi"
		} else if p.Class == pb.CharacterClass_CLASS_PRIEST && eski.Req.Stat == "guc" {
			return // Atak Sağlıkçısı'nın zindan silahı yok
		}
		kod = "mezar_krali_" + kod
		if mode == "zindan_bonussuz" {
			it := *w.data.Items[kod]
			it.Ozel = gamedata.OzelBonus{}
			w.data.Items[kod] = &it
		}
		put(pb.EquipSlot_EQUIP_WEAPON, kod, 7)
	default:
		t.Fatalf("PVP_TTK_TAKI bilinmiyor: %s", mode)
	}
}

func TestPvPKillTimes(t *testing.T) {
	if os.Getenv("PVP_TTK") == "" {
		t.Skip("PVP_TTK=1 ile çalışır")
	}
	old := os.Getenv("PVP_TTK_ONCE") != ""
	rep := 24
	if n, err := strconv.Atoi(os.Getenv("PVP_TTK_TEKRAR")); err == nil && n > 0 {
		rep = n
	}
	var cls []botBuild
	for _, c := range botClassOrder {
		cls = append(cls, botBuild{class: c})
	}
	if os.Getenv("PVP_TTK_YOLLAR") != "" { // altı oyun tarzı (5. aşama)
		cls = botBuilds
	}
	res := make([][][]float64, len(cls))
	var wg sync.WaitGroup
	var mu sync.Mutex
	sem := make(chan struct{}, 8)
	for i := range cls {
		res[i] = make([][]float64, len(cls))
		for j := range cls {
			for range rep {
				wg.Add(1)
				go func() {
					defer wg.Done()
					sem <- struct{}{}
					defer func() { <-sem }()
					v := killTime(t, cls[i], cls[j], old)
					mu.Lock()
					res[i][j] = append(res[i][j], v)
					mu.Unlock()
				}()
			}
		}
	}
	wg.Wait()
	d := loadTestData()
	var sb strings.Builder
	sb.WriteString("\nsaldıran \\ hedef")
	for _, c := range cls {
		sb.WriteString(" | " + buildName(d, c))
	}
	for i, ca := range cls {
		sb.WriteString("\n" + buildName(d, ca))
		for j := range cls {
			sum, n := 0.0, 0
			for _, v := range res[i][j] {
				if v >= 0 {
					sum += v
					n++
				}
			}
			if n == 0 {
				sb.WriteString(" | -")
			} else {
				sb.WriteString(fmt.Sprintf(" | %.1f", sum/float64(n)))
			}
			if n < len(res[i][j]) {
				sb.WriteString(fmt.Sprintf(" (%d/%d)", n, len(res[i][j])))
			}
		}
	}
	t.Log(sb.String())
}
