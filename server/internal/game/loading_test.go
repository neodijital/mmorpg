package game

import (
	"testing"
	"time"

	"mmo/internal/pb"
)

// Harita değiştiren oyuncu istemcisi haritayı kurana kadar korunur; haber gelince ya da kendi oynayınca koruma biter.
func TestLoadingProtection(t *testing.T) {
	w := testWorld()
	p, c := join(t, w, 1, "Gezgin", 520, 440)
	p.clientVer = loadingMinClient
	p.loadingUntil = time.Time{}
	now := time.Now()

	// Aynı haritada ışınlanma yükleme değildir.
	w.teleport(p, p.X+30, p.Z)
	if p.loading(now) {
		t.Fatal("aynı haritada koruma başlamamalı")
	}

	orman := w.data.MapsByID[2]
	x, z := orman.Entry()
	w.teleport(p, x, z)
	if !p.loading(now) {
		t.Fatal("başka haritaya geçince koruma başlamalı")
	}
	hp := p.HP
	w.damagePlayer(p, 10, now)
	if p.HP != hp {
		t.Fatal("yüklerken hasar almamalı")
	}

	// Başka haritanın haberi (geç kalmış) korumayı bitirmez.
	w.handleMapLoaded(p, &pb.MapLoaded{MapId: 1})
	if !p.loading(now.Add(loadingMax - time.Second)) {
		t.Fatal("eski haritanın haberi yok sayılmalı")
	}
	w.handleMapLoaded(p, &pb.MapLoaded{MapId: 2})
	if !p.loading(time.Now()) || p.loading(time.Now().Add(loadingGrace+time.Second)) {
		t.Fatal("yükleme bitince koruma kısa bir pay sonra bitmeli")
	}

	// Eski haritadan yolda kalmış yürüme paketi reddedilir ve korumayı bozmaz; kabul edilen yürüyüş bozar.
	w.startLoading(p, time.Now())
	w.handleMove(p, &pb.MoveRequest{Position: &pb.Vec2{X: 520, Z: 440}, Moving: true})
	if !p.loading(time.Now()) {
		t.Fatal("reddedilen hareket korumayı bitirmemeli")
	}
	w.handleMove(p, &pb.MoveRequest{Position: &pb.Vec2{X: p.X, Z: p.Z}, Yaw: 90, Moving: true})
	if p.loading(time.Now()) {
		t.Fatal("yürüyen oyuncunun koruması bitmeli")
	}
	w.damagePlayer(p, 10, time.Now())
	if p.HP >= hp {
		t.Fatal("koruma bitince hasar almalı")
	}

	// Haber hiç gelmezse süre dolunca, eski istemcide hiç.
	w.startLoading(p, now)
	if p.loading(now.Add(loadingMax + time.Millisecond)) {
		t.Fatal("koruma süresiz olmamalı")
	}
	p.loadingUntil = time.Time{}
	p.clientVer = loadingMinClient - 1
	w.teleport(p, 520, 440)
	if p.loading(time.Now()) {
		t.Fatal("eski istemcide koruma olmamalı")
	}
	c.drain()
}

// Yükleyen oyuncuyu canavar hedef almaz.
func TestLoadingNotTargeted(t *testing.T) {
	w := testWorld()
	p, _ := join(t, w, 1, "Gezgin", 520, 440)
	p.clientVer = loadingMinClient
	var m *Monster
	for _, x := range w.monsters {
		if !w.inSafeZone(x.X, x.Z) {
			m = x
			break
		}
	}
	if m == nil {
		t.Skip("test dünyasında canavar yok")
	}
	p.loadingUntil = time.Time{}
	w.teleport(p, m.homeX, m.homeZ)
	p.loadingUntil = time.Time{}
	if !w.validMonsterTarget(m, p) {
		t.Fatal("normalde hedef olmalı")
	}
	w.startLoading(p, time.Now())
	if w.validMonsterTarget(m, p) {
		t.Fatal("yüklerken hedef olmamalı")
	}
}
