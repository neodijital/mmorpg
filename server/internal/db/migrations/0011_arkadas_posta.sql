-- 0011: arkadaş listesi, engelleme listesi ve posta (server/internal/game/social.go, mail.go).
-- (0009 takas güven şartı, 0010 klan işi.)

-- Arkadaşlık karşılıklıdır: iki karakter için iki satır yazılır (a→b ve b→a), silinirken ikisi de silinir.
CREATE TABLE IF NOT EXISTS character_friends (
    character_id BIGINT      NOT NULL REFERENCES characters(id) ON DELETE CASCADE,
    friend_id    BIGINT      NOT NULL REFERENCES characters(id) ON DELETE CASCADE,
    created_at   TIMESTAMPTZ NOT NULL DEFAULT now(),
    PRIMARY KEY (character_id, friend_id)
);

-- Engelleme tek yönlüdür: character_id, blocked_id'den fısıltı, davet, takas, arkadaşlık isteği ve posta almaz.
CREATE TABLE IF NOT EXISTS character_blocks (
    character_id BIGINT      NOT NULL REFERENCES characters(id) ON DELETE CASCADE,
    blocked_id   BIGINT      NOT NULL REFERENCES characters(id) ON DELETE CASCADE,
    created_at   TIMESTAMPTZ NOT NULL DEFAULT now(),
    PRIMARY KEY (character_id, blocked_id)
);
CREATE INDEX IF NOT EXISTS character_blocks_blocked_idx ON character_blocks (blocked_id);

-- Posta. Numarayı oyun sunucusu verir (pazar ilanları gibi). Ekler (items) çanta JSON'una benzer:
-- [{"id": eşya, "n": adet, "p": artı}]. Alınan ek listeden çıkar, alınan Gold 0 olur.
-- expires_at dolunca ekli posta göndericiye "iade" olarak döner (returned = true, expires_at NULL: bir daha dönmez);
-- eksiz posta silinir. İadede gönderen ve alıcı yer değiştirir.
CREATE TABLE IF NOT EXISTS mail (
    id           BIGINT      PRIMARY KEY,
    recipient_id BIGINT      NOT NULL REFERENCES characters(id) ON DELETE CASCADE,
    recipient_name TEXT      NOT NULL DEFAULT '',
    sender_id    BIGINT      NULL,
    sender_name  TEXT        NOT NULL,
    subject      TEXT        NOT NULL,
    body         TEXT        NOT NULL DEFAULT '',
    gold         BIGINT      NOT NULL DEFAULT 0 CHECK (gold >= 0),
    items        JSONB       NOT NULL DEFAULT '[]',
    sent_at      TIMESTAMPTZ NOT NULL DEFAULT now(),
    expires_at   TIMESTAMPTZ NULL,
    is_read      BOOLEAN     NOT NULL DEFAULT false,
    returned     BOOLEAN     NOT NULL DEFAULT false
);
CREATE INDEX IF NOT EXISTS mail_recipient_idx ON mail (recipient_id);
