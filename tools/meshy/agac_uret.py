# Şehir ağaçları ve çalıları (Doga/Agac/agac_a..c, cali_a..b, servi.glb): gövde ve dalları gerçek tüp, yaprakları küçük yaprak
# demeti kartları olan hafif modeller. Kart dokusu Poly Haven'ın yaprak fotoğraflarından (CC0) burada dizilir.
#
#   python3 agac_uret.py <yaprak renk.png/jpg> <yaprak alfa.png> <kabuk renk.jpg> <çıktı klasörü>
#   (Poly Haven "Island Tree 01": leaves_diff, leaves_alpha, branches_diff; 1k)
#
# Modellerde doku ve malzeme yok; Scripts/World/SehirAgaclari.cs verir. Yüzey sırası: 0 kabuk, 1 yaprak (çalıda yalnız yaprak).
# Yaprak kartının normali kartın değil taçtan dışarı bakan yönüdür: taç tek yumuşak hacim gibi aydınlanır.
# Köşe rengi: taçın içi ve altı koyu (gökten az ışık alır). Boyut metre, dip (0, 0, 0).
import sys, json, struct, os
import numpy as np
from PIL import Image, ImageDraw
from scipy import ndimage

rng = np.random.default_rng(7)   # cicekli_uret.py de bu dosyadaki geometriyi kullanır

# --- yaprak demeti atlası: 2×2 demet, 1024 px ---
def yapraklar():
    im = Image.open(renk).convert('RGB'); a = Image.open(alfa).convert('L').resize(im.size)
    m = np.asarray(a) > 128
    l, n = ndimage.label(m)
    out = []
    for i, s in enumerate(ndimage.find_objects(l)):
        if (l[s] == i + 1).sum() < 4000: continue
        k = (s[1].start, s[0].start, s[1].stop, s[0].stop)
        p = im.crop(k).convert('RGBA'); p.putalpha(Image.fromarray(((l[s] == i + 1) * 255).astype('uint8')))
        out.append(p)
    return out

def demet(Y, S=1024):   # iki kat büyük çizilir, sonra küçülür
    tuval = Image.new('RGBA', (S, S))
    c = S / 2
    d = ImageDraw.Draw(tuval)
    for _ in range(9):
        a = rng.uniform(0, 2 * np.pi); r = S * rng.uniform(.2, .3)
        d.line([(c, c), (c + r * .5 * np.cos(a + .2), c + r * .5 * np.sin(a + .2)), (c + r * np.cos(a), c + r * np.sin(a))], fill=(74, 60, 44, 255), width=7)
    n = 210
    for k in range(n):
        t = k / n                                    # arkadan öne: koyudan açığa
        a = rng.uniform(0, 2 * np.pi)
        r = S * .40 * np.sqrt(rng.uniform(0.0, 1.0)) * (1 - .25 * t) * (1 + .12 * np.sin(5 * a + 1))
        y = Y[rng.integers(len(Y))]
        b = S * rng.uniform(.085, .125)
        y = y.resize((max(3, int(y.width * b / y.height)), int(b)), Image.LANCZOS)
        e = np.asarray(y).astype(np.float32)
        ton = (.42 + .58 * t) * rng.uniform(.85, 1.12)
        e[..., :3] = np.clip(e[..., :3] * ton * np.array([rng.uniform(.72, .9), 1.0, .85]), 0, 255)
        y = Image.fromarray(e.astype('uint8'))
        y = y.rotate(-np.degrees(a) - 90 + rng.uniform(-55, 55), expand=True, resample=Image.BICUBIC)   # ucu dışarı
        tuval.alpha_composite(y, (int(np.clip(c + r * np.cos(a) - y.width / 2, 0, S - y.width)), int(np.clip(c + r * np.sin(a) - y.height / 2, 0, S - y.height))))
    return tuval.resize((S // 2, S // 2), Image.LANCZOS)

def atlas_yaz():
    Y = yapraklar()
    atlas = Image.new('RGBA', (1024, 1024))
    for i in range(4): atlas.paste(demet(Y), (i % 2 * 512, i // 2 * 512))
    e = np.asarray(atlas).copy()
    bos = e[..., 3] < 100      # saydam yere en yakın yaprağın rengi: uzakta kenarlar kararmaz
    idx = ndimage.distance_transform_edt(bos, return_distances=False, return_indices=True)
    e[..., :3] = e[..., :3][tuple(idx)]
    Image.fromarray(e).save(os.path.join(cikti, 'yaprak.png'))
    Image.open(kabuk).convert('RGB').resize((512, 512), Image.LANCZOS).save(os.path.join(cikti, 'kabuk.jpg'), quality=88)

# --- geometri ---
class Yuzey:
    def __init__(s): s.P, s.N, s.U, s.C, s.I = [], [], [], [], []
    def ekle(s, p, n, u, c, i):
        b = len(s.P); s.P += list(p); s.N += list(n); s.U += list(u); s.C += list(c); s.I += [b + k for k in i]

def birim(v): return v / (np.linalg.norm(v) + 1e-9)

def tup(y, yol, yaricap, kenar):
    yol = np.array(yol); L = 0; P, N, U = [], [], []
    for k, p in enumerate(yol):
        t = birim(yol[min(k + 1, len(yol) - 1)] - yol[max(k - 1, 0)])
        a = birim(np.cross(t, [0, 0, 1] if abs(t[2]) < .8 else [1, 0, 0])); b = np.cross(t, a)
        if k: L += np.linalg.norm(p - yol[k - 1])
        for j in range(kenar + 1):
            f = 2 * np.pi * j / kenar; n = a * np.cos(f) + b * np.sin(f)
            P.append(p + n * yaricap[k]); N.append(n); U.append((round(max(1, yaricap[0] * 5)) * j / kenar, L / 1.3))
    I = []
    for k in range(len(yol) - 1):
        for j in range(kenar):
            q = k * (kenar + 1) + j; I += [q, q + kenar + 1, q + 1, q + 1, q + kenar + 1, q + kenar + 2]
    y.ekle(P, N, U, [(1, 1, 1)] * len(P), I)

def kart(y, m, yon, boy, n, ao):
    a = birim(np.cross(yon, rng.normal(size=3))); b = np.cross(yon, a)
    k = rng.integers(4); u0, v0 = k % 2 * .5, k // 2 * .5
    P = [m + (a * sx + b * sy) * boy / 2 for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    # ortası dışarı kabarık: yandan bakınca çizgi olmaz
    P.append(m + yon * boy * .16)
    U = [(u0, v0), (u0 + .5, v0), (u0 + .5, v0 + .5), (u0, v0 + .5), (u0 + .25, v0 + .25)]
    t = ao * np.array([rng.uniform(.93, 1.05), 1, rng.uniform(.9, 1)])
    N = [birim(n + (p - m) * .35 / boy) for p in P]
    y.ekle(P, N, U, [tuple(np.clip(t, 0, 1))] * 5, [0, 1, 4, 1, 2, 4, 2, 3, 4, 3, 0, 4])

def agac(H, R, govde_r, dal, kume, tac_alt):
    kb, yp = Yuzey(), Yuzey()
    egik = rng.normal(size=2) * .035 * H
    govde = lambda t: np.array([egik[0] * t * t + .06 * np.sin(4 * t), H * .86 * t, egik[1] * t * t + .05 * np.sin(5 * t + 1)])
    T = [0, .04, .15, .35, .55, .78, 1]
    tup(kb, [govde(t) - np.array([0, .15, 0]) * (t == 0) for t in T], [govde_r * f for f in (1.65, 1.2, 1, .82, .6, .32, .06)], 8)
    mrk = np.array([egik[0] * .5, H * (tac_alt + 1) / 2, egik[1] * .5]); yar = np.array([R, H * (1 - tac_alt) / 2, R])
    uc = [govde(1), govde(.9) + rng.normal(size=3) * .2]
    for i in range(dal):
        t = tac_alt * .8 + (.86 - tac_alt * .8) * (i + .5) / dal; a = i * 2.39996 + rng.uniform(-.3, .3)
        b = govde(t); dis = np.array([np.cos(a), 0, np.sin(a)])
        # tacın kabuğuna kadar
        yk = np.clip((b[1] + R * .45 - mrk[1]) / yar[1], -.9, .92); r = R * np.sqrt(1 - yk * yk) * rng.uniform(.68, .85)
        s = np.array([b[0], 0, b[2]]) + dis * r + np.array([0, mrk[1] + yk * yar[1], 0])
        o = b * .5 + s * .5 + np.array([0, -.10 * r, 0]); g = govde_r * (.42 - .22 * t)
        yol = [b, b * .25 + o * .5 + s * .25 - [0, .05 * r, 0], s * .75 + o * .25, s]
        tup(kb, yol, [g, g * .75, g * .45, g * .12], 5)
        uc.append(s)
        for w in (-1, 1):
            p = yol[1] * .4 + yol[2] * .6; q = p + birim(dis * .7 + np.cross(dis, [0, 1, 0]) * w * .8 + np.array([0, rng.uniform(.2, .8), 0])) * r * .5
            tup(kb, [p, q], [g * .4, g * .08], 4); uc.append(q)
    for c in uc:
        kr = R * rng.uniform(.34, .44)
        for k in range(kume):
            v = birim(rng.normal(size=3) + [0, .35, 0]); m = c + v * kr * rng.uniform(.35, 1)
            d = (m - mrk) / yar; rr = np.linalg.norm(d)
            if rr > 1.12: m = mrk + d / rr * 1.08 * yar; rr = 1.08
            n = birim(birim((m - mrk) / yar ** 1) * .75 + v * .45 + [0, .15, 0])
            ao = np.clip(.38 + .5 * np.clip(rr, 0, 1) ** 1.5 + .22 * (m[1] - mrk[1]) / yar[1], .3, 1)
            kart(yp, m, birim(v * .6 + n * .5 + rng.normal(size=3) * .35), R * rng.uniform(.46, .62), n, ao)
    return [('kabuk', kb), ('yaprak', yp)]

def cali(R, H, n):
    yp = Yuzey()
    for k in range(n):
        v = birim(rng.normal(size=3)); v[1] = abs(v[1]); g = rng.uniform(.55, .95)
        m = v * np.array([R, H, R]) * g * np.array([.8, .72, .8]) + [0, H * .12, 0]
        d = birim(v + [0, .25, 0])
        kart(yp, m, birim(d + rng.normal(size=3) * .3), R * rng.uniform(.65, .85), d, np.clip(.4 + .35 * g + .3 * m[1] / H, 0, 1))
    return [('yaprak', yp)]

def servi(R, H, n):   # ince uzun: yaprakları yukarı bakan sık sütun
    yp = Yuzey()
    for k in range(n):
        t = (k + .5) / n; a = k * 2.39996; r = R * np.sin(np.pi * min(1, .28 + t * .72)) ** .8 * (.95 if t < .8 else 1.1 - t * .5)
        dis = np.array([np.cos(a), .15, np.sin(a)]); m = np.array([np.cos(a) * r * .55, .1 + H * .93 * t, np.sin(a) * r * .55])
        kart(yp, m, birim(dis + rng.normal(size=3) * .22), R * rng.uniform(1.15, 1.4) * (1 - .45 * t ** 3), birim(dis + [0, .1, 0]), .62 + .38 * t)
    return [('yaprak', yp)]

def yaz(cikti, ad, yuzler):
    j = dict(asset=dict(version='2.0', generator='agac_uret.py'), scene=0, scenes=[dict(nodes=[0])], nodes=[dict(mesh=0, name=ad)], meshes=[dict(name=ad, primitives=[])], materials=[], accessors=[], bufferViews=[])
    B = b''
    def ak(a, ct, tip, hedef):
        nonlocal B
        j['bufferViews'].append(dict(buffer=0, byteOffset=len(B), byteLength=a.nbytes, target=hedef)); B += a.tobytes(); B += b'\0' * (-len(B) % 4)
        x = dict(bufferView=len(j['bufferViews']) - 1, componentType=ct, count=len(a), type=tip)
        if tip == 'VEC3': x.update(min=a.min(0).tolist(), max=a.max(0).tolist())
        j['accessors'].append(x); return len(j['accessors']) - 1
    for m, y in yuzler:
        f = lambda v: np.array(v, np.float32)
        j['meshes'][0]['primitives'].append(dict(attributes=dict(POSITION=ak(f(y.P), 5126, 'VEC3', 34962), NORMAL=ak(f(y.N), 5126, 'VEC3', 34962), TEXCOORD_0=ak(f(y.U), 5126, 'VEC2', 34962), COLOR_0=ak(f(y.C), 5126, 'VEC3', 34962)), indices=ak(np.array(y.I, np.uint32), 5125, 'SCALAR', 34963), material=len(j['materials'])))
        j['materials'].append(dict(name=m))
    j['buffers'] = [dict(byteLength=len(B))]
    s = json.dumps(j).encode(); s += b' ' * (-len(s) % 4)
    open(os.path.join(cikti, ad + '.glb'), 'wb').write(struct.pack('<4sII', b'glTF', 2, 28 + len(s) + len(B)) + struct.pack('<I4s', len(s), b'JSON') + s + struct.pack('<I4s', len(B), b'BIN\0') + B)
    print(ad, {m: len(y.I) // 3 for m, y in yuzler})

if __name__ == '__main__':
    renk, alfa, kabuk, cikti = sys.argv[1:5]
    os.makedirs(cikti, exist_ok=True)
    atlas_yaz()
    yaz(cikti, 'agac_a', agac(8.5, 3.3, .24, 8, 8, .30))     # geniş taçlı
    yaz(cikti, 'agac_b', agac(10.5, 2.9, .24, 9, 8, .28))    # uzun
    yaz(cikti, 'agac_c', agac(6.2, 2.3, .16, 6, 8, .30))     # küçük süs ağacı
    yaz(cikti, 'cali_a', cali(1.1, 1.5, 46))
    yaz(cikti, 'cali_b', cali(1.5, 1.1, 52))
    yaz(cikti, 'servi', servi(.75, 4.6, 74))
