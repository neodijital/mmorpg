# Kalenin dibindeki kayaları işaretler (0.149.0). Kaleyle kayalar tek örgü olduğu için gölgelendirici
# (Kale/meshy_detay.gdshader) kayalara da taş duvar deseni döşüyordu. Kaya, duvar gibi dik ya da yer gibi düz değil, her yana
# eğimlidir: araç her köşenin çevresinde eğimli yüzlerin payına bakar ve köşe rengine yazar (1 duvar, 0 kaya).
# kale_arka.py'den SONRA, en sonda çalıştırılır. numpy ve scipy ister.
#
#   python3 kale_kaya.py <eski vadi_kale.glb> <yeni vadi_kale.glb>
import sys, json, struct
import numpy as np
from scipy.spatial import cKDTree
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components

src, dst = sys.argv[1:3]
YARICAP, TAVAN = 1.6, 9.          # m: çevre; bundan yukarısı kule ve çatı, kaya sayılmaz
d = open(src, 'rb').read(); jl = struct.unpack('<I', d[12:16])[0]
j = json.loads(d[20:20 + jl]); BIN = d[28 + jl:]
if j.get('extras', {}).get('kale_kaya'): sys.exit('zaten işlenmiş: ' + src)
CT = {5126: 'f4', 5125: 'u4', 5123: 'u2'}; NC = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3}
def view(i):
    v = j['bufferViews'][i]; o = v.get('byteOffset', 0); return BIN[o:o + v['byteLength']]
def acc(i):
    a = j['accessors'][i]; r = np.frombuffer(view(a['bufferView']), CT[a['componentType']], a['count'] * NC[a['type']])
    return r.reshape(-1, NC[a['type']]) if NC[a['type']] > 1 else r
parca = []
for n in j['nodes']:
    if 'mesh' not in n or not n.get('name', '').startswith('Kale_'): continue
    p = j['meshes'][n['mesh']]['primitives'][0]
    parca.append((p, acc(p['attributes']['POSITION']) * np.array(n.get('scale', [1, 1, 1])) + np.array(n.get('translation', [0, 0, 0])), acc(p['indices']).reshape(-1, 3).astype(int)))
T = np.concatenate([P[I] for _, P, I in parca]); nr = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]); alan = np.linalg.norm(nr, axis=1) / 2
ny = np.abs(nr[:, 1]) / (2 * alan + 1e-9)
def gecis(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)
egim = gecis(.12, .3, ny) * (1 - gecis(.78, .88, ny))
sec = T[..., 1].min(1) < TAVAN + 2; say = np.maximum(1, np.ceil(alan * 6)).astype(int) * sec     # yüzeye eşit dağılan örnekler
i = np.repeat(np.arange(len(T)), say); w = np.random.default_rng(1).dirichlet((1, 1, 1), len(i))
nok = np.einsum('ni,nij->nj', w, T[i]); ag = (alan / np.maximum(say, 1))[i]; agac = cKDTree(nok)
dus = ny[i] < .9                                                                                  # düz yerler paya girmez
eklenen, kayalar, toplam = [], [], 0
for p, P, I in parca:
    kaya = np.zeros(len(P)); al = np.where(P[:, 1] < TAVAN)[0]
    for k, q in zip(al, agac.query_ball_point(P[al], YARICAP)):
        q = np.array(q, int); hep = ag[q].sum(); q = q[dus[q]]
        if len(q) > 3 and ag[q].sum() > .3 * hep: kaya[k] = (egim[i[q]] * ag[q]).sum() / ag[q].sum()
    kayalar.append(gecis(.5, .68, kaya) * (1 - gecis(TAVAN - 2, TAVAN, P[:, 1])))
# Yere değmeyen kümeler (kemer içi, surun eğri bir yeri) kaya değildir.
K = np.concatenate(kayalar); W = np.concatenate([P for _, P, _ in parca]); s = np.where(K > .02)[0]
cift = cKDTree(W[s]).query_pairs(.9, output_type='ndarray'); no = connected_components(coo_matrix((np.ones(len(cift)), cift.T), (len(s),) * 2), False)[1]
dip = np.full(no.max() + 1, 99.); np.minimum.at(dip, no, W[s, 1]); K[s[dip[no] > 1.9]] = 0; bas = 0
for p, P, I in parca:
    kaya = K[bas:bas + len(P)]; bas += len(P); toplam += (kaya > .5).sum()
    c = np.full((len(P), 4), 255, 'u1'); c[:, 0] = np.round(255 * (1 - kaya)); eklenen.append((p, c.tobytes(), len(P)))
print('kaya köşesi', toplam, '/', sum(len(P) for _, P, _ in parca))
bv = [view(i) for i in range(len(j['bufferViews']))]
for p, b, n in eklenen:
    p['attributes']['COLOR_0'] = len(j['accessors']); j['accessors'].append(dict(bufferView=len(bv), componentType=5121, normalized=True, count=n, type='VEC4'))
    j['bufferViews'].append(dict(buffer=0, target=34962)); bv.append(b)
out = b''
for w, b in zip(j['bufferViews'], bv): w['byteOffset'] = len(out); w['byteLength'] = len(b); out += b + b'\0' * (-len(b) % 4)
j['buffers'][0]['byteLength'] = len(out); j.setdefault('extras', {})['kale_kaya'] = int(toplam)
s = json.dumps(j, separators=(',', ':')).encode(); s += b' ' * (-len(s) % 4)
open(dst, 'wb').write(struct.pack('<4sII', b'glTF', 2, 28 + len(s) + len(out)) + struct.pack('<I4s', len(s), b'JSON') + s + struct.pack('<I4s', len(out), b'BIN\0') + out)
