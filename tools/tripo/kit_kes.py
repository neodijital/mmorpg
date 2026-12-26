# dekor_hazirla.py'nin çıktısından (Kit_*.obj) oyunun istediği parçaları keser ve oranlarını düzeltir. Doku yeniden
# pişirilmez: parçalar aynı dokuyu paylaşır, kesilen yüz Doga/Zemin'deki taş dokusuyla kapanır.
#
#   python kit_kes.py <klasor>      (dekor_hazirla.py'nin çıktı klasörü; yerinde yazar, bir kez koşulur)
#
#   Kit_Tapinak_Sutun  → aynısı (incelmiş, 8,2 m) + _Kirik, _Dip, _Govde
#   Kit_Kopru          → 12 m'lik düz ara parça (metre; ön/arka ±X, döşemenin üstü y=0) + Kit_Kopru_Ayak (2 m'lik ayak dilimi)
#   Kit_Zindan_Kemer   → 8 m'lik koridorun ağzına oturan kemer (metre)
#   Kit_Zindan_Mesale  → sıfır noktası alevin dibi, plaka arkada (-Z)
#   Kit_Cadir, Kit_SivriKazik, Kit_KaleMangal, Kit_SarmasikKapi → yalnız metre ölçüsü
import os, sys
import numpy as np

D = sys.argv[1]
KESIT = '../Zemin/granite_tile_04.jpg'


def oku(ad):
    v, vt, vn, f = [], [], [], []
    for s in open(os.path.join(D, ad + '.obj')):
        p = s.split()
        if not p: continue
        if p[0] == 'v': v.append([float(x) for x in p[1:4]])
        elif p[0] == 'vt': vt.append([float(x) for x in p[1:3]])
        elif p[0] == 'vn': vn.append([float(x) for x in p[1:4]])
        elif p[0] == 'f': f.append([[int(i) - 1 for i in k.split('/')] for k in p[1:]])
    f = np.array(f)
    return np.concatenate([np.array(v)[f[..., 0]], np.array(vt)[f[..., 1]], np.array(vn)[f[..., 2]]], -1)   # (üçgen, 3, 8)


def egri(t, i, x, y):
    """i ekseninde parça parça doğrusal yeniden ölçekleme (x → y); normal türevin tersiyle düzelir."""
    t = t.copy()
    orta = t[..., i].mean(1)
    k = np.clip(np.searchsorted(x, orta) - 1, 0, len(x) - 2)
    t[..., 5 + i] /= (np.diff(y) / np.diff(x))[k][:, None]
    t[..., i] = np.interp(t[..., i], x, y)
    t[..., 5:8] /= np.linalg.norm(t[..., 5:8], axis=-1, keepdims=True) + 1e-9
    return t


def olcek(t, s):
    t = t.copy(); s = np.array(s, float)
    t[..., :3] *= s; t[..., 5:8] /= s
    t[..., 5:8] /= np.linalg.norm(t[..., 5:8], axis=-1, keepdims=True) + 1e-9
    return t


def kes(t, n, d):
    """n·p <= d tarafı kalır. Dönen: üçgenler, kesit noktaları."""
    n = np.array(n, float); cikti, kenar = [], []
    u = t[..., :3] @ n - d
    ic = (u <= 0).all(1); cikti += list(t[ic])
    for a, h in zip(t[~ic & (u <= 0).any(1)], u[~ic & (u <= 0).any(1)]):
        c = []
        for i in range(3):
            j = (i + 1) % 3
            if h[i] <= 0: c.append(a[i])
            if (h[i] <= 0) != (h[j] <= 0):
                p = a[i] + (a[j] - a[i]) * (h[i] / (h[i] - h[j])); c.append(p); kenar.append(p[:3])
        cikti += [np.array([c[0], c[i], c[i + 1]]) for i in range(1, len(c) - 1)]
    return np.array(cikti), np.array(kenar)


def kapak(p, n, cokuk, boy=0.22):
    """Kesiti dışbükey zarfla kapatır (yuvarlak gövde için); ortası cokuk kadar içeride, kırık dursun."""
    n = np.array(n, float); n /= np.linalg.norm(n)
    a = np.cross(n, [1, 0, 0]); a /= np.linalg.norm(a); b = np.cross(n, a); o = p.mean(0)
    q = np.stack([(p - o) @ a, (p - o) @ b], 1)
    q = q[np.argsort(q[:, 0])]
    capraz = lambda k, m: k[0] * m[1] - k[1] * m[0]
    def yari(l):
        h = []
        for r in l:
            while len(h) > 1 and capraz(h[-1] - h[-2], r - h[-2]) <= 0: h.pop()
            h.append(r)
        return h[:-1]
    h = np.array(yari(q) + yari(q[::-1])); r = np.random.default_rng(3)
    ara = h * 0.55; dz = -cokuk * r.uniform(0.2, 1.0, len(h))
    P = lambda s, z: o + a * s[0] + b * s[1] + n * z
    ucgen = []
    def ekle(*k):
        pp = np.array([x[0] for x in k]); nn = np.cross(pp[1] - pp[0], pp[2] - pp[0]); nn /= np.linalg.norm(nn) + 1e-12
        if nn @ n < 0: pp = pp[::-1]; k = k[::-1]; nn = -nn
        ucgen.append([np.concatenate([x[0], x[1] / boy, nn]) for x in k])
    m = len(h)
    for i in range(m):
        j = (i + 1) % m
        A, B = (P(h[i], 0), h[i]), (P(h[j], 0), h[j]); C, E = (P(ara[i], dz[i]), ara[i]), (P(ara[j], dz[j]), ara[j])
        ekle(A, B, E); ekle(A, E, C); ekle(C, E, (P((0, 0), -cokuk * 0.5), np.zeros(2)))
    return np.array(ucgen)


def yaz(ad, t, doku, kap=None):
    gr = [(ad, t)] + ([('Kesit', kap)] if kap is not None else [])
    s = [f'mtllib {ad}.mtl', f'o {ad}']; f = []; say = [0, 0, 0]
    for mat, g in gr:
        i = []
        for k, (a, b, on) in enumerate([(0, 3, 'v'), (3, 5, 'vt'), (5, 8, 'vn')]):
            u, ters = np.unique(g[..., a:b].reshape(-1, b - a).round(5 if k < 2 else 4), axis=0, return_inverse=True)
            s += [on + ' ' + ' '.join(f'{x:.5f}' for x in r) for r in u]
            i.append(ters.reshape(-1, 3) + 1 + say[k]); say[k] += len(u)
        f += [f'usemtl {mat}', 's 1'] + ['f ' + ' '.join(f'{i[0][n, c]}/{i[1][n, c]}/{i[2][n, c]}' for c in range(3)) for n in range(len(g))]
    open(os.path.join(D, ad + '.obj'), 'w').write('\n'.join(s + f) + '\n')
    m = f'newmtl {ad}\nKd 1 1 1\nmap_Kd {doku}.jpg\n' + (f'newmtl Kesit\nKd 1 1 1\nmap_Kd {KESIT}\n' if kap is not None else '')
    open(os.path.join(D, ad + '.mtl'), 'w').write(m)
    h = np.concatenate([g for _, g in gr]).reshape(-1, 8)
    print(f'{ad}: {len(t)} üçgen, {h[:, :3].min(0).round(2)} .. {h[:, :3].max(0).round(2)}')


def var(ad): return os.path.exists(os.path.join(D, ad + '.obj'))


if var('Kit_Tapinak_Sutun'):
    S = 'Kit_Tapinak_Sutun'; MET = np.array([8.2] * 3 + [1] * 5)
    t = olcek(oku(S), (0.8, 1, 0.8)); yaz(S, t * MET, S)
    for ad, y, n in (('Kit_Tapinak_Kirik', 0.56, (0.30, 1, 0.16)), ('Kit_Tapinak_Dip', 0.29, (-0.22, 1, 0.2))):
        k, p = kes(t, n, y); yaz(ad, k * MET, S, kapak(p, n, 0.015) * MET)
    k, p = kes(t, (0.25, 1, 0.1), 0.79); k2, p2 = kes(k, (0.1, -1, 0.22), -0.25)
    g = np.concatenate([kapak(p, (0.25, 1, 0.1), 0.015), kapak(p2, (0.1, -1, 0.22), 0.015)])
    for a in (k2, g): a[..., 1] -= 0.52
    yaz('Kit_Tapinak_Govde', k2 * MET, S, g * MET)
if var('Kit_Kopru'):
    t = oku('Kit_Kopru'); DOSEME = 0.384
    t[..., 2] /= 1 + 0.375 * t[..., 0]            # Tripo'nun perspektif daralması düzelir
    t = kes(kes(t, (1, 0, 0), 0.33)[0], (-1, 0, 0), 0.33)[0]
    t[..., 1] -= DOSEME; t = olcek(t, (12 / 0.66, 16, 18.5))
    a = kes(t, (0, 1, 0), -DOSEME * 16 + 2.0)[0]; a = a.copy(); a[..., 1] += DOSEME * 16 - 2.0   # üstü y=0, altı -2
    yaz('Kit_Kopru', t, 'Kit_Kopru'); yaz('Kit_Kopru_Ayak', a, 'Kit_Kopru')
if var('Kit_Zindan_Kemer'):
    t = oku('Kit_Zindan_Kemer')
    x = np.array([0.045, 0.177, 0.30, 0.51]); y = np.array([0.55, 3.9, 5.0, 5.4])
    t = egri(t, 0, np.concatenate([-x[::-1], x]), np.concatenate([-y[::-1], y]))
    t = olcek(t, (1, 8.9, 3.0)); t[..., 1] -= 0.55   # eşik taşı zeminin altında kalır
    yaz('Kit_Zindan_Kemer', t, 'Kit_Zindan_Kemer')
if var('Kit_Zindan_Mesale'):
    t = oku('Kit_Zindan_Mesale'); t[..., 1] -= 0.93; t[..., 2] -= 0.357
    yaz('Kit_Zindan_Mesale', olcek(t, (1.1, 1.1, 1.1)), 'Kit_Zindan_Mesale')
for ad, s in (('Kit_Cadir', 5.4), ('Kit_SivriKazik', 3.3), ('Kit_KaleMangal', 1.8), ('Kit_SarmasikKapi', 6.7)):
    if var(ad): yaz(ad, olcek(oku(ad), (s, s, s)), ad)
if var('Kit_SivriKazik'):   # yontulmuş uç güneşte bembeyaz parlıyordu: açık pikseller koyulaşır
    from PIL import Image
    yol = os.path.join(D, 'Kit_SivriKazik.jpg'); p = np.asarray(Image.open(yol).convert('RGB'), np.float32) / 255
    g = p.max(-1, keepdims=True); y = np.where(g > 0.42, 0.42 + (g - 0.42) * 0.3, g)
    Image.fromarray((p * y / np.maximum(g, 1e-3) * 255).astype(np.uint8)).save(yol, quality=92)
