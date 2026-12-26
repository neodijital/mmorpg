# Zırh modelinin ensesinde kalan eski gümüş saçı, karakterin yeni saç rengine boyar (kredi harcamaz).
#   Elf zırhları gümüş saçlı karakterle üretildi; yuz_yap.py saç rengini değiştirince ensede iki renk saç görünür.
#
# python zirh_sac_boya.py <zirh_X_buyucu_elf.glb> [--alt=1.3] [--ust=1.75] [--sari=0.2] [--on=0.05] [--yan=0.18]
#   Renk yuz/ayarlar.json'daki sac_rengi'dir. Dosyanın üstüne yazar: ikinci kez çalıştırma (git'teki özgününden başla).
#   --alt/--ust: saçın bulunduğu yükseklik (m), --sari: en çok sarılık (saç gridir), --on: bundan öndeki, --yan: ortadan bu kadar uzak üçgenlere dokunmaz.
#   Sonra --headless --import ile Godot'a aktar, --yuzler --zirh=<set> ile arkadan bak.
import io, json, os, struct, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import sparse

yol = sys.argv[1]
opt = dict(a[2:].split('=') for a in sys.argv[2:])
alt, ust, sari_, on, yan = (float(opt.get(k, v)) for k, v in (('alt', 1.3), ('ust', 1.75), ('sari', 0.2), ('on', 0.05), ('yan', 0.18)))
kim = '_'.join(os.path.basename(yol)[:-4].split('_')[-2:])
sac = json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'yuz', 'ayarlar.json')))[kim]['sac_rengi']

D = open(yol, 'rb').read()
n = struct.unpack('<I', D[12:16])[0]
J, B = json.loads(D[20:20 + n]), D[28 + n:]
def veri(i):
    a = J['accessors'][i]; b = J['bufferViews'][a['bufferView']]
    e = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4}[a['type']]
    return np.frombuffer(B, {5121: 'u1', 5123: '<u2', 5125: '<u4', 5126: '<f4'}[a['componentType']], a['count'] * e, b.get('byteOffset', 0) + a.get('byteOffset', 0)).reshape(-1, e)
p = J['meshes'][0]['primitives'][0]
P, uv, I = veri(p['attributes']['POSITION']), veri(p['attributes']['TEXCOORD_0']), veri(p['indices']).reshape(-1, 3).astype(int)
gno = J['textures'][J['materials'][p['material']]['pbrMetallicRoughness']['baseColorTexture']['index']]['source']
bv = J['images'][gno]['bufferView']; b = J['bufferViews'][bv]
im = Image.open(io.BytesIO(B[b.get('byteOffset', 0):][:b['byteLength']])).convert('RGB')
R = np.asarray(im).astype(np.float32) / 255; h, w = R.shape[:2]

o = uv[I].mean(1)
c = R[(o[:, 1] % 1 * h).astype(int).clip(0, h - 1), (o[:, 0] % 1 * w).astype(int).clip(0, w - 1)]
m = P[I].mean(1)
gri = ((c[:, 0] - c[:, 2]) / np.maximum(c[:, 0], .02) < sari_) & (c.max(1) > 0.3) & (c[:, 2] < c[:, 0] * 1.05)
aday = gri & (m[:, 1] > alt) & (m[:, 1] < ust) & (m[:, 2] < on) & (abs(m[:, 0]) < yan)
# En büyük bağlı gri bölgeler: zırhın parlak pulları tek tek kalır, saç bütündür
_, tek = np.unique(np.round(P, 4), axis=0, return_inverse=True)
s = np.flatnonzero(aday)
M = sparse.csr_matrix((np.ones(3 * len(s)), (np.repeat(np.arange(len(s)), 3), tek.ravel()[I[s]].ravel())), shape=(len(s), len(P)))
et = sparse.csgraph.connected_components(M @ M.T >= 2)[1]
say = np.bincount(et)
sec = s[say[et] >= 12]
print(os.path.basename(yol), 'boyanan üçgen', len(sec), 'bölgeler', sorted(say)[::-1][:6], 'yer', m[sec].min(0).round(2), m[sec].max(0).round(2))
mk = Image.new('L', (w, h)); d = ImageDraw.Draw(mk)
for q in uv[I[sec]]: d.polygon([tuple(x) for x in q * [w, h]], fill=255, outline=255)
mk = np.asarray(mk.filter(ImageFilter.MaxFilter(3))).astype(np.float32)[..., None] / 255
L = R @ np.array([.3, .59, .11], np.float32)
ton = np.clip(L / np.median(L[mk[..., 0] > 0]), 0.25, 1.9)[..., None]
R = R * (1 - mk) + np.clip(np.array(sac, np.float32) * ton, 0, 1) * mk
q = io.BytesIO(); Image.fromarray((R * 255 + .5).astype(np.uint8)).save(q, 'JPEG', quality=92, subsampling=0)

# Yeni görseli yerine koy: arkasındaki parçalar kayar
eski, yeni = b['byteLength'], q.getvalue()
yer = b.get('byteOffset', 0); dolgu = lambda k: -k % 4
son = min([x.get('byteOffset', 0) for x in J['bufferViews'] if x.get('byteOffset', 0) > yer] or [len(B)])
veri_ = yeni + b'\0' * dolgu(len(yeni)); fark = len(veri_) - (son - yer)
B = B[:yer] + veri_ + B[son:]
for x in J['bufferViews']:
    if x.get('byteOffset', 0) > yer: x['byteOffset'] += fark
b['byteLength'] = len(yeni); J['buffers'][0]['byteLength'] = len(B)
js = json.dumps(J, separators=(',', ':'), ensure_ascii=False).encode(); js += b' ' * dolgu(len(js)); B += b'\0' * dolgu(len(B))
open(yol, 'wb').write(struct.pack('<4sII', b'glTF', 2, 28 + len(js) + len(B)) + struct.pack('<I4s', len(js), b'JSON') + js + struct.pack('<I4s', len(B), b'BIN\0') + B)
