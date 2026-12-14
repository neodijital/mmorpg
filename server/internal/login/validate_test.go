package login

import "testing"

func TestValidCharacterName(t *testing.T) {
	ok := []string{"Ali", "Çağrı", "Işıl2", "ab", "Kahraman1234567"}
	bad := []string{"a", "1ali", "ali veli", "ali_", "", "çokuzunbirisimburadaaaa", "ad\u0000"}
	for _, n := range ok {
		if !ValidCharacterName(n) {
			t.Errorf("%q geçerli olmalı", n)
		}
	}
	for _, n := range bad {
		if ValidCharacterName(n) {
			t.Errorf("%q geçersiz olmalı", n)
		}
	}
}

func TestValidUsername(t *testing.T) {
	if !ValidUsername("oyuncu_01") || ValidUsername("ab") || ValidUsername("çağrı") || ValidUsername("a b c") {
		t.Fatal("kullanıcı adı kontrolü hatalı")
	}
}
