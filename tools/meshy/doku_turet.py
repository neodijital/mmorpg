# Yalnız renk dokusu olan (Tripo'nun PBR'sız dışa aktardığı) modele kabartma, metal ve pürüzlülük haritaları türetir;
# kredi harcamaz. Çıktı klasörü doku_ayrinti.py'ye verilir.
#   - Metal: renksiz (gri/gümüş) ve koyu olmayan yerler; --metal=0 ise hiç metal yok (kumaş/deri giysi).
#     --altin: sıcak sarı tonlar da metal sayılır.
#   - Kabartma: renk dokusundaki ince ayrıntı (oyma, perçin, plaka kenarı) yükseklik sayılır. --normal=<png> verilirse
#     (normal_pisir.py) o kullanılır, dokudaki ayrıntı üstüne eklenir.
#   - Renk: metalde dokuya boyanmış parlama ve gölge yumuşatılır (parlamayı artık oyundaki ışık yapar); yoksa zırh
#     güneşte bembeyaz yanar, gölgede kapkara kalır.
#   - --model=<oyun.glb>: UV adacıklarının kenarları bulunur, orada kabartma türetilmez (yoksa dikişlerde çizgi çıkar).
# python doku_turet.py <renk.jpg> <cikti_klasoru> [--metal=1] [--altin] [--normal=x.png] [--model=x.glb] [--kabartma=1.0] [--duzle=0.6] [--ton=0.5]
import json, os, struct, sys
import numpy as np
from PIL import Image, ImageDraw
args = [a for a in sys.argv[1:] if not a.startswith('--')]
opt = dict((a[2:] + '=1').split('=')[:2] for a in sys.argv[1:] if a.startswith('--'))
SRC, OUT = args[:2]
METAL, KAB = float(opt.get('metal', 1)), float(opt.get('kabartma', 1))
DUZLE, TON = float(opt.get('duzle', 0.6)), float(opt.get('ton', 0.5))
os.makedirs(OUT, exist_ok=True)
im = Image.open(SRC).convert('RGB')
W, H = im.size
c = np.asarray(im, np.float32) / 255
L = c @ np.array([0.299, 0.587, 0.114], np.float32)

def bulanik(a, r):   # r piksel yarıçaplı yumuşatma (küçült + büyüt)
    f = Image.fromarray(a.astype(np.float32), 'F')
    return np.asarray(f.resize((max(1, W // r), max(1, H // r)), Image.BOX).resize((W, H), Image.BICUBIC), np.float32)
def gecis(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)

mx, mn = c.max(2), c.min(2)
doy = (mx - mn) / np.maximum(mx, 0.02)
notr = 1 - gecis(0.22, 0.42, doy)
if 'altin' in opt: notr = np.maximum(notr, ((c[..., 0] > c[..., 1]) & (c[..., 1] > c[..., 2] * 1.15)) * gecis(0.3, 0.45, mx))
genis = bulanik(L, 24)
metal = METAL * bulanik(notr * gecis(0.10, 0.24, 0.5 * L + 0.5 * genis), 3).clip(0, 1)

k = (np.maximum(genis, 0.05) / TON) ** (-DUZLE)          # geniş parlama/gölgeyi ortak tona çek, ince ayrıntı kalsın
k = 1 + (k - 1) * metal
renk = c * k[..., None]
renk = np.where(renk > 0.75, 0.75 + (renk - 0.75) * 0.4, renk)
Image.fromarray((renk.clip(0, 1) * 255).astype(np.uint8)).save(f'{OUT}/d_basecolor.png')

h = 0.7 * (bulanik(L, 2) - bulanik(L, 12)) + 0.2 * (bulanik(L, 5) - bulanik(L, 32))
g = 14.0 * KAB * W / 2048
dx = -np.gradient(h, axis=1) * g; dy = np.gradient(h, axis=0) * g    # glTF normali: +Y dokuda yukarı
if 'model' in opt:
    d = open(opt['model'], 'rb').read(); m = struct.unpack('<I', d[12:16])[0]; J = json.loads(d[20:20 + m])
    def oku(i):
        a = J['accessors'][i]; v = J['bufferViews'][a['bufferView']]
        o = 28 + m + v.get('byteOffset', 0) + a.get('byteOffset', 0)
        t = {5121: np.uint8, 5123: np.uint16, 5125: np.uint32, 5126: np.float32}[a['componentType']]
        b = {'SCALAR': 1, 'VEC2': 2}[a['type']]
        assert v.get('byteStride', 0) in (0, b * np.dtype(t).itemsize)
        return np.frombuffer(d, t, a['count'] * b, o).reshape(-1, b)
    pr = max((q for x in J['meshes'] for q in x['primitives']), key=lambda q: J['accessors'][q['indices']]['count'])
    uv = oku(pr['attributes']['TEXCOORD_0']) * (W, H)
    # aynı UV'deki köşeler (yalnız normali ayrık olanlar) tek sayılır; tek üçgende geçen kenar adacık kenarıdır
    _, tek = np.unique(np.round(uv, 2), axis=0, return_inverse=True)
    t3 = oku(pr['indices']).reshape(-1, 3)
    ke = np.concatenate((t3[:, [0, 1]], t3[:, [1, 2]], t3[:, [2, 0]]))
    _, ilk, say = np.unique(np.sort(tek.reshape(-1)[ke], axis=1), axis=0, return_index=True, return_counts=True)
    mk = Image.new('L', (W, H), 0); dr = ImageDraw.Draw(mk); kal = max(3, W * 14 // 2048)
    for i, j in ke[ilk[say == 1]]: dr.line((*uv[i], *uv[j]), fill=255, width=kal)
    sus = 1 - bulanik(np.asarray(mk, np.float32) / 255, 4).clip(0, 1)
    dx, dy = dx * sus, dy * sus
    print('DIKIS', int((say == 1).sum()))
if 'normal' in opt:
    n = np.asarray(Image.open(opt['normal']).convert('RGB').resize((W, H), Image.LANCZOS), np.float32) / 127.5 - 1
    nx, ny, nz = n[..., 0] + dx, n[..., 1] + dy, np.maximum(n[..., 2], 0.1)
else: nx, ny, nz = dx, dy, np.ones_like(dx)
u = np.sqrt(nx * nx + ny * ny + nz * nz)
Image.fromarray(((np.dstack((nx / u, ny / u, nz / u)) * 0.5 + 0.5) * 255).clip(0, 255).astype(np.uint8)).save(f'{OUT}/d_normal.png')

ince = L - bulanik(L, 12)
pur = metal * (0.42 - 0.5 * ince) + (1 - metal) * (0.85 - 0.6 * ince)
Image.fromarray((pur.clip(0.25, 1) * 255).astype(np.uint8)).save(f'{OUT}/d_roughness.png')
Image.fromarray((metal.clip(0, 1) * 255).astype(np.uint8)).save(f'{OUT}/d_metallic.png')
print('TURETILDI', OUT, 'metal orani %.2f' % metal.mean())
