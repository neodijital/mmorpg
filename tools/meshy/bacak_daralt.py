#!/usr/bin/env python3
"""Cübbeli zırhta (Giyim/zirh_*.glb) eteğin altında kalan bacağı inceltir: koşarken diz kumaşı delip çıkmaz.

Bacak ekseninden dışa bakıldığında önünde kumaş olan köşeler eksene doğru çekilir; açıkta duran bacak ve çizme değişmez.
Yalnız POSITION değişir. Betik aynı dosyada ikinci kez çalıştırılırsa bacak bir kez daha incelir: önce git'teki dosyaya dön.

  python3 bacak_daralt.py <girdi.glb> <cikti.glb> [--oran=0.4] [--yari=0.11] [--kumas=0.25]

  --oran: eksene doğru çekilme payı; --yari: eksenden bundan uzak köşe bacak değil kumaştır (m)
  --kumas: köşenin önündeki kumaşa en çok uzaklık (m)
"""
import sys
import numpy as np
from scipy.sparse import coo_matrix
from bas_bagla import Glb


def vuruyor(O, D, T, uzak):
    """O'dan D yönüne giden ışın uzak metreden önce bir üçgene değiyor mu (Möller-Trumbore)."""
    e1, e2 = T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]
    r = np.zeros(len(O), bool)
    for i in range(len(O)):
        h = np.cross(D[i], e2); a = (e1 * h).sum(1)
        a = np.where(np.abs(a) < 1e-12, np.inf, a)
        s = O[i] - T[:, 0]; u = (s * h).sum(1) / a
        q = np.cross(s, e1); v = (q @ D[i]) / a; t = (e2 * q).sum(1) / a
        r[i] = ((u >= 0) & (v >= 0) & (u + v <= 1) & (t > 0.004) & (t < uzak)).any()
    return r


def main():
    arg = [a for a in sys.argv[1:] if not a.startswith("--")]
    ayar = {"oran": 0.4, "yari": 0.11, "kumas": 0.25}
    ayar.update({k: float(v) for k, v in (a[2:].split("=", 1) for a in sys.argv[1:] if a.startswith("--"))})
    g = Glb(arg[0])
    P = g.ozellik("POSITION")
    F = g.oku(g.p["indices"]).reshape(-1, 3).astype(int)
    tek, esas = np.unique(np.round(P, 5), axis=0, return_inverse=True)
    esas = esas.ravel(); n = len(tek)
    J, W = g.ozellik("JOINTS_0"), g.ozellik("WEIGHTS_0").astype(float)
    kem = g.kemikler()
    ad = {i: k for k, (i, _) in kem.items()}
    en = np.array([ad.get(j[w.argmax()], "") for j, w in zip(J, W)])
    T = tek[esas[F]].astype(float)
    cek = np.zeros(n); taban = tek.astype(float).copy()
    for yan in ("left", "right"):
        kalca, diz, bilek = (kem[yan + k][1] for k in ("upleg", "leg", "foot"))
        ust, alt = kalca + (diz - kalca) * 0.25, diz + (bilek - diz) * 0.75
        m = np.zeros(n, bool); m[esas[np.char.startswith(en.astype(str), yan) & np.char.endswith(en.astype(str), "leg")]] = True
        y = np.where(m & (tek[:, 1] < ust[1]) & (tek[:, 1] > alt[1]))[0]
        X = tek[y].astype(float)
        yakin = []
        for a, b in ((kalca, diz), (diz, bilek)):
            t = np.clip(((X - a) @ (b - a)) / ((b - a) @ (b - a)), 0, 1)
            yakin.append(a + t[:, None] * (b - a))
        d0, d1 = (np.linalg.norm(X - q, axis=1) for q in yakin)
        q = np.where((d0 < d1)[:, None], yakin[0], yakin[1]); r = np.minimum(d0, d1)
        s = (r > 0.01) & (r < ayar["yari"])
        y, X, q, r = y[s], X[s], q[s], r[s]
        ort = vuruyor(X, (X - q) / r[:, None], T, ayar["kumas"])
        cek[y[ort]] = 1; taban[y] = q
    bacak = cek > 0
    k = np.concatenate([esas[F][:, [0, 1]], esas[F][:, [1, 2]], esas[F][:, [2, 0]]])
    A = coo_matrix((np.ones(len(k) * 2), (np.r_[k[:, 0], k[:, 1]], np.r_[k[:, 1], k[:, 0]])), (n, n)).tocsr()
    A.data[:] = 1; der = np.asarray(A.sum(1)).ravel().clip(1)
    for _ in range(3): cek = np.where(bacak, 0.5 * cek + 0.5 * (A @ cek) / der, 0)   # açık bacağa geçiş yumuşak
    yeni = tek + (taban - tek) * (cek * ayar["oran"])[:, None]
    P2 = np.where(bacak[esas][:, None], yeni[esas], P).astype(P.dtype)
    g.yaz(g.p["attributes"]["POSITION"], P2)
    g.kaydet(arg[1])
    print(f"{arg[0].split('/')[-1]}: inceltilen {int(bacak.sum())} köşe")


if __name__ == "__main__":
    main()
