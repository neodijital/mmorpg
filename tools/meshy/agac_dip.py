# Kart ağaçların dibini düzeltir: python agac_dip.py client-godot/Doga/Bitki
# Meshy ağaç kartlarında (Koru, Hus) dipteki taş ve sarmaşık tabanı düz bir çizgiyle bitiyordu: yakından bakınca ağaç,
# havada duran bir tepsinin üstünde gibiydi. Taşlar silinir, gövdenin dibindeki sarmaşık daralır, alt kenar çimen
# yaprağı gibi tırtıklı biter. Aynı dosyaya ikinci kez çalıştırma (bir şey bozmaz, yalnız biraz daha siler).
import sys
import numpy as np
from PIL import Image

rs = np.random.RandomState(5)
# (karo x, karo y) 512'lik karolar; sağ alttaki tepeden görünüş, dokunulmaz.
for ad, sarmasik in (('Meshy_Koru', True), ('Meshy_Hus', False)):
    yol = f'{sys.argv[1]}/{ad}.png'
    im = np.array(Image.open(yol).convert('RGBA'))
    for kx, ky in ((0, 0), (1, 0), (0, 1)):
        k = im[ky * 512:ky * 512 + 512, kx * 512:kx * 512 + 512]
        dolu = np.where(k[..., 3].max(1) > 128)[0]
        dip = dolu.max()
        govde = k[dip - 60:dip - 45, :, 3] > 128                    # tabanın üstünde yalnız gövde var
        x0 = np.where(govde.any(0))[0]
        orta, yari = (x0.min() + x0.max()) / 2, (x0.max() - x0.min()) / 2
        x = np.arange(512)
        u = np.abs(x - orta)
        # Alt sınır: çimen yaprakları (3-5 px aralıkla sivri dişler), kenara doğru yükselir.
        dis = np.zeros(512); i = 0
        while i < 512:
            g = rs.randint(3, 6); h = rs.uniform(4, 13)
            for q in range(g):
                if i + q < 512: dis[i + q] = h * (1 - abs(q - g / 2) / (g / 2))
            i += g
        yan = yari + (12 if sarmasik else 26)
        alt = dis * 0.8 + np.clip((u - yari) / (yan - yari), 0, 4) ** 1.5 * (16 if sarmasik else 9)
        for y in range(max(dip - 48, 0), 512):
            sil = (dip - y) < alt
            if sarmasik: sil |= u > yan + (dip - y) * 0.15
            k[y, sil, 3] = 0
    Image.fromarray(im).save(yol)
