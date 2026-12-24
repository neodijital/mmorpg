#!/usr/bin/env python3
"""Kumaşın önüne çıkan koyu astar üçgenlerini, çevrelerindeki kumaşın rengine boyar (0.201 sonrası: elf Sağlıkçı ön paneli).

Kaynak modelde panelin ortası içeri çöküktür, arkasındaki koyu astar panelin ucunda delik gibi görünür. Verilen noktaya
verilen yönden bakınca görünen koyu üçgenler bulunur; dokudaki yerleri çevredeki kumaşın ortanca rengini alır.

  python3 astar_boya.py <girdi.glb> <cikti.glb> --merkez=x,y,z [--yon=0.1,0.25,1] [--yari=0.06] [--koyu=45] [--doku=renk.jpg]
"""
import sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from bas_bagla import Glb
from delik_yama import cizdir


def main():
    arg = [a for a in sys.argv[1:] if not a.startswith("--")]
    o = dict(a[2:].split("=", 1) for a in sys.argv[1:] if a.startswith("--"))
    c = np.array([float(x) for x in o["merkez"].split(",")]); d = np.array([float(x) for x in o.get("yon", "0.1,0.25,1").split(",")])
    yari, koyu = float(o.get("yari", 0.06)), float(o.get("koyu", 45))
    d /= np.linalg.norm(d); u = np.cross([0, 1, 0], d); u /= np.linalg.norm(u); v = np.cross(d, u)
    g = Glb(arg[0]); P, uv = g.ozellik("POSITION").astype(float), g.ozellik("TEXCOORD_0").astype(float)
    F = g.oku(g.p["indices"]).reshape(-1, 3).astype(int); img = g.renk().copy(); H, W = img.shape[:2]
    # üçgen numarası için her üçgene ayrı köşe: cizdir'in doku çıktısında numara taşınır
    Pt = P[F].reshape(-1, 3); Ft = np.arange(len(Pt)).reshape(-1, 3); no = np.repeat(np.arange(len(F)), 3)
    N, genis = 700, 0.22
    zb, uu = cizdir(Pt, Ft, uv[F].reshape(-1, 2), c, u, v, d, genis, N)
    _, ii = cizdir(Pt, Ft, np.c_[no, no].astype(float), c, u, v, d, genis, N)
    y, x = np.mgrid[0:N, 0:N]; dai = (np.hypot(x - N / 2, y - N / 2) < N / 2 * yari / genis) & np.isfinite(zb)
    r = img[(uu[..., 1] % 1 * H).astype(int).clip(0, H - 1), (uu[..., 0] % 1 * W).astype(int).clip(0, W - 1)]
    kara = dai & (r.max(-1) < koyu)
    renk = np.median(r[dai & ~kara & (r.max(-1) > koyu * 1.6)], axis=0)
    say = np.bincount(ii[kara][:, 0].round().astype(int), minlength=len(F)); hep = np.bincount(ii[dai][:, 0].round().astype(int), minlength=len(F)); sec = np.where((say > 12) & (say > hep * 0.5))[0]
    m = Image.new("L", (W, H)); ciz = ImageDraw.Draw(m)
    for t in sec: ciz.polygon([(float(a % 1 * W), float(b % 1 * H)) for a, b in uv[F[t]]], fill=255, outline=255)
    a = np.asarray(m.filter(ImageFilter.MaxFilter(5)))[..., None] / 255.0
    ic = img.astype(float); yeni = renk * (1 + (ic.mean(-1, keepdims=True) - 25).clip(-12, 12) / 120)
    g.renk_yaz((ic * (1 - a) + yeni * a).clip(0, 255).round().astype(np.uint8), o.get("doku"))
    g.kaydet(arg[1]); print(arg[0].split("/")[-1], "boyanan üçgen:", len(sec), "renk", renk)


if __name__ == "__main__":
    main()
