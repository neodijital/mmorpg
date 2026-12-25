-- 0017: destek talepleri (tiket). Her şikâyet, hata, öneri ve itiraz numaralı bir taleptir; oyuncu ile ekip altında
-- yazışır (internal/store/ticket.go, internal/game/ticket.go; sitede internal/login/web_*.go).

-- status: 0 ekibi bekliyor, 1 cevaplandı (oyuncuyu bekliyor), 2 kapandı. closed_at yalnız 2'de doludur.
ALTER TABLE reports ADD COLUMN IF NOT EXISTS status     SMALLINT    NOT NULL DEFAULT 0;
ALTER TABLE reports ADD COLUMN IF NOT EXISTS updated_at TIMESTAMPTZ NOT NULL DEFAULT now();
-- unread: ekip yazdı, oyuncu henüz açıp okumadı.
ALTER TABLE reports ADD COLUMN IF NOT EXISTS unread     BOOLEAN     NOT NULL DEFAULT FALSE;
UPDATE reports SET status = 2, updated_at = closed_at WHERE closed_at IS NOT NULL;
CREATE INDEX IF NOT EXISTS reports_reporter_idx ON reports (reporter_account, id);

-- İlk yazı reports.note'tadır; burada sonraki yazışma durur. author: ekipten yazanın adı (oyuncuya gösterilmez).
CREATE TABLE IF NOT EXISTS report_messages (
    id         BIGSERIAL   PRIMARY KEY,
    report_id  BIGINT      NOT NULL REFERENCES reports(id) ON DELETE CASCADE,
    staff      BOOLEAN     NOT NULL,
    author     TEXT        NOT NULL,
    body       TEXT        NOT NULL,
    created_at TIMESTAMPTZ NOT NULL DEFAULT now()
);
CREATE INDEX IF NOT EXISTS report_messages_report_idx ON report_messages (report_id, id);
INSERT INTO report_messages (report_id, staff, author, body, created_at)
    SELECT id, TRUE, closed_by, resolution, closed_at FROM reports WHERE closed_at IS NOT NULL AND resolution <> '';
