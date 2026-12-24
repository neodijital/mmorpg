package main

import (
	"math"
	"math/rand/v2"
	"strings"

	"google.golang.org/protobuf/reflect/protoreflect"

	"mmo/internal/pb"
)

// -rastgele: sunucunun oyuncudan beklediği her paketten, alanları anlamlı anlamsız değerlerle dolu rastgele paketler
// yollar (sınır değerleri, NaN, uzun yazı, geçersiz yuva ve kod). Amaç sunucuda "panik" ya da takılma bulmak;
// yalnız yerel sunucuda, elden çıkarılabilir hesaplarla çalıştırılır.

// Oyun sunucusuna gidebilen paketler: istekler ve davet cevapları. Oturumu bitirenler hariç.
var rastgeleAlanlar = func() []protoreflect.FieldDescriptor {
	ek := map[string]bool{"chat_send": true, "event_reply": true, "party_invite_reply": true, "trade_invite_reply": true,
		"trade_offer": true, "trade_accept": true, "trade_cancel": true, "friend_invite_reply": true, "clan_invite_reply": true,
		"perf_summary": true, "map_loaded": true, "ping": true}
	yok := map[string]bool{"register_req": true, "login_req": true, "char_list_req": true, "create_char_req": true,
		"select_char_req": true, "forget_device_req": true, "enter_world_req": true, "resume_req": true}
	var out []protoreflect.FieldDescriptor
	fs := (&pb.Envelope{}).ProtoReflect().Descriptor().Oneofs().ByName("payload").Fields()
	for i := 0; i < fs.Len(); i++ {
		ad := string(fs.Get(i).Name())
		if ek[ad] || strings.HasSuffix(ad, "_req") && !yok[ad] {
			out = append(out, fs.Get(i))
		}
	}
	return out
}()

// rastgelePaket: st.mu kilitliyken çağrılır (çevredeki varlıklar ve çanta kullanılır).
func (st *botState) rastgelePaket() *pb.Envelope {
	env := &pb.Envelope{Seq: rand.Uint32N(3)}
	fd := rastgeleAlanlar[rand.IntN(len(rastgeleAlanlar))]
	r := env.ProtoReflect()
	v := r.NewField(fd)
	st.rastgeleDoldur(v.Message())
	r.Set(fd, v)
	return env
}

func (st *botState) rastgeleDoldur(m protoreflect.Message) {
	fs := m.Descriptor().Fields()
	for i := 0; i < fs.Len(); i++ {
		fd := fs.Get(i)
		if fd.IsMap() || rand.IntN(6) == 0 {
			continue
		}
		if fd.IsList() {
			l := m.Mutable(fd).List()
			for n := rand.IntN(5); n > 0; n-- {
				l.Append(st.rastgeleDeger(fd, l.NewElement))
			}
			continue
		}
		m.Set(fd, st.rastgeleDeger(fd, func() protoreflect.Value { return m.NewField(fd) }))
	}
}

func (st *botState) rastgeleDeger(fd protoreflect.FieldDescriptor, yeni func() protoreflect.Value) protoreflect.Value {
	sayi := func() int64 {
		switch rand.IntN(8) {
		case 0:
			return -1
		case 1:
			return math.MaxInt32
		case 2:
			return math.MinInt32
		case 3:
			for id := range st.ents {
				return int64(id)
			}
		case 4:
			for _, s := range st.inv {
				return int64(s)
			}
		}
		return rand.Int64N(12)
	}
	switch fd.Kind() {
	case protoreflect.BoolKind:
		return protoreflect.ValueOfBool(rand.IntN(3) > 0)
	case protoreflect.Int32Kind:
		return protoreflect.ValueOfInt32(int32(sayi()))
	case protoreflect.Int64Kind:
		if rand.IntN(12) == 0 {
			return protoreflect.ValueOfInt64([]int64{math.MaxInt64, math.MinInt64, 1 << 40}[rand.IntN(3)])
		}
		return protoreflect.ValueOfInt64(sayi())
	case protoreflect.Uint32Kind:
		return protoreflect.ValueOfUint32(uint32(sayi()))
	case protoreflect.Uint64Kind:
		return protoreflect.ValueOfUint64(uint64(sayi()))
	case protoreflect.FloatKind:
		return protoreflect.ValueOfFloat32([]float32{0, -1, st.x + rand.Float32()*4 - 2, st.z + rand.Float32()*4 - 2, st.x, st.z,
			float32(math.NaN()), float32(math.Inf(1)), 1e30, 180}[rand.IntN(10)])
	case protoreflect.DoubleKind:
		return protoreflect.ValueOfFloat64([]float64{0, -1, math.NaN(), math.Inf(-1), 1e300, 3}[rand.IntN(6)])
	case protoreflect.EnumKind:
		return protoreflect.ValueOfEnum(protoreflect.EnumNumber(rand.IntN(9) - 1))
	case protoreflect.StringKind:
		return protoreflect.ValueOfString(st.rastgeleYazi())
	case protoreflect.BytesKind:
		return protoreflect.ValueOfBytes([]byte(st.rastgeleYazi()))
	case protoreflect.MessageKind:
		v := yeni()
		st.rastgeleDoldur(v.Message())
		return v
	}
	return yeni()
}

func (st *botState) rastgeleYazi() string {
	switch rand.IntN(6) {
	case 0:
		for _, e := range st.ents {
			if e.kind == 1 {
				return e.name
			}
		}
	case 1:
		for id := range st.inv {
			return id
		}
	case 2:
		return []string{"", " ", "x", "\x00", "[b]İğne[/b]", strings.Repeat("ğ", 3000)}[rand.IntN(6)]
	case 3:
		if len(st.skills) > 0 {
			return st.skills[rand.IntN(len(st.skills))]
		}
	}
	return []string{"kucuk_can_iksiri", "bronz_kutu", "at", "peri", "duello", "jungle", "kale_savasi", "hafif_parsomen",
		"silah", "Deneme Klanı", "egitim_kilici", "gumus_pullu_kask"}[rand.IntN(12)]
}
