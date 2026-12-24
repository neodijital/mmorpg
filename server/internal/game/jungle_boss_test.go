package game

import (
	"math"
	"os"
	"slices"
	"strconv"
	"testing"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// TestJungleBossSim: 8 kişilik partinin Jungle Fat Warrior'ı kesme süresi (Claude ölçümü 17.12.2026). İsteğe bağlı,
// sahte saatle (sim_saat_test.go):
//
//	JUNGLE_BOSS=1 go test -run TestJungleBossSim -v ./internal/game
//
// Ayarlar (ortam değişkeni; yazılmazsa canavarlar.yaml'daki değer): JUNGLE_BOSS_SV, _HP, _ATK, _ZIRH;
// JUNGLE_BOSS_PARTI_SV (58), _ESYA_SV (55), _ARTI (3), _SN (60). Parti: JUNGLE_BOSS_DIZILIM (varsayılan 2 Savaşçı, 2 Çevik, 2 Büyücü, 2 Şifacı);
// test botlarının serbest puan dağılımı ve iksirleri; SC buff'ları açık (Atak %10 fiziksel, Defans +150,
// Can +1800). Boss'u ilk Savaşçı çeker; yakın dövüşçüler dibinde, uzaktakiler menzilinde durur. Şifacılar canı
// %70'in altına düşen dosta iyileştirme atar, yoksa vurur. HP verilmezse boss ölmesin diye çok büyük tutulur ve
// kesme süresi saniyedeki hasardan hesaplanır.
func TestJungleBossSim(t *testing.T) {
	if os.Getenv("JUNGLE_BOSS") == "" {
		t.Skip("JUNGLE_BOSS=1 ile çalışır")
	}
	simSaati(t, jungleBossSim)
}

func jungleBossSim(t *testing.T) {
	env := func(k string, def float64) float64 {
		if v, err := strconv.ParseFloat(os.Getenv(k), 64); err == nil {
			return v
		}
		return def
	}
	w := testWorld()
	simHazirla(w)
	w.cfg.MaxPlayers = 50
	def := *w.data.Monsters["jungle_fat_warrior"]
	def.Seviye = gamedata.LevelRange{Min: int32(env("JUNGLE_BOSS_SV", float64(def.Seviye.Min))), Max: int32(env("JUNGLE_BOSS_SV", float64(def.Seviye.Min)))}
	def.Saldiri = int32(env("JUNGLE_BOSS_ATK", float64(def.Saldiri)))
	def.Zirh = int32(env("JUNGLE_BOSS_ZIRH", float64(def.Zirh)))
	hp := env("JUNGLE_BOSS_HP", 0)
	def.HP = 2_000_000_000
	if hp > 0 {
		def.HP = int32(hp)
	}
	def.YenidenDogma = 3600
	w.data.Monsters["jungle_fat_warrior"] = &def
	cfg := &w.data.Genel.GM.TestBotlari
	cfg.EsyaSeviyesi = int32(env("JUNGLE_BOSS_ESYA_SV", 55))
	cfg.Arti = int(env("JUNGLE_BOSS_ARTI", 3))
	cfg.DirilmeSn = 1e6 // ölen dirilmez (sayılır)
	lvl := int32(env("JUNGLE_BOSS_PARTI_SV", 58))
	secs := int(env("JUNGLE_BOSS_SN", 60))

	bx, bz := float32(600), float32(600)
	gm := simOyuncu(t, w, "GM", 300, 300)
	// JUNGLE_BOSS_DIZILIM: S Savaşçı, C Çevik, B Büyücü, H Şifacı (ilk harf tanktır); varsayılan SSCCBBHH.
	dz := os.Getenv("JUNGLE_BOSS_DIZILIM")
	if dz == "" {
		dz = "SSCCBBHH"
	}
	letter := map[rune]pb.CharacterClass{'S': pb.CharacterClass_CLASS_WARRIOR, 'C': pb.CharacterClass_CLASS_ROGUE,
		'B': pb.CharacterClass_CLASS_MAGE, 'H': pb.CharacterClass_CLASS_PRIEST}
	var order []pb.CharacterClass
	for _, r := range dz {
		order = append(order, letter[r])
	}
	var ps []*Player
	for i, c := range order {
		p := w.spawnTestBot(gm, true, i, c, pb.Faction_FACTION_FIRST, lvl, bx-10, bz+float32(i), i, len(order))
		// SC buff'ları (genel.yaml → buff, Yavuz onayı 17.12.2026).
		p.dv.MaxHP += 1800
		p.MaxHP = p.dv.MaxHP
		p.dv.Armor += 150
		if c == pb.CharacterClass_CLASS_WARRIOR || c == pb.CharacterClass_CLASS_ROGUE {
			p.dv.Attack = int32(math.Round(float64(p.dv.Attack) * 1.1))
		}
		p.HP = p.MaxHP
		ps = append(ps, p)
	}
	w.testBots = nil // PvP yapay zekâsı çalışmasın; aşağıdaki sürücü yönetir
	boss := testMonster(w, "jungle_fat_warrior", bx, bz)
	t.Logf("boss: sv %d · can %d · saldırı %d · zırh %d · saldırı aralığı %.1f sn", boss.Level, boss.MaxHP, boss.atk, boss.armor, def.SaldiriAraligi)
	for _, p := range ps {
		t.Logf("  %-8s sv %d · can %d · saldırı %d · zırh %d", w.data.Classes[p.Class].Ad, p.Level, p.MaxHP, p.dv.Attack, p.dv.Armor)
	}

	reach := func(p *Player) float32 {
		r := float32(w.data.Classes[p.Class].Menzil)
		if r <= 3 {
			return 1.5
		}
		return r * 0.8
	}
	place := func(p *Player, k int) {
		ang := float64(k) * math.Pi / 4
		r := reach(p)
		w.teleport(p, boss.X+r*float32(math.Cos(ang)), boss.Z+r*float32(math.Sin(ang)))
	}
	startHP := boss.HP
	taken := map[*Player]int64{}
	lastHP := map[*Player]int32{}
	minPct := map[*Player]float64{}
	for _, p := range ps {
		lastHP[p], minPct[p] = p.HP, 1
	}
	dangers := 0 // canı %30'un altına inen oyuncu anları
	low := map[*Player]bool{}
	deathAt := map[*Player]time.Duration{}
	var bossDeadAt time.Duration
	var dealt float64
	resets := 0
	prevBoss := boss.HP
	start := time.Now()
	for n := 0; n < secs*10 && bossDeadAt == 0; n++ {
		time.Sleep(100*time.Millisecond + simAdim)
		now := time.Now()
		for k, p := range ps {
			if p.Dead {
				continue
			}
			if k > 0 && n < 5 { // önce tank çeksin
				continue
			}
			// Menzildeyse yerinde durur (boss'u sürüklemesin); değilse boss'un çevresindeki yerine geçer.
			if !within(p.X, p.Z, boss.X, boss.Z, reach(p)+1) {
				place(p, k)
			}
			if p.target != boss.ID {
				w.handleAttack(p, &pb.AttackRequest{TargetId: boss.ID})
			}
			if !now.Before(p.gcdUntil) {
				w.botPotions(p, now)
				// Şifacı: canı %70'in altındaki en zayıf dosta iyileştirme.
				if p.Class == pb.CharacterClass_CLASS_PRIEST {
					var weak *Player
					for _, o := range ps {
						if !o.Dead && float64(o.HP) < float64(o.MaxHP)*0.7 && (weak == nil || o.HP*weak.MaxHP < weak.HP*o.MaxHP) {
							weak = o
						}
					}
					if weak != nil {
						for _, sk := range p.bot.skills {
							if sk.Tur == gamedata.SkillHeal && w.skillReady(p, sk, now) {
								w.castBot(p, sk, weak.ID, nil)
								break
							}
						}
						if !now.Before(p.gcdUntil) {
							continue
						}
					}
				}
				for _, sk := range p.bot.skills {
					if !w.skillReady(p, sk, now) {
						continue
					}
					if sk.Tur == gamedata.SkillDamage || sk.Tur == gamedata.SkillDebuff {
						var pt *pb.Vec2
						if sk.Alan == gamedata.AreaGround {
							pt = &pb.Vec2{X: boss.X, Z: boss.Z}
						}
						w.castBot(p, sk, boss.ID, pt)
						break
					}
					if sk.Tur == gamedata.SkillBuff && !sk.Temizle && !slices.ContainsFunc(sk.Etkiler, func(e gamedata.SkillEffect) bool {
						return e.Tur == gamedata.FxInvisible || p.fx.has(e.Tur, now)
					}) {
						w.castBot(p, sk, p.ID, nil)
						break
					}
				}
			}
		}
		w.doTick()
		el := time.Since(start)
		for _, p := range ps {
			if d := lastHP[p] - p.HP; d > 0 {
				taken[p] += int64(d)
			}
			lastHP[p] = p.HP
			pct := float64(p.HP) / float64(p.MaxHP)
			minPct[p] = min(minPct[p], pct)
			if pct < 0.3 && !p.Dead && !low[p] {
				dangers++
			}
			low[p] = pct < 0.3
			if p.Dead && deathAt[p] == 0 {
				deathAt[p] = el
			}
		}
		switch {
		case boss.HP < prevBoss:
			dealt += float64(prevBoss - boss.HP)
		case boss.HP > prevBoss:
			resets++ // kovalama sınırından eve döndü, canı doldu
			alive := 0
			for _, p := range ps {
				if !p.Dead {
					alive++
				}
			}
			if os.Getenv("JUNGLE_BOSS_IZ") != "" {
				t.Logf("  %s: boss evine döndü (evinden %.0f m uzaktaydı), ayakta %d", el.Round(time.Second),
					math.Sqrt(float64(dist2(boss.X, boss.Z, boss.homeX, boss.homeZ))), alive)
			}
		}
		prevBoss = boss.HP
		if boss.Dead {
			bossDeadAt = el
		}
	}
	el := time.Since(start).Seconds()
	_ = startHP
	dps := dealt / el
	t.Logf("süre %.0f sn · boss'a hasar %.0f · parti DPS %.0f", el, dealt, dps)
	if bossDeadAt > 0 {
		t.Logf("boss %s'de öldü", bossDeadAt.Round(time.Second))
	} else {
		for _, sec := range []float64{180, 210, 240} {
			t.Logf("  %.0f sn'de kesmek için can ≈ %.0f", sec, dps*sec)
		}
	}
	for _, p := range ps {
		d := ""
		if t0, ok := deathAt[p]; ok {
			d = " · ÖLDÜ " + t0.Round(time.Second).String()
		}
		t.Logf("  %-8s aldığı hasar %6d (%.0f/sn) · en düşük can %%%.0f%s", w.data.Classes[p.Class].Ad, taken[p], float64(taken[p])/el, minPct[p]*100, d)
	}
	dead := 0
	for _, p := range ps {
		if p.Dead {
			dead++
		}
	}
	t.Logf("ölen %d/%d · boss'un canı dolarak sıfırlanması %d · boss'ta kalan can %d", dead, len(ps), resets, boss.HP)
	t.Logf("tehlike anı (can %%30'un altına indi): %d", dangers)
}
