# Şehrin seyrek çiçekli ağaçlarının kart dokusu (Doga/Agac/cicek.png: yeşil yaprak arasında kırık beyaz elma/alıç çiçeği) ve taş
# saksıların çiçek öbeği (saksi_cicek.glb). Ağacın modeli yeşil ağaçlarınkiyle aynı (agac_a..c), yalnız dokusu değişir.
# İndirme gerekmez: çiçek ve yaprak burada çizilir, geometri agac_uret.py'nindir.
# Bilerek beyaz ve yeşil: pembe kiraz ağacı şehre Japon havası veriyordu (Yavuz, 23.12.2026).
#
#   python3 cicekli_uret.py <çıktı klasörü>          (client-godot/Doga/Agac)
#
# Doku düzeni agac_uret.py'deki yaprak.png ile aynı (2×2 demet, 1024 px); yerleşim Harita/<ad>_sus.json.
import os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage
import agac_uret as A

rng = np.random.default_rng(21)

def tac(px, koyu, acik):
    """Tek taç yaprağı: dibi koyu, ucu açık ve ortadan hafif çentikli. Dibi resmin alt ortasında."""
    y, x = np.mgrid[0:px, 0:px] / (px - 1.0)
    v = 1 - y; u = (x - .5) * 2
    en = .80 * np.sin(np.pi * np.clip(v, 0, 1) ** .72) ** .75
    m = (np.abs(u) < en) & (v < .97 - .12 * np.exp(-(u / .16) ** 2))
    t = np.clip(v, 0, 1)[..., None] ** .8
    c = np.array(koyu) * (1 - t) + np.array(acik) * t
    c *= (1 - .10 * np.abs(np.sin(u * 9))[..., None] * (1 - t * .5))     # damarlar
    c *= (.90 + .10 * (1 - np.abs(u)))[..., None]
    return Image.fromarray(np.dstack([np.clip(c, 0, 255), m * 255.0]).astype('uint8'), 'RGBA')

def cicek(px, ton):
    """Beş taç yapraklı çiçek, ortasında sarı erkek organlar."""
    koyu, acik = ton
    t = Image.new('RGBA', (px, px)); p = tac(int(px * .52), koyu, acik); bas = rng.uniform(0, 72)
    for k in range(5):
        k1 = Image.new('RGBA', (px, px)); k1.alpha_composite(p, ((px - p.width) // 2, px // 2 - p.height))
        g = rng.uniform(.93, 1.04)
        e = np.asarray(k1.rotate(bas + 72 * k + rng.uniform(-6, 6), resample=Image.BICUBIC)).astype(np.float32); e[..., :3] = np.clip(e[..., :3] * g, 0, 255)
        t.alpha_composite(Image.fromarray(e.astype('uint8')))
    d = ImageDraw.Draw(t); c = px / 2
    for _ in range(9):
        a = rng.uniform(0, 6.3); r = px * rng.uniform(.05, .13); q = px * .014
        d.line([(c, c), (c + r * np.cos(a), c + r * np.sin(a))], fill=(150, 130, 80, 255), width=max(1, px // 70))
        d.ellipse([c + r * np.cos(a) - q, c + r * np.sin(a) - q, c + r * np.cos(a) + q, c + r * np.sin(a) + q], fill=(232, 190, 110, 255))
    return t

TON = [((196, 176, 150), (226, 220, 204)), ((206, 190, 164), (232, 227, 212)), ((200, 172, 156), (226, 212, 200))]
YESIL = [((52, 70, 30), (98, 118, 52)), ((44, 62, 28), (84, 106, 48)), ((62, 78, 34), (116, 130, 62))]

def demet(C, Y, S=1024):
    tuval = Image.new('RGBA', (S, S)); d = ImageDraw.Draw(tuval); c = S / 2
    for _ in range(11):
        a = rng.uniform(0, 2 * np.pi); r = S * rng.uniform(.28, .42)
        d.line([(c, c), (c + r * .5 * np.cos(a + .2), c + r * .5 * np.sin(a + .2)), (c + r * np.cos(a), c + r * np.sin(a))], fill=(70, 46, 42, 255), width=8)
    n = 360
    for k in range(n):
        t = k / n; a = rng.uniform(0, 2 * np.pi); yaprak = t < .62 or rng.uniform() < .45     # çiçekler üstte ve seyrek
        r = S * .41 * np.sqrt(rng.uniform()) * (1 - .15 * t) * (1 + .14 * np.sin(4 * a + 1))
        if yaprak: b = int(S * rng.uniform(.075, .115)); q = Y[rng.integers(len(Y))].resize((int(b * .55), b), Image.LANCZOS)
        else: b = int(S * rng.uniform(.055, .085)); q = C[rng.integers(len(C))].resize((b, int(b * rng.uniform(.62, 1))), Image.LANCZOS)
        e = np.asarray(q).astype(np.float32); e[..., :3] = np.clip(e[..., :3] * (.55 + .45 * t) * rng.uniform(.9, 1.08), 0, 255)
        q = Image.fromarray(e.astype('uint8')).rotate(rng.uniform(0, 360), expand=True, resample=Image.BICUBIC)
        tuval.alpha_composite(q, (int(np.clip(c + r * np.cos(a) - q.width / 2, 0, S - q.width)), int(np.clip(c + r * np.sin(a) - q.height / 2, 0, S - q.height))))
    return tuval.resize((S // 2, S // 2), Image.LANCZOS)

def kenar_doldur(im, esik):
    e = np.asarray(im).copy(); i = ndimage.distance_transform_edt(e[..., 3] < esik, return_distances=False, return_indices=True)
    e[..., :3] = e[..., :3][tuple(i)]; return Image.fromarray(e)

def saksi_tepesi(R=.80, H=.72, taban=.74):
    """Taş saksının (cicek_saksi.glb) üstündeki çiçek öbeği: altta yeşil yaprak eteği, üstte çiçek kartları."""
    yp, ck = A.Yuzey(), A.Yuzey()
    for y, n, alt, ust, buyuk in ((yp, 20, -.12, .55, .62), (ck, 34, .05, 1.0, .52)):
        for k in range(n):
            v = A.birim(A.rng.normal(size=3)); v[1] = alt + (ust - alt) * (k + .5) / n
            v[[0, 2]] *= np.sqrt(max(0, 1 - v[1] ** 2)) / np.hypot(v[0], v[2])
            m = v * np.array([R, H, R]) * (.80 if y is yp else .84) + [0, taban, 0]
            d = A.birim(v + [0, .2, 0])
            A.kart(y, m, A.birim(d + A.rng.normal(size=3) * .22), buyuk * A.rng.uniform(.9, 1.1), d, .62 + .38 * max(0, v[1]))
    return [('yaprak', yp), ('cicek', ck)]

if __name__ == '__main__':
    cikti = sys.argv[1]; os.makedirs(cikti, exist_ok=True)
    C = [cicek(256, TON[i % 3]) for i in range(9)]
    Y = [tac(128, *q) for q in YESIL]
    atlas = Image.new('RGBA', (1024, 1024))
    for i in range(4): atlas.paste(demet(C, Y), (i % 2 * 512, i // 2 * 512))
    kenar_doldur(atlas, 100).save(os.path.join(cikti, 'cicek.png'))
    A.rng = np.random.default_rng(5)
    A.yaz(cikti, 'saksi_cicek', saksi_tepesi())
