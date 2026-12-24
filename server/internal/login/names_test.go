package login

import "testing"

// Ad tek alfabeden ve göründüğü gibi olmalı: başka alfabeden benzer harfle kimsenin yerine geçilmesin.
func TestNameLookalikes(t *testing.T) {
	for _, n := range []string{"Аli", "Αli", "Ａli", "\u212Aerem", "Yavu\u017F", "ali\u0301", "Ali٣", "аЯz"} {
		if ValidCharacterName(n) {
			t.Errorf("%q geçersiz olmalı", n)
		}
	}
	for _, n := range []string{"Çağrı", "İpek", "ığdır", "Иван", "José", "さくら"} {
		if !ValidCharacterName(n) {
			t.Errorf("%q geçerli olmalı", n)
		}
	}
}

func TestGMNameProtected(t *testing.T) {
	s := &Server{GMNames: []string{"Yavuz"}}
	for _, n := range []string{"Yavuz", "yavuz", "YAVUZ"} {
		if ayni, taklit := s.gmAdi(n); !ayni || taklit {
			t.Errorf("%q GM adının kendisi", n)
		}
	}
	for _, n := range []string{"Yavüz", "Yavuz1", "Yavuz99", "Yavu2", "Yаvuz", "Yávuz"} {
		if _, taklit := s.gmAdi(n); !taklit {
			t.Errorf("%q GM'i taklit ediyor", n)
		}
	}
	for _, n := range []string{"Yavuzhan", "Yakup", "Ali"} {
		if ayni, taklit := s.gmAdi(n); ayni || taklit {
			t.Errorf("%q serbest olmalı", n)
		}
	}
}

func TestEasyPasswords(t *testing.T) {
	for _, x := range [][2]string{{"mehmet", "Mehmet"}, {"ali", "123456"}, {"ali", "aaaaaa"}, {"ali", "QWERTY"}} {
		if !kolaySifre(x[0], x[1]) {
			t.Errorf("%v kolay sayılmalı", x)
		}
	}
	for _, x := range [][2]string{{"ali", "sifre123"}, {"bot1", "botsifre123"}, {"ali", "mavi kedi"}} {
		if kolaySifre(x[0], x[1]) {
			t.Errorf("%v kabul edilmeli", x)
		}
	}
}
