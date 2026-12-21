-- 0013: telefonlardan gelen performans özetleri (server/internal/game/perf.go, istemci PerformansOzeti.cs).
-- Her bağlı oyuncu ~50 sn'de bir satır yazar; 7 günden eski satırları oyun sunucusu saatte bir siler
-- (config.yaml → game.perf_retention). Karakter silinse de satır kalır (cihaz istatistiği için).
--
-- Örnek sorgular:
--   -- cihaz modeli başına son 24 saat: ortalama FPS, en kötü %1, ısınma ve çökme sayısı
--   SELECT device_model, gpu, count(*) AS ozet, round(avg(avg_fps)::numeric,1) AS fps,
--          round(avg(low1_fps)::numeric,1) AS low1, round(avg((thermal >= 2)::int)*100) AS isinan_yuzde,
--          count(*) FILTER (WHERE crash <> '') AS cokme
--   FROM performans_ozetleri WHERE at > now() - interval '24 hours'
--   GROUP BY 1, 2 ORDER BY ozet DESC;
--   -- son çökmeler
--   SELECT at, device_model, app_version, crash FROM performans_ozetleri WHERE crash <> '' ORDER BY at DESC LIMIT 20;
CREATE TABLE IF NOT EXISTS performans_ozetleri (
    at              TIMESTAMPTZ NOT NULL DEFAULT now(),
    character_id    BIGINT      NOT NULL,
    map_id          INT         NOT NULL,
    level           INT         NOT NULL,
    device_model    TEXT        NOT NULL,
    gpu             TEXT        NOT NULL,
    ram_mb          INT         NOT NULL,
    os              TEXT        NOT NULL,
    renderer        TEXT        NOT NULL,
    app_version     TEXT        NOT NULL,
    period_sec      INT         NOT NULL,
    tier            SMALLINT    NOT NULL,
    scale_3d        REAL        NOT NULL,
    fps_cap         SMALLINT    NOT NULL,
    thermal_limited BOOLEAN     NOT NULL,
    avg_fps         REAL        NOT NULL,
    low1_fps        REAL        NOT NULL,
    max_frame_ms    REAL        NOT NULL,
    hitches         INT         NOT NULL,
    thermal         SMALLINT    NOT NULL,
    mem_mb          INT         NOT NULL,
    vram_mb         INT         NOT NULL,
    nearby          INT         NOT NULL,
    battery         REAL        NOT NULL,
    charging        BOOLEAN     NOT NULL,
    crash           TEXT        NOT NULL DEFAULT ''
);
CREATE INDEX IF NOT EXISTS performans_ozetleri_at_idx ON performans_ozetleri (at);
