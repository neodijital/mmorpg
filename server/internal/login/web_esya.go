package login

import (
	"cmp"
	"fmt"
	"slices"
	"strings"
	"unicode"

	"mmo/internal/game"
	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// Sitenin eşya sayfası (/esyalar): oyundaki bütün eşyalar, oyundaki eşya kartında yazan bütün özellikleriyle. Her şey
// server/data'dan gelir; resimler e_<kod>.webp (tools/site/resimler.py).

type siteEsya struct {
	Kod, Ad, Resim string
	Tur            string // "Kılıç", "Yay", "Kask"
	Derece         string // Unique, Nadir, Gümüş...
	Cins           string // adın rengi: unique, nadir ya da boş
	Gereken        []string
	Ozellikler     []string
	Set            string
	SetBonus       []string
	Artilar        []string // tablonun sütunları: "+1", "+2"... (yükselmeyen eşyada boş)
	Artan          []siteArtan
	Notlar         []string
	Nereden        []string
	Fiyat          string

	grup, ara string
	siniflar  []pb.CharacterClass // boşsa herkes
	seviye    int32
}

// siteArtan: artıyla büyüyen bir özelliğin her artıdaki değeri.
type siteArtan struct {
	Ad       string
	Degerler []string
}

type siteEsyaGrubu struct {
	Kod, Ad string
	Esyalar []*siteEsya
}

// esyaGruplari: sayfadaki sıra; kod esyalar.yaml'daki türdür.
var esyaGruplari = [][2]string{{"silah", "Silahlar"}, {"zirh", "Zırhlar"}, {"kask", "Kasklar"}, {"eldiven", "Eldivenler"},
	{"cizme", "Çizmeler"}, {"yuzuk", "Yüzükler"}, {"kupe", "Küpeler"}, {"kolye", "Kolyeler"}, {"kemer", "Kemerler"},
	{"iksir", "İksirler"}, {"sc", "Buff Scroll'ları"}, {"parsomen", "Scroll'lar"}, {"kutu", "Kutular ve taşlar"},
	{"sureli", "Süreli binek ve yardımcılar"}, {"kostum", "Kostümler"}, {"diger", "Diğer"}}

var esyaTurleri = map[string]string{"silah": "Silah", "zirh": "Zırh", "kask": "Kask", "eldiven": "Eldiven", "cizme": "Çizme",
	"yuzuk": "Yüzük", "kupe": "Küpe", "kolye": "Kolye", "kemer": "Kemer", "iksir": "İksir", "sc": "Buff Scroll",
	"parsomen": "Scroll", "kutu": "Kutu", "kostum": "Kostüm", "sureli": "Süreli binek", "diger": "Eşya"}

const enCokYaratik = 8 // bir eşyanın kaynağında adıyla yazılan yaratık sayısı

func siteEsyalari(d *gamedata.Data) []siteEsyaGrubu {
	nereden := esyaKaynaklari(d)
	var out []siteEsyaGrubu
	for _, g := range esyaGruplari {
		sg := siteEsyaGrubu{Kod: g[0], Ad: g[1]}
		for _, it := range d.ItemOrder {
			if it.Tur == g[0] {
				e := siteEsyasi(d, it)
				e.Nereden = nereden[it.Kod]
				sg.Esyalar = append(sg.Esyalar, e)
			}
		}
		// Aynı sınıfın eşyaları arka arkaya, düşük seviyeden yükseğe; herkesin giydikleri önce.
		slices.SortStableFunc(sg.Esyalar, func(a, b *siteEsya) int {
			return cmp.Or(slices.Compare(a.siniflar, b.siniflar), cmp.Compare(a.seviye, b.seviye))
		})
		if len(sg.Esyalar) > 0 {
			out = append(out, sg)
		}
	}
	return out
}

func siteEsyasi(d *gamedata.Data, it *gamedata.Item) *siteEsya {
	e := &siteEsya{Kod: it.Kod, Ad: it.Ad, Tur: esyaTurleri[it.Tur], grup: it.Tur, siniflar: it.Classes, seviye: it.Seviye, ara: aramaYazi(it.Ad)}
	if r := "e_" + it.Kod; resimVar(r) {
		e.Resim = r
	}
	if it.SilahTuru == "yay" {
		e.Tur = "Yay"
	}
	switch {
	case it.Unique:
		e.Derece, e.Cins = "Unique", "unique"
	case it.Nadir:
		e.Derece, e.Cins = "Nadir", "nadir"
	case it.Derece != "":
		e.Derece = dereceAdlari[it.Derece]
	}

	if s := it.StatReqText(); s != "" { // seviye takma şartı değildir, gösterilmez
		e.Gereken = append(e.Gereken, "Gereken "+s)
	}
	if len(it.Classes) > 0 {
		var ad []string
		for _, c := range it.Classes {
			ad = append(ad, d.Classes[c].Ad)
		}
		e.Gereken = append(e.Gereken, strings.Join(ad, ", "))
	} else if it.Slot != pb.EquipSlot_EQUIP_NONE {
		e.Gereken = append(e.Gereken, "Bütün sınıflar")
	}

	ekle := func(v int32, yazi string) {
		if v > 0 {
			e.Ozellikler = append(e.Ozellikler, fmt.Sprintf(yazi, v))
		}
	}
	ekle(it.HP, "Can +%d doldurur")
	ekle(it.MP, "Mana +%d doldurur")
	ekle(it.Saldiri, "Saldırı +%d")
	ekle(it.Zirh, "Defans +%d")
	ekle(it.Guc, "Güç +%d")
	ekle(it.Cev, "Çeviklik +%d")
	ekle(it.Zeka, "Zekâ +%d")
	ekle(it.Day, "Dayanıklılık +%d")
	ekle(it.AlevDirenci, "Alev Direnci +%d")
	ekle(it.BuzDirenci, "Buz Direnci +%d")
	ekle(it.YildirimDirenci, "Yıldırım Direnci +%d")
	ekle(it.KilicSavunmasi, "Kılıç Savunması %%%d")
	ekle(it.HancerSavunmasi, "Hançer Savunması %%%d")
	if z := d.Zindan; z != nil {
		e.Ozellikler = append(e.Ozellikler, it.Ozel.Yazilar(z.Ad)...)
	}
	if c := d.Costume.ByItem[it.Kod]; c != nil {
		e.Ozellikler = append(e.Ozellikler, fmt.Sprintf("Giyerken biri seçilir: Can +%d, Defans +%d ya da Atak +%%%s",
			c.Piece.Can, c.Piece.Defans, ondalik(c.Piece.Atak*100)))
	}
	if it.SilahTuru == "yay" {
		e.Ozellikler = append(e.Ozellikler, fmt.Sprintf("Menzil %s m", ondalik(d.Genel.Yay.Menzil)))
	}

	e.Artilar, e.Artan = esyaArtilari(d, it)

	if s := d.SetOf[it.Kod]; s != nil {
		e.Set = s.Ad
		for _, b := range s.Basamaklar {
			var p []string
			for _, x := range []struct {
				v    int32
				yazi string
			}{{b.Day, "Dayanıklılık +%d"}, {b.AnaStat, setStati(d, it) + " +%d"}, {b.Direnc, "bütün dirençler +%d"},
				{b.Saldiri, "Saldırı +%d"}, {b.Savunma, "Kılıç ve Hançer Savunması +%%%d"}} {
				if x.v > 0 {
					p = append(p, fmt.Sprintf(x.yazi, x.v))
				}
			}
			e.SetBonus = append(e.SetBonus, fmt.Sprintf("%d parça: %s", b.Parca, strings.Join(p, ", ")))
		}
	}
	if it.Aciklama != "" {
		e.Notlar = append(e.Notlar, it.Aciklama)
	}
	if n := d.MergeMax(it); n > 0 {
		e.Notlar = append(e.Notlar, fmt.Sprintf("Demirci'de %d aynısı birleşir, en fazla +%d.", d.Merge.Adet, n))
	}

	var f []string
	if it.Dukkanda {
		f = append(f, "Alış "+binlik(it.Fiyat)+" Gold")
	}
	if s := int64(float64(it.Fiyat) * d.Genel.Envanter.NPCSatisOrani); s > 0 && !it.Bagli {
		f = append(f, "Satış "+binlik(s)+" Gold")
	}
	if it.Bagli {
		f = append(f, "Karaktere bağlı: satılamaz, takas edilemez")
	}
	e.Fiyat = strings.Join(f, ", ")
	return e
}

// esyaArtilari: Demirci'de yükselen (silah, zırh parçaları) ya da birleşen (nadir ve unique takı) eşyanın her artıdaki
// değerleri. Hesap oyununkidir (game.PlusStats, AccessoryPlus); yalnız artıyla değişen özellikler yazılır.
func esyaArtilari(d *gamedata.Data, it *gamedata.Item) (artilar []string, artan []siteArtan) {
	son := d.MergeMax(it)
	if d.Upgradable(it) {
		son = d.Upgrade.EnYuksek
	}
	satirlar := []struct{ ad, yazi string }{{"Saldırı", "%d"}, {"Defans", "%d"}, {"Güç", "%d"}, {"Çeviklik", "%d"}, {"Zekâ", "%d"},
		{"Dayanıklılık", "%d"}, {"Alev Direnci", "%d"}, {"Buz Direnci", "%d"}, {"Yıldırım Direnci", "%d"},
		{"Kılıç Savunması", "%%%d"}, {"Hançer Savunması", "%%%d"}}
	degerler := func(arti int) []int32 {
		saldiri, defans := game.PlusStats(d, it, arti)
		a := d.AccessoryPlus(it, arti)
		return []int32{saldiri, defans, a.Bonus.Guc, a.Bonus.Cev, a.Bonus.Zeka, a.Bonus.Day, a.Alev, a.Buz, a.Yildirim, a.Kilic, a.Hancer}
	}
	taban := degerler(0)
	for i, s := range satirlar {
		x := siteArtan{Ad: s.ad}
		degisti := false
		for n := 1; n <= son; n++ {
			v := degerler(n)[i]
			degisti = degisti || v != taban[i]
			x.Degerler = append(x.Degerler, fmt.Sprintf(s.yazi, v))
		}
		if degisti {
			artan = append(artan, x)
		}
	}
	if len(artan) > 0 {
		for n := 1; n <= son; n++ {
			artilar = append(artilar, fmt.Sprintf("+%d", n))
		}
	}
	return artilar, artan
}

func setStati(d *gamedata.Data, it *gamedata.Item) string {
	if len(it.Classes) == 0 {
		return "Ana stat"
	}
	return gamedata.StatNames[d.Classes[it.Classes[0]].AnaOzellik]
}

func ondalik(v float64) string { return strings.Replace(fmt.Sprintf("%.4g", v), ".", ",", 1) }

// aramaYazi: büyük küçük harf ve Türkçe harf farkı aramayı bozmasın ("yuzuk" → "Yüzük").
func aramaYazi(s string) string {
	return strings.NewReplacer("ı", "i", "ş", "s", "ğ", "g", "ü", "u", "ö", "o", "ç", "c", "â", "a", "û", "u").
		Replace(strings.ToLowerSpecial(unicode.TurkishCase, s))
}

// esyaKaynaklari: eşya kodu → nereden geldiği. Şanslar yazılmaz: oyunda da gösterilmiyor.
func esyaKaynaklari(d *gamedata.Data) map[string][]string {
	yaratik := map[string][]*gamedata.Monster{}
	for _, m := range d.MonsterOrder {
		gorulen := map[string]bool{}
		ekle := func(esya, havuz string) {
			kodlar := []string{esya}
			if h := d.Pools[havuz]; h != nil {
				for _, x := range h.Esyalar {
					kodlar = append(kodlar, x.Esya)
				}
			}
			for _, k := range kodlar {
				if d.Items[k] != nil && !gorulen[k] {
					gorulen[k] = true
					yaratik[k] = append(yaratik[k], m)
				}
			}
		}
		for _, x := range m.Dusenler {
			ekle(x.Esya, x.Havuz)
		}
		for _, x := range m.Kesin {
			ekle(x.Esya, "")
		}
		if m.ListedenBir != nil {
			for _, x := range m.ListedenBir.Secenekler {
				ekle(x.Esya, x.Havuz)
			}
		}
	}

	out := map[string][]string{}
	ekle := func(kod, yazi string) {
		if d.Items[kod] != nil && !slices.Contains(out[kod], yazi) { // herkese ödülü olmayan etkinliğin kodu boştur
			out[kod] = append(out[kod], yazi)
		}
	}
	sayili := func(l []gamedata.ItemCount, yazi string) {
		for _, x := range l {
			ekle(x.Item, yazi)
		}
	}
	for _, it := range d.ItemOrder {
		if it.Dukkanda {
			ekle(it.Kod, "Tüccar")
		}
		if d.Zindan != nil && it.Kaynak == "zindan" {
			ekle(it.Kod, d.Zindan.Ad+" ödülü")
		}
		l := yaratik[it.Kod]
		slices.SortStableFunc(l, func(a, b *gamedata.Monster) int { return cmp.Compare(a.Seviye.Min, b.Seviye.Min) })
		var ad []string
		for i, m := range l {
			if i == enCokYaratik {
				ad = append(ad, fmt.Sprintf("%d yaratık daha", len(l)-i))
				break
			}
			ad = append(ad, fmt.Sprintf("%s (%s)", m.Ad, seviyeYazi(m.Seviye)))
		}
		if len(ad) > 0 {
			ekle(it.Kod, strings.Join(ad, ", "))
		}
	}
	tas, tasta := 0, map[string][]string{} // Jungle taşları: hepsinden çıkan eşyada tek tek yazılmaz
	for _, it := range d.ItemOrder {       // kutular eşya sırasıyla
		b := d.Boxes[it.Kod]
		if b == nil {
			continue
		}
		for _, z := range b.Icerik {
			sayili(z.Items, it.Ad)
		}
		if b.Rastgele != nil {
			tas++
			for _, x := range b.Rastgele.Items {
				tasta[x.Kod] = append(tasta[x.Kod], it.Ad)
			}
		}
	}
	for kod, l := range tasta {
		if len(l) == tas {
			l = []string{"Jungle Taşları"}
		}
		for _, ad := range l {
			ekle(kod, ad)
		}
	}
	if c := d.Wheel; c != nil && c.Acik {
		for _, x := range c.Dilimler {
			sayili(x.Choices, "Şans Çarkı")
		}
	}
	if s := d.Shop; s != nil && s.Acik {
		for _, u := range s.Urunler {
			sayili(u.Items, "Mağaza")
		}
	}
	if z := d.Zindan; z != nil {
		sayili(z.Items, z.Ad+" ödülü")
		sayili(z.FastItems, z.Ad+" ödülü")
	}
	for _, e := range d.Events {
		if e.Acik == nil || *e.Acik {
			for _, kod := range slices.Concat([]string{e.Odul.Herkes}, e.Odul.Sira, e.Odul.Kazanan) {
				ekle(kod, e.Ad+" ödülü")
			}
			for _, o := range e.Odul.Dalga {
				ekle(o.Kutu, e.Ad+" ödülü")
			}
		}
	}
	if d.Duel != nil {
		for _, x := range slices.Concat(d.Duel.Odul.Galibiyet, d.Duel.Odul.Sira) {
			kod, _, _ := strings.Cut(x, " ")
			ekle(kod, "Düello Sezonu ödülü")
		}
	}
	for _, x := range d.LoginDays {
		sayili(x.Items, "Günlük giriş ödülü")
	}
	for _, b := range d.DailyBonuses {
		sayili(b.Items, "Günlük görevlerin hepsini bitirme ödülü")
	}
	for _, q := range d.QuestOrder {
		sayili(q.Odul.Items, "Görev ödülü")
	}
	for _, q := range d.MapQuests {
		sayili(q.Odul.Items, "Görev ödülü")
	}
	for _, x := range d.Genel.PvP.Tuccar {
		ekle(x.Esya, "PvP tüccarı")
	}
	for _, x := range d.Klan.Dukkan {
		ekle(x.Esya, "Klan dükkânı")
	}
	return out
}

// Esyalar: seçilen tür, sınıf ve ada uyanlar (boş süzgeç hepsini geçirir). Herkesin giydiği eşya her sınıfta görünür.
func (v *siteVeri) Esyalar(tur, sinif, ara string) (out []siteEsyaGrubu, n int) {
	ara = aramaYazi(ara)
	for _, g := range v.EsyaGruplari {
		if tur != "" && g.Kod != tur {
			continue
		}
		s := siteEsyaGrubu{Kod: g.Kod, Ad: g.Ad}
		for _, e := range g.Esyalar {
			if strings.Contains(e.ara, ara) && (sinif == "" || len(e.siniflar) == 0 || slices.Contains(e.siniflar, v.sinifNo[sinif])) {
				s.Esyalar = append(s.Esyalar, e)
			}
		}
		if len(s.Esyalar) > 0 {
			out, n = append(out, s), n+len(s.Esyalar)
		}
	}
	return out, n
}

func (w *web) esyalar(i *webIstek) {
	v, q := w.veri(), i.r.URL.Query()
	tur, sinif, ara := q.Get("tur"), q.Get("sinif"), strings.TrimSpace(q.Get("ara"))
	if !slices.ContainsFunc(v.EsyaGruplari, func(g siteEsyaGrubu) bool { return g.Kod == tur }) {
		tur = ""
	}
	if _, ok := v.sinifNo[sinif]; !ok {
		sinif = ""
	}
	l, n := v.Esyalar(tur, sinif, ara)
	w.goster(i, "esyalar", 200, sayfa{Baslik: "Eşyalar", Aciklama: "Elvoras Online'daki bütün silahlar, zırhlar, takılar ve öbür eşyalar, özellikleri ve nereden çıktıkları.",
		V: map[string]any{"Veri": v, "Gruplar": l, "Sayi": n, "Tur": tur, "Sinif": sinif, "Ara": ara}})
}
