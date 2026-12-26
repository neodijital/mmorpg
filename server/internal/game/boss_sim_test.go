package game

import (
	"fmt"
	"math"
	"os"
	"slices"
	"strconv"
	"strings"
	"sync"
	"testing"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// Harita bossu ölçümü (Yavuz isteği 23.12.2026: boss tek oyuncuyla kesilemesin, 3-4 kişi çabalayarak kessin).
// Saat sahtedir (sim_saat_test.go); yalnız BOSS_SIM=1 ile:
//
//	BOSS_SIM=1 go test -run TestBossSim -v -timeout 40m ./internal/game
//
// BOSS_SIM_BOSS: boss kodları (virgülle; varsayılan hepsi). BOSS_SIM_TEKRAR: varsayılan 3.
// BOSS_SIM_YALNIZ: yalnız adı bununla başlayan durumlar ("tek", "3 kişi").
// Tek oyuncu bilerek güçlüdür: bossun haritasının en üst seviyesinde (en çok boss + 8), eşya +5, en iyi iksir, bütün SC'ler. Grup bossun
// 3 seviye üstü (en çok 60), eşya +3; bir kez SC'li, bir kez SC'siz ölçülür. Botlar gerçek oyuncunun skill, menzil,
// bekleme ve MP denetimlerinden geçer; bossun yapay zekâsı gerçektir. Büyücü ve Okçu dövüşe
// menzilinin ucundan başlar. Boss'un kırmızı alanlarının BOSS_SIM_KACIS yüzdesinden (varsayılan 60) kaçarlar. "tek ... kaçarak" satırları en zor durumu dener: Büyücü bosstan uzağa koşar,
// büyü için kısa durur ve Işınlanır; Okçu koşarken ok atamadığı için durur, Kaçış Atışı ile arayı açar.

type bossSimResult struct {
	secs    float64 // boss kaç saniyede öldü; -1 = kesilemedi
	dead    int     // ölen oyuncu
	el      float64 // dövüşün süresi
	hpLeft  float64 // bossta kalan can oranı (kesilemediyse, son bir an önceki)
	potions int     // içilen iksir
}

func bossFight(t *testing.T, kod string, team []botBuild, lvl int32, plus int, buff, kite bool) (r bossSimResult) {
	simSaati(t, func(t *testing.T) { r = bossFightSim(t, kod, team, lvl, plus, buff, kite) })
	return
}

func bossFightSim(t *testing.T, kod string, team []botBuild, lvl int32, plus int, buff, kite bool) bossSimResult {
	w := testWorld()
	simHazirla(w)
	w.cfg.MaxPlayers = 50
	cfg := &w.data.Genel.GM.TestBotlari
	cfg.Acik, cfg.Buff, cfg.EsyaSeviyesi, cfg.Arti, cfg.Iksir, cfg.DirilmeSn = true, buff, lvl, plus, 1000, 1e6
	const bx, bz = 600, 600
	gm := simOyuncu(t, w, "GM", 300, 300)
	var ps []*Player
	for i, bb := range team {
		ps = append(ps, w.spawnBuildBot(gm, true, i, bb, pb.Faction_FACTION_FIRST, lvl, bx-8, bz+float32(i), i, len(team)))
	}
	w.testBots = nil // yapay zekâsını bu test sürer
	boss := testMonster(w, kod, bx, bz)
	reach := func(p *Player) float32 {
		if r := float32(w.meleeRange(p)); r > 3 {
			return r * 0.8
		}
		return 1.5
	}
	for i, p := range ps { // uzaktan vuranlar menzillerinin ucundan başlar
		if r := float32(w.meleeRange(p)); r > 3 {
			w.teleport(p, bx-r, bz+float32(i))
		}
	}
	kacisPay := 60
	if n, err := strconv.Atoi(os.Getenv("BOSS_SIM_KACIS")); err == nil {
		kacisPay = n
	}
	count := func() (n int) {
		for _, p := range ps {
			n += int(p.inv.Count(p.bot.hpPotion))
		}
		return
	}
	pot0 := count()
	start := time.Now()
	left := 1.0
	res := func(secs float64) bossSimResult {
		dead := 0
		for _, p := range ps {
			if p.Dead {
				dead++
			}
		}
		return bossSimResult{secs: secs, dead: dead, el: time.Since(start).Seconds(), hpLeft: left, potions: pot0 - count()}
	}
	for n := 0; time.Since(start) < 12*time.Minute; n++ {
		time.Sleep(100*time.Millisecond + simAdim)
		now := time.Now()
		alive := 0
		for k, p := range ps {
			if p.Dead {
				continue
			}
			alive++
			if k > 0 && n < 10 { // önce ilk oyuncu (tank) çeksin
				continue
			}
			if x, z, ok := w.kacis(p, now); ok && int(p.ID*7+w.uyarilar[0].id*13)%100 < kacisPay {
				p.bot.goal = &[2]float32{x, z} // boss'un kırmızı alanından yürüyerek çıkar
				w.botMove(p, now, 0.1)
				continue
			}
			p.bot.goal = nil
			if kite {
				w.kiteStep(p, boss, now)
			} else if !within(p.X, p.Z, boss.X, boss.Z, max(reach(p)+1, float32(w.meleeRange(p)))) {
				a := float64(k) * math.Pi / 2
				w.teleport(p, boss.X+reach(p)*float32(math.Cos(a)), boss.Z+reach(p)*float32(math.Sin(a)))
			}
			if p.target != boss.ID {
				w.handleAttack(p, &pb.AttackRequest{TargetId: boss.ID})
			}
			w.botPotions(p, now)
			w.bossBotCast(p, ps, boss, now)
		}
		if alive == 0 {
			return res(-1)
		}
		w.doTick()
		if boss.Dead {
			return res(time.Since(start).Seconds())
		}
		if boss.state == mChase {
			left = float64(boss.HP) / float64(boss.MaxHP)
		}
	}
	return res(-1)
}

// kiteStep: Büyücü bosstan uzağa koşar; bossun kovalama sınırının (evinden 25 m) içinde kalır ki boss dönmesin.
// Boss yaklaşınca Işınlanır. Okçu yalnız Kaçış Atışı kullanır. Boss menzilden çıktıysa ona yaklaşır.
func (w *World) kiteStep(p *Player, boss *Monster, now time.Time) {
	if r := float32(w.meleeRange(p)); !within(p.X, p.Z, boss.X, boss.Z, r) {
		w.teleport(p, boss.X+r*0.9, boss.Z)
	}
	near := within(p.X, p.Z, boss.X, boss.Z, 7)
	away := func(step float32) (bx, bz float32, ok bool) {
		best := float32(-1)
		for a := 0; a < 32; a++ {
			ang := float64(a) * math.Pi / 16
			x, z := p.X+step*float32(math.Cos(ang)), p.Z+step*float32(math.Sin(ang))
			if !within(x, z, boss.homeX, boss.homeZ, 24) {
				continue
			}
			if d := dist2(x, z, boss.X, boss.Z); d > best {
				best, bx, bz, ok = d, x, z, true
			}
		}
		return
	}
	for _, sk := range p.bot.skills {
		if near && sk.Hareket != "" && w.skillReady(p, sk, now) {
			if sk.Hareket == "ileri" {
				if x, z, ok := away(float32(sk.Mesafe)); ok {
					p.Yaw = yawDeg(x-p.X, z-p.Z)
				}
			}
			w.castBot(p, sk, boss.ID, nil)
			break
		}
	}
	// Büyücü koşar, büyü için durur (dovus.buyucu_durma_suresi); menzilden çıkacaksa da durur.
	if dur := w.data.Genel.Dovus.BuyucuDurmaSuresi; dur > 0 && p.gcdUntil.Sub(now).Seconds() < dur {
		if p.Moving {
			w.handleMove(p, &pb.MoveRequest{Position: &pb.Vec2{X: p.X, Z: p.Z}, Yaw: p.Yaw})
		}
		return
	}
	if p.Class != pb.CharacterClass_CLASS_MAGE || !within(p.X, p.Z, boss.X, boss.Z, float32(w.meleeRange(p))-1) {
		return
	}
	step := w.cfg.MoveSpeed * w.speedMul(p, now) * min(float32(now.Sub(p.lastMove).Seconds()), 0.2) * 0.95
	if x, z, ok := away(step); ok {
		w.handleMove(p, &pb.MoveRequest{Position: &pb.Vec2{X: x, Z: z}, Yaw: yawDeg(x-p.X, z-p.Z), Moving: true})
	}
}

// bossBotCast: canı %60'ın altındaki en zayıf dosta şifa; yoksa hazır olan en güçlü hasar skill'i ya da eksik güçlendirme.
func (w *World) bossBotCast(p *Player, ps []*Player, boss *Monster, now time.Time) {
	if now.Before(p.gcdUntil) {
		return
	}
	var weak *Player
	for _, o := range ps {
		if !o.Dead && float64(o.HP) < float64(o.MaxHP)*0.6 && (weak == nil || float64(o.HP)/float64(o.MaxHP) < float64(weak.HP)/float64(weak.MaxHP)) {
			weak = o
		}
	}
	for _, sk := range p.bot.skills {
		if weak != nil && sk.Tur == gamedata.SkillHeal && w.skillReady(p, sk, now) {
			w.castBot(p, sk, weak.ID, nil)
			return
		}
	}
	for _, sk := range p.bot.skills {
		if !w.skillReady(p, sk, now) || sk.Hareket != "" || sk.BuffBozma {
			continue
		}
		switch sk.Tur {
		case gamedata.SkillDamage, gamedata.SkillDebuff:
			var pt *pb.Vec2
			if sk.Alan == gamedata.AreaGround {
				pt = &pb.Vec2{X: boss.X, Z: boss.Z}
			}
			w.castBot(p, sk, boss.ID, pt)
			return
		case gamedata.SkillBuff:
			if sk.Temizle || slices.ContainsFunc(sk.Etkiler, func(e gamedata.SkillEffect) bool {
				return e.Tur == gamedata.FxInvisible || gamedata.BuffGroup(e.Tur) != "" || p.fx.has(e.Tur, now)
			}) {
				continue
			}
			w.castBot(p, sk, p.ID, nil)
			return
		}
	}
}

// bossSoloLevel: tek oyuncunun ölçüldüğü seviye: bossun haritasının bandının üst ucu, en çok boss + 8.
func bossSoloLevel(d *gamedata.Data, kod string) int32 {
	lvl := d.Monsters[kod].Seviye.Min + 8
	for _, b := range d.Bosses {
		if b.Canavar == kod {
			if h := d.MapAt(b.X, b.Z); h != nil && h.Seviye.Max > 0 {
				lvl = min(lvl, h.Seviye.Max)
			}
		}
	}
	return lvl
}

func TestBossSim(t *testing.T) {
	if os.Getenv("BOSS_SIM") == "" {
		t.Skip("BOSS_SIM=1 ile çalışır (uzun)")
	}
	d := loadTestData()
	kods := []string{"demir_tulpar", "sahmeran", "tepegoz", "kara_cam_kolosu", "lav_titani", "kul_ejderi"}
	if v := os.Getenv("BOSS_SIM_BOSS"); v != "" {
		kods = strings.Split(v, ",")
	}
	rep := 3
	if n, err := strconv.Atoi(os.Getenv("BOSS_SIM_TEKRAR")); err == nil && n > 0 {
		rep = n
	}
	S, C, B, H := botBuilds[0], botBuilds[1], botBuilds[3], botBuilds[4]
	type run struct {
		name string
		team []botBuild
		solo bool
		buff bool
		kite bool
	}
	var runs []run
	for _, bb := range botBuilds {
		runs = append(runs, run{"tek " + buildName(d, bb), []botBuild{bb}, true, true, false})
	}
	for _, bb := range []botBuild{botBuilds[2], B} {
		runs = append(runs, run{"tek " + buildName(d, bb) + " kaçarak", []botBuild{bb}, true, true, true})
	}
	for _, buff := range []bool{true, false} {
		sc := " SC'siz"
		if buff {
			sc = " SC'li"
		}
		runs = append(runs,
			run{"2 kişi SH" + sc, []botBuild{S, H}, false, buff, false},
			run{"3 kişi SCH" + sc, []botBuild{S, C, H}, false, buff, false},
			run{"3 kişi SCB" + sc, []botBuild{S, C, B}, false, buff, false},
			run{"4 kişi SCBH" + sc, []botBuild{S, C, B, H}, false, buff, false},
			run{"4 kişi SSCB" + sc, []botBuild{S, S, C, B}, false, buff, false})
	}
	if v := os.Getenv("BOSS_SIM_YALNIZ"); v != "" { // adı bununla başlayan durumlar ("tek", "3 kişi")
		runs = slices.DeleteFunc(runs, func(r run) bool { return !strings.HasPrefix(r.name, v) })
	}
	out := make([][][]bossSimResult, len(kods))
	var mu sync.Mutex
	var wg sync.WaitGroup
	sem := make(chan struct{}, 8)
	for ki, kod := range kods {
		out[ki] = make([][]bossSimResult, len(runs))
		for ri, r := range runs {
			lvl, plus := d.Monsters[kod].Seviye.Min+3, 3
			if r.solo {
				lvl, plus = bossSoloLevel(d, kod), 5
			}
			lvl = min(lvl, d.MaxLevel)
			for range rep {
				wg.Add(1)
				go func() {
					defer wg.Done()
					sem <- struct{}{}
					defer func() { <-sem }()
					x := bossFight(t, kod, r.team, lvl, plus, r.buff, r.kite)
					mu.Lock()
					out[ki][ri] = append(out[ki][ri], x)
					mu.Unlock()
				}()
			}
		}
	}
	wg.Wait()
	for ki, kod := range kods {
		m := d.Monsters[kod]
		var sb strings.Builder
		fmt.Fprintf(&sb, "\n%s: sv %d, can %d, saldırı %d, zırh %d", m.Ad, m.Seviye.Min, m.HP, m.Saldiri, m.Zirh)
		for ri, r := range runs {
			win, secs, dead, left, el, pot := 0, 0.0, 0, 0.0, 0.0, 0
			for _, x := range out[ki][ri] {
				if x.secs >= 0 {
					win++
					secs += x.secs
					dead += x.dead
				} else {
					left += x.hpLeft
					el += x.el
				}
				pot += x.potions
			}
			fmt.Fprintf(&sb, "\n  %-24s kesti %d/%d", r.name, win, rep)
			if win > 0 {
				fmt.Fprintf(&sb, " · %.0f sn · ölen ort. %.1f", secs/float64(win), float64(dead)/float64(win))
			}
			if win < rep {
				fmt.Fprintf(&sb, " · kesemeyen %.0f sn'de öldü, bossta kalan can %%%.0f", el/float64(rep-win), 100*left/float64(rep-win))
			}
			fmt.Fprintf(&sb, " · iksir %d", pot/rep)
		}
		t.Log(sb.String())
	}
}
