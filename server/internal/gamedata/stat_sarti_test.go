package gamedata

import (
	"os"
	"path/filepath"
	"slices"
	"strings"
	"testing"
)

// loadWith: data/ kopyasında file içindeki old'u new ile değiştirip yükler.
func loadWith(t *testing.T, file, old, new string) error {
	t.Helper()
	dir := t.TempDir()
	ents, _ := os.ReadDir("../../data")
	for _, e := range ents {
		src := filepath.Join("../../data", e.Name())
		if e.IsDir() {
			os.Symlink(mustAbs(t, src), filepath.Join(dir, e.Name()))
			continue
		}
		b, _ := os.ReadFile(src)
		if e.Name() == file {
			if !strings.Contains(string(b), old) {
				t.Fatalf("%s içinde %q yok", file, old)
			}
			b = []byte(strings.Replace(string(b), old, new, 1))
		}
		os.WriteFile(filepath.Join(dir, e.Name()), b, 0o644)
	}
	_, err := Load(dir)
	return err
}

// Her silahın tek bir stat şartı var; normal silahlarda değerler belgedeki kademelerden.
func TestWeaponStatRequirements(t *testing.T) {
	d, err := Load("../../data")
	if err != nil {
		t.Fatal(err)
	}
	normal := []int32{0, 45, 80, 115, 150, 185, 200}
	weapons := 0
	for _, it := range d.ItemOrder {
		if !it.IsWeapon() {
			if it.NeedsStat() != (it.Req.Stat != "") {
				t.Errorf("%s: silah ve zırhta stat şartı olmalı, diğerlerinde olmamalı", it.Kod)
			}
			continue
		}
		weapons++
		if it.Req.Stat == "" {
			t.Errorf("%s: stat şartı yok", it.Kod)
		}
		if it.Req.Value > d.Genel.Stat.Sinir {
			t.Errorf("%s: şart %d stat sınırını (%d) aşıyor", it.Kod, it.Req.Value, d.Genel.Stat.Sinir)
		}
		if !it.Nadir && !it.Unique && it.Kaynak == "" && !slices.Contains(normal, it.Req.Value) {
			t.Errorf("%s: normal silah şartı %d, beklenen %v'den biri", it.Kod, it.Req.Value, normal)
		}
		if it.Seviye%10 == 5 && !it.Nadir && !it.Unique && it.Kaynak == "" {
			t.Errorf("%s: 5'li kademede normal silah kalmamalı", it.Kod)
		}
	}
	// 77 silah (2. aşama) + 7 normal yay (4. aşama, Okçu yolu) + 6 normal Güç topuzu (Atak Sağlıkçısı, 18.12.2026)
	// + 5 nadir ve 3 unique Okçu yayı (18.12.2026) + 6 Şans Çarkı silahı (19.12.2026)
	// + 15 zindan silahı (5 silah × 3 kademe, 25.12.2026).
	if weapons != 109 {
		t.Errorf("silah sayısı %d, beklenen 109", weapons)
	}
	g := d.Items["egitim_kilici"]
	if !g.MeetsStatReq(Stats{}) || d.Items["suvari_kilici"].MeetsStatReq(Stats{Guc: 44}) ||
		!d.Items["suvari_kilici"].MeetsStatReq(Stats{Guc: 45}) || d.Items["suvari_kilici"].MeetsStatReq(Stats{Cev: 200}) {
		t.Error("stat şartı karşılaştırması yanlış")
	}
	if s := d.Items["suvari_kilici"].StatReqText(); s != "45 Güç" {
		t.Errorf("şart metni %q", s)
	}
}

// Kalkan silahlar alt kademedeki aynı sınıf silahına döner; diğer kodlar olduğu gibi kalır.
func TestWeaponMigration(t *testing.T) {
	d, err := Load("../../data")
	if err != nil {
		t.Fatal(err)
	}
	if len(WeaponMigration) != 24 {
		t.Fatalf("göç tablosu %d girdi, beklenen 24", len(WeaponMigration))
	}
	for from, to := range WeaponMigration {
		if got := MigrateItemID(from); got != to {
			t.Errorf("%s → %s, beklenen %s", from, got, to)
		}
		if d.Items[to].Req.Value > 200 {
			t.Errorf("%s: hedef silahın şartı çok yüksek", to)
		}
	}
	for _, x := range [][2]string{{"mahzen_yayi", "mezar_krali_yayi"}, {"mezar_kolyesi", "mezar_krali_kolyesi"}} {
		if got := MigrateItemID(x[0]); got != x[1] {
			t.Errorf("%s → %s, beklenen %s", x[0], got, x[1])
		}
	}
	for _, id := range []string{"suvari_kilici", "kumas_zirh", "mezar_krali_yuzugu", ""} {
		if MigrateItemID(id) != id {
			t.Errorf("%q değişmemeli", id)
		}
	}
}

func TestStatRequirementValidation(t *testing.T) {
	cases := []struct{ old, new, want string }{
		{"stat_sarti: { guc: 0 }, seviye: 1, saldiri: 5", "seviye: 1, saldiri: 5", "tam bir stat_sarti"},
		{"stat_sarti: { guc: 0 }, seviye: 1, saldiri: 5", "stat_sarti: { guc: 0, day: 5 }, seviye: 1, saldiri: 5", "tam bir stat_sarti"},
		{"stat_sarti: { guc: 0 }, seviye: 1, saldiri: 5", "stat_sarti: { kuvvet: 10 }, seviye: 1, saldiri: 5", "tanınmıyor"},
		{"stat_sarti: { guc: 0 }, seviye: 1, saldiri: 5", "stat_sarti: { guc: -5 }, seviye: 1, saldiri: 5", "eksi olamaz"},
		{"tur: zirh, siniflar: [savasci, cevik], stat_sarti: { day: 0 }, seviye: 1,", "tur: zirh, siniflar: [savasci, cevik], seviye: 1,", "tam bir stat_sarti"},
		{"kod: gumus_yuzuk,", "stat_sarti: { cev: 10 }, kod: gumus_yuzuk,", "yalnız silah ve zırhlarda"},
		{"stat_sarti: { guc: 0 }, seviye: 1, saldiri: 5", "stat_sarti: { zeka_guc: 0 }, seviye: 1, saldiri: 5", "yalnız zırhta"},
		{"ad: Shortblade,", "ad: stinger,", "ile aynı"},
		{"kod: egitim_kilici,", "kod: celik_kilic,", "hâlâ var"},
	}
	for _, c := range cases {
		if err := loadWith(t, "esyalar.yaml", c.old, c.new); err == nil || !strings.Contains(err.Error(), c.want) {
			t.Errorf("%q: hata yakalanmadı: %v", c.want, err)
		}
	}
}

// Zırh şartı (26.12.2026): puanlarını önce ana statına, sınıra gelince Dayanıklılık'a veren her karakter, parçayı en geç
// eskiden seviye şartıyla taktığı seviyede takabilir. Sağlıkçı'nın iki yolu da (Güç ve Zekâ) aynı zırhı giyer.
func TestArmorStatRequirements(t *testing.T) {
	z := Item{Tur: "zirh", Req: StatReq{Stat: "guc", Value: 200}, ReqDay: 100}
	if z.MeetsStatReq(Stats{Guc: 200, Day: 99}) || z.MeetsStatReq(Stats{Guc: 199, Day: 100}) || !z.MeetsStatReq(Stats{Guc: 200, Day: 100}) {
		t.Error("iki şart birden tutmalı")
	}
	if s := z.StatReqText(); s != "200 Güç ve 100 Dayanıklılık" {
		t.Errorf("şart metni %q", s)
	}
	d, err := Load("../../data")
	if err != nil {
		t.Fatal(err)
	}
	for _, it := range d.ItemOrder {
		if !it.NeedsStat() || it.IsWeapon() {
			continue
		}
		for c, cl := range d.Classes {
			if !it.AllowedFor(c) {
				continue
			}
			yollar := []string{cl.AnaOzellik}
			if cl.GucSilahiMenzil > 0 && it.Req.Stat != "zeka" {
				yollar = append(yollar, "guc")
			}
			for _, yol := range yollar {
				own := d.BaseStats(c, it.Seviye)
				puan := (it.Seviye - 1) * 4
				ana := min(puan, d.Genel.Stat.Sinir-own.Get(yol))
				own = own.Add(map[string]Stats{"guc": {Guc: ana}, "cev": {Cev: ana}, "zeka": {Zeka: ana}}[yol]).Add(Stats{Day: puan - ana})
				if it.Seviye >= 40 && it.Req.Stat != "day" && (it.ReqDay < 45 || it.ReqDay > 100) || it.Seviye < 40 && it.ReqDay != 0 {
					t.Errorf("%s: Dayanıklılık şartı %d (üst zırhta 45-100, altta yok)", it.Kod, it.ReqDay)
				}
				if !it.MeetsStatReq(own) {
					t.Errorf("%s: %s (%s yolu) %d. seviyede takamıyor: %s, statı %v", it.Kod, cl.Ad, yol, it.Seviye, it.StatReqText(), own)
				}
			}
		}
	}
}
