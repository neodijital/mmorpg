package login

import (
	"strings"
	"unicode"
	"unicode/utf8"

	"golang.org/x/text/unicode/norm"
)

// ValidCharacterName: 2-16 harf/rakam; Türkçe harfler dahil her dilden harf olabilir, boşluk ve sembol olmaz,
// rakamla başlayamaz. Harflerin hepsi aynı alfabeden olmalı ve görünüşü başka harfe eşit özel biçimler (tam genişlikte
// "Ａ", Kelvin "K") kullanılamaz: yoksa "Аli" (Kiril А) adıyla "Ali"nin yerine geçilebilirdi.
func ValidCharacterName(n string) bool {
	count := utf8.RuneCountInString(n)
	if count < 2 || count > 16 || !utf8.ValidString(n) || !norm.NFKC.IsNormalString(n) {
		return false
	}
	var script *unicode.RangeTable
	for i, r := range n {
		if r >= '0' && r <= '9' {
			if i == 0 {
				return false
			}
			continue
		}
		if !unicode.IsLetter(r) {
			return false
		}
		s := scriptOf(r)
		if s == nil || script != nil && s != script {
			return false
		}
		script = s
	}
	return true
}

// scripts: adlarda kullanılabilen alfabeler. Japonca (kanji + kana) ve Korece tek alfabe sayılır.
var scripts = []*unicode.RangeTable{unicode.Latin, unicode.Cyrillic, unicode.Greek, unicode.Arabic, unicode.Hebrew,
	unicode.Armenian, unicode.Georgian, unicode.Devanagari, unicode.Thai}

func scriptOf(r rune) *unicode.RangeTable {
	if unicode.In(r, unicode.Han, unicode.Hiragana, unicode.Katakana, unicode.Hangul) {
		return unicode.Han
	}
	for _, s := range scripts {
		if unicode.Is(s, r) {
			return s
		}
	}
	return nil
}

// benzer: Latin harfine benzeyen Kiril ve Yunan harfleri, süslü ı ve l/I karışıklığı (küçük harfe çevrildikten sonra).
var benzer = strings.NewReplacer(
	"а", "a", "в", "b", "е", "e", "ё", "e", "к", "k", "м", "m", "н", "h", "о", "o", "р", "p", "с", "c", "т", "t",
	"у", "y", "ү", "y", "х", "x", "ѕ", "s", "і", "i", "ї", "i", "ј", "j", "ԁ", "d", "ѵ", "v", "ԝ", "w", "г", "r", "и", "u", "з", "z",
	"α", "a", "β", "b", "ε", "e", "ζ", "z", "η", "n", "ι", "i", "κ", "k", "μ", "m", "ν", "v", "ο", "o", "ρ", "p",
	"τ", "t", "υ", "y", "χ", "x", "ω", "w",
	"ı", "i", "l", "i", "ø", "o", "đ", "d", "ł", "i", "ʏ", "y", "ᴀ", "a", "ᴠ", "v", "ᴜ", "u", "ᴢ", "z", "ɑ", "a", "ʋ", "v",
	"0", "o", "1", "i", "5", "s", "2", "z", "3", "e", "4", "a")

// iskelet, adın "göze nasıl göründüğü": aksanlar atılır, benzer harfler ve rakamlar eşlenir.
func iskelet(n string) string {
	var b strings.Builder
	for _, r := range norm.NFKD.String(strings.ToLower(n)) {
		if !unicode.Is(unicode.Mn, r) {
			b.WriteRune(r)
		}
	}
	return benzer.Replace(b.String())
}

// gmAdi: ad, GM adlarından biriyle aynı (büyük/küçük harf farkı dışında) mı; taklit: ona benziyor mu ("Yavüz", "Yavuz1").
// Sondaki rakam ve tekrar sayılmaz.
func (s *Server) gmAdi(name string) (ayni, taklit bool) {
	sk := iskelet(strings.TrimRight(name, "0123456789"))
	for _, g := range s.GMNames {
		if strings.EqualFold(g, name) {
			return true, false
		}
		if sk == iskelet(g) || iskelet(name) == iskelet(g) {
			taklit = true
		}
	}
	return false, taklit
}
