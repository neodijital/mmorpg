#!/usr/bin/env python3
"""Zırhın kumaşında kalmış yuvarlak deliği yamayla kapatır (0.201.0: elf Büyücü nadir cübbesinin omzu).

Yama, deliğin çevresindeki yüzeyi izleyen yuvarlak bir kumaş parçasıdır. Dokusu, delikten görünen (artık yamanın altında
kalan) iç katın dokudaki yerine, çevre renginden doldurularak yazılır; doku boyutu değişmez. Kemik ağırlıkları çevredeki
en yakın köşelerden gelir.

  python3 delik_yama.py <girdi.glb> <cikti.glb> --merkez=x,y,z --yon=x,y,z [--delik=0.026] [--yama=0.036] [--doku=renk.jpg]
    --merkez: deliğin ortası (m, model uzayı)   --yon: yüzeyden dışarı bakan yön
    --delik: iç kattan örnek alınan yarıçap     --yama: yamanın yarıçapı (deliğin kenar şeridini de örter)
"""
import sys
import numpy as np
from bas_bagla import Glb


def cizdir(P, F, uv, c, u, v, d, yari, N):
    """Yüzeyin d yönünden görünüşü: her pikselde derinlik ve doku yeri."""
    S = np.stack([(P - c) @ u, (P - c) @ v, (P - c) @ d], 1)
    zb, uu = np.full((N, N), -np.inf), np.zeros((N, N, 2))
    for f in F[(np.abs(S[F][:, :, :2]) < yari * 1.6).all((1, 2)) & (np.abs(S[F][:, :, 2]) < 0.08).all(1)]:
        q = S[f]; p = (q[:, :2] / yari + 1) * N / 2
        a0, b0 = np.maximum(np.floor(p.min(0)).astype(int), 0), np.minimum(np.ceil(p.max(0)).astype(int), N - 1)
        if (b0 < a0).any(): continue
        X, Y = np.meshgrid(np.arange(a0[0], b0[0] + 1), np.arange(a0[1], b0[1] + 1)); a, b, e = p
        de = (b[1] - e[1]) * (a[0] - e[0]) + (e[0] - b[0]) * (a[1] - e[1])
        if abs(de) < 1e-9: continue
        l0 = ((b[1] - e[1]) * (X - e[0]) + (e[0] - b[0]) * (Y - e[1])) / de
        l1 = ((e[1] - a[1]) * (X - e[0]) + (a[0] - e[0]) * (Y - e[1])) / de; l2 = 1 - l0 - l1
        z = l0 * q[0, 2] + l1 * q[1, 2] + l2 * q[2, 2]
        m = (l0 >= -1e-6) & (l1 >= -1e-6) & (l2 >= -1e-6) & (z > zb[Y, X])
        zb[Y[m], X[m]] = z[m]
        uu[Y[m], X[m]] = l0[m][:, None] * uv[f[0]] + l1[m][:, None] * uv[f[1]] + l2[m][:, None] * uv[f[2]]
    return zb, uu


def doldur(A, bos, tur=4000):
    """Boş yeri çevresinden yumuşak geçişle doldurur (Laplace)."""
    A = A.astype(float).copy(); A[bos] = A[~bos].mean(0)
    for _ in range(tur):
        B = (np.roll(A, 1, 0) + np.roll(A, -1, 0) + np.roll(A, 1, 1) + np.roll(A, -1, 1)) / 4
        A[bos] = B[bos]
    return A


def main():
    arg = [a for a in sys.argv[1:] if not a.startswith("--")]
    o = dict(a[2:].split("=", 1) for a in sys.argv[1:] if a.startswith("--"))
    c, d = (np.array([float(x) for x in o[k].split(",")]) for k in ("merkez", "yon"))
    r0, r1 = float(o.get("delik", 0.026)), float(o.get("yama", 0.036))
    g = Glb(arg[0]); at = g.p["attributes"]
    P, uv = g.ozellik("POSITION").astype(float), g.ozellik("TEXCOORD_0").astype(float)
    F = g.oku(g.p["indices"]).reshape(-1, 3).astype(int); img = g.renk().copy(); H, W = img.shape[:2]
    d /= np.linalg.norm(d); u = np.cross([0, 1, 0], d); u /= np.linalg.norm(u); v = np.cross(d, u)
    N, yari = 200, r1 * 1.6
    zb, uu = cizdir(P, F, uv, c, u, v, d, yari, N)
    y, x = np.mgrid[0:N, 0:N]; R = np.hypot(x - N / 2, y - N / 2) / (N / 2) * yari
    px = lambda k: ((k[..., 1] % 1 * H).astype(int).clip(0, H - 1), (k[..., 0] % 1 * W).astype(int).clip(0, W - 1))
    kapa = (R < r1) | ~np.isfinite(zb)
    Z = doldur(np.where(np.isfinite(zb), zb, 0)[..., None], kapa)[..., 0]
    # deliğin kenarı yüzeyden kabarıksa yama onun üstünden geçer: yalnız deliğin içi doldurulur, çevresinde en yüksek nokta alınır
    cukur = (R < r0 * 1.35) & (zb < Z - 0.003); Zk = doldur(np.where(np.isfinite(zb), zb, Z)[..., None], cukur)[..., 0]
    for _ in range(6):
        Zk = np.where(R < r1 * 0.97, np.maximum.reduce([Zk, np.roll(Zk, 1, 0), np.roll(Zk, -1, 0), np.roll(Zk, 1, 1), np.roll(Zk, -1, 1)]), Zk)
    renk = doldur(img[px(uu)], kapa)
    # çevredeki kumaşın ince dokusu (düşük genlikli, tekrarlı değil)
    renk = renk + np.random.default_rng(1).normal(0, 2.0, (N, N, 1))
    # iç kattaki r0 yarıçaplı daire, yamanın dokusu olur: doku noktası → iç daire → yama
    ic = (R < r0) & np.isfinite(zb)
    ty, tx = px(uu[ic]); o0, o1 = max(ty.min() - 2, 0), max(tx.min() - 2, 0)
    M = np.c_[x[ic], y[ic], np.ones(ic.sum())]; T, *_ = np.linalg.lstsq(M, uu[ic], rcond=None)   # piksel → doku (afin)
    sapma = np.abs(M @ T - uu[ic]).max(); print("doku eğriliği (piksel):", round(float(sapma * W), 1))
    L = np.linalg.inv(np.c_[T, [0, 0, 1]])
    gy, gx = np.mgrid[o0:ty.max() + 3, o1:tx.max() + 3]
    k = np.stack([(gx + .5) / W, (gy + .5) / H, np.ones(gx.shape)], -1) @ L
    kx, ky = k[..., 0] - N / 2, k[..., 1] - N / 2; kr = np.hypot(kx, ky) / (N / 2) * yari
    m = kr < r0 * 1.08; s = r1 / r0
    img[gy[m], gx[m]] = renk[(ky[m] * s + N / 2).astype(int).clip(0, N - 1), (kx[m] * s + N / 2).astype(int).clip(0, N - 1)].clip(0, 255)
    # yama ağı: orta + 4 halka
    n, hal = 24, 4; nok = [(0., 0.)] + [(r1 * h / hal * np.cos(t), r1 * h / hal * np.sin(t)) for h in range(1, hal + 1) for t in np.arange(n) * 2 * np.pi / n]
    nok = np.array(nok); pi = ((nok / yari + 1) * N / 2); ip = pi.astype(int).clip(0, N - 1)
    kal = np.r_[0.0025, np.repeat([0.0025, 0.0025, 0.002, -0.0005], n)]            # kenarı yüzeye girer
    yp = c + nok[:, :1] * u + nok[:, 1:] * v + (Zk[ip[:, 1], ip[:, 0]] + kal)[:, None] * d
    yuv = np.c_[(pi - N / 2) / s + N / 2, np.ones(len(pi))] @ T
    uc = [(0, 1 + i, 1 + (i + 1) % n) for i in range(n)]
    for h in range(hal - 1):
        for i in range(n):
            a, b = 1 + h * n + i, 1 + h * n + (i + 1) % n; uc += [(a, a + n, b + n), (a, b + n, b)]
    uc = np.array(uc)
    fn = np.cross(yp[uc[:, 1]] - yp[uc[:, 0]], yp[uc[:, 2]] - yp[uc[:, 0]]); nn = np.zeros_like(yp)
    for j in range(3): np.add.at(nn, uc[:, j], fn)
    if (nn @ d).mean() < 0: uc, nn = uc[:, ::-1], -nn
    nn /= np.linalg.norm(nn, axis=1, keepdims=True)
    S = P - c; ust = np.where((np.hypot(S @ u, S @ v) < r1 * 1.6) & (np.hypot(S @ u, S @ v) > r0) & (np.abs(S @ d) < 0.03))[0]
    en = ust[np.linalg.norm(P[ust][None] - yp[:, None], axis=2).argmin(1)]

    def ekle(i, yeni):
        a = g.j["accessors"][i]; t = np.concatenate([g.oku(i), yeni.astype(g.oku(i).dtype)])
        while len(g.bin) % 4: g.bin.append(0)
        hedef = {"buffer": 0, "byteOffset": len(g.bin), "byteLength": t.nbytes}
        g.bin += t.tobytes(); g.j["bufferViews"].append(hedef)
        a.update(bufferView=len(g.j["bufferViews"]) - 1, byteOffset=0, count=len(t))
        if "min" in a: a["min"], a["max"] = t.min(0).tolist(), t.max(0).tolist()
    n0 = len(P)
    for ad_, i in at.items():
        ekle(i, {"POSITION": yp, "TEXCOORD_0": yuv, "NORMAL": nn}.get(ad_, g.oku(i)[en]))
    ekle(g.p["indices"], (uc + n0).reshape(-1, 1))
    while len(g.bin) % 4: g.bin.append(0)
    g.j["buffers"][0]["byteLength"] = len(g.bin)
    dosya = o.get("doku")
    g.renk_yaz(img, dosya)
    for hangi in ("normal", "orm"):   # iç katın kabartması ve gölgesi yamada görünmesin: düz kabartma, çevrenin ortalama parlaklığı
        if g.doku_no(hangi) is None: continue
        t = g.renk(hangi).copy(); h, w = t.shape[:2]; cevre = uu[(R > r1) & (R < r1 * 1.3) & np.isfinite(zb)]
        deger = (128, 128, 255) if hangi == "normal" else np.median(t[(cevre[:, 1] % 1 * h).astype(int).clip(0, h - 1), (cevre[:, 0] % 1 * w).astype(int).clip(0, w - 1)], 0)
        yy, xx = np.mgrid[0:h, 0:w]; k = np.stack([(xx + .5) / w, (yy + .5) / h, np.ones(xx.shape)], -1) @ L
        t[np.hypot(k[..., 0] - N / 2, k[..., 1] - N / 2) / (N / 2) * yari < r0 * 1.1] = deger
        g.renk_yaz(t, dosya and dosya.replace(".jpg", f"_{hangi}.jpg"), hangi)
    g.kaydet(arg[1]); print("yama:", len(yp), "köşe", len(uc), "üçgen")


if __name__ == "__main__":
    main()
