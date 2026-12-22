# Hazır kalenin (Harita/<ad>_kale.glb) kendi ağaç ve çalılarını siler: Meshy bunları ince, delik, düz renkli kabuk olarak
# üretmişti (Yavuz, 22.12.2026: "hiç düzelmiyor, gerekirse kaldır, başka ağaç yap"). Yerlerine konacak yeni ağaçların
# listesini de yazar (Harita/<ad>_agac.json: [x, y, z, tür, ölçek, yön derece]; SehirAgaclari.cs okur, modeller tools/meshy/agac_uret.py).
#
#   python3 kale_agac.py <eski vadi_kale.glb> <yeni vadi_kale.glb> <vadi_agac.json>
#
# DAIRE elle, kalenin tepeden çizimine bakılarak çıkarıldı: (x, z, yarıçap, tür). Dairenin içinde, yerden yüksek ve
# duvar olmayan üçgenler silinir; gövdenin yerde bıraktığı delik düz çimenle kapanır. Kale yeniden üretilirse (kale_kur.py)
# daireler yeniden çıkarılmalı; bu araç kale_yaprak.py'den SONRA, en sonda çalıştırılır.
import sys, json, struct, io
import numpy as np
from collections import defaultdict
from PIL import Image
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components

A, C, B, S, X = 'agac', 'cali', 'kucuk', 'servi', None   # X: silinir, yerine bir şey konmaz (aynı ağacın kalan parçası, bina dibi)
DAIRE = [
 (464,404.5,5.4,A),(467.2,407.5,2.6,X),(456.7,420,3.4,A),(457.5,426.3,2.6,X),(457.3,431.3,3.1,A),(456.8,436.5,3.6,A),(452.3,443.5,4.3,A),
 (460.2,444.5,3.8,A),(469,438.7,2.6,B),(473.5,438.5,3.1,B),(472.8,441.5,2.2,C),(477.6,442.3,3.6,A),(490.9,442.7,2.8,B),(500.2,421.5,3.8,A),
 (499.5,425.5,1.2,C),(450,452.3,2.8,A),(450.9,455.6,2.9,X),(450,459,2.7,B),(451.8,463.6,2.9,B),(453,469.2,3.5,A),(466.3,396,1.1,C),
 (456.7,413.4,1.3,C),(493.8,454,1.2,C),(494,455.8,1.1,C),(460.2,473.2,2.3,C),
 (455.4,477.8,3.7,A),(457.5,481.3,2.6,X),(462.2,478.4,2.2,B),(465,482.2,2.9,A),(472.8,479.1,2.6,B),(473.3,484.3,2.8,B),(460.6,487.8,2.7,A),
 (465.8,488.8,2.8,A),(474.6,489.7,1.4,C),(474.6,493.6,1.6,C),(478.7,480,2.1,C),(482.7,482,1.8,C),(489.2,483,4,B),(490.9,488.2,1.6,C),
 (495.2,483.8,1.2,C),(484.6,492.5,1.2,C),(511.7,471.3,2,C),(513.1,473.7,2.1,B),
 (482,502.3,1.7,C),(481.6,507.4,1.7,C),(495.7,507.5,3.9,B),(496.5,510.5,2.8,C),(501.3,509.3,3,A),(503.6,504.1,4.4,A),(508.8,506.6,2.9,B),
 (509.4,511.8,3.4,A),(486.9,522.5,2.8,B),(490.7,521,3.1,A),(495,524.8,3,A),(512.2,534.5,4.3,A),(509,538.2,1.9,C),(499.9,529.1,1.4,C),
 (502,529.4,1,C),(504,530.4,1.1,C),
 (552.7,364.7,2.2,B),(554,368.2,1.8,C),(549.3,370.2,1.3,C),(548,371.2,1.3,X),(551,374.3,1.1,C),(549,375.4,.9,X),(555.6,393.3,2.9,B),
 (553.2,389.6,1.2,X),(554.1,399.2,1.7,C),(545.8,400.5,3.7,A),(546.8,405.5,3.3,A),(574,402.3,2.9,B),(572,406.2,2.8,A),(621.7,434.8,4.3,A),
 (577.1,395.7,1,C),(581,393,1.5,C),(585.2,392.8,1.4,C),(600.2,436,1.1,C),(545.5,549,4.1,A),(540.7,548.3,2.2,X),(567.6,554,2.7,A),
 # Yanlış boyanmış (mavi, gri) ağaçlar ve serviler; saray setlerinin üstünde oldukları için yer yüksekliği elle.
 (561,367.5,1.8,B,.8),(588.6,380.7,2.3,B,.8),(493.3,418,2.6,B,.3),(583.2,401.2,.9,S,1.4),(579.8,398.7,.8,S,.75),(586.8,396.2,.8,S,.9),
 (601.6,432.7,.8,S,.6),(603.2,421.6,.9,S,1.5),(587,387.2,1,S,1.3),(585.3,378.9,1,S,1.3),(572.6,412.6,.8,S,.9),(572.8,418.8,.9,S,.7),
 (561,369.7,.9,S,1.8),(577.6,407,.9,S,1.4),(576.7,423.8,1.2,C,1.1),(581.3,373.7,.9,S,1.6),(603.7,417.6,.8,S,1.7),(551.2,371.7,.7,X,.85),
]
DAIRE, YER = [q[:4] for q in DAIRE], [q[4] if len(q) > 4 else None for q in DAIRE]
# Dairelere değen alçak duvarlar (anıtın rampası): bu çizgilere yakın üçgenler kalır. (x1, z1, x2, z2, yarım kalınlık)
DUVAR = [(475.7,473,479.2,493,1.6),(479.2,493,497.8,479,1.7)]

src, dst, liste = sys.argv[1:4]
d = open(src, 'rb').read()
jl = struct.unpack('<I', d[12:16])[0]
j = json.loads(d[20:20 + jl]); BIN = d[28 + jl:]
if j.get('extras', {}).get('kale_agac'): sys.exit('zaten işlenmiş: ' + src)
CT = {5126: 'f4', 5125: 'u4', 5123: 'u2'}; NC = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4}
def view(i):
    v = j['bufferViews'][i]; o = v.get('byteOffset', 0); return BIN[o:o + v['byteLength']]
def acc(i):
    a = j['accessors'][i]; r = np.frombuffer(view(a['bufferView']), CT[a['componentType']], a['count'] * NC[a['type']])
    return r.reshape(-1, NC[a['type']]) if NC[a['type']] > 1 else r

parca = []
im = None
for n in j['nodes']:
    if not n.get('name', '').startswith('Kale_'): continue
    p, = j['meshes'][n['mesh']]['primitives']
    s = np.array(n.get('scale', [1, 1, 1])); t = np.array(n.get('translation', [0, 0, 0]))
    P = acc(p['attributes']['POSITION']); parca.append(dict(p=p, s=s, t=t, P=P, W=P * s + t, N=acc(p['attributes']['NORMAL']), U=acc(p['attributes']['TEXCOORD_0']), I=acc(p['indices']).reshape(-1, 3).astype(int)))
    if im is None:
        ti = j['textures'][j['materials'][p['material']]['pbrMetallicRoughness']['baseColorTexture']['index']]['source']
        im = np.asarray(Image.open(io.BytesIO(view(j['images'][ti]['bufferView']))).convert('RGB'), np.float32) / 255
# Bütün kale birlikte (parça sınırındaki ağaçlar bölünmüş): köşeler 1 cm'de birleşir.
T = np.concatenate([q['W'][q['I']] for q in parca]); sahip = np.concatenate([np.full(len(q['I']), k) for k, q in enumerate(parca)])
Uv = np.concatenate([q['U'][q['I']] for q in parca])
anahtar = np.round(T.reshape(-1, 3) / .01).astype(np.int64); _, ilk, V = np.unique(anahtar, axis=0, return_index=True, return_inverse=True)
V = V.reshape(-1, 3); K = T.reshape(-1, 3)[ilk]
mer = T.mean(1); ust = T[..., 1].max(1); alt = T[..., 1].min(1)
nr = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]); ny = nr[:, 1] / (np.linalg.norm(nr, axis=1) + 1e-9)

korunan = np.zeros(len(T), bool)
for x1, z1, x2, z2, w in DUVAR:
    a = np.array([x1, z1]); b = np.array([x2, z2]) - a; q = T[..., [0, 2]] - a
    f = np.clip(q @ b / (b @ b), 0, 1); korunan |= (np.linalg.norm(q - f[..., None] * b, axis=2) < w).all(1)

_u = Uv.mean(1); _c = im[(_u[:, 1] % 1 * im.shape[0]).astype(int) % im.shape[0], (_u[:, 0] % 1 * im.shape[1]).astype(int) % im.shape[1]]
yaprak = (_c[:, 1] - _c[:, 2] > .06) & (_c[:, 1] - _c[:, 0] > -.025)   # kale_yaprak.py ile aynı ölçü
sil = np.zeros(len(T), bool); yer = []
for (x, z, r, tur), elle in zip(DAIRE, YER):
    uz = np.hypot(T[..., 0] - x, T[..., 2] - z)
    yakin = uz.min(1) < r + 1.5
    zemin = yakin & (ny > .8) & (ust - alt < .6)
    # yerin yüksekliği: çevredeki yukarı bakan en alçak yüzlerin ortancası
    ys = mer[zemin, 1]; g = np.median(ys[ys < np.percentile(ys, 30) + .3]) if len(ys) else 0.0
    if g > 1.2: g = .25                                # alçak dal yer sanılmış: şehir zemini 0-1 m
    if elle is not None: g = elle
    s = (uz.max(1) < r + .35) & (ust > g + .3) & ~korunan
    # yere yapışık, geniş ve düz üçgen çimen zemindir
    s &= ~((ny > .85) & (ust < g + .45) & (alt > g - .3))
    # dairenin kenarına taşan, yaprak renkli yüksek parçalar
    s |= (uz.min(1) < r) & (uz.max(1) < r + 2) & yaprak & (alt > g + .8) & ~korunan
    sil |= s; yer.append(g)
    if '-v' in sys.argv:
        i = np.where((np.hypot(mer[:, 0] - x, mer[:, 2] - z) < r) & ~sil & ~korunan & (ust > g + .5))[0]
        print(x, z, r, tur, 'yer %.2f' % g, 'silinen', s.sum(), 'kalan yüksek', len(i), np.round(ust[i].max(), 1) if len(i) else '')
# Ağaçtan kopup havada kalan kırıntılar: dairelerin içinde, ana gövdeye bağlı olmayan küçük parçalar.
kal = np.where(~sil)[0]; t = V[kal]
par = connected_components(coo_matrix((np.ones(2 * len(t)), (np.r_[t[:, 0], t[:, 1]], np.r_[t[:, 1], t[:, 2]])), (len(K), len(K))), False)[1][t[:, 0]]
say = np.bincount(par)
ic = np.zeros(len(kal), bool)
for x, z, r, _ in DAIRE: ic |= np.hypot(mer[kal, 0] - x, mer[kal, 2] - z) < r + 1
sil[kal[(say[par] < 40) & ic]] = True
print('silinen üçgen', sil.sum(), '/', len(T))

# Çalı eteklerinden kalan tümsekler yere indirilir (köşeler ortak: aralık açılmaz); duvara değen köşeye dokunulmaz.
sabit = np.zeros(len(K), bool); sabit[V[korunan].ravel()] = True
for i in np.where(~sil)[0]:
    if ust[i] - alt[i] > 1.3: sabit[V[i]] = True
indi = K[:, 1].copy()
for (x, z, r, tur), g in zip(DAIRE, yer):
    m = ~sabit & (np.hypot(K[:, 0] - x, K[:, 2] - z) < r + .4) & (K[:, 1] > g + .06) & (K[:, 1] < g + 1.3)
    indi[m] = np.minimum(indi[m], g + .06)
print('yere inen köşe', (indi < K[:, 1] - 1e-6).sum())
# Yere inen ve silinen parçaya değen yer köşelerinin normali eski gövdeye bakıyordu (koyu kenar): yukarı çevrilir.
duz = indi < K[:, 1] - 1e-6
degen = np.zeros(len(K), bool); degen[V[sil].ravel()] = True
yakin_yer = np.zeros(len(K), bool)
for (x, z, r, tur), g in zip(DAIRE, yer): yakin_yer |= (np.hypot(K[:, 0] - x, K[:, 2] - z) < r + 1) & (np.abs(indi - g) < .5)
duz |= degen & yakin_yer & ~sabit
K[:, 1] = indi
# Gövde delikleri: silinenlerle kalanların paylaştığı kenarlar, yere yakın olanları; bağlı bileşen başına yelpaze.
kenar = defaultdict(lambda: [0, 0])
for i in np.where(sil | np.isin(V, V[sil]).any(1))[0]:
    for a, b in ((0, 1), (1, 2), (2, 0)): kenar[tuple(sorted((V[i, a], V[i, b])))][int(sil[i])] += 1
sinir = defaultdict(set)
for (a, b), (kal, si) in kenar.items():
    if kal and si and a != b: sinir[a].add(b); sinir[b].add(a)
cim = None
for i in np.where((ny > .9) & (T[..., 1].max(1) < .3))[0]:   # yamaya düz bir çimen rengi
    u = Uv[i].mean(0); c = im[int(u[1] % 1 * im.shape[0]) % im.shape[0], int(u[0] % 1 * im.shape[1]) % im.shape[1]]
    if .30 < c[1] < .42 and c[1] - c[2] > .10 and c[1] > c[0]: cim = u; break
assert cim is not None
gor, yama, govde = set(), [], []
for a0 in list(sinir):
    if a0 in gor: continue
    yig, b = [a0], []
    while yig:
        q = yig.pop()
        if q in gor: continue
        gor.add(q); b.append(q); yig += sinir[q]
    p = K[b]; k = min(range(len(DAIRE)), key=lambda k: np.hypot(DAIRE[k][0] - p[:, 0].mean(), DAIRE[k][1] - p[:, 2].mean()) / DAIRE[k][2])
    if len(b) < 3 or p[:, 1].min() > yer[k] + 1.2: continue
    p = p[p[:, 1] < yer[k] + (.6 if np.ptp(p[:, [0, 2]], axis=0).max() > 2.5 else 1.2)]   # büyük delikte alçak dallar değil yer
    if len(p) < 3: continue
    o = p.mean(0); o[1] = min(np.median(p[:, 1]), yer[k] + .1); govde.append((k, o, len(b)))
    p = p[np.argsort(np.arctan2(p[:, 2] - o[2], p[:, 0] - o[0]))]
    if np.ptp(p[:, [0, 2]], axis=0).max() < 2.5: p = p + (p - o) * [.08, 0, .08]   # kenardan biraz taşar: ince aralık kalmaz
    for m in range(len(p)): yama.append((o, p[(m + 1) % len(p)], p[m]))
    if np.ptp(p[:, [0, 2]], axis=0).max() >= 2.5:   # büyük yamanın çevresine toprağa inen etek: levha gibi durmasın
        e = o + (p - o) * [1.35, 0, 1.35]; e[:, 1] = p[:, 1] - .45
        for m in range(len(p)): q = (m + 1) % len(p); yama += [(p[m], p[q], e[m]), (p[q], e[q], e[m])]
print('kapanan delik', len(govde), 'yama üçgeni', len(yama))

yeni = {}
yama = np.array(yama); fn = np.cross(yama[:, 1] - yama[:, 0], yama[:, 2] - yama[:, 0]); ters = fn[:, 1] < 0; yama[ters] = yama[ters][:, ::-1]
bas = 0
for k, q in enumerate(parca):
    P = q['P'].copy(); P[q['I'].ravel(), 1] = (indi[V[bas:bas + len(q['I'])].ravel()] - q['t'][1]) / q['s'][1]; q['P'] = P
    N = q['N'].copy(); N[q['I'].ravel()[duz[V[bas:bas + len(q['I'])].ravel()]]] = (0, 1, 0); q['N'] = N
    m = ~sil[bas:bas + len(q['I'])]; bas += len(q['I']); I = q['I'][m]
    kul, I = np.unique(I, return_inverse=True); I = I.reshape(-1, 3); P, N, U = q['P'][kul], q['N'][kul], q['U'][kul]
    q.update(P=P, N=N, U=U, I=I)
kut = [(q['P'].min(0) * q['s'] + q['t'], q['P'].max(0) * q['s'] + q['t']) for q in parca]
for u in yama:
    c = u.mean(0); k = min(range(len(parca)), key=lambda k: np.linalg.norm(np.maximum(0, np.maximum(kut[k][0] - c, c - kut[k][1]))[[0, 2]]))
    q = parca[k]; b = len(q['P'])
    q['P'] = np.concatenate([q['P'], ((u - q['t']) / q['s'])]); q['N'] = np.concatenate([q['N'], np.tile([0, 1, 0], (3, 1))]); q['U'] = np.concatenate([q['U'], np.tile(cim, (3, 1))]); q['I'] = np.concatenate([q['I'], [[b, b + 1, b + 2]]])
for q in parca:
    at = q['p']['attributes']
    for i, v, ct in ((at['POSITION'], q['P'], 'f4'), (at['NORMAL'], q['N'], 'f4'), (at['TEXCOORD_0'], q['U'], 'f4'), (q['p']['indices'], q['I'].reshape(-1), 'u4')):
        a = j['accessors'][i]; v = v.astype(ct); a['count'] = len(v)
        if ct == 'u4': a['componentType'] = 5125
        if 'min' in a: a['min'] = np.atleast_1d(v.min(0)).tolist(); a['max'] = np.atleast_1d(v.max(0)).tolist()
        yeni[a['bufferView']] = v.tobytes()
out = b''
for i, v in enumerate(j['bufferViews']):
    b = yeni.get(i, view(i)); v['byteOffset'] = len(out); v['byteLength'] = len(b); out += b + b'\0' * (-len(b) % 4)
j['buffers'][0]['byteLength'] = len(out); j.setdefault('extras', {})['kale_agac'] = dict(silinen=int(sil.sum()))
s = json.dumps(j, separators=(',', ':')).encode(); s += b' ' * (-len(s) % 4)
open(dst, 'wb').write(struct.pack('<4sII', b'glTF', 2, 28 + len(s) + len(out)) + struct.pack('<I4s', len(s), b'JSON') + s + struct.pack('<I4s', len(out), b'BIN\0') + out)

rng = np.random.default_rng(3); L = []
for k, (x, z, r, tur) in enumerate(DAIRE):
    if tur is None: continue
    g = [o for q, o, n in govde if q == k and np.hypot(o[0] - x, o[2] - z) < r * .7]
    if g and tur != C: x, z = min(g, key=lambda o: np.hypot(o[0] - x, o[2] - z))[[0, 2]]
    yon = int(rng.integers(360)); u = rng.uniform(.92, 1.08)
    if tur == A: ad, o = ('agac_a', r / 3.7) if rng.random() < .55 else ('agac_b', r / 3.5)
    elif tur == B: ad, o = 'agac_c', r / 2.6
    elif tur == S: ad, o = 'servi', 1.0
    else: ad, o = ('cali_a', r / 1.25) if rng.random() < .6 else ('cali_b', r / 1.6)
    L.append([round(float(x), 2), round(float(yer[k]) - .08, 2), round(float(z), 2), ad, round(float(np.clip(o * u, .7, 1.2)), 2), yon])
open(liste, 'w').write('[\n' + ',\n'.join(json.dumps(q) for q in L) + '\n]\n')
print('konacak', len(L))
