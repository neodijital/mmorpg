-- 0016: hesap silme ve kurtarma kodu (server/internal/login/account.go, internal/store/account.go).

-- delete_at: oyuncu hesabını silmek istedi; o ana kadar giriş yaparsa iptal olur, geçince hesap kapanır.
ALTER TABLE accounts ADD COLUMN IF NOT EXISTS delete_at     TIMESTAMPTZ NULL;
-- recovery_hash: şifresini unutanın kullandığı kurtarma kodunun SHA-256 özeti (kodun kendisi saklanmaz).
ALTER TABLE accounts ADD COLUMN IF NOT EXISTS recovery_hash BYTEA NULL;
CREATE INDEX IF NOT EXISTS accounts_delete_idx ON accounts (delete_at) WHERE delete_at IS NOT NULL;
