package game

import (
	"encoding/json"
	"slices"
	"strconv"
	"strings"

	"mmo/internal/gamedata"
	"mmo/internal/pb"
)

// Slot, envanterdeki bir yuva. ID boşsa yuva boştur. Plus: yükseltme seviyesi (+0 … +10).
type Slot struct {
	ID    string
	Count int
	Plus  int
	Wear  int // aşınma, on binde (0 sağlam, gamedata.MaxWear kırık); yalnız yığılmayan giyim eşyalarında
	// Çıkarılmış kostümün baştan seçilen bonusu ve son aktif anı (Unix ms; 0: süresi başlamamış). Bkz. costume.go.
	Bonus string
	Until int64
	Lock  bool // oyuncunun kilidi (lock.go); yalnız giyilen türden eşyada
}

// Inventory, oyuncunun çantası ve giydikleri. Sadece dünya döngüsü dokunur.
type Inventory struct {
	Slots     []Slot
	Equip     [gamedata.EquipSlotCount]string // pb.EquipSlot sırasıyla (0 kullanılmaz)
	EquipPlus [gamedata.EquipSlotCount]int    // giyilen eşyanın artısı
	EquipWear [gamedata.EquipSlotCount]int    // giyilen eşyanın aşınması (on binde)
	EquipLock [gamedata.EquipSlotCount]bool   // giyilen eşyanın kilidi
}

func NewInventory(size int) *Inventory { return &Inventory{Slots: make([]Slot, size)} }

// Space, items listesindeki eşyaların hepsi aynı anda sığar mı.
func (inv *Inventory) Space(data *gamedata.Data, items []gamedata.ItemCount) bool {
	cp := &Inventory{Slots: append([]Slot(nil), inv.Slots...)}
	for _, ic := range items {
		if cp.Add(data, ic.Item, ic.Count) != ic.Count {
			return false
		}
	}
	return true
}

// Add, eşyayı (+0) önce var olan yığınlara sonra boş yuvalara koyar. Konabilen adedi döndürür.
func (inv *Inventory) Add(data *gamedata.Data, id string, count int) int {
	return inv.AddPlus(data, id, count, 0)
}

// AddPlus, Add gibi ama eşya artılıysa (yükseltilmişse) artısıyla koyar. Artılı eşyalar yığılmaz.
func (inv *Inventory) AddPlus(data *gamedata.Data, id string, count, plus int) int {
	it := data.Items[id]
	if it == nil || count <= 0 {
		return 0
	}
	left := count
	if it.Yigin > 1 && plus == 0 {
		for i := range inv.Slots {
			s := &inv.Slots[i]
			if s.ID == id && s.Plus == 0 && s.Count < it.Yigin {
				n := min(left, it.Yigin-s.Count)
				s.Count += n
				left -= n
				if left == 0 {
					return count
				}
			}
		}
	}
	for i := range inv.Slots {
		s := &inv.Slots[i]
		if s.ID == "" {
			n := min(left, it.Yigin)
			if plus > 0 {
				n = 1
			}
			s.ID, s.Count, s.Plus = id, n, plus
			left -= n
			if left == 0 {
				return count
			}
		}
	}
	return count - left
}

// Take, yuvadan count kadar eşya alır.
func (inv *Inventory) Take(slot, count int) bool {
	if slot < 0 || slot >= len(inv.Slots) || count <= 0 {
		return false
	}
	s := &inv.Slots[slot]
	if s.ID == "" || s.Count < count {
		return false
	}
	s.Count -= count
	if s.Count == 0 {
		*s = Slot{}
	}
	return true
}

// FreeSlot, ilk boş yuvanın numarası (yoksa -1).
func (inv *Inventory) FreeSlot() int {
	for i, s := range inv.Slots {
		if s.ID == "" {
			return i
		}
	}
	return -1
}

func (inv *Inventory) Count(id string) int {
	n := 0
	for _, s := range inv.Slots {
		if s.ID == id {
			n += s.Count
		}
	}
	return n
}

// ---- Veritabanı biçimi (JSON) ----

type savedSlot struct {
	S  int    `json:"s"`
	ID string `json:"id"`
	N  int    `json:"n"`
	P  int    `json:"p,omitempty"` // artı
	W  int    `json:"w,omitempty"` // aşınma (on binde)
	B  string `json:"b,omitempty"` // çıkarılmış kostümün bonusu
	U  int64  `json:"u,omitempty"` // çıkarılmış kostümün son aktif anı (Unix ms)
	K  bool   `json:"k,omitempty"` // kilitli
}

func (s savedSlot) slot() Slot {
	return Slot{ID: s.ID, Count: s.N, Plus: s.P, Wear: min(max(s.W, 0), gamedata.MaxWear), Bonus: s.B, Until: s.U, Lock: s.K}
}

// equipValue, giyilen eşyanın kayıttaki biçimi: "kod", artılıysa "kod+5", aşınmışsa sonuna "@1200" (on binde).
func equipValue(id string, plus, wear int) string {
	if plus > 0 {
		id += "+" + strconv.Itoa(plus)
	}
	if wear > 0 {
		id += "@" + strconv.Itoa(wear)
	}
	return id
}

func parseEquipValue(v string) (id string, plus, wear int) {
	if rest, ws, ok := strings.Cut(v, "@"); ok {
		v = rest
		n, _ := strconv.Atoi(ws)
		wear = min(max(n, 0), gamedata.MaxWear)
	}
	id, p, ok := strings.Cut(v, "+")
	if !ok {
		return v, 0, wear
	}
	n, _ := strconv.Atoi(p)
	return id, max(n, 0), wear
}

var equipNames = map[pb.EquipSlot]string{
	pb.EquipSlot_EQUIP_WEAPON: "silah", pb.EquipSlot_EQUIP_ARMOR: "zirh", pb.EquipSlot_EQUIP_HELMET: "kask",
	pb.EquipSlot_EQUIP_GLOVES: "eldiven", pb.EquipSlot_EQUIP_BOOTS: "cizme",
	pb.EquipSlot_EQUIP_RING1: "yuzuk1", pb.EquipSlot_EQUIP_RING2: "yuzuk2",
	pb.EquipSlot_EQUIP_EARRING1: "kupe1", pb.EquipSlot_EQUIP_EARRING2: "kupe2",
	pb.EquipSlot_EQUIP_BELT: "kemer", pb.EquipSlot_EQUIP_NECKLACE: "kolye",
}

// canWear, eşya bu yuvaya takılabilir mi.
func canWear(it *gamedata.Item, slot pb.EquipSlot) bool {
	for _, s := range gamedata.SlotsFor(it.Slot) {
		if s == slot {
			return true
		}
	}
	return false
}

// equipLockKey: takılı eşyaların kaydında kilitli yuvaların adları ("silah,kask"). Eşya değerinin yanına değil ayrı
// anahtara yazılır: sunucu eski sürüme dönerse eski kod bilmediği anahtarı atlar, eşyanın artısı bozulmaz.
const equipLockKey = "kilit"

func (inv *Inventory) MarshalDB() (slots, equip []byte) {
	var ss []savedSlot
	for i, s := range inv.Slots {
		if s.ID != "" {
			ss = append(ss, savedSlot{i, s.ID, s.Count, s.Plus, s.Wear, s.Bonus, s.Until, s.Lock})
		}
	}
	if ss == nil {
		ss = []savedSlot{}
	}
	eq := map[string]string{}
	for slot, name := range equipNames {
		if inv.Equip[slot] != "" {
			eq[name] = equipValue(inv.Equip[slot], inv.EquipPlus[slot], inv.EquipWear[slot])
		}
	}
	var kilit []string
	for slot, name := range equipNames {
		if inv.Equip[slot] != "" && inv.EquipLock[slot] {
			kilit = append(kilit, name)
		}
	}
	if len(kilit) > 0 {
		eq[equipLockKey] = strings.Join(kilit, ",")
	}
	slots, _ = json.Marshal(ss)
	equip, _ = json.Marshal(eq)
	return
}

// EquippedFromDB, kayıttaki takılı eşyalar (yuva sırasıyla): login sunucusunun karakter listesindeki görünüş için.
// Eşya kodları denetlenmez; istemci tanımadığını çizmez.
func EquippedFromDB(equip []byte) []*pb.EquippedItem {
	eq := map[string]string{}
	if len(equip) == 0 || json.Unmarshal(equip, &eq) != nil {
		return nil
	}
	var out []*pb.EquippedItem
	for slot := range pb.EquipSlot_name {
		if v := eq[equipNames[pb.EquipSlot(slot)]]; v != "" {
			id, plus, _ := parseEquipValue(v)
			out = append(out, &pb.EquippedItem{Slot: pb.EquipSlot(slot), ItemId: id, Plus: int32(plus)})
		}
	}
	slices.SortFunc(out, func(a, b *pb.EquippedItem) int { return int(a.Slot - b.Slot) })
	return out
}

// LoadInventory, veritabanındaki JSON'dan envanteri kurar. Veri dosyasından silinmiş eşyalar atlanır.
// sinif: sahibin sınıf kodu; ortak kalkan zırhlar o sınıfın set parçasına döner.
// İlk değer, kaydın hiç olmadığını (yeni karakter) bildirir.
func LoadInventory(data *gamedata.Data, size int, sinif string, slots, equip []byte) (inv *Inventory, fresh bool, dropped []string) {
	inv = NewInventory(size)
	if slots == nil && equip == nil {
		return inv, true, nil
	}
	var ss []savedSlot
	_ = json.Unmarshal(slots, &ss)
	var overflow []savedSlot
	for _, s := range ss {
		s.ID = gamedata.MigrateItemIDFor(s.ID, sinif) // kalkan silah ya da zırh → yerine geçen (artı korunur)
		if data.Items[s.ID] == nil {
			dropped = append(dropped, s.ID)
			continue
		}
		if s.S >= 0 && s.S < size && inv.Slots[s.S].ID == "" {
			inv.Slots[s.S] = s.slot()
		} else {
			overflow = append(overflow, s) // yuva sayısı azaltılmışsa
		}
	}
	for _, s := range overflow {
		if s.U > 0 || s.K { // çıkarılmış kostümün süresi, kilitli eşyanın kilidi korunur
			if free := inv.FreeSlot(); free >= 0 {
				inv.Slots[free] = s.slot()
			} else {
				dropped = append(dropped, s.ID)
			}
			continue
		}
		if inv.AddPlus(data, s.ID, s.N, s.P) != s.N {
			dropped = append(dropped, s.ID)
		}
	}
	eq := map[string]string{}
	_ = json.Unmarshal(equip, &eq)
	kilitli := strings.Split(eq[equipLockKey], ",")
	for slot, name := range equipNames {
		if v := eq[name]; v != "" {
			id, plus, wear := parseEquipValue(v)
			id = gamedata.MigrateItemIDFor(id, sinif)
			if it := data.Items[id]; it != nil && canWear(it, slot) {
				inv.Equip[slot], inv.EquipPlus[slot], inv.EquipWear[slot] = id, plus, wear
				inv.EquipLock[slot] = slices.Contains(kilitli, name)
			} else {
				dropped = append(dropped, id)
			}
		}
	}
	return inv, false, dropped
}

// stacksPB, dolu yuvaların istemciye giden biçimi (çanta ve banka).
func (inv *Inventory) stacksPB() []*pb.ItemStack {
	var out []*pb.ItemStack
	for i, s := range inv.Slots {
		if s.ID != "" {
			out = append(out, &pb.ItemStack{Slot: int32(i), ItemId: s.ID, Count: int32(s.Count), Plus: int32(s.Plus),
				Wear: int32(s.Wear), Bonus: s.Bonus, ExpiresMs: s.Until, Locked: s.Lock})
		}
	}
	return out
}

func (inv *Inventory) toPB() *pb.InventoryState {
	st := &pb.InventoryState{Size: int32(len(inv.Slots)), Items: inv.stacksPB()}
	for slot := range equipNames {
		if inv.Equip[slot] != "" {
			st.Equipped = append(st.Equipped, &pb.EquippedItem{Slot: slot, ItemId: inv.Equip[slot], Plus: int32(inv.EquipPlus[slot]), Wear: int32(inv.EquipWear[slot]), Locked: inv.EquipLock[slot]})
		}
	}
	return st
}
