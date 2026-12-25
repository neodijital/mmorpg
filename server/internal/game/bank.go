package game

import (
	"fmt"

	"mmo/internal/pb"
	"mmo/internal/store"
)

// Ortak banka: hesaptaki bütün karakterler (en fazla 3) aynı bankayı görür. Banka, şehirdeki
// Bankacı'nın yanında açılır. Bellekteki hâl esastır (w.banks, hesap numarasıyla); her değişiklik
// karakterin güncel hâliyle birlikte tek işlemde veritabanına yazılır, böylece eşya ya çantada ya
// bankada olur, ikisinde birden değil. Aynı hesaptan aynı anda tek karakter oyunda olabildiği için
// (bkz. join) iki karakter aynı bankayı aynı anda değiştiremez.

// bankFor, hesabın bankası. Bellekte yoksa girişte veritabanından okunan JSON'dan kurulur.
// sinif: girişteki karakterin sınıf kodu (kalkan zırhların göçü için; bellekteki banka yeniden kurulmaz).
func (w *World) bankFor(accountID int64, sinif string, saved []byte) *Inventory {
	if b := w.banks[accountID]; b != nil {
		return b
	}
	d := w.data
	size := d.Genel.Envanter.BankaYuva
	var b *Inventory
	if saved == nil {
		b = NewInventory(size)
	} else {
		var dropped []string
		b, _, dropped = LoadInventory(d, size, sinif, saved, []byte("{}"))
		if len(dropped) > 0 {
			w.log.Warn("veri dosyasında olmayan eşyalar bankadan düştü", "hesap", accountID, "esyalar", dropped)
		}
	}
	w.banks[accountID] = b
	return b
}

func (w *World) bankStateMsg(b *Inventory) *pb.Envelope {
	st := &pb.BankState{Size: int32(len(b.Slots)), Items: b.stacksPB()}
	return &pb.Envelope{Payload: &pb.Envelope_BankState{BankState: st}}
}

// bankReady, oyuncu şu an bankayı kullanabilir mi; değilse nedenini bildirir.
func (w *World) bankReady(p *Player) bool {
	switch {
	case p.Dead:
		w.sendError(p, pb.ResultCode_ERR_DEAD, "Ölüyken bankayı kullanamazsın.")
		return false
	case !w.nearNPC(p, w.data.Genel.Sehir.Bankaci):
		w.sendError(p, pb.ResultCode_ERR_OUT_OF_RANGE, "Bankacı'ya yaklaş.")
		return false
	}
	return true
}

func (w *World) handleBankOpen(p *Player) {
	if !w.bankReady(p) {
		return
	}
	if p.conn != nil {
		p.conn.Send(w.bankStateMsg(w.bankFor(p.char.AccountID, "", nil)))
	}
}

// bankChanged, banka ve çanta değişince ikisini de istemciye gönderir ve tek işlemde kaydeder.
func (w *World) bankChanged(p *Player, b *Inventory) {
	p.invDirty = true
	if p.conn != nil {
		p.conn.Send(w.bankStateMsg(b))
	}
	items, _ := b.MarshalDB()
	w.saver.Market(&store.MarketOp{
		Chars: []*store.Character{w.snapshot(p)},
		Banks: []store.BankSave{{AccountID: p.char.AccountID, Items: items}},
	})
}

func (w *World) handleBankDeposit(p *Player, req *pb.BankDepositRequest) {
	if !w.bankReady(p) {
		return
	}
	b := w.bankFor(p.char.AccountID, "", nil)
	if msg := w.transfer(p.inv, int(req.Slot), b, int(req.To), int(req.Count)); msg != "" {
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, msg)
		return
	}
	w.bankChanged(p, b)
}

func (w *World) handleBankWithdraw(p *Player, req *pb.BankWithdrawRequest) {
	if !w.bankReady(p) {
		return
	}
	b := w.bankFor(p.char.AccountID, "", nil)
	if msg := w.transfer(b, int(req.Slot), p.inv, int(req.To), int(req.Count)); msg != "" {
		w.sendError(p, pb.ResultCode_ERR_INVENTORY_FULL, msg)
		return
	}
	w.bankChanged(p, b)
}

func (w *World) handleBankMove(p *Player, req *pb.BankMoveRequest) {
	if !w.bankReady(p) {
		return
	}
	b := w.bankFor(p.char.AccountID, "", nil)
	if req.To < 0 {
		return
	}
	if msg := w.transfer(b, int(req.From), b, int(req.To), 0); msg != "" {
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, msg)
		return
	}
	w.bankChanged(p, b)
}

// handleInvMove, çantada sürükle bırak: eşyayı başka yuvaya taşır, yer değiştirir ya da yığınları birleştirir.
// Her yerde (dövüşte de) yapılabilir; eşyanın kendisi değişmez.
func (w *World) handleInvMove(p *Player, req *pb.InventoryMoveRequest) {
	if req.To < 0 || req.From == req.To {
		return
	}
	if msg := w.transfer(p.inv, int(req.From), p.inv, int(req.To), 0); msg != "" {
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, msg)
		return
	}
	p.invDirty = true
}

// handleInvDelete, çantadaki çöp kutusu: yuvadaki eşyayı (count 0 ya da fazlaysa bütün yığını) siler; oyundan
// çıkana kadar tüccardan geri alınabilir (lock.go).
// Tüccara gidemeyen oyuncu çantasını boşaltabilsin diye her yerde yapılır. Takasa konmuş eşya silinmez
// (takas bitince yuvada olmazsa takas zaten bozulur, ama oyuncu ne olduğunu anlamaz).
func (w *World) handleInvDelete(p *Player, req *pb.InventoryDeleteRequest) {
	slot, count := int(req.Slot), int(req.Count)
	if slot < 0 || slot >= len(p.inv.Slots) || p.inv.Slots[slot].ID == "" {
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "O yuva boş.")
		return
	}
	if p.inv.Slots[slot].Lock {
		w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, lockMsg)
		return
	}
	if tr := w.tradeOf(p); tr != nil {
		for _, o := range tr.offers[tr.side(p.char.ID)] {
			if o.slot == slot {
				w.sendError(p, pb.ResultCode_ERR_BAD_REQUEST, "Takasa koyduğun eşya silinemez.")
				return
			}
		}
	}
	s := p.inv.Slots[slot]
	if count <= 0 || count > s.Count {
		count = s.Count
	}
	p.inv.Take(slot, count)
	p.invDirty = true
	it := w.data.Items[s.ID]
	if it == nil {
		w.sendSystem(p, fmt.Sprintf("%d × %s silindi.", count, s.ID))
		return
	}
	s.Count = count
	price := w.rememberDeleted(p, s)
	w.sendSystem(p, fmt.Sprintf("%d × %s silindi. Yanlışlıkla olduysa oyundan çıkmadan tüccarda \"Geri Al\"dan %s Gold'a alabilirsin.",
		count, plusName(it.Ad, s.Plus), groupDigits(price)))
}

// transfer, src'nin si yuvasından count adet eşyayı dst'ye taşır (count 0 ya da fazlaysa hepsi).
//   - di < 0: önce aynı eşyanın yığınlarına, sonra boş yuvalara (sığdığı kadar).
//   - di boşsa oraya konur; aynı eşyanın (artısız, yığılabilen) yığınıysa birleşir;
//     başka bir eşyaysa ve bütün yığın taşınıyorsa iki yuva yer değiştirir.
//
// Hata varsa oyuncuya gösterilecek metni döndürür, yoksa "".
func (w *World) transfer(src *Inventory, si int, dst *Inventory, di int, count int) string {
	if si < 0 || si >= len(src.Slots) || di >= len(dst.Slots) {
		return "Geçersiz yuva."
	}
	s := src.Slots[si]
	if s.ID == "" {
		return "O yuva boş."
	}
	it := w.data.Items[s.ID]
	if it == nil {
		return "Bilinmeyen eşya."
	}
	if count <= 0 || count > s.Count {
		count = s.Count
	}
	if s.Wear > 0 && (src != dst || di < 0) {
		return "Aşınmış eşya bankaya konamaz; önce çantandan tamir et."
	}
	if di < 0 && (s.Until > 0 || s.Lock) { // çıkarılmış kostümün süresi, kilitli eşyanın kilidi korunur
		if di = dst.FreeSlot(); di < 0 {
			return "Yer yok."
		}
	}
	if di < 0 {
		placed := dst.AddPlus(w.data, s.ID, count, s.Plus)
		if placed == 0 {
			return "Yer yok."
		}
		src.Take(si, placed)
		return ""
	}
	if src == dst && si == di {
		return ""
	}
	d := dst.Slots[di]
	switch {
	case d.ID == "":
		moved := s
		moved.Count = count
		dst.Slots[di] = moved
		src.Take(si, count)
	case d.ID == s.ID && d.Plus == 0 && s.Plus == 0 && it.Yigin > 1 && d.Count < it.Yigin:
		n := min(count, it.Yigin-d.Count)
		dst.Slots[di].Count += n
		src.Take(si, n)
	case d.Wear > 0 && src != dst: // yer değiştirince çantadaki aşınmış eşya bankaya geçerdi
		return "Aşınmış eşya bankaya konamaz; önce çantandan tamir et."
	case count == s.Count:
		src.Slots[si], dst.Slots[di] = d, s
	default:
		return fmt.Sprintf("%s ile yer değiştirmek için bütün yığını sürükle.", w.data.Items[d.ID].Ad)
	}
	return ""
}
