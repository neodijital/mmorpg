package game

import (
	"bytes"
	"context"
	"fmt"
	"log/slog"
	"os"
	"regexp"
	"slices"
	"sort"
	"strconv"
	"strings"
	"sync"
	"testing"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// PvP dövüş simülasyonu (buff dengesi, 17.12.2026): sunucu içi test botlarını dövüştürür ve PvP ölüm
// logundan süreleri ölçer. Saat sahtedir (sim_saat_test.go); yalnız PVP_SIM=1 ile çalışır:
//
//	PVP_SIM=1 go test -run TestPvPSim -v -timeout 30m ./internal/game
//
// PVP_SIM_HASAR, PVP_SIM_IYILESTIRME: denenecek katsayılar (virgülle, sırayla eşlenir; boşsa genel.yaml'daki),
// PVP_SIM_TEKRAR: tekrar sayısı, PVP_SIM_IKSIR: botların iksir sayısı (boşsa genel.yaml; 0 = iksirsiz),
// PVP_SIM_IKSIR_TUR: botların can iksiri (ör. buyuk_can_iksiri: 900, Dev'in 2000'inin ~0,45'i; PvP'de iksiri
// zayıflatmanın yerine geçer), PVP_SIM_SADECE: 1v1 ya da 4v4, PVP_SIM_BUFFSUZ_1V1=1: iki tarafı da buff'sız 1v1'ler de,
// PVP_SIM_SEVIYE, PVP_SIM_ESYA, PVP_SIM_ARTI: botların seviyesi (60), eşya seviyesi ve artısı (boşsa genel.yaml),
// PVP_SIM_KACAN=1: Büyücü ve Şifa Sağlıkçı yakın dövüşçüden koşarak uzak durur (iyi oynayan oyuncu gibi),
// PVP_SIM_YOLLAR=1: 1'e 1'ler altı oyun tarzıyla (Hançer/Okçu Çevik, Şifa/Atak Sağlıkçı; botBuilds).

// combo: botlar her skill'den sonra combo adımı atar (PVP_SIM_KOMBO=1 ya da tarz adı, ör. Okçu: A tarafı combo'lu, B combosuz, aynı tarz; hepsi: iki taraf da combo'lu).
type simSide struct {
	classes []botBuild
	buffed  bool
	combo   bool
}

type simResult struct {
	firstDeath float64 // ilk vuruştan ilk ölüme (sn); -1: kimse ölmedi
	wipe       float64 // ilk vuruştan bir tarafın hepsi ölene (sn); -1: süre doldu
	winner     int     // 0: A, 1: B, -1: yok
	firstLog   string  // ilk ölümün PvP ölüm logu
	firstClass string  // ilk ölen
}

// runSim: A tarafı (ırk 1) ile B tarafı (ırk 2) 8 m arayla dizilir ve dövüşür. limit: en uzun süre.
func runSim(t *testing.T, hasar, iyil float64, a, b simSide, limit time.Duration) (res simResult) {
	simSaati(t, func(t *testing.T) { res = simFight(t, hasar, iyil, a, b, limit) })
	return
}

func simFight(t *testing.T, hasar, iyil float64, a, b simSide, limit time.Duration) simResult {
	w := pvpWorld()
	simHazirla(w)
	// PVP_SIM_IKSIR_DEGER: iksirlerin can değeri, ör. "dev_can_iksiri=700,buyuk_can_iksiri=450" (veri dosyası değişmez).
	for _, kv := range strings.Split(os.Getenv("PVP_SIM_IKSIR_DEGER"), ",") {
		if k, v, ok := strings.Cut(strings.TrimSpace(kv), "="); ok {
			if n, err := strconv.Atoi(v); err == nil && w.data.Items[k] != nil {
				w.data.Items[k].HP = int32(n)
			}
		}
	}
	if v, err := strconv.ParseFloat(os.Getenv("PVP_SIM_IKSIR_BEKLEME"), 64); err == nil && v > 0 {
		w.data.Genel.Envanter.IksirBekleme = v // iksir bekleme süresi (sn)
	}
	if n, err := strconv.Atoi(os.Getenv("PVP_SIM_IKSIR")); err == nil {
		w.data.Genel.GM.TestBotlari.Iksir = n
	}
	var buf bytes.Buffer
	var mu sync.Mutex
	var deaths []time.Time // PvP ölüm logunun zamanları
	w.log = slog.New(&deathHook{Handler: slog.NewTextHandler(&lockedWriter{w: &buf, mu: &mu}, nil), at: &deaths, mu: &mu})
	cfg := &w.data.Genel.GM.TestBotlari
	cfg.Acik, cfg.DirilmeSn, cfg.Buff = true, 1e6, true
	lvl := int32(envInt("PVP_SIM_SEVIYE", 60))
	cfg.EsyaSeviyesi, cfg.Arti = int32(envInt("PVP_SIM_ESYA", int(min(cfg.EsyaSeviyesi, lvl)))), envInt("PVP_SIM_ARTI", cfg.Arti)
	w.data.Genel.PvP.HasarCarpani, w.data.Genel.PvP.IyilestirmeCarpani = hasar, iyil
	gm := simOyuncu(t, w, "Yavuz", 950, 950)
	gm.gm = true
	gm.pvpSafeUntil = time.Now().Add(time.Hour)
	var sides [2][]*Player
	for si, side := range []simSide{a, b} {
		faction := pb.Faction(si + 1)
		for i, c := range side.classes {
			x := float32(500) + float32(i)*2.5
			z := float32(496) + float32(si)*8
			p := w.spawnBuildBot(gm, si == 0, i, c, faction, lvl, x, z, i, len(side.classes))
			p.bot.kacan = os.Getenv("PVP_SIM_KACAN") != ""
			if !side.buffed {
				p.bot.noBuff = true
				p.fx = effects{}
				for k := range p.inv.Slots {
					if it := w.data.Items[p.inv.Slots[k].ID]; it != nil && it.IsBuffScroll() {
						p.inv.Slots[k] = Slot{}
					}
				}
				w.recalc(p)
				p.HP = p.MaxHP
				syncFx(&p.Entity, &p.fx, time.Now())
			}
			if kod := os.Getenv("PVP_SIM_IKSIR_TUR"); kod != "" && w.data.Items[kod] != nil {
				n := 0
				for k := range p.inv.Slots {
					if p.inv.Slots[k].ID == p.bot.hpPotion {
						n += int(p.inv.Slots[k].Count)
						p.inv.Slots[k] = Slot{}
					}
				}
				p.inv.Add(w.data, kod, n)
				p.bot.hpPotion = kod
			}
			sides[si] = append(sides[si], p)
		}
	}
	// Buff'lı taraf Şifacı'sı varsa dövüşten önce partisini buff'lasın (gerçek oyunda dövüşe hazır gelinir).
	for range 20 {
		for _, s := range sides {
			for _, p := range s {
				if h := w.pvpMap(p.X, p.Z); h != nil {
					w.botBuffAllies(p, h, time.Now())
				}
				clear(p.cooldowns)
				p.gcdUntil = time.Time{}
			}
		}
	}
	for _, s := range sides {
		for _, p := range s {
			p.HP, p.MP = p.MaxHP, p.dv.MaxMP
		}
	}
	res := simResult{firstDeath: -1, wipe: -1, winner: -1}
	var start time.Time
	deadline := time.Now().Add(limit)
	for time.Now().Before(deadline) {
		time.Sleep(simTik() + simAdim)
		// Sıra sabit kalsaydı önce işlenen taraf hep önce vururdu.
		w.rng.Shuffle(len(w.testBots), func(i, j int) { w.testBots[i], w.testBots[j] = w.testBots[j], w.testBots[i] })
		w.doTick()
		for i, side := range []simSide{a, b} {
			for _, p := range sides[i] {
				if side.combo {
					botCombo(w, p)
				}
			}
		}
		now := time.Now()
		if start.IsZero() {
			for _, s := range sides {
				for _, p := range s {
					if p.HP < p.MaxHP {
						start = now
					}
				}
			}
		}
		mu.Lock()
		if len(deaths) > 0 && res.firstDeath < 0 {
			res.firstDeath = max(0, deaths[0].Sub(start).Seconds())
		}
		mu.Unlock()
		allDead := [2]bool{true, true}
		for si, s := range sides {
			for _, p := range s {
				if !p.Dead {
					allDead[si] = false
				}
			}
		}
		if allDead[0] || allDead[1] {
			res.wipe = now.Sub(start).Seconds()
			res.winner = 0
			if allDead[0] {
				res.winner = 1
			}
			break
		}
	}
	mu.Lock()
	for _, l := range strings.Split(buf.String(), "\n") {
		if strings.Contains(l, "PvP ölüm") {
			res.firstLog = l[strings.Index(l, "msg="):]
			if m := regexp.MustCompile(`olen_sinif=(\S+)`).FindStringSubmatch(l); m != nil {
				res.firstClass = m[1]
			}
			break
		}
	}
	mu.Unlock()
	return res
}

// deathHook: "PvP ölüm" kayıtlarının zamanını tutar (dirilme aynı tick'te olsa da ölüm sayılsın).
type deathHook struct {
	slog.Handler
	at *[]time.Time
	mu *sync.Mutex
}

func (h *deathHook) Handle(ctx context.Context, r slog.Record) error {
	if r.Message == "PvP ölüm" {
		h.mu.Lock()
		*h.at = append(*h.at, r.Time)
		h.mu.Unlock()
	}
	return h.Handler.Handle(ctx, r)
}

func (h *deathHook) WithAttrs(a []slog.Attr) slog.Handler {
	return &deathHook{Handler: h.Handler.WithAttrs(a), at: h.at, mu: h.mu}
}

type lockedWriter struct {
	w  *bytes.Buffer
	mu *sync.Mutex
}

func (l *lockedWriter) Write(p []byte) (int, error) {
	l.mu.Lock()
	defer l.mu.Unlock()
	return l.w.Write(p)
}

// simTik: dövüş döngüsünün adımı, PVP_SIM_TIK_MS (varsayılan 100). Kısa kilitleri ölçerken 25 kullan.
func simTik() time.Duration {
	if n, err := strconv.Atoi(os.Getenv("PVP_SIM_TIK_MS")); err == nil && n > 0 {
		return time.Duration(n) * time.Millisecond
	}
	return 100 * time.Millisecond
}

func envFloats(name string, def float64) []float64 {
	v := os.Getenv(name)
	if v == "" {
		return []float64{def}
	}
	var out []float64
	for _, s := range strings.Split(v, ",") {
		f, err := strconv.ParseFloat(strings.TrimSpace(s), 64)
		if err == nil {
			out = append(out, f)
		}
	}
	return out
}

func envInt(name string, def int) int {
	if n, err := strconv.Atoi(os.Getenv(name)); err == nil {
		return n
	}
	return def
}

// simTablo: 1'e 1'lerin kazanma tablosu: satırın sütuna karşı kazanma yüzdesi (berabere yarım sayılır) / ortanca süre.
func simTablo(d *gamedata.Data, ones []botBuild, res map[[2]int][]simResult) string {
	var sb strings.Builder
	sb.WriteString("\nkazanma % (ortanca sn, bitmeyen %)")
	for _, b := range ones {
		sb.WriteString(" | " + buildName(d, b))
	}
	sb.WriteString(" | toplam (ayna hariç)")
	for i, a := range ones {
		sb.WriteString("\n" + buildName(d, a))
		tot, n := 0.0, 0
		for j := range ones {
			rs, flip := res[[2]int{i, j}], 0
			if j < i {
				rs, flip = res[[2]int{j, i}], 1
			}
			win, draw := 0.0, 0
			var secs []float64
			for _, r := range rs {
				switch {
				case r.winner < 0:
					win, draw = win+0.5, draw+1
				case r.winner == flip:
					win++
				}
				if r.wipe >= 0 {
					secs = append(secs, r.wipe)
				}
			}
			med := -1.0
			if len(secs) > 0 {
				sort.Float64s(secs)
				med = secs[len(secs)/2]
			}
			c := max(1, len(rs))
			fmt.Fprintf(&sb, " | %.0f (%.0f, %d)", 100*win/float64(c), med, 100*draw/c)
			if i != j {
				tot, n = tot+win, n+len(rs)
			}
		}
		fmt.Fprintf(&sb, " | %.0f", 100*tot/float64(max(1, n)))
	}
	return sb.String()
}

func TestPvPSim(t *testing.T) {
	if os.Getenv("PVP_SIM") == "" {
		t.Skip("PVP_SIM=1 ile çalışır (uzun)")
	}
	d := loadTestData()
	hs := envFloats("PVP_SIM_HASAR", d.Genel.PvP.HasarCarpani)
	is := envFloats("PVP_SIM_IYILESTIRME", d.Genel.PvP.IyilestirmeCarpani)
	rep := 2
	if n, err := strconv.Atoi(os.Getenv("PVP_SIM_TEKRAR")); err == nil && n > 0 {
		rep = n
	}
	only := os.Getenv("PVP_SIM_SADECE") // "1v1" ya da "4v4"
	var all []botBuild                  // 4'e 4: sınıfların olağan yolları
	for _, c := range botClassOrder {
		all = append(all, botBuild{class: c})
	}
	ones := all
	if os.Getenv("PVP_SIM_YOLLAR") != "" { // 1'e 1'ler altı oyun tarzıyla (5. aşama)
		ones = botBuilds
	}
	type job struct {
		name string
		k    int
		a, b simSide
		lim  time.Duration
	}
	var jobs []job
	for k := range hs {
		for r := 0; r < rep; r++ {
			if only != "1v1" {
				jobs = append(jobs,
					job{"4v4 buff'lı - buff'lı", k, simSide{classes: all, buffed: true}, simSide{classes: all, buffed: true}, 4 * time.Minute},
					job{"4v4 buff'sız - buff'sız", k, simSide{classes: all, buffed: false}, simSide{classes: all, buffed: false}, 4 * time.Minute},
					job{"4v4 buff'lı - buff'sız", k, simSide{classes: all, buffed: true}, simSide{classes: all, buffed: false}, 4 * time.Minute})
			}
			if only != "4v4" {
				for i, ca := range ones {
					for _, cb := range ones[i:] {
						n := buildName(d, ca) + " - " + buildName(d, cb)
						if v := os.Getenv("PVP_SIM_KOMBO"); v != "" && v != "hepsi" { // aynı tarz: combo yapan - yapmayan
							if ca == cb && (v == "1" || strings.Contains(buildName(d, ca), v)) {
								jobs = append(jobs, job{"1v1 combo'lu - combosuz " + buildName(d, ca), k,
									simSide{classes: []botBuild{ca}, buffed: true, combo: true}, simSide{classes: []botBuild{cb}, buffed: true}, 3 * time.Minute})
							}
							continue
						}
						herkes := os.Getenv("PVP_SIM_KOMBO") == "hepsi" // iki taraf da combo yapar
						one := func(c botBuild) []botBuild { return []botBuild{c} }
						if os.Getenv("PVP_SIM_YALNIZ_BUFFLI") != "" { // yalnız iki tarafı da buff'lı 1'e 1'ler
							jobs = append(jobs, job{"1v1 buff'lı " + n, k, simSide{classes: one(ca), buffed: true, combo: herkes}, simSide{classes: one(cb), buffed: true, combo: herkes}, 3 * time.Minute})
							continue
						}
						jobs = append(jobs,
							job{"1v1 buff'lı " + n, k, simSide{classes: one(ca), buffed: true}, simSide{classes: one(cb), buffed: true}, 3 * time.Minute},
							job{"1v1 A buff'lı " + n, k, simSide{classes: one(ca), buffed: true}, simSide{classes: one(cb), buffed: false}, 3 * time.Minute},
							job{"1v1 B buff'lı " + n, k, simSide{classes: one(ca), buffed: false}, simSide{classes: one(cb), buffed: true}, 3 * time.Minute})
						if os.Getenv("PVP_SIM_BUFFSUZ_1V1") != "" {
							jobs = append(jobs, job{"1v1 buff'sız " + n, k, simSide{classes: one(ca), buffed: false}, simSide{classes: one(cb), buffed: false}, 3 * time.Minute})
						}
					}
				}
			}
		}
	}
	results := make([]simResult, len(jobs))
	idx := func(b botBuild) int { return slices.Index(ones, b) }
	var wg sync.WaitGroup
	sem := make(chan struct{}, 8)
	for i, j := range jobs {
		wg.Add(1)
		go func() {
			defer wg.Done()
			sem <- struct{}{}
			defer func() { <-sem }()
			results[i] = runSim(t, hs[j.k], is[min(j.k, len(is)-1)], j.a, j.b, j.lim)
		}()
	}
	wg.Wait()
	type agg struct {
		first, wipe []float64
		winsA, n    int
		logs        []string
	}
	groups := map[string]*agg{}
	var keys []string
	for i, j := range jobs {
		key := fmt.Sprintf("hasar %.2f iyil %.2f | %s", hs[j.k], is[min(j.k, len(is)-1)], j.name)
		g := groups[key]
		if g == nil {
			g = &agg{}
			groups[key] = g
			keys = append(keys, key)
		}
		r := results[i]
		g.n++
		g.first = append(g.first, r.firstDeath)
		g.wipe = append(g.wipe, r.wipe)
		if r.winner == 0 {
			g.winsA++
		}
		if r.firstLog != "" {
			g.logs = append(g.logs, r.firstClass+" "+r.firstLog)
		}
	}
	if only == "1v1" && os.Getenv("PVP_SIM_YALNIZ_BUFFLI") != "" && (os.Getenv("PVP_SIM_KOMBO") == "" || os.Getenv("PVP_SIM_KOMBO") == "hepsi") {
		for k := range hs {
			tab := map[[2]int][]simResult{}
			for i, j := range jobs {
				if j.k == k {
					q := [2]int{idx(j.a.classes[0]), idx(j.b.classes[0])}
					tab[q] = append(tab[q], results[i])
				}
			}
			t.Logf("hasar %.2f iyil %.2f%s", hs[k], is[min(k, len(is)-1)], simTablo(d, ones, tab))
		}
		return
	}
	sort.Strings(keys)
	for _, k := range keys {
		g := groups[k]
		t.Logf("%s: ilk ölüm %v sn, dövüş %v sn, A kazandı %d/%d", k, fmtList(g.first), fmtList(g.wipe), g.winsA, g.n)
		if strings.Contains(k, "4v4") {
			for _, l := range g.logs {
				t.Logf("    log: %s", l)
			}
		}
	}
}

func fmtList(v []float64) string {
	var s []string
	for _, f := range v {
		if f < 0 {
			s = append(s, "-")
		} else {
			s = append(s, fmt.Sprintf("%.1f", f))
		}
	}
	return "[" + strings.Join(s, " ") + "]"
}
