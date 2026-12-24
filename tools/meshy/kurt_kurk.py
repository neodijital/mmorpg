# Kurdun kürkünü yeniden boyar: python kurt_kurk.py <girdi.glb> <çıktı.glb> [<çıktı_doku.jpg>]
# Tripo kurdu bembeyaz ve buz mavisi damarlıydı; oyunda düz gri boya gibi duruyordu. Her dokselin modeldeki yeri ve yönü
# bulunur, gerçek kurdun renkleri ona göre verilir: sırt ve kuyruk ucu kömür, böğür kır, karın, yanak ve pençe açık.
# Eski dokunun tüy ayrıntısı (parlaklık farkı) korunur, göz kehribar olur. Örgü, iskelet ve öbür haritalar değişmez.
import io, json, struct, sys
import numpy as np
from PIL import Image, ImageFilter

b = open(sys.argv[1], 'rb').read()
L = struct.unpack('<I', b[12:16])[0]
j = json.loads(b[20:20 + L])
data = b[20 + L + 8:]
TIP = {5126: 'f4', 5123: 'u2', 5125: 'u4', 5121: 'u1'}
BOY = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4}


def oku(i):
    a = j['accessors'][i]
    v = j['bufferViews'][a['bufferView']]
    o = v.get('byteOffset', 0) + a.get('byteOffset', 0)
    return np.frombuffer(data, '<' + TIP[a['componentType']], a['count'] * BOY[a['type']], o).reshape(a['count'], -1).astype(np.float64)


p = j['meshes'][0]['primitives'][0]
yer, nrm, uv = (oku(p['attributes'][k]) for k in ('POSITION', 'NORMAL', 'TEXCOORD_0'))
idx = oku(p['indices']).astype(int).reshape(-1, 3)
mat = j['materials'][p['material']]['pbrMetallicRoughness']
imgNo = j['textures'][mat['baseColorTexture']['index']]['source']
v = j['bufferViews'][j['images'][imgNo]['bufferView']]
eski = Image.open(io.BytesIO(data[v.get('byteOffset', 0):v.get('byteOffset', 0) + v['byteLength']])).convert('RGB')
N = eski.width

# Doksel → yer ve normal (üçgen üçgen, barisantrik).
P = np.zeros((N, N, 3)); M = np.zeros((N, N, 3)); dolu = np.zeros((N, N), bool)
for t in idx:
    q = uv[t] * N - 0.5
    x0, y0 = np.floor(q.min(0) - 1).astype(int); x1, y1 = np.ceil(q.max(0) + 1).astype(int)
    x0, y0, x1, y1 = max(x0, 0), max(y0, 0), min(x1, N - 1), min(y1, N - 1)
    if x1 < x0 or y1 < y0: continue
    X, Y = np.meshgrid(np.arange(x0, x1 + 1), np.arange(y0, y1 + 1))
    (ax, ay), (bx, by), (cx, cy) = q
    d = (by - cy) * (ax - cx) + (cx - bx) * (ay - cy)
    if abs(d) < 1e-9: continue
    w0 = ((by - cy) * (X - cx) + (cx - bx) * (Y - cy)) / d
    w1 = ((cy - ay) * (X - cx) + (ax - cx) * (Y - cy)) / d
    w = np.stack([w0, w1, 1 - w0 - w1], -1)
    ic = w.min(-1) > -0.35                     # kenardan taşsın: dikişte eski beyaz kalmasın
    kesin = w.min(-1) > -0.01
    yaz = ic & (kesin | ~dolu[y0:y1 + 1, x0:x1 + 1])
    P[y0:y1 + 1, x0:x1 + 1][yaz] = (w @ yer[t])[yaz]
    M[y0:y1 + 1, x0:x1 + 1][yaz] = (w @ nrm[t])[yaz]
    dolu[y0:y1 + 1, x0:x1 + 1] |= ic

e = np.asarray(eski).astype(np.float64) / 255
lum = e @ [0.299, 0.587, 0.114]
yumusak = np.asarray(Image.fromarray((lum * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(10))).astype(np.float64) / 255
tuy = np.clip(lum / np.maximum(yumusak, 0.05), 0.3, 1.5)
mavi = np.clip((e[..., 2] - e[..., 0] - 0.10) / 0.15, 0, 1)      # buz mavisi damarlar
koyu = np.clip((0.42 - lum) / 0.2, 0, 1)                          # burun, ağız, kulak içi

goz = (e[..., 2] > 0.6) & (e[..., 2] - e[..., 0] > 0.35)
if '--bak' in sys.argv:
    g = np.argwhere(goz); print('boy', yer.min(0), yer.max(0)); print('burun/kulak', [P[a, b_].round(2) for a, b_ in ((285, 730), (408, 608), (353, 619), (445, 561), (372, 565), (505, 528))])


def ss(a, b_, x):
    t = np.clip((x - a) / (b_ - a), 0, 1); return t * t * (3 - 2 * t)


rs = np.random.RandomState(3); kaf = rs.rand(64, 64, 64)


def gur(q):
    i = np.floor(q).astype(int); f = q - i; f = f * f * (3 - 2 * f); r = 0
    for a in (0, 1):
        for c in (0, 1):
            for d in (0, 1):
                r = r + kaf[(i[..., 0] + a) % 64, (i[..., 1] + c) % 64, (i[..., 2] + d) % 64] * \
                    np.abs(1 - a - f[..., 0]) * np.abs(1 - c - f[..., 1]) * np.abs(1 - d - f[..., 2])
    return r


x, y, z = P[..., 0], P[..., 1], P[..., 2]
BAS = 1.0 if yer[yer[:, 1] > 1.2][:, 2].mean() > 0 else -1.0       # başın baktığı yön (z)
z = z * BAS
ny = M[..., 1] / np.maximum(np.linalg.norm(M, axis=-1), 1e-6)
# Tüy tutamları: gövde boyunca uzun, enine ince.
tutam = gur(P * [34, 26, 9]) * 0.55 + gur(P * [80, 60, 22] + 7) * 0.45
iri = gur(P * [7, 7, 5] + 3)
C = lambda *c: np.array(c) / 255.0
komur, kir, sari, acik, bacak = C(58, 54, 52), C(134, 128, 120), C(150, 132, 108), C(206, 199, 187), C(158, 146, 129)
yk = y + (iri - 0.5) * 0.16 + (tutam - 0.5) * 0.14
sirt = ss(0.68, 0.96, yk + ny * 0.14)
renk = np.ones((N, N, 1)) * kir
renk = renk + (sari - renk) * (ss(0.35, 0.75, iri) * 0.45)[..., None]
renk = renk + (acik - renk) * (ss(0.70, 0.46, yk + ny * 0.20) * 0.85)[..., None]
renk = renk + (bacak - renk) * (ss(0.42, 0.26, y) * 0.75)[..., None]
renk = renk + (acik - renk) * (ss(0.12, 0.04, y) * 0.6)[..., None]
bas = ss(0.42, 0.52, z)
renk = renk + (komur - renk) * (sirt * 0.88 * (1 - bas * 0.45))[..., None]
kuyruk = ss(-0.45, -0.62, z)
renk = renk + (kir - renk) * (kuyruk * 0.6)[..., None]
renk = renk + (komur - renk) * (ss(-0.70, -0.80, z) * 0.9)[..., None]
yanak = bas * ss(1.02, 0.90, yk) * ss(0.03, 0.08, np.abs(x))
renk = renk + (acik - renk) * (yanak * 0.85)[..., None]
renk = renk * (0.72 + 0.56 * tutam)[..., None]
renk = renk * (np.clip(1 + (tuy - 1) * 1.8, 0.45, 1.35) * (1 - mavi) + mavi)[..., None]
renk = renk + (e * [1, 0.96, 0.92] - renk) * koyu[..., None]
gz = np.asarray(Image.fromarray((goz * 255).astype(np.uint8)).filter(ImageFilter.MaxFilter(3))) > 0
gz &= (z > 0.45) & (np.abs(x) < 0.16) & (y > 0.9) & (np.abs(lum - yumusak) > 0.05)
renk[gz] = (lum[gz, None] * 1.15) * C(236, 168, 52)
yeni = Image.fromarray((np.clip(np.where(dolu[..., None], renk, kir), 0, 1) * 255).astype(np.uint8))

o = io.BytesIO(); yeni.save(o, 'JPEG', quality=88)
if len(sys.argv) > 3 and not sys.argv[3].startswith('--'): open(sys.argv[3], 'wb').write(o.getvalue())
out = bytearray()
hedef = j['images'][imgNo]['bufferView']
for i, w in enumerate(j['bufferViews']):
    c = o.getvalue() if i == hedef else data[w.get('byteOffset', 0):w.get('byteOffset', 0) + w['byteLength']]
    while len(out) % 4: out.append(0)
    w['byteOffset'] = len(out); w['byteLength'] = len(c); out += c
while len(out) % 4: out.append(0)
j['buffers'][0]['byteLength'] = len(out)
js = json.dumps(j, separators=(',', ':')).encode()
while len(js) % 4: js += b' '
open(sys.argv[2], 'wb').write(struct.pack('<III', 0x46546C67, 2, 28 + len(js) + len(out)) + struct.pack('<II', len(js), 0x4E4F534A) + js
                             + struct.pack('<II', len(out), 0x004E4942) + bytes(out))
