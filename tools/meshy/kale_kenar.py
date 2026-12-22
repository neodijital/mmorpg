# Şehir zemininin kenarlarını düzeltir (0.149.0). kale_agac.py'den SONRA, kale_arka.py'den ÖNCE çalıştırılır.
#
#   python3 kale_kenar.py <eski vadi_kale.glb> <yeni vadi_kale.glb> <vadi_bordur.glb>
#
# 1. Meydanın kenarı (kale_meydan.py) 0,5 m'lik ızgarayla kesildiği için testere dişiydi, eteği çizgili bir perde gibi
#    duruyordu. Etek silinir; yerine kenarın yumuşatılmış çizgisi boyunca taş taş bordür konur (vadi_bordur.glb).
# 2. Adanın çimeninin üstünde havada kalan bahçe kenarlarına (1 m'ye kadar) yere inen yamaç eklenir. Yamaç kenarın kendi
#    renginden okur, gölgelendirici (Kale/meshy_detay.gdshader) üstüne çimen ya da taş döşer.
#    Daha yüksek açık kenarların (sarayın terası) altına dik taş duvar iner.
# 3. Etekten kopuk kalmış ince dik kırıntılar silinir.
# Yürünen yer (vadi.ada) değişmez: hepsi yalnız görüntü.
import sys, json, struct
import numpy as np
from collections import defaultdict
from contourpy import contour_generator
from scipy import ndimage
from scipy.spatial import cKDTree
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import connected_components

src, dst, bordur = sys.argv[1:4]
TABAN = .04                       # kale_meydan.py FLOOR
d = open(src, 'rb').read(); jl = struct.unpack('<I', d[12:16])[0]
j = json.loads(d[20:20 + jl]); BIN = d[28 + jl:]
if j.get('extras', {}).get('kale_kenar'): sys.exit('zaten işlenmiş: ' + src)
CT = {5126: 'f4', 5125: 'u4', 5123: 'u2'}; NC = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3}
def view(i):
    v = j['bufferViews'][i]; o = v.get('byteOffset', 0); return BIN[o:o + v['byteLength']]
def acc(i):
    a = j['accessors'][i]; r = np.frombuffer(view(a['bufferView']), CT[a['componentType']], a['count'] * NC[a['type']])
    return r.reshape(-1, NC[a['type']]) if NC[a['type']] > 1 else r

parca, meydan = [], None
for n in j['nodes']:
    if 'mesh' not in n: continue
    ad = n.get('name', ''); p = j['meshes'][n['mesh']]['primitives'][0]
    if not ad.startswith(('Kale_', 'Meydan')): continue
    s = np.array(n.get('scale', [1, 1, 1])); t = np.array(n.get('translation', [0, 0, 0]))
    P = acc(p['attributes']['POSITION']) * s + t; I = acc(p['indices']).reshape(-1, 3).astype(int)
    if ad.startswith('Meydan'): meydan = P[I]; continue
    parca.append(dict(p=p, s=s, t=t, P=P, N=acc(p['attributes']['NORMAL']), U=acc(p['attributes']['TEXCOORD_0']), I=I))
T = np.concatenate([q['P'][q['I']] for q in parca]); Uv = np.concatenate([q['U'][q['I']] for q in parca])
_, V = np.unique(np.round(T.reshape(-1, 3) / .01).astype(np.int64), axis=0, return_inverse=True); V = V.reshape(-1, 3)
nr = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]); ny = nr[:, 1] / (np.linalg.norm(nr, axis=1) + 1e-9)
ust = T[..., 1].max(1); alt = T[..., 1].min(1); mer = T.mean(1)

# --- meydanın yumuşak sınırı ---
H = .25; X0, Z0 = meydan[..., 0].min() - 6, meydan[..., 2].min() - 6
nx, nz = int((meydan[..., 0].max() + 6 - X0) / H), int((meydan[..., 2].max() + 6 - Z0) / H)
R = np.zeros((nz, nx))
for t in meydan:                                                             # dikdörtgen şeritlerin yarım üçgenleri: kutusu yeter
    a = np.round((t.min(0)[[0, 2]] - (X0, Z0)) / H).astype(int); b = np.round((t.max(0)[[0, 2]] - (X0, Z0)) / H).astype(int)
    R[a[1]:b[1], a[0]:b[0]] = 1
yum = ndimage.gaussian_filter(R, 1.1 / H)
uzak = ndimage.distance_transform_edt(R < .5) * H - ndimage.distance_transform_edt(R > .5) * H   # + dışarıda
def oku(A, x, z): return ndimage.map_coordinates(A, [(np.atleast_1d(z) - Z0) / H - .5, (np.atleast_1d(x) - X0) / H - .5], order=1, mode='nearest')
yol = [q for q in contour_generator(X0 + (np.arange(nx) + .5) * H, Z0 + (np.arange(nz) + .5) * H, yum).lines(.5) if len(q) > 40]

# --- silinenler: etek ve kopuk dik kırıntılar ---
etek = (np.abs(ny) < .05) & (np.abs(alt - TABAN) < .01) & (np.abs(oku(uzak, mer[:, 0], mer[:, 2])) < 2.5)
kal = np.where(~etek)[0]; v = V[kal]; m = V.max() + 1
par = connected_components(coo_matrix((np.ones(2 * len(v)), (np.r_[v[:, 0], v[:, 1]], np.r_[v[:, 1], v[:, 2]])), (m, m)), False)[1][v[:, 0]]
kopuk = np.zeros(m, bool); kopuk[v] = (np.bincount(par)[par] < 100)[:, None]   # ağaç yerlerinin yamaları: kendi etekleri var, yamaç eklenmez
minik = np.zeros(m, bool); minik[v] = (np.bincount(par, np.linalg.norm(nr[kal], axis=1) / 2)[par] < 5)[:, None]   # küçük yamaların ucu kesilmez, delik açılır
say = np.bincount(par); dik = np.zeros(len(say)); np.maximum.at(dik, par, np.abs(ny[kal]))
sil = etek.copy(); sil[kal[(say[par] < 12) & (dik[par] < .3)]] = True
print('etek', etek.sum(), 'kopuk kırıntı', (sil & ~etek).sum())

# --- kesik kenar bordürün altına çekilir ---
yT0 = np.concatenate([np.stack([np.interp(np.arange(0, L[-1], .1), L, q[:, k]) for k in (0, 1)], 1) for q in yol for L in [np.r_[0, np.cumsum(np.linalg.norm(np.diff(q, axis=0), axis=1))]]])
yolagac = cKDTree(yT0)
zem = ~sil & (ny > .6) & (ust < 1.6); acik = defaultdict(int)
for i in np.where(~sil)[0]:
    for a, b in ((0, 1), (1, 2), (2, 0)): acik[tuple(sorted((V[i, a], V[i, b])))] += 1
kenarda = np.zeros(m, bool); kenarda[[c for k, n in acik.items() if n == 1 for c in k]] = True
zk = np.zeros(m, bool); zk[V[zem]] = True
K = np.zeros((m, 3)); K[V.ravel()] = T.reshape(-1, 3)
u, nk = yolagac.query(K[:, [0, 2]]); ice = oku(yum, K[:, 0], K[:, 2]) > .5
cek = zk & (K[:, 1] < 1.6) & ((kenarda & (u < 1.0)) | (ice & (u < 2.5)))
K[cek, 0], K[cek, 2] = yT0[nk[cek]].T; print('yola çekilen köşe', cek.sum()); T = K[V]
nr = np.cross(T[:, 1] - T[:, 0], T[:, 2] - T[:, 0]); alan = np.linalg.norm(nr, axis=1); sil |= (alan < 1e-5) & zem; ilksil = sil.copy()
sil |= cek[V].any(1) & (ust < 1.6) & (np.abs(nr[:, 1]) < .5 * alan)          # çizgiye çekilince dikleşen kırıntı: bordür zaten örter
ic = oku(yum, T[..., 0].ravel(), T[..., 2].ravel()).reshape(-1, 3)
sil |= ((ic.mean(1) > .58) | ((ic.max(1) > .64) & (T[..., 1].max(1) > TABAN) & (alan < 1.2))) & (T[..., 1].max(1) < 1.6) & (T[..., 1].min(1) > -.9)   # meydana taşan kırıntı

# --- sivri uçlar: iki kenarı açık, ucu dar zemin üçgenleri (yamaç bunların çevresinde bıçak gibi kıvrılıyordu) ---
for tur in range(6):
    say = defaultdict(int)
    for i in np.where(~sil)[0]:
        for a, b in ((0, 1), (1, 2), (2, 0)): say[tuple(sorted((V[i, a], V[i, b])))] += 1
    n = 0
    for i in np.where(~sil & (ny > .6) & (ust < 1.35))[0]:
        ac = [say[tuple(sorted((V[i, a], V[i, (a + 1) % 3])))] == 1 for a in range(3)]
        if sum(ac) < 2 or minik[V[i, 0]] or yolagac.query(mer[i][[0, 2]])[0] < 1: continue
        u = [k for k in range(3) if ac[k] and ac[k - 1]]
        for k in u:
            p, q = T[i, (k + 1) % 3] - T[i, k], T[i, k - 1] - T[i, k]
            if p @ q > .57 * np.linalg.norm(p) * np.linalg.norm(q): sil[i] = True; n += 1; break
    print('sivri uç', n)
    if not n: break

# --- yamaç ---
yer = ~sil & (ny > .6) & (ust < 1.6)
say = defaultdict(int); sahip = {}
for i in np.where(~sil)[0]:
    for a, b in ((0, 1), (1, 2), (2, 0)):
        k = (V[i, a], V[i, b]); k = k if k[0] < k[1] else k[::-1]; say[k] += 1
        if yer[i]: sahip[k] = (i, a, b)
# Daha yüksek açık kenarlar (0,95-3,6 m): yere kadar dik istinat duvarı; gölgelendirici taş duvar döşer.
dT, dN, dU = [], [], []
uclar = {}
for i in np.where(~sil)[0]:
    for a, b in ((0, 1), (1, 2), (2, 0)):
        k = tuple(sorted((V[i, a], V[i, b])))
        if say[k] == 1: uclar[k] = (i, a, b)
for k, (i, a, b) in uclar.items():
    A, B = T[i, a], T[i, b]
    if kopuk[k[0]] or not .95 < max(A[1], B[1]) < 3.6 or min(A[1], B[1]) < .05 or yolagac.query(((A + B) / 2)[[0, 2]])[0] < 1.5: continue
    n = np.array([B[2] - A[2], 0, A[0] - B[0]]); L = np.linalg.norm(n)
    if L < .02: continue
    n /= L
    if n @ ((A + B) / 2 - T[i].mean(0)) < 0: n = -n
    A2, B2 = A * [1, 0, 1] - [0, .4, 0], B * [1, 0, 1] - [0, .4, 0]
    for t, w in (((A, B, A2), (Uv[i, a], Uv[i, b], Uv[i, a])), ((B, B2, A2), (Uv[i, b], Uv[i, b], Uv[i, a]))):
        t, w = np.array(t), np.array(w)
        if np.cross(t[1] - t[0], t[2] - t[0]) @ n < 0: t, w = t[::-1], w[::-1]
        dT.append(t); dN.append(np.tile(n, (3, 1))); dU.append(w)
print('istinat duvarı üçgeni', len(dT))
kenar = []
for k, n in say.items():
    if n != 1 or k not in sahip: continue
    if kopuk[k[0]]: continue
    i, a, b = sahip[k]; A, B = T[i, a], T[i, b]; h = (A[1] + B[1]) / 2; o = (A + B) / 2
    if h < .03 or max(A[1], B[1]) > .95 or yolagac.query(o[[0, 2]])[0] < .3: continue
    e = B - A; dis = np.array([e[2], 0, -e[0]]); L = np.linalg.norm(dis)
    if L < .02: continue
    dis /= L
    if dis @ (o - T[i].mean(0)) < 0: dis = -dis
    kenar.append((i, a, b, dis, L))
ort = np.array([(T[i, a] + T[i, b]) / 2 for i, a, b, _, _ in kenar]); dd = np.array([dis * L for *_, dis, L in kenar]); oa = cKDTree(ort[:, [0, 2]])
yon = {}                                                                     # dışa yön: 1,5 m çevrenin ortalaması (testere dişinde birbirine girmesin)
for i, a, b, dis, L in kenar:
    for c in (a, b):
        p = T[i, c]; q = [e for e in oa.query_ball_point(p[[0, 2]], max(1.5, L * .6)) if abs(ort[e, 1] - p[1]) < .8 and dd[e] @ dis > 0]
        yon.setdefault(V[i, c], np.zeros(3)); yon[V[i, c]] = yon[V[i, c]] + dis * L + dd[q].sum(0)
yT, yN, yU = [], [], []
for i, a, b, dis, L in kenar:
    k = []
    for c in (a, b):
        u = yon[V[i, c]]; u = u / (np.linalg.norm(u) + 1e-9); p = T[i, c]
        k.append((p, p + u * (p[1] + .45) * 2.1 - [0, p[1] + .45, 0], u, Uv[i, c]))   # adanın zemini kalenin çevresinde 0,3 m çukur: altına iner
    (A, A2, ua, ta), (B, B2, ub, tb) = k
    if (oku(yum, [A2[0], B2[0]], [A2[2], B2[2]]) > .5).any(): continue        # yamaç meydana taşmasın
    n0 = np.array([0, 1., 0])
    ega, egb = [(n0 + .45 * u) / np.linalg.norm(n0 + .45 * u) for u in (ua, ub)]
    for t, n, w in (((A, B, A2), (n0, n0, ega), (ta, tb, ta)), ((B, B2, A2), (n0, egb, ega), (tb, tb, ta))):
        t = np.array(t); n = np.array(n); w = np.array(w)
        f = np.cross(t[1] - t[0], t[2] - t[0])
        if np.linalg.norm(f) < 1e-5: continue
        if f[1] < 0: t, n, w = t[::-1], n[::-1], w[::-1]
        yT.append(t); yN.append(n); yU.append(w)
yT, yN, yU = map(np.array, (yT, yN, yU)); yT, yN, yU = [np.concatenate(q) for q in ((yT, dT), (yN, dN), (yU, dU))]; print('yamaç kenarı', len(kenar), 'üçgen', len(yT))

# --- kaleyi yaz ---
kut = [(q['P'].min(0), q['P'].max(0)) for q in parca]; ait = np.array([min(range(len(parca)), key=lambda k: np.linalg.norm(np.maximum(0, np.maximum(kut[k][0] - c, c - kut[k][1]))[[0, 2]])) for c in yT.mean(1)])
yeni = {}; bas = 0
for k, q in enumerate(parca):
    I = q['I'][~sil[bas:bas + len(q['I'])]]; bas += len(q['I']); kul, I = np.unique(I, return_inverse=True); I = I.reshape(-1, 3)
    m = ait == k; b = len(kul)
    P0 = q['P'].copy(); P0[q['I'].ravel()] = T[bas - len(q['I']):bas].reshape(-1, 3)
    P = np.concatenate([P0[kul], yT[m].reshape(-1, 3)]); N = np.concatenate([q['N'][kul], yN[m].reshape(-1, 3)]); U = np.concatenate([q['U'][kul], yU[m].reshape(-1, 2)])
    I = np.concatenate([I, b + np.arange(m.sum() * 3).reshape(-1, 3)]); at = q['p']['attributes']
    for i, w, ct in ((at['POSITION'], (P - q['t']) / q['s'], 'f4'), (at['NORMAL'], N, 'f4'), (at['TEXCOORD_0'], U, 'f4'), (q['p']['indices'], I.reshape(-1), 'u4')):
        a = j['accessors'][i]; w = w.astype(ct); a['count'] = len(w)
        if ct == 'u4': a['componentType'] = 5125
        if 'min' in a: a['min'] = np.atleast_1d(w.min(0)).tolist(); a['max'] = np.atleast_1d(w.max(0)).tolist()
        yeni[a['bufferView']] = w.tobytes()
def yaz(yol, j, parcalar):
    out = b''
    for v, b in zip(j['bufferViews'], parcalar):
        v['byteOffset'] = len(out); v['byteLength'] = len(b); out += b + b'\0' * (-len(b) % 4)
    j['buffers'] = [{'byteLength': len(out)}]
    s = json.dumps(j, separators=(',', ':')).encode(); s += b' ' * (-len(s) % 4)
    open(yol, 'wb').write(struct.pack('<4sII', b'glTF', 2, 28 + len(s) + len(out)) + struct.pack('<I4s', len(s), b'JSON') + s + struct.pack('<I4s', len(out), b'BIN\0') + out)
j.setdefault('extras', {})['kale_kenar'] = 1
yaz(dst, j, [yeni.get(i, view(i)) for i in range(len(j['bufferViews']))])

# --- bordür: yol boyunca kenarı pahlı taşlar ---
rng = np.random.default_rng(5)
f = ~ilksil & (ny > .6) & (ust < 1.6); w = rng.dirichlet((1, 1, 1), (f.sum(), 12)); nok = np.einsum('nki,nij->nkj', w, T[f]).reshape(-1, 3)
nok = np.concatenate([nok, T[f].reshape(-1, 3)]); nok = nok[np.abs(oku(uzak, nok[:, 0], nok[:, 2])) < 2]; agac = cKDTree(nok[:, [0, 2]])
bP, bN, bU, bI = [], [], [], []
TAS = np.array([(30, 10, 172, 130), (182, 10, 276, 130), (290, 10, 392, 130), (42, 150, 154, 264), (168, 150, 284, 264), (300, 150, 392, 264), (12, 280, 130, 392), (144, 280, 246, 392), (260, 280, 392, 392)]) / 400   # doku üstündeki taşlar (x0, y0, x1, y1)
def yuz(k, n, uv):
    if np.dot(np.cross(k[1] - k[0], k[2] - k[0]), n) < 0: k, uv = k[::-1], uv[::-1]
    b = sum(map(len, bP)); bP.append(k); bN.append(np.tile(n, (4, 1))); bU.append(uv); bI.append([[b, b + 1, b + 2], [b, b + 2, b + 3]])
tas = 0
for q in yol:
    ka = np.linalg.norm(q[0] - q[-1]) < 1; s = np.r_[0, np.cumsum(np.linalg.norm(np.diff(q, axis=0), axis=1))]
    u = np.arange(0, s[-1], .25); r = np.stack([np.interp(u, s, q[:, k]) for k in (0, 1)], 1)
    h = np.array([np.percentile(nok[i, 1], 92) if len(i := agac.query_ball_point(p, .8)) > 2 else 0 for p in r])
    h = ndimage.gaussian_filter1d(ndimage.maximum_filter1d(h, 5, mode='wrap' if ka else 'nearest'), 3, mode='wrap' if ka else 'nearest')
    tan = np.gradient(r, axis=0); tan /= np.linalg.norm(tan, axis=1)[:, None]; dis = np.stack([tan[:, 1], -tan[:, 0]], 1)
    if np.mean(oku(yum, *(r + dis).T)) > .5: dis = -dis                       # dışarı: meydandan bahçeye
    x = 0.
    while x < s[-1] - .6:
        boy = rng.uniform(1.0, 1.5); a, b = x + .012, min(x + boy, s[-1]) - .012; x += boy
        ia, ib = np.interp([a, b], u, np.arange(len(u))); al = lambda A, i: A[int(i)] + (A[min(int(i) + 1, len(A) - 1)] - A[int(i)]) * (i % 1)
        ya = max(.07, float(np.mean([al(h, ia), al(h, ib)])) + .05) + rng.uniform(-.012, .012)
        ic, ds, pah = -.30 + rng.uniform(-.02, .02), .34, min(.05, ya * .4)
        A, B, na, nb = al(r, ia), al(r, ib), al(dis, ia), al(dis, ib)
        def kose(e, y): c, n = (A, na) if e[0] == 0 else (B, nb); w = c + n * e[1]; return np.array([w[0], y, w[1]])
        i0, i1 = kose((0, ic), -.05), kose((1, ic), -.05); i2, i3 = kose((0, ic), ya - pah), kose((1, ic), ya - pah)
        t0, t1 = kose((0, ic + pah), ya), kose((1, ic + pah), ya); d0, d1 = kose((0, ds), ya), kose((1, ds), ya); e0, e1 = kose((0, ds), -.05), kose((1, ds), -.05)
        n = np.array([(na + nb)[0], 0, (na + nb)[1]]); n /= np.linalg.norm(n); Y = np.array([0, 1., 0]); L = b - a; bas_, son = TAS[rng.integers(len(TAS))].reshape(2, 2); boyut = np.array([max(L, .6), 2 * ya + .72])
        def K(*v): return bas_ + (son - bas_) * np.array(v) / boyut
        yuz(np.array([i0, i1, i3, i2]), -n, K((0, 0), (L, 0), (L, ya), (0, ya)))
        yuz(np.array([i2, i3, t1, t0]), (Y - n) / 2 ** .5, K((0, ya), (L, ya), (L, ya + .07), (0, ya + .07)))
        yuz(np.array([t0, t1, d1, d0]), Y, K((0, ya + .07), (L, ya + .07), (L, ya + .7), (0, ya + .7)))
        yuz(np.array([d0, d1, e1, e0]), n, K((0, ya + .7), (L, ya + .7), (L, 2 * ya + .7), (0, 2 * ya + .7)))
        if ya > .12:
            en = np.array([(B - A)[0], 0, (B - A)[1]]); en /= np.linalg.norm(en)
            for (p0, p1, p2, p3), sg in (((i0, t0, d0, e0), -1), ((i1, t1, d1, e1), 1)): yuz(np.array([p0, p1, p2, p3]), en * sg, K((0, 0), (0, ya), (.6, ya), (.6, 0)))
        tas += 1
P, N, U = [np.concatenate(k).astype('f4') for k in (bP, bN, bU)]; I = np.array(bI).reshape(-1).astype('u4')
g = {'asset': {'version': '2.0'}, 'scene': 0, 'scenes': [{'nodes': [0]}], 'nodes': [{'mesh': 0, 'name': 'Bordur'}],
     'meshes': [{'primitives': [{'attributes': {'POSITION': 0, 'NORMAL': 1, 'TEXCOORD_0': 2}, 'indices': 3}]}],
     'accessors': [dict(bufferView=0, componentType=5126, count=len(P), type='VEC3', min=P.min(0).tolist(), max=P.max(0).tolist()), dict(bufferView=1, componentType=5126, count=len(N), type='VEC3'),
                   dict(bufferView=2, componentType=5126, count=len(U), type='VEC2'), dict(bufferView=3, componentType=5125, count=len(I), type='SCALAR')],
     'bufferViews': [{'buffer': 0} for _ in range(4)]}
yaz(bordur, g, [q.tobytes() for q in (P, N, U, I)])
print('bordür taşı', tas, 'üçgen', len(I) // 3)
