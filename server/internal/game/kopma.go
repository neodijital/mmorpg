package game

import "time"

// Bağlantısı koparken ölen oyuncu: karakteri resume_grace boyunca oyunda durduğu için canavarlar onu öldürebilir.
// Elinden bir şey gelmezken XP kaybetmesin, eşyası aşınmasın (rakiplerde sık şikâyet). Telefonda sinyal gidince bağlantı
// kapanmaz, yalnız susar; o yüzden kapanmasına değil son paketin yaşına bakılır (istemci en geç 5 sn'de bir yoklar).
// Ölmek üzereyken uygulamayı kapatıp cezadan kaçılmasın diye son paket geldiğinde canı en az yarı dolu olmalıdır.

const (
	linkSilence   = 8 * time.Second
	linkMinHP     = 0.5
	linkDeathText = "Bağlantın koptuğu sırada öldün. XP kaybetmedin, eşyaların aşınmadı."
)

type linkState struct {
	read time.Time // son görülen paketin anı
	hp   float64   // o an canının oranı
}

// sampleLink, yeni paket geldiyse o anki canı saklar (her tick).
func (p *Player) sampleLink() {
	if p.conn == nil || p.MaxHP <= 0 {
		return
	}
	if r := p.conn.LastRead(); r.After(p.link.read) {
		p.link.read, p.link.hp = r, float64(p.HP)/float64(p.MaxHP)
	}
}

// linkLost: oyuncu şu an bağlantısı koptuğu için mi savunmasız.
func (p *Player) linkLost(now time.Time) bool {
	if p.bot != nil || p.link.read.IsZero() || p.link.hp < linkMinHP {
		return false
	}
	return p.conn == nil || now.Sub(p.link.read) > linkSilence
}
