-- 0018: resmî site ve ekip paneli (server/internal/login/web*.go, internal/store/web.go).

-- destek: bu hesap ekip panelinde talepleri cevaplayabilir. Yönetici yetkisi buradan değil, karakter adından gelir
-- (genel.yaml → gm.karakterler).
ALTER TABLE accounts ADD COLUMN IF NOT EXISTS destek BOOLEAN NOT NULL DEFAULT FALSE;

-- Haberler. kind: 1 duyuru, 2 etkinlik, 3 güncelleme. body düz yazıdır: boş satır paragraf, "## " başlık, "- " madde.
CREATE TABLE IF NOT EXISTS news (
    id           BIGSERIAL   PRIMARY KEY,
    kind         SMALLINT    NOT NULL,
    title        TEXT        NOT NULL,
    summary      TEXT        NOT NULL,
    body         TEXT        NOT NULL,
    image        TEXT        NOT NULL DEFAULT '',
    author       TEXT        NOT NULL DEFAULT '',
    published_at TIMESTAMPTZ NOT NULL DEFAULT now(),
    hidden       BOOLEAN     NOT NULL DEFAULT FALSE
);
CREATE INDEX IF NOT EXISTS news_published_idx ON news (published_at DESC);

-- Panelin oyun sunucusundan istediği işler: oyundaki durum (posta, ceza) yalnız onun belleğindedir. Oyun sunucusu birkaç
-- saniyede bir okur ve işi yazdığı işlemde satırı siler (internal/game/panel.go).
CREATE TABLE IF NOT EXISTS panel_jobs (
    id         BIGSERIAL   PRIMARY KEY,
    kind       TEXT        NOT NULL,   -- posta, ceza
    payload    JSONB       NOT NULL,
    created_at TIMESTAMPTZ NOT NULL DEFAULT now()
);

INSERT INTO news (kind, title, summary, body, image, author, published_at) VALUES
(2, 'Klan Kale Savaşı: Taht Vadisi seni bekliyor',
 'Her pazar 22.00''de klanlar Taht Vadisi''ndeki kale için savaşıyor. Tahtı ve kuleleri tut, puan topla, kalenin sahibi ol.',
 'Taht yüz yıldır boş. Her pazar saat 22.00''de klanlar onun için Taht Vadisi''nde buluşuyor.

## Nasıl katılırsın?
- Klanının lideri ya da yardımcısı klanı savaşa kaydettirir.
- Karakterinin en az 35. seviye olması gerekir.
- Savaş 40 dakika sürer. Tahtı ve kuleleri tutan klan puan toplar, en çok puanı toplayan klan kalenin sahibi olur.',
 'taht', 'Diyarlar Ekibi', '2026-12-23 18:00+03'),
(3, 'Güneş Mührü: oyunun hikâyesi başladı',
 'Kül Ejderi uyanıyor, Güneş Mührü sekiz parça. Artık her bölgenin kendi hikâyesi, konuşan kişileri ve toplanacak bir parçası var.',
 'Yüz yıl önce Kül Ejderi göğü kararttı. İnsanların imparatoru ile elflerin kraliçesi onu birlikte dağın altına kapattı. Bu yıl mühür kırıldı.

## Neler geldi?
- Açılışta resimli anlatım: insanlar ve elfler aynı olayı kendi gözünden dinler.
- Her bölgede konuşan kişiler ve bölgenin bekçisine giden bir hikâye.
- Güneş Mührü''nün sekiz parçası. Hepsini toplayınca hikâyenin sonunu görürsün.
- Hikâye ekranında bölümleri ve tanıdığın yaratıkları istediğin zaman yeniden okuyabilirsin.',
 'muhur', 'Diyarlar Ekibi', '2026-12-25 01:00+03'),
(3, 'Hesabın ve eşyan artık daha güvende',
 'Eşya kilidi, yanlışlıkla silineni geri alma, kurtarma kodu, parti ilanları ve destek talepleri oyunda.',
 'Oyuncuların en çok canını yakan konuları tek tek ele aldık.

## Eşyan
- Değer verdiğin eşyayı kilitle. Kilitli eşya satılmaz, atılmaz, takas edilmez.
- Tüccara yanlışlıkla sattığın eşyayı geri al. Çöpe attığın eşyayı da oyundan çıkana kadar 10 katı Gold ödeyerek geri alabilirsin.

## Hesabın
- Kurtarma kodunu al ve sakla. Şifreni unutursan hesabını onunla geri alırsın.
- Karakterini silersen 7 gün, hesabını silersen 30 gün içinde vazgeçebilirsin.

## Destek
- Her şikâyetin, hatanın ve sorunun bir numarası var. Durumunu ve cevabını oyunda "Taleplerim" ekranından izle.
- Ceza alan oyuncu sebebini ve bitiş tarihini görür, itiraz edebilir.',
 'aurelia', 'Diyarlar Ekibi', '2026-12-25 09:00+03');
