#!/usr/bin/env python3
"""Zırhın metal yüzeylerine kademe rengi verir (ör. Altın set gümüş gri durmasın diye altın yaldız).

Metal yerleri _orm haritasının mavi kanalından (metallik), renksiz yerleri renk dokusundan bulunur; açık-koyu ayrıntı kalır.
Deri, kumaş, ten ve zaten renkli kakmalar değişmez.

  python3 metal_boya.py <girdi.glb> <cikti.glb> --orm=orm.jpg [--doku=renk.jpg] [--ton=altin] [--guc=0.8] [--esik=0.35]
                        [--kemik=leftarm,leftforearm,...]  yalnız bu kemiklere bağlı plakalar boyanır (siyah deri zırhta omuzluk,
                                        kolluk, dizlik); orada metallik yerine açıklık ölçülür: --parlak'tan (0-255) açık yer metaldir
"""
import sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from bas_bagla import Glb

TON = {"altin": [(0, (8, 5, 2)), (60, (58, 38, 14)), (125, (158, 114, 46)), (185, (226, 184, 96)), (255, (255, 240, 196))]}


def main():
    arg = [a for a in sys.argv[1:] if not a.startswith("--")]
    o = dict(a[2:].split("=", 1) for a in sys.argv[1:] if a.startswith("--"))
    guc, esik, parlak = (float(o.get(k, v)) for k, v in (("guc", 0.8), ("esik", 0.35), ("parlak", 50)))
    g = Glb(arg[0]); img = g.renk().astype(float); H, W = img.shape[:2]
    met = np.asarray(Image.open(o["orm"]).convert("RGB").resize((W, H), Image.BILINEAR))[..., 2] / 255.0
    mx, mn = img.max(-1), img.min(-1); L = img @ np.array([.299, .587, .114])
    doy = (mx - mn) / np.maximum(mx, 40)
    m = np.clip((met - esik) / 0.25, 0, 1)
    if "kemik" in o:
        uv, J, Wg = (g.ozellik(k) for k in ("TEXCOORD_0", "JOINTS_0", "WEIGHTS_0")); F = g.oku(g.p["indices"]).reshape(-1, 3).astype(int)
        kem = g.kemikler(); no = {kem[k][0] for k in o["kemik"].split(",")}
        en = np.isin(J[np.arange(len(J)), Wg.argmax(1)], list(no))
        yer = Image.new("L", (W, H)); ciz = ImageDraw.Draw(yer)
        for f in F[en[F].sum(1) >= 2]: ciz.polygon([(float(x) * W, float(y) * H) for x, y in uv[f]], 255, 255)
        yer = np.asarray(yer.filter(ImageFilter.MaxFilter(5))) / 255.0
        ort = np.asarray(Image.fromarray(L.round().astype(np.uint8)).filter(ImageFilter.GaussianBlur(4)), float)   # çizik ve gölge leke yapmasın
        m = yer * np.clip((ort - parlak) / 15, 0, 1)
    m *= np.clip((0.34 - doy) / 0.12, 0, 1)                                    # renkli yer (kakma, deri, ten) kalır
    m = np.asarray(Image.fromarray((m * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.5))) / 255.0 * guc
    k, r = zip(*TON[o.get("ton", "altin")]); r = np.array(r, float)
    yeni = np.stack([np.interp(L, k, r[:, i]) for i in range(3)], -1)
    g.renk_yaz((img * (1 - m[..., None]) + yeni * m[..., None]).round().clip(0, 255).astype(np.uint8), o.get("doku"))
    g.kaydet(arg[1]); print(arg[0].split("/")[-1], "boyanan pay: %.2f" % (m > guc / 2).mean())


if __name__ == "__main__":
    main()
