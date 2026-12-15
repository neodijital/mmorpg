-- 0005: hesabın ortak bankası. Hesaptaki bütün karakterler (en fazla 3) aynı bankayı görür.
-- items: çantayla aynı JSON biçimi ([{"s": yuva, "id": eşya, "n": adet, "p": artı}]).
CREATE TABLE IF NOT EXISTS account_bank (
    account_id BIGINT PRIMARY KEY REFERENCES accounts(id) ON DELETE CASCADE,
    items      JSONB NOT NULL DEFAULT '[]',
    updated_at TIMESTAMPTZ NOT NULL DEFAULT now()
);
