#!/usr/bin/env python3
"""İki katlı kumaşın (cübbe eteği, pelerin) iç katını dış katına bağlar: hareket edince astar dış yüzü delmez.

Astar köşesi: yüzü içeri bakan ve hemen dışında (--kalin içinde) dışa bakan bir kumaş üçgeni olan köşe. Bu köşe, dışındaki
üçgenin kemik ağırlıklarını (vurduğu noktadaki karışımıyla) alır; dış yüze --bosluk'tan yakınsa o kadar içeri çekilir.
Tersine, dış yüzün bir köşesinden dışarı taşmış astar üçgeni de birkaç milimetre içeri alınır. Bacak ve dokular değişmez.

  python3 astar_esle.py <girdi.glb> <cikti.glb> --kip=etek|pelerin [--kalin=0.04] [--bosluk=0.012]
    etek: dışarı = gövde ekseninden uzağa, kalçanın altı     pelerin: dışarı = arkaya, omuzun altı ve sırtın gerisi
"""
import sys
import numpy as np
from bas_bagla import Glb


def main():
    arg = [a for a in sys.argv[1:] if not a.startswith("--")]
    o = dict(a[2:].split("=", 1) for a in sys.argv[1:] if a.startswith("--"))
    kalin, bosluk = float(o.get("kalin", 0.04)), float(o.get("bosluk", 0.012))
    g = Glb(arg[0]); at = g.p["attributes"]
    P, N, J, W = (g.ozellik(k) for k in ("POSITION", "NORMAL", "JOINTS_0", "WEIGHTS_0"))
    F = g.oku(g.p["indices"]).reshape(-1, 3).astype(int); X = P.astype(float); kem = g.kemikler()
    kalca = kem["hips"][1]; ayak = min(kem["leftfoot"][1][1], kem["rightfoot"][1][1])
    if o["kip"] == "etek":
        D = np.c_[X[:, 0], np.zeros(len(X)), X[:, 2] - kalca[2]]
        alan = (X[:, 1] < kalca[1] + 0.03) & (X[:, 1] > ayak)
    else:
        D = np.tile([0., 0., -1.], (len(X), 1))
        alan = (X[:, 1] < kem["neck"][1][1] - 0.05) & (X[:, 2] < kem["spine"][1][2] - 0.06)
    D /= np.maximum(np.linalg.norm(D, axis=1, keepdims=True), 1e-9)
    _, esas = np.unique(np.round(P, 5), axis=0, return_inverse=True); esas = esas.ravel(); n = esas.max() + 1
    nn = np.zeros((n, 3)); np.add.at(nn, esas, N); nn /= np.maximum(np.linalg.norm(nn, axis=1, keepdims=True), 1e-9)
    ilk = np.zeros(n, int); ilk[esas] = np.arange(len(P))
    T = X[F]; fn = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]); fn /= np.maximum(np.linalg.norm(fn, axis=1, keepdims=True), 1e-12)
    m = int(J.max()) + 1; w = W.astype(float) / np.maximum(W.astype(float).sum(1, keepdims=True), 1e-9)
    M = np.zeros((len(P), m)); np.add.at(M, (np.arange(len(P))[:, None], J.astype(int)), w)
    e1, e2 = T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]; YP, YM, sec, cik = X.copy(), M.copy(), 0, 0

    def isin(p, d, k):
        """p'den d yönüne: her üçgen için (içinde mi, uzaklık, u, v); k köşesinin kendi üçgenleri sayılmaz."""
        h = np.cross(d, e2); a = (e1 * h).sum(1); a = np.where(np.abs(a) < 1e-12, np.inf, a)
        s = p - T[:, 0]; u = (s * h).sum(1) / a; q = np.cross(s, e1); v = (q @ d) / a; t = (e2 * q).sum(1) / a
        return (u >= -1e-3) & (v >= -1e-3) & (u + v <= 1.001) & (esas[F] != k).all(1), t, u, v

    for k in np.where(alan[ilk] & ((nn * D[ilk]).sum(1) < -0.15))[0]:
        i = ilk[k]; p, d = X[i], D[i]
        ic, t, u, v = isin(p, d, k); v_ = ic & (t > -0.004) & (t < kalin) & (fn @ d > 0.15)
        if not v_.any(): v_ = ic & (t > -0.02) & (t < 0) & (fn @ d > 0.15)   # köşe dış yüzden dışarı taşmış
        if not v_.any(): continue
        j = np.where(v_)[0][t[v_].argmax()]; bu = np.array([1 - u[j] - v[j], u[j], v[j]]).clip(0, 1); bu /= bu.sum()
        ayni = esas == k; YM[ayni] = bu @ M[F[j]]; YP[ayni] = p - d * max(bosluk - t[j], 0); sec += 1
    icer = np.zeros(n)
    for k in np.where(alan[ilk] & ((nn * D[ilk]).sum(1) > 0.3))[0]:
        i = ilk[k]; ic, t, _, _ = isin(YP[i], D[i], k); v_ = ic & (t > 5e-4) & (t < 0.012)
        # önünde yalnız astar varsa (başka bir dış kat yoksa) o astar üçgeni içeri alınır
        if not v_.any() or (fn[v_] @ D[i] > -0.1).any(): continue
        for j in np.where(v_)[0]: icer[esas[F[j]]] = np.maximum(icer[esas[F[j]]], t[j] + 0.004)
        cik += 1
    YP -= D * icer[esas][:, None]
    s = np.argsort(-YM, 1)[:, :4]; v = np.take_along_axis(YM, s, 1); v /= v.sum(1, keepdims=True)
    y = (YM != M).any(1)
    J[y], W[y] = np.where(v > 0, s, 0)[y], v[y]
    g.yaz(at["POSITION"], YP.astype(np.float32)); g.yaz(at["JOINTS_0"], J); g.yaz(at["WEIGHTS_0"], W)
    g.kaydet(arg[1]); print(arg[0].split("/")[-1], "dış yüze bağlanan astar köşesi:", sec, "içeri alınan taşma:", cik)


if __name__ == "__main__":
    main()
