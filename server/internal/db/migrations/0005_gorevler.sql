-- 0005: giriş ödülü serisi ve günlük görevler (JSON). NULL: henüz hiç kayıt yok.

ALTER TABLE characters
    ADD COLUMN IF NOT EXISTS progress JSONB NULL;
