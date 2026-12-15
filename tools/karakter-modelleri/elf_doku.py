"""Elf dokuları: Quaternius RPG Characters dokularından elflere özgü renkler üretir.

Kullanım:  python3 elf_doku.py <kaynak_klasör> <hedef_klasör>
Kaynak klasörde Warrior_, Ranger_, Wizard_, Cleric_ ve Wizard_Staff_Texture.png olmalı.
Hedefe <Ad>_Texture_Elf.png yazar. Ten açılır ve soğur; kahverengi deriler altın-taba, saçlar sarıya döner;
kırmızı ve mavi kumaşlar orman yeşili / zümrüt olur; gri metal gümüş-yeşil (mithril) parlar.
"""
import sys
import numpy as np
from PIL import Image


def rgb_to_hsv(a):
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    mx = a.max(-1); mn = a.min(-1); d = mx - mn
    h = np.zeros_like(mx)
    m = d > 1e-6
    rc = np.where(m & (mx == r), ((g - b) / np.where(m, d, 1)) % 6, 0)
    gc = np.where(m & (mx == g) & (mx != r), (b - r) / np.where(m, d, 1) + 2, 0)
    bc = np.where(m & (mx == b) & (mx != r) & (mx != g), (r - g) / np.where(m, d, 1) + 4, 0)
    h = (rc + gc + bc) * 60.0
    s = np.where(mx > 1e-6, d / np.where(mx > 1e-6, mx, 1), 0)
    return h % 360, s, mx


def hsv_to_rgb(h, s, v):
    c = v * s
    hp = (h % 360) / 60.0
    x = c * (1 - np.abs(hp % 2 - 1))
    z = np.zeros_like(h)
    conds = [(hp < 1), (hp < 2), (hp < 3), (hp < 4), (hp < 5), (hp <= 6)]
    rs = [c, x, z, z, x, c]; gs = [x, c, c, x, z, z]; bs = [z, z, x, c, c, x]
    r = np.select(conds, rs); g = np.select(conds, gs); b = np.select(conds, bs)
    mm = v - c
    return np.stack([r + mm, g + mm, b + mm], -1)


# Sınıfa göre kumaş renkleri (ton derecesi, doygunluk çarpanı, parlaklık çarpanı)
PALETTE = {
    "Warrior": dict(red=(150, 1.0, 0.95), blue=(150, 0.9, 1.0), metal_tint=(165, 0.10, 1.18)),
    "Ranger":  dict(red=(42, 0.75, 1.35), blue=(140, 1.0, 1.0), metal_tint=(165, 0.08, 1.15)),
    "Wizard":  dict(red=(150, 1.0, 1.0), blue=(158, 0.85, 1.15), metal_tint=(165, 0.06, 1.1)),
    "Cleric":  dict(red=(150, 1.0, 1.0), blue=(150, 1.0, 1.0), metal_tint=(45, 0.12, 1.1)),
    "Wizard_Staff": dict(red=(150, 1.0, 1.0), blue=(150, 0.9, 1.1), metal_tint=(165, 0.06, 1.1)),
}


def elfify(path_in, path_out, pal):
    im = np.asarray(Image.open(path_in).convert("RGB")).astype(np.float32) / 255.0
    h, s, v = rgb_to_hsv(im)
    H, S, V = h.copy(), s.copy(), v.copy()

    skin = (h >= 15) & (h <= 38) & (s >= 0.22) & (s <= 0.6) & (v >= 0.72)
    brown = (h >= 10) & (h <= 50) & (s >= 0.2) & ~skin
    red = ((h < 12) | (h >= 330)) & (s >= 0.35)
    blue = (h >= 195) & (h <= 265) & (s >= 0.3)
    green = (h >= 90) & (h < 195) & (s >= 0.2)
    metal = (s < 0.16) & (v > 0.2) & (v < 0.93)

    # Ten: daha açık, hafif soğuk (elf).
    H[skin] = 26; S[skin] = s[skin] * 0.8; V[skin] = np.minimum(1, v[skin] * 1.02)
    # Kahverengiler (deri, saç, ahşap): altın-taba, açık.
    H[brown] = 38 + (h[brown] - 30) * 0.3
    S[brown] = np.clip(s[brown] * 0.85, 0, 1)
    V[brown] = np.clip(v[brown] * 1.35 + 0.06, 0, 1)
    # Kırmızı ve mavi kumaşlar: orman yeşilleri.
    for mask, key in ((red, "red"), (blue, "blue")):
        hh, sm, vm = pal[key]
        H[mask] = hh; S[mask] = np.clip(s[mask] * sm, 0, 1); V[mask] = np.clip(v[mask] * vm, 0, 1)
    # Var olan yeşiller biraz daha canlı ve açık.
    S[green] = np.clip(s[green] * 1.1, 0, 1); V[green] = np.clip(v[green] * 1.12, 0, 1)
    # Gri metal: gümüş, hafif yeşil/altın yansıma.
    th, ts, tv = pal["metal_tint"]
    H[metal] = th; S[metal] = np.maximum(s[metal], ts); V[metal] = np.clip(v[metal] * tv + 0.04, 0, 1)

    out = hsv_to_rgb(H, S, V)
    Image.fromarray((np.clip(out, 0, 1) * 255 + 0.5).astype(np.uint8)).save(path_out, optimize=True)


if __name__ == "__main__":
    src, dst = sys.argv[1], sys.argv[2]
    for name, pal in PALETTE.items():
        elfify(f"{src}/{name}_Texture.png", f"{dst}/{name}_Texture_Elf.png", pal)
        print("yazıldı:", f"{dst}/{name}_Texture_Elf.png")
