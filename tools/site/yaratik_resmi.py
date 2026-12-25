"""Yaratık Defteri'nin resimleri: istemcinin saydam çekimlerini kare, koyu zeminli küçük resme çevirir.

    godot --path client-godot -- --oto-test --yaratik-resimleri --kisi=kod,kod --cikti=<klasör>
    python3 tools/site/yaratik_resmi.py <klasör> [#zemin]

Çıktı: client-godot/Arayuz/yaratiklar/<kod>.jpg (256 px). Zemin verilmezse çekim adının başındaki harita rengi. Ardından
tools/site/resimler.py sitedeki y_<kod>.webp'leri yeniler.
"""
import sys
from pathlib import Path

import numpy as np
from PIL import Image

CIKTI = Path(__file__).resolve().parents[2] / "client-godot" / "Arayuz" / "yaratiklar"
N = 512
zemin = sys.argv[2] if len(sys.argv) > 2 else None
for f in sorted(Path(sys.argv[1]).glob("??????_*.png")):
    renk, kod = f.stem.split("_", 1)
    r = np.array([int((zemin or "#" + renk).lstrip("#")[i:i + 2], 16) for i in (0, 2, 4)], np.float32)
    y, x = np.mgrid[0:N, 0:N] / (N - 1) - 0.5
    isik = np.clip(1.0 - 1.15 * np.hypot(x, y + 0.05), 0.18, 1)[..., None]
    zem = Image.fromarray((r * isik).astype(np.uint8), "RGB")
    im = Image.open(f).convert("RGBA")
    im = im.crop(im.getchannel("A").point(lambda a: 255 if a > 40 else 0).getbbox())
    k = N * 0.9 / max(im.size)
    im = im.resize((round(im.width * k), round(im.height * k)), Image.LANCZOS)
    zem.paste(im, ((N - im.width) // 2, (N - im.height) // 2), im)
    zem.resize((256, 256), Image.LANCZOS).save(CIKTI / f"{kod}.jpg", quality=88)
    print("YAZILDI", kod)
