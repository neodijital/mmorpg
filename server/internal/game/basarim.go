package game

// Başarımlar ve unvanlar (basarimlar.yaml), mevsim hediyesi (mevsim.yaml). Ödül yalnız puan ve unvandır: hiçbir yerde
// stat, Gold ya da eşya vermez. Sayıların çoğu zaten kayıtlıdır (görevler, Yaratık Defteri, arkadaşlar); kayıtlı
// olmayanlar BasarimProgress.Sayac'ta birikir. Oyuncu birkaç saniyede bir denetlenir.

import (
	"slices"
	"time"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
	"mmo/internal/store"
)

// BasarimProgress, oyuncunun başarımları (Progress içinde, veritabanında JSON).
type BasarimProgress struct {
	Adim  map[string]int   `json:"adim,omitempty"`  // başarım kodu → tamamlanan basamak
	Sayac map[string]int64 `json:"sayac,omitempty"` // olcu → sayı
	Unvan string           `json:"unvan,omitempty"` // seçtiği unvan
	Giris string           `json:"giris,omitempty"` // giriş günü en son sayılan oyun günü
}

const basarimAra = 3 // saniye: bir oyuncu bu kadar saniyede bir denetlenir

func (pr *Progress) basarim() *BasarimProgress {
	if pr.Basarim == nil {
		pr.Basarim = &BasarimProgress{}
	}
	b := pr.Basarim
	if b.Adim == nil {
		b.Adim = map[string]int{}
	}
	if b.Sayac == nil {
		b.Sayac = map[string]int64{}
	}
	return b
}

// basarimSay, olcu sayacını n artırır.
func (p *Player) basarimSay(olcu string, n int64) {
	if p.bot == nil && p.progress != nil {
		p.progress.basarim().Sayac[olcu] += n
	}
}

// basarimEn, olcu'nün en yüksek değerini saklar.
func (p *Player) basarimEn(olcu string, v int64) {
	if p.bot == nil && p.progress != nil {
		if b := p.progress.basarim(); v > b.Sayac[olcu] {
			b.Sayac[olcu] = v
		}
	}
}

// basarimDegerleri, oyuncunun bütün ölçülerinin şimdiki değeri.
func (w *World) basarimDegerleri(p *Player, now time.Time) map[string]int64 {
	v := map[string]int64{}
	for k, n := range p.progress.basarim().Sayac {
		v[k] = n
	}
	kills := w.beasts(p)
	for kod, n := range kills {
		v[gamedata.OlcuKesim] += int64(n)
		if m := w.data.Monsters[kod]; m != nil && m.Boss {
			v[gamedata.OlcuBoss] += int64(n)
		} else if m != nil && m.Bekci {
			v[gamedata.OlcuBekci] += int64(n)
		}
	}
	v[gamedata.OlcuTur] = int64(len(kills))
	v[gamedata.OlcuSeviye] = int64(p.Level)
	v[gamedata.OlcuGorev] = int64(len(p.progress.mapQuests().Done))
	have, _ := w.shardCount(p)
	v[gamedata.OlcuMuhur] = int64(have)
	v[gamedata.OlcuArkadas] = int64(len(p.friends))
	v[gamedata.OlcuBinek] = int64(len(p.progress.Binildi))
	v[gamedata.OlcuSaat] = p.playSeconds(now) / 3600
	return v
}

// updateBasarimlar, oyuncuları sırayla denetler (saniyede bir çağrılır).
func (w *World) updateBasarimlar(now time.Time) {
	for _, p := range w.players {
		if p.bot != nil || p.gm || p.conn == nil || !p.ready || p.duel != nil || int64(p.ID)%basarimAra != now.Unix()%basarimAra {
			continue
		}
		w.basarimKontrol(p, now)
		w.mevsimHediyesi(p, now)
	}
}

// basarimKontrol, yeni tamamlanan basamakları yazar ve oyuncuya bildirir. Başarımlardan önce de oynamış karakterde ilk
// denetim geçmişi sessizce sayar; ekranı onlarca kutlama kaplamasın.
func (w *World) basarimKontrol(p *Player, now time.Time) {
	ilk := p.progress.Basarim == nil || p.progress.Basarim.Giris == ""
	b := p.progress.basarim()
	if gun := w.gameDay(now); b.Giris != gun {
		b.Giris = gun
		b.Sayac[gamedata.OlcuGiris]++
	}
	if pv := p.progress.PvP; pv != nil {
		p.basarimEn(gamedata.OlcuPvPPuan, pv.Total)
	}
	v := w.basarimDegerleri(p, now)
	yeni := 0
	for i := range w.data.Basarimlar {
		d := &w.data.Basarimlar[i]
		for n := b.Adim[d.Kod]; n < len(d.Adimlar) && v[d.Olcu] >= d.Adimlar[n].N; n++ {
			b.Adim[d.Kod] = n + 1
			yeni++
			if !ilk {
				p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_AchievementUnlocked{
					AchievementUnlocked: &pb.AchievementUnlocked{Id: d.Kod, Step: int32(n + 1)}}})
			}
		}
	}
	if ilk && yeni > 0 {
		w.sendSystem(p, "Bugüne kadar yaptıkların Başarımlar'a işlendi (Menü → Görevler → Başarımlar).")
	}
}

// basarimUnvanlari, oyuncunun kazandığı unvanlar (basarimlar.yaml sırasıyla).
func (w *World) basarimUnvanlari(p *Player) []string {
	var out []string
	b := p.progress.basarim()
	for i := range w.data.Basarimlar {
		d := &w.data.Basarimlar[i]
		for n := 0; n < min(b.Adim[d.Kod], len(d.Adimlar)); n++ {
			if u := d.Adimlar[n].Unvan; u != "" {
				out = append(out, u)
			}
		}
	}
	return out
}

func (w *World) sendBasarimlar(p *Player, now time.Time) {
	w.basarimKontrol(p, now)
	b := p.progress.basarim()
	v := w.basarimDegerleri(p, now)
	l := &pb.AchievementList{Titles: w.basarimUnvanlari(p), Title: b.Unvan, FixedTitle: w.playerTitle(p.char.ID, now)}
	for i := range w.data.Basarimlar {
		d := &w.data.Basarimlar[i]
		n := min(b.Adim[d.Kod], len(d.Adimlar))
		l.Entries = append(l.Entries, &pb.AchievementProgress{Id: d.Kod, Value: v[d.Olcu], StepsDone: int32(n)})
		for _, a := range d.Adimlar[:n] {
			l.Points += a.Puan
		}
	}
	p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_AchievementList{AchievementList: l}})
}

func (w *World) handleTitleSelect(p *Player, req *pb.TitleSelectRequest) {
	now := time.Now()
	if req.Title != "" && !slices.Contains(w.basarimUnvanlari(p), req.Title) {
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "bu unvanı henüz kazanmadın")
		return
	}
	p.progress.basarim().Unvan = req.Title
	w.refreshTitle(p.char.ID)
	w.sendBasarimlar(p, now)
}

// shownTitle: adın altında görünen unvan. Haftanın PvP ve kale unvanı geçicidir, seçilenin önüne geçer. Artık
// kazanılmış sayılmayan (basarimlar.yaml'dan çıkan) unvan gösterilmez.
func (w *World) shownTitle(p *Player, now time.Time) string {
	if t := w.playerTitle(p.char.ID, now); t != "" || p.progress == nil || p.progress.Basarim == nil {
		return t
	}
	if u := p.progress.Basarim.Unvan; u != "" && slices.Contains(w.basarimUnvanlari(p), u) {
		return u
	}
	return ""
}

// mevsimHediyesi, mevsim.yaml'daki hediye günlerinde karaktere bir kez posta yollar. Hediyenin verildiği, postayla aynı
// veritabanı işleminde yazılır: sunucu o anda kapansa da iki kez gitmez.
func (w *World) mevsimHediyesi(p *Player, now time.Time) {
	for i := range w.data.Mevsimler {
		m := &w.data.Mevsimler[i]
		key := m.HediyeAnahtari(now.In(istanbul))
		if key == "" || p.Level < m.Hediye.EnAzSeviye || slices.Contains(p.progress.Hediyeler, key) {
			continue
		}
		p.progress.Hediyeler = append(p.progress.Hediyeler, key)
		var items []store.MailItem
		for kod, n := range m.Hediye.Esyalar {
			items = append(items, store.MailItem{ID: kod, Count: n})
		}
		slices.SortFunc(items, func(a, b store.MailItem) int {
			if a.ID < b.ID {
				return -1
			}
			return 1
		})
		op := &store.MarketOp{Chars: []*store.Character{w.snapshot(p)}}
		w.systemMailItems(op, p.char.ID, m.Hediye.Gonderen, m.Hediye.Konu, m.Hediye.Mesaj, 0, items, now)
		w.saver.Market(op)
		w.log.Info("mevsim hediyesi", "oyuncu", p.Name, "mevsim", key)
	}
}
