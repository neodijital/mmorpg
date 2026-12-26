package game

// İstek sınırı: netx bağlantı başına saniyede 50 pakete izin verir (hareket ve dövüş için). Bazı istekler ise sunucuya
// pahalıdır (pazarda arama bütün ilanları sıralar) ya da başka oyuncunun ekranına pencere açar (davetler). Hileli bir
// istemci bunları saniyede 50 kez yollayıp sunucuyu yavaşlatabilir, birini davet yağmuruna tutabilirdi. Burada her
// oyuncunun iki ayrı hakkı vardır: hak birikir, bitince istek işlenmez ve oyuncuya kısa bir uyarı gider. Sınırlar
// elle oynayan birinin ulaşamayacağı kadar geniştir.

import (
	"time"

	"mmo/internal/pb"
)

type istekTuru int

const (
	istekSerbest istekTuru = iota
	istekSorgu             // liste ve pencere istekleri
	istekSosyal            // başkasına pencere açan ya da veritabanına yazan istekler
)

// istekSinir: en çok biriken hak ve saniyede dolan hak.
var istekSinir = map[istekTuru]struct{ en, sn float64 }{
	istekSorgu:  {30, 6},
	istekSosyal: {8, 0.5},
}

const istekUyariAra = 3 * time.Second

type istekSayaci struct {
	kalan map[istekTuru]float64
	son   time.Time
	uyari time.Time
}

func istekTuruOf(payload any) istekTuru {
	switch m := payload.(type) {
	case *pb.Envelope_PartyBoardReq:
		if m.PartyBoardReq.GetAction() == pb.PartyBoardAction_BOARD_JOIN { // karşıdakine davet penceresi açabilir
			return istekSosyal
		}
		return istekSorgu
	case *pb.Envelope_MarketSearchReq, *pb.Envelope_PvpRankingReq, *pb.Envelope_GateListReq, *pb.Envelope_WheelInfoReq,
		*pb.Envelope_BankOpenReq, *pb.Envelope_DuelInfoReq, *pb.Envelope_EventListReq, *pb.Envelope_FriendListReq,
		*pb.Envelope_MailListReq, *pb.Envelope_MailReadReq, *pb.Envelope_ClanInfoReq, *pb.Envelope_HireInfoReq,
		*pb.Envelope_CastleInfoReq, *pb.Envelope_CastleRosterReq, *pb.Envelope_MarketPriceReq,
		*pb.Envelope_BeastBookReq, *pb.Envelope_AchievementListReq, *pb.Envelope_TitleSelectReq, *pb.Envelope_DungeonInfoReq, *pb.Envelope_DungeonEnterReq, *pb.Envelope_DungeonLeaveReq,
		*pb.Envelope_TowerInfoReq, *pb.Envelope_TowerEnterReq, *pb.Envelope_TowerLeaveReq, *pb.Envelope_TowerChooseReq,
		*pb.Envelope_WeeklyGoalsReq, *pb.Envelope_WeeklyGoalClaimReq,
		*pb.Envelope_TreasureDigReq,
		*pb.Envelope_StoreInfoReq, *pb.Envelope_StoreBuyReq, *pb.Envelope_StorePurchaseReq:
		return istekSorgu
	case *pb.Envelope_PartyInviteReq, *pb.Envelope_TradeReq, *pb.Envelope_FriendAddReq, *pb.Envelope_ClanInviteReq,
		*pb.Envelope_FriendRemoveReq, *pb.Envelope_BlockReq, *pb.Envelope_StallTitleReq, *pb.Envelope_MailSendReq,
		*pb.Envelope_ReportReq, *pb.Envelope_TicketReq:
		return istekSosyal
	}
	return istekSerbest
}

// istekHakki: oyuncu bu isteği şimdi yapabilir mi (hakkından düşer).
func (w *World) istekHakki(p *Player, payload any, now time.Time) bool {
	tur := istekTuruOf(payload)
	if tur == istekSerbest {
		return true
	}
	s := &p.istek
	if s.kalan == nil {
		s.kalan = map[istekTuru]float64{}
		for t, l := range istekSinir {
			s.kalan[t] = l.en
		}
	} else {
		gecen := max(now.Sub(s.son).Seconds(), 0)
		for t, l := range istekSinir {
			s.kalan[t] = min(s.kalan[t]+gecen*l.sn, l.en)
		}
	}
	s.son = now
	if s.kalan[tur] >= 1 {
		s.kalan[tur]--
		return true
	}
	if now.Sub(s.uyari) >= istekUyariAra {
		s.uyari = now
		w.sendSystem(p, "Çok hızlı istek gönderiyorsun; birkaç saniye bekleyip yeniden dene.")
	}
	return false
}
