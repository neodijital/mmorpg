package game

import (
	"fmt"
	"math"
	"math/rand/v2"
	"os"
	"slices"
	"strconv"
	"strings"
	"sync"
	"testing"
	"testing/synctest"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// Kule ölçümü: oyuncuyu test sürer (en yakın yaratığa yürür, skill ve iksir kullanır, kırmızı alandan kaçar), lütfu
// rastgele seçer. Saat sahtedir.
//
//	KULE_SIM=1 go test -run TestKuleSim -v ./internal/game
//
// KULE_SIM_TEKRAR (varsayılan 4), KULE_SIM_SEVIYE (varsayılan 10,20,30,45,60), KULE_SIM_ARTI (varsayılan 3).

// KULE_SIM_SECIM: iyi (kuleIyiSira) | +kod (o lütuf çıkınca hep alınır) | -kod (hiç alınmaz). KULE_SIM_DUR=5: o kat
// temizlenince çıkar (kısa turlarla kazanç toplayan oyuncu). =kod: o lütfun hepsi baştan verilir.
func kuleSec(k *kuleRun, politika string, rng *rand.Rand) string {
	l := k.options
	if kod := strings.TrimLeft(politika, "+-"); kod != politika && kod != "" {
		if politika[0] == '+' && slices.Contains(l, kod) {
			return kod
		}
		if politika[0] == '-' && len(l) > 1 {
			l = slices.DeleteFunc(slices.Clone(l), func(o string) bool { return o == kod })
		}
	}
	if politika == "iyi" {
		for _, kod := range kuleIyiSira {
			if slices.Contains(l, kod) {
				return kod
			}
		}
	}
	return l[rng.IntN(len(l))]
}

// KULE_SIM_SECIM=iyi: rastgele yerine bu sırayla seçer (lütufları bilen oyuncu).
var kuleIyiSira = []string{"son_nefes", "zincir", "gunes", "cam", "patlama", "ozsu", "keskin", "isik", "kabuk", "diken", "govde", "kritik", "dans", "carklar", "pinar"}

type kuleSonuc struct {
	kat  int
	sure float64 // dövüş (sn)
	hep  float64 // seçimlerle birlikte
	xp   int64
	gold float64
	son  string
	why  string
}

func kuleKos(t *testing.T, lvl int32, plus int, b botBuild, tohum uint64, politika string) (r kuleSonuc) {
	synctest.Test(t, func(t *testing.T) {
		w := testWorld()
		w.rng = rand.New(rand.NewPCG(tohum, 11))
		w.monsters = map[uint32]*Monster{} // sahadaki yaratıklar ölçümü yavaşlatmasın
		p, tc := joinFaction(t, w, 1, "Nobetci", 1, 590, 600)
		defer func() { w.removePlayer(p, "bitti"); tc.conn.Close(); tc.drain() }()
		p.Class, p.Level = b.class, lvl
		ai := &testBot{yol: b.yol}
		p.bot = ai
		w.outfitBot(p, lvl, plus)
		ai.hpPotion, ai.mpPotion = bestPotions(w.data)
		p.inv.Add(w.data, ai.hpPotion, 2000)
		p.inv.Add(w.data, ai.mpPotion, 2000)
		w.recalc(p)
		p.HP, p.MP = p.MaxHP, p.dv.MaxMP
		p.bot = nil
		time.Sleep(time.Minute) // ışınlanma ve dövüş süreleri sıfırdan
		w.handleTowerEnter(p)
		k := w.kuleOf(p)
		if k == nil {
			t.Error("kuleye giremedi: " + w.kuleEngel(p, time.Now()))
			return
		}
		p.loadingUntil = time.Time{}
		if kod, ok := strings.CutPrefix(politika, "="); ok {
			for range w.data.Kule.LutufByKod[kod].EnCok {
				w.lutufAl(k, kod)
			}
		}
		basla := time.Now()
		for k.phase != kuleBitti {
			time.Sleep(hireSimTick)
			now := time.Now()
			switch k.phase {
			case kuleSecim: // iki saniyede seçer
				if k.until.Sub(now) < time.Duration(w.data.Kule.SecimSn-2)*time.Second {
					if n, _ := strconv.Atoi(os.Getenv("KULE_SIM_DUR")); n > 0 && k.cleared >= n {
						w.handleTowerLeave(p)
						break
					}
					sec := kuleSec(k, politika, w.rng)
					w.handleTowerChoose(p, &pb.TowerChooseRequest{Id: sec})
				}
			case kuleDovus:
				kuleAdim(w, k.mobs, p, ai, now)
			}
			w.doTick()
		}
		r = kuleSonuc{kat: k.cleared, sure: k.sure.Seconds(), hep: time.Since(basla).Seconds(), xp: k.xp, gold: k.gold, why: k.neden}
		if k.floor%gamedata.KuleKusakKat == 0 {
			r.son = "bekçi"
		}
	})
	return
}

func kuleAdim(w *World, mobs []*Monster, p *Player, ai *testBot, now time.Time) {
	var m *Monster
	best := math.MaxFloat64
	for _, q := range mobs {
		if q.Dead {
			continue
		}
		d := math.Sqrt(float64(dist2(p.X, p.Z, q.X, q.Z)))
		if q.ID == p.target {
			d -= 4
		}
		if d < best {
			m, best = q, d
		}
	}
	p.bot = ai
	defer func() { p.bot = nil }()
	if m == nil {
		return
	}
	reach := float32(w.meleeRange(p)) + m.radius()
	if d := float32(math.Sqrt(float64(dist2(p.X, p.Z, m.X, m.Z)))); d > reach*0.95 {
		ai.goal = &[2]float32{m.X, m.Z}
	} else {
		ai.goal = nil
	}
	w.botPotions(p, now)
	if p.target != m.ID {
		w.handleAttack(p, &pb.AttackRequest{TargetId: m.ID})
	}
	w.bossBotCast(p, []*Player{p}, m, now)
	w.botMove(p, now, 0.1)
}

func TestKuleSim(t *testing.T) {
	if os.Getenv("KULE_SIM") == "" {
		t.Skip("KULE_SIM=1 ile çalışır (uzun)")
	}
	sayi := func(ad string, v int) int {
		if n, err := strconv.Atoi(os.Getenv(ad)); err == nil {
			return n
		}
		return v
	}
	rep, plus := sayi("KULE_SIM_TEKRAR", 4), sayi("KULE_SIM_ARTI", 3)
	levels := []int32{10, 20, 30, 45, 60}
	if v := os.Getenv("KULE_SIM_SEVIYE"); v != "" {
		levels = nil
		for _, s := range strings.Split(v, ",") {
			n, _ := strconv.Atoi(s)
			levels = append(levels, int32(n))
		}
	}
	turler := []string{"savasci", "okcu", "buyucu", "saglikci"}
	type anahtar struct {
		lvl int32
		tur string
	}
	out := map[anahtar][]kuleSonuc{}
	var wg sync.WaitGroup
	var mu sync.Mutex
	sem := make(chan struct{}, 4)
	for _, lvl := range levels {
		for _, tur := range turler {
			for i := range rep {
				wg.Add(1)
				go func() {
					defer wg.Done()
					sem <- struct{}{}
					defer func() { <-sem }()
					r := kuleKos(t, lvl, plus, hireKindOf(tur).build, uint64(i+1), os.Getenv("KULE_SIM_SECIM"))
					mu.Lock()
					out[anahtar{lvl, tur}] = append(out[anahtar{lvl, tur}], r)
					mu.Unlock()
				}()
			}
		}
	}
	wg.Wait()
	veri := loadTestData()
	for _, lvl := range levels {
		var sb strings.Builder
		fmt.Fprintf(&sb, "\nsv %d (+%d)", lvl, plus)
		for _, tur := range turler {
			var kat, hep, xp, gold float64
			fmt.Fprintf(&sb, "\n  %-9s katlar", tur)
			for _, r := range out[anahtar{lvl, tur}] {
				fmt.Fprintf(&sb, " %d%s", r.kat, r.son)
				kat += float64(r.kat)
				hep += r.hep
				xp += float64(r.xp)
				gold += r.gold
			}
			if os.Getenv("KULE_SIM_NEDEN") != "" {
				say := map[string]int{}
				for _, r := range out[anahtar{lvl, tur}] {
					say[r.why]++
				}
				fmt.Fprintf(&sb, " %v", say)
			}
			n := float64(len(out[anahtar{lvl, tur}]))
			fmt.Fprintf(&sb, " | ort %.1f kat, %.1f dk, saatte seviyenin %%%.0f'i, %.0f yaratık Gold'u", kat/n, hep/n/60,
				100*xp/hep*3600/float64(veri.XPNeeded(min(lvl, 59))), gold/hep*3600/gamedata.CanavarGold(lvl))
		}
		t.Log(sb.String())
	}
}

// TestKuleLutufSim: bir lütfun hepsi baştan alınmış olsa ortalama kaç kat fazla çıkılır (öbür seçimler rastgele). Son
// sütun: alış başına.
//
//	KULE_SIM=1 KULE_SIM_TEKRAR=12 go test -run TestKuleLutufSim -v ./internal/game
func TestKuleLutufSim(t *testing.T) {
	if os.Getenv("KULE_SIM") == "" {
		t.Skip("KULE_SIM=1 ile çalışır (uzun)")
	}
	rep := 12
	if n, err := strconv.Atoi(os.Getenv("KULE_SIM_TEKRAR")); err == nil {
		rep = n
	}
	turler := []string{"savasci", "okcu", "buyucu", "saglikci"}
	sem := make(chan struct{}, 4)
	kos := func(politika string) (top [4]float64) {
		var wg sync.WaitGroup
		var mu sync.Mutex
		for ti, tur := range turler {
			for _, lvl := range []int32{25, 50} {
				for i := range rep {
					wg.Go(func() {
						sem <- struct{}{}
						defer func() { <-sem }()
						r := kuleKos(t, lvl, 5, hireKindOf(tur).build, uint64(i+1), politika)
						mu.Lock()
						top[ti] += float64(r.kat) / float64(2*rep)
						mu.Unlock()
					})
				}
			}
		}
		wg.Wait()
		return
	}
	bos := kos("")
	t.Logf("lütufsuz başlangıç: %.1f", bos)
	for _, l := range loadTestData().Kule.Lutuflar {
		v := kos("=" + l.Kod)
		sb, fark := "", 0.0
		for ti, tur := range turler {
			sb += fmt.Sprintf("  %s %+.1f", tur, v[ti]-bos[ti])
			fark += (v[ti] - bos[ti]) / 4
		}
		t.Logf("%-10s %-8s x%d ort %+.1f kat |%s | alış başına %+.2f", l.Kod, l.Nadirlik, l.EnCok, fark, sb, fark/float64(l.EnCok))
	}
}
