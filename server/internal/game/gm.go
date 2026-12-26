package game

// Oyun yöneticisi (GM) karakterleri, test için (genel.yaml → gm.karakterler):
//   - girişte en üst seviyeye çıkar ve bütün binekleri öğrenir,
//   - her eşyayı sınıf ve seviye sınırına bakmadan takabilir,
//   - sohbette /gm komutlarını kullanır (komutlar sohbete gitmez, yalnız GM'e yanıt döner).
// GM olmayan biri bu komutları yazarsa normal sohbet satırı gibi gider.

import (
	"fmt"
	"math"
	"slices"
	"strconv"
	"strings"
	"time"

	"mmo/internal/gamedata"
)

// trFold, Türkçe harfleri sadeleştirip küçültür: "Kılıç" → "kilic". Aramada büyük harf ve şapka/nokta farkı olmasın.
var trFolder = strings.NewReplacer(
	"İ", "i", "I", "i", "ı", "i", "Ş", "s", "ş", "s", "Ğ", "g", "ğ", "g",
	"Ü", "u", "ü", "u", "Ö", "o", "ö", "o", "Ç", "c", "ç", "c", "Â", "a", "â", "a", "Î", "i", "î", "i", "Û", "u", "û", "u")

func trFold(s string) string { return strings.ToLower(trFolder.Replace(s)) }

// isGMName: yalnız büyük/küçük harf farkı yok sayılır. Karakter adları da veritabanında böyle tektir (lower(name));
// Türkçe harfler sadeleştirilseydi (trFold) "Yavüz" adını alan herkes GM olurdu.
func (w *World) isGMName(name string) bool {
	n := strings.ToLower(name)
	for _, g := range w.data.Genel.GM.Karakterler {
		if strings.ToLower(g) == n {
			return true
		}
	}
	return false
}

// applyGM, GM karakterini girişte en üst seviyeye çıkarır ve bütün binekleri öğretir.
func (w *World) applyGM(p *Player) {
	if !p.gm {
		return
	}
	if p.Level < w.data.MaxLevel {
		p.Level = w.data.MaxLevel
		p.exp = 0
		w.recalc(p)
		p.HP, p.MP = p.MaxHP, p.dv.MaxMP
	}
	now := time.Now()
	for _, m := range w.data.Binek.Order { // kullandığı süreli eşya işlerken kalıcısı verilmez: süre denenebilsin
		if !slices.Contains(p.progress.Mounts, m.Kod) && w.timedUntil(p, timedMount, m.Kod, now).IsZero() {
			p.progress.Mounts = append(p.progress.Mounts, m.Kod)
		}
	}
	for _, c := range w.data.Binek.CompOrder {
		if !slices.Contains(p.progress.Yardimcilar, c.Kod) && w.timedUntil(p, timedComp, c.Kod, now).IsZero() {
			p.progress.Yardimcilar = append(p.progress.Yardimcilar, c.Kod)
		}
	}
	p.dirty, p.stateDirty, p.mountDirty = true, true, true
	w.log.Info("GM girdi", "isim", p.Name, "seviye", p.Level)
}

const gmHelp = `GM komutları:
/ver silah — bütün silahlar (çanta dolunca /temizle yazıp tekrarla, sıradakiler gelir)
/ver silah buyucu — bir sınıfın silahları (savasci, cevik, buyucu, saglikci)
/ver unique — boss/kutu silahları ve eşyaları
/ver zirh | kask | eldiven | cizme | yuzuk | kupe | kemer | kolye
/ver ejder — adında "ejder" geçenler; /ver can iksiri 100 ya da /ver tılsım x30 — sona adet yazılırsa o kadar verir
/ver sc 100 — Atak, Defans ve Can SC (buff parşömeni) 100'er tane
/temizle — çantayı boşaltır (takılı eşyalar kalır)
/gold 1000000 — Gold'u ayarlar
/elmas 1000 — hesabına mağaza parası ekler (eksi sayı düşürür); mağaza kapalıyken de GM görür ve dener
/full — can ve manayı doldurur
/olmez — ölümsüzlüğü açar, kapatır (canın bitince dolar; oyundan çıkınca kapanır)
/hazine — hazine haritası verir; /hazine kadim, /hazine git (yerine ışınlar), /hazine yen (nöbetçileri düşürür)
/sandik — önüne senin bir sandık düşürür (peri toplamasını denemek için)
/bot — PvP haritasında 60. seviye test botları (/bot yardim)
/etkinlik jungle 20 — etkinliği (kodu: etkinlikler.yaml) 20 sn sonra başlatır; duyuru hemen gider
/kale 30 — 30 sn sonra botlarla Kale Savaşı denemesi (/kale: ayrıntı)
/zindan — zindandaysan açık odanın yaratıklarını öldürür (boss odasında boss'u)
/kule — Nöbet Kulesi'ndeysen açık katı temizler; /kule 15 — 15. kata atlar
/klanxp 5000 — klanına XP ekler (eksi sayı düşürür); /klanpara 1000 — klan paranı ayarlar`

// handleGMCommand, GM'in sohbet komutunu işler. Komut değilse ya da oyuncu GM değilse false döner.
func (w *World) handleGMCommand(p *Player, text string) bool {
	if !p.gm || !strings.HasPrefix(text, "/") {
		return false
	}
	if w.handleModCommand(p, text) {
		w.log.Info("GM komutu", "isim", p.Name, "komut", text)
		return true
	}
	fields := strings.Fields(trFold(text))
	cmd, args := fields[0], fields[1:]
	switch cmd {
	case "/gm", "/yardim":
		w.sendSystem(p, gmHelp+modHelp)
	case "/ver":
		w.gmGive(p, args)
	case "/bot", "/botlar":
		w.handleBotCommand(p, args)
	case "/etkinlik":
		w.gmStartEvent(p, args)
	case "/kale":
		w.gmCastle(p, args)
	case "/zindan":
		w.gmZindan(p)
	case "/kule":
		w.gmKule(p, args)
	case "/hazine":
		w.gmHazine(p, args)
	case "/botsil":
		w.handleBotCommand(p, []string{"sil"})
	case "/temizle":
		n := 0
		for i := range p.inv.Slots {
			if p.inv.Slots[i].ID != "" {
				p.inv.Slots[i] = Slot{}
				n++
			}
		}
		p.invDirty = true
		w.sendSystem(p, fmt.Sprintf("Çanta boşaltıldı (%d yuva).", n))
	case "/klanxp", "/klanpara":
		if len(args) != 1 {
			w.sendSystem(p, "Kullanım: "+cmd+" 1000")
			return true
		}
		n, err := strconv.ParseInt(args[0], 10, 64)
		if err != nil {
			w.sendSystem(p, "Geçersiz miktar.")
			return true
		}
		w.gmClan(p, cmd, n)
	case "/gold":
		if len(args) != 1 {
			w.sendSystem(p, "Kullanım: /gold 1000000")
			return true
		}
		g, err := strconv.ParseInt(args[0], 10, 64)
		if err != nil || g < 0 {
			w.sendSystem(p, "Geçersiz miktar.")
			return true
		}
		p.gold = min(g, 2_000_000_000)
		p.stateDirty = true
		w.sendSystem(p, fmt.Sprintf("Gold: %d", p.gold))
	case "/elmas":
		w.gmStore(p, args)
	case "/olmez":
		if p.olmez = !p.olmez; p.olmez {
			w.sendSystem(p, "Ölümsüzlük açık.")
		} else {
			w.sendSystem(p, "Ölümsüzlük kapalı.")
		}
	case "/full":
		p.HP, p.MP = p.MaxHP, p.dv.MaxMP
		p.hpDirty, p.stateDirty = true, true
	case "/sandik":
		// Önünde 6 m'de, içinde biraz Gold ve iksir olan kendi sandığı.
		yaw := float64(p.Yaw) * math.Pi / 180
		m := &Monster{Entity: Entity{X: p.X + float32(math.Sin(yaw))*6, Z: p.Z + float32(math.Cos(yaw))*6, Yaw: p.Yaw}}
		w.dropChest(p, m, 25+w.rng.Int64N(50), []gamedata.ItemCount{{Item: "kucuk_can_iksiri", Count: 2}})
	default:
		return false
	}
	w.log.Info("GM komutu", "isim", p.Name, "komut", text)
	return true
}

// gmMatch, eşya aranan kelimelerin hepsine uyuyor mu. Bir kelime şunlardan birine uyar: eşya türü (silah, zirh...),
// sınıf (savasci, cevik, buyucu, saglikci), "unique"/"boss", "nadir", ya da eşyanın kodunda/adında geçen parça.
func gmMatch(it *gamedata.Item, words []string) bool {
	name, kod := trFold(it.Ad), trFold(it.Kod)
	for _, wd := range words {
		ok := wd == it.Tur || slices.Contains(it.Siniflar, wd) ||
			((wd == "unique" || wd == "boss") && (it.Unique || it.Kaynak != "")) ||
			(wd == "nadir" && it.Nadir) ||
			strings.Contains(name, wd) || strings.Contains(kod, wd)
		if !ok {
			return false
		}
	}
	return true
}

// gmCount, /ver komutunun sonundaki adedi ayırır: "30", "x30", "30x", "×30", "*30" ya da "x 30".
// Adetten önce en az bir arama kelimesi kalmalı. Adet 1..10000 arasına çekilir.
func gmCount(args []string) (int, []string, bool) {
	if len(args) < 2 {
		return 0, args, false
	}
	last := args[len(args)-1]
	rest := args[:len(args)-1]
	if len(args) >= 3 && slices.Contains([]string{"x", "×", "*"}, args[len(args)-2]) {
		rest = args[:len(args)-2]
	}
	for _, pre := range []string{"x", "×", "*"} {
		last = strings.TrimPrefix(last, pre)
		last = strings.TrimSuffix(last, pre)
	}
	n, err := strconv.Atoi(last)
	if err != nil {
		return 0, args, false
	}
	return min(max(n, 1), 10000), rest, true
}

func (w *World) gmGive(p *Player, args []string) {
	if len(args) == 0 {
		w.sendSystem(p, gmHelp)
		return
	}
	count := 1
	if n, rest, ok := gmCount(args); ok {
		count, args = n, rest
	}
	var found []*gamedata.Item
	for _, it := range w.data.ItemOrder {
		if trFold(it.Kod) == strings.Join(args, "_") { // tam kod yazıldıysa yalnız o
			found = []*gamedata.Item{it}
			break
		}
		if gmMatch(it, args) {
			found = append(found, it)
		}
	}
	if len(found) == 0 {
		w.sendSystem(p, "Eşya bulunamadı: "+strings.Join(args, " "))
		return
	}
	// Birden çok eşya bulunduysa aynı arama tekrarlanınca daha önce verilenler atlanır: çanta dolunca
	// /temizle + aynı komut sıradakileri getirir. Hepsi verildiyse baştan başlar.
	q := strings.Join(args, " ")
	if q != p.gmQuery || len(found) == 1 {
		p.gmQuery, p.gmGiven = q, map[string]bool{}
	}
	if !slices.ContainsFunc(found, func(it *gamedata.Item) bool { return !p.gmGiven[it.Kod] }) {
		clear(p.gmGiven)
	}
	given, left := 0, 0
	for _, it := range found {
		if p.gmGiven[it.Kod] {
			continue
		}
		if p.inv.Add(w.data, it.Kod, count) > 0 {
			given++
			p.gmGiven[it.Kod] = true
		} else {
			left++
		}
	}
	p.invDirty = true
	msg := fmt.Sprintf("%d eşya verildi (bulunan: %d)", given, len(found))
	if count > 1 {
		msg = fmt.Sprintf("%d eşya, her birinden %d tane verildi (bulunan: %d)", given, count, len(found))
	}
	if left > 0 {
		msg += fmt.Sprintf(". %d tanesi sığmadı: /temizle yazıp komutu tekrarla, sıradakiler gelir", left)
	}
	w.sendSystem(p, msg+".")
}

// gmStartEvent: "/etkinlik <kod> [sn]": saatini beklemeden etkinliği sn saniye sonra (varsayılan 20) başlatır.
func (w *World) gmStartEvent(p *Player, args []string) {
	if len(args) == 0 {
		w.sendSystem(p, "Kullanım: /etkinlik jungle 20")
		return
	}
	ev := w.eventByCode(args[0])
	if ev == nil {
		w.sendSystem(p, "Böyle bir etkinlik yok: "+args[0])
		return
	}
	if ev.phase != evIdle {
		w.sendSystem(p, ev.cfg.Ad+" zaten sürüyor.")
		return
	}
	sec := 20
	if len(args) > 1 {
		if v, err := strconv.Atoi(args[1]); err == nil && v >= 0 {
			sec = v
		}
	}
	ev.testSoon, ev.warned = false, false
	ev.next = time.Now().Add(time.Duration(sec) * time.Second)
	w.sendSystem(p, fmt.Sprintf("%s %d sn sonra başlayacak.", ev.cfg.Ad, sec))
}
