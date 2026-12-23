#!/usr/bin/env python3
"""Tam karakter zırhındaki pelerinin kemik ağırlıklarını konuma göre yumuşatır.

Pelerin iki katlıdır (dış yüz ve astar). Otomatik iskelet katları farklı kemiklere bağladığında karakter kıpırdayınca
astar dış yüzün içinden yama yama çıkıyordu. Aynı yerdeki köşeler aynı ağırlığı alınca katlar birlikte hareket eder.
Yalnız JOINTS_0/WEIGHTS_0 değişir.

  python3 pelerin_yumusat.py <girdi.glb> <cikti.glb> [--z=-0.12] [--ust=1.42] [--yari=0.07] [--astar=0.012]

  --z: bundan geride kalan köşeler pelerindir (m, +z ön); --ust: pelerinin üst kenarı (m); --yari: yumuşatma yarıçapı (m)
  --astar: astar dış yüzden en az bu kadar içeride durur (m; yalnız astar köşeleri öne kayar)
"""
import sys
import numpy as np
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components
from scipy.spatial import cKDTree
from bas_bagla import Glb


def main():
    arg = [a for a in sys.argv[1:] if not a.startswith("--")]
    ayar = {"z": -0.12, "ust": 1.42, "yari": 0.07, "astar": 0.012}
    ayar.update({k: float(v) for k, v in (a[2:].split("=", 1) for a in sys.argv[1:] if a.startswith("--"))})
    g = Glb(arg[0])
    P, J, W = (g.ozellik(k) for k in ("POSITION", "JOINTS_0", "WEIGHTS_0"))
    F = g.oku(g.p["indices"]).reshape(-1, 3).astype(int)
    tek, esas = np.unique(np.round(P, 5), axis=0, return_inverse=True)
    esas = esas.ravel()
    # pelerin: z sınırının gerisinde kalan en büyük bağlı parça
    aday = (tek[:, 2] < ayar["z"]) & (tek[:, 1] < ayar["ust"])
    k = np.concatenate([esas[F[:, [0, 1]]], esas[F[:, [1, 2]]]])
    k = k[aday[k].all(1)]
    _, parca = connected_components(coo_matrix((np.ones(len(k)), (k[:, 0], k[:, 1])), (len(tek),) * 2), directed=False)
    parca[~aday] = -1
    pel = parca == np.bincount(parca[aday]).argmax()
    # yoğun ağırlık tablosu → aynı yerdeki köşelerin Gauss ortalaması
    n = int(J.max()) + 1
    A = np.zeros((len(P), n)); w = W.astype(float) / np.maximum(W.astype(float).sum(1, keepdims=True), 1e-9)
    np.add.at(A, (np.arange(len(P))[:, None], J.astype(int)), w)
    B = np.zeros((len(tek), n)); B[esas] = A
    ag = cKDTree(tek[pel]); X = tek[pel]
    yeni = np.zeros((pel.sum(), n))
    for i, y in enumerate(ag.query_ball_point(X, ayar["yari"] * 2)):
        a = np.exp(-((X[y] - X[i]) ** 2).sum(1) / (2 * (ayar["yari"] / 1.5) ** 2))
        yeni[i] = (a[:, None] * B[pel][y]).sum(0) / a.sum()
    # astarı içeri al: normali öne bakan köşe, dış yüzün en yakın köşesinden en az 'astar' kadar önde olsun
    T = tek[esas[F]]; N = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0])
    VN = np.zeros_like(tek, float)
    for c in range(3): np.add.at(VN, esas[F[:, c]], N)
    VN /= np.linalg.norm(VN, axis=1, keepdims=True) + 1e-12
    ic, dis = pel & (VN[:, 2] > 0.3), pel & (VN[:, 2] < -0.3)
    t2 = tek.astype(float).copy()
    if ic.any() and dis.any():
        d, y = cKDTree(tek[dis][:, :2]).query(tek[ic][:, :2])
        hedef = tek[dis][y][:, 2] + ayar["astar"]
        z = t2[ic]; m = (d < 0.05) & (z[:, 2] < hedef); z[m, 2] = hedef[m]; t2[ic] = z
        print("içeri alınan astar köşesi:", int(m.sum()))
    P2 = np.where(pel[esas][:, None], t2[esas], P).astype(P.dtype)
    tam = np.zeros((len(tek), n)); tam[pel] = yeni
    y = pel[esas]
    s = np.argsort(-tam[esas[y]], axis=1)[:, :4]
    v = np.take_along_axis(tam[esas[y]], s, 1); v /= v.sum(1, keepdims=True)
    J[y] = np.where(v > 0, s, 0); W[y] = v
    a = g.p["attributes"]
    g.yaz(a["POSITION"], P2); g.yaz(a["JOINTS_0"], J); g.yaz(a["WEIGHTS_0"], W)
    g.kaydet(arg[1])
    print(arg[0].split("/")[-1], "pelerin köşesi:", int(y.sum()))


if __name__ == "__main__":
    main()
