package game

import (
	"math"
	"testing"
	"time"
)

// Normal vuruş (R; Yavuz isteği 24.12.2026): zırhlı hedefte de eski hasarın normal_vurus_orani katı; düelloda değişmez.
func TestNormalVurusOrani(t *testing.T) {
	w := pvpWorld()
	w.data.Maps[0].PvP = false
	dv := &w.data.Genel.Dovus
	dv.RastgeleSapma, dv.KritikTaban, dv.KritikCeviklikBasina = 0, 0, 0
	dv.IsabetTaban, dv.IsabetEnFazla, dv.KacinmaCeviklikBasina = 2, 2, 0
	p := pvpPlayer(t, w, 1, "Vuran", 1, 60, 300, 300)
	p.fx = effects{}
	kod, _, _ := pveMonsters(w.data, 60)
	m := testMonster(w, kod, 300, 301)
	m.HP, m.MaxHP = 1<<30, 1<<30
	vur := func() float64 {
		now := time.Now()
		m.nextAttack = now.Add(time.Hour)
		before := m.HP
		p.target, p.nextAttack = m.ID, time.Time{}
		w.updatePlayerCombat(p, now)
		return float64(before - m.HP)
	}
	oran := dv.NormalVurusOrani
	if oran != 0.6 {
		t.Fatalf("normal_vurus_orani %.2f, 0.6 olmalı (Yavuz isteği 24.12.2026)", oran)
	}
	yeni := vur()
	dv.NormalVurusOrani = 1
	eski := vur()
	if eski <= 0 || math.Abs(yeni-eski*oran) > 1 {
		t.Fatalf("normal vuruş %.0f, eski %.0f'in %.2f katı olmalı", yeni, eski, oran)
	}
	dv.NormalVurusOrani = oran
	p.duel = &duelLive{}
	if k := w.normalHitMul(p); k != 1 {
		t.Fatalf("düelloda normal vuruş oranı %.2f, 1 olmalı", k)
	}
}
