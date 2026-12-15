-- 0006: pazar meydanı. Satıcının tezgâhına astığı tabela ("Ucuz iksir!").
-- Tezgâhın kendisi açık ilanlardan kurulur; burada sadece tabela durur.
CREATE TABLE IF NOT EXISTS market_stalls (
    character_id    BIGINT      PRIMARY KEY REFERENCES characters(id) ON DELETE CASCADE,
    title           TEXT        NOT NULL DEFAULT '',
    updated_at      TIMESTAMPTZ NOT NULL DEFAULT now()
);
