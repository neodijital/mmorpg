package game

import (
	"cmp"
	"fmt"
	"slices"
	"strings"
	"time"
	"unicode/utf8"

	"mmo/internal/pb"
	"mmo/internal/suzgec"
)

// Parti Ara (Menü → Parti → Parti Ara): "parti bulamıyorum" diyen oyuncu ilan koyar ya da listedekine katılır. Partisi
// olan yalnız liderse ilan koyar ve ilanına dokunan doğrudan partiye girer; partisi olmayanın ilanına dokunan ona davet
// yollar. Aynı ırk ve seviye farkı kuralları davettekiyle aynıdır. İlan bellekte durur: oyundan çıkınca, başka partiye
// girince, parti dolunca ya da boardTTL sonunda düşer.

const (
	boardTTL      = 2 * time.Hour
	boardNoteMax  = 60
	boardMaxShown = 50
)

type boardEntry struct {
	note string
	at   time.Time
}

func (w *World) handlePartyBoard(p *Player, req *pb.PartyBoardRequest) {
	switch req.Action {
	case pb.PartyBoardAction_BOARD_POST:
		w.boardPost(p, req.Note, time.Now())
	case pb.PartyBoardAction_BOARD_REMOVE:
		delete(w.board, p.char.ID)
	case pb.PartyBoardAction_BOARD_JOIN:
		w.boardJoin(p, req.CharacterId)
	}
	w.sendBoard(p)
}

// boardBlocked: oyuncu şu an ilan koyamıyorsa nedeni.
func (w *World) boardBlocked(p *Player) string {
	pt := w.partyOf(p)
	switch {
	case pt != nil && pt.leader != p.char.ID:
		return "Partinin ilanını lideri koyar."
	case pt != nil && len(pt.members) >= w.partyCfg().EnFazlaUye:
		return "Partin dolu."
	case inJungle(p) || p.castle != nil:
		return "Etkinlik sürerken ilan konmaz."
	}
	return ""
}

func (w *World) boardPost(p *Player, note string, now time.Time) {
	if why := w.boardBlocked(p); why != "" {
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, why)
		return
	}
	note = strings.Join(strings.Fields(strings.ToValidUTF8(note, "")), " ")
	switch {
	case utf8.RuneCountInString(note) > boardNoteMax:
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, fmt.Sprintf("ilan yazısı en fazla %d harf olabilir", boardNoteMax))
		return
	case note != "" && p.muteText(now) != "":
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "Sohbetin kapalıyken ilana yazı ekleyemezsin; yazısız ilan koyabilirsin.")
		return
	case suzgec.Reklam(note):
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "İlana site adresi, davet bağlantısı ve telefon numarası yazılamaz.")
		return
	}
	w.board[p.char.ID] = &boardEntry{note: suzgec.Yildizla(note), at: now}
}

func (w *World) boardJoin(p *Player, charID int64) {
	t := w.byChar[charID]
	if t == nil || w.board[charID] == nil || t.Faction != p.Faction {
		w.sendError(p, pb.ResultCode_ERR_NOT_FOUND, "Bu ilan artık yok.")
		return
	}
	if why := w.boardMismatch(p, t); why != "" {
		w.sendError(p, pb.ResultCode_ERR_INVALID_TARGET, why)
		return
	}
	if w.partyOf(t) == nil {
		w.handlePartyInvite(p, &pb.PartyInviteRequest{TargetId: t.ID})
		return
	}
	w.joinParty(p, t)
}

// levelRange, partiye katılabilecek seviyeler (partyLevelOK ile aynı kural).
func (w *World) levelRange(leader *Player) (lo, hi int32) {
	lo, hi = leader.Level, leader.Level
	if pt := w.partyOf(leader); pt != nil {
		for _, id := range pt.members {
			if m := w.byChar[id]; m != nil {
				lo, hi = min(lo, m.Level), max(hi, m.Level)
			}
		}
	}
	limit := w.partyCfg().EnFazlaSeviyeFarki
	if limit <= 0 {
		return 1, w.data.MaxLevel
	}
	return max(1, hi-limit), min(w.data.MaxLevel, lo+limit)
}

// boardMismatch: p bu ilana katılamıyorsa (ya da sahibini davet edemiyorsa) kısa nedeni.
func (w *World) boardMismatch(p, t *Player) string {
	pp, tp := w.partyOf(p), w.partyOf(t)
	switch {
	case t == p:
		return "Kendi ilanın"
	case blockedBy(t, p) || blockedBy(p, t):
		return "Katılamazsın"
	case pp != nil && tp != nil:
		return "Zaten partidesin"
	case pp != nil && pp.leader != p.char.ID:
		return "Daveti lider yollar"
	case inJungle(p) || inJungle(t) || !ally(p, t):
		return "Etkinlikte"
	case pp != nil && !w.partyLevelOK(pp, p, t), pp == nil && !w.partyLevelOK(tp, t, p):
		return "Seviye farkı fazla"
	}
	return ""
}

// sendBoard: katılabildiğin ilanlar önce, seviyesi yakın olan üstte.
func (w *World) sendBoard(p *Player) {
	if p.conn == nil {
		return
	}
	b := &pb.PartyBoard{PostBlocked: w.boardBlocked(p), MaxNote: boardNoteMax}
	if e := w.board[p.char.ID]; e != nil {
		b.Posted, b.Note = true, e.note
	}
	for id, e := range w.board {
		t := w.byChar[id]
		if t == nil || t == p || t.Faction != p.Faction || blockedBy(t, p) || blockedBy(p, t) {
			continue
		}
		lo, hi := w.levelRange(t)
		r := &pb.PartyBoardEntry{CharacterId: id, Name: t.Name, Class: t.Class, Level: t.Level, MapName: w.mapName(w.mapID(t.X, t.Z)),
			Members: 1, Note: e.note, MinLevel: lo, MaxLevel: hi, Blocked: w.boardMismatch(p, t)}
		if pt := w.partyOf(t); pt != nil {
			r.Members = int32(len(pt.members))
		}
		b.Entries = append(b.Entries, r)
	}
	uzak := func(e *pb.PartyBoardEntry) int32 { return max(e.Level-p.Level, p.Level-e.Level) }
	slices.SortFunc(b.Entries, func(x, y *pb.PartyBoardEntry) int {
		if (x.Blocked == "") != (y.Blocked == "") {
			if x.Blocked == "" {
				return -1
			}
			return 1
		}
		return cmp.Or(cmp.Compare(uzak(x), uzak(y)), cmp.Compare(x.CharacterId, y.CharacterId))
	})
	if len(b.Entries) > boardMaxShown {
		b.Entries = b.Entries[:boardMaxShown]
	}
	p.conn.Send(&pb.Envelope{Payload: &pb.Envelope_PartyBoard{PartyBoard: b}})
}

// sweepBoard: süresi dolan, sahibi çıkan, dolan ya da lideri değişen partinin ilanını kaldırır (saniyede bir).
func (w *World) sweepBoard(now time.Time) {
	for id, e := range w.board {
		p := w.byChar[id]
		pt := w.partyByChar[id]
		if p == nil || now.Sub(e.at) > boardTTL || pt != nil && (pt.leader != id || len(pt.members) >= w.partyCfg().EnFazlaUye) {
			delete(w.board, id)
		}
	}
}
