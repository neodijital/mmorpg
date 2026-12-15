-- 0004: giriş ödülü serisi ve günlük görevler (JSON). NULL: henüz hiç kayıt yok.

ALTER TABLE characters
    ADD COLUMN progress JSONB NULL;
