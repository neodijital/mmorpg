package game

import "strconv"

// binlik: oyuncuya yazılan Gold miktarı, istemcideki gibi noktayla ayrılır (490000 → "490.000").
func binlik[T ~int | ~int32 | ~int64](n T) string {
	s := strconv.FormatInt(int64(n), 10)
	bas := 0
	if n < 0 {
		bas = 1
	}
	for i := len(s) - 3; i > bas; i -= 3 {
		s = s[:i] + "." + s[i:]
	}
	return s
}
