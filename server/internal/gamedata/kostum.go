package gamedata

import (
	"math"
	"slices"
)

// kostumler.yaml: süreli kostüm seti (Warie; Yavuz isteği 23.12.2026). Açıklamalar dosyanın kendisinde.

// Kostümün takılırken seçilen bonusları.
const (
	CostumeAttack = "atak"
	CostumeArmor  = "defans"
	CostumeHP     = "can"
)

// CostumeBonuses, geçerli bonusların listesi (istemcideki sırayla).
var CostumeBonuses = []string{CostumeAttack, CostumeArmor, CostumeHP}

// Kostümün giyildiği yerler.
const (
	CostumeBody = "zirh"
	CostumeHead = "kask"
)

// CostumePiece: setin bir parçası ve seçilebilen bonusları.
type CostumePiece struct {
	Kod    string  `yaml:"kod"`
	Set    string  `yaml:"set"`
	Yer    string  `yaml:"yer"`
	Can    int32   `yaml:"can"`
	Defans int32   `yaml:"defans"`
	Atak   float64 `yaml:"atak"`
}

// Scaled: en üst seviyedeki değerin (can, defans) bu seviyedeki karşılığı.
func (c *CostumePiece) Scaled(v, level, maxLevel int32) int32 {
	if maxLevel <= 0 || level >= maxLevel {
		return v
	}
	return int32(math.Round(float64(v) * float64(level) / float64(maxLevel)))
}

// CostumeItem: çantadaki kostüm eşyası.
type CostumeItem struct {
	Esya  string        `yaml:"esya"`
	Parca string        `yaml:"parca"`
	Gun   int           `yaml:"gun"`
	Piece *CostumePiece `yaml:"-"`
}

// Costumes: kostumler.yaml'ın tamamı. ByItem: eşya kodu → kostüm eşyası.
type Costumes struct {
	Parcalar []*CostumePiece         `yaml:"parcalar"`
	Esyalar  []*CostumeItem          `yaml:"esyalar"`
	ByItem   map[string]*CostumeItem `yaml:"-"`
}

// IsCostume: süreli kostüm eşyası mı.
func (it *Item) IsCostume() bool { return it.Tur == "kostum" }

// ValidCostumeBonus: seçilebilen bir bonus mu.
func ValidCostumeBonus(b string) bool { return slices.Contains(CostumeBonuses, b) }

// loadCostumes, kostumler.yaml'ı okur ve doğrular (eşyalar okunduktan sonra).
func (d *Data) loadCostumes(bad func(string, ...any)) {
	c := &d.Costume
	c.ByItem = map[string]*CostumeItem{}
	if err := readYAML(d.dir, "kostumler.yaml", c); err != nil {
		bad("%v", err)
		return
	}
	pieces := map[string]*CostumePiece{}
	for _, p := range c.Parcalar {
		if p.Kod == "" || pieces[p.Kod] != nil {
			bad("kostumler.yaml: parça kodu boş ya da iki kez yazılmış: %q", p.Kod)
			continue
		}
		pieces[p.Kod] = p
		if p.Set == "" {
			bad("kostumler.yaml: %s: set adı boş", p.Kod)
		}
		if p.Yer != CostumeBody && p.Yer != CostumeHead {
			bad("kostumler.yaml: %s: yer zirh ya da kask olmalı", p.Kod)
		}
		if p.Can <= 0 || p.Defans <= 0 || p.Atak <= 0 || p.Atak > 0.5 {
			bad("kostumler.yaml: %s: can, defans ve atak 0'dan büyük olmalı (atak oran: 0.02 = %%2)", p.Kod)
		}
	}
	for _, ci := range c.Esyalar {
		it := d.Items[ci.Esya]
		ci.Piece = pieces[ci.Parca]
		switch {
		case it == nil || !it.IsCostume():
			bad("kostumler.yaml: %q esyalar.yaml'da tur: kostum olan bir eşya değil", ci.Esya)
			continue
		case ci.Piece == nil:
			bad("kostumler.yaml: %s: %q diye bir parça yok", ci.Esya, ci.Parca)
			continue
		case ci.Gun < 1:
			bad("kostumler.yaml: %s: gun en az 1 olmalı", ci.Esya)
		case c.ByItem[ci.Esya] != nil:
			bad("kostumler.yaml: %s iki kez yazılmış", ci.Esya)
		}
		c.ByItem[ci.Esya] = ci
	}
	for _, it := range d.ItemOrder {
		if it.IsCostume() && c.ByItem[it.Kod] == nil {
			bad("kostumler.yaml: %s eşyası için satır yok", it.Kod)
		}
	}
}
