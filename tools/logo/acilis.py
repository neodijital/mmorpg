"""Oyun açılırken görünen ilk ekranı çizer (Godot'nun kendi logosunun yerine): koyu zemin, hafif ışık, Elvoras logosu.
Logo değişince: python3 tools/logo/acilis.py  →  client-godot/Arayuz/acilis.png (project.godot, boot_splash/image).
Kenar rengi project.godot'taki boot_splash/bg_color ile aynıdır, geniş telefonlarda yanlar dikişsiz dolar."""
import os
import numpy as np
from PIL import Image

KLASOR = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "client-godot", "Arayuz")
W, H = 1600, 900
KENAR, ORTA = np.array([11, 14, 22.0]), np.array([22, 32, 52.0])

y, x = np.mgrid[0:H, 0:W]
isik = np.clip(1 - np.hypot((x - W / 2) / (W * .46), (y - H / 2) / (H * .46)), 0, 1)
isik = (isik * isik * (3 - 2 * isik))[..., None]
zemin = KENAR + (ORTA - KENAR) * isik
zemin += np.where(isik > 0, np.random.default_rng(1).random((H, W, 1)) - .5, 0)   # renk basamakları görünmesin
im = Image.fromarray(np.rint(zemin).astype(np.uint8), "RGB")

logo = Image.open(os.path.join(KLASOR, "logo.png")).convert("RGBA")
logo = logo.crop(logo.getbbox())
logo = logo.resize((820, round(logo.height * 820 / logo.width)), Image.LANCZOS)
im.paste(logo, ((W - logo.width) // 2, (H - logo.height) // 2), logo)
im.save(os.path.join(KLASOR, "acilis.png"))
