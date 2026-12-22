# Kalenin delik ve yırtık yerlerinden görünen arka yüzleri kapatır (0.149.0). Kale tek yüz çizildiği için (cull_back) kırık
# kulelerin ve ince duvarların arkasından gökyüzü görünüyordu; bütün kaleyi iki yüzlü çizmek telefonda pahalı. Araç,
# yürünen yerlerden (vadi.ada) her yöne ışın atar ve yalnız arkasından görülen üçgenlerin ters yüzlü kopyasını ekler.
# kale_kenar.py'den SONRA, kale_kaya.py'den ÖNCE çalıştırılır. numpy ve embreex ister.
#
#   python3 kale_arka.py <eski vadi_kale.glb> <vadi.ada> <yeni vadi_kale.glb>
import sys, json, struct
import numpy as np
from embreex import rtcore_scene as rs
from embreex.mesh_construction import TriangleMesh

src, adaf, dst = sys.argv[1:4]
d = open(src, 'rb').read(); jl = struct.unpack('<I', d[12:16])[0]
j = json.loads(d[20:20 + jl]); BIN = d[28 + jl:]
if j.get('extras', {}).get('kale_arka'): sys.exit('zaten işlenmiş: ' + src)
CT = {5126: 'f4', 5125: 'u4', 5123: 'u2'}; NC = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3}
def view(i):
    v = j['bufferViews'][i]; o = v.get('byteOffset', 0); return BIN[o:o + v['byteLength']]
def acc(i):
    a = j['accessors'][i]; r = np.frombuffer(view(a['bufferView']), CT[a['componentType']], a['count'] * NC[a['type']])
    return r.reshape(-1, NC[a['type']]) if NC[a['type']] > 1 else r
parca = []
for n in j['nodes']:
    if 'mesh' not in n or not n.get('name', '').startswith('Kale_'): continue
    p = j['meshes'][n['mesh']]['primitives'][0]; P = acc(p['attributes']['POSITION'])
    parca.append(dict(p=p, P=P, W=P * np.array(n.get('scale', [1, 1, 1])) + np.array(n.get('translation', [0, 0, 0])),
                      N=acc(p['attributes']['NORMAL']), U=acc(p['attributes']['TEXCOORD_0']), I=acc(p['indices']).reshape(-1, 3).astype(int)))
T = np.concatenate([q['W'][q['I']] for q in parca]); nr = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0])

a = open(adaf, 'rb').read(); n = struct.unpack('<I', a[4:8])[0]; v = n + 1
Y = np.frombuffer(a, '<u2', v * v, 12).reshape(v, v) / 50 - 200; kapali = np.frombuffer(a, 'u1', n * n, 12 + v * v * 2).reshape(n, n)
x0, z0 = np.floor(T[..., [0, 2]].min((0, 1)) / 2).astype(int); x1, z1 = np.ceil(T[..., [0, 2]].max((0, 1)) / 2).astype(int)
jj, ii = np.nonzero(kapali[z0:z1, x0:x1] == 0); jj += z0; ii += x0
sahne = rs.EmbreeScene(); TriangleMesh(sahne, T.astype('f4'))
rng = np.random.default_rng(1); gor = np.zeros(len(T), int); m = 4000; isin = arka = 0
for y, x in zip(jj, ii):
    p = np.array([x * 2 + 1, Y[y, x] + rng.uniform(1.6, 6), y * 2 + 1])   # kameranın durabileceği yükseklikler
    u = rng.normal(size=(m, 3)); u[:, 1] = np.abs(u[:, 1]) * .6 - .15; u /= np.linalg.norm(u, axis=1)[:, None]
    r = sahne.run(np.tile(p, (m, 1)).astype('f4'), u.astype('f4')); ok = r >= 0; b = ok.copy(); b[ok] = (nr[r[ok]] * u[ok]).sum(1) > 0
    b[ok] &= T[r[ok], :, 1].max(1) > .1                                    # kalenin yer altındaki tabanı görünmez
    if b.mean() > .25: continue                                            # nokta bir yapının içinde
    isin += ok.sum(); arka += b.sum(); np.add.at(gor, r[b], 1)
sec = gor > 0; print('ışın', isin, 'arka yüze çarpan', arka, 'ters kopyası eklenen üçgen', sec.sum(), '/', len(T))

yeni = {}; bas = 0
for q in parca:
    E = q['I'][sec[bas:bas + len(q['I'])]][:, ::-1]; bas += len(q['I']); kul, K = np.unique(E, return_inverse=True); b = len(q['P'])
    at = q['p']['attributes']
    for i, w, ct in ((at['POSITION'], np.concatenate([q['P'], q['P'][kul]]), 'f4'), (at['NORMAL'], np.concatenate([q['N'], -q['N'][kul]]), 'f4'),
                     (at['TEXCOORD_0'], np.concatenate([q['U'], q['U'][kul]]), 'f4'), (q['p']['indices'], np.concatenate([q['I'].ravel(), K.ravel() + b]), 'u4')):
        c = j['accessors'][i]; w = w.astype(ct); c['count'] = len(w)
        if ct == 'u4': c['componentType'] = 5125
        yeni[c['bufferView']] = w.tobytes()
out = b''
for i, w in enumerate(j['bufferViews']):
    b = yeni.get(i, view(i)); w['byteOffset'] = len(out); w['byteLength'] = len(b); out += b + b'\0' * (-len(b) % 4)
j['buffers'][0]['byteLength'] = len(out); j.setdefault('extras', {})['kale_arka'] = int(sec.sum())
s = json.dumps(j, separators=(',', ':')).encode(); s += b' ' * (-len(s) % 4)
open(dst, 'wb').write(struct.pack('<4sII', b'glTF', 2, 28 + len(s) + len(out)) + struct.pack('<I4s', len(s), b'JSON') + s + struct.pack('<I4s', len(out), b'BIN\0') + out)
