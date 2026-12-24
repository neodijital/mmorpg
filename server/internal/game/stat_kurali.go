package game

import (
	"fmt"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// Stat kuralı (oyun tarzları, Yavuz kararı 18.12.2026; kurgu 2; genel.yaml → stat):
//   - bir statın taban + otomatik + serbest toplamı stat_sinir'i geçemez (eşya bonusu sayılmaz),
//   - Kâhya'da Gold karşılığı puan sıfırlama (fiyat seviye² × sifirlama_katsayi),
//   - stat kuralı sürümü artınca eski kuralla dağıtılmış puanlar girişte bir kere bedava iade edilir.

// statTypes: StatInfo satırlarının sırası.
var statTypes = [4]pb.StatType{pb.StatType_STAT_STR, pb.StatType_STAT_DEX, pb.StatType_STAT_INT, pb.StatType_STAT_VIT}

func addToStat(s *gamedata.Stats, st pb.StatType, n int32) {
	switch st {
	case pb.StatType_STAT_STR:
		s.Guc += n
	case pb.StatType_STAT_DEX:
		s.Cev += n
	case pb.StatType_STAT_INT:
		s.Zeka += n
	case pb.StatType_STAT_VIT:
		s.Day += n
	}
}

func statOf(s gamedata.Stats, st pb.StatType) int32 {
	switch st {
	case pb.StatType_STAT_STR:
		return s.Guc
	case pb.StatType_STAT_DEX:
		return s.Cev
	case pb.StatType_STAT_INT:
		return s.Zeka
	case pb.StatType_STAT_VIT:
		return s.Day
	}
	return 0
}

// ownStats: eşyasız statlar (taban + otomatik + serbest); sınır buna uygulanır.
func ownStats(d *gamedata.Data, p *Player) gamedata.Stats {
	return d.BaseStats(p.Class, p.Level).Add(p.alloc)
}

// statRoom: o stata sınırı aşmadan basılabilecek en çok puan (serbest puan sayısına bakmaz).
func (w *World) statRoom(p *Player, st pb.StatType) int32 {
	return max(0, w.data.Genel.Stat.Sinir-statOf(ownStats(w.data, p), st))
}

// statPreview: her statın eşyasız değeri ve o stata 1 puan basılırsa savaş değerlerinin değişimi.
// Düello maçında nil (maçta puan dağıtılmaz).
func (w *World) statPreview(p *Player, mods statMods) []*pb.StatInfo {
	if p.duel != nil || p.bot != nil || p.inv == nil {
		return nil
	}
	d := w.data
	own := ownStats(d, p)
	out := make([]*pb.StatInfo, len(statTypes))
	for i, st := range statTypes {
		alloc := p.alloc
		addToStat(&alloc, st, 1)
		r := computeDerived(d, p.Class, p.Level, alloc, p.inv, mods)
		out[i] = &pb.StatInfo{
			Base: statOf(own, st), DAttack: r.Attack - p.dv.Attack, DArmor: r.Armor - p.dv.Armor,
			DMaxHp: r.MaxHP - p.dv.MaxHP, DMaxMp: r.MaxMP - p.dv.MaxMP, DCrit: float32(r.Crit - p.dv.Crit),
		}
	}
	return out
}

// handleStatReset: Kâhya'da Gold karşılığı bütün dağıtılmış puanları geri verir.
func (w *World) handleStatReset(p *Player) {
	d := w.data
	if p.duel != nil {
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "düello maçında puan sıfırlanamaz")
		return
	}
	if !w.nearNPC(p, d.Genel.Sehir.Kahya) {
		w.sendError(p, pb.ResultCode_ERR_OUT_OF_RANGE, d.Genel.Sehir.Kahya.Ad+"'e yaklaş")
		return
	}
	if p.alloc == (gamedata.Stats{}) {
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "dağıtılmış puanın yok")
		return
	}
	price := d.Genel.Stat.ResetPrice(p.Level)
	if p.gold < price {
		w.sendError(p, pb.ResultCode_ERR_NOT_ENOUGH_GOLD, fmt.Sprintf("puan sıfırlama %s Gold", binlik(price)))
		return
	}
	p.gold -= price
	p.alloc = gamedata.Stats{}
	w.recalc(p)
	p.dirty = true
	w.saveAsync(p)
	w.sendSystem(p, fmt.Sprintf("Puanların sıfırlandı (%s Gold). %d puanı yeniden dağıtabilirsin.", binlik(price), w.freePoints(p)))
}

// migrateStatRule: stat kuralı sürümü değiştiyse eski kuralla dağıtılmış bütün puanları bir kere bedava iade eder.
// Yeni karakter (fresh) doğrudan güncel sürümle başlar. Otomatik statlar seviye ve sınıftan hesaplandığı için
// kendiliğinden yeni kurala göre olur. Progress yüklendikten sonra çağrılır.
func (w *World) migrateStatRule(p *Player, fresh bool) {
	cur := w.data.Genel.Stat.Surum
	if p.progress.StatSurum >= cur {
		return
	}
	p.progress.StatSurum = cur
	p.dirty = true
	if fresh {
		return
	}
	had := p.alloc != (gamedata.Stats{})
	p.alloc = gamedata.Stats{}
	w.recalc(p)
	if had || w.freePoints(p) > 0 {
		p.pendingNotes = append(p.pendingNotes, fmt.Sprintf(
			"Stat kuralı değişti: statların yeniden hesaplandı ve %d serbest puanın bedava iade edildi. Karakter penceresinden yeniden dağıtabilirsin.",
			w.freePoints(p)))
	}
}
