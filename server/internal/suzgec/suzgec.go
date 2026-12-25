// Package suzgec: herkese açık yazıların süzgeci. Küfürleri yıldızlar, reklamı (site adresi, telefon numarası) ayıklar,
// uygunsuz ya da yetkili taklidi yapan adları reddeder. Oyun ve login sunucusu aynı kuralları kullanır.
package suzgec

import (
	"regexp"
	"strings"
	"unicode"
	"unicode/utf8"
)

// tam: kelimenin tamamı eşleşirse; kok: kelime bununla başlıyorsa. "sık", "sıkıldım", "ama", "pic", "yaralı" gibi sıradan
// kelimeler yakalanmamalı; bu yüzden kısa ve iki anlamlı olanlar ("sik") listede yok. Yeni kelime eklerken testteki
// zararsız cümlelere bak.
var (
	tam = set("amk", "aq", "amq", "amcık", "amcik", "piç", "piçi", "piçler", "piçsin", "sikik", "göt", "ibne", "ibneler",
		"oç", "yarrak")
	// İngilizce: büyük harfli I küçültülünce ı olur ("BITCH" → "bıtch"), bunlar ı → i çevrilerek aranır. Türkçe
	// listede ı ile i ayrı harftir ("sıktır" küfür değil).
	ingilizce = set("fuck", "fucker", "fucking", "motherfucker", "bitch", "bitches", "asshole", "cunt", "nigger", "nigga", "faggot")
	kok       = []string{"orospu", "siktir", "sikeyim", "sikerim", "sikeri", "sikiyim", "sikiş", "sikicem", "sikecem", "sikeceğ",
		"amınakoy", "aminakoy", "amınıs", "yarrağ", "gavat", "kahpe", "puşt", "pezeven", "götveren", "götünü"}
	// ikili: art arda iki kelime.
	ikili = map[string][]string{
		"amına": {"koy", "sok"}, "amina": {"koy"}, "anasını": {"sik"}, "ananı": {"sik"}, "anani": {"sik"},
	}
	// Adres: http, www ya da bilinen uzantıyla biten ad. "+5.kademe" ya da "geldim.com" dışındaki noktalar geçer.
	adres = regexp.MustCompile(`(?i)(https?://|\bwww\.|\bt\.me/|\bwa\.me/|discord\.gg/|[a-z0-9çğıöşü-]{2,}\s?\.\s?(com|net|org|shop|store|xyz|info|online|site|gg|club)\b)`)
	// Telefon: 05xx xxx xx xx ve +90 biçimleri. Gold fiyatları (5000000, 5.000.000) eşleşmez.
	telefon = regexp.MustCompile(`(\+90|\b0)[\s-]?5\d{2}[\s-]?\d{3}[\s-]?\d{2}[\s-]?\d{2}\b`)
)

func set(w ...string) map[string]bool {
	m := make(map[string]bool, len(w))
	for _, x := range w {
		m[x] = true
	}
	return m
}

func kucult(s string) string {
	return strings.ToLower(strings.NewReplacer("İ", "i", "I", "ı").Replace(s))
}

func kotu(w string) bool {
	if tam[w] || ingilizce[strings.ReplaceAll(w, "ı", "i")] {
		return true
	}
	for _, k := range kok {
		if strings.HasPrefix(w, k) {
			return true
		}
	}
	return false
}

type kelime struct{ bas, son int }

func kelimeler(s string) []kelime {
	var out []kelime
	bas := -1
	for i, r := range s {
		if unicode.IsLetter(r) || unicode.IsDigit(r) {
			if bas < 0 {
				bas = i
			}
		} else if bas >= 0 {
			out = append(out, kelime{bas, i})
			bas = -1
		}
	}
	if bas >= 0 {
		out = append(out, kelime{bas, len(s)})
	}
	return out
}

// Yildizla, küfürleri aynı uzunlukta yıldıza çevirir; metnin kalanı değişmez.
func Yildizla(s string) string {
	ks := kelimeler(s)
	sil := make([]bool, len(ks))
	onceki := ""
	for i, k := range ks {
		w := kucult(s[k.bas:k.son])
		if kotu(w) {
			sil[i] = true
		}
		for _, d := range ikili[onceki] {
			if strings.HasPrefix(w, d) {
				sil[i-1], sil[i] = true, true
			}
		}
		onceki = w
	}
	var b strings.Builder
	at := 0
	for i, k := range ks {
		if !sil[i] {
			continue
		}
		b.WriteString(s[at:k.bas])
		b.WriteString(strings.Repeat("*", utf8.RuneCountInString(s[k.bas:k.son])))
		at = k.son
	}
	if at == 0 {
		return s
	}
	b.WriteString(s[at:])
	return b.String()
}

// Reklam: metinde site adresi, davet bağlantısı ya da telefon numarası var mı.
func Reklam(s string) bool { return adres.MatchString(s) || telefon.MatchString(s) }

// AdUygun: karakter ya da klan adı olabilir mi. Küfürlü adlar ve oyuncuyu kandırmaya yarayan yetkili adları olmaz.
func AdUygun(ad string) bool {
	k := kucult(ad)
	if Yildizla(ad) != ad {
		return false
	}
	for _, w := range kok { // "xOrospux" gibi: adlarda boşluk olmadığı için içinde de aranır
		if strings.Contains(k, w) {
			return false
		}
	}
	d := strings.NewReplacer("ı", "i", "ö", "o", "ü", "u", "ş", "s", "ç", "c", "ğ", "g").Replace(k)
	for _, y := range []string{"admin", "yonetici", "moderator", "gamemaster", "oyunyoneticisi", "destekekibi", "elvoras", "diyarlar"} {
		if strings.HasPrefix(d, y) {
			return false
		}
	}
	switch d {
	case "gm", "sistem", "destek", "duyuru", "sunucu", "system", "support", "server":
		return false
	}
	// "GMAhmet", "GM1": büyük harfli GM öneki. "Gmail" ya da "gmrah" serbest.
	if r := []rune(ad); len(r) > 2 && string(r[:2]) == "GM" && !unicode.IsLower(r[2]) {
		return false
	}
	return true
}
