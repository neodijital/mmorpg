#!/usr/bin/env python3
"""Kızıl Kanyon ve Kül Dağları için hesapla üretilen dokulu süs modelleri (kredisiz; yalnız numpy + pillow).

  python3 tools/meshy/yontu_kit.py <ağaç kabuğu renk.jpg> <ağaç kabuğu nor_gl.jpg>     (Poly Haven bark_brown_02, CC0, 1K)

Çıktı client-godot/Doga/Bitki/ (OBJ: tabanı y=0, en büyük boyu 1; yanında .mtl, .jpg, varsa _normal.jpg):
  Kit_Kazik         ork kalesinin sivri kazık duvarı (bir parça 4 m)
  Kit_Kaburga       kuma gömülü dev yaratık iskeleti (omurga ve kaburgalar)
  Kit_SancakOrk     parça parça kızıl ork sancağı, Kit_SancakIblis: kara iblis sancağı
  Kit_BazaltSutun   altıgen bazalt sütun kümesi (kara cam)
"""
import math, os, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter

CIK = os.path.join(os.path.dirname(os.path.abspath(__file__)), "../../client-godot/Doga/Bitki")
R = np.random.default_rng(7)


class Orgu:
    def __init__(s): s.v, s.t, s.n, s.f = [], [], [], []

    def ucgen(s, p, uv, n=None):
        p = np.asarray(p, float)
        if n is None:
            m = np.cross(p[1] - p[0], p[2] - p[0]); n = [m / (np.linalg.norm(m) + 1e-9)] * 3
        k = len(s.v)
        s.v += list(p); s.t += list(uv); s.n += list(n); s.f.append((k, k + 1, k + 2))

    def boru(s, yol, yaricap, kenar, uv, sivri=False, donuk=0.0):
        """yol: noktalar; yaricap: her noktada; uv(u 0..1, v metre) → doku yeri."""
        yol = np.asarray(yol, float); h = []; boy = 0
        for i, p in enumerate(yol):
            d = yol[min(i + 1, len(yol) - 1)] - yol[max(i - 1, 0)]; d /= np.linalg.norm(d)
            a = np.cross(d, [0.31, 0.2, 0.93]); a /= np.linalg.norm(a); b = np.cross(d, a)
            if i: boy += np.linalg.norm(p - yol[i - 1])
            h.append([(p + (a * math.cos(q) + b * math.sin(q)) * yaricap[i], a * math.cos(q) + b * math.sin(q), uv(k / kenar, boy))
                      for k in range(kenar + 1) for q in [donuk + k * 2 * math.pi / kenar]])
        for x, y in zip(h, h[1:]):
            for k in range(kenar):
                a, b, c, d = x[k], x[k + 1], y[k], y[k + 1]
                for u in ((a, b, c), (b, d, c)):
                    q = [w[0] for w in u]
                    m = np.cross(q[1] - q[0], q[2] - q[0])
                    if np.linalg.norm(m) < 1e-7: continue
                    if np.dot(m, u[0][1] + u[1][1] + u[2][1]) < 0: u = (u[0], u[2], u[1])
                    s.ucgen([w[0] for w in u], [w[2] for w in u], [w[1] for w in u])

    def yaz(s, ad, doku=None):
        v = np.array(s.v); v[:, [0, 2]] -= (v[:, [0, 2]].max(0) + v[:, [0, 2]].min(0)) / 2
        olcu = (v.max(0) - v.min(0)).max(); v /= olcu
        doku = doku or ad
        with open(f"{CIK}/{ad}.obj", "w") as f:
            f.write(f"mtllib {ad}.mtl\no {ad}\n")
            f.writelines("v %.5f %.5f %.5f\n" % tuple(p) for p in v)
            f.writelines("vt %.4f %.4f\n" % tuple(p) for p in s.t)
            f.writelines("vn %.3f %.3f %.3f\n" % tuple(p) for p in s.n)
            f.write(f"usemtl {doku}\ns 1\n")
            f.writelines("f " + " ".join(f"{i+1}/{i+1}/{i+1}" for i in t) + "\n" for t in s.f)
        open(f"{CIK}/{ad}.mtl", "w").write(f"newmtl {doku}\nKd 1 1 1\nmap_Kd {doku}.jpg\n")
        print(ad, len(s.f), "üçgen, en büyük boyu", round(float(olcu), 2), "m, y", round(float(v[:, 1].min()), 2), round(float(v[:, 1].max()), 2))


def gur(n, olcek, k=4):
    """Döşenen gri gürültü (n×n, 0..1)."""
    t = np.zeros((n, n)); a = 1; g = 0
    for _ in range(k):
        m = R.random((olcek, olcek)); m = np.pad(m, 1, mode="wrap")
        im = Image.fromarray((m * 255).astype(np.uint8)).resize((int(n * (olcek + 2) / olcek),) * 2, Image.BICUBIC)
        o = im.size[0] // (olcek + 2); t += a * np.asarray(im, float)[o:o + n, o:o + n] / 255; g += a; a *= .5; olcek = min(olcek * 2, n // 2)
    return t / g


def kazik():
    o = Orgu()
    for i in range(9):
        x = i * 0.45 + R.uniform(-.05, .05); h = R.uniform(2.7, 3.7); r = R.uniform(.20, .27)
        e, z = R.uniform(-.12, .12), R.uniform(-.08, .08); u0 = R.random()
        o.boru([(x, -.3, z), (x + e * .7, h * .78, z + R.uniform(-.05, .05)), (x + e, h, z)], [r * 1.05, r * .9, .015], 6,
               lambda u, v, u0=u0: (u * .45 + u0, v * .30 + u0))
    for y in (0.9, 2.0):
        o.boru([(-.3, y, .27), (3.9, y + R.uniform(-.1, .1), .27)], [.10, .08], 5, lambda u, v: (u * .3, v * .3))
    o.yaz("Kit_Kazik")


def kaburga():
    o = Orgu(); uv = lambda u, v: (u, v * .22)
    n = 9
    om = [(0, 1.9 + 1.5 * math.sin(math.pi * t) - 1.6 * t * t, 14 * (t - .5)) for t in np.linspace(0, 1, 15)]
    o.boru(om, [.16 + .26 * math.sin(math.pi * min(1, .15 + t)) for t in np.linspace(0, 1, 15)], 6, uv)
    for t in np.linspace(.03, .97, 14):          # omur çıkıntıları
        p = np.array([np.interp(t, np.linspace(0, 1, 15), [q[k] for q in om]) for k in range(3)])
        o.boru([p, p + (0, .75 + .3 * math.sin(math.pi * t), -.25)], [.17, .03], 4, uv)
    for i in range(n):
        t = .12 + .72 * i / (n - 1); p = np.array([np.interp(t, np.linspace(0, 1, 15), [q[k] for q in om]) for k in range(3)])
        b = 1.5 + 2.3 * math.sin(math.pi * (t * .9 + .1))
        for y in (-1, 1):
            son = 1.0 if R.random() > .28 else R.uniform(.45, .7)
            a = [i * son / 7 for i in range(8)]
            yol = [p + (y * b * math.sin(q * 2.35), .25 * math.sin(q * 3) - (p[1] + .5) * (1 - math.cos(q * 1.75)) / 1.18, .55 * q) for q in a]
            o.boru(yol, [.19 * (1 - .55 * q) for q in a], 5, uv)
    o.yaz("Kit_Kaburga")
    g, h, c = gur(512, 5), gur(512, 40, 3), gur(512, 9, 5)
    k = np.dstack([222 - 60 * g, 205 - 72 * g, 170 - 78 * g]) * (0.72 + .4 * h)[..., None]
    k *= (1 - .45 * np.clip((c - .55) * 6, 0, 1))[..., None]
    kaydet(k, "Kit_Kaburga")


def kaydet(k, ad): Image.fromarray(np.clip(k, 0, 255).astype(np.uint8)).save(f"{CIK}/{ad}.jpg", quality=90)


def sancak(ad, zemin, sekil, tarz):
    o = Orgu(); ahsap = lambda u, v: (.80 + u * .18, (v * .25) % 1 if v < 3.99 else .99)
    o.boru([(0, -.3, 0), (.05, 2.4, 0), (0, 5.2, 0)], [.10, .085, .06], 6, lambda u, v: (.80 + .18 * u, v / 6))
    o.boru([(0, 5.15, 0), (0, 5.75, 0)], [.13, .01], 4, lambda u, v: (.80 + .18 * u, v / 6))
    o.boru([(-.95, 4.75, .09), (.95, 4.8, .09)], [.05, .05], 5, lambda u, v: (.80 + .18 * u, v / 6))
    nx, ny = 6, 7
    def nok(i, j):
        x = -.8 + 1.6 * i / nx; al = 2.9 + (.45 * ((i * 5) % 3) / 2 + (.25 if i in (0, nx) else 0))   # yırtık etek
        y = 4.72 - (4.72 - (4.72 - al)) * j / ny
        z = .16 + .10 * math.sin(x * 4.2 + j * .8) * j / ny + .10 * (j / ny) ** 2
        return np.array([x * (1 - .06 * j / ny), y, z]), (.02 + .74 * i / nx, 1 - .02 - .96 * (4.72 - y) / 3.4)
    P = [[nok(i, j) for i in range(nx + 1)] for j in range(ny + 1)]
    for j in range(ny):
        for i in range(nx):
            a, b, c, d = P[j][i], P[j][i + 1], P[j + 1][i], P[j + 1][i + 1]
            for u in ((a, c, b), (b, c, d)):
                o.ucgen([w[0] for w in u], [w[1] for w in u]); o.ucgen([w[0] - (0, 0, .015) for w in u[::-1]], [w[1] for w in u[::-1]])
    o.yaz(ad)
    im = Image.new("RGB", (512, 512), zemin); d = ImageDraw.Draw(im)
    cx, cy = 196, 190
    if tarz == "ork":            # boynuzlu kafatası
        d.ellipse((cx - 72, cy - 78, cx + 72, cy + 46), fill=sekil); d.rectangle((cx - 40, cy + 20, cx + 40, cy + 88), fill=sekil)
        for y in (-1, 1):
            d.polygon([(cx + y * 58, cy - 48), (cx + y * 150, cy - 120), (cx + y * 128, cy - 26), (cx + y * 70, cy - 2)], fill=sekil)
            d.polygon([(cx + y * 14, cy - 18), (cx + y * 56, cy - 34), (cx + y * 50, cy + 12), (cx + y * 20, cy + 14)], fill=zemin)
            d.polygon([(cx + y * 40, cy + 92), (cx + y * 62, cy + 14), (cx + y * 22, cy + 60)], fill=sekil)
        d.polygon([(cx, cy + 18), (cx - 12, cy + 44), (cx + 12, cy + 44)], fill=zemin)
        for x in (-24, -8, 8, 24): d.line((cx + x, cy + 60, cx + x, cy + 90), fill=zemin, width=5)
    else:                        # alevli göz
        for k in range(12):
            a = k * math.pi / 6; r = 150 if k % 2 == 0 else 112
            d.polygon([(cx + math.cos(a) * r, cy + math.sin(a) * r), (cx + math.cos(a + .26) * 74, cy + math.sin(a + .26) * 74), (cx + math.cos(a - .26) * 74, cy + math.sin(a - .26) * 74)], fill=sekil)
        d.ellipse((cx - 84, cy - 84, cx + 84, cy + 84), fill=sekil); d.ellipse((cx - 62, cy - 62, cx + 62, cy + 62), fill=zemin)
        d.ellipse((cx - 14, cy - 54, cx + 14, cy + 54), fill=sekil)
    d.line((14, 0, 14, 512), fill=sekil, width=9); d.line((378, 0, 378, 512), fill=sekil, width=9)
    im = im.filter(ImageFilter.GaussianBlur(1.2)); k = np.asarray(im, float)
    ip, leke = np.sin(np.arange(512) * 1.6), gur(512, 6, 5)
    k = k * (.80 + .05 * ip[None, :, None] + .05 * ip[:, None, None]) * (.55 + .85 * leke)[..., None]
    k[:, 402:] = (np.array([92, 66, 46]) * (.6 + .8 * gur(512, 24, 3))[..., None])[:, 402:]
    kaydet(k, ad)


def bazalt():
    o = Orgu(); q = []
    for i in range(-3, 4):
        for j in range(-3, 4):
            x, z = i * .92 + (j % 2) * .46, j * .80
            d = math.hypot(x, z)
            if d < 2.7: q.append((x, z, max(.5, (3.9 - d * 1.15) * R.uniform(.72, 1.15))))
    for x, z, h in q:
        eg = (R.uniform(-.1, .1), R.uniform(-.1, .1)); u0 = R.random()
        halka = lambda y: [np.array([x + eg[0] * y / 3 + .49 * math.cos(a), y, z + eg[1] * y / 3 + .49 * math.sin(a)]) for a in np.arange(7) * math.pi / 3 + math.pi / 6]
        a, b = halka(-.4), halka(h)
        for k in range(6):
            for u, t in (((a[k], b[k], a[k + 1]), ((k / 6, 0), (k / 6, h * .22), ((k + 1) / 6, 0))), ((a[k + 1], b[k], b[k + 1]), (((k + 1) / 6, 0), (k / 6, h * .22), ((k + 1) / 6, h * .22)))):
                o.ucgen(u, [(p * .6 + u0, r) for p, r in t])
        for k in range(1, 5):
            o.ucgen((b[0], b[k + 1], b[k]), [(u0 + p[0] * .3, p[2] * .3) for p in (b[0], b[k + 1], b[k])])
    o.yaz("Kit_BazaltSutun")
    boyuna = np.asarray(Image.fromarray((gur(512, 32, 3) * 255).astype(np.uint8)).resize((512, 4096)).crop((0, 0, 512, 512)), float) / 255
    g = gur(512, 7, 5)
    kaydet(np.dstack([74, 78, 90] * np.ones((512, 512, 1))) .reshape(512, 512, 3) * (.45 + .7 * boyuna + .5 * (g - .5))[..., None], "Kit_BazaltSutun")


if __name__ == "__main__":
    kabuk, nor = sys.argv[1:3]
    kazik(); kaburga()
    sancak("Kit_SancakOrk", (128, 24, 18), (28, 20, 18), "ork")
    sancak("Kit_SancakIblis", (34, 28, 32), (214, 92, 26), "iblis")
    bazalt()
    k = np.asarray(Image.open(kabuk).convert("RGB").resize((512, 512), Image.LANCZOS), float)
    kaydet(k * [1.25, 1.12, 1.0], "Kit_Kazik")
    Image.open(nor).convert("RGB").resize((512, 512), Image.LANCZOS).save(f"{CIK}/Kit_Kazik_normal.jpg", quality=90)
