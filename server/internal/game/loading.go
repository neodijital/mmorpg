package game

import (
	"time"

	"mmo/internal/pb"
)

// Yükleme ekranı: istemci yalnız bulunduğu haritayı bellekte tutar (client-godot/Scripts/World/WorldBuilder.cs). Oyuna
// girince ve başka haritaya geçince yeni harita birkaç saniyede kurulur; o sırada oyuncu ekranını göremez. Sunucu bu
// sürede onu korur: hasar almaz, canavar ve öbür ırk hedef alamaz. Koruma istemcinin MapLoaded mesajından az sonra,
// oyuncu yürüyünce, eşya kullanınca ya da saldırınca, hiçbiri olmazsa loadingMax sonra biter. Düelloda koruma yok: maçtan önce geri
// sayım var (duello.yaml → hazirlik_sn).

const (
	// loadingMinClient: MapLoaded gönderen en eski istemci (Settings.ClientVersion, 0.140.0). Eskiler bekletmez, korunmaz.
	loadingMinClient = 11
	// loadingMax: istemciden haber gelmezse korumanın süresi (yeni kurulan oyunda ilk yükleme uzun sürebilir).
	loadingMax = 40 * time.Second
	// loadingGrace: yükleme bitince ekran açılırken verilen pay.
	loadingGrace = 1500 * time.Millisecond
	// loadingCombat: dövüşün ortasında çıkıp giren oyuncu, son vuruştan bu kadar geçmeden dönerse korunmaz (join).
	loadingCombat = 8 * time.Second
)

// startLoading: oyuncu yeni bir haritaya geldi, istemcisi haritayı kuruyor.
func (w *World) startLoading(p *Player, now time.Time) {
	if p.bot != nil || p.clientVer < loadingMinClient {
		return
	}
	p.loadingUntil = now.Add(loadingMax)
}

// loading: oyuncunun istemcisi haritayı yüklüyor mu (korumalı).
func (p *Player) loading(now time.Time) bool {
	return p.duel == nil && now.Before(p.loadingUntil)
}

func (w *World) handleMapLoaded(p *Player, m *pb.MapLoaded) {
	now := time.Now()
	if m.MapId != w.mapID(p.X, p.Z) || !p.loading(now) {
		return
	}
	w.log.Debug("harita yüklendi", "isim", p.Name, "harita", m.MapId, "sure", loadingMax-p.loadingUntil.Sub(now))
	if until := now.Add(loadingGrace); until.Before(p.loadingUntil) {
		p.loadingUntil = until
	}
}
