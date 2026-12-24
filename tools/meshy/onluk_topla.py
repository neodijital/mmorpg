#!/usr/bin/env python3
"""Zırhın önünde (ve arkasında) bacakların arasından sarkan dar kumaş: koşarken yelpaze gibi açılmaz.

Otomatik iskelet kumaşın sol yarısını sol, sağ yarısını sağ bacağa bağlıyor; bacaklar açılınca dar şerit bir metrelik yelpazeye
dönüyordu. Kumaş renginden bulunur, kalçadan aşağı indikçe iki uyluğa dengeli bağlanır: adımda ortada düz sarkar, eğilince
bacakla gelir. Yalnız JOINTS_0/WEIGHTS_0 değişir.

  python3 onluk_topla.py <girdi.glb> <cikti.glb> [--renk=mavi|kizil|buz] [--konum=0.1 [--alt=0.3]] [--en=0.2] [--pay=0.6] [--yan=0.35] [--genis=3] [--doy=0.45]
    konum: renk ayırt etmiyorsa bacak eksenine bundan uzak orta ön bölge de kumaş sayılır, alt yüksekliğine kadar (m)
    en: gövde ortasından bu uzaklığa kadarki kumaş   pay: uçta uylukların toplam payı (kalanı kalça)
    yan: kendi tarafındaki uyluğa ek eğilim (0: tam ortak, 1: eskisi gibi yelpaze)   genis: renkli köşelerden kenar süsüne yayılma adımı
    doy: en az doygunluk; zırhın metali de kumaşın tonundaysa yükseltilir
"""
import colorsys
import sys
import numpy as np
from bas_bagla import Glb

TON = {"mavi": (0.61, 0.08, 0.55), "kizil": (0.0, 0.05, 0.45), "buz": (0.55, 0.06, 0.2)}   # ton, sapma, en az doygunluk


def main():
    arg = [a for a in sys.argv[1:] if not a.startswith("--")]
    o = dict(a[2:].split("=", 1) for a in sys.argv[1:] if a.startswith("--"))
    en, pay, yan, genis = float(o.get("en", .2)), float(o.get("pay", .6)), float(o.get("yan", .35)), int(o.get("genis", 3))
    ton, sapma, doy = TON.get(o.get("renk"), (0, -1, 2)); doy = float(o.get("doy", doy))
    g = Glb(arg[0]); at = g.p["attributes"]
    P, UV, J, W = (g.ozellik(k) for k in ("POSITION", "TEXCOORD_0", "JOINTS_0", "WEIGHTS_0")); X = P.astype(float)
    F = g.oku(g.p["indices"]).reshape(-1, 3).astype(int); k = {a.split(":")[-1]: v for a, v in g.kemikler().items()}
    img = g.renk(); h, w = img.shape[:2]
    c = np.stack([img[(UV[F[:, j], 1] % 1 * h).astype(int) % h, (UV[F[:, j], 0] % 1 * w).astype(int) % w] for j in range(3)]).mean(0)
    u = UV[F].mean(1) % 1; c = (c + img[(u[:, 1] * h).astype(int) % h, (u[:, 0] * w).astype(int) % w]) / 2
    H = np.array([colorsys.rgb_to_hsv(*(x / 255)) for x in c])
    d = np.abs(H[:, 0] - ton); d = np.minimum(d, 1 - d)
    _, es = np.unique(np.round(P, 4), axis=0, return_inverse=True); es = es.ravel(); n = es.max() + 1
    Y = np.zeros((n, 3)); Y[es] = X; E = es[F]
    kalca, bilek = k["hips"][1], min(k["leftfoot"][1][1], k["rightfoot"][1][1])
    alan = (Y[:, 1] < kalca[1] - .02) & (Y[:, 1] > bilek) & (np.abs(Y[:, 0] - kalca[0]) < en)
    s = np.zeros(n, bool); s[E[(d < sapma) & (H[:, 1] > doy) & (H[:, 2] > .12) & alan[E].all(1)]] = True
    # yalnız küçük renk benekleri kumaş değildir: bağlı parçanın en az 25 köşesi olmalı
    et = np.arange(n); kn = np.concatenate([E[:, [0, 1]], E[:, [1, 2]], E[:, [2, 0]]]); kn = kn[s[kn].all(1)]
    while True:
        y = et.copy(); np.minimum.at(y, kn[:, 0], et[kn[:, 1]]); np.minimum.at(y, kn[:, 1], y[kn[:, 0]])
        if (y == et).all(): break
        et = y
    say = np.bincount(et[s], minlength=n); s &= say[et] >= 25
    # bacak kabuğu: uyluk/baldır eksenine yakın köşelere yayılmaz
    r = np.full(n, 9.)
    for y in ("left", "right"):
        for a, b in ((k[y + "upleg"][1], k[y + "leg"][1]), (k[y + "leg"][1], k[y + "foot"][1])):
            t = ((Y - a) @ (b - a) / ((b - a) @ (b - a))).clip(0, 1); r = np.minimum(r, np.linalg.norm(Y - a - t[:, None] * (b - a), axis=1))
    if "konum" in o:   # renk ayırt etmiyorsa: gövdenin ortasında, bacakların önünde kalan her şey
        s |= alan & (r > float(o["konum"])) & (np.abs(Y[:, 0] - kalca[0]) < .13) & (Y[:, 1] < kalca[1] - .06) & (Y[:, 1] > float(o.get("alt", .3))) & (Y[:, 2] > kalca[2] + .04)
    for _ in range(genis):
        ek = np.zeros(n, bool); ek[E[s[E].any(1)]] = True; s |= ek & alan & (r > .1)
    der = ((kalca[1] - Y[:, 1]) / .25).clip(0, 1) * pay
    sol = np.sign(k["leftupleg"][1][0] - kalca[0]); x = ((Y[:, 0] - kalca[0]) * sol / .1).clip(-1, 1)
    wl = der * (.5 + .5 * yan * x); wr = der - wl
    yw = np.c_[1 - der, wl, wr, np.zeros(n)]; yj = np.array([k["hips"][0], k["leftupleg"][0], k["rightupleg"][0], 0])
    # üst kenarda eski ağırlığa 6 cm'de yumuşak geçiş için kalçanın hemen altı zaten neredeyse yalnız kalçadır
    m = s[es]; olcek = float(W.astype(float).sum(1).max()); J[m] = yj; W[m] = (yw[es][m] * olcek)
    g.yaz(at["JOINTS_0"], J); g.yaz(at["WEIGHTS_0"], W); g.kaydet(arg[1]); print(arg[0].split("/")[-1], "toplanan kumaş köşesi:", s.sum())


if __name__ == "__main__":
    main()
