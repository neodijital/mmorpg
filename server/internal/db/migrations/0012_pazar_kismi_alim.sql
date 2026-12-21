-- 0012: pazarda kısmi alım (0.113.0). Bir ilandan birden çok satış olabilir, satış kaydının anahtarı
-- artık ilan numarası değil, kendi sıra numarası.
ALTER TABLE market_sales DROP CONSTRAINT market_sales_pkey;
ALTER TABLE market_sales ADD COLUMN id BIGSERIAL PRIMARY KEY;
CREATE INDEX market_sales_listing_idx ON market_sales (listing_id);
