package game

import (
	"bytes"
	"context"
	"fmt"
	"log/slog"
	"os"
	"regexp"
	"sort"
	"strconv"
	"strings"
	"sync"
	"testing"
	"time"

	"mmo/internal/pb"
)

// PvP dövüş simülasyonu (buff dengesi, 17.12.2026): sunucu içi test botlarını gerçek zamanlı dövüştürür ve PvP ölüm
// logundan süreleri ölçer. Uzun sürer (birkaç dakika); yalnız PVP_SIM=1 ile çalışır:
//
//	PVP_SIM=1 go test -run TestPvPSim -v -timeout 30m ./internal/game
//
// PVP_SIM_HASAR, PVP_SIM_IYILESTIRME: denenecek katsayılar (virgülle, sırayla eşlenir; boşsa genel.yaml'daki),
// PVP_SIM_TEKRAR: tekrar sayısı, PVP_SIM_IKSIR: botların iksir sayısı (boşsa genel.yaml; 0 = iksirsiz),
// PVP_SIM_IKSIR_TUR: botların can iksiri (ör. buyuk_can_iksiri: 900, Dev'in 2000'inin ~0,45'i; PvP'de iksiri
// zayıflatmanın yerine geçer), PVP_SIM_SADECE: 1v1 ya da 4v4, PVP_SIM_BUFFSUZ_1V1=1: iki tarafı da buff'sız 1v1'ler de,
// PVP_SIM_YOLLAR=1: 1'e 1'ler altı oyun tarzıyla (Hançer/Okçu Çevik, Şifa/Atak Sağlıkçı; botBuilds).

// combo: botlar her skill'den sonra combo adımı atar (PVP_SIM_KOMBO=1 ya da tarz adı, ör. Okçu: A tarafı combo'lu, B combosuz, aynı tarz).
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
func runSim(t *testing.T, hasar, iyil float64, a, b simSide, limit time.Duration) simResult {
	w := pvpWorld()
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
	w.data.Genel.PvP.HasarCarpani, w.data.Genel.PvP.IyilestirmeCarpani = hasar, iyil
	gm := pvpPlayer(t, w, 1, "Yavuz", 1, 60, 950, 950)
	gm.gm = true
	gm.pvpSafeUntil = time.Now().Add(time.Hour)
	var sides [2][]*Player
	for si, side := range []simSide{a, b} {
		faction := pb.Faction(si + 1)
		for i, c := range side.classes {
			x := float32(500) + float32(i)*2.5
			z := float32(496) + float32(si)*8
			p := w.spawnBuildBot(gm, si == 0, i, c, faction, 60, x, z, i, len(side.classes))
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
		time.Sleep(simTik())
		w.doTick()
		if a.combo {
			for _, p := range sides[0] {
				botCombo(w, p)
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

func TestPvPSim(t *testing.T) {
	if os.Getenv("PVP_SIM") == "" {
		t.Skip("PVP_SIM=1 ile çalışır (gerçek zamanlı, uzun)")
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
						if v := os.Getenv("PVP_SIM_KOMBO"); v != "" { // aynı tarz: combo yapan - yapmayan
							if ca == cb && (v == "1" || strings.Contains(buildName(d, ca), v)) {
								jobs = append(jobs, job{"1v1 combo'lu - combosuz " + buildName(d, ca), k,
									simSide{classes: []botBuild{ca}, buffed: true, combo: true}, simSide{classes: []botBuild{cb}, buffed: true}, 3 * time.Minute})
							}
							continue
						}
						one := func(c botBuild) []botBuild { return []botBuild{c} }
						if os.Getenv("PVP_SIM_YALNIZ_BUFFLI") != "" { // yalnız iki tarafı da buff'lı 1'e 1'ler
							jobs = append(jobs, job{"1v1 buff'lı " + n, k, simSide{classes: one(ca), buffed: true}, simSide{classes: one(cb), buffed: true}, 3 * time.Minute})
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
	var wg sync.WaitGroup
	sem := make(chan struct{}, 64)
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
