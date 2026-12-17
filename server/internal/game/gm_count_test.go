package game

import (
	"slices"
	"testing"
)

func TestGMCount(t *testing.T) {
	cases := []struct {
		in   []string
		n    int
		rest []string
		ok   bool
	}{
		{[]string{"tilsim", "x30"}, 30, []string{"tilsim"}, true},
		{[]string{"tilsim", "30x"}, 30, []string{"tilsim"}, true},
		{[]string{"tilsim", "×30"}, 30, []string{"tilsim"}, true},
		{[]string{"tilsim", "x", "30"}, 30, []string{"tilsim"}, true},
		{[]string{"can", "iksiri", "100"}, 100, []string{"can", "iksiri"}, true},
		{[]string{"sc", "99999"}, 10000, []string{"sc"}, true},
		{[]string{"30"}, 0, []string{"30"}, false},
		{[]string{"tilsim"}, 0, []string{"tilsim"}, false},
		{[]string{"ejder", "kilici"}, 0, []string{"ejder", "kilici"}, false},
	}
	for _, c := range cases {
		n, rest, ok := gmCount(c.in)
		if n != c.n || ok != c.ok || !slices.Equal(rest, c.rest) {
			t.Errorf("gmCount(%v) = %d %v %v; beklenen %d %v %v", c.in, n, rest, ok, c.n, c.rest, c.ok)
		}
	}
}
