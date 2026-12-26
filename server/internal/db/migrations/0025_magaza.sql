-- 0025: mağaza (gerçek para). Kod: internal/store/magaza.go, internal/magaza.

-- Mağaza parası (magaza.yaml → para_adi) hesaba aittir, hesabın bütün karakterleri kullanır. İade edilen para
-- harcanmışsa eksiye düşebilir; oyuncu yeniden yükleyince önce borcu kapanır.
ALTER TABLE accounts ADD COLUMN IF NOT EXISTS store_balance BIGINT NOT NULL DEFAULT 0;

-- Google Play satın almaları. token Google'ın verdiği, her satın almada ayrı anahtardır: aynı ödeme iki kez verilemez.
-- consumed_at: Google'a "teslim edildi" dendi (denmezse Google 3 günde parayı iade eder).
-- voided_at: para iade edildi, amount bakiyeden geri alındı.
CREATE TABLE IF NOT EXISTS store_purchases (
    token        TEXT        PRIMARY KEY,
    account_id   BIGINT      NOT NULL REFERENCES accounts(id),
    character_id BIGINT      NOT NULL DEFAULT 0,
    product_id   TEXT        NOT NULL,
    quantity     INT         NOT NULL CHECK (quantity > 0),
    amount       BIGINT      NOT NULL CHECK (amount > 0),
    order_id     TEXT        NOT NULL DEFAULT '',
    region       TEXT        NOT NULL DEFAULT '',
    test         BOOLEAN     NOT NULL DEFAULT FALSE,
    created_at   TIMESTAMPTZ NOT NULL DEFAULT now(),
    consumed_at  TIMESTAMPTZ NULL,
    voided_at    TIMESTAMPTZ NULL,
    void_reason  INT         NOT NULL DEFAULT 0
);
CREATE INDEX IF NOT EXISTS store_purchases_account_idx ON store_purchases (account_id, created_at);
CREATE INDEX IF NOT EXISTS store_purchases_open_idx ON store_purchases (created_at) WHERE consumed_at IS NULL AND voided_at IS NULL;

-- Bakiyenin her hareketi (destek taleplerinde "param nereye gitti" sorusu buradan cevaplanır).
-- kind: 1 satın alma, 2 iade. ref: satın almanın anahtarı.
CREATE TABLE IF NOT EXISTS store_ledger (
    id         BIGSERIAL   PRIMARY KEY,
    account_id BIGINT      NOT NULL REFERENCES accounts(id),
    kind       SMALLINT    NOT NULL,
    amount     BIGINT      NOT NULL,
    balance    BIGINT      NOT NULL,
    ref        TEXT        NOT NULL,
    created_at TIMESTAMPTZ NOT NULL DEFAULT now()
);
CREATE INDEX IF NOT EXISTS store_ledger_account_idx ON store_ledger (account_id, id);
