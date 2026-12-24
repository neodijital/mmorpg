#!/usr/bin/env python3
"""Cübbe eteğinin içini baştan kurar: astarı ve bacağı tek parça üretilmiş (koşarken siyah kamalar çıkan) modeller için.

Eteğin altında kalan her şey (astar, astara kaynamış bacak) silinir. Yerine dış kumaşın içe dönük kopyası astar olur
(ağırlıkları dış kumaşla aynı, birbirini delemez) ve çizmenin konçundan dizin altına iki düz bacak borusu konur.

  python3 etek_ic_yap.py <girdi.glb> <cikti.glb> [--ust=0.5] [--konc=0.2] [--koyu=75] [--astar=55] [--bacak=25]
    ust: bu yüksekliğin altı işlenir   konc: çizmenin korunan üst sınırı (m)   koyu: bundan koyu iç yüzey silinir
    astar, bacak: yeni parçaların dokudan seçilecek parlaklığı
"""
import sys
import numpy as np
from bas_bagla import Glb

HALKA, BOY = 12, 9


def vurur(O, D, T, uzak=9.):
    """Her ışın bir üçgene 3 mm'den uzakta (en çok uzak m'de) çarpıyor mu."""
    e1, e2 = T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]; c = np.zeros(len(O), bool)
    for i in range(len(O)):
        h = np.cross(D[i], e2); a = (e1 * h).sum(1); a = np.where(np.abs(a) < 1e-12, np.inf, a); s = O[i] - T[:, 0]
        u = (s * h).sum(1) / a; q = np.cross(s, e1); v = (q @ D[i]) / a; t = (e2 * q).sum(1) / a
        c[i] = ((u >= 0) & (v >= 0) & (u + v <= 1) & (t > 0.003) & (t < uzak)).any()
    return c


def uzama(X, F, J, W, k, y):
    """y bacağı koşudaki gibi (diz 100 derece) bükülünce her üçgenin en çok uzayan kenarı kaç katına çıkar (4 cm'den kısa kenar sayılmaz)."""
    def don(a, p):
        c, s = np.cos(np.radians(a)), np.sin(np.radians(a)); m = np.eye(4); m[:3, :3] = [[1, 0, 0], [0, c, -s], [0, s, c]]
        m[:3, 3] = p - m[:3, :3] @ p; return m
    M = np.tile(np.eye(4), (int(J.max()) + 1, 1, 1)); M[k[y + "upleg"][0]] = don(5, k[y + "upleg"][1])
    for a in ("leg", "foot", "toebase"):
        if y + a in k: M[k[y + a][0]] = M[k[y + "upleg"][0]] @ don(100, k[y + "leg"][1])
    w = W.astype(float); w /= w.sum(1, keepdims=True); A = (M[J.astype(int)] * w[:, :, None, None]).sum(1)
    Q = np.einsum("nij,nj->ni", A[:, :3, :3], X) + A[:, :3, 3]
    kenar = lambda V: np.stack([np.linalg.norm(V[F[:, i]] - V[F[:, (i + 1) % 3]], axis=1) for i in range(3)], 1)
    a, b = kenar(X), kenar(Q)
    return np.where(b > .04, b / np.maximum(a, 1e-4), 0).max(1)


def main():
    arg = [a for a in sys.argv[1:] if not a.startswith("--")]
    o = dict(a[2:].split("=", 1) for a in sys.argv[1:] if a.startswith("--"))
    ust, konc, koyu, astar_l, bacak_l = (float(o.get(k, v)) for k, v in (("ust", .5), ("konc", .2), ("koyu", 75), ("astar", 55), ("bacak", 25)))
    g = Glb(arg[0]); at = g.p["attributes"]
    P, N, UV, J, W = (g.ozellik(k) for k in ("POSITION", "NORMAL", "TEXCOORD_0", "JOINTS_0", "WEIGHTS_0"))
    F = g.oku(g.p["indices"]).reshape(-1, 3).astype(int); X = P.astype(float); k = {a.split(":")[-1]: v for a, v in g.kemikler().items()}
    img = g.renk().astype(float); L = img.mean(2); h, w = L.shape; uv = UV[F].mean(1) % 1
    lf = L[(uv[:, 1] * h).astype(int) % h, (uv[:, 0] * w).astype(int) % w]
    T = X[F]; m = T.mean(1); fn = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]); fn /= np.maximum(np.linalg.norm(fn, axis=1, keepdims=True), 1e-12)
    D = np.c_[m[:, 0], np.zeros(len(m)), m[:, 2] - k["hips"][1][2]]; D /= np.maximum(np.linalg.norm(D, axis=1, keepdims=True), 1e-9)
    alan = T[:, :, 1].max(1) < ust
    eks = np.full(len(m), 9.)
    for y in ("left", "right"):
        a, b = k[y + "leg"][1], k[y + "foot"][1]; t = ((m - a) @ (b - a) / ((b - a) @ (b - a))).clip(0, 1.3)
        eks = np.minimum(eks, np.linalg.norm(m - a - t[:, None] * (b - a), axis=1))
    bilek = min(k["leftfoot"][1][1], k["rightfoot"][1][1])
    cizme = (m[:, 1] < bilek) | ((m[:, 1] < konc) & (eks < 0.085) & (lf < koyu))
    aday = np.where(alan & ~cizme & ((lf < koyu) | ((fn * D).sum(1) < -0.1) & (lf < koyu * 1.5)))[0]
    yakin = T[T[:, :, 1].min(1) < ust + .1]
    ic = np.zeros(len(F), bool); ic[aday] = vurur(m[aday], D[aday], yakin)
    # bacakların arasında sarkan parça: sekiz yönün en az altısında kumaşla çevrili
    yon = [np.tile([np.sin(a), 0, np.cos(a)], (len(aday), 1)) for a in np.arange(8) * np.pi / 4]
    ic[aday] |= sum(vurur(m[aday], y, yakin).astype(int) for y in yon) >= 6
    ic &= ~cizme
    # Çevresinden belirgin çok baldıra bağlı kumaş köşesi komşusunun ağırlığını alır; sonra diz bükülünce hâlâ uzayan üçgen gider
    baldir = (np.isin(J, [k[y + a][0] for y in ("left", "right") for a in ("leg", "foot", "toebase") if y + a in k]) * W.astype(float)).sum(1) / W.astype(float).sum(1)
    kumas = np.zeros(len(P), bool); kumas[F[alan & ~ic & ~cizme & (lf >= koyu)]] = True; kumas = np.where(kumas)[0]; J0, W0 = J.copy(), W.copy()
    for v in kumas:
        y = kumas[np.argsort(np.linalg.norm(X[kumas] - X[v], axis=1))[:25]]; orta = np.median(baldir[y])
        if baldir[v] - orta > .2: n = y[np.abs(baldir[y] - orta).argmin()]; J[v], W[v] = J0[n], W0[n]
    for y in ("left", "right"): ic |= alan & (uzama(X, F, J, W, k, y) > np.where(cizme | (lf >= koyu), 4, 2.2))
    dis = alan & ~ic & ~cizme & (lf >= koyu) & ((fn * D).sum(1) > 0)   # içe bakan açık renkli kat kopyalanırsa kopyası dışarı çıkar
    # renkli panel ince kumaştır, kopyalanmaz: malzeme iki yüzlü, kıvrılınca içi de kendi renginde görünür (koyu leke gibi durmaz)
    rk = np.stack([img[(UV[F[:, j], 1] % 1 * h).astype(int) % h, (UV[F[:, j], 0] % 1 * w).astype(int) % w] for j in range(3)]).mean(0)
    dis &= np.ptp(rk, axis=1) < 35
    # iki katlı kumaşın yalnız içteki katı astar ister: dıştakinin kopyası iç katı delip görünürdü
    a_ = np.where(dis)[0]; dis[a_] = ~vurur(m[a_] - D[a_] * .001, -D[a_], T[alan & ~ic & ~cizme], .03)
    # Astar: dış kumaşın içe dönük kopyası, 4 mm içeride
    kose = np.unique(F[dis]); yeni = np.full(len(P), -1); yeni[kose] = np.arange(len(kose))
    s = 8; blok = L[:h // s * s, :w // s * s].reshape(h // s, s, w // s, s); tek = blok.mean((1, 3)) + blok.std((1, 3)) * 4
    def benek(hedef, q):
        y, x = np.unravel_index(np.argmin(np.abs(tek - hedef)), tek.shape)
        return np.c_[(x * s + 2 + q[:, 0] % 1 * (s - 4)) / w, (y * s + 2 + q[:, 1] % 1 * (s - 4)) / h]
    # yön üçgenlerden gelir: köşe normali ters olan yerde kopya kumaşın dışına çıkardı
    _, es = np.unique(np.round(P, 4), axis=0, return_inverse=True); es = es.ravel(); yn = np.zeros((es.max() + 1, 3))
    for j in range(3): np.add.at(yn, es[F[dis][:, j]], np.cross(T[dis][:, 1] - T[dis][:, 0], T[dis][:, 2] - T[dis][:, 0]))
    yn /= np.maximum(np.linalg.norm(yn, axis=1, keepdims=True), 1e-12); yn = yn[es[kose]]
    pp, nn = [P[kose] - yn * 0.004], [-yn]; uu = [benek(astar_l, X[kose][:, :2])]
    jj, ww = [J[kose]], [W[kose]]
    ff = [F[~ic], yeni[F[dis]][:, ::-1] + len(P)]; n0 = len(P) + len(kose)
    # Bacak boruları
    for y in ("left", "right"):
        diz, ayak = (k[y + a][1] for a in ("leg", "foot"))
        # boru çizmenin konçunun ortasından başlar (konç bilek kemiğinin tam üstünde olmayabilir)
        bc = m[cizme & ~ic & (eks < .085) & (lf < koyu) & (m[:, 1] > konc - .08) & (np.abs(m[:, 0] - ayak[0]) < np.abs(m[:, 0] + ayak[0]))]
        alt = (np.percentile(bc, 5, 0) + np.percentile(bc, 95, 0)) / 2; alt[1] = konc - .06; tepe = diz + (alt - diz) * .3   # diz dışarıda: etek öndeki dizi tam izlemez, boru kumaşı delerdi
        ac = np.linspace(0, 2 * np.pi, HALKA, endpoint=False); p, n_, q, jo, we = [], [], [], [], []
        for i in range(BOY):
            t = i / (BOY - 1); c = alt + (tepe - alt) * t; r = .046 * min(1, (1 - t) * 4 + .05)
            yon = np.c_[np.sin(ac), np.zeros(HALKA), np.cos(ac)]
            p.append(c + yon * r); n_.append(yon); q.append(np.c_[ac / 6.3, np.full(HALKA, t)])
            jo.append(np.tile([k[y + "leg"][0], 0, 0, 0], (HALKA, 1))); we.append(np.tile([1, 0, 0, 0], (HALKA, 1)))
        a, b = np.meshgrid(np.arange(BOY - 1), np.arange(HALKA), indexing="ij"); a, b = a.ravel() * HALKA, b.ravel(); c = (b + 1) % HALKA
        uc = np.concatenate([np.c_[a + b, a + c, a + HALKA + c], np.c_[a + b, a + HALKA + c, a + HALKA + b]])
        p = np.concatenate(p); d = np.concatenate(n_)
        if (np.cross(p[uc[:, 1]] - p[uc[:, 0]], p[uc[:, 2]] - p[uc[:, 0]]) * d[uc[:, 0]]).sum() < 0: uc = uc[:, ::-1]
        pp.append(p); nn.append(d); uu.append(benek(bacak_l, np.concatenate(q))); jj.append(np.concatenate(jo)); ww.append(np.concatenate(we)); ff.append(uc + n0); n0 += len(p)

    def koy(i, t):
        a = g.j["accessors"][i]; t = t.astype(g.oku(i).dtype)
        while len(g.bin) % 4: g.bin.append(0)
        g.j["bufferViews"].append({"buffer": 0, "byteOffset": len(g.bin), "byteLength": t.nbytes}); g.bin += t.tobytes()
        a.update(bufferView=len(g.j["bufferViews"]) - 1, byteOffset=0, count=len(t))
        if "min" in a: a["min"], a["max"] = t.min(0).tolist(), t.max(0).tolist()
    # ağırlıklar tamsayı da olabilir: yeni bacak ağırlıkları aynı ölçeğe çevrilir
    olcek = float(W.astype(float).sum(1).max()); ww = [ww[0]] + [x * olcek for x in ww[1:]]
    ff = np.concatenate(ff); kul = np.unique(ff); harita = np.full(n0, -1); harita[kul] = np.arange(len(kul))
    for ad, bas, ek in (("POSITION", P, pp), ("NORMAL", N, nn), ("TEXCOORD_0", UV, uu), ("JOINTS_0", J, jj), ("WEIGHTS_0", W, ww)):
        koy(at[ad], np.concatenate([bas] + ek)[kul])
    koy(g.p["indices"], harita[ff].reshape(-1, 1))
    while len(g.bin) % 4: g.bin.append(0)
    g.j["buffers"][0]["byteLength"] = len(g.bin)
    g.kaydet(arg[1]); print(f"silinen iç üçgen {ic.sum()}, astar {dis.sum()}, toplam {len(ff)} üçgen, {len(kul)} köşe")


if __name__ == "__main__":
    main()
