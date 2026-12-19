-- 0009: karakterin toplam oyun süresi (saniye). Oyun sunucusu her kayıtta oturumda geçen süreyi ekler.
-- Takas güven şartı (genel.yaml → takas.guven.en_az_oyun_saati) bunu okur (server/internal/game/trade.go).
ALTER TABLE characters ADD COLUMN IF NOT EXISTS play_seconds BIGINT NOT NULL DEFAULT 0;
