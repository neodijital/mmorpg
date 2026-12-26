package login

import (
	"fmt"
	"strings"
	"time"

	"mmo/internal/gamedata"
)

// Düello Sezonu'nun sitedeki bilgisi. Etkinlik listesinde (etkinlikler.yaml) değildir, kendi dosyası vardır: duello.yaml.
type siteDuello struct {
	Ad                       string
	MinSeviye                int32
	EnAzKisi, Yetenek        int
	MacDk, GirisDk           int
	Kayit                    string // "Pazartesi 00.00 - Salı 18.00"
	Turlar, YariFinal, Final string
	Galibiyet, Sira          string // ödüller
	Takvim                   []duelloOlay
}

// duelloOlay: haftalık takvimdeki satır.
type duelloOlay struct {
	gun  time.Weekday
	saat gamedata.DuelHM
	ad   string
}

func saatYazi(s gamedata.DuelHM) string { return fmt.Sprintf("%02d.%02d", s.H, s.M) }

func gunAdi(g time.Weekday) string {
	for _, x := range gunAdlari {
		if x.gun == g {
			return x.ad
		}
	}
	return ""
}

func duelloBilgisi(d *gamedata.Data) *siteDuello {
	c := d.Duel
	if c == nil || !c.Acik {
		return nil
	}
	an := func(g time.Weekday, s gamedata.DuelHM) string { return gunAdi(g) + " " + saatYazi(s) }
	esyalar := func(l []gamedata.ItemCount) string {
		var out []string
		for _, x := range l {
			ad := d.Items[x.Item].Ad
			if x.Count > 1 {
				ad = fmt.Sprintf("%d %s", x.Count, ad)
			}
			out = append(out, ad)
		}
		return strings.Join(out, " ve ")
	}
	u := &siteDuello{Ad: c.Ad, MinSeviye: c.MinSeviye, EnAzKisi: c.Kayit.EnAzKisi, Yetenek: len(c.Skiller),
		MacDk: (c.MacSn + 59) / 60, GirisDk: c.GirisSn / 60,
		// Sezon her zaman pazartesi 00.00'da açılır (game/duel.go → duelWeekStart).
		Kayit:     an(time.Monday, gamedata.DuelHM{}) + " - " + an(c.Kayit.BitisDay, c.Kayit.BitisTime),
		YariFinal: an(c.YariFinal.Weekday, c.YariFinal.Times[0]), Final: an(c.Final.Weekday, c.Final.Times[0]),
		Galibiyet: esyalar(c.WinItems)}
	u.Takvim = []duelloOlay{{time.Monday, gamedata.DuelHM{}, "Düello kaydı açılır"}, {c.Kayit.BitisDay, c.Kayit.BitisTime, "Düello kaydı kapanır"}}
	var gunler []string
	for _, a := range c.Aksamlar {
		gunler = append(gunler, gunAdi(a.Weekday))
		u.Takvim = append(u.Takvim, duelloOlay{a.Weekday, a.Times[0][0], "Düello turları"})
	}
	if len(gunler) > 0 {
		u.Turlar = strings.Join(gunler, ", ") + " akşamları, ilk maç " + saatYazi(c.Aksamlar[0].Times[0][0])
	}
	u.Takvim = append(u.Takvim, duelloOlay{c.YariFinal.Weekday, c.YariFinal.Times[0], "Düello yarı finali"},
		duelloOlay{c.Final.Weekday, c.Final.Times[0], "Düello finali"})
	var sira []string
	for i, l := range c.RankItems {
		sira = append(sira, []string{"Birinciye", "ikinciye", "üçüncüye"}[i]+" "+fmt.Sprint(l[0].Count)+" "+d.Items[l[0].Item].Ad)
	}
	u.Sira = strings.Join(sira, ", ")
	return u
}
