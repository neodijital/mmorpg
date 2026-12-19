package gamedata

import "time"

// klanlar.yaml: klan (lonca) sistemi, ilk aşama (Yavuz isteği 19.12.2026). Açıklamalar dosyanın kendisinde.

// ClanLevel: bir klan seviyesi. XP toplam klan XP'sidir (bu seviyeye ulaşmak için).
type ClanLevel struct {
	Seviye int32 `yaml:"seviye"`
	XP     int64 `yaml:"xp"`
	Uye    int32 `yaml:"uye"`
}

// ClanDonation: bir bağış kademesi.
type ClanDonation struct {
	Gold int64 `yaml:"gold"`
	XP   int64 `yaml:"xp"`
	Para int64 `yaml:"para"`
}

// ClanShopItem: klan dükkânında bir satır (klan parasıyla alınır, kişi başı haftalık sınırlı).
type ClanShopItem struct {
	Kod        string `yaml:"kod"`
	Esya       string `yaml:"esya"`
	Adet       int32  `yaml:"adet"`
	Fiyat      int64  `yaml:"fiyat"`
	Sinir      int32  `yaml:"sinir"`
	KlanSeviye int32  `yaml:"klan_seviye"`
}

// Clan: klanlar.yaml'ın tamamı.
type Clan struct {
	Kurma struct {
		Seviye int32 `yaml:"seviye"`
		Gold   int64 `yaml:"gold"`
	} `yaml:"kurma"`
	Ad struct {
		EnAz  int `yaml:"en_az"`
		EnCok int `yaml:"en_cok"`
	} `yaml:"ad"`
	EnCokYardimci      int         `yaml:"en_cok_yardimci"`
	DavetSuresiSn      float64     `yaml:"davet_suresi_sn"`
	AyrilmaBeklemeSaat float64     `yaml:"ayrilma_bekleme_saat"`
	Seviyeler          []ClanLevel `yaml:"seviyeler"`
	Bagis              struct {
		Gunluk    int            `yaml:"gunluk"`
		Kademeler []ClanDonation `yaml:"kademeler"`
	} `yaml:"bagis"`
	Dukkan []ClanShopItem `yaml:"dukkan"`
}

// LeaveWait: kendi isteğiyle ayrılanın yeni klana girebilmek için beklediği süre.
func (c *Clan) LeaveWait() time.Duration {
	return time.Duration(c.AyrilmaBeklemeSaat * float64(time.Hour))
}

// InviteWait: davetin açık kaldığı süre.
func (c *Clan) InviteWait() time.Duration {
	return time.Duration(c.DavetSuresiSn * float64(time.Second))
}

// LevelFor: toplam XP'ye göre klan seviyesi (seviyeler listesindeki en yüksek ulaşılan).
func (c *Clan) LevelFor(xp int64) ClanLevel {
	lv := c.Seviyeler[0]
	for _, l := range c.Seviyeler {
		if xp >= l.XP {
			lv = l
		}
	}
	return lv
}

// NextLevel: verilen seviyeden sonraki seviye (en yüksekteyse ok false).
func (c *Clan) NextLevel(seviye int32) (ClanLevel, bool) {
	for _, l := range c.Seviyeler {
		if l.Seviye == seviye+1 {
			return l, true
		}
	}
	return ClanLevel{}, false
}

// ShopItem: kodu verilen dükkân satırı (yoksa nil).
func (c *Clan) ShopItem(kod string) *ClanShopItem {
	for i := range c.Dukkan {
		if c.Dukkan[i].Kod == kod {
			return &c.Dukkan[i]
		}
	}
	return nil
}

// loadClans, klanlar.yaml'ı okur ve doğrular (eşyalar ve yükseltme verisi okunduktan sonra).
func (d *Data) loadClans(bad func(string, ...any)) {
	c := &d.Klan
	if err := readYAML(d.dir, "klanlar.yaml", c); err != nil {
		bad("%v", err)
		return
	}
	f := "klanlar.yaml: "
	if c.Kurma.Seviye < 1 || c.Kurma.Gold < 0 {
		bad(f + "kurma.seviye en az 1, kurma.gold eksi olmamalı")
	}
	if c.Ad.EnAz < 1 || c.Ad.EnCok < c.Ad.EnAz {
		bad(f + "ad.en_az en az 1, ad.en_cok en_az'dan küçük olmamalı")
	}
	if c.EnCokYardimci < 0 || c.DavetSuresiSn <= 0 || c.AyrilmaBeklemeSaat < 0 {
		bad(f + "en_cok_yardimci, davet_suresi_sn ve ayrilma_bekleme_saat geçersiz")
	}
	if len(c.Seviyeler) == 0 {
		bad(f + "seviyeler boş olamaz")
	}
	for i, l := range c.Seviyeler {
		switch {
		case l.Seviye != int32(i+1):
			bad(f+"seviyeler 1'den başlayıp birer artmalı (%d. satır seviye %d)", i+1, l.Seviye)
		case i == 0 && l.XP != 0:
			bad(f + "1. seviyenin xp'si 0 olmalı")
		case i > 0 && l.XP <= c.Seviyeler[i-1].XP:
			bad(f+"%d. seviyenin xp'si bir öncekinden büyük olmalı", l.Seviye)
		case l.Uye < 2 || (i > 0 && l.Uye < c.Seviyeler[i-1].Uye):
			bad(f+"%d. seviyenin üye yeri en az 2 olmalı ve azalmamalı", l.Seviye)
		}
	}
	if c.Bagis.Gunluk < 1 || len(c.Bagis.Kademeler) == 0 {
		bad(f + "bagis.gunluk en az 1 olmalı ve en az bir kademe olmalı")
	}
	for i, k := range c.Bagis.Kademeler {
		if k.Gold <= 0 || k.XP < 0 || k.Para < 0 {
			bad(f+"bağış kademesi %d: gold artı, xp ve para eksi olmamalı", i+1)
		}
	}
	seen := map[string]bool{}
	for _, s := range c.Dukkan {
		it := d.Items[s.Esya]
		switch {
		case s.Kod == "" || seen[s.Kod]:
			bad(f+"dükkân kodu boş ya da tekrar: %q", s.Kod)
		case it == nil:
			bad(f+"dükkân %s: eşya %q esyalar.yaml'da yok", s.Kod, s.Esya)
		case it.Tur == "parsomen" || it.Tur == "sc" || s.Esya == d.Upgrade.KorumaTilsimi:
			// Yavuz isteği 19.12.2026: Gold çıkışını bozmasın diye parşömen, Koruma Tılsımı ve SC satılmaz.
			bad(f+"dükkân %s: %s klan dükkânında satılamaz (parşömen, Koruma Tılsımı ve SC yasak)", s.Kod, it.Ad)
		case s.Adet < 1 || s.Fiyat < 1 || s.Sinir < 1:
			bad(f+"dükkân %s: adet, fiyat ve sinir en az 1 olmalı", s.Kod)
		case s.KlanSeviye < 1 || int(s.KlanSeviye) > len(c.Seviyeler):
			bad(f+"dükkân %s: klan_seviye 1..%d arasında olmalı", s.Kod, len(c.Seviyeler))
		case it.Yigin > 0 && s.Adet > int32(it.Yigin):
			bad(f+"dükkân %s: adet %d bir yuvaya sığmıyor (yigin %d)", s.Kod, s.Adet, it.Yigin)
		}
		seen[s.Kod] = true
	}
}
