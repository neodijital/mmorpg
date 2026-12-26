// Package gamedata, oyunun sayılarını (sınıflar, skill'ler, canavarlar, eşyalar, XP tablosu)
// server/data klasöründeki YAML dosyalarından okur ve doğrular. Bu dosyalar kod bilmeden
// düzenlensin diye anahtarlar Türkçedir.
package gamedata

import (
	"bytes"
	"errors"
	"fmt"
	"math"
	"os"
	"path/filepath"
	"slices"
	"sort"
	"strconv"
	"strings"
	"time"

	"gopkg.in/yaml.v3"

	"mmo/internal/pb"
	"mmo/internal/terrain"
)

// ---------------- genel.yaml ----------------

// Combo: vuruştan sonra atılan bir adımla animasyon kilidini kısaltma (genel.yaml → dovus.combo; game/combo.go).
type Combo struct {
	Acik    bool    `yaml:"acik"`
	EnErken float64 `yaml:"en_erken"` // adım skill'den en erken kaç saniye sonra başlar
	Adim    float64 `yaml:"adim"`     // en az kaç metre
	Sure    float64 `yaml:"sure"`     // iki skill arası en az kaç saniye
	Mana    float64 `yaml:"mana"`     // combo'dan sonraki ana skill'in mana katı
	Kisalma float64 `yaml:"kisalma"`  // ana skill'i olmayanın (Hançer Çevik) bekleyen hasar skill'leri combo başına bu kadar saniye kısalır
}

type Dovus struct {
	AnaOzellikCarpani      float64 `yaml:"ana_ozellik_carpani"`
	DayaniklilikZirhCarpan float64 `yaml:"dayaniklilik_zirh_carpani"`
	RastgeleSapma          float64 `yaml:"rastgele_sapma"`
	ZirhEtkisi             float64 `yaml:"zirh_etkisi"`
	NormalVurusOrani       float64 `yaml:"normal_vurus_orani"` // oyuncunun normal vuruşu (R), skill'siz
	EnAzHasarOrani         float64 `yaml:"en_az_hasar_orani"`
	KritikTaban            float64 `yaml:"kritik_taban"`
	KritikCeviklikBasina   float64 `yaml:"kritik_ceviklik_basina"`
	KritikEnFazla          float64 `yaml:"kritik_en_fazla"`
	KritikCarpani          float64 `yaml:"kritik_carpani"`
	IsabetTaban            float64 `yaml:"isabet_taban"`
	SeviyeFarkiBasina      float64 `yaml:"seviye_farki_basina"`
	KacinmaCeviklikBasina  float64 `yaml:"kacinma_ceviklik_basina"`
	IsabetEnAz             float64 `yaml:"isabet_en_az"`
	IsabetEnFazla          float64 `yaml:"isabet_en_fazla"`
	CanavarCeviklik        float64 `yaml:"canavar_ceviklik_seviye_basina"`
	OrtakBekleme           float64 `yaml:"ortak_bekleme"`
	// DurmaSuresi, YakinDurmaSuresi: son adımından bu kadar saniye geçmeden hasar/zayıflatma skill'i atılmaz (uzaktan atılan
	// ve yakın dövüş). 0: koşarken de atılır.
	DurmaSuresi      float64 `yaml:"durma_suresi"`
	YakinDurmaSuresi float64 `yaml:"yakin_durma_suresi"`
	TelafiSuresi     float64 `yaml:"telafi_suresi"`
	Combo            Combo   `yaml:"combo"`
	MenzilPayi       float64 `yaml:"menzil_payi"`
	OdulKime         string  `yaml:"odul_kime"`
	// Büyü hasarı (kurgu 3.4): Saldırı × skill çarpanı × buyu_carpani × rastgele × direnc_olcegi / (direnc_olcegi + direnç).
	BuyuCarpani float64 `yaml:"buyu_carpani"`
	// PvP'de kontrol etkileri bu kadar saniye içinde art arda zayıflar (kurgu 4.1).
	KontrolAzalmaPenceresi float64 `yaml:"kontrol_azalma_penceresi"`
	// Kontrol azalmasının kategorileri: her kategori kendi içinde sayılır, birindeki etki öbürünün hakkını yemez.
	// Boşsa DefaultKontrolKategorileri.
	KontrolAzalmaKategorileri [][]string `yaml:"kontrol_azalma_kategorileri"`
	DirencOlcegi              float64    `yaml:"direnc_olcegi"`
	DirencGostergeOrani       float64    `yaml:"direnc_gosterge_orani"` // istemcide "dirençli" kalkanı bu orandan çok emilince
}

// DefaultKontrolKategorileri: (a) sersemletme, dondurma, susturma; (b) kök (kafes); (c) körleştirme, yavaşlatma.
var DefaultKontrolKategorileri = [][]string{{FxStun, FxFreeze, FxSilence}, {FxRoot}, {FxBlind, FxSlow}}

// ControlCategory: etki türünün PvP kontrol azalması kategorisi (0'dan); azalmaya girmiyorsa -1.
func (dv *Dovus) ControlCategory(t string) int {
	cats := dv.KontrolAzalmaKategorileri
	if len(cats) == 0 {
		cats = DefaultKontrolKategorileri
	}
	for i, c := range cats {
		if slices.Contains(c, t) {
			return i
		}
	}
	return -1
}

type Yenilenme struct {
	DovusDisiSure float64 `yaml:"dovus_disi_sure"`
	Aralik        float64 `yaml:"aralik"`
	HPOrani       float64 `yaml:"hp_orani"`
	MPOrani       float64 `yaml:"mp_orani"`
}

type Olum struct {
	DirilmeHPOrani       float64 `yaml:"dirilme_hp_orani"`
	DirilmeMPOrani       float64 `yaml:"dirilme_mp_orani"`
	CezaBaslangicSeviyes int32   `yaml:"ceza_baslangic_seviyesi"`
	XPKayipOrani         float64 `yaml:"xp_kayip_orani"`
	GoldKayipOrani       float64 `yaml:"gold_kayip_orani"`
}

type NPC struct {
	Ad string  `yaml:"ad"`
	X  float32 `yaml:"x"`
	Z  float32 `yaml:"z"`
	// Yon: kimse yokken baktığı yön (derece: 0 = +z güney, 90 = +x doğu). Oyuncu yaklaşınca ona döner.
	Yon float32 `yaml:"yon"`
}

type Sehir struct {
	// Ad: başlangıç şehrinin adı (oyunda haritada, girişte ve duyurularda görünür).
	Ad             string  `yaml:"ad"`
	X              float32 `yaml:"x"`
	Z              float32 `yaml:"z"`
	IlkBakis       float32 `yaml:"ilk_bakis"` // yeni karakterin ilk baktığı yön (derece)
	GuvenliYaricap float32 `yaml:"guvenli_yaricap"`
	Tuccar         NPC     `yaml:"tuccar"`
	// Hazinedar: eski Pazarcı'nın yerinde durur; kutular/ödüller/hazineler onda açılır.
	Hazinedar NPC `yaml:"hazinedar"`
	// Tellal: pazar meydanında durur, ara ara meydandaki tezgâhları ve yeni malları duyurur.
	Tellal        NPC     `yaml:"tellal"`
	Demirci       NPC     `yaml:"demirci"`
	PvPTuccar     NPC     `yaml:"pvp_tuccar"` // PvP puanıyla satan tüccar (kurgu 16.4; mallar genel.yaml → pvp.tuccar)
	Kahya         NPC     `yaml:"kahya"`
	Bankaci       NPC     `yaml:"bankaci"` // hesabın ortak bankası
	IslemMesafesi float32 `yaml:"islem_mesafesi"`
	Sur           Sur     `yaml:"sur"`
}

type Sandik struct {
	Sure         float64 `yaml:"sure"`
	AcmaMesafesi float32 `yaml:"acma_mesafesi"`
}

type Envanter struct {
	YuvaSayisi    int     `yaml:"yuva_sayisi"`
	NPCSatisOrani float64 `yaml:"npc_satis_orani"`
	IksirBekleme  float64 `yaml:"iksir_bekleme"`
	BaslangicGold int64   `yaml:"baslangic_gold"`
	// BankaYuva: hesabın bütün karakterlerinin ortak kullandığı bankanın yuva sayısı.
	BankaYuva int `yaml:"banka_yuva_sayisi"`
}

type XPKurali struct {
	GriSeviyeFarki int32   `yaml:"gri_seviye_farki"`
	GriAzalma      float64 `yaml:"gri_azalma"`
	GriEnAz        float64 `yaml:"gri_en_az"`
}

type Pazar struct {
	VergiYuzde     int        `yaml:"vergi_yuzde"`
	EnFazlaIlan    int        `yaml:"en_fazla_ilan"`
	IlanSuresiSaat int        `yaml:"ilan_suresi_saat"`
	SayfaBoyu      int        `yaml:"sayfa_boyu"`
	Alan           PazarAlani `yaml:"alan"`
	// Bu artı ve üstündeki eşyalar (ve bütün nadir/unique eşyalar) pazara konunca Pazar sohbetinde duyurulur.
	DuyuruArti int `yaml:"duyuru_arti"`
	// Tellal bu kadar saniyede bir meydandakilere seslenir (0 = susar).
	TellalAraligi float64 `yaml:"tellal_araligi"`
	// Tezgâh tabelası en fazla bu kadar harf.
	TabelaUzunlugu int `yaml:"tabela_uzunlugu"`
	// Tabelası olan her tezgâhın tabelası bu kadar dakikada bir Pazar sohbetinde, tezgâhın koordinatıyla duyurulur (0 = duyurulmaz).
	TabelaDuyuruDk float64 `yaml:"tabela_duyuru_dk"`
}

// PazarAlani: şehirde oyuncu tezgâhlarının dizildiği meydan. Merkezi (x, z), genişliği (doğu-batı) ve
// derinliği (kuzey-güney), metre. Tezgâhlar karşılıklı sıralar hâlinde dizilir: iki sıra bir koridora bakar.
// aralik: yan yana iki tezgâh arası. yol: ortadan geçen yolun genişliği (tezgâh konmaz).
type PazarAlani struct {
	Ad        string  `yaml:"ad"`
	X         float32 `yaml:"x"`
	Z         float32 `yaml:"z"`
	Genislik  float32 `yaml:"genislik"`
	Derinlik  float32 `yaml:"derinlik"`
	Aralik    float32 `yaml:"aralik"`
	SiraArasi float32 `yaml:"sira_arasi"`
	Yol       float32 `yaml:"yol"`
}

// StallSlot, bir tezgâhın yeri ve baktığı yön (derece; 0 = +Z / kuzey, 180 = güney).
type StallSlot struct {
	X, Z, Yaw float32
}

// Slots, meydandaki tezgâh yerlerini sırayla verir: önce meydanın yola yakın olanları (daha görünür).
func (a PazarAlani) Slots() []StallSlot {
	if a.Genislik <= 0 || a.Derinlik <= 0 || a.Aralik <= 0 || a.SiraArasi <= 0 {
		return nil
	}
	var out []StallSlot
	z0 := a.Z - a.Derinlik/2 + 1
	rows := int(a.Derinlik/a.SiraArasi) + 1
	// Sıralar ikişer ikişer koridora bakar: çift sıra kuzeye (koridor üstte), tek sıra güneye.
	for r := 0; r < rows; r++ {
		z := z0 + float32(r)*a.SiraArasi
		if z > a.Z+a.Derinlik/2-1 {
			break
		}
		yaw := float32(0)
		if r%2 == 1 {
			yaw = 180
		}
		var row []StallSlot
		for off := a.Yol/2 + a.Aralik/2; off <= a.Genislik/2-1; off += a.Aralik {
			row = append(row, StallSlot{a.X - off, z, yaw}, StallSlot{a.X + off, z, yaw})
		}
		out = append(out, row...)
	}
	// Yola yakın olanlar önce.
	sort.SliceStable(out, func(i, j int) bool {
		di, dj := abs32(out[i].X-a.X), abs32(out[j].X-a.X)
		if di != dj {
			return di < dj
		}
		return false
	})
	return out
}

func abs32(v float32) float32 {
	if v < 0 {
		return -v
	}
	return v
}

// Contains, (x, z) meydanın içinde mi.
func (a PazarAlani) Contains(x, z float32) bool {
	return abs32(x-a.X) <= a.Genislik/2 && abs32(z-a.Z) <= a.Derinlik/2
}

// DropKurali: kurgu belgesi "10.3 Seviye farkında nadir drop azalır".
type DropKurali struct {
	NadirSeviyeFarki int32   `yaml:"nadir_seviye_farki"`
	NadirAzalma      float64 `yaml:"nadir_azalma"`
	BosslaraUygula   bool    `yaml:"bosslara_uygula"`
}

// Parti: aynı ırktan oyuncular birlikte canavar keser.
type Parti struct {
	EnFazlaUye         int     `yaml:"en_fazla_uye"`
	EnFazlaSeviyeFarki int32   `yaml:"en_fazla_seviye_farki"`
	PaylasimMesafesi   float64 `yaml:"paylasim_mesafesi"`
	XPBonusUyeBasina   float64 `yaml:"xp_bonus_uye_basina"`
	DavetSuresi        float64 `yaml:"davet_suresi"`
}

// Kiralik: Gold'la kiralanan parti botları (game/kiralik.go). Açıklamalar genel.yaml → kiralik.
type Kiralik struct {
	Acik            bool    `yaml:"acik"`
	EnFazla         int     `yaml:"en_fazla"`
	SureSaat        int     `yaml:"sure_saat"`
	BotEnFazlaSv    int32   `yaml:"bot_en_fazla_seviye"` // 0: sınır yok
	Fiyat           int64   `yaml:"fiyat"`               // en üst seviyede bir botun fiyatı
	FiyatUssu       float64 `yaml:"fiyat_ussu"`
	SaldiriCarpani  float64 `yaml:"saldiri_carpani"`
	CanCarpani      float64 `yaml:"can_carpani"`
	SifaCarpani     float64 `yaml:"sifa_carpani"`
	DonusSn         float64 `yaml:"donus_sn"`
	IsinlanmaMesafe float32 `yaml:"isinlanma_mesafesi"`
	SurIci          SurIci  `yaml:"sur_ici"`
}

// SurIci: kiralık botların dolaşmadığı şehir içi (dünya koordinatı; yaricap 0: böyle bir yer yok).
type SurIci struct {
	X         float32 `yaml:"x"`
	Z         float32 `yaml:"z"`
	Yaricap   float32 `yaml:"yaricap"`
	CikisPayi float32 `yaml:"cikis_payi"` // dışarı sayılmak için yaricap'tan bu kadar uzaklaşmalı
}

// BotLevel: level. seviyedeki oyuncunun botunun seviyesi.
func (k Kiralik) BotLevel(level int32) int32 {
	if k.BotEnFazlaSv > 0 {
		return min(level, k.BotEnFazlaSv)
	}
	return level
}

// Price: level. seviyedeki bir botun fiyatı: fiyat × (seviye / en üst seviye)^fiyat_ussu, okunur bir sayıya
// (iki anlamlı basamak) yuvarlanır.
func (k Kiralik) Price(level, maxLevel int32) int64 {
	v := float64(k.Fiyat) * math.Pow(float64(max(level, 1))/float64(max(maxLevel, 1)), k.FiyatUssu)
	step := math.Pow(10, max(math.Floor(math.Log10(max(v, 1)))-1, 0))
	return max(int64(math.Round(v/step)*step), 100)
}

// Takas: iki oyuncu pazar kurmadan, yüz yüze eşya ve Gold değiş tokuşu yapar (game/trade.go).
type Takas struct {
	Mesafe      float64    `yaml:"mesafe"`        // iki oyuncu en fazla bu kadar metre uzakta olabilir
	DavetSuresi float64    `yaml:"davet_suresi"`  // istek bu kadar saniyede kabul edilmezse düşer
	EnFazlaEsya int        `yaml:"en_fazla_esya"` // bir tarafın koyabileceği en fazla eşya yığını
	Guven       TakasGuven `yaml:"guven"`
	// Büyük takas: bir tarafın verdiği Gold bu kadar ya da üstündeyse, veya nadir/unique ya da +BuyukTakasArti ve
	// üstü bir eşya geçiyorsa sunucu loguna "BÜYÜK TAKAS" satırı düşer (0: o ölçüt kapalı).
	BuyukTakasGold int64 `yaml:"buyuk_takas_gold"`
	BuyukTakasArti int   `yaml:"buyuk_takas_arti"`
}

// TakasGuven: botların Gold'u yeni hesaplardan taşımasını zorlaştıran şartlar (0: şart yok).
// EnAzSeviye altındaki karakter hiç takas yapamaz; EnAzOyunSaati'ni doldurmamış karakter takasa Gold koyamaz ve
// Gold içeren takası kabul edemez (eşya takası yapabilir).
type TakasGuven struct {
	EnAzSeviye    int32   `yaml:"en_az_seviye"`
	EnAzOyunSaati float64 `yaml:"en_az_oyun_saati"`
}

// Arkadas: arkadaş ve engelleme listesi (game/social.go).
type Arkadas struct {
	EnFazla      int     `yaml:"en_fazla"`       // listede en fazla bu kadar arkadaş
	DavetSuresi  float64 `yaml:"davet_suresi"`   // istek bu kadar saniyede cevaplanmazsa düşer
	EnFazlaEngel int     `yaml:"en_fazla_engel"` // engelleme listesinde en fazla bu kadar kişi
}

// Posta: oyuncular arası posta (game/mail.go). Ek şartları Takas.Guven'den okunur.
type Posta struct {
	KonuHarf    int   `yaml:"konu_harf"`
	MesajHarf   int   `yaml:"mesaj_harf"`
	EnFazlaEsya int   `yaml:"en_fazla_esya"`
	Ucret       int64 `yaml:"ucret"`       // her postanın sabit ücreti (silinir)
	UcretYuzde  int64 `yaml:"ucret_yuzde"` // gönderilen Gold'un yüzdesi kadar ek ücret (silinir)
	SaklamaGun  int   `yaml:"saklama_gun"` // alınmayan posta bu kadar gün sonra göndericiye döner
	Kutu        int   `yaml:"kutu"`        // kutuda en fazla bu kadar posta
}

type Genel struct {
	Dovus     Dovus       `yaml:"dovus"`
	Yenilenme Yenilenme   `yaml:"yenilenme"`
	Olum      Olum        `yaml:"olum"`
	Sehir     Sehir       `yaml:"sehir"`
	Sandik    Sandik      `yaml:"sandik"`
	Envanter  Envanter    `yaml:"envanter"`
	XP        XPKurali    `yaml:"xp"`
	Pazar     Pazar       `yaml:"pazar"`
	Drop      DropKurali  `yaml:"drop"`
	Parti     Parti       `yaml:"parti"`
	Kiralik   Kiralik     `yaml:"kiralik"`
	Takas     Takas       `yaml:"takas"`
	Arkadas   Arkadas     `yaml:"arkadas"`
	Posta     Posta       `yaml:"posta"`
	Bekci     BekciKurali `yaml:"bekci"`
	PvP       PvPKurali   `yaml:"pvp"`
	GM        GM          `yaml:"gm"`
	Buff      BuffKurali  `yaml:"buff"`
	Stat      StatKurali  `yaml:"stat"`
	Sifa      SifaKurali  `yaml:"sifa"`
	Yay       YayKurali   `yaml:"yay"`
	Tamir     TamirKurali `yaml:"tamir"`
	Dinlenme  Dinlenme    `yaml:"dinlenme"`
}

// YayKurali: Çevik'in Okçu yolu (kurgu 4.1). Yay takılıyken normal saldırının menzili ve aralığı; bir okun gövdesinin
// yarıçapı (yelpaze okları ışın olarak atılır, hedefin gövdesine bu kadar yaklaşan ok değer). Açıklamalar genel.yaml → yay.
type YayKurali struct {
	Menzil         float64 `yaml:"menzil"`
	SaldiriAraligi float64 `yaml:"saldiri_araligi"`
	OkYaricapi     float64 `yaml:"ok_yaricapi"`
	// DurmaSuresi: yaylı oyuncu son adımından bu kadar saniye geçmeden ok atamaz (normal vuruş ve yay skill'leri;
	// Kaçış Atışı hariç). 0: koşarken de atar.
	DurmaSuresi float64 `yaml:"durma_suresi"`
}

// MaxWear: aşınmanın tavanı (on binde); bu değerdeki eşya kırıktır.
const MaxWear = 10000

// TamirKurali: eşya aşınması ve tamir (genel.yaml → tamir). Aşınma on bindedir (0 sağlam, MaxWear kırık).
type TamirKurali struct {
	Acik        bool    `yaml:"acik"`
	KesimAsinma int     `yaml:"kesim_asinma"` // ödül alınan her canavar kesiminde giyilen eşyalara
	OlumAsinma  int     `yaml:"olum_asinma"`  // canavara ölünce giyilen eşyalara
	UcretOrani  float64 `yaml:"ucret_orani"`
	ArtiCarpani float64 `yaml:"arti_carpani"`
	UyariEsigi  int     `yaml:"uyari_esigi"`
}

// RepairFee: aşınmış eşyanın tamir ücreti = değer × ucret_orani × (1 + arti_carpani × artı) × aşınma / MaxWear
// (yukarı yuvarlanır; aşınma varsa en az 1).
func (t TamirKurali) RepairFee(it *Item, plus, wear int) int64 {
	if it == nil || wear <= 0 {
		return 0
	}
	wear = min(wear, MaxWear)
	f := float64(it.Fiyat) * t.UcretOrani * (1 + t.ArtiCarpani*float64(plus)) * float64(wear) / MaxWear
	return max(1, int64(math.Ceil(f-1e-9)))
}

// SifaKurali: şifa gücü ve Zekâ şartlı skill'ler (Sağlıkçı'nın iki yolu, kurgu 4.1). Açıklamalar genel.yaml → sifa.
type SifaKurali struct {
	ZekaCarpani            float64 `yaml:"zeka_carpani"`              // şifa gücü = silah saldırısı + Zekâ × bu
	ZekaSartiSeviyeCarpani float64 `yaml:"zeka_sarti_seviye_carpani"` // Zekâ şartlı skill: kendi Zekâ ≥ seviye × bu
}

// IntReq: Zekâ şartlı skill'in o seviyedeki şartı (yukarı yuvarlanır); şart yoksa 0.
func (s SifaKurali) IntReq(sk *Skill, level int32) int32 {
	if sk == nil || !sk.ZekaSarti {
		return 0
	}
	return int32(math.Ceil(float64(level)*s.ZekaSartiSeviyeCarpani - 1e-9))
}

// WeaponOK: skill'in silah şartı (silah_stat) takılı silahla tutuyor mu.
func (s *Skill) WeaponOK(weapon *Item) bool {
	if s.SilahStat != "" && (weapon == nil || weapon.Req.Stat != s.SilahStat) {
		return false
	}
	switch s.SilahTuru {
	case WeaponBow:
		return weapon.IsBow()
	case WeaponDagger:
		return weapon != nil && !weapon.IsBow()
	}
	return true
}

// Silah türleri (esyalar.yaml / yetenekler.yaml → silah_turu). Çevik'in yay dışındaki silahları (hançer, pençe)
// hançer sayılır; eşyada silah_turu yalnız yayda yazılır.
const (
	WeaponBow    = "yay"
	WeaponDagger = "hancer"
)

// IsBow: eşya yay mı (nil değilse).
func (it *Item) IsBow() bool { return it != nil && it.SilahTuru == WeaponBow }

// HPPerLevel: sınıfın seviye başına canı; weapon takılı ve stat şartı tutan silah (yoksa nil).
func (c *Class) HPPerLevel(weapon *Item) int32 {
	if c.HancerHPSeviyeBasi > 0 && weapon != nil && !weapon.IsBow() {
		return c.HancerHPSeviyeBasi
	}
	return c.HPSeviyeBasi
}

// PvpMult: öbür ırktan oyuncuya vuruşta skill'in çarpanı (pvp_carpan yazılmamışsa carpan).
func (s *Skill) PvpMult() float64 {
	if s.PvpCarpan > 0 {
		return s.PvpCarpan
	}
	return s.Carpan
}

// Volley: skill birden çok ok atıyor mu (Üçlü Ok, Beşli Ok).
func (s *Skill) Volley() bool { return s.OkSayisi > 1 }

// ArmorShare: fiziksel vuruşta zırhın düşen payının katı (zirh_payi; yazılmazsa 1).
func (s *Skill) ArmorShare() float64 {
	if s.ZirhPayi > 0 {
		return s.ZirhPayi
	}
	return 1
}

// StatKurali: stat sınırı, puan sıfırlama fiyatı ve stat kuralı sürümü (oyun tarzları, kurgu 2). Açıklamalar genel.yaml → stat.
type StatKurali struct {
	Sinir            int32 `yaml:"stat_sinir"`         // taban + otomatik + serbest toplamının sınırı (eşya bonusu hariç)
	SifirlamaKatsayi int64 `yaml:"sifirlama_katsayi"`  // sıfırlama fiyatı = seviye² × bu
	Surum            int32 `yaml:"stat_kurali_surumu"` // eski sürümle dağıtılmış puanlar girişte bir kere bedava iade edilir
}

// ResetPrice: o seviyedeki karakterin puan sıfırlama fiyatı (Gold).
func (s StatKurali) ResetPrice(level int32) int64 {
	return int64(level) * int64(level) * s.SifirlamaKatsayi
}

// BuffKurali: buff parşömenleri (SC) ve Şifacı'nın Can/Defans buff'ları. Açıklamalar genel.yaml → buff.
type BuffKurali struct {
	ScSureDk    float64 `yaml:"sc_sure_dk"`    // dakika; buff parşömenleri (Atak/Defans/Can SC ve düello sürümleri)
	SkillSureDk float64 `yaml:"skill_sure_dk"` // dakika; Şifacı'nın Kutsama ve Koruma Duası buff'ları
	AtakOrani   float64 `yaml:"atak_orani"`    // Atak SC: fiziksel saldırı bu oranda artar (0.10 = %10)
	Can         int32   `yaml:"can"`           // Can SC ve Şifacı Can buff'ı: azami cana eklenen
	Defans      int32   `yaml:"defans"`        // Defans SC ve Şifacı Defans buff'ı: defansa (zırh) eklenen
	BozmaSureSn float64 `yaml:"bozma_sure_sn"` // Büyü Bozma: can ve defans buff'larının etkisiz kaldığı süre (saniye)
}

// Duration: buff etkisinin süresi (saniye): SC'ler sc_sure_dk, Şifacı buff'ları skill_sure_dk.
func (b BuffKurali) Duration(fx string) float64 {
	if IsScrollBuff(fx) {
		return b.ScSureDk * 60
	}
	return b.SkillSureDk * 60
}

// Value: buff etkisinin değeri (oran ya da sabit).
func (b BuffKurali) Value(fx string) float64 {
	switch BuffGroup(fx) {
	case BuffAtak:
		return b.AtakOrani
	case BuffCan:
		return float64(b.Can)
	case BuffDefans:
		return float64(b.Defans)
	}
	return 0
}

// BekciKurali: bölge bekçilerinin çıkışı (kurgu 13.7). Gün dilim_saat'lik dilimlere ayrılır (00:00'dan
// başlayarak, Türkiye saati); bekçi her dilimde rastgele bir anda çıkar. Kesildiği dilimden sonraki dilimde
// yeniden çıkar: kesilmeden dilim sonunu geçerse sonraki dilimin hakkı kullanılmış sayılır.
type BekciKurali struct {
	DilimSaat int `yaml:"dilim_saat"`
}

// PvPKurali: ırklar arası PvP (kurgu 16). Açıklamalar genel.yaml → pvp.
type PvPKurali struct {
	MinSeviye          int32   `yaml:"min_seviye"`
	OldurmePuani       int64   `yaml:"oldurme_puani"`
	OlumPuani          int64   `yaml:"olum_puani"`
	SeviyeFarki        int32   `yaml:"seviye_farki"`
	DusukCarpan        float64 `yaml:"dusuk_carpan"`
	YuksekCarpan       float64 `yaml:"yuksek_carpan"`
	AyniHedefSinir     int     `yaml:"ayni_hedef_sinir"`
	AyniHedefPencereDk float64 `yaml:"ayni_hedef_pencere_dk"`
	DogmaKorumasiSn    float64 `yaml:"dogma_korumasi_sn"`
	HaftalikOdul       []int64 `yaml:"haftalik_odul"` // haftanın 1., 2., ... oyuncusunun Gold'u (en fazla 10)
	// TamOdulPuani: haftalık Gold ödülünün tamamı için gereken puan; azıyla biten oranla alır (0 = hep tamamı).
	TamOdulPuani int64    `yaml:"tam_odul_puani"`
	Unvanlar     []string `yaml:"unvanlar"` // 1., 2., ... sıranın unvanı; liste kısaysa sonuncusu sonrakilere
	Tuccar       []PvPMal `yaml:"tuccar"`   // PvP tüccarının malları
	// Oyuncunun öbür ırktan oyuncuya verdiği her hasar (fiziksel ve büyü) bununla çarpılır. Yazılmazsa 1.
	HasarCarpani float64 `yaml:"hasar_carpani"`
	// Öbür ırktan oyuncuya büyü vuran, buyu_yavaslama_sn boyunca bu oranda yavaş yürür (0 = kapalı).
	BuyuYavaslama   float64 `yaml:"buyu_yavaslama"`
	BuyuYavaslamaSn float64 `yaml:"buyu_yavaslama_sn"`
	// En üst seviyenin altındaki her seviye için Büyücü'nün öbür ırktan oyuncuya büyüsü bu oranda azalır (0 = kapalı).
	BuyuSeviyeAzalma float64 `yaml:"buyu_seviye_azalma"`
	YaySeviyeArtis   float64 `yaml:"yay_seviye_artis"` // yay skill'inin öbür ırktan oyuncuya vuruşu, en üst seviyenin altındaki her seviye için artar
	// PvP haritasında oyunculara yapılan iyileştirme ve kalkanlar bununla çarpılır. Yazılmazsa 1.
	IyilestirmeCarpani float64 `yaml:"iyilestirme_carpani"`
	// PvP haritasında can iksirlerinin doldurduğu can bununla çarpılır (mana iksirleri değişmez). Yazılmazsa 1.
	IksirCarpani float64 `yaml:"iksir_carpani"`
	// PvP haritasında oyuncunun KENDİNE yaptığı iyileştirme ve kalkan iyilestirme_carpani'nın üstüne bununla da
	// çarpılır (dosta yapılan değişmez). Yazılmazsa 1.
	KendineIyilestirmeCarpani float64 `yaml:"kendine_iyilestirme_carpani"`
	// Güç şartlı silah takmış, ana statı Güç olmayan oyuncuda (Atak Sağlıkçısı) kendine_iyilestirme_carpani yerine
	// bu kullanılır. Yazılmazsa kendine_iyilestirme_carpani.
	KendineIyilestirmeGucSilahi float64 `yaml:"kendine_iyilestirme_guc_silahi"`
	// Uzun dövüşte iyileştirme azalması (PvP haritasında).
	IyilestirmeAzalmasi IyilestirmeAzalmasi `yaml:"iyilestirme_azalmasi"`
}

// IyilestirmeAzalmasi: dövüş baslangic_dk dakikayı geçince iyileştirme ve kalkanlar dakika_basina oranında azalır,
// sonra her tam dakikada bir o kadar daha (en fazla %100). Dövüş dışına çıkınca (yenilenme.dovus_disi_sure) sıfırlanır.
type IyilestirmeAzalmasi struct {
	BaslangicDk  float64 `yaml:"baslangic_dk"`
	DakikaBasina float64 `yaml:"dakika_basina"`
}

// Oran: dövüş elapsed süredir sürüyorsa iyileştirmeden düşülecek oran (0 ile 1 arası).
func (a IyilestirmeAzalmasi) Oran(elapsed time.Duration) float64 {
	if a.DakikaBasina <= 0 || elapsed.Minutes() < a.BaslangicDk {
		return 0
	}
	steps := math.Floor(elapsed.Minutes()-a.BaslangicDk) + 1
	return min(1, steps*a.DakikaBasina)
}

// PvPMal: PvP tüccarında bir eşya ve PvP puanı fiyatı.
type PvPMal struct {
	Esya string `yaml:"esya"`
	Puan int64  `yaml:"puan"`
}

// GM: oyun yöneticisi (test) karakterleri. Girişte en üst seviyeye çıkar, bütün binekleri öğrenir, her eşyayı
// sınıf ve seviye sınırı olmadan takabilir, sohbette /gm komutlarını kullanır (game/gm.go).
type GM struct {
	Karakterler []string    `yaml:"karakterler"` // karakter adları (büyük/küçük harf fark etmez)
	TestBotlari TestBotlari `yaml:"test_botlari"`
}

// TestBotlari: GM'in PvP haritasında /bot ile çağırdığı sunucu içi sahte oyuncular (game/testbots.go).
// Veritabanına yazılmazlar; /bot sil, GM'in oyundan çıkması ya da sunucunun yeniden açılması onları kaldırır.
type TestBotlari struct {
	Acik              bool    `yaml:"acik"`                // false: /bot çalışmaz (canlıda kapalı)
	Seviye            int32   `yaml:"seviye"`              // 0 = en üst seviye
	DostHerSiniftan   int     `yaml:"dost_her_siniftan"`   // GM'in ırkından her sınıftan kaç bot
	DusmanHerSiniftan int     `yaml:"dusman_her_siniftan"` // öbür ırktan her sınıftan kaç bot
	EsyaSeviyesi      int32   `yaml:"esya_seviyesi"`       // her yuvaya bu seviyeye kadarki en iyi normal eşya
	Arti              int     `yaml:"arti"`                // yükseltilebilen eşyaların artısı
	Iksir             int     `yaml:"iksir"`               // en büyük can (büyücü ve sağlıkçıda mana) iksirinden kaç tane
	Gorus             float64 `yaml:"gorus"`               // düşmanı bu kadar metreden fark eder
	DirilmeSn         float64 `yaml:"dirilme_sn"`          // ölünce bu kadar saniye sonra kampında dirilir
	DusmanUzaklik     float64 `yaml:"dusman_uzaklik"`      // düşman botlar GM'in bu kadar metre önünde doğar
	Buff              bool    `yaml:"buff"`                // true: botlar SC okur, Şifacı botu dostlarına buff verir
}

// ---------------- siniflar.yaml ----------------

// Stats: Güç, Çeviklik, Zekâ, Dayanıklılık.
type Stats struct {
	Guc  int32 `yaml:"guc"`
	Cev  int32 `yaml:"cev"`
	Zeka int32 `yaml:"zeka"`
	Day  int32 `yaml:"day"`
}

func (s Stats) Add(o Stats) Stats {
	return Stats{s.Guc + o.Guc, s.Cev + o.Cev, s.Zeka + o.Zeka, s.Day + o.Day}
}

func (s Stats) Scale(n int32) Stats {
	return Stats{s.Guc * n, s.Cev * n, s.Zeka * n, s.Day * n}
}

// Get, "guc", "cev", "zeka", "day" adıyla bir özelliği döndürür.
func (s Stats) Get(name string) int32 {
	switch name {
	case "guc":
		return s.Guc
	case "cev":
		return s.Cev
	case "zeka":
		return s.Zeka
	case "day":
		return s.Day
	case StatZekaGuc:
		return max(s.Zeka, s.Guc)
	}
	return 0
}

type ItemCount struct {
	Item  string
	Count int
}

type Class struct {
	Kod            string  `yaml:"kod"`
	Ad             string  `yaml:"ad"`
	Aciklama       string  `yaml:"aciklama"`
	AnaOzellik     string  `yaml:"ana_ozellik"`
	Menzil         float64 `yaml:"menzil"`
	SaldiriAraligi float64 `yaml:"saldiri_araligi"`
	Baslangic      Stats   `yaml:"baslangic"`
	SeviyeBasi     Stats   `yaml:"seviye_basi"`
	HP             int32   `yaml:"hp"`
	HPSeviyeBasi   int32   `yaml:"hp_seviye_basi"`
	// HancerHPSeviyeBasi: hançer (yay dışındaki silah) takılıyken hp_seviye_basi yerine geçer (0 = yok; Çevik 25).
	HancerHPSeviyeBasi int32 `yaml:"hancer_hp_seviye_basi"`
	MP                 int32 `yaml:"mp"`
	MPSeviyeBasi       int32 `yaml:"mp_seviye_basi"`
	// ZirhCarpani: eşyadan ve Dayanıklılık'tan gelen zırhın sınıf çarpanı (0 = 1; Çevik 1.10). Buff'ın düz
	// Defans'ı buna girmez.
	ZirhCarpani float64 `yaml:"zirh_carpani"`
	// ZirhBuyuDirenci: zırhın (buff dahil) bu oranı alev, buz ve yıldırım direncine eklenir (0 = yok; Savaşçı 0.10).
	ZirhBuyuDirenci float64 `yaml:"zirh_buyu_direnci"`
	// GucSilahiMenzil: sınıfın ana statı Güç değilken Güç şartlı silah takılıysa normal vuruşun menzili
	// (Atak Sağlıkçısı: Güç topuzuyla yakın dövüş, 2,5 m). 0: hep menzil.
	GucSilahiMenzil   float64  `yaml:"guc_silahi_menzil"`
	BaslangicEsyalari []string `yaml:"baslangic_esyalari"`

	Class      pb.CharacterClass `yaml:"-"`
	StartItems []ItemCount       `yaml:"-"`
}

type classesFile struct {
	SerbestPuan    int32   `yaml:"serbest_puan_seviye_basi"`
	HPDayaniklilik int32   `yaml:"hp_dayaniklilik_basina"`
	MPZeka         int32   `yaml:"mp_zeka_basina"`
	Siniflar       []Class `yaml:"siniflar"`
}

// ---------------- yetenekler.yaml ----------------

type Skill struct {
	Kod      string  `yaml:"kod"`
	Ad       string  `yaml:"ad"`
	Sinif    string  `yaml:"sinif"`
	Seviye   int32   `yaml:"seviye"`
	MP       int32   `yaml:"mp"`
	Bekleme  float64 `yaml:"bekleme"`
	Menzil   float64 `yaml:"menzil"`
	Tur      string  `yaml:"tur"`
	Alan     string  `yaml:"alan"`
	Yaricap  float64 `yaml:"yaricap"`
	Carpan   float64 `yaml:"carpan"`
	EkKritik float64 `yaml:"ek_kritik"`
	Element  string  `yaml:"element"` // alev, buz, yildirim: büyü hasarı (kurgu 3.4); boşsa fiziksel
	Aciklama string  `yaml:"aciklama"`
	// PvpCarpan: hedef öbür ırktan bir oyuncuysa carpan yerine bu kullanılır (0 = carpan). PvP hasar çarpanı
	// (genel.yaml → pvp.hasar_carpani) bunun üstüne ayrıca uygulanır.
	PvpCarpan float64 `yaml:"pvp_carpan"`

	// Kurgu 4.1 skill genişletmesi:
	Etkiler []SkillEffect `yaml:"etkiler"` // hedefe ya da kendine uygulanan süreli etkiler
	// Hareket: atil (hedefe atılır), arkasina (hedefin arkasına geçer), ileri, geri (baktığı yöne göre). Mesafe metre.
	Hareket string  `yaml:"hareket"`
	Mesafe  float64 `yaml:"mesafe"`
	Temizle bool    `yaml:"temizle"` // hedefteki (ya da kendindeki) kontrol etkilerini kaldırır
	// Hedefin canı esik oranının altındaysa çarpan yerine dusuk_can_carpan kullanılır (Ölüm Darbesi).
	DusukCanEsik   float64 `yaml:"dusuk_can_esik"`
	DusukCanCarpan float64 `yaml:"dusuk_can_carpan"`
	// Diriltme: son diriltme_suresi saniyede ölen dostu canının diriltme_can oranıyla diriltir.
	DiriltmeSuresi float64 `yaml:"diriltme_suresi"`
	DiriltmeCan    float64 `yaml:"diriltme_can"`
	// Alan iyileştirmesi (Kutsal Alan): yaricap içindeki dostlar sure boyunca her tekrar saniyede iyileşir.
	Sure   float64 `yaml:"sure"`
	Tekrar float64 `yaml:"tekrar"`
	// İkon (Yavuz isteği 17.12.2026): ikon_tipi rengi ve çerçeveyi, ikon ortadaki game-icons.net sembolünü seçer.
	IkonTipi string `yaml:"ikon_tipi"`
	Ikon     string `yaml:"ikon"`
	// Oyun tarzları (kurgu 4.1, Yavuz isteği 18.12.2026):
	// ZekaSarti: karakterin kendi Zekâ'sı (eşya ve buff hariç) seviye × genel.yaml → sifa.zeka_sarti_seviye_carpani
	// kadar olmalı (Kutsama, Koruma Duası, Toplu Şifa, Kutsal Alan).
	ZekaSarti bool `yaml:"zeka_sarti"`
	// SilahStat: yalnız stat şartı bu stat olan silah takılıyken çalışır (guc: Güç topuzu; Kutsal Darbe, Arındıran Vuruş).
	SilahStat string `yaml:"silah_stat"`
	// BuffBozma: hedef oyuncunun can ve defans veren bütün buff'larını (SC ve Şifacı) genel.yaml →
	// buff.bozma_sure_sn kadar etkisiz bırakır; o sürede kalan süreleri durur (Büyü Bozma).
	BuffBozma bool `yaml:"buff_bozma"`
	// Anim: istemcinin oynattığı skill klibi (client-godot/Animasyonlar/<sinif>_<irk>.glb, "skill" kütüphanesi;
	// tools/meshy/mixamo_klip.py). Boşsa sınıfın olağan saldırı animasyonu. Yalnız görsel, hiçbir değeri değiştirmez.
	Anim string `yaml:"anim"`
	// SilahTuru: yalnız bu türde silah takılıyken çalışır: yay (Okçu yolu) ya da hancer (yay dışındaki Çevik silahı).
	// Boşsa her silahla çalışır. Yay skill'inde menzil yazılmazsa genel.yaml → yay.menzil.
	SilahTuru string `yaml:"silah_turu"`
	// OkSayisi > 1: yelpaze atışı (Üçlü Ok, Beşli Ok). Oklar baktığı yönde (hedef seçiliyse ona doğru) yelpaze_aci
	// derecelik yelpazeye eşit aralıkla dağılır; her ok ayrı ışındır, menzil içinde değdiği ilk düşmana carpan ile
	// ayrı vurur (kritik ve PvP çarpanı her oka ayrı). ok_sayisi × carpan, sınıfın tek oklu yay skill'lerinin en
	// büyük çarpanını (Nişancı Atışı) geçemez (yüklemede denetlenir).
	OkSayisi   int32   `yaml:"ok_sayisi"`
	YelpazeAci float64 `yaml:"yelpaze_aci"`
	// Ana: sınıfın (ya da silah yolunun) saniyede bir basılan ana skill'i (Yavuz isteği 20.12.2026, Knight Online
	// gibi). Başka bir skill kullanmak ana skill'den bir vuruş kaybettirir; o kayıp telafiyle geri verilir
	// (genel.yaml → dovus.telafi_suresi). Bir sınıfta silah yolu başına en çok bir ana skill olur.
	Ana bool `yaml:"ana"`
	// ZirhPayi: fiziksel vuruşta zırhın düşen payının katı (0 = 1, tam). Ana skill'de bekleme oranı (yeni/eski).
	ZirhPayi float64 `yaml:"zirh_payi"`
	// MPYuzde: her basışta azami MP'nin bu yüzdesi düşer (küsurat birikir); Yavuz 20.12.2026, KO oranları: dolu
	// havuz Savaşçı'da 8 sn, Büyücü/Sağlıkçı'da 10 sn, Okçu'da 20 sn ana skill'e, Hançer'de 20 skill'e yeter.
	// mp yine basabilmek için gereken en az MP'dir.
	MPYuzde float64 `yaml:"mp_yuzde"`

	Class pb.CharacterClass `yaml:"-"`
	// Duel: sinif "duello": Düello Sezonu'nun ortak skill'i (Class CLASS_NONE; yalnız maçta kullanılır, duello.yaml).
	Duel bool `yaml:"-"`
	// GucCentigi: hasar skill'inin ikonundaki güç çentiği (1-3), sınıfın hasar skill'leri arasında (DamageTiers).
	GucCentigi int32 `yaml:"-"`
}

// İkon tipleri (yetenekler.yaml → ikon_tipi).
var IconTypes = []string{"hasar", "iyilestirme", "parti_buff", "dusman_debuff", "kontrol", "savunma", "hareket"}

// DamageTiers: sınıfın hasar skill'lerinin (tur hasar, carpan > 0) güç çentiği eşikleri: en düşük ile en yüksek
// çarpan arası üçe bölünür (ana skill hariç: o hep 1). carpan < lo → 1, lo ≤ carpan < hi → 2, hi ≤ carpan → 3.
func DamageTiers(skills []*Skill) (lo, hi float64) {
	mn, mx := math.Inf(1), math.Inf(-1)
	for _, s := range skills {
		if s.Tur == SkillDamage && s.Carpan > 0 && !s.Ana {
			mn, mx = min(mn, s.Carpan), max(mx, s.Carpan)
		}
	}
	if mn > mx {
		return 0, 0
	}
	return mn + (mx-mn)/3, mn + 2*(mx-mn)/3
}

// DamageTier: çarpanın çentiği (1-3); hasar skill'i değilse 0.
func DamageTier(s *Skill, lo, hi float64) int32 {
	switch {
	case s.Tur != SkillDamage || s.Carpan <= 0:
		return 0
	case s.Ana:
		return 1 // saniyede bir basılan ana skill: vuruş başına en hafif
	case s.Carpan >= hi-1e-9:
		return 3
	case s.Carpan >= lo-1e-9:
		return 2
	}
	return 1
}

// SkillEffect: skill'in bıraktığı süreli etki (kurgu 4.1).
//
//	tur:    sersem, don, kok, kor, susturma (kontrol etkileri), yavas, gorunmez, alinan_hasar, saldiri, zirh, buyu_hasari,
//	        kalkan, mana_kalkani, dayaniklilik, kontrol_bagisikligi, iyilestirme_azaltma
//	sure:   saniye
//	oran:   yüzde olarak etki (0.2 = %20; azaltanlarda eksi yazılır: alinan_hasar -0.2)
//	carpan: kalkan: emilen hasar = saldırı × carpan
//	kime:   hedef (varsayılan) ya da kendi
type SkillEffect struct {
	Tur  string  `yaml:"tur"`
	Sure float64 `yaml:"sure"`
	Oran float64 `yaml:"oran"`
	// PvpOran: hedef başka bir oyuncuysa oran yerine bu (0 = oran). Canavara karşı oran kalır.
	PvpOran float64 `yaml:"pvp_oran"`
	Carpan  float64 `yaml:"carpan"`
	Kime    string  `yaml:"kime"`
}

// Etki türleri.
const (
	FxStun        = "sersem"
	FxFreeze      = "don"
	FxRoot        = "kok"
	FxBlind       = "kor"
	FxSlow        = "yavas"
	FxInvisible   = "gorunmez"
	FxDamageTaken = "alinan_hasar"
	FxAttack      = "saldiri"
	FxArmor       = "zirh"
	FxSpell       = "buyu_hasari"
	FxShield      = "kalkan"
	FxManaShield  = "mana_kalkani"
	FxVitality    = "dayaniklilik"
	FxCCImmune    = "kontrol_bagisikligi"
	FxSilence     = "susturma"            // skill kullanılamaz (Büyü Kesen Vuruş)
	FxHealTaken   = "iyilestirme_azaltma" // alınan iyileştirme oranı (Zehirli Hançer: -0.3)

	// Buff katmanı (Yavuz isteği 17.12.2026; genel.yaml → buff): değerleri genel.yaml'dan gelir.
	FxScAtak       = "sc_atak"       // Atak SC: fiziksel saldırı +%
	FxScCan        = "sc_can"        // Can SC: azami can +sabit
	FxScDefans     = "sc_defans"     // Defans SC: defans (zırh) +sabit
	FxSifaciCan    = "sifaci_can"    // Şifacı'nın Can buff'ı (Can SC ile aynı tip)
	FxSifaciDefans = "sifaci_defans" // Şifacı'nın Defans buff'ı (Defans SC ile aynı tip)
)

var EffectTypes = []string{FxStun, FxFreeze, FxRoot, FxBlind, FxSlow, FxInvisible, FxDamageTaken, FxAttack, FxArmor,
	FxSpell, FxShield, FxManaShield, FxVitality, FxCCImmune, FxSilence, FxHealTaken,
	FxScAtak, FxScCan, FxScDefans, FxSifaciCan, FxSifaciDefans}

// Buff tipleri: aynı tipteki buff'lar üst üste binmez (en yüksek olan kalır, eşitse yenisi süreyi yeniler).
const (
	BuffAtak   = "atak"
	BuffCan    = "can"
	BuffDefans = "defans"
)

// BuffGroup: etkinin buff tipi (atak, can, defans); buff değilse "".
func BuffGroup(fx string) string {
	switch fx {
	case FxScAtak:
		return BuffAtak
	case FxScCan, FxSifaciCan:
		return BuffCan
	case FxScDefans, FxSifaciDefans:
		return BuffDefans
	}
	return ""
}

// IsScrollBuff: etki buff parşömeninden (SC) mi geliyor.
func IsScrollBuff(fx string) bool { return fx == FxScAtak || fx == FxScCan || fx == FxScDefans }

// BuffLockedBy: aynı türden SC ile Şifacı buff'ı birbirini kilitler (Can SC ↔ Kutsama, Defans SC ↔ Koruma Duası):
// fx'in basılmasını engelleyen karşı etki; yoksa "" (Atak SC'nin Şifacı karşılığı yok).
func BuffLockedBy(fx string) string {
	switch fx {
	case FxScCan:
		return FxSifaciCan
	case FxSifaciCan:
		return FxScCan
	case FxScDefans:
		return FxSifaciDefans
	case FxSifaciDefans:
		return FxScDefans
	}
	return ""
}

// BuffKinds: bir tipin etkileri.
func BuffKinds(group string) []string {
	switch group {
	case BuffAtak:
		return []string{FxScAtak}
	case BuffCan:
		return []string{FxScCan, FxSifaciCan}
	case BuffDefans:
		return []string{FxScDefans, FxSifaciDefans}
	}
	return nil
}

// TargetKind: skill kime kullanılır (istemci hedef seçerken bakar): dusman, dost, kendi, olu_dost.
func (s *Skill) TargetKind() string {
	switch s.Tur {
	case SkillDamage, SkillDebuff:
		if s.Alan == AreaGround {
			return "yer"
		}
		return "dusman"
	case SkillRevive:
		return "olu_dost"
	case SkillMove:
		return "kendi"
	}
	if s.Alan == AreaAroundSelf {
		return "kendi"
	}
	for _, e := range s.Etkiler {
		if e.Kime == "kendi" {
			return "kendi"
		}
	}
	return "dost"
}

// IsControl: PvP'de art arda zayıflayan, Demir İrade ve Arındırma'nın kaldırdığı kontrol etkileri (kurgu 4.1).
func IsControl(t string) bool {
	return t == FxStun || t == FxFreeze || t == FxRoot || t == FxBlind || t == FxSilence
}

const (
	SkillDamage = "hasar"
	SkillHeal   = "iyilestirme"
	SkillBuff   = "guclendirme" // kendine ya da dosta
	SkillDebuff = "zayiflatma"  // düşmana, hasarsız
	SkillMove   = "hareket"     // ileri, geri
	SkillRevive = "diriltme"

	AreaSingle       = "tek"
	AreaAroundSelf   = "kendi_cevresi"
	AreaAroundTarget = "hedef_cevresi"
	AreaGround       = "yer" // oyuncunun yere çizdiği daire (Meteor, Alev Yağmuru, Buz Kafesi)
)

// ---------------- canavarlar.yaml ----------------

// LevelRange, YAML'da 25 veya "1-3" olarak yazılır.
type LevelRange struct{ Min, Max int32 }

func (l *LevelRange) UnmarshalYAML(n *yaml.Node) error {
	v := strings.TrimSpace(n.Value)
	if a, b, ok := strings.Cut(v, "-"); ok {
		x, err1 := strconv.Atoi(strings.TrimSpace(a))
		y, err2 := strconv.Atoi(strings.TrimSpace(b))
		if err1 != nil || err2 != nil || x < 1 || y < x {
			return fmt.Errorf("satır %d: seviye %q anlaşılmadı (örnek: 5 veya \"1-3\")", n.Line, v)
		}
		l.Min, l.Max = int32(x), int32(y)
		return nil
	}
	x, err := strconv.Atoi(v)
	if err != nil || x < 1 {
		return fmt.Errorf("satır %d: seviye %q anlaşılmadı (örnek: 5 veya \"1-3\")", n.Line, v)
	}
	l.Min, l.Max = int32(x), int32(x)
	return nil
}

// Drop, canavarın "dusenler" satırı: ya tek bir eşya ya da bir havuzdan rastgele bir eşya.
type Drop struct {
	Esya  string  `yaml:"esya"`
	Havuz string  `yaml:"havuz"`
	Sans  float64 `yaml:"sans"` // yüzde
}

// KesinDrop, bossun her ölüşünde kesin düşen eşya.
type KesinDrop struct {
	Esya string `yaml:"esya"`
	Adet int    `yaml:"adet"`
}

// Secenek, listeden_bir içindeki bir satır: bir eşya ya da bir havuz, ağırlığıyla.
type Secenek struct {
	Esya    string  `yaml:"esya"`
	Havuz   string  `yaml:"havuz"`
	Agirlik float64 `yaml:"agirlik"`
}

// ListedenBir: kurgu belgesi "10.1 Boss drop'u". Seçeneklerden ağırlığa göre kesin bir eşya,
// bonus_sans yüzde şansla bir eşya daha.
type ListedenBir struct {
	Secenekler []Secenek `yaml:"secenekler"`
	BonusSans  float64   `yaml:"bonus_sans"`
}

type Monster struct {
	Kod            string     `yaml:"kod"`
	Ad             string     `yaml:"ad"`
	Seviye         LevelRange `yaml:"seviye"`
	HP             int32      `yaml:"hp"`
	Saldiri        int32      `yaml:"saldiri"`
	Zirh           int32      `yaml:"zirh"`
	XP             int64      `yaml:"xp"`
	Gold           [2]int64   `yaml:"gold"`
	Saldirgan      bool       `yaml:"saldirgan"`
	Gorus          float32    `yaml:"gorus"`
	Hiz            float32    `yaml:"hiz"`
	SaldiriAraligi float64    `yaml:"saldiri_araligi"`
	Menzil         float32    `yaml:"menzil"`
	YenidenDogma   float64    `yaml:"yeniden_dogma"`
	Gorunum        string     `yaml:"gorunum"`
	Renk           string     `yaml:"renk"`
	Boyut          float32    `yaml:"boyut"`
	Boss           bool       `yaml:"boss"`
	Bekci          bool       `yaml:"bekci"` // bölge bekçisi: genel.yaml → bekci dilimlerinde çıkar (13.7)
	// Ortam: yaşadığı zemin (lav.go). "" = sıradan (lavda ve suda doğmaz, oraya dolaşmaz); "lav" = lav kıyısında doğar,
	// lavda durabilir; "su" = su kenarında doğar, suda durabilir (bataklık birikintileri).
	Ortam       string       `yaml:"ortam"`
	KesinNadir  bool         `yaml:"kesin_nadir"`
	Dusenler    []Drop       `yaml:"dusenler"`
	Kesin       []KesinDrop  `yaml:"kesin"`
	ListedenBir *ListedenBir `yaml:"listeden_bir"`

	Saldirilar *SaldiriKitabi `yaml:"-"` // önceden görünen büyük saldırılar (saldirilar.yaml); çoğunda nil
}

// ---------------- havuzlar.yaml ----------------

type HavuzEsya struct {
	Esya    string  `yaml:"esya"`
	Agirlik float64 `yaml:"agirlik"`
}

// Havuz, birden çok canavarın paylaştığı eşya grubu (kurgu belgesi "10.2 Ortak drop havuzları").
type Havuz struct {
	Kod     string      `yaml:"kod"`
	Esyalar []HavuzEsya `yaml:"esyalar"`
}

type poolsFile struct {
	Havuzlar []Havuz `yaml:"havuzlar"`
}

// ---------------- yukseltme.yaml ----------------

// UpgradeTier: eşyanın seviyesine göre kademe (hafif, orta, yüksek) ve her basamağın parşömeni.
type UpgradeTier struct {
	Kod         string   `yaml:"kod"`
	Ad          string   `yaml:"ad"`
	EnAzSeviye  int32    `yaml:"en_az_seviye"`
	Parsomenler []string `yaml:"parsomenler"`
}

// Upgrade: kurgu belgesi "10.4 Eşya yükseltme".
type Upgrade struct {
	EnYuksek        int           `yaml:"en_yuksek"`
	Turler          []string      `yaml:"turler"`
	Basari          []int32       `yaml:"basari"`
	YanmaBaslangici int           `yaml:"yanma_baslangici"`
	Kazanc          []int32       `yaml:"kazanc"`
	UcretOrani      float64       `yaml:"ucret_orani"`
	DuyuruEsigi     int           `yaml:"duyuru_esigi"`
	KorumaTilsimi   string        `yaml:"koruma_tilsimi"` // eşya kodu (kurgu 10.7); boşsa tılsım kullanılmaz
	TilsimGaranti   int           `yaml:"tilsim_garanti"` // tılsımla bu artıya kadar (dahil) kesin başarı
	TilsimEkSans    []int32       `yaml:"tilsim_ek_sans"` // tılsımın her artıda başarı şansına eklediği puan
	Kademeler       []UpgradeTier `yaml:"kademeler"`
}

// Chance, eşyayı target artısına çıkarmanın başarı şansı (yüzde); charm: Koruma Tılsımı takılı.
func (u *Upgrade) Chance(target int, charm bool) int32 {
	if target < u.YanmaBaslangici || (charm && target <= u.TilsimGaranti) {
		return 100
	}
	c := u.Basari[target-1]
	if charm {
		c += u.TilsimEkSans[target-1]
	}
	return min(c, 100)
}

type monstersFile struct {
	SeviyeArtisi float64   `yaml:"seviye_artisi"`
	Canavarlar   []Monster `yaml:"canavarlar"`
}

type Area struct {
	Canavar string  `yaml:"canavar"`
	Harita  string  `yaml:"harita"` // boşsa şehrin haritası; x/z haritanın kendi koordinatıdır
	X       float32 `yaml:"x"`
	Z       float32 `yaml:"z"`
	Yaricap float32 `yaml:"yaricap"`
	Adet    int     `yaml:"adet"`
	// Aralik: aynı bölgedeki canavarların birbirine en az uzaklığı (m); 0 = 7 m. Sıkı paket için 3-4.
	Aralik float32 `yaml:"aralik"`
	// Karisik: aynı bölgede (aynı pakette) doğan başka canavarlar: - { canavar: goblin_okcusu, adet: 1 }
	Karisik []AreaMob `yaml:"karisik"`
}

// AreaMob: karışık bölgedeki ikinci, üçüncü canavar türü.
type AreaMob struct {
	Canavar string `yaml:"canavar"`
	Adet    int    `yaml:"adet"`
}

// Mobs, bölgede doğan bütün canavar türleri ve adetleri (ana tür önce).
func (a *Area) Mobs() []AreaMob {
	return append([]AreaMob{{a.Canavar, a.Adet}}, a.Karisik...)
}

type areasFile struct {
	KovalamaMesafesi float32 `yaml:"kovalama_mesafesi"`
	Bolgeler         []Area  `yaml:"bolgeler"`
}

// ---------------- haritalar.yaml ----------------

// Gecit, haritadaki bir geçit taşı: dokununca gidilebilecek haritaların listesi açılır (game/maps.go).
type Gecit struct {
	X float32 `yaml:"x"`
	Z float32 `yaml:"z"`
}

// Dukkan, bir bölgedeki tüccar NPC'si (haritalar.yaml → tuccar). Şehirdeki ana Tüccar genel.yaml'dadır.
type Dukkan struct {
	Ad     string   `yaml:"ad"`
	X      float32  `yaml:"x"`
	Z      float32  `yaml:"z"`
	Mallar []string `yaml:"mallar"` // sattığı eşya türleri (boşsa dükkândaki her şey)
}

// Sells, bu tüccar eşyayı satıyor mu (eşyanın dukkanda: true olması da gerekir).
func (s *Dukkan) Sells(it *Item) bool {
	if it == nil || !it.Dukkanda {
		return false
	}
	if len(s.Mallar) == 0 {
		return true
	}
	for _, t := range s.Mallar {
		if t == it.Tur {
			return true
		}
	}
	return false
}

// Harita: kurgu belgesi "13. İçerik planı". Sunucu bütün haritaları tek bir dünyada yan yana
// dizer (her biri kendi şeridinde); YAML'daki koordinatlar haritanın kendi koordinatıdır (0..boyut).
type Harita struct {
	Kod      string       `yaml:"kod"`
	ID       int32        `yaml:"id"`
	Ad       string       `yaml:"ad"`
	Seviye   LevelRange   `yaml:"seviye"`
	Giris    [2]float32   `yaml:"giris"`
	Zemin    string       `yaml:"zemin"`
	Agac     string       `yaml:"agac"`
	Kaya     string       `yaml:"kaya"`
	Sis      string       `yaml:"sis"`
	Sik      float32      `yaml:"sik"` // ağaç/kaya sıklığı (1 = normal)
	Lav      bool         `yaml:"lav"` // çukurlarda lav gölleri var (Kül Dağları; lav.go, istemcide zemin gölgelendiricisi)
	Su       bool         `yaml:"su"`  // su birikintileri var (Sisli Bataklık; lav.go, istemcide zemin gölgelendiricisi)
	Gecitler []Gecit      `yaml:"gecitler"`
	Tuccar   *Dukkan      `yaml:"tuccar"` // bölgedeki tüccar (iksir vb.); yoksa nil
	Arazi    Arazi        `yaml:"arazi"`
	PvP      bool         `yaml:"pvp"`       // ırklar arası PvP haritası (kurgu 16.1; genel.yaml → pvp)
	Kamplar  [][2]float32 `yaml:"kamplar"`   // PvP haritasında birinci ve ikinci ırkın kampı (haritanın kendi koordinatı)
	KampSuru Sur          `yaml:"kamp_suru"` // kampların çevresindeki kare surlar (dört yönde kapı); yari 0 = sur yok
	// Model: haritaya konan hazır model (client-godot/Harita/<ad>.glb), haritanın kendi koordinatında; y zemine eklenir.
	Model *struct {
		Ad string  `yaml:"ad"`
		X  float32 `yaml:"x"`
		Z  float32 `yaml:"z"`
		Y  float32 `yaml:"y"`
	} `yaml:"model"`

	// EngelDosyasi: modelin yürünmez kutuları (data/ içinde JSON: [[x, z, yarı en, yarı boy], ...], modelin ortasına göre).
	EngelDosyasi string `yaml:"engel_dosyasi"`

	// Engeller: elle yazılan yürünmez kutular [x, z, yarı en, yarı boy], haritanın kendi koordinatı (ör. dev heykel kaidesi).
	Engeller [][4]float32 `yaml:"engeller"`

	// İşaret yapıları (isaret.go): uzaktan görünen büyük modeller. Kurala uyan ve modeli olanlar IsaretYerleri'ne girer.
	Isaretler     []Isaret     `yaml:"isaretler"`
	IsaretYerleri []IsaretYeri `yaml:"-"`

	TerrainDef *terrain.Def  `yaml:"-"` // arazi tarifi (istemciye de gider)
	lavGrid    []bool        // Lav haritasında 2 m'lik karelerde lav var mı (lav.go)
	suGrid     []bool        // Su haritasında 2 m'lik karelerde su var mı (lav.go)
	Terrain    *terrain.Grid `yaml:"-"`     // yürünebilirlik ızgarası
	Boyut      float32       `yaml:"boyut"` // bu haritanın kenarı (m); 0 = dosyanın başındaki boyut
	OffX       float32       `yaml:"-"`     // dünyadaki başlangıcı (X); Z her zaman 0
	Size       float32       `yaml:"-"`
}

// Contains, dünya koordinatı bu haritanın içinde mi.
func (h *Harita) Contains(x, z float32) bool {
	return x >= h.OffX && x <= h.OffX+h.Size && z >= 0 && z <= h.Size
}

// Camp, PvP haritasında ırkın (1 birinci, 2 ikinci) kampı (dünya koordinatı); kamp yoksa giriş.
func (h *Harita) Camp(faction int32) (float32, float32) {
	if i := int(faction) - 1; i >= 0 && i < len(h.Kamplar) {
		return h.OffX + h.Kamplar[i][0], h.Kamplar[i][1]
	}
	return h.Entry()
}

// Entry, haritanın giriş noktası (dünya koordinatı).
func (h *Harita) Entry() (float32, float32) { return h.OffX + h.Giris[0], h.Giris[1] }

// ---------------- etkinlikler.yaml ----------------

// Event, saatli bir etkinlik: saati gelince davet edilir, kabul eden kendi haritasına ışınlanır.
type Event struct {
	Kod       string   `yaml:"kod"`
	Ad        string   `yaml:"ad"`
	Aciklama  string   `yaml:"aciklama"`
	Harita    string   `yaml:"harita"`
	Saatler   []string `yaml:"saatler"`
	SureDk    int      `yaml:"sure_dk"`
	MinSeviye int32    `yaml:"min_seviye"`
	Acik      *bool    `yaml:"acik"` // yazılmazsa açık
	Tur       string   `yaml:"tur"`  // dalga | hazine | sinir | jungle | kale
	Gunler    []string `yaml:"gunler"`
	Odul      struct {
		Herkes  string       `yaml:"herkes"`
		Sira    []string     `yaml:"sira"`
		Kazanan []string     `yaml:"kazanan"` // jungle: boss'u kesen partinin her üyesine; sinir: kazanan ırkın savaşanlarına
		Dalga   []DalgaOdulu `yaml:"dalga"`   // dalga: bu kadar dalga temizlenince, canavarlara vurmuş herkese
	} `yaml:"odul"`
	DalgaSuresiSn int        `yaml:"dalga_suresi_sn"`
	DogmaYaricap  float32    `yaml:"dogma_yaricap"`
	SeviyeTaban   int32      `yaml:"seviye_taban"` // dalga: katılanların ortalaması bunu aşınca canavarlar aradaki fark kadar seviye alır (0: almaz)
	Dalgalar      [][]string `yaml:"dalgalar"`
	Hazine        struct {
		Adet    int     `yaml:"adet"`
		Yaricap float32 `yaml:"yaricap"`
	} `yaml:"hazine"`
	Sinir  SinirSavasi  `yaml:"sinir"`
	Jungle JungleKurali `yaml:"jungle"`
	Kale   KaleKurali   `yaml:"kale"`

	Map   *Harita               `yaml:"-"`
	Times [][2]int              `yaml:"-"` // [saat, dakika]
	Days  map[time.Weekday]bool `yaml:"-"` // boşsa her gün
	Waves [][]MonsterCount      `yaml:"-"`
}

// DalgaOdulu: Canavar Dalgaları'nda ilk Temiz dalganın tamamı temizlenince verilen kutu.
type DalgaOdulu struct {
	Temiz int    `yaml:"temiz"`
	Kutu  string `yaml:"kutu"`
}

// SinirSavasi: haftalık Sınır Savaşı'nın kuralları (kurgu 16.2; etkinlikler.yaml → tur: sinir).
type SinirSavasi struct {
	Bayraklar        []Bayrak `yaml:"bayraklar"`
	BayrakYaricap    float32  `yaml:"bayrak_yaricap"`     // bayrağı tutmak için bu kadar yakın durulur (m)
	EleGecirmeSn     int      `yaml:"ele_gecirme_sn"`     // bayrağın yanında yalnız bir ırk bu kadar durunca bayrak onun olur
	DakikaPuani      int64    `yaml:"dakika_puani"`       // tutulan her bayrak ırkına dakikada bu kadar puan verir
	KazananXPBonusu  float64  `yaml:"kazanan_xp_bonusu"`  // kazanan ırk bu oranda fazla XP alır
	KazananBonusSaat float64  `yaml:"kazanan_bonus_saat"` // ... bu kadar saat
	AzIrkSavunma     float64  `yaml:"az_irk_savunma"`     // savaşta sayıca az olan ırkın savunma bonusu
	OdulDk           int      `yaml:"odul_dk"`            // kutu için kampın dışında geçirilmesi gereken en az süre (dakika)
	KampYaricap      float32  `yaml:"kamp_yaricap"`       // kendi kampının bu kadar yakınında geçen süre sayılmaz (m)
}

// JungleKurali: Jungle etkinliğinin kuralları (Yavuz kurgusu 17.12.2026; etkinlikler.yaml → tur: jungle).
// Koordinatlar haritanın kendi koordinatıdır. Aşamalar birinci ırkın (kampı güneyde) koridorunu tarif eder;
// ikinci ırkınki arenanın ortasından aynalanır (z' = 2 × arena.z - z).
type JungleKurali struct {
	PartiBoyu       int           `yaml:"parti_boyu"`       // başvuranlar bu kadar kişilik partilere bölünür
	EnFazlaSeviye   int32         `yaml:"en_fazla_seviye"`  // davet ve başvuru için en yüksek seviye (0: sınırsız)
	EnFazlaOda      int           `yaml:"en_fazla_oda"`     // aynı anda açılabilecek oda (0: sınırsız)
	KoridorGenislik float32       `yaml:"koridor_genislik"` // aşamaların geçtiği koridorun genişliği (m)
	Arena           JungleArena   `yaml:"arena"`
	Boss            string        `yaml:"boss"` // canavarlar.yaml kodu
	Asamalar        []JungleAsama `yaml:"asamalar"`

	BossDef *Monster  `yaml:"-"`
	Gates   []float32 `yaml:"-"` // birinci ırkın kapılarının z'si: kamp→1. aşama, ..., 4. aşama→arena
}

// JungleArena: 5. aşama, ırkların karşılaştığı engelsiz yuvarlak alan.
type JungleArena struct {
	X       float32 `yaml:"x"`
	Z       float32 `yaml:"z"`
	Yaricap float32 `yaml:"yaricap"`
}

// JungleAsama: koridordaki bir aşama (birinci ırk için z aralığı) ve yaratıkları.
type JungleAsama struct {
	Ad         string     `yaml:"ad"`
	Z          [2]float32 `yaml:"z"`
	Canavarlar []string   `yaml:"canavarlar"` // "kod xADET"

	Mobs []MonsterCount `yaml:"-"`
}

// Bayrak: Sınır Savaşı haritasındaki bir bayrak (haritanın kendi koordinatı).
type Bayrak struct {
	Ad string  `yaml:"ad"`
	X  float32 `yaml:"x"`
	Z  float32 `yaml:"z"`
}

// MonsterCount: bir dalgadaki canavar türü ve sayısı.
type MonsterCount struct {
	Monster string
	Count   int
}

var weekdays = map[string]time.Weekday{
	"pazartesi": time.Monday, "sali": time.Tuesday, "carsamba": time.Wednesday, "persembe": time.Thursday,
	"cuma": time.Friday, "cumartesi": time.Saturday, "pazar": time.Sunday,
}

type eventsFile struct {
	UyariDk       int     `yaml:"uyari_dk"`
	KabulSuresiSn int     `yaml:"kabul_suresi_sn"`
	Etkinlikler   []Event `yaml:"etkinlikler"`
}

type mapsFile struct {
	Boyut     float32  `yaml:"boyut"`
	Aralik    float32  `yaml:"aralik"`
	Haritalar []Harita `yaml:"haritalar"`
	// İşaret yapılarının çeşitleri (isaret.go); yerleri her haritanın isaretler listesinde.
	IsaretYapilari map[string]IsaretYapi `yaml:"isaret_yapilari"`
}

// ---------------- esyalar.yaml ----------------

type Item struct {
	Kod      string   `yaml:"kod"`
	Ad       string   `yaml:"ad"`
	Tur      string   `yaml:"tur"`
	Siniflar []string `yaml:"siniflar"`
	Seviye   int32    `yaml:"seviye"`
	Saldiri  int32    `yaml:"saldiri"`
	Zirh     int32    `yaml:"zirh"`
	Guc      int32    `yaml:"guc"`
	Cev      int32    `yaml:"cev"`
	Zeka     int32    `yaml:"zeka"`
	Day      int32    `yaml:"day"`
	HP       int32    `yaml:"hp"`
	MP       int32    `yaml:"mp"`
	Fiyat    int64    `yaml:"fiyat"`
	Dukkanda bool     `yaml:"dukkanda"`
	Nadir    bool     `yaml:"nadir"`
	Unique   bool     `yaml:"unique"`
	Yigin    int      `yaml:"yigin"`
	Renk     string   `yaml:"renk"`
	Aciklama string   `yaml:"aciklama"`
	// Kaynak: "boss" ise sadece bosslardan, "kutu" ise sadece kutulardan, "cark" ise sadece Şans Çarkı'ndan,
	// "zindan" ise sadece süreli zindanın ödülünden (zindan.yaml → ganimet) çıkar
	// (doğrulamada denetlenir).
	Kaynak string `yaml:"kaynak"`
	// Model: eşyanın karakterin üstünde görünen 3B modeli. Silahta client-godot/Silahlar/<model>.glb (boşsa sınıfın
	// standart silahı, renk tonuyla boyanır); kask, zırh, eldiven, çizme, yüzük, küpe, kemer ve kolyede
	// client-godot/Giyim/<model>.glb (boşsa görünmez; yerleşim: client-godot/Giyim/OKU.md).
	Model string `yaml:"model"`
	// Takılardan gelen dirençler (kurgu 3.4, 13.3): yüzük alev, küpe buz, kolye yıldırım; kemer Kılıç ve
	// Hançer Savunması (yüzde, fiziksel vuruşta kalan hasarı azaltır).
	AlevDirenci     int32 `yaml:"alev_direnci"`
	BuzDirenci      int32 `yaml:"buz_direnci"`
	YildirimDirenci int32 `yaml:"yildirim_direnci"`
	KilicSavunmasi  int32 `yaml:"kilic_savunmasi"`
	HancerSavunmasi int32 `yaml:"hancer_savunmasi"`
	// Buff: tur "sc" (buff parşömeni) olan eşyanın kullanılınca koyduğu etki (sc_atak, sc_can, sc_defans).
	Buff string `yaml:"buff"`
	// Deger: SC'nin kendi değeri (Düello SC'leri: Can +1000, Defans +100). 0 ise genel.yaml → buff'taki değer.
	Deger float64 `yaml:"deger"`
	// StatSarti: takmak için gereken stat (silah ve zırh parçalarında zorunlu, takıda yok; tek girdi: guc, cev, zeka, day;
	// zırhta ana statın yanına ikinci olarak day yazılabilir: ReqDay).
	// Yüklemede Req'e çevrilir; kontrol tek yerde: MeetsStatReq.
	StatSarti map[string]int32 `yaml:"stat_sarti"`
	Req       StatReq          `yaml:"-"`
	ReqDay    int32            `yaml:"-"` // ana statın yanında istenen Dayanıklılık (üst zırhlar)
	// SilahTuru: yalnız yayda "yay" yazılır (Çevik'in Okçu yolu; menzil ve vuruş aralığı genel.yaml → yay).
	SilahTuru string `yaml:"silah_turu"`
	// Derece: zırh/silah setinin derecesi: gumus, altin (Altın Kakmalı), mithril. Yalnız çanta kutusunun zemin
	// rengini seçer (istemci); oyun kuralına etkisi yok. Unique set parçalarında yazılmaz, setler.yaml'dan gelir.
	Derece string `yaml:"derece"`
	// Bagli: karaktere bağlı; takas edilemez, pazara ve postaya konamaz, Tüccar'a satılamaz.
	Bagli bool `yaml:"bagli"`
	// Ozel: zindan eşyalarının kendine özgü bonusları, yüzde (ozel_bonus.go).
	Ozel OzelBonus `yaml:"ozel"`

	// Binek / Yardimci: tur "sureli" eşya kullanılınca süresi başlayan binek ya da yardımcı ("at 30": 30 gün). Timed'a çevrilir.
	Binek    string       `yaml:"binek"`
	Yardimci string       `yaml:"yardimci"`
	Timed    *TimedReward `yaml:"-"`

	Slot    pb.EquipSlot        `yaml:"-"`
	Classes []pb.CharacterClass `yaml:"-"`
}

// Resist, eşyanın elementteki direnci.
func (it *Item) Resist(e string) int32 {
	switch e {
	case ElemFire:
		return it.AlevDirenci
	case ElemIce:
		return it.BuzDirenci
	case ElemLightning:
		return it.YildirimDirenci
	}
	return 0
}

// IsAccessory: yüzük, küpe, kolye ya da kemer.
func (it *Item) IsAccessory() bool {
	return it.Tur == "yuzuk" || it.Tur == "kupe" || it.Tur == "kolye" || it.Tur == "kemer"
}

// Büyü elementleri (kurgu 3.4). Elementi olan skill büyü hasarı verir; olmayan fiziksel.
const (
	ElemFire      = "alev"
	ElemIce       = "buz"
	ElemLightning = "yildirim"
)

var Elements = []string{ElemFire, ElemIce, ElemLightning}

func (it *Item) Bonus() Stats { return Stats{it.Guc, it.Cev, it.Zeka, it.Day} }

// StatReq: silah ve zırhın stat şartı (stat_sarti). Stat boşsa şart yok (takılar ve giyilmeyen eşyalar).
type StatReq struct {
	Stat  string // guc, cev, zeka, day
	Value int32
}

// StatNames: stat kodlarının oyunda görünen adları.
var StatNames = map[string]string{"guc": "Güç", "cev": "Çeviklik", "zeka": "Zekâ", "day": "Dayanıklılık", StatZekaGuc: "Zekâ ya da Güç"}

// StatZekaGuc: yalnız zırh şartında; Zekâ ile Güç'ten yüksek olanı sayılır (Sağlıkçı'nın Şifa ve Atak yolları aynı zırhı giyer).
const StatZekaGuc = "zeka_guc"

// MeetsStatReq: karakterin kendi statı (başlangıç + seviye artışı + dağıtılan puan; eşya ve buff/SC sayılmaz) bu
// eşyanın stat şartını karşılıyor mu. Stat şartının tek kontrolü budur: takma, hasar hesabı, test botları ve
// istemciye giden bilgi hep bunu kullanır.
func (it *Item) MeetsStatReq(own Stats) bool {
	return (it.Req.Stat == "" || own.Get(it.Req.Stat) >= it.Req.Value) && own.Day >= it.ReqDay
}

// StatReqText: "115 Güç" ya da "200 Güç ve 100 Dayanıklılık" (şart yoksa boş).
func (it *Item) StatReqText() string {
	if it.Req.Stat == "" || it.Req.Value <= 0 {
		return ""
	}
	s := fmt.Sprintf("%d %s", it.Req.Value, StatNames[it.Req.Stat])
	if it.ReqDay > 0 {
		s += fmt.Sprintf(" ve %d %s", it.ReqDay, StatNames["day"])
	}
	return s
}

// IsWeapon: silah mı.
func (it *Item) IsWeapon() bool { return it.Tur == "silah" }

// NeedsStat: stat şartı olan eşya türü mü (silah ve zırh parçaları). Hiçbir eşyada seviye şartı yok (Yavuz 26.12.2026).
func (it *Item) NeedsStat() bool {
	return it.IsWeapon() || it.Tur == "zirh" || it.Tur == "kask" || it.Tur == "eldiven" || it.Tur == "cizme"
}

func (it *Item) IsPotion() bool { return it.Tur == "iksir" }

// IsScroll, yükseltme parşömeni mi.
func (it *Item) IsScroll() bool { return it.Tur == "parsomen" }

// LevelBound, seviye farkı kuralına (10.3) giren eşya mı: nadir, unique veya parşömen.
func (it *Item) LevelBound() bool { return it.Nadir || it.Unique || it.IsScroll() }

func (it *Item) IsBox() bool { return it.Tur == "kutu" }

// IsBuffScroll: buff parşömeni (SC): kullanılınca genel.yaml → buff süresince buff verir.
func (it *Item) IsBuffScroll() bool { return it.Tur == "sc" }

// AllowedFor, sınıf bu eşyayı kullanabilir mi.
func (it *Item) AllowedFor(c pb.CharacterClass) bool {
	if len(it.Classes) == 0 {
		return true
	}
	for _, x := range it.Classes {
		if x == c {
			return true
		}
	}
	return false
}

type Boss struct {
	Canavar       string  `yaml:"canavar"`
	Harita        string  `yaml:"harita"`  // boşsa şehrin haritası
	Gunde         int     `yaml:"gunde"`   // her gün kaç kez (haftada yazılırsa boş kalır)
	Haftada       int     `yaml:"haftada"` // haftada kaç kez, ayrı günlerde (gunde yerine)
	X             float32 `yaml:"x"`
	Z             float32 `yaml:"z"`
	KalmaSuresiDk float64 `yaml:"kalma_suresi_dk"`
}

// BossOfke: dünya bossu dövüş baslangic_dk'yı geçince öfkelenir: saldırısı hemen dakika_basina oranında artar, sonra
// her tam dakikada bir o kadar daha. baslangic_dk 0 = kapalı.
type BossOfke struct {
	BaslangicDk  float64 `yaml:"baslangic_dk"`
	DakikaBasina float64 `yaml:"dakika_basina"`
}

// Carpan: dövüş elapsed süredir sürüyorsa bossun saldırı çarpanı.
func (o BossOfke) Carpan(elapsed time.Duration) float64 {
	if o.BaslangicDk <= 0 || elapsed.Minutes() < o.BaslangicDk {
		return 1
	}
	return 1 + o.DakikaBasina*(math.Floor(elapsed.Minutes()-o.BaslangicDk)+1)
}

type bossesFile struct {
	Ofke        BossOfke `yaml:"ofke"`
	SaatAraligi [2]int   `yaml:"saat_araligi"`
	EnAzAraDk   int      `yaml:"en_az_ara_dk"`
	Bosslar     []Boss   `yaml:"bosslar"`
}

// ---------------- kutular.yaml ----------------

type BoxRoll struct {
	Esya    string   `yaml:"esya"`    // "kod" veya "kod xADET"
	Esyalar []string `yaml:"esyalar"` // esya yerine liste: zar tutarsa eşit şansla yalnız biri çıkar
	Sans    float64  `yaml:"sans"`    // yüzde

	Items []ItemCount `yaml:"-"` // esya yazıldıysa tek eşya
}

// CanavarGold: verilen seviyedeki normal canavarın yaklaşık Gold'u (canavarlar.yaml: XP formülünün %65'i).
func CanavarGold(level int32) float64 {
	l := float64(level)
	return 0.65 * (20 + 8*l + 0.9*l*l)
}

type Box struct {
	Esya string   `yaml:"esya"`
	Gold [2]int64 `yaml:"gold"`
	// SeviyeGold: gold'a ek olarak, açanın seviyesindeki normal canavarın Gold'unun (CanavarGold) bu kadar katı
	// [en az, en çok]. Kutunun değeri böylece oyuncuyla büyür.
	SeviyeGold [2]float64   `yaml:"seviye_gold"`
	Icerik     []BoxRoll    `yaml:"icerik"`
	Rastgele   *BoxRastgele `yaml:"rastgele"` // varsa ayrıca eşya listesinden kesin 1 eşya (Jungle taşları)
}

// BoxRastgele: kutudan (taştan) esyalar.yaml'daki belli türlerden kesin bir eşya çıkar. Eşyanın şansı
// seviyesi her "yarilanma" kadar artınca yarıya iner (yüksek seviye en düşük olasılık); nadir ve unique
// eşyaların şansı ayrıca çarpanla küçülür. "kaynak: boss" eşyalar (sadece bosstan) hiç çıkmaz.
type BoxRastgele struct {
	Turler    []string `yaml:"turler"`    // silah, yuzuk, kupe, kolye, kemer...
	Yarilanma float64  `yaml:"yarilanma"` // seviye
	Nadir     float64  `yaml:"nadir"`     // nadir eşyaların şans çarpanı
	Unique    float64  `yaml:"unique"`    // unique eşyaların şans çarpanı

	Items   []*Item   `yaml:"-"`
	Weights []float64 `yaml:"-"`
	Total   float64   `yaml:"-"`
}

// Chance, eşyanın bu kutudan çıkma olasılığı (0..1); kutuda yoksa 0.
func (r *BoxRastgele) Chance(kod string) float64 {
	for i, it := range r.Items {
		if it.Kod == kod {
			return r.Weights[i] / r.Total
		}
	}
	return 0
}

type boxesFile struct {
	Kutular []Box `yaml:"kutular"`
}

// ---------------- gorevler.yaml ----------------

type Reward struct {
	Gold    int64    `yaml:"gold"`
	XP      int64    `yaml:"xp"`
	Esyalar []string `yaml:"esyalar"`

	Items []ItemCount `yaml:"-"`
}

type LoginDay struct {
	Gun  int   `yaml:"gun"`
	Gold int64 `yaml:"gold"`
	// SeviyeGold: gold'a ek olarak, oyuncunun seviyesindeki normal canavarın Gold'unun (CanavarGold) bu kadar katı.
	SeviyeGold float64  `yaml:"seviye_gold"`
	Esyalar    []string `yaml:"esyalar"`
	// Süreli binek ve yardımcı: "kod GÜN" (ör. "at 7"). Alınınca o kadar gün kullanılır (binekler.yaml).
	Binek    string `yaml:"binek"`
	Yardimci string `yaml:"yardimci"`

	Items []ItemCount   `yaml:"-"`
	Timed []TimedReward `yaml:"-"`
}

// GoldFor: ödülün verilen seviyedeki oyuncuya Gold'u.
func (l LoginDay) GoldFor(level int32) int64 {
	return l.Gold + int64(math.Round(l.SeviyeGold*CanavarGold(level)))
}

type Quest struct {
	Kod     string     `yaml:"kod"`
	Ad      string     `yaml:"ad"`
	Canavar string     `yaml:"canavar"`
	Adet    int32      `yaml:"adet"`
	Seviye  LevelRange `yaml:"seviye"`
	Odul    Reward     `yaml:"odul"`
}

// DailyBonus: günün bütün görevleri teslim edilince, son görevle birlikte verilen eşyalar.
type DailyBonus struct {
	Seviye  LevelRange `yaml:"seviye"`
	Esyalar []string   `yaml:"esyalar"`

	Items []ItemCount `yaml:"-"`
}

// DailyBonusFor: verilen seviyenin günlük görev bitirme ödülü (yoksa nil).
func (d *Data) DailyBonusFor(level int32) []ItemCount {
	for _, b := range d.DailyBonuses {
		if level >= b.Seviye.Min && level <= b.Seviye.Max {
			return b.Items
		}
	}
	return nil
}

type questsFile struct {
	SifirlamaSaati    int             `yaml:"sifirlama_saati"`
	GirisOdulu        []LoginDay      `yaml:"giris_odulu"`
	GunlukGorevSayisi int             `yaml:"gunluk_gorev_sayisi"`
	GunlukBitis       []DailyBonus    `yaml:"gunluk_bitis"`
	Gorevler          []Quest         `yaml:"gorevler"`
	HaritaGorevleri   []MapQuestChain `yaml:"harita_gorevleri"` // harita_gorev.go
}

type itemsFile struct {
	Esyalar []Item `yaml:"esyalar"`
}

type levelsFile struct {
	GerekenXP []int64 `yaml:"gereken_xp"`
}

// ---------------- Hepsi ----------------

type Data struct {
	dir   string // veri klasörü (arazi/ yükseklik haritaları buradan okunur)
	Genel Genel

	// Oyunu durdurmayan uyarılar (ör. modeli olmadığı ya da kurala uymadığı için atlanan işaret yapısı).
	Uyarilar       []string
	IsaretYapilari map[string]IsaretYapi

	SerbestPuan    int32
	HPDayaniklilik int32
	MPZeka         int32
	Classes        map[pb.CharacterClass]*Class

	Skills        map[string]*Skill
	SkillOrder    []*Skill
	SkillsByClass map[pb.CharacterClass][]*Skill

	SeviyeArtisi float64
	Monsters     map[string]*Monster
	MonsterOrder []*Monster

	KovalamaMesafesi float32
	Areas            []Area

	Maps      []*Harita
	MapsByKod map[string]*Harita
	MapsByID  map[int32]*Harita

	BossHours  [2]int // [başlangıç, bitiş) saat
	BossMinGap int    // dakika
	BossOfke   BossOfke
	Bosses     []Boss

	Items     map[string]*Item
	ItemOrder []*Item

	Events      []*Event
	EventWarn   int // başlamadan kaç dakika önce uyarılır
	EventAccept int // davetin açık kaldığı saniye

	Pools   map[string]*Havuz
	Upgrade Upgrade
	Merge   Merge               // birlestirme.yaml (birlestirme.go)
	Sets    []*ItemSet          // setler.yaml: her sınıfın setleri
	SetOf   map[string]*ItemSet // eşya kodu → seti

	Boxes map[string]*Box

	ResetHour    int
	LoginDays    []LoginDay
	DailyQuests  int
	DailyBonuses []DailyBonus // günün bütün görevleri teslim edilince (DailyBonusFor)
	Quests       map[string]*Quest
	QuestOrder   []*Quest

	// Haritaların tek seferlik görev zincirleri (harita_gorev.go).
	MapQuestChains []*MapQuestChain
	MapQuests      map[string]*MapQuest

	Story *Story // hikaye.yaml (hikaye.go)

	Basarimlar []Basarim // basarimlar.yaml (basarim.go)
	Hareketler []Hareket
	Mevsimler  []Mevsim // mevsim.yaml

	Binek   MountData // binekler.yaml (binek.go)
	Duel    *Duel     // duello.yaml (duello.go)
	Zindan  *Zindan   // zindan.yaml (zindan.go)
	Kule    *Kule     // kule.yaml (kule.go); kapalıysa nil
	Hazine  *Hazine   // hazine.yaml (hazine.go); kapalıysa nil
	Hedef   *Hedefler // hedefler.yaml (hedef.go)
	Wheel   *Wheel    // cark.yaml: Şans Çarkı (cark.go)
	Shop    *Shop     // magaza.yaml: gerçek parayla satılan paketler (magaza.go)
	Costume Costumes  // kostumler.yaml: süreli kostüm seti (kostum.go)
	Klan    Clan      // klanlar.yaml (klan.go)

	// XPForLevel[L] = L. seviyeyi bitirmek için gereken XP (L = 1..MaxLevel-1).
	XPForLevel []int64
	MaxLevel   int32
}

var classCodes = map[string]pb.CharacterClass{
	"savasci":  pb.CharacterClass_CLASS_WARRIOR,
	"cevik":    pb.CharacterClass_CLASS_ROGUE,
	"buyucu":   pb.CharacterClass_CLASS_MAGE,
	"saglikci": pb.CharacterClass_CLASS_PRIEST,
}

var slotByType = map[string]pb.EquipSlot{
	"silah":   pb.EquipSlot_EQUIP_WEAPON,
	"zirh":    pb.EquipSlot_EQUIP_ARMOR,
	"kask":    pb.EquipSlot_EQUIP_HELMET,
	"eldiven": pb.EquipSlot_EQUIP_GLOVES,
	"cizme":   pb.EquipSlot_EQUIP_BOOTS,
	"yuzuk":   pb.EquipSlot_EQUIP_RING1, // iki yuva: RING1 ve RING2
	"kupe":    pb.EquipSlot_EQUIP_EARRING1,
	"kemer":   pb.EquipSlot_EQUIP_BELT,
	"kolye":   pb.EquipSlot_EQUIP_NECKLACE,
}

// EquipSlotCount, ekipman dizisinin boyu (pb.EquipSlot'un en büyük değeri + 1).
const EquipSlotCount = int(pb.EquipSlot_EQUIP_NECKLACE) + 1

// SlotsFor, eşya türünün takılabileceği yuvalar (yüzük ve küpe iki yuvaya takılır).
func SlotsFor(s pb.EquipSlot) []pb.EquipSlot {
	switch s {
	case pb.EquipSlot_EQUIP_RING1:
		return []pb.EquipSlot{pb.EquipSlot_EQUIP_RING1, pb.EquipSlot_EQUIP_RING2}
	case pb.EquipSlot_EQUIP_EARRING1:
		return []pb.EquipSlot{pb.EquipSlot_EQUIP_EARRING1, pb.EquipSlot_EQUIP_EARRING2}
	case pb.EquipSlot_EQUIP_NONE:
		return nil
	}
	return []pb.EquipSlot{s}
}

// ItemTypes, geçerli eşya türleri.
var ItemTypes = []string{"iksir", "silah", "zirh", "kask", "eldiven", "cizme", "yuzuk", "kupe", "kemer", "kolye", "parsomen", "kutu", "sc", "diger", "kostum", "sureli"}

func readYAML(dir, name string, out any) error {
	path := filepath.Join(dir, name)
	b, err := os.ReadFile(path)
	if err != nil {
		return fmt.Errorf("%s okunamadı: %w", name, err)
	}
	b = bytes.TrimPrefix(b, []byte("\xef\xbb\xbf")) // Not Defteri'nin eklediği BOM
	dec := yaml.NewDecoder(bytes.NewReader(b))
	dec.KnownFields(true) // yanlış yazılmış anahtarları yakala
	if err := dec.Decode(out); err != nil {
		return fmt.Errorf("%s: %s", name, turkishYAMLError(err))
	}
	return nil
}

func turkishYAMLError(err error) string {
	s := err.Error()
	s = strings.TrimPrefix(s, "yaml: ")
	s = strings.ReplaceAll(s, "unmarshal errors:\n", "")
	s = strings.ReplaceAll(s, "line ", "satır ")
	s = strings.ReplaceAll(s, "field ", "anahtar ")
	s = strings.ReplaceAll(s, " not found in type", " tanınmıyor (yanlış yazılmış olabilir), tür:")
	s = strings.ReplaceAll(s, "cannot unmarshal", "okunamadı:")
	s = strings.ReplaceAll(s, "found character that cannot start any token", "satır başında Tab olabilir; boşluk kullan")
	return s
}

// Load, dir klasöründeki bütün veri dosyalarını okur ve doğrular. Hataların hepsini birden döndürür.
func Load(dir string) (*Data, error) {
	d := &Data{
		Classes:       map[pb.CharacterClass]*Class{},
		Skills:        map[string]*Skill{},
		SkillsByClass: map[pb.CharacterClass][]*Skill{},
		Monsters:      map[string]*Monster{},
		Items:         map[string]*Item{},
		Pools:         map[string]*Havuz{},
		Boxes:         map[string]*Box{},
		Quests:        map[string]*Quest{},
		dir:           dir,
	}
	var boxf boxesFile
	var qf questsFile
	var stf storyFile
	var cf classesFile
	var mf monstersFile
	var af areasFile
	var itf itemsFile
	var lf levelsFile
	var bf bossesFile
	var pf poolsFile
	var hf mapsFile
	var ef eventsFile
	var bsf basarimFile
	var mvf mevsimFile
	var sf struct {
		Yetenekler []Skill `yaml:"yetenekler"`
	}
	var errs []error
	for _, f := range []struct {
		name string
		out  any
	}{
		{"genel.yaml", &d.Genel}, {"siniflar.yaml", &cf}, {"yetenekler.yaml", &sf},
		{"canavarlar.yaml", &mf}, {"bolgeler.yaml", &af}, {"esyalar.yaml", &itf}, {"seviyeler.yaml", &lf},
		{"bosslar.yaml", &bf}, {"havuzlar.yaml", &pf}, {"yukseltme.yaml", &d.Upgrade},
		{"haritalar.yaml", &hf}, {"kutular.yaml", &boxf}, {"gorevler.yaml", &qf}, {"hikaye.yaml", &stf}, {"etkinlikler.yaml", &ef},
		{"basarimlar.yaml", &bsf}, {"mevsim.yaml", &mvf},
	} {
		if err := readYAML(dir, f.name, f.out); err != nil {
			errs = append(errs, err)
		}
	}
	if len(errs) > 0 {
		return nil, errors.Join(errs...)
	}
	bad := func(format string, a ...any) { errs = append(errs, fmt.Errorf(format, a...)) }

	// Eşyalar
	adlar := map[string]string{} // görünen ad → kod
	for i := range itf.Esyalar {
		it := &itf.Esyalar[i]
		if it.Kod == "" || it.Ad == "" {
			bad("esyalar.yaml: %d. eşyanın kod veya ad alanı boş", i+1)
			continue
		}
		if d.Items[it.Kod] != nil {
			bad("esyalar.yaml: %q kodu iki kez yazılmış", it.Kod)
			continue
		}
		valid := false
		for _, t := range ItemTypes {
			valid = valid || t == it.Tur
		}
		if !valid {
			bad("esyalar.yaml: %s: tur %q tanınmıyor (olabilecekler: %s)", it.Kod, it.Tur, strings.Join(ItemTypes, ", "))
		}
		it.Slot = slotByType[it.Tur]
		for _, c := range it.Siniflar {
			pc, ok := classCodes[c]
			if !ok {
				bad("esyalar.yaml: %s: sınıf %q tanınmıyor (savasci, cevik, buyucu, saglikci)", it.Kod, c)
			}
			it.Classes = append(it.Classes, pc)
		}
		if it.Seviye < 1 {
			it.Seviye = 1
		}
		if it.Yigin < 1 {
			it.Yigin = 1
		}
		if it.Fiyat < 0 {
			bad("esyalar.yaml: %s: fiyat eksi olamaz", it.Kod)
		}
		if it.IsBuffScroll() != (it.Buff != "") {
			bad("esyalar.yaml: %s: buff alanı yalnız tur sc olan eşyada (ve orada mutlaka) yazılır", it.Kod)
		} else if it.IsBuffScroll() && it.Buff != FxScAtak && it.Buff != FxScCan && it.Buff != FxScDefans {
			bad("esyalar.yaml: %s: buff %q olamaz (sc_atak, sc_can, sc_defans)", it.Kod, it.Buff)
		}
		if res := it.AlevDirenci | it.BuzDirenci | it.YildirimDirenci | it.KilicSavunmasi | it.HancerSavunmasi; res != 0 && !it.IsAccessory() {
			bad("esyalar.yaml: %s: direnç ve savunma yalnız takılarda olur (yüzük, küpe, kolye, kemer)", it.Kod)
		}
		if it.AlevDirenci < 0 || it.BuzDirenci < 0 || it.YildirimDirenci < 0 || it.KilicSavunmasi < 0 || it.HancerSavunmasi < 0 ||
			it.KilicSavunmasi > 90 || it.HancerSavunmasi > 90 {
			bad("esyalar.yaml: %s: direnç eksi olamaz, savunma 0 ile 90 arasında olmalı (yüzde)", it.Kod)
		}
		if it.IsPotion() && it.HP <= 0 && it.MP <= 0 {
			bad("esyalar.yaml: %s: iksirin hp veya mp değeri olmalı", it.Kod)
		}
		_, dayVar := it.StatSarti["day"]
		ikili := !it.IsWeapon() && len(it.StatSarti) == 2 && dayVar // zırhta ana stat + Dayanıklılık
		switch {
		case it.NeedsStat() && len(it.StatSarti) != 1 && !ikili:
			bad("esyalar.yaml: %s: silah ve zırhta tam bir stat_sarti girdisi olmalı (ör. stat_sarti: { guc: 80 })", it.Kod)
		case !it.NeedsStat() && len(it.StatSarti) > 0:
			bad("esyalar.yaml: %s: stat_sarti yalnız silah ve zırhlarda yazılır", it.Kod)
		}
		for st, v := range it.StatSarti {
			if StatNames[st] == "" {
				bad("esyalar.yaml: %s: stat_sarti anahtarı %q tanınmıyor (guc, cev, zeka, day)", it.Kod, st)
			} else if st == StatZekaGuc && it.IsWeapon() {
				bad("esyalar.yaml: %s: stat_sarti %s yalnız zırhta yazılır", it.Kod, st)
			} else if v < 0 {
				bad("esyalar.yaml: %s: stat_sarti eksi olamaz", it.Kod)
			}
			if ikili && st == "day" {
				it.ReqDay = v
				continue
			}
			it.Req = StatReq{Stat: st, Value: v}
		}
		if it.SilahTuru != "" && (it.SilahTuru != WeaponBow || !it.IsWeapon() || it.Req.Stat != "cev") {
			bad("esyalar.yaml: %s: silah_turu yalnız yayda yazılır (silah_turu: yay, Çeviklik şartlı)", it.Kod)
		}
		switch it.Derece {
		case "", "gumus", "altin", "mithril":
		default:
			bad("esyalar.yaml: %s: derece %q tanınmıyor (gumus, altin, mithril)", it.Kod, it.Derece)
		}
		// Yavuz kuralı 26.12.2026: aynı adla iki ayrı eşya (ör. farklı şartlı iki "Crypt Bow") olmaz.
		if ad := strings.ToLower(strings.Join(strings.Fields(it.Ad), " ")); adlar[ad] != "" {
			bad("esyalar.yaml: %s: adı (%s) %s ile aynı", it.Kod, it.Ad, adlar[ad])
		} else {
			adlar[ad] = it.Kod
		}
		d.Items[it.Kod] = it
		d.ItemOrder = append(d.ItemOrder, it)
	}
	parseItemCount := func(where, s string) (ItemCount, bool) {
		s = strings.TrimSpace(s)
		ic := ItemCount{Item: s, Count: 1}
		if a, b, ok := strings.Cut(s, " x"); ok {
			n, err := strconv.Atoi(strings.TrimSpace(b))
			if err != nil || n < 1 {
				bad("%s: %q anlaşılmadı (örnek: kucuk_can_iksiri x10)", where, s)
				return ic, false
			}
			ic = ItemCount{Item: strings.TrimSpace(a), Count: n}
		}
		if d.Items[ic.Item] == nil {
			bad("%s: %q diye bir eşya yok (esyalar.yaml'daki kodlardan biri olmalı)", where, ic.Item)
			return ic, false
		}
		return ic, true
	}

	// Havuzlar
	for i := range pf.Havuzlar {
		h := &pf.Havuzlar[i]
		if h.Kod == "" || d.Pools[h.Kod] != nil {
			bad("havuzlar.yaml: %d. havuzun kodu boş veya tekrar ediyor (%q)", i+1, h.Kod)
			continue
		}
		if len(h.Esyalar) == 0 {
			bad("havuzlar.yaml: %s: havuzda hiç eşya yok", h.Kod)
		}
		for _, he := range h.Esyalar {
			if d.Items[he.Esya] == nil {
				bad("havuzlar.yaml: %s: eşya %q esyalar.yaml'da yok", h.Kod, he.Esya)
			}
			if he.Agirlik <= 0 {
				bad("havuzlar.yaml: %s: %s ağırlığı 0'dan büyük olmalı", h.Kod, he.Esya)
			}
		}
		d.Pools[h.Kod] = h
	}

	// Yükseltme
	d.validateUpgrade(bad)
	d.validateWeaponMigration(bad)

	// Sınıflar
	d.SerbestPuan, d.HPDayaniklilik, d.MPZeka = cf.SerbestPuan, cf.HPDayaniklilik, cf.MPZeka
	for i := range cf.Siniflar {
		c := &cf.Siniflar[i]
		pc, ok := classCodes[c.Kod]
		if !ok {
			bad("siniflar.yaml: sınıf kodu %q tanınmıyor (savasci, cevik, buyucu, saglikci)", c.Kod)
			continue
		}
		c.Class = pc
		switch c.AnaOzellik {
		case "guc", "cev", "zeka", "day":
		default:
			bad("siniflar.yaml: %s: ana_ozellik %q olamaz (guc, cev, zeka, day)", c.Kod, c.AnaOzellik)
		}
		if c.Menzil <= 0 || c.SaldiriAraligi <= 0.2 {
			bad("siniflar.yaml: %s: menzil 0'dan, saldiri_araligi 0.2'den büyük olmalı", c.Kod)
		}
		if c.HP <= 0 {
			bad("siniflar.yaml: %s: hp 0'dan büyük olmalı", c.Kod)
		}
		if c.HancerHPSeviyeBasi < 0 {
			bad("siniflar.yaml: %s: hancer_hp_seviye_basi eksi olamaz", c.Kod)
		}
		if c.ZirhCarpani < 0 || c.ZirhBuyuDirenci < 0 {
			bad("siniflar.yaml: %s: zirh_carpani ve zirh_buyu_direnci eksi olamaz", c.Kod)
		}
		for _, s := range c.BaslangicEsyalari {
			if ic, ok := parseItemCount("siniflar.yaml: "+c.Kod+": baslangic_esyalari", s); ok {
				c.StartItems = append(c.StartItems, ic)
			}
		}
		d.Classes[pc] = c
	}
	for kod, pc := range classCodes {
		if d.Classes[pc] == nil {
			bad("siniflar.yaml: %q sınıfı eksik", kod)
		}
	}

	// Skill'ler
	for i := range sf.Yetenekler {
		s := &sf.Yetenekler[i]
		if s.Kod == "" || d.Skills[s.Kod] != nil {
			bad("yetenekler.yaml: %d. skill'in kodu boş veya tekrar ediyor (%q)", i+1, s.Kod)
			continue
		}
		pc, ok := classCodes[s.Sinif]
		if s.Sinif == "duello" {
			pc, ok, s.Duel = pb.CharacterClass_CLASS_NONE, true, true
		}
		if !ok {
			bad("yetenekler.yaml: %s: sinif %q tanınmıyor", s.Kod, s.Sinif)
			continue
		}
		s.Class = pc
		switch s.Tur {
		case SkillDamage, SkillHeal:
			if s.Carpan <= 0 {
				bad("yetenekler.yaml: %s: carpan 0'dan büyük olmalı", s.Kod)
			}
		case SkillBuff, SkillDebuff:
			if len(s.Etkiler) == 0 && !s.Temizle && !s.BuffBozma {
				bad("yetenekler.yaml: %s: %s skill'inde en az bir etki olmalı", s.Kod, s.Tur)
			}
		case SkillMove:
			if s.Hareket != "ileri" && s.Hareket != "geri" {
				bad("yetenekler.yaml: %s: hareket skill'inde hareket ileri ya da geri olmalı", s.Kod)
			}
		case SkillRevive:
			if s.DiriltmeSuresi <= 0 || s.DiriltmeCan <= 0 || s.DiriltmeCan > 1 {
				bad("yetenekler.yaml: %s: diriltme_suresi 0'dan büyük, diriltme_can 0 ile 1 arasında olmalı", s.Kod)
			}
		default:
			bad("yetenekler.yaml: %s: tur %q olamaz (hasar, iyilestirme, guclendirme, zayiflatma, hareket, diriltme)", s.Kod, s.Tur)
		}
		for i := range s.Etkiler {
			e := &s.Etkiler[i]
			if BuffGroup(e.Tur) != "" {
				// Şifacı buff'larının süresi genel.yaml → buff.skill_sure_dk'dan gelir; yetenekler.yaml'a yazılmaz.
				if e.Sure != 0 {
					bad("yetenekler.yaml: %s: %s etkisinin süresi genel.yaml → buff'ta, sure yazılmaz", s.Kod, e.Tur)
				}
				e.Sure = d.Genel.Buff.Duration(e.Tur)
			}
			if !slices.Contains(EffectTypes, e.Tur) {
				bad("yetenekler.yaml: %s: etki %q tanınmıyor (%s)", s.Kod, e.Tur, strings.Join(EffectTypes, ", "))
			}
			if e.Sure <= 0 {
				bad("yetenekler.yaml: %s: %s etkisinin süresi 0'dan büyük olmalı", s.Kod, e.Tur)
			}
			if e.Kime != "" && e.Kime != "hedef" && e.Kime != "kendi" {
				bad("yetenekler.yaml: %s: etkinin kime alanı hedef ya da kendi olmalı", s.Kod)
			}
			if e.PvpOran != 0 && (e.Oran == 0 || (e.PvpOran > 0) != (e.Oran > 0)) {
				bad("yetenekler.yaml: %s: %s etkisinin pvp_oran'ı oran ile aynı işaretli olmalı", s.Kod, e.Tur)
			}
		}
		switch s.Hareket {
		case "", "ileri", "geri", "atil", "arkasina":
		default:
			bad("yetenekler.yaml: %s: hareket %q olamaz (atil, arkasina, ileri, geri)", s.Kod, s.Hareket)
		}
		if s.Hareket != "" && s.Hareket != "atil" && s.Hareket != "arkasina" && s.Mesafe <= 0 {
			bad("yetenekler.yaml: %s: hareket skill'inde mesafe 0'dan büyük olmalı", s.Kod)
		}
		if s.Tekrar < 0 || s.Sure < 0 || (s.Tekrar > 0) != (s.Sure > 0) {
			bad("yetenekler.yaml: %s: alan iyileştirmesinde sure ve tekrar birlikte yazılmalı", s.Kod)
		}
		switch s.Alan {
		case AreaSingle:
		case AreaAroundSelf, AreaAroundTarget, AreaGround:
			if s.Yaricap <= 0 {
				bad("yetenekler.yaml: %s: alan skill'inde yaricap 0'dan büyük olmalı", s.Kod)
			}
			if s.Alan == AreaGround && ((s.Tur != SkillDamage && s.Tur != SkillDebuff) || s.Hareket != "") {
				bad("yetenekler.yaml: %s: alan yer yalnız hasar ve zayıflatma skill'inde olur", s.Kod)
			}
		default:
			bad("yetenekler.yaml: %s: alan %q olamaz (tek, kendi_cevresi, hedef_cevresi, yer)", s.Kod, s.Alan)
		}
		if s.Element != "" && (s.Tur != SkillDamage || !slices.Contains(Elements, s.Element)) {
			bad("yetenekler.yaml: %s: element %q olamaz (yalnız hasar skill'inde: alev, buz, yildirim)", s.Kod, s.Element)
		}
		if s.PvpCarpan < 0 || (s.PvpCarpan > 0 && s.Tur != SkillDamage) {
			bad("yetenekler.yaml: %s: pvp_carpan yalnız hasar skill'inde ve 0'dan büyük olur", s.Kod)
		}
		if s.Carpan < 0 || s.Bekleme < 0 || s.MP < 0 {
			bad("yetenekler.yaml: %s: carpan, bekleme ve mp eksi olmamalı", s.Kod)
		}
		if s.SilahStat != "" && StatNames[s.SilahStat] == "" {
			bad("yetenekler.yaml: %s: silah_stat %q tanınmıyor (guc, cev, zeka, day)", s.Kod, s.SilahStat)
		}
		switch s.SilahTuru {
		case "", WeaponBow, WeaponDagger:
		default:
			bad("yetenekler.yaml: %s: silah_turu %q olamaz (yay, hancer)", s.Kod, s.SilahTuru)
		}
		if s.OkSayisi < 0 || s.OkSayisi == 1 || (s.OkSayisi > 1) != (s.YelpazeAci > 0) || s.YelpazeAci >= 180 {
			bad("yetenekler.yaml: %s: ok_sayisi (2 ve üstü) ile yelpaze_aci (0-180 derece) birlikte yazılır", s.Kod)
		}
		if s.OkSayisi > 1 && (s.Tur != SkillDamage || s.SilahTuru != WeaponBow || s.Alan != AreaSingle || s.Hareket != "" || len(s.Etkiler) > 0) {
			bad("yetenekler.yaml: %s: yelpaze atışı yalnız etkisiz, hareketsiz, tek hedefli yay hasar skill'inde olur", s.Kod)
		}
		if s.SilahTuru == WeaponBow && s.Menzil <= 0 {
			s.Menzil = d.Genel.Yay.Menzil
		}
		if s.Hareket == "geri" && s.Tur == SkillDamage && s.Alan != AreaSingle {
			bad("yetenekler.yaml: %s: vurup geri sıçrayan skill tek hedefli olur", s.Kod)
		}
		if s.BuffBozma && (s.Tur != SkillDebuff || s.Alan != AreaSingle) {
			bad("yetenekler.yaml: %s: buff_bozma yalnız tek hedefli zayıflatma skill'inde olur", s.Kod)
		}
		if s.ZirhPayi < 0 || s.ZirhPayi > 1 || (s.Ana && (s.Tur != SkillDamage || s.Alan != AreaSingle || s.Volley() || s.SilahStat != "")) {
			bad("yetenekler.yaml: %s: ana skill tek hedefli hasar skill'i olur; zirh_payi 0-1 arası", s.Kod)
		}
		if s.Ana {
			for _, o := range d.SkillsByClass[pc] {
				if o.Ana && (o.SilahTuru == "" || s.SilahTuru == "" || o.SilahTuru == s.SilahTuru) {
					bad("yetenekler.yaml: %s ile %s aynı silah yolunda iki ana skill", o.Kod, s.Kod)
				}
			}
		}
		if s.Seviye < 1 {
			s.Seviye = 1
		}
		if s.Menzil <= 0 && d.Classes[pc] != nil {
			s.Menzil = d.Classes[pc].Menzil
		}
		if !slices.Contains(IconTypes, s.IkonTipi) {
			bad("yetenekler.yaml: %s: ikon_tipi %q olamaz (%s)", s.Kod, s.IkonTipi, strings.Join(IconTypes, ", "))
		}
		if s.Ikon == "" || strings.Count(s.Ikon, "/") != 1 {
			bad("yetenekler.yaml: %s: ikon game-icons.net'teki yazar/ad olmalı (ör. lorc/broadsword)", s.Kod)
		}
		for _, o := range d.SkillsByClass[pc] {
			if o.Ikon == s.Ikon {
				bad("yetenekler.yaml: %s ile %s aynı sınıfta aynı ikonu (%s) kullanıyor", o.Kod, s.Kod, s.Ikon)
			}
		}
		d.Skills[s.Kod] = s
		d.SkillOrder = append(d.SkillOrder, s)
		d.SkillsByClass[pc] = append(d.SkillsByClass[pc], s)
	}
	for _, list := range d.SkillsByClass {
		lo, hi := DamageTiers(list)
		for _, s := range list {
			s.GucCentigi = DamageTier(s, lo, hi)
		}
		// Yelpaze atışında bütün oklar tek hedefe değse bile toplam, tek oklu en güçlü yay skill'ini geçmez
		// (Yavuz isteği 18.12.2026: Üçlü/Beşli Ok ≤ Nişancı Atışı).
		single, singlePvp := 0.0, 0.0
		for _, s := range list {
			if s.SilahTuru == WeaponBow && s.Tur == SkillDamage && !s.Volley() {
				single, singlePvp = max(single, s.Carpan), max(singlePvp, s.PvpMult())
			}
		}
		for _, s := range list {
			if !s.Volley() {
				continue
			}
			n := float64(s.OkSayisi)
			if n*s.Carpan > single+1e-9 || n*s.PvpMult() > singlePvp+1e-9 {
				bad("yetenekler.yaml: %s: ok_sayisi × carpan (%.2f) tek oklu en güçlü yay skill'inin çarpanını (%.2f) geçemez",
					s.Kod, n*s.Carpan, single)
			}
		}
	}

	// Canavarlar
	d.SeviyeArtisi = mf.SeviyeArtisi
	for i := range mf.Canavarlar {
		m := &mf.Canavarlar[i]
		if m.Kod == "" || d.Monsters[m.Kod] != nil {
			bad("canavarlar.yaml: %d. canavarın kodu boş veya tekrar ediyor (%q)", i+1, m.Kod)
			continue
		}
		if m.HP <= 0 || m.Hiz <= 0 || m.SaldiriAraligi <= 0.2 || m.Menzil <= 0 || m.YenidenDogma <= 0 {
			bad("canavarlar.yaml: %s: hp, hiz, menzil, yeniden_dogma 0'dan; saldiri_araligi 0.2'den büyük olmalı", m.Kod)
		}
		if m.Seviye.Min == 0 {
			bad("canavarlar.yaml: %s: seviye yazılmamış", m.Kod)
		}
		if m.Gold[1] < m.Gold[0] || m.Gold[0] < 0 {
			bad("canavarlar.yaml: %s: gold [en az, en çok] biçiminde olmalı", m.Kod)
		}
		if m.Boyut <= 0 {
			m.Boyut = 1
		}
		hasRare := false
		for _, dr := range m.Dusenler {
			name := dr.Esya
			switch {
			case (dr.Esya == "") == (dr.Havuz == ""):
				bad("canavarlar.yaml: %s: düşenler satırında ya esya ya havuz yazılmalı (ikisi birden değil)", m.Kod)
				continue
			case dr.Havuz != "":
				name = "havuz " + dr.Havuz
				if d.Pools[dr.Havuz] == nil {
					bad("canavarlar.yaml: %s: havuz %q havuzlar.yaml'da yok", m.Kod, dr.Havuz)
					continue
				}
			default:
				it := d.Items[dr.Esya]
				if it == nil {
					bad("canavarlar.yaml: %s: düşen eşya %q esyalar.yaml'da yok", m.Kod, dr.Esya)
					continue
				}
				hasRare = hasRare || it.Nadir
			}
			if dr.Sans <= 0 || dr.Sans > 100 {
				bad("canavarlar.yaml: %s: %s şansı 0 ile 100 arasında olmalı (yüzde)", m.Kod, name)
			}
		}
		if m.Bekci && m.Boss {
			bad("canavarlar.yaml: %s: bir canavar hem boss hem bekci olamaz", m.Kod)
		}
		if m.Ortam != "" && m.Ortam != OrtamLav && m.Ortam != OrtamSu {
			bad("canavarlar.yaml: %s: ortam %q tanınmıyor (boş, lav ya da su olmalı)", m.Kod, m.Ortam)
		}
		if m.KesinNadir && !hasRare {
			bad("canavarlar.yaml: %s: kesin_nadir açık ama düşenlerde nadir eşya yok", m.Kod)
		}
		for _, k := range m.Kesin {
			if d.Items[k.Esya] == nil {
				bad("canavarlar.yaml: %s: kesin eşya %q esyalar.yaml'da yok", m.Kod, k.Esya)
			}
			if k.Adet < 1 {
				bad("canavarlar.yaml: %s: kesin eşya %s için adet en az 1 olmalı", m.Kod, k.Esya)
			}
		}
		if lb := m.ListedenBir; lb != nil {
			if len(lb.Secenekler) == 0 {
				bad("canavarlar.yaml: %s: listeden_bir'de en az bir seçenek olmalı", m.Kod)
			}
			for _, sc := range lb.Secenekler {
				switch {
				case (sc.Esya == "") == (sc.Havuz == ""):
					bad("canavarlar.yaml: %s: listeden_bir seçeneğinde ya esya ya havuz yazılmalı", m.Kod)
				case sc.Esya != "" && d.Items[sc.Esya] == nil:
					bad("canavarlar.yaml: %s: listeden_bir: eşya %q esyalar.yaml'da yok", m.Kod, sc.Esya)
				case sc.Havuz != "" && d.Pools[sc.Havuz] == nil:
					bad("canavarlar.yaml: %s: listeden_bir: havuz %q havuzlar.yaml'da yok", m.Kod, sc.Havuz)
				}
				if sc.Agirlik <= 0 {
					bad("canavarlar.yaml: %s: listeden_bir'de ağırlıklar 0'dan büyük olmalı", m.Kod)
				}
			}
			if lb.BonusSans < 0 || lb.BonusSans > 100 {
				bad("canavarlar.yaml: %s: bonus_sans 0 ile 100 arasında olmalı (yüzde)", m.Kod)
			}
		}
		d.Monsters[m.Kod] = m
		d.MonsterOrder = append(d.MonsterOrder, m)
	}

	// Haritalar
	d.loadMaps(&hf, bad)
	// mapOf, YAML'daki harita kodunu bulur (boşsa ilk harita, yani şehrin haritası).
	mapOf := func(kod, where string) *Harita {
		if len(d.Maps) == 0 {
			return nil
		}
		if kod == "" {
			return d.Maps[0]
		}
		if h := d.MapsByKod[kod]; h != nil {
			return h
		}
		bad("%s: harita %q haritalar.yaml'da yok", where, kod)
		return nil
	}

	// Bölgeler
	d.KovalamaMesafesi = af.KovalamaMesafesi
	if d.KovalamaMesafesi <= 0 {
		d.KovalamaMesafesi = 25
	}
	for i, a := range af.Bolgeler {
		if d.Monsters[a.Canavar] == nil {
			bad("bolgeler.yaml: %d. bölge: canavar %q canavarlar.yaml'da yok", i+1, a.Canavar)
			continue
		}
		if d.Monsters[a.Canavar].Boss {
			bad("bolgeler.yaml: %d. bölge: %s bir boss; bosslar bosslar.yaml'a yazılır", i+1, a.Canavar)
			continue
		}
		if a.Adet < 1 || a.Yaricap < 0 || a.Aralik < 0 {
			bad("bolgeler.yaml: %d. bölge: adet en az 1, yaricap ve aralik eksi olmamalı", i+1)
			continue
		}
		okMix := true
		for _, k := range a.Karisik {
			if m := d.Monsters[k.Canavar]; m == nil || m.Boss || k.Adet < 1 {
				bad("bolgeler.yaml: %d. bölge (%s): karisik: %q canavarlar.yaml'da boss olmayan bir canavar, adet en az 1 olmalı", i+1, a.Canavar, k.Canavar)
				okMix = false
			}
		}
		if !okMix {
			continue
		}
		h := mapOf(a.Harita, fmt.Sprintf("bolgeler.yaml: %d. bölge", i+1))
		if h == nil {
			continue
		}
		if a.X < 0 || a.Z < 0 || a.X > h.Size || a.Z > h.Size {
			bad("bolgeler.yaml: %d. bölge (%s): x ve z 0 ile %.0f arasında olmalı", i+1, a.Canavar, h.Size)
			continue
		}
		a.Harita = h.Kod
		a.X += h.OffX
		d.Areas = append(d.Areas, a)
	}

	// Bosslar
	d.BossHours, d.BossMinGap, d.BossOfke = bf.SaatAraligi, bf.EnAzAraDk, bf.Ofke
	if bf.Ofke.BaslangicDk < 0 || bf.Ofke.DakikaBasina < 0 {
		bad("bosslar.yaml: ofke eksi olamaz")
	}
	if d.BossHours[0] < 0 || d.BossHours[1] > 24 || d.BossHours[1] <= d.BossHours[0] {
		bad("bosslar.yaml: saat_araligi [başlangıç, bitiş] 0-24 arasında olmalı, örnek [10, 24]")
	}
	for i, b := range bf.Bosslar {
		m := d.Monsters[b.Canavar]
		switch {
		case m == nil:
			bad("bosslar.yaml: %d. boss: canavar %q canavarlar.yaml'da yok", i+1, b.Canavar)
		case !m.Boss:
			bad("bosslar.yaml: %s canavarlar.yaml'da \"boss: true\" değil", b.Canavar)
		case b.Gunde > 0 && b.Haftada > 0:
			bad("bosslar.yaml: %s: gunde ve haftada birlikte yazılamaz", b.Canavar)
		case b.Haftada == 0 && (b.Gunde < 1 || b.Gunde > 24):
			bad("bosslar.yaml: %s: gunde 1 ile 24 arasında olmalı (ya da haftada 1-7)", b.Canavar)
		case b.Haftada < 0 || b.Haftada > 7:
			bad("bosslar.yaml: %s: haftada 1 ile 7 arasında olmalı", b.Canavar)
		case b.KalmaSuresiDk <= 0:
			bad("bosslar.yaml: %s: kalma_suresi_dk 0'dan büyük olmalı", b.Canavar)
		default:
			if h := mapOf(b.Harita, "bosslar.yaml: "+b.Canavar); h != nil {
				b.Harita = h.Kod
				b.X += h.OffX
				d.Bosses = append(d.Bosses, b)
			}
		}
	}

	// Kutular
	for i := range boxf.Kutular {
		b := &boxf.Kutular[i]
		it := d.Items[b.Esya]
		switch {
		case it == nil:
			bad("kutular.yaml: %d. kutu: %q esyalar.yaml'da yok", i+1, b.Esya)
			continue
		case !it.IsBox():
			bad("kutular.yaml: %s esyalar.yaml'da \"tur: kutu\" değil", b.Esya)
			continue
		case d.Boxes[b.Esya] != nil:
			bad("kutular.yaml: %s iki kez yazılmış", b.Esya)
			continue
		case b.Gold[0] < 0 || b.Gold[1] < b.Gold[0]:
			bad("kutular.yaml: %s: gold [en az, en çok] biçiminde olmalı", b.Esya)
		case b.SeviyeGold[0] < 0 || b.SeviyeGold[1] < b.SeviyeGold[0]:
			bad("kutular.yaml: %s: seviye_gold [en az, en çok] biçiminde olmalı", b.Esya)
		}
		for j := range b.Icerik {
			r := &b.Icerik[j]
			codes := r.Esyalar
			if (r.Esya == "") == (len(codes) == 0) {
				bad("kutular.yaml: %s: %d. satırda ya esya ya da esyalar yazılmalı", b.Esya, j+1)
				continue
			}
			if r.Esya != "" {
				codes = []string{r.Esya}
			}
			for _, code := range codes {
				if ic, ok := parseItemCount("kutular.yaml: "+b.Esya, code); ok {
					r.Items = append(r.Items, ic)
				}
			}
			if r.Sans <= 0 || r.Sans > 100 {
				bad("kutular.yaml: %s: %s şansı 0 ile 100 arasında olmalı (yüzde)", b.Esya, strings.Join(codes, ", "))
			}
		}
		if r := b.Rastgele; r != nil {
			d.buildBoxRandom(b, r, bad)
		}
		d.Boxes[b.Esya] = b
	}
	for _, it := range d.ItemOrder {
		if it.IsBox() && d.Boxes[it.Kod] == nil {
			bad("esyalar.yaml: %s bir kutu ama kutular.yaml'da içeriği yazılmamış", it.Kod)
		}
	}

	// Görevler ve giriş ödülü
	d.ResetHour, d.DailyQuests = qf.SifirlamaSaati, qf.GunlukGorevSayisi
	if d.ResetHour < 0 || d.ResetHour > 23 {
		bad("gorevler.yaml: sifirlama_saati 0 ile 23 arasında olmalı")
	}
	if d.DailyQuests < 0 || d.DailyQuests > 10 {
		bad("gorevler.yaml: gunluk_gorev_sayisi 0 ile 10 arasında olmalı")
	}
	for i := range qf.GirisOdulu {
		g := &qf.GirisOdulu[i]
		if g.Gun != i+1 {
			bad("gorevler.yaml: giris_odulu: %d. satırın günü %d olmalı (sırayla 1, 2, 3...)", i+1, i+1)
		}
		if g.Gold < 0 || g.SeviyeGold < 0 {
			bad("gorevler.yaml: giris_odulu: %d. gün: gold ve seviye_gold eksi olamaz", g.Gun)
		}
		for _, e := range g.Esyalar {
			if ic, ok := parseItemCount(fmt.Sprintf("gorevler.yaml: giris_odulu %d. gün", g.Gun), e); ok {
				g.Items = append(g.Items, ic)
			}
		}
	}
	d.LoginDays = qf.GirisOdulu
	for i := range qf.GunlukBitis {
		b := &qf.GunlukBitis[i]
		if b.Seviye.Min < 1 || (i > 0 && b.Seviye.Min != qf.GunlukBitis[i-1].Seviye.Max+1) {
			bad("gorevler.yaml: gunluk_bitis: %d. satırın seviyesi bir öncekinin bittiği yerden devam etmeli", i+1)
		}
		for _, e := range b.Esyalar {
			if ic, ok := parseItemCount(fmt.Sprintf("gorevler.yaml: gunluk_bitis %d. satır", i+1), e); ok {
				b.Items = append(b.Items, ic)
			}
		}
	}
	d.DailyBonuses = qf.GunlukBitis
	for i := range qf.Gorevler {
		q := &qf.Gorevler[i]
		if q.Kod == "" || q.Ad == "" || d.Quests[q.Kod] != nil {
			bad("gorevler.yaml: %d. görevin kodu/adı boş veya kod tekrar ediyor (%q)", i+1, q.Kod)
			continue
		}
		if d.Monsters[q.Canavar] == nil {
			bad("gorevler.yaml: %s: canavar %q canavarlar.yaml'da yok", q.Kod, q.Canavar)
		}
		if q.Adet < 1 {
			bad("gorevler.yaml: %s: adet en az 1 olmalı", q.Kod)
		}
		if q.Seviye.Min == 0 {
			q.Seviye = LevelRange{1, 1000}
		}
		if q.Odul.Gold < 0 || q.Odul.XP < 0 {
			bad("gorevler.yaml: %s: ödül eksi olamaz", q.Kod)
		}
		for _, e := range q.Odul.Esyalar {
			if ic, ok := parseItemCount("gorevler.yaml: "+q.Kod, e); ok {
				q.Odul.Items = append(q.Odul.Items, ic)
			}
		}
		d.Quests[q.Kod] = q
		d.QuestOrder = append(d.QuestOrder, q)
	}

	// Seviyeler
	if len(lf.GerekenXP) < 1 {
		bad("seviyeler.yaml: gereken_xp listesi boş")
	}
	d.XPForLevel = append([]int64{0}, lf.GerekenXP...)
	d.MaxLevel = int32(len(lf.GerekenXP) + 1)
	for i, x := range lf.GerekenXP {
		if x <= 0 {
			bad("seviyeler.yaml: %d. seviyenin XP'si 0'dan büyük olmalı", i+1)
		}
	}

	// Genel
	g := &d.Genel
	if g.Dovus.KontrolAzalmaPenceresi == 0 {
		g.Dovus.KontrolAzalmaPenceresi = 15
	}
	for _, c := range g.Dovus.KontrolAzalmaKategorileri {
		for _, t := range c {
			if !slices.Contains(EffectTypes, t) {
				bad("genel.yaml: dovus.kontrol_azalma_kategorileri: etki %q tanınmıyor", t)
			}
		}
	}
	if g.PvP.HasarCarpani == 0 {
		g.PvP.HasarCarpani = 1
	}
	if g.Stat.Sinir <= 0 || g.Stat.SifirlamaKatsayi < 0 || g.Stat.Surum < 0 {
		bad("genel.yaml: stat: stat_sinir 0'dan büyük, sifirlama_katsayi ve stat_kurali_surumu eksi olmamalı")
	}
	if g.Buff.ScSureDk <= 0 || g.Buff.SkillSureDk <= 0 || g.Buff.AtakOrani < 0 || g.Buff.Can < 0 || g.Buff.Defans < 0 ||
		g.Buff.BozmaSureSn <= 0 {
		bad("genel.yaml: buff: sc_sure_dk, skill_sure_dk ve bozma_sure_sn 0'dan büyük, atak_orani, can ve defans eksi olmamalı")
	}
	if c := g.Dovus.Combo; c.Acik && (c.EnErken < 0 || c.Adim <= 0 || c.Sure <= c.EnErken || c.Sure > g.Dovus.OrtakBekleme || c.Mana <= 0 || c.Mana > 1) {
		bad("genel.yaml: dovus.combo: adim 0'dan büyük, sure en_erken ile ortak_bekleme arasında, mana 0-1 olmalı")
	}
	if g.Yay.Menzil <= 0 || g.Yay.SaldiriAraligi <= 0.2 || g.Yay.OkYaricapi < 0 {
		bad("genel.yaml: yay: menzil 0'dan, saldiri_araligi 0.2'den büyük, ok_yaricapi eksi olmamalı")
	}
	if g.Sifa.ZekaCarpani <= 0 || g.Sifa.ZekaSartiSeviyeCarpani < 0 {
		bad("genel.yaml: sifa: zeka_carpani 0'dan büyük, zeka_sarti_seviye_carpani eksi olmamalı")
	}
	if g.PvP.IyilestirmeCarpani == 0 {
		g.PvP.IyilestirmeCarpani = 1
	}
	if t := g.Tamir; t.KesimAsinma < 0 || t.OlumAsinma < 0 || t.UcretOrani < 0 || t.ArtiCarpani < 0 || t.UyariEsigi < 0 || t.UyariEsigi > MaxWear {
		bad("genel.yaml: tamir: değerler eksi olamaz, uyari_esigi en fazla %d", MaxWear)
	}
	if g.PvP.BuyuYavaslama < 0 || g.PvP.BuyuYavaslama >= 1 || g.PvP.BuyuYavaslamaSn < 0 || g.PvP.BuyuSeviyeAzalma < 0 || g.PvP.BuyuSeviyeAzalma > 0.02 || g.PvP.YaySeviyeArtis < 0 || g.PvP.YaySeviyeArtis > 0.02 {
		bad("genel.yaml: pvp.buyu_yavaslama 0 ile 1 arasında, buyu_yavaslama_sn 0 ya da daha büyük, buyu_seviye_azalma 0 ile 0.02 arasında olmalı")
	}
	if g.PvP.IksirCarpani == 0 {
		g.PvP.IksirCarpani = 1
	}
	if g.PvP.KendineIyilestirmeCarpani == 0 {
		g.PvP.KendineIyilestirmeCarpani = 1
	}
	if g.PvP.KendineIyilestirmeGucSilahi == 0 {
		g.PvP.KendineIyilestirmeGucSilahi = g.PvP.KendineIyilestirmeCarpani
	}
	if g.PvP.IksirCarpani < 0 || g.PvP.KendineIyilestirmeCarpani < 0 || g.PvP.KendineIyilestirmeGucSilahi < 0 {
		bad("genel.yaml: pvp.iksir_carpani, pvp.kendine_iyilestirme_carpani ve pvp.kendine_iyilestirme_guc_silahi eksi olamaz")
	}
	if a := g.PvP.IyilestirmeAzalmasi; g.PvP.HasarCarpani < 0 || g.PvP.IyilestirmeCarpani < 0 || a.BaslangicDk < 0 || a.DakikaBasina < 0 {
		bad("genel.yaml: pvp.hasar_carpani, pvp.iyilestirme_carpani ve pvp.iyilestirme_azalmasi eksi olamaz")
	}
	if g.Dovus.NormalVurusOrani <= 0 {
		bad("genel.yaml: dovus: normal_vurus_orani 0'dan büyük olmalı")
	}
	if g.Dovus.BuyuCarpani <= 0 || g.Dovus.DirencOlcegi <= 0 {
		bad("genel.yaml: dovus.buyu_carpani ve dovus.direnc_olcegi 0'dan büyük olmalı")
	}
	if g.Dovus.OdulKime != "en_cok_hasar" && g.Dovus.OdulKime != "son_vurus" {
		bad("genel.yaml: dovus.odul_kime %q olamaz (en_cok_hasar veya son_vurus)", g.Dovus.OdulKime)
	}
	if g.Envanter.BaslangicGold < 0 {
		bad("genel.yaml: envanter.baslangic_gold 0 veya daha büyük olmalı")
	}
	if g.Envanter.YuvaSayisi < 5 || g.Envanter.YuvaSayisi > 200 {
		bad("genel.yaml: envanter.yuva_sayisi 5 ile 200 arasında olmalı")
	}
	if g.Envanter.BankaYuva == 0 {
		g.Envanter.BankaYuva = 210
	}
	if g.Envanter.BankaYuva < 5 || g.Envanter.BankaYuva > 300 {
		bad("genel.yaml: envanter.banka_yuva_sayisi 5 ile 300 arasında olmalı")
	}
	if g.Parti.EnFazlaUye == 0 {
		g.Parti.EnFazlaUye = 8
	}
	if g.Parti.PaylasimMesafesi == 0 {
		g.Parti.PaylasimMesafesi = 60
	}
	if g.Parti.DavetSuresi == 0 {
		g.Parti.DavetSuresi = 30
	}
	if g.Parti.EnFazlaUye < 2 || g.Parti.EnFazlaUye > 40 {
		bad("genel.yaml: parti.en_fazla_uye 2 ile 40 arasında olmalı")
	}
	if g.Bekci.DilimSaat == 0 {
		g.Bekci.DilimSaat = 8
	}
	if g.Bekci.DilimSaat < 1 || 24%g.Bekci.DilimSaat != 0 {
		bad("genel.yaml: bekci.dilim_saat 24'ü tam bölmeli (1, 2, 3, 4, 6, 8, 12 ya da 24)")
	}
	if v := g.PvP; v.MinSeviye < 0 || v.OldurmePuani < 0 || v.OlumPuani < 0 || v.SeviyeFarki < 0 || v.DusukCarpan < 0 ||
		v.YuksekCarpan < 0 || v.AyniHedefSinir < 0 || v.AyniHedefPencereDk < 0 || v.DogmaKorumasiSn < 0 {
		bad("genel.yaml: pvp değerleri eksi olamaz")
	}
	for _, m := range g.PvP.Tuccar {
		if m.Puan <= 0 {
			bad("genel.yaml: pvp.tuccar: %s fiyatı 0'dan büyük olmalı", m.Esya)
		}
	}
	if g.PvP.TamOdulPuani < 0 {
		bad("genel.yaml: pvp.tam_odul_puani eksi olamaz")
	}
	if len(g.PvP.HaftalikOdul) > 10 {
		bad("genel.yaml: pvp.haftalik_odul en fazla 10 sıra")
	}
	for _, v := range g.PvP.HaftalikOdul {
		if v < 0 {
			bad("genel.yaml: pvp.haftalik_odul eksi olamaz")
		}
	}
	if g.Parti.EnFazlaSeviyeFarki < 0 {
		bad("genel.yaml: parti.en_fazla_seviye_farki eksi olamaz (0 = sınır yok)")
	}
	if g.Parti.PaylasimMesafesi < 0 || g.Parti.XPBonusUyeBasina < 0 || g.Parti.DavetSuresi < 0 {
		bad("genel.yaml: parti değerleri eksi olamaz")
	}
	if k := g.Kiralik; k.Acik && (k.EnFazla < 1 || k.EnFazla > 7 || k.SureSaat < 1 || k.BotEnFazlaSv < 0 || k.Fiyat < 1 || k.FiyatUssu < 0 ||
		k.SaldiriCarpani <= 0 || k.CanCarpani <= 0 || k.SifaCarpani <= 0 || k.DonusSn < 1 || k.IsinlanmaMesafe < 15 ||
		k.SurIci.Yaricap < 0 || k.SurIci.CikisPayi < 0) {
		bad("genel.yaml: kiralik değerleri eksik ya da hatalı")
	}
	if g.Takas.Mesafe == 0 {
		g.Takas.Mesafe = 12
	}
	if g.Takas.DavetSuresi == 0 {
		g.Takas.DavetSuresi = 30
	}
	if g.Takas.EnFazlaEsya == 0 {
		g.Takas.EnFazlaEsya = 12
	}
	if g.Takas.Mesafe < 0 || g.Takas.DavetSuresi < 0 || g.Takas.EnFazlaEsya < 1 || g.Takas.EnFazlaEsya > 30 {
		bad("genel.yaml: takas değerleri eksi olamaz, en_fazla_esya 1 ile 30 arasında olmalı")
	}
	if g.Takas.Guven.EnAzSeviye < 0 || g.Takas.Guven.EnAzOyunSaati < 0 || g.Takas.BuyukTakasGold < 0 || g.Takas.BuyukTakasArti < 0 {
		bad("genel.yaml: takas.guven, buyuk_takas_gold ve buyuk_takas_arti eksi olamaz")
	}
	if g.Arkadas.EnFazla < 1 || g.Arkadas.DavetSuresi <= 0 || g.Arkadas.EnFazlaEngel < 1 {
		bad("genel.yaml: arkadas.en_fazla, davet_suresi ve en_fazla_engel 0'dan büyük olmalı")
	}
	if pg := g.Posta; pg.KonuHarf < 1 || pg.MesajHarf < 1 || pg.EnFazlaEsya < 1 || pg.EnFazlaEsya > 12 ||
		pg.Ucret < 0 || pg.UcretYuzde < 0 || pg.UcretYuzde > 100 || pg.SaklamaGun < 1 || pg.Kutu < 1 {
		bad("genel.yaml: posta değerleri eksik ya da yanlış (en_fazla_esya 1-12, ucret_yuzde 0-100)")
	}
	if g.Yenilenme.Aralik <= 0 {
		bad("genel.yaml: yenilenme.aralik 0'dan büyük olmalı")
	}
	if g.Pazar.SayfaBoyu <= 0 {
		g.Pazar.SayfaBoyu = 30
	}
	if g.Sandik.Sure <= 0 || g.Sandik.AcmaMesafesi <= 0 {
		bad("genel.yaml: sandik.sure ve sandik.acma_mesafesi 0'dan büyük olmalı")
	}
	if g.Sehir.IslemMesafesi <= 0 {
		g.Sehir.IslemMesafesi = 8
	}
	if g.Sehir.Demirci.Ad == "" {
		bad("genel.yaml: sehir.demirci yazılmamış (örnek: { ad: \"Demirci\", x: 492, z: 500 })")
	}
	if g.Sehir.Bankaci.Ad == "" {
		bad("genel.yaml: sehir.bankaci yazılmamış (örnek: { ad: \"Bankacı\", x: 516, z: 500 })")
	}
	if g.Sehir.Ad == "" {
		bad("genel.yaml: sehir.ad (şehrin adı) yazılmamış (örnek: ad: \"Aurelia\")")
	}
	if g.Sehir.Hazinedar.Ad == "" {
		bad("genel.yaml: sehir.hazinedar yazılmamış (örnek: { ad: \"Midas\", x: 500, z: 500 })")
	}
	pa := &g.Pazar.Alan
	if pa.Ad == "" || pa.Genislik <= 0 || pa.Derinlik <= 0 || pa.Aralik < 2 || pa.SiraArasi < 3 {
		bad("genel.yaml: pazar.alan eksik: ad, x, z, genislik, derinlik, aralik (en az 2) ve sira_arasi (en az 3) yazılmalı")
	} else if len(d.Maps) > 0 && !d.Maps[0].Contains(pa.X, pa.Z) {
		bad("genel.yaml: pazar.alan (%.0f, %.0f) ilk haritanın içinde olmalı", pa.X, pa.Z)
	} else if len(pa.Slots()) == 0 {
		bad("genel.yaml: pazar.alan çok küçük: hiç tezgâh sığmıyor (genişliği yol + aralik'tan büyük olmalı)")
	}
	if g.Pazar.TabelaUzunlugu <= 0 {
		g.Pazar.TabelaUzunlugu = 32
	}
	if len(d.Maps) > 0 && !d.Maps[0].Contains(g.Sehir.X, g.Sehir.Z) {
		bad("genel.yaml: şehir (%.0f, %.0f) ilk haritanın (%s) içinde olmalı", g.Sehir.X, g.Sehir.Z, d.Maps[0].Ad)
	}
	if g.Sehir.Sur.Yari > 0 {
		if g.Sehir.Sur.Kapi < 4 || g.Sehir.Sur.Kalinlik <= 0 {
			bad("genel.yaml: sehir.sur: kapi en az 4, kalinlik 0'dan büyük olmalı")
		}
		if g.Sehir.GuvenliYaricap < g.Sehir.Sur.Yari*1.42 {
			bad("genel.yaml: sehir.guvenli_yaricap kalenin köşelerini de kapsamalı (en az sur.yari × 1.42 = %.0f)", g.Sehir.Sur.Yari*1.42)
		}
	}
	d.loadIsaretYapilari(hf.IsaretYapilari, bad)
	d.loadSaldirilar(bad)
	d.loadKule(bad)
	d.loadHazine(bad)
	d.loadZindan(bad) // araziden önce: mahzenin duvarları haritanın engellerine girer
	if len(errs) == 0 {
		d.buildTerrain(bad)
	}
	if g.Drop.NadirSeviyeFarki < 1 || g.Drop.NadirAzalma < 0 || g.Drop.NadirAzalma > 1 {
		bad("genel.yaml: drop.nadir_seviye_farki en az 1, drop.nadir_azalma 0 ile 1 arasında olmalı")
	}

	d.loadEvents(&ef, bad)
	d.validateSources(bad)
	d.loadMounts(bad)
	d.loadDuel(bad)
	d.loadWheel(bad)
	d.loadShop(bad)
	d.loadCostumes(bad)
	d.loadMergeAndSets(bad)
	d.loadClans(bad)
	d.loadMapQuests(qf.HaritaGorevleri, bad)
	d.loadHedefler(bad)
	d.loadStory(&stf, bad)
	d.loadBasarimlar(&bsf, &mvf, bad)

	if len(errs) > 0 {
		return nil, errors.Join(errs...)
	}
	return d, nil
}

// loadEvents, etkinlikler.yaml'ı doğrular.
func (d *Data) loadEvents(ef *eventsFile, bad func(string, ...any)) {
	d.EventAccept = ef.KabulSuresiSn
	d.EventWarn = ef.UyariDk
	if d.EventWarn < 0 || d.EventWarn > 120 {
		bad("etkinlikler.yaml: uyari_dk 0 ile 120 arasında olmalı")
	}
	if d.EventAccept < 10 || d.EventAccept > 600 {
		bad("etkinlikler.yaml: kabul_suresi_sn 10 ile 600 arasında olmalı")
	}
	seen := map[string]bool{}
	for i := range ef.Etkinlikler {
		e := &ef.Etkinlikler[i]
		if e.Kod == "" || e.Ad == "" || seen[e.Kod] {
			bad("etkinlikler.yaml: %d. etkinliğin kodu/adı boş ya da kod iki kez yazılmış", i+1)
			continue
		}
		seen[e.Kod] = true
		e.Map = d.MapsByKod[e.Harita]
		switch {
		case e.Map == nil:
			bad("etkinlikler.yaml: %s: harita %q haritalar.yaml'da yok", e.Kod, e.Harita)
		case e.Map == d.Maps[0]:
			bad("etkinlikler.yaml: %s: etkinlik şehrin haritasında olamaz", e.Kod)
		default:
			if len(e.Map.Gecitler) > 0 {
				bad("etkinlikler.yaml: %s: etkinlik haritasında (%s) geçit olmamalı", e.Kod, e.Map.Kod)
			}
		}
		if e.SureDk < 1 || e.SureDk > 180 {
			bad("etkinlikler.yaml: %s: sure_dk 1 ile 180 arasında olmalı", e.Kod)
		}
		if len(e.Saatler) == 0 {
			bad("etkinlikler.yaml: %s: en az bir saat yazılmalı, örnek saatler: [\"20:00\"]", e.Kod)
		}
		for _, t := range e.Saatler {
			var hh, mm int
			if n, err := fmt.Sscanf(t, "%d:%d", &hh, &mm); err != nil || n != 2 || hh < 0 || hh > 23 || mm < 0 || mm > 59 {
				bad("etkinlikler.yaml: %s: saat %q SS:DD biçiminde olmalı (örnek \"20:00\")", e.Kod, t)
				continue
			}
			e.Times = append(e.Times, [2]int{hh, mm})
		}
		e.Days = map[time.Weekday]bool{}
		for _, g := range e.Gunler {
			wd, ok := weekdays[strings.ToLower(strings.TrimSpace(g))]
			if !ok {
				bad("etkinlikler.yaml: %s: gün %q tanınmıyor (pazartesi, sali, carsamba, persembe, cuma, cumartesi, pazar)", e.Kod, g)
			}
			e.Days[wd] = true
		}
		for _, k := range append(append([]string{e.Odul.Herkes}, e.Odul.Sira...), e.Odul.Kazanan...) {
			if k != "" && d.Items[k] == nil {
				bad("etkinlikler.yaml: %s: ödül %q esyalar.yaml'da yok", e.Kod, k)
			}
		}
		for _, o := range e.Odul.Dalga {
			if e.Tur != "dalga" || o.Temiz < 1 || o.Temiz > len(e.Dalgalar) {
				bad("etkinlikler.yaml: %s: odul.dalga yalnız dalga etkinliğinde ve 1 ile dalga sayısı arasında yazılır", e.Kod)
			}
			if d.Items[o.Kutu] == nil {
				bad("etkinlikler.yaml: %s: ödül %q esyalar.yaml'da yok", e.Kod, o.Kutu)
			}
		}
		if len(e.Odul.Sira) > 10 {
			bad("etkinlikler.yaml: %s: odul.sira en fazla 10 kutu olabilir", e.Kod)
		}
		switch e.Tur {
		case "dalga":
			if len(e.Dalgalar) == 0 {
				bad("etkinlikler.yaml: %s: dalga etkinliğinin en az bir dalgası olmalı", e.Kod)
			}
			if e.DalgaSuresiSn < 10 {
				bad("etkinlikler.yaml: %s: dalga_suresi_sn en az 10 olmalı", e.Kod)
			}
			if e.SeviyeTaban < 0 {
				bad("etkinlikler.yaml: %s: seviye_taban eksi olamaz", e.Kod)
			}
			if e.DogmaYaricap <= 0 {
				e.DogmaYaricap = 30
			}
			for wi, wave := range e.Dalgalar {
				mc := d.parseMonsterCounts(fmt.Sprintf("etkinlikler.yaml: %s: %d. dalga", e.Kod, wi+1), wave, bad)
				if len(mc) == 0 {
					bad("etkinlikler.yaml: %s: %d. dalga boş", e.Kod, wi+1)
				}
				e.Waves = append(e.Waves, mc)
			}
		case "hazine":
			if e.Hazine.Adet < 1 || e.Hazine.Adet > 200 {
				bad("etkinlikler.yaml: %s: hazine.adet 1 ile 200 arasında olmalı", e.Kod)
			}
			if e.Hazine.Yaricap < 10 {
				bad("etkinlikler.yaml: %s: hazine.yaricap en az 10 olmalı", e.Kod)
			}
		case "sinir":
			sv := &e.Sinir
			if e.Map != nil && (!e.Map.PvP || len(e.Map.Kamplar) != 2) {
				bad("etkinlikler.yaml: %s: Sınır Savaşı haritası pvp: true olmalı ve iki ırk kampı olmalı", e.Kod)
			}
			if len(sv.Bayraklar) == 0 {
				bad("etkinlikler.yaml: %s: Sınır Savaşı'nda en az bir bayrak olmalı", e.Kod)
			}
			for i := range sv.Bayraklar {
				b := &sv.Bayraklar[i]
				if e.Map != nil && (b.X < 0 || b.Z < 0 || b.X > e.Map.Size || b.Z > e.Map.Size) {
					bad("etkinlikler.yaml: %s: %s haritanın dışında", e.Kod, b.Ad)
				}
			}
			if sv.BayrakYaricap <= 0 || sv.EleGecirmeSn < 1 || sv.DakikaPuani < 0 || sv.KazananXPBonusu < 0 ||
				sv.KazananBonusSaat < 0 || sv.AzIrkSavunma < 0 || sv.OdulDk < 0 || sv.OdulDk > e.SureDk || sv.KampYaricap < 0 {
				bad("etkinlikler.yaml: %s: sinir değerleri eksik ya da eksi", e.Kod)
			}
		case "jungle":
			d.checkJungle(e, bad)
		case "kale":
			d.checkKale(e, bad)
		default:
			bad("etkinlikler.yaml: %s: tur %q tanınmıyor (dalga, hazine, sinir, jungle veya kale)", e.Kod, e.Tur)
		}
		d.Events = append(d.Events, e)
	}
}

// buildBoxRandom, rastgele kutunun eşya listesini ve ağırlıklarını hazırlar.
func (d *Data) buildBoxRandom(b *Box, r *BoxRastgele, bad func(string, ...any)) {
	if len(r.Turler) == 0 || r.Yarilanma <= 0 || r.Nadir < 0 || r.Unique < 0 {
		bad("kutular.yaml: %s: rastgele: turler boş olamaz, yarilanma > 0, nadir/unique eksi olamaz", b.Esya)
		return
	}
	turler := map[string]bool{}
	for _, t := range r.Turler {
		turler[t] = true
	}
	r.Items, r.Weights, r.Total = nil, nil, 0
	for _, it := range d.ItemOrder {
		if !turler[it.Tur] || it.Kaynak == "boss" || it.Kaynak == "cark" || it.Kaynak == "zindan" || it.IsBox() {
			continue
		}
		wgt := math.Pow(0.5, float64(max(it.Seviye, 1)-1)/r.Yarilanma)
		switch {
		case it.Unique:
			wgt *= r.Unique
		case it.Nadir:
			wgt *= r.Nadir
		}
		if wgt <= 0 {
			continue
		}
		r.Items = append(r.Items, it)
		r.Weights = append(r.Weights, wgt)
		r.Total += wgt
	}
	if len(r.Items) == 0 {
		bad("kutular.yaml: %s: rastgele: bu türlerde eşya yok", b.Esya)
	}
}

// parseMonsterCounts, ["gulyabani x6", "kara_ayi"] gibi bir listeyi okur.
func (d *Data) parseMonsterCounts(where string, list []string, bad func(string, ...any)) []MonsterCount {
	var mc []MonsterCount
	for _, s := range list {
		kod, n := strings.TrimSpace(s), 1
		if a, b, ok := strings.Cut(kod, " x"); ok {
			v, err := strconv.Atoi(strings.TrimSpace(b))
			if err != nil || v < 1 || v > 50 {
				bad("%s: %q anlaşılmadı (örnek: \"gulyabani x6\", en fazla 50)", where, s)
				continue
			}
			kod, n = strings.TrimSpace(a), v
		}
		if d.Monsters[kod] == nil {
			bad("%s: canavar %q canavarlar.yaml'da yok", where, kod)
			continue
		}
		mc = append(mc, MonsterCount{Monster: kod, Count: n})
	}
	return mc
}

// checkJungle, Jungle etkinliğinin haritasını, aşamalarını ve boss'unu doğrular.
func (d *Data) checkJungle(e *Event, bad func(string, ...any)) {
	j := &e.Jungle
	if e.Map != nil && (!e.Map.PvP || len(e.Map.Kamplar) != 2) {
		bad("etkinlikler.yaml: %s: Jungle haritası pvp: true olmalı ve iki ırk kampı olmalı", e.Kod)
	}
	if j.PartiBoyu < 1 || (d.Genel.Parti.EnFazlaUye > 0 && j.PartiBoyu > d.Genel.Parti.EnFazlaUye) {
		bad("etkinlikler.yaml: %s: jungle.parti_boyu 1 ile genel.yaml → parti.en_fazla_uye arasında olmalı", e.Kod)
	}
	if j.EnFazlaSeviye != 0 && j.EnFazlaSeviye < e.MinSeviye {
		bad("etkinlikler.yaml: %s: jungle.en_fazla_seviye min_seviye'den küçük olamaz", e.Kod)
	}
	if j.EnFazlaOda < 0 {
		bad("etkinlikler.yaml: %s: jungle.en_fazla_oda 0 (sınırsız) ya da artı olmalı", e.Kod)
	}
	if j.KoridorGenislik < 20 {
		bad("etkinlikler.yaml: %s: jungle.koridor_genislik en az 20 olmalı", e.Kod)
	}
	if j.Arena.Yaricap < 15 {
		bad("etkinlikler.yaml: %s: jungle.arena.yaricap en az 15 olmalı", e.Kod)
	}
	if j.BossDef = d.Monsters[j.Boss]; j.BossDef == nil {
		bad("etkinlikler.yaml: %s: jungle.boss %q canavarlar.yaml'da yok", e.Kod, j.Boss)
	}
	if len(j.Asamalar) == 0 {
		bad("etkinlikler.yaml: %s: Jungle'da en az bir aşama olmalı", e.Kod)
		return
	}
	j.Gates = nil
	prev := float32(-1)
	for i := range j.Asamalar {
		a := &j.Asamalar[i]
		if a.Z[1] <= a.Z[0] || (prev >= 0 && a.Z[0] != prev) {
			bad("etkinlikler.yaml: %s: %d. aşama: z [başlangıç, bitiş] artan olmalı ve önceki aşamanın bittiği yerden başlamalı", e.Kod, i+1)
		}
		prev = a.Z[1]
		j.Gates = append(j.Gates, a.Z[0])
		a.Mobs = d.parseMonsterCounts(fmt.Sprintf("etkinlikler.yaml: %s: %d. aşama", e.Kod, i+1), a.Canavarlar, bad)
		if len(a.Mobs) == 0 {
			bad("etkinlikler.yaml: %s: %d. aşamada yaratık yok", e.Kod, i+1)
		}
	}
	j.Gates = append(j.Gates, prev)
	if prev >= j.Arena.Z || prev < j.Arena.Z-j.Arena.Yaricap-5 {
		bad("etkinlikler.yaml: %s: son aşama arenanın kenarında (z ≈ %.0f) bitmeli", e.Kod, j.Arena.Z-j.Arena.Yaricap)
	}
	if h := e.Map; h != nil && len(h.Kamplar) == 2 {
		k1, k2 := h.Kamplar[0], h.Kamplar[1]
		if k1[1] >= j.Gates[0] || 2*j.Arena.Z-k2[1] >= j.Gates[0] ||
			abs32(k1[0]-j.Arena.X) > j.KoridorGenislik/2 || abs32(k2[0]-j.Arena.X) > j.KoridorGenislik/2 {
			bad("etkinlikler.yaml: %s: ırk kampları koridorda, 1. aşamanın önünde olmalı", e.Kod)
		}
		if 2*j.Arena.Z-j.Gates[0] > h.Size {
			bad("etkinlikler.yaml: %s: ikinci ırkın koridoru haritaya sığmıyor", e.Kod)
		}
	}
}

// Enabled, etkinlik zamanında başlar mı (acik: false değilse).
func (e *Event) Enabled() bool { return e.Acik == nil || *e.Acik }

// IsEventMap, harita bir etkinlik haritası mı (oraya yalnızca etkinlikle girilir).
func (d *Data) IsEventMap(h *Harita) bool {
	if h != nil && d.Duel != nil && d.Duel.Map == h {
		return true // Düello Arenası (duello.yaml)
	}
	if h != nil && d.Zindan != nil && d.Zindan.Map == h {
		return true // süreli zindan (zindan.yaml)
	}
	if h != nil && d.Kule != nil && d.Kule.Map == h {
		return true // Nöbet Kulesi (kule.yaml)
	}
	for _, e := range d.Events {
		if e.Map == h {
			return true
		}
	}
	return false
}

// ---------------- Hesaplar ----------------

// BaseStats, sınıfın o seviyedeki otomatik özellikleri (serbest puanlar hariç).
func (d *Data) BaseStats(c pb.CharacterClass, level int32) Stats {
	cl := d.Classes[c]
	return cl.Baslangic.Add(cl.SeviyeBasi.Scale(level - 1))
}

// FreePointsTotal, o seviyeye kadar kazanılan toplam serbest puan.
func (d *Data) FreePointsTotal(level int32) int32 { return (level - 1) * d.SerbestPuan }

// XPNeeded, level seviyesini bitirmek için gereken XP (en üst seviyede 0).
func (d *Data) XPNeeded(level int32) int64 {
	if level < 1 || level >= d.MaxLevel {
		return 0
	}
	return d.XPForLevel[level]
}

// validateUpgrade, yukseltme.yaml'ı denetler. Eşyalar okunduktan sonra çağrılır.
func (d *Data) validateUpgrade(bad func(string, ...any)) {
	u := &d.Upgrade
	if u.EnYuksek < 1 || u.EnYuksek > 30 {
		bad("yukseltme.yaml: en_yuksek 1 ile 30 arasında olmalı")
		return
	}
	if len(u.Basari) != u.EnYuksek || len(u.Kazanc) != u.EnYuksek {
		bad("yukseltme.yaml: basari ve kazanc listelerinde tam %d sayı olmalı (her artı için bir tane)", u.EnYuksek)
	}
	for i, b := range u.Basari {
		if b < 1 || b > 100 {
			bad("yukseltme.yaml: basari listesinin %d. sayısı 1 ile 100 arasında olmalı", i+1)
		}
	}
	for i, k := range u.Kazanc {
		if k < 0 {
			bad("yukseltme.yaml: kazanc listesinin %d. sayısı eksi olamaz", i+1)
		}
	}
	if u.KorumaTilsimi != "" {
		if len(u.TilsimEkSans) != u.EnYuksek {
			bad("yukseltme.yaml: tilsim_ek_sans listesinde tam %d sayı olmalı (her artı için bir tane)", u.EnYuksek)
		}
		for i, k := range u.TilsimEkSans {
			if k < 0 || k > 100 {
				bad("yukseltme.yaml: tilsim_ek_sans listesinin %d. sayısı 0 ile 100 arasında olmalı", i+1)
			}
		}
		if u.TilsimGaranti < 0 || u.TilsimGaranti > u.EnYuksek {
			bad("yukseltme.yaml: tilsim_garanti 0 ile %d arasında olmalı", u.EnYuksek)
		}
		if it := d.Items[u.KorumaTilsimi]; it == nil {
			bad("yukseltme.yaml: koruma_tilsimi %q esyalar.yaml'da yok", u.KorumaTilsimi)
		} else if it.Fiyat != 0 || it.Dukkanda {
			bad("yukseltme.yaml: Elvoras Grace NPC'de satılmaz (esyalar.yaml'da fiyat: 0 olmalı)")
		}
	}
	for _, m := range d.Genel.PvP.Tuccar {
		if d.Items[m.Esya] == nil {
			bad("genel.yaml: pvp.tuccar: %q esyalar.yaml'da yok", m.Esya)
		}
	}
	if u.YanmaBaslangici < 1 {
		bad("yukseltme.yaml: yanma_baslangici en az 1 olmalı")
	}
	if u.UcretOrani < 0 {
		bad("yukseltme.yaml: ucret_orani eksi olamaz")
	}
	for _, t := range u.Turler {
		if _, ok := slotByType[t]; !ok {
			bad("yukseltme.yaml: tur %q giyilebilen bir eşya türü değil", t)
		}
	}
	for _, it := range d.ItemOrder {
		if d.Upgradable(it) && it.Yigin > 1 {
			bad("esyalar.yaml: %s: yükseltilebilen eşyalar üst üste yığılamaz (yigin 1 olmalı)", it.Kod)
		}
	}
	if len(u.Kademeler) == 0 {
		bad("yukseltme.yaml: en az bir kademe olmalı")
		return
	}
	if u.Kademeler[0].EnAzSeviye > 1 {
		bad("yukseltme.yaml: ilk kademenin en_az_seviye'si 1 olmalı")
	}
	for i := range u.Kademeler {
		k := &u.Kademeler[i]
		if k.Kod == "" || k.Ad == "" {
			bad("yukseltme.yaml: %d. kademenin kod veya ad alanı boş", i+1)
		}
		if i > 0 && k.EnAzSeviye <= u.Kademeler[i-1].EnAzSeviye {
			bad("yukseltme.yaml: kademeler en_az_seviye'ye göre artan sırada yazılmalı")
		}
		if len(k.Parsomenler) != u.EnYuksek {
			bad("yukseltme.yaml: %s: parsomenler listesinde tam %d eşya olmalı (her artı için bir tane)", k.Kod, u.EnYuksek)
		}
		for _, p := range k.Parsomenler {
			if it := d.Items[p]; it == nil || !it.IsScroll() {
				bad("yukseltme.yaml: %s: %q esyalar.yaml'da \"tur: parsomen\" olan bir eşya değil", k.Kod, p)
			}
		}
	}
}

// Upgradable, eşya Demirci'de yükseltilebilir mi.
func (d *Data) Upgradable(it *Item) bool {
	for _, t := range d.Upgrade.Turler {
		if t == it.Tur {
			return true
		}
	}
	return false
}

// TierOf, eşyanın yükseltme kademesi (seviyesine göre).
func (d *Data) TierOf(it *Item) *UpgradeTier {
	var t *UpgradeTier
	for i := range d.Upgrade.Kademeler {
		if it.Seviye >= d.Upgrade.Kademeler[i].EnAzSeviye {
			t = &d.Upgrade.Kademeler[i]
		}
	}
	return t
}

// ScrollFor, eşyayı target artısına çıkarmak için gereken parşömen.
func (d *Data) ScrollFor(it *Item, target int) *Item {
	t := d.TierOf(it)
	if t == nil || target < 1 || target > len(t.Parsomenler) {
		return nil
	}
	return d.Items[t.Parsomenler[target-1]]
}

// PlusBonus, +plus eşyanın taban saldırısına/zırhına eklenen yüzde.
func (d *Data) PlusBonus(plus int) int32 {
	var sum int32
	for i := 0; i < plus && i < len(d.Upgrade.Kazanc); i++ {
		sum += d.Upgrade.Kazanc[i]
	}
	return sum
}

// loadMaps, haritalar.yaml'ı doğrular ve haritaları dünyada yan yana dizer:
// id'si N olan harita X ekseninde (N-1) × aralik metreden başlar.
func (d *Data) loadMaps(hf *mapsFile, bad func(string, ...any)) {
	d.MapsByKod = map[string]*Harita{}
	d.MapsByID = map[int32]*Harita{}
	if hf.Boyut <= 0 {
		hf.Boyut = 1024
	}
	if hf.Aralik < hf.Boyut+128 {
		bad("haritalar.yaml: aralik en az boyut + 128 olmalı (haritalar birbirini görmesin)")
		return
	}
	if len(hf.Haritalar) == 0 {
		bad("haritalar.yaml: en az bir harita olmalı")
		return
	}
	for i := range hf.Haritalar {
		h := &hf.Haritalar[i]
		switch {
		case h.Kod == "" || h.Ad == "":
			bad("haritalar.yaml: %d. haritanın kod veya ad alanı boş", i+1)
			continue
		case h.ID < 1 || h.ID > 64:
			bad("haritalar.yaml: %s: id 1 ile 64 arasında olmalı", h.Kod)
			continue
		case d.MapsByKod[h.Kod] != nil || d.MapsByID[h.ID] != nil:
			bad("haritalar.yaml: %s: kod veya id iki kez kullanılmış", h.Kod)
			continue
		}
		h.Size = hf.Boyut
		if h.Boyut != 0 {
			// Arazi ızgaraları (2 m) ve istemcinin görüntü ızgarası (4 m, 64 m'lik kenarla) tam bölünmeli.
			if h.Boyut < 256 || h.Boyut > hf.Boyut || math.Mod(float64(h.Boyut), 4) != 0 {
				bad("haritalar.yaml: %s: boyut 256 ile %.0f arasında ve 4'ün katı olmalı", h.Kod, hf.Boyut)
			} else {
				h.Size = h.Boyut
			}
		}
		h.OffX = float32(h.ID-1) * hf.Aralik
		if h.Sik <= 0 {
			h.Sik = 1
		}
		if h.Giris[0] < 0 || h.Giris[1] < 0 || h.Giris[0] > h.Size || h.Giris[1] > h.Size {
			bad("haritalar.yaml: %s: giris haritanın içinde olmalı", h.Kod)
		}
		d.Maps = append(d.Maps, h)
		d.MapsByKod[h.Kod] = h
		d.MapsByID[h.ID] = h
	}
	if len(d.Maps) > 0 && d.Maps[0].ID != 1 {
		bad("haritalar.yaml: ilk harita (şehrin haritası) id: 1 olmalı")
	}
	for _, h := range d.Maps {
		for j := range h.Gecitler {
			g := &h.Gecitler[j]
			if g.X < 0 || g.Z < 0 || g.X > h.Size || g.Z > h.Size {
				bad("haritalar.yaml: %s: geçit haritanın dışında", h.Kod)
			}
			g.X += h.OffX
		}
		if h.PvP && len(h.Kamplar) != 2 {
			bad("haritalar.yaml: %s: PvP haritasının iki ırk kampı olmalı (kamplar: [[x, z], [x, z]])", h.Kod)
		}
		if !h.PvP && len(h.Kamplar) > 0 {
			bad("haritalar.yaml: %s: kamplar yalnız pvp: true haritada yazılır", h.Kod)
		}
		for _, c := range h.Kamplar {
			if c[0] < 0 || c[1] < 0 || c[0] > h.Size || c[1] > h.Size {
				bad("haritalar.yaml: %s: kamp haritanın dışında", h.Kod)
			}
		}
		if t := h.Tuccar; t != nil {
			if t.Ad == "" {
				t.Ad = "Tüccar"
			}
			if t.X < 0 || t.Z < 0 || t.X > h.Size || t.Z > h.Size {
				bad("haritalar.yaml: %s: tuccar haritanın dışında", h.Kod)
			}
			for _, m := range t.Mallar {
				if !slices.Contains(ItemTypes, m) {
					bad("haritalar.yaml: %s: tuccar.mallar içindeki %q tanınmıyor (olabilecekler: %s)", h.Kod, m, strings.Join(ItemTypes, ", "))
				}
			}
			t.X += h.OffX
		}
	}
}

// MapAt, dünya koordinatının bulunduğu harita (haritaların arasındaki boşlukta nil).
func (d *Data) MapAt(x, z float32) *Harita {
	for _, h := range d.Maps {
		if h.Contains(x, z) {
			return h
		}
	}
	return nil
}

// WorldMax, bütün haritaları içine alan dünyanın sağ üst köşesi.
func (d *Data) WorldMax() (float32, float32) {
	var mx, mz float32
	for _, h := range d.Maps {
		mx = max(mx, h.OffX+h.Size)
		mz = max(mz, h.Size)
	}
	return mx, mz
}

// validateSources, "kaynak" yazılı eşyaların sadece kendi kaynağından çıktığını denetler:
// kaynak: boss olan eşya sadece boss canavarlardan, kaynak: kutu olan sadece kutulardan düşebilir; ikisi de dükkânda satılmaz.
func (d *Data) validateSources(bad func(string, ...any)) {
	for _, it := range d.ItemOrder {
		switch it.Kaynak {
		case "", "boss", "kutu", "cark", "zindan", "magaza":
		default:
			bad("esyalar.yaml: %s: kaynak %q olamaz (boss, kutu, cark, zindan veya magaza)", it.Kod, it.Kaynak)
		}
		if err := it.Ozel.gecerli(); err != "" {
			bad("esyalar.yaml: %s: ozel: %s", it.Kod, err)
		}
		if it.Kaynak != "" && it.Dukkanda {
			bad("esyalar.yaml: %s: kaynak: %s olan eşya dükkânda satılamaz", it.Kod, it.Kaynak)
		}
	}
	// check, canavardan düşen bir eşyayı denetler.
	check := func(where string, boss bool, id string) {
		it := d.Items[id]
		if it == nil {
			return
		}
		switch {
		case it.Kaynak == "boss" && !boss:
			bad("%s: %s sadece bosslardan düşmeli (kaynak: boss)", where, id)
		case it.Kaynak == "kutu":
			bad("%s: %s sadece kutulardan çıkmalı (kaynak: kutu)", where, id)
		case it.Kaynak == "cark":
			bad("%s: %s sadece Şans Çarkı'ndan çıkmalı (kaynak: cark)", where, id)
		case it.Kaynak == "zindan":
			bad("%s: %s sadece zindan ödülünden çıkmalı (kaynak: zindan)", where, id)
		case it.Kaynak == "magaza":
			bad("%s: %s sadece mağazada satılmalı (kaynak: magaza)", where, id)
		}
	}
	pool := func(where string, boss bool, kod string) {
		if h := d.Pools[kod]; h != nil {
			for _, he := range h.Esyalar {
				check(where+" (havuz "+kod+")", boss, he.Esya)
			}
		}
	}
	for _, m := range d.MonsterOrder {
		where := "canavarlar.yaml: " + m.Kod
		for _, dr := range m.Dusenler {
			if dr.Havuz != "" {
				pool(where, m.Boss, dr.Havuz)
			} else {
				check(where, m.Boss, dr.Esya)
			}
		}
		for _, k := range m.Kesin {
			check(where, m.Boss, k.Esya)
		}
		if m.ListedenBir != nil {
			for _, sc := range m.ListedenBir.Secenekler {
				if sc.Havuz != "" {
					pool(where, m.Boss, sc.Havuz)
				} else {
					check(where, m.Boss, sc.Esya)
				}
			}
		}
	}
	for _, b := range d.Boxes {
		for _, r := range b.Icerik {
			for _, ic := range r.Items {
				if it := d.Items[ic.Item]; it != nil && it.Kaynak == "boss" {
					bad("kutular.yaml: %s: %s sadece bosslardan düşmeli (kaynak: boss)", b.Esya, it.Kod)
				} else if it != nil && it.Kaynak == "cark" {
					bad("kutular.yaml: %s: %s sadece Şans Çarkı'ndan çıkmalı (kaynak: cark)", b.Esya, it.Kod)
				} else if it != nil && it.Kaynak == "zindan" {
					bad("kutular.yaml: %s: %s sadece zindan ödülünden çıkmalı (kaynak: zindan)", b.Esya, it.Kod)
				}
			}
		}
	}
}
