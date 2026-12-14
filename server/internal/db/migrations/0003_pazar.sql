-- 0003: merkezi pazar ve teslimat kutusu.

-- Pazardaki açık ilanlar. Satılan/iptal edilen/süresi dolan ilan silinir.
CREATE TABLE market_listings (
    id              BIGINT      PRIMARY KEY,   -- oyun sunucusu verir
    seller_char_id  BIGINT      NOT NULL REFERENCES characters(id),
    seller_name     TEXT        NOT NULL,
    item_id         TEXT        NOT NULL,
    count           INT         NOT NULL CHECK (count > 0),
    price           BIGINT      NOT NULL CHECK (price > 0),
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    expires_at      TIMESTAMPTZ NOT NULL
);
CREATE INDEX market_listings_seller_idx ON market_listings (seller_char_id);

-- Satış kayıtları (ekonomiyi izlemek için).
CREATE TABLE market_sales (
    listing_id      BIGINT      PRIMARY KEY,
    seller_char_id  BIGINT      NOT NULL,
    buyer_char_id   BIGINT      NOT NULL,
    item_id         TEXT        NOT NULL,
    count           INT         NOT NULL,
    price           BIGINT      NOT NULL,
    tax             BIGINT      NOT NULL,
    sold_at         TIMESTAMPTZ NOT NULL DEFAULT now()
);

-- Çevrimdışı oyuncuya gidecek Gold/eşya (pazar satışı, süresi dolan ilan). Girişte teslim edilir.
CREATE TABLE character_deliveries (
    id              BIGSERIAL   PRIMARY KEY,
    character_id    BIGINT      NOT NULL REFERENCES characters(id),
    item_id         TEXT        NULL,
    count           INT         NOT NULL DEFAULT 0,
    gold            BIGINT      NOT NULL DEFAULT 0,
    reason          TEXT        NOT NULL,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now()
);
CREATE INDEX character_deliveries_char_idx ON character_deliveries (character_id);
