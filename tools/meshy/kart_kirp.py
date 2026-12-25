# Meshy ağaç kartlarının (Meshy_Koru_*, Meshy_Hus_*) dörtgenini ağacın dış çizgisine kırpar.
#   python kart_kirp.py        (Doga/Bitki içindeki .obj dosyalarını yeniden yazar; doku aynı kalır)
# Kartın çoğu saydamdı (Koru'da %80, Huş'ta %66) ama ekran kartı saydam pikseli de hesaplar: sık koruda üst üste onlarca kart.
# _a, _b, _c aynı çizgiyi kullanır (üçünün birleşimi): oyunda tek MultiMesh'te çizilirler (Nature.cs → KartAgac).
# Ağacın görünüşü değişmez: çizgi her satırda ağacın dışında, uzaktaki bulanık doku için de pay bırakılır (PAY).
import os
import numpy as np
from PIL import Image

KLASOR = os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'client-godot', 'Doga', 'Bitki')
PAY = 0.03                      # kart eninin oranı
YER = {'a': (0, 0), 'b': (1, 0), 'c': (0, 1)}   # 2×2'lik dokudaki yeri (sütun, satır; üstten)
KENAR = 0.004                   # dokuda komşu ağacın sızmaması için bırakılan pay (eski dörtgenle aynı)
# ad: (tabanın y'si, seviyeler). Seviye: tabandan yukarı oran; gövde ile taç arasındaki basamak ayrı köşelerle.
AGAC = {'Meshy_Koru': -0.02, 'Meshy_Hus': -0.014}


def kirp(ad, y0):
    im = np.asarray(Image.open(os.path.join(KLASOR, ad + '.png')).convert('RGBA'))[..., 3] > 40
    n = im.shape[0] // 2
    dolu = np.zeros((n, n), bool)
    for s, r in YER.values():
        dolu |= im[r * n:(r + 1) * n, s * n:(s + 1) * n]
    dolu = dolu[::-1]           # satır 0: taban
    sol = np.array([np.argmax(d) / n if d.any() else 0.5 for d in dolu])
    sag = np.array([1 - np.argmax(d[::-1]) / n if d.any() else 0.5 for d in dolu])
    # Tacın başladığı satır: genişliğin en çoğunun %35'ini ilk geçtiği yer.
    en = sag - sol
    tac = int(np.argmax(en > 0.35 * en.max())) / n - PAY / 2
    kat = [(0.0, tac)] + [(tac + (1 - tac) * i / 4, tac + (1 - tac) * (i + 1) / 4) for i in range(4)]

    def uc(a, b):
        i, j = max(0, int((a - PAY) * n)), min(n, int((b + PAY) * n) + 1)
        return max(KENAR * 2, sol[i:j].min() - PAY), min(1 - KENAR * 2, sag[i:j].max() + PAY)
    sinir = [uc(a, b) for a, b in kat]
    sinir[0] = (sol[:int(tac * n)].min() - PAY, sag[:int(tac * n)].max() + PAY)
    seviye = [(0.0, *sinir[0]), (tac, *sinir[0]), (tac, *sinir[1])]
    for i in range(2, 5):
        # İki katın arasındaki köşe ikisini de örter.
        seviye.append((kat[i][0], min(sinir[i - 1][0], sinir[i][0]), max(sinir[i - 1][1], sinir[i][1])))
    seviye.append((1.0, *sinir[4]))
    alan = sum((q[0] - p[0]) * ((p[2] - p[1]) + (q[2] - q[1])) / 2 for p, q in zip(seviye, seviye[1:]))
    # Denetim: ağacın hiçbir pikseli çizginin dışında kalmaz.
    for p, q in zip(seviye, seviye[1:]):
        for r in range(int(p[0] * n), min(n, int(q[0] * n))):
            t = (r / n - p[0]) / max(q[0] - p[0], 1e-6)
            assert not dolu[r].any() or (p[1] + (q[1] - p[1]) * t <= sol[r] and p[2] + (q[2] - p[2]) * t >= sag[r]), (ad, r)
    for harf, (s, r) in YER.items():
        with open(os.path.join(KLASOR, f'{ad}_{harf}.obj'), 'w', newline='\n') as f:
            f.write(f'mtllib {ad}.mtl\no {ad}_{harf}\nvn 0 1 0\nusemtl {ad}\n')
            kose = [(x, y) for y, l, g in seviye for x in (l, g)]
            for x, y in kose:
                x, y = np.clip(x, KENAR * 2, 1 - KENAR * 2), np.clip(y, KENAR * 2, 1 - KENAR * 2)
                k = 1.02 / (1 - 4 * KENAR)
                f.write(f'v {-0.51 + (x - 2 * KENAR) * k:.5f} {y0 + (y - 2 * KENAR) * k:.5f} 0\n')
            for x, y in kose:
                x, y = np.clip(x, KENAR * 2, 1 - KENAR * 2), np.clip(y, KENAR * 2, 1 - KENAR * 2)
                f.write(f'vt {(s + x) / 2:.5f} {(1 - r + y) / 2:.5f}\n')
            for i in range(len(seviye) - 1):
                if seviye[i][0] == seviye[i + 1][0]:
                    continue
                a = 2 * i + 1
                f.write(f'f {a}/{a}/1 {a+1}/{a+1}/1 {a+3}/{a+3}/1\nf {a}/{a}/1 {a+3}/{a+3}/1 {a+2}/{a+2}/1\n')
    print(f'{ad}: dörtgenin %{100 * alan:.0f} kadarı çiziliyor, {sum(p[0] != q[0] for p, q in zip(seviye, seviye[1:])) * 2} üçgen')


for ad, y0 in AGAC.items():
    kirp(ad, y0)
