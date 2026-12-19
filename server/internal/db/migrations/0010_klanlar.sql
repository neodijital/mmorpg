-- 0010: klanlar (lonca), ilk aşama. Kurallar ve değerler: data/klanlar.yaml, kod: internal/game/clan.go.
-- Bellekteki hâl esastır (oyun sunucusu açılışta okur); her değişiklik ilgili karakterlerle tek işlemde yazılır.
-- Klan numarasını oyun sunucusu verir. Klan dağılınca satırı silinir (üyeleri de), adı boşa çıkar.
-- Kişiye ait sayaçlar (klan parası, günlük bağış, haftalık dükkân, ayrılma zamanı) characters.progress → "klan"da.
CREATE TABLE IF NOT EXISTS clans (
    id          BIGINT      PRIMARY KEY,
    name        TEXT        NOT NULL,
    faction     SMALLINT    NOT NULL,
    xp          BIGINT      NOT NULL DEFAULT 0,
    created_at  TIMESTAMPTZ NOT NULL DEFAULT now()
);
CREATE UNIQUE INDEX IF NOT EXISTS clans_name_lower_uq ON clans (lower(name));

-- role: 0 Üye, 1 Yardımcı, 2 Lider. donated: üyenin bu klana bağışladığı toplam Gold.
CREATE TABLE IF NOT EXISTS clan_members (
    character_id BIGINT      PRIMARY KEY REFERENCES characters(id) ON DELETE CASCADE,
    clan_id      BIGINT      NOT NULL REFERENCES clans(id) ON DELETE CASCADE,
    role         SMALLINT    NOT NULL DEFAULT 0,
    donated      BIGINT      NOT NULL DEFAULT 0,
    joined_at    TIMESTAMPTZ NOT NULL DEFAULT now()
);
CREATE INDEX IF NOT EXISTS clan_members_clan_idx ON clan_members (clan_id);
