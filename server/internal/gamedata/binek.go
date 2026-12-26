package gamedata

import "fmt"

// binekler.yaml: binekler (at, ayı...). Hepsi sürelidir: "tur: sureli" eşya çantada kullanılınca süresi başlar.

// Mount, bir binek türü.
type Mount struct {
	Kod      string  `yaml:"kod"`
	Ad       string  `yaml:"ad"`
	Hiz      float32 `yaml:"hiz"`   // yürüme hızının kaç katı (1.6 = %60 hızlı)
	Model    string  `yaml:"model"` // istemcideki model (client-godot/Binekler/<model>.glb)
	Renk     string  `yaml:"renk"`  // "#rrggbb", simge rengi
	Aciklama string  `yaml:"aciklama"`
}

// Companion, bir yardımcı türü (peri). Binek gibi çağrılır; çağrılıyken oyuncunun yanında uçar ve sahibinin
// sandıklarını toplama_mesafesi içindeyse kendiliğinden toplar. Şimdilik yalnız günlük giriş ödülünden süreli gelir.
type Companion struct {
	Kod      string  `yaml:"kod"`
	Ad       string  `yaml:"ad"`
	Model    string  `yaml:"model"` // istemcideki görünüş ("peri": kodla çizilir)
	Renk     string  `yaml:"renk"`
	Aciklama string  `yaml:"aciklama"`
	Toplama  float32 `yaml:"toplama_mesafesi"` // metre
}

// TimedReward, süreli eşyadaki ya da giriş ödülündeki binek/yardımcı ("at 7" → 7 günlük Doru At).
type TimedReward struct {
	Kind string // "binek" ya da "yardimci"
	ID   string
	Days int
}

// MountData, binekler.yaml'ın tamamı.
type MountData struct {
	BinmeBekleme float64           `yaml:"binme_bekleme"`    // bin/in arasında en az kaç saniye
	DovusSonrasi float64           `yaml:"dovus_sonrasi_sn"` // son vuruştan kaç saniye sonra binilebilir
	Binekler     []Mount           `yaml:"binekler"`
	ByKod        map[string]*Mount `yaml:"-"`
	Order        []*Mount          `yaml:"-"`

	Yardimcilar []Companion           `yaml:"yardimcilar"`
	CompByKod   map[string]*Companion `yaml:"-"`
	CompOrder   []*Companion          `yaml:"-"`
}

// loadMounts, binekler.yaml'ı okur ve doğrular (eşyalar okunduktan sonra).
func (d *Data) loadMounts(bad func(string, ...any)) {
	m := &d.Binek
	if err := readYAML(d.dir, "binekler.yaml", m); err != nil {
		bad("%v", err)
		return
	}
	m.ByKod = map[string]*Mount{}
	if m.BinmeBekleme < 0 || m.DovusSonrasi < 0 {
		bad("binekler.yaml: binme_bekleme ve dovus_sonrasi_sn eksi olamaz")
	}
	for i := range m.Binekler {
		b := &m.Binekler[i]
		switch {
		case b.Kod == "" || b.Ad == "":
			bad("binekler.yaml: %d. bineğin kod veya ad alanı boş", i+1)
			continue
		case m.ByKod[b.Kod] != nil:
			bad("binekler.yaml: %q kodu iki kez yazılmış", b.Kod)
			continue
		case b.Hiz < 1 || b.Hiz > 3:
			bad("binekler.yaml: %s: hiz 1 ile 3 arasında olmalı (yürüme hızının katı)", b.Kod)
		}
		if b.Model == "" {
			b.Model = b.Kod
		}
		m.ByKod[b.Kod] = b
		m.Order = append(m.Order, b)
	}
	m.CompByKod = map[string]*Companion{}
	for i := range m.Yardimcilar {
		c := &m.Yardimcilar[i]
		switch {
		case c.Kod == "" || c.Ad == "":
			bad("binekler.yaml: yardimcilar: %d. yardımcının kod veya ad alanı boş", i+1)
			continue
		case m.CompByKod[c.Kod] != nil || m.ByKod[c.Kod] != nil:
			bad("binekler.yaml: yardimcilar: %q kodu iki kez yazılmış (binek kodlarıyla da çakışmamalı)", c.Kod)
			continue
		case c.Toplama < 0 || c.Toplama > 40:
			bad("binekler.yaml: yardimcilar: %s: toplama_mesafesi 0 ile 40 metre arasında olmalı", c.Kod)
		}
		if c.Model == "" {
			c.Model = c.Kod
		}
		m.CompByKod[c.Kod] = c
		m.CompOrder = append(m.CompOrder, c)
	}
	// Giriş ödülündeki süreli binek/yardımcı (gorevler.yaml → giris_odulu: binek: "at 7", yardimci: "peri 7").
	for i := range d.LoginDays {
		g := &d.LoginDays[i]
		parse := func(kind, v string) {
			if v == "" {
				return
			}
			tr, err := m.parseTimed(kind, v)
			if err != nil {
				bad("gorevler.yaml: giris_odulu %d. gün: %v", g.Gun, err)
				return
			}
			g.Timed = append(g.Timed, tr)
		}
		parse("binek", g.Binek)
		parse("yardimci", g.Yardimci)
	}
	for _, it := range d.ItemOrder {
		kind, v := "binek", it.Binek
		if it.Yardimci != "" {
			kind, v = "yardimci", it.Yardimci
		}
		if it.Tur != "sureli" {
			if v != "" {
				bad("esyalar.yaml: %s: binek ve yardimci yalnız tur: sureli eşyada yazılır", it.Kod)
			}
			continue
		}
		if it.Binek != "" && it.Yardimci != "" {
			bad("esyalar.yaml: %s: binek ve yardimci birlikte yazılamaz", it.Kod)
		}
		tr, err := m.parseTimed(kind, v)
		if err != nil {
			bad("esyalar.yaml: %s: %v", it.Kod, err)
			continue
		}
		it.Timed = &tr
	}
}

// parseTimed, "at 7" yazısını okur. kind: "binek" ya da "yardimci".
func (m *MountData) parseTimed(kind, v string) (TimedReward, error) {
	tr := TimedReward{Kind: kind}
	if n, _ := fmt.Sscanf(v, "%s %d", &tr.ID, &tr.Days); n != 2 || tr.Days < 1 || tr.Days > 365 {
		return tr, fmt.Errorf("%s %q \"kod GÜN\" biçiminde olmalı (ör. \"at 7\")", kind, v)
	}
	if (kind == "binek" && m.ByKod[tr.ID] == nil) || (kind == "yardimci" && m.CompByKod[tr.ID] == nil) {
		return tr, fmt.Errorf("%s %q binekler.yaml'da yok", kind, tr.ID)
	}
	return tr, nil
}
