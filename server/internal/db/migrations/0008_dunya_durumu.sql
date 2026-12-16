-- 0008: kalıcı dünya durumu (anahtar → JSON). Sınır Savaşı'nı kazanan ırkın XP bonusu, haftanın PvP unvanları
-- ve son ödül verilen PvP haftası burada saklanır (server/internal/game/border.go, pvp_awards.go).
CREATE TABLE IF NOT EXISTS world_state (
    key        TEXT PRIMARY KEY,
    value      JSONB NOT NULL,
    updated_at TIMESTAMPTZ NOT NULL DEFAULT now()
);
