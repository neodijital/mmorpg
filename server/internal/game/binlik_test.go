package game

import "testing"

func TestBinlik(t *testing.T) {
	for n, want := range map[int64]string{0: "0", 950: "950", 1000: "1.000", 490000: "490.000", 48530000: "48.530.000", -999: "-999", -1000: "-1.000"} {
		if got := binlik(n); got != want {
			t.Errorf("binlik(%d) = %q, beklenen %q", n, got, want)
		}
	}
}
