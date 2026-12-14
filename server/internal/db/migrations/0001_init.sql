-- 0001: hesaplar ve karakterler

CREATE TABLE accounts (
    id              BIGSERIAL PRIMARY KEY,
    username        TEXT        NOT NULL,
    password_hash   TEXT        NOT NULL,
    is_gm           BOOLEAN     NOT NULL DEFAULT FALSE,
    banned_until    TIMESTAMPTZ NULL,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    last_login_at   TIMESTAMPTZ NULL,
    last_login_ip   TEXT        NULL
);
-- Kullanıcı adı büyük/küçük harf duyarsız benzersiz.
CREATE UNIQUE INDEX accounts_username_lower_uq ON accounts (lower(username));

CREATE TABLE characters (
    id              BIGSERIAL PRIMARY KEY,
    account_id      BIGINT      NOT NULL REFERENCES accounts(id),
    name            TEXT        NOT NULL,
    class           SMALLINT    NOT NULL,
    faction         SMALLINT    NOT NULL,
    level           INT         NOT NULL DEFAULT 1,
    exp             BIGINT      NOT NULL DEFAULT 0,
    gold            BIGINT      NOT NULL DEFAULT 0,
    hp              INT         NOT NULL DEFAULT 100,
    mp              INT         NOT NULL DEFAULT 50,
    map_id          INT         NOT NULL,
    pos_x           REAL        NOT NULL,
    pos_z           REAL        NOT NULL,
    yaw             REAL        NOT NULL DEFAULT 0,
    created_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    last_played_at  TIMESTAMPTZ NULL,
    deleted_at      TIMESTAMPTZ NULL,
    CONSTRAINT characters_gold_nonneg CHECK (gold >= 0)
);
-- Silinmemiş karakterler arasında isim benzersiz (büyük/küçük harf duyarsız).
CREATE UNIQUE INDEX characters_name_lower_uq ON characters (lower(name)) WHERE deleted_at IS NULL;
CREATE INDEX characters_account_idx ON characters (account_id) WHERE deleted_at IS NULL;
