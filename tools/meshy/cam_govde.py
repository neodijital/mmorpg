# Çam kartının gövdesi: python cam_govde.py <eski Kart_Cam.png> client-godot/Doga/Bitki/Kart_Cam.png
# Uzaktan iyi duran gövde yakından ince, düz bej bir bambu gibiydi. Yaprağın altında kalan gövde 1,5 kat kalınlaşır,
# kabuk çatlakları ve yuvarlaklık gölgesi alır, rengi koyulaşır; dibi çimene karışacak biçimde tırtıklı biter.
# Girdi, düzeltilmemiş eski resimdir (git geçmişinde 0.219.0).
import sys
import numpy as np
from PIL import Image

im = np.array(Image.open(sys.argv[1]).convert('RGBA')).astype(np.float32)
H, W = im.shape[:2]
rs = np.random.RandomState(9)


def gurultu(h, w, sy, sx):
    k = Image.fromarray((rs.rand(max(h // sy, 2), max(w // sx, 2)) * 255).astype(np.uint8))
    return np.asarray(k.resize((w, h), Image.BICUBIC)).astype(np.float32) / 255


for n in range(4):
    k = im[:, n * 512:n * 512 + 512]
    a = k[..., 3] > 110
    # Gövde ekseni: dipten yukarı, her satırda bir öncekine en yakın dolu parça.
    c = np.zeros(H); yar = np.zeros(H)
    dolu = np.where(a[H - 60:].any(1))[0].max() + H - 60
    x = np.where(a[dolu - 40])[0]; on = x.mean(); bas, kayip = 0, 0
    for y in range(dolu, int(H * 0.60), -1):
        x = np.where(a[y])[0]
        if len(x):
            p = np.split(x, np.where(np.diff(x) > 1)[0] + 1)
            q = min(p, key=lambda r: abs(r.mean() - on) - len(r) * 0.2)
            if abs(q.mean() - on) < 5 or y > dolu - 40: c[y], yar[y] = q.mean(), len(q) / 2; on = q.mean() if y < dolu - 25 else on; kayip = 0; continue
        c[y], yar[y] = on, yar[y + 1] if y < dolu else 6; kayip += 1
        if kayip > 5: bas = y + 6; break          # yaprağın içinde gövde seçilmiyor: burada bırak
    bas = max(bas, int(H * (0.70 if n == 3 else 0.60)) + 1)      # dördüncü çamda yaprak gövdeyi daha aşağıda örter
    med = np.array([np.median(yar[max(y - 7, bas):y + 8]) if bas <= y < dolu - 40 else yar[y] for y in range(H)])
    c[:bas] = c[bas]
    cy = np.convolve(np.pad(c, 8, 'edge'), np.ones(17) / 17, 'same')[8:-8]
    kabuk = gurultu(H, 512, 26, 3) * 0.6 + gurultu(H, 512, 7, 4) * 0.4
    eski = k.copy()
    for y in range(bas, dolu + 1):
        r = min(med[y], 26 if y > dolu - 40 else 17)
        t = np.clip((y - bas) / 110, 0, 1)
        kat = 1 + 0.55 * t * (1 if y < dolu - 40 else (dolu - y) / 40)   # kökün yayvanlığı olduğu gibi kalır
        x = np.arange(512); u = (x - cy[y]) / max(r * kat, 1)
        ic = np.abs(u) <= 1
        if ic.any():
            src = np.clip(np.round(cy[y] + u[ic] * r * 0.85), 0, 511).astype(int)
            renk = eski[y, src, :3]
            l = renk.mean(1, keepdims=True)
            v = np.clip(1 - 0.55 * np.abs(u[ic] + 0.25) ** 2, 0.3, 1) * (0.42 + 0.75 * kabuk[y, ic])
            yeni = l * np.array([1.02, 0.86, 0.72]) * v[:, None] * 0.78
            k[y, ic, :3] = yeni * t + renk * (1 - t)
            k[y, ic, 3] = np.maximum(k[y, ic, 3], 255)
    dis = np.zeros(512); i = 0
    while i < 512:
        g = rs.randint(4, 8); h = rs.uniform(6, 20)
        for q in range(min(g, 512 - i)): dis[i + q] = h * (1 - abs(q - g / 2) / (g / 2))
        i += g
    for y in range(dolu - 24, H): k[y, (dolu - y) < dis, 3] = 0
# Saydam yerlerin rengi: mip'lerde kenar açık renk sızdırmasın.
Image.fromarray(np.clip(im, 0, 255).astype(np.uint8)).save(sys.argv[2])
