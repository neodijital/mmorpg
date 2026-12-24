#!/usr/bin/env python3
"""Cübbe eteğinin kemik ağırlıklarını kumaş boyunca yumuşatır: koşarken etek ucu parçalanmaz.

Otomatik iskelet, eteğin yan yana köşelerini sırayla sağ ve sol bacağa bağlayabiliyor; bacaklar ayrılınca kumaş lime
lime oluyordu. Altında bacak olan köşeler kumaş sayılır, ağırlıkları komşularınınkiyle karıştırılır. Bacak, çizme ve
gövde değişmez. Yalnız JOINTS_0/WEIGHTS_0 değişir.

  python3 etek_yumusat.py <girdi.glb> <cikti.glb> [--tur=40]     --tur: yumuşatma adımı (çoğaldıkça etek daha bütün kalır)
    --yay=0.05    etek ucu hâlâ parçalanıyorsa: gözden kaçan etek ucu köşelerini de kumaş sayar ve ağırlığı bu yarıçapta
                  (metre) konuma göre yayar, böylece birbirine değen ayrı kumaş parçaları birlikte oynar
    --baldir=1    yayılan kumaşta baldır payının ne kadarı kalsın (kalanı uyluğa geçer); küçüldükçe etek dizden bükülmez
"""
import sys
import numpy as np
from scipy.sparse import coo_matrix
from bas_bagla import Glb


def ilk_vurus(O, D, T, r):
    """O'dan birim D yönüne, r uzaklığından önce ve başlangıçtan 1 cm sonra bir üçgene değiyor mu."""
    e1, e2 = T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]
    s = np.zeros(len(O), bool)
    for i in range(len(O)):
        h = np.cross(D[i], e2); a = (e1 * h).sum(1); a = np.where(np.abs(a) < 1e-12, np.inf, a)
        f = O[i] - T[:, 0]; u = (f * h).sum(1) / a
        q = np.cross(f, e1); v = (q @ D[i]) / a; t = (e2 * q).sum(1) / a
        s[i] = ((u >= 0) & (v >= 0) & (u + v <= 1) & (t > 0.01) & (t < r[i])).any()
    return s


def main():
    arg = [a for a in sys.argv[1:] if not a.startswith("--")]
    sec = dict(a[2:].split("=", 1) for a in sys.argv[1:] if a.startswith("--"))
    tur, yay, baldir = int(sec.get("tur", 40)), float(sec.get("yay", 0)), float(sec.get("baldir", 1))
    g = Glb(arg[0])
    P, J, W = (g.ozellik(k) for k in ("POSITION", "JOINTS_0", "WEIGHTS_0"))
    F = g.oku(g.p["indices"]).reshape(-1, 3).astype(int)
    tek, esas = np.unique(np.round(P, 5), axis=0, return_inverse=True)
    esas = esas.ravel(); n = len(tek); X = tek.astype(float)
    kem = g.kemikler()
    ad = {i: k for k, (i, _) in kem.items()}
    en = np.empty(n, object); en[esas] = [ad.get(j[w.argmax()], "") for j, w in zip(J, W)]
    T = X[esas[F]]
    # her köşenin iki bacağın eksenindeki en yakın noktası
    uz, yk = np.full(n, 9.0), np.zeros((n, 3))
    for yan in ("left", "right"):
        nk = [kem[yan + k][1] for k in ("upleg", "leg", "foot")]
        for a, b in zip(nk, nk[1:]):
            t = np.clip(((X - a) @ (b - a)) / ((b - a) @ (b - a)), 0, 1); q = a + t[:, None] * (b - a)
            d = np.linalg.norm(X - q, axis=1); m = d < uz; uz[m] = d[m]; yk[m] = q[m]
    kalca = (kem["leftupleg"][1][1] + kem["rightupleg"][1][1]) / 2
    ayak = min(kem["leftfoot"][1][1], kem["rightfoot"][1][1])
    alt_kemik = np.array([str(e).endswith("leg") or e == "hips" for e in en])
    aday = np.where((X[:, 1] < kalca) & (X[:, 1] > ayak) & alt_kemik & (uz > 0.04))[0]
    vur = ilk_vurus(X[aday], (yk[aday] - X[aday]) / uz[aday][:, None], T, uz[aday])
    kumas = np.zeros(n, bool); kumas[aday[vur | (uz[aday] > 0.13)]] = True
    k = np.concatenate([esas[F][:, [0, 1]], esas[F][:, [1, 2]], esas[F][:, [2, 0]]])
    A = coo_matrix((np.ones(len(k) * 2), (np.r_[k[:, 0], k[:, 1]], np.r_[k[:, 1], k[:, 0]])), (n, n)).tocsr(); A.data[:] = 1
    # tek kalan köşeler çoğunluğa uyar
    ko = lambda m: np.asarray(A @ m.astype(float)).ravel() / np.asarray(A.sum(1)).ravel().clip(1)
    kumas &= ko(kumas) > 0.34
    if yay:
        # etek ucunun yüksekliği yöne göre: bacaktan 12 cm'den uzak en alt köşeler (çizme koncu ve şalvar bunun altında kalır)
        orta = (kem["leftupleg"][1] + kem["rightupleg"][1]) / 2
        yonu = ((np.arctan2(X[:, 0] - orta[0], X[:, 2] - orta[2]) / np.pi + 1) * 12).astype(int) % 24
        uzak = kumas & (uz > 0.12); hep = np.percentile(X[uzak, 1], 5)
        uc = np.array([np.percentile(X[uzak & (yonu == i), 1], 5) if (uzak & (yonu == i)).sum() > 5 else hep for i in range(24)])
        ustte = X[:, 1] > np.array([min(uc[i], uc[i - 1], uc[(i + 1) % 24]) for i in range(24)])[yonu] - 0.015
        kalan = np.where(~kumas & (X[:, 1] < kalca) & ustte & (uz > 0.09) & alt_kemik)[0]
        yon = (X[kalan] - yk[kalan]) / uz[kalan][:, None]
        kumas[kalan[~ilk_vurus(X[kalan] + yon * 0.02, yon, T, np.full(len(kalan), 0.5))]] = True
        # iki ayağın ortasından sarkan uç (ön panel) ayak kemiğine bağlanmış olabilir
        sarkan = (np.abs(X[:, 0] - orta[0]) < 0.05) & (X[:, 1] > 0.1) & (X[:, 1] < kalca - 0.2) & (uz > 0.09)
        sarkan &= np.array([any(x in str(e) for x in ("foot", "toe", "leg")) for e in en])
        kumas |= sarkan
        yayilan = sarkan | kumas & ustte & (uz > 0.07)
    # kumaş yalnız kumaştan ve kalçanın üstünden (kemer) etkilenir, altındaki bacaktan değil
    kaynak = kumas | (X[:, 1] >= kalca)
    B = A.multiply(kaynak[None, :]).tocsr(); der = np.asarray(B.sum(1)).ravel()
    m = int(J.max()) + 1
    w = W.astype(float) / np.maximum(W.astype(float).sum(1, keepdims=True), 1e-9)
    M = np.zeros((n, m)); say = np.bincount(esas, minlength=n)
    np.add.at(M, (esas[:, None], J.astype(int)), w); M /= say[:, None]
    y = kumas & (der > 0)
    for _ in range(tur): M[y] = 0.5 * M[y] + 0.5 * (B @ M)[y] / der[y][:, None]
    M0 = M.copy()
    if yay:
        i = np.where(y & yayilan)[0]
        kay = np.where(y & yayilan & ~sarkan)[0]
        for a in range(0, len(i), 500):
            p = i[a:a + 500]; u = np.linalg.norm(X[p][:, None] - X[kay][None], axis=2)
            k = np.exp(-0.5 * (u / yay) ** 2); yeni = (k @ M0[kay]) / k.sum(1, keepdims=True)
            o = np.clip((kalca - X[p, 1]) / 0.15, 0, 1)[:, None]      # kemere doğru yayma azalır
            M[p] = (1 - o) * M[p] + o * yeni
        for yan in ("left", "right"):
            b, u = kem[yan + "leg"][0], kem[yan + "upleg"][0]
            M[i, u] += M[i, b] * (1 - baldir); M[i, b] *= baldir
            # oyun, baldır kemiği baskın üçgenleri çizmenin altında sayıp kesiyor (CharacterGear.Ortulu): kumaşta uyluk baskın kalır
            f = np.maximum(M[i, b] * 1.3 - M[i, u], 0) / 2.3; M[i, u] += f; M[i, b] -= f
    q = y[esas]
    s = np.argsort(-M[esas[q]], axis=1)[:, :4]
    v = np.take_along_axis(M[esas[q]], s, 1); v /= v.sum(1, keepdims=True)
    J[q] = np.where(v > 0, s, 0); W[q] = v
    g.yaz(g.p["attributes"]["JOINTS_0"], J); g.yaz(g.p["attributes"]["WEIGHTS_0"], W)
    g.kaydet(arg[1])
    print(arg[0].split("/")[-1], "kumaş köşesi:", int(y.sum()))


if __name__ == "__main__":
    main()
