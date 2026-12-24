package game

import (
	"testing"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// Günlük giriş ödülünün 1. günü Doru At ve Işık Perisi denemesi verir (2 gün, bir kez); süre dolunca ikisi de gider.
func TestLoginGivesTimedMountAndCompanion(t *testing.T) {
	w := testWorld()
	k := w.data.Genel.Sehir.Kahya
	p, _ := join(t, w, 1, "Ayse", k.X, k.Z+2)
	if len(w.data.LoginDays[0].Timed) != 2 {
		t.Fatalf("1. gün süreli binek ve peri vermeli: %+v", w.data.LoginDays[0].Timed)
	}
	if w.ownsMount(p, "at") || w.ownsCompanion(p, "peri") {
		t.Fatal("ödülden önce sahip olmamalı")
	}
	now := time.Now()
	w.handleClaimLogin(p)
	if !w.ownsMount(p, "at") || !w.ownsCompanion(p, "peri") {
		t.Fatalf("ödülle at ve peri gelmeli: %+v", p.progress.Sureli)
	}
	until := w.timedUntil(p, timedMount, "at", now)
	if d := until.Sub(now); d < 48*time.Hour-time.Minute || d > 48*time.Hour+time.Minute {
		t.Fatalf("2 gün olmalı: %v", d)
	}
	st := w.mountStateMsg(p, now).GetMountState()
	if len(st.Timed) != 2 || st.Owned[0] != "at" || st.Companions[0] != "peri" || st.Timed[0].ExpiresMs != until.UnixMilli() {
		t.Fatalf("istemciye süreli sahiplik ve son aktif an gitmeli: %+v", st)
	}
	rs := w.rewardStateMsg(p, now).GetRewardState()
	if len(rs.LoginDays[0].Timed) != 2 || rs.LoginDays[0].Timed[1].Kind != "yardimci" || rs.LoginDays[0].Timed[1].Days != 2 {
		t.Fatalf("kartta süreli ödül görünmeli: %+v", rs.LoginDays[0])
	}

	// Seri başa dönünce (gün kaçırıp 1. günü tekrar almak) deneme uzamaz; Gold ve eşyalar yine gelir.
	again := func() {
		t.Helper()
		p.progress.LoginDay, p.progress.LoginDate = 1, "2000-01-01"
		for _, d := range w.rewardStateMsg(p, now).GetRewardState().LoginDays {
			if len(d.Timed) != 0 {
				t.Fatalf("kullanılmış deneme kartta görünmemeli: %+v", d)
			}
		}
		gold, boxes := p.gold, p.inv.Count("bronz_kutu")
		w.handleClaimLogin(p)
		if p.gold != gold+w.data.LoginDays[0].GoldFor(p.Level) || p.inv.Count("bronz_kutu") != boxes+1 {
			t.Fatal("1. günün öbür ödülleri yine verilmeli")
		}
	}
	again()
	if !w.timedUntil(p, timedMount, "at", now).Equal(until) {
		t.Fatal("süre üst üste eklenmemeli")
	}

	// Kayıttan geri gelir.
	if pr := loadProgress(p.progress.marshal()); pr.Sureli["binek:at"] != until.UnixMilli() || pr.Denenen["binek:at"] == "" {
		t.Fatalf("süreli sahiplik kaydedilmeli: %+v", pr.Sureli)
	}

	// Bin, periyi çağır; süre dolunca iner ve peri gider.
	w.teleport(p, 300, 300)
	w.handleMountToggle(p, &pb.MountToggleRequest{MountId: "at"})
	w.handleCompanionToggle(p, &pb.CompanionToggleRequest{CompanionId: "peri"})
	if p.Mount != "at" || p.Companion != "peri" || p.info().Companion != "peri" || p.progress.Yardimci != "peri" {
		t.Fatalf("binmeli ve peri yanında olmalı: %q %q", p.Mount, p.Companion)
	}
	for k := range p.progress.Sureli {
		p.progress.Sureli[k] = now.Add(-time.Second).UnixMilli()
	}
	w.expireTimed(p, now)
	if p.Mount != "" || p.Companion != "" || w.ownsMount(p, "at") || w.ownsCompanion(p, "peri") || len(p.progress.Sureli) != 0 {
		t.Fatalf("süre dolunca inmeli, peri gitmeli: %q %q %+v", p.Mount, p.Companion, p.progress.Sureli)
	}
	p.nextCompanion = time.Time{}
	w.handleCompanionToggle(p, &pb.CompanionToggleRequest{CompanionId: "peri"})
	if p.Companion != "" {
		t.Fatal("süresi dolan peri çağrılmamalı")
	}

	// Süre dolduktan sonraki 1. günde de yeniden verilmez.
	w.teleport(p, k.X, k.Z+2)
	again()
	if w.ownsMount(p, "at") || w.ownsCompanion(p, "peri") {
		t.Fatal("deneme ikinci kez verilmemeli")
	}
}

// Kural değişmeden önce 7 günlük ödülü almış karakter: süresi sürer, dolunca yeni deneme almaz.
func TestOldTimedRewardCountsAsTrial(t *testing.T) {
	w := testWorld()
	k := w.data.Genel.Sehir.Kahya
	p, _ := join(t, w, 1, "Ayse", k.X, k.Z+2)
	now := time.Now()
	p.progress.Sureli = map[string]int64{"binek:at": now.Add(5 * 24 * time.Hour).UnixMilli(), "yardimci:peri": now.Add(-time.Second).UnixMilli()}
	until := p.progress.Sureli["binek:at"]
	w.expireTimed(p, now)
	w.handleClaimLogin(p)
	if p.progress.LoginDay != 1 || p.progress.Sureli["binek:at"] != until || w.ownsCompanion(p, "peri") {
		t.Fatalf("eski ödül deneme sayılmalı: %+v", p.progress)
	}
}

// Çağrılı peri sahibinin yakındaki sandığını toplar; başkasının ya da uzaktaki sandığa dokunmaz.
func TestCompanionLootsOwnNearbyChests(t *testing.T) {
	w := testWorld()
	p, tc := join(t, w, 1, "Peri", 300, 300)
	o, _ := join(t, w, 2, "Baska", 300, 300)
	p.progress.Sureli = map[string]int64{"yardimci:peri": time.Now().Add(time.Hour).UnixMilli()}
	w.handleCompanionToggle(p, &pb.CompanionToggleRequest{CompanionId: "peri"})
	if p.Companion != "peri" {
		t.Fatal("peri çağrılmalı")
	}
	drop := func(owner *Player, x, z float32) *Chest {
		m := &Monster{Entity: Entity{X: x, Z: z}}
		w.dropChest(owner, m, 50, []gamedata.ItemCount{{Item: "kucuk_can_iksiri", Count: 3}})
		return w.chests[w.nextID]
	}
	near := drop(p, 308, 300)
	far := drop(p, 340, 300)
	other := drop(o, 302, 300)
	gold, pots := p.gold, p.inv.Count("kucuk_can_iksiri")
	tc.drain()
	w.updateCompanions()
	if w.chests[near.ID] != nil || p.gold != gold+50 || p.inv.Count("kucuk_can_iksiri") != pots+3 {
		t.Fatalf("yakındaki sandık toplanmalı: gold %d→%d iksir %d→%d", gold, p.gold, pots, p.inv.Count("kucuk_can_iksiri"))
	}
	if w.chests[far.ID] == nil || w.chests[other.ID] == nil {
		t.Fatal("uzaktaki ve başkasının sandığı kalmalı")
	}
	got := false
	for !got {
		select {
		case env := <-tc.in:
			if cp := env.GetCompanionPickup(); cp != nil && cp.ChestId == near.ID && cp.Gold == 50 {
				got = true
			}
			continue
		case <-time.After(time.Second):
		}
		break
	}
	if !got {
		t.Fatal("istemciye CompanionPickup gitmeli")
	}
	// Peri gönderilince toplamaz.
	p.nextCompanion = time.Time{}
	w.handleCompanionToggle(p, &pb.CompanionToggleRequest{})
	w.teleport(p, 335, 300)
	w.updateCompanions()
	if p.Companion != "" || w.chests[far.ID] == nil {
		t.Fatal("gönderilen peri toplamamalı")
	}
}
