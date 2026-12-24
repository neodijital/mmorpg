-- 0015: oyuncu şikâyetleri, destek yazıları ve cezalar (server/internal/game/report.go, internal/store/report.go).

-- Cezanın sebebi oyuncuya gösterilir; sohbet cezası hesabın bütün karakterlerine işler.
ALTER TABLE accounts ADD COLUMN IF NOT EXISTS ban_reason  TEXT NOT NULL DEFAULT '';
ALTER TABLE accounts ADD COLUMN IF NOT EXISTS muted_until TIMESTAMPTZ NULL;
ALTER TABLE accounts ADD COLUMN IF NOT EXISTS mute_reason TEXT NOT NULL DEFAULT '';

-- Şikâyet (target_* dolu) ya da destek yazısı. evidence: şikâyet anında sunucunun kendi topladığı bilgi (hedefin son
-- sohbet satırları, yeri, seviyesi). Karakter silinse de kayıt kalsın diye yabancı anahtar yok.
CREATE TABLE IF NOT EXISTS reports (
    id                 BIGSERIAL   PRIMARY KEY,
    reason             SMALLINT    NOT NULL,          -- game.proto → ReportReason
    reporter_account   BIGINT      NOT NULL,
    reporter_id        BIGINT      NOT NULL DEFAULT 0, -- 0: giriş ekranından itiraz
    reporter_name      TEXT        NOT NULL,
    target_account     BIGINT      NOT NULL DEFAULT 0,
    target_id          BIGINT      NOT NULL DEFAULT 0,
    target_name        TEXT        NOT NULL DEFAULT '',
    note               TEXT        NOT NULL DEFAULT '',
    evidence           JSONB       NOT NULL DEFAULT '{}',
    created_at         TIMESTAMPTZ NOT NULL DEFAULT now(),
    closed_at          TIMESTAMPTZ NULL,
    closed_by          TEXT        NOT NULL DEFAULT '',
    resolution         TEXT        NOT NULL DEFAULT ''
);
CREATE INDEX IF NOT EXISTS reports_open_idx ON reports (id) WHERE closed_at IS NULL;
CREATE INDEX IF NOT EXISTS reports_target_idx ON reports (target_account) WHERE target_account <> 0;

-- Verilen ve kaldırılan her cezanın kaydı: kim, ne zaman, neden.
CREATE TABLE IF NOT EXISTS sanctions (
    id         BIGSERIAL   PRIMARY KEY,
    account_id BIGINT      NOT NULL,
    char_name  TEXT        NOT NULL,
    kind       TEXT        NOT NULL,   -- ban, banac, sustur, konustur
    until      TIMESTAMPTZ NULL,
    reason     TEXT        NOT NULL,
    by_name    TEXT        NOT NULL,
    created_at TIMESTAMPTZ NOT NULL DEFAULT now()
);
CREATE INDEX IF NOT EXISTS sanctions_account_idx ON sanctions (account_id);
