-- 0002: dövüş ve envanter. Serbest özellik puanları ve envanter (JSON).

ALTER TABLE characters
    ADD COLUMN stat_str  INT   NOT NULL DEFAULT 0,
    ADD COLUMN stat_dex  INT   NOT NULL DEFAULT 0,
    ADD COLUMN stat_int  INT   NOT NULL DEFAULT 0,
    ADD COLUMN stat_vit  INT   NOT NULL DEFAULT 0,
    -- NULL: karakter oyuna hiç girmedi; ilk girişte başlangıç eşyaları verilir.
    ADD COLUMN inventory JSONB NULL,
    ADD COLUMN equipment JSONB NULL;
