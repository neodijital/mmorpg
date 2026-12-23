-- "Bu cihazda açık kal": şifre cihazda saklanmaz, onun yerine sunucunun verdiği rastgele anahtar saklanır.
-- Burada anahtarın kendisi değil SHA-256 özeti durur; satır silinince o cihaz yeniden şifre ister.
CREATE TABLE IF NOT EXISTS account_devices (
    token_hash   BYTEA       PRIMARY KEY,
    account_id   BIGINT      NOT NULL REFERENCES accounts (id) ON DELETE CASCADE,
    created_at   TIMESTAMPTZ NOT NULL DEFAULT now(),
    last_used_at TIMESTAMPTZ NOT NULL DEFAULT now(),
    expires_at   TIMESTAMPTZ NOT NULL
);
CREATE INDEX IF NOT EXISTS account_devices_account_idx ON account_devices (account_id);
