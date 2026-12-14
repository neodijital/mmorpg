-- 0004: eşya yükseltme (kurgu belgesi 10.4). Pazardaki ve teslimat kutusundaki eşyanın artısı.
ALTER TABLE market_listings      ADD COLUMN plus SMALLINT NOT NULL DEFAULT 0;
ALTER TABLE market_sales         ADD COLUMN plus SMALLINT NOT NULL DEFAULT 0;
ALTER TABLE character_deliveries ADD COLUMN plus SMALLINT NOT NULL DEFAULT 0;
