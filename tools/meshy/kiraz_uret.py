# Şehrin çiçek açmış süs ağaçları (Doga/Agac/kiraz_a..b.glb), saksıların çiçek öbeği (saksi_cicek.glb), çiçek kartı dokusu (cicek.png) ve yere dökülmüş taç yaprakları
# (tac_yaprak.png). Hiçbir fotoğraf ya da indirme gerekmez: çiçekler burada çizilir, geometri agac_uret.py'nindir.
#
#   python3 kiraz_uret.py <çıktı klasörü>          (client-godot/Doga/Agac)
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
        d.line([(c, c), (c + r * np.cos(a), c + r * np.sin(a))], fill=(176, 70, 96, 255), width=max(1, px // 70))
        d.ellipse([c + r * np.cos(a) - q, c + r * np.sin(a) - q, c + r * np.cos(a) + q, c + r * np.sin(a) + q], fill=(232, 190, 110, 255))
    return t

TON = [((200, 84, 122), (242, 180, 198)), ((212, 108, 140), (247, 203, 214)), ((190, 70, 110), (232, 152, 176))]

def demet(C, S=1024):
    tuval = Image.new('RGBA', (S, S)); d = ImageDraw.Draw(tuval); c = S / 2
    for _ in range(11):
        a = rng.uniform(0, 2 * np.pi); r = S * rng.uniform(.28, .42)
        d.line([(c, c), (c + r * .5 * np.cos(a + .2), c + r * .5 * np.sin(a + .2)), (c + r * np.cos(a), c + r * np.sin(a))], fill=(70, 46, 42, 255), width=8)
    n = 330
    for k in range(n):
        t = k / n; a = rng.uniform(0, 2 * np.pi)
        r = S * .41 * np.sqrt(rng.uniform()) * (1 - .15 * t) * (1 + .14 * np.sin(4 * a + 1))
        b = int(S * rng.uniform(.066, .108)); q = C[rng.integers(len(C))].resize((b, int(b * rng.uniform(.62, 1))), Image.LANCZOS)
        e = np.asarray(q).astype(np.float32); e[..., :3] = np.clip(e[..., :3] * (.62 + .38 * t) * rng.uniform(.92, 1.05), 0, 255)
        q = Image.fromarray(e.astype('uint8')).rotate(rng.uniform(0, 360), expand=True, resample=Image.BICUBIC)
        tuval.alpha_composite(q, (int(np.clip(c + r * np.cos(a) - q.width / 2, 0, S - q.width)), int(np.clip(c + r * np.sin(a) - q.height / 2, 0, S - q.height))))
    return tuval.resize((S // 2, S // 2), Image.LANCZOS)

def kenar_doldur(im, esik):
    e = np.asarray(im).copy(); i = ndimage.distance_transform_edt(e[..., 3] < esik, return_distances=False, return_indices=True)
    e[..., :3] = e[..., :3][tuple(i)]; return Image.fromarray(e)

def yer_yapraklari(S=1024, n=1000):
    """Ağacın altına dökülen yapraklar: ortada sık, kenarda seyrek."""
    t = Image.new('RGBA', (S, S)); P = [tac(64, *q) for q in TON]
    for _ in range(n):
        a = rng.uniform(0, 2 * np.pi); r = S * .46 * rng.uniform() ** .62; b = int(rng.uniform(9, 16))
        q = P[rng.integers(3)].resize((b, max(5, int(b * rng.uniform(.5, 1)))), Image.LANCZOS).rotate(rng.uniform(0, 360), expand=True, resample=Image.BICUBIC)
        t.alpha_composite(q, (int(S / 2 + r * np.cos(a) - q.width / 2), int(S / 2 + r * np.sin(a) - q.height / 2)))
    return t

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
    atlas = Image.new('RGBA', (1024, 1024))
    for i in range(4): atlas.paste(demet(C), (i % 2 * 512, i // 2 * 512))
    kenar_doldur(atlas, 100).save(os.path.join(cikti, 'cicek.png'))
    kenar_doldur(yer_yapraklari(), 40).save(os.path.join(cikti, 'tac_yaprak.png'))
    A.rng = np.random.default_rng(5)
    def kiraz(ad, *olcu):
        y = A.agac(*olcu)
        y[1][1].C = [tuple(.34 + .66 * np.array(c)) for c in y[1][1].C]   # çiçek ışığı geçirir: tacın içi yapraktaki kadar kararmaz
        A.yaz(cikti, ad, y)
    kiraz('kiraz_a', 7.8, 4.1, .27, 11, 9, .40)    # geniş taçlı, meydan ağacı
    kiraz('kiraz_b', 6.2, 2.8, .17, 8, 8, .42)     # küçük süs ağacı
    A.yaz(cikti, 'saksi_cicek', saksi_tepesi())
