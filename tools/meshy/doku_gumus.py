# Koyu demir/kahve tonlu zırh dokusunu gümüşe çevirir: az doygun (metal) pikseller açık, hafif soğuk gri olur;
# doygun (deri kayış, kumaş) pikseller kahverengi kalır, biraz açılır. Giyim/<model>_*.jpg üzerinde yerinde çalışır.
# python3 doku_gumus.py <doku.jpg> [--parlak=1.0] [--esik=70]
#   parlak: metal parlaklık çarpanı; esik: bu doygunluğun (0-255) altı metal sayılır (geçiş ±20).
import sys
import numpy as np
from PIL import Image

path = sys.argv[1]
opt = dict(a[2:].split('=') for a in sys.argv[2:] if a.startswith('--'))
parlak = float(opt.get('parlak', 1.0))
esik = float(opt.get('esik', 70))

img = Image.open(path).convert('RGB')
rgb = np.asarray(img).astype(np.float32)
sat = np.asarray(img.convert('HSV'))[..., 1].astype(np.float32)
luma = rgb @ np.array([0.299, 0.587, 0.114], np.float32)

# Metal: gri tonu yayılır (kontrast korunur), ortalama açık gümüşe çekilir, mavimsi hafif ton.
lo, hi = np.percentile(luma, [5, 95])
t = np.clip((luma - lo) / max(hi - lo, 1), 0, 1)
gray = (35 + (t ** 1.4) * 125) * parlak
metal = np.stack([gray * 0.95, gray * 0.99, gray * 1.07], -1)
# Deri/kumaş: kendi rengi, biraz açılmış.
deri = np.clip(rgb * 1.25, 0, 255)
m = np.clip((esik + 20 - sat) / 40, 0, 1)[..., None]
out = np.clip(metal * m + deri * (1 - m), 0, 255).astype(np.uint8)
Image.fromarray(out).save(path, quality=88)
print('GUMUS', path, 'metal oranı', round(float(m.mean()), 2))
