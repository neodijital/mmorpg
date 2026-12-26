# Oyuncu karakterinin yüzünü yeniden kurar (kredi harcamaz): MakeHuman'ın CC0 baş modeli, yuz/ayarlar.json'daki yüz hatlarıyla
# biçimlenir, eski başın yerine takılır. Saç, giysi, iskelet, animasyonlar ve silah aynı kalır.
#
#   1. Baş: temel model + ırk/yaş/yapı + yüz hedefleri (burun, çene, elmacık, göz...). Elflerde kulak ucu uzatılır ("kulak").
#   2. Eski modelin yüz/boyun derisi silinir (dokudaki renge göre), saçı kalır; yeni kafatası saçın içine sığdırılır.
#   3. Yüzün dokusu ayrı şeride gider: renk/kabartma/ORM dokusu altına yarım boy eklenir (1024x1024 -> 1024x1536). Eski
#      modelde bütün başın payı dokunun %3'üydü (~170 px), yüz bu yüzden bulanıktı. Ek yüzey yok: çizim çağrısı artmaz.
#   4. Kaş, sakal, yara izi, çil ve saç dibi dokuya boyanır; saç rengi "sac_rengi" ile değişir.
#
# python yuz_yap.py <MakeHuman data klasörü> <targets.npz> <eski.glb> <yeni.glb> [--ad=savasci_insan] [--ucgen=1400]
#   Kaynaklar: OKU.md "Karakter yüzleri". Her seferinde git'teki ÖZGÜN .glb'den başla (0.271.0): çıktının üstüne çalışmaz.
# pip install bpy numpy scipy pillow trimesh embreex
import io, json, os, struct, sys
import numpy as np
from PIL import Image, ImageDraw, ImageFilter
from scipy import ndimage, sparse
from scipy.spatial import cKDTree
import trimesh

arg = [a for a in sys.argv[1:] if not a.startswith('--')]
opt = dict((a[2:] + '=1').split('=')[:2] for a in sys.argv[1:] if a.startswith('--'))
MH, HEDEF, GIRDI, CIKTI = arg[:4]
AD = opt.get('ad') or os.path.basename(GIRDI)[:-4]
AYAR = json.load(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'yuz', 'ayarlar.json')))[AD]
UCGEN = int(opt.get('ucgen', 1400))
SERIT = 0.5            # şeridin yüksekliği / dokunun eni
GOZ_PAY = 0.09         # şeridin sağında göz dokusuna ayrılan en
yumusak = lambda a, b, x: (lambda t: t * t * (3 - 2 * t))(np.clip((x - a) / (b - a), 0, 1))

# ---------------------------------------------------------------- MakeHuman başı
T = np.load(HEDEF)
Z = np.load(f'{MH}/3dobjs/base.npz')

def ekle(V, ad, k):
    if k: V[T[f'targets/{ad}.index']] += T[f'targets/{ad}.vector'].astype(np.float32) * 1e-3 * k

def kulak(s):
    """Kulak kepçesinin köşeleri ve başa bağlandığı yerden uzaklık payı."""
    i, g = T[f'targets/ears/{s}-ear-wing-incr.index'], np.linalg.norm(T[f'targets/ears/{s}-ear-wing-incr.vector'].astype(float), axis=1)
    return i, g / g.max()

def bas_kur(a):
    V = Z['coord'].astype(np.float32).copy()
    def uc(x, s):   # 0..1 -> en az / orta / en çok hedeflerinin payı
        lo, hi = max(0, 1 - 2 * x), max(0, 2 * x - 1)
        return {'min' + s: lo, 'average' + s: 1 - lo - hi, 'max' + s: hi}
    for yas, ya in (('young', 1 - a['yas']), ('old', a['yas'])):
        for irk, w in a['irk'].items(): ekle(V, f'macrodetails/{irk}-male-{yas}', ya * w)
        for m, mw in uc(a['kas'], 'muscle').items():
            for k, kw in uc(a['kilo'], 'weight').items(): ekle(V, f'macrodetails/universal-male-{yas}-{m}-{k}', ya * mw * kw)
    for h, k in a['hedef'].items():
        if h.startswith('*'):
            kl, ad = h[1:].split('/')
            for s in 'lr': ekle(V, f'{kl}/{s}-{ad}', k)
        else: ekle(V, h, k)
    if a.get('kulak'):   # elf: kulağın üst yarısı dışa, yukarı ve geriye uzar
        boy = a['kulak'] / 0.115     # m -> model birimi (yaklaşık)
        yon = np.array(a.get('kulak_yon', [0.72, 0.62, -0.42]))
        for s, isaret in (('l', 1), ('r', -1)):
            i, g = kulak(s)
            y, x = V[i, 1], abs(V[i, 0])
            ust, orta = y.max(), np.percentile(y, 35)
            t = np.clip((y - orta) / (ust - orta), 0, 1) * yumusak(0.08, 0.35, g)
            V[i] += (yon * [isaret, 1, 1])[None] * (boy * t ** 1.7)[:, None]
            tepe = V[i[np.argmax(t)]]
            V[i] += (tepe - V[i]) * (0.45 * yumusak(0.55, 1, t))[:, None] * [0.25, 0.25, 0.8]   # uç sivrilir
    return V

def parca(V, yol):
    """Gövdeye bağlı parça (göz, kaş): köşeleri üç gövde köşesine göre verilir (.mhclo)."""
    q, olcek, satir, oku = np.load(f'{MH}/{yol}.npz'), {}, [], False
    for l in open(f'{MH}/{yol}.mhclo'):
        p = l.split()
        if not p or p[0].startswith('#'): continue
        if p[0].endswith('_scale') and len(p) == 4: olcek[p[0][0]] = (int(p[1]), int(p[2]), float(p[3]))
        elif p[0] == 'verts': oku = True
        elif oku and len(p) == 1 and p[0].isdigit(): satir.append([int(p[0]), 0, 0, 1, 0, 0, 0, 0, 0])
        elif oku and len(p) >= 9: satir.append([float(x) for x in p[:9]])
        elif p[0] == 'delete_verts': oku = False
    A = np.array(satir, float)
    s = [abs(V[olcek[c][0]] - V[olcek[c][1]])[k] / olcek[c][2] if c in olcek else 1 for k, c in enumerate('xyz')]
    return (V[A[:, :3].astype(int)] * A[:, 3:6, None]).sum(1) + A[:, 6:9] * s, q

def ucgenle(F, FU):
    """Dörtgenleri (üçgende 4. köşe = 1.) üçgenlere böler."""
    t = np.concatenate([F[:, [0, 1, 2]], F[:, [0, 2, 3]]]); u = np.concatenate([FU[:, [0, 1, 2]], FU[:, [0, 2, 3]]])
    ok = (t[:, 0] != t[:, 1]) & (t[:, 1] != t[:, 2]) & (t[:, 0] != t[:, 2])
    return t[ok], u[ok]

V = bas_kur(AYAR)
goz_P, goz_q = parca(V, 'eyes/low-poly/low-poly')
kas_no, kas_guc = AYAR['kas_no']
kas_P, kas_q = parca(V, f'eyebrows/eyebrow{kas_no:03d}/eyebrow{kas_no:03d}')
F, FU = ucgenle(Z['fvert'][Z['group'] == 0], Z['fuvs'][Z['group'] == 0])
U = Z['texco']
bas = (U[FU][:, :, 0] > 0.637).all(1) & (U[FU][:, :, 1] > 0.145).all(1) & (V[F][:, :, 1] > 5.4).all(1)   # baş adası (ağız içi ve göz çukuru değil)
F, FU = F[bas], FU[bas]

# Ağzın içi atıldı: dudaklar arasında boşluk kalmasın
km = trimesh.Trimesh(V, F, process=False); ke = np.unique(km.edges[trimesh.grouping.group_rows(np.sort(km.edges, 1), require_count=1)])
gy = goz_P[:, 1].mean(); ag = ke[(abs(V[ke, 0]) < 0.5) & (V[ke, 1] < gy - 0.45) & (V[ke, 1] > gy - 1.15) & (V[ke, 2] > V[ke, 2].max() - 0.8)]
if len(ag) > 8:
    x = V[ag, 0]; p = np.polyfit(x, V[ag, 1], 4); pz = np.polyfit(x, V[ag, 2], 4)
    sap = np.zeros_like(V); sap[ag, 1] = np.polyval(p, x) - V[ag, 1]; sap[ag, 2] = np.polyval(pz, x) - V[ag, 2] - 0.02
    kk = sparse.coo_matrix((np.ones(6 * len(F)), (F[:, [0, 1, 2, 1, 2, 0]].ravel(), F[:, [1, 2, 0, 0, 1, 2]].ravel())), shape=(len(V),) * 2).tocsr(); kk.data[:] = 1
    kk = sparse.diags(1 / np.maximum(np.asarray(kk.sum(1)).ravel(), 1)) @ kk; sb = np.zeros(len(V), bool); sb[ag] = True; il = sap.copy()
    for _ in range(3): il = np.where(sb[:, None], sap, 0.6 * (kk @ il))
    V += il; print('  ağız kenarı', len(ag))

# Oyundaki başın ölçüsüne getir: göz ile çene yüksekliği tutar, kaş kemeri eski yerine gelir
orta = (abs(V[:, 0]) < 0.12) & np.isin(np.arange(len(V)), F)
goz_y = goz_P[:, 1].mean()
on = np.where(orta & (V[:, 1] < goz_y - 0.82))[0]
on = on[V[on, 1] > goz_y - 1.35]
cene_y = V[on[np.argmax(2 * V[on, 2] - V[on, 1])], 1]      # çenenin ucu: en öne ve aşağı uzanan nokta
OLCEK = (AYAR['goz'] - AYAR['cene']) / (goz_y - cene_y) * AYAR.get('boy', 1)
kasustu = orta & (abs(V[:, 1] - goz_y - 0.18) < 0.12)
KAY = np.array([AYAR['x'], AYAR['goz'] - goz_y * OLCEK, AYAR['on'] - V[kasustu, 2].max() * OLCEK])
V, goz_P, kas_P = (p * OLCEK + KAY for p in (V, goz_P, kas_P))
print(AD, 'göz %.2f çene %.2f' % (goz_y, cene_y), 'ölçek %.4f' % OLCEK, 'yüz eni %.3f' % np.ptp(V[np.unique(F)][abs(V[np.unique(F)][:, 1] - AYAR['goz'] + 0.04) < 0.01, 0]))

# ---------------------------------------------------------------- oyundaki model
D = open(GIRDI, 'rb').read()
n = struct.unpack('<I', D[12:16])[0]
J, BIN = json.loads(D[20:20 + n]), D[28 + n:]
TIP = {5121: 'u1', 5123: '<u2', 5125: '<u4', 5126: '<f4'}
EN = {'SCALAR': 1, 'VEC2': 2, 'VEC3': 3, 'VEC4': 4, 'MAT4': 16}
def veri(i):
    a = J['accessors'][i]; bv = J['bufferViews'][a['bufferView']]
    x = np.frombuffer(BIN, TIP[a['componentType']], a['count'] * EN[a['type']], bv.get('byteOffset', 0) + a.get('byteOffset', 0))
    return x.reshape(a['count'], -1).copy()
prim, dugum = max(((p, nd) for nd in J['nodes'] if 'mesh' in nd and 'skin' in nd for p in J['meshes'][nd['mesh']]['primitives']),
                  key=lambda x: J['accessors'][x[0]['indices']]['count'])
G = {k: veri(i) for k, i in prim['attributes'].items()}
I = veri(prim['indices']).reshape(-1, 3).astype(int)
KEMIK = [J['nodes'][q]['name'] for q in J['skins'][dugum['skin']]['joints']]
BAS, BOYUN = KEMIK.index('Head'), KEMIK.index('neck')
mal = J['materials'][prim['material']]
pbr = mal['pbrMetallicRoughness']
gorsel_no = [J['textures'][t['index']]['source'] for t in (pbr['baseColorTexture'], mal['normalTexture'], pbr['metallicRoughnessTexture'])]
def gorsel(i):
    b = J['bufferViews'][J['images'][i]['bufferView']]
    return Image.open(io.BytesIO(BIN[b.get('byteOffset', 0):][:b['byteLength']])).convert('RGB')
renk, kabartma, orm = (gorsel(i) for i in gorsel_no)
if renk.size[0] != renk.size[1]: sys.exit('Bu model zaten yeni yüzlü: git\'teki özgün dosyadan başla')
R = np.asarray(renk).astype(np.float32) / 255

P, uv = G['POSITION'], G['TEXCOORD_0']
en_agir = G['JOINTS_0'][np.arange(len(P)), G['WEIGHTS_0'].argmax(1)]
def ornek(uvs):
    h, w = R.shape[:2]
    return R[np.clip((uvs[..., 1] % 1 * h).astype(int), 0, h - 1), np.clip((uvs[..., 0] % 1 * w).astype(int), 0, w - 1)]
c = np.mean([ornek((uv[I] * np.array(b)[None, :, None]).sum(1)) for b in ((1 / 3,) * 3, (.6, .2, .2), (.2, .6, .2), (.2, .2, .6))], 0)
parlak, kirmizi = c.max(1), (c[:, 0] - c[:, 1]) / np.maximum(c[:, 0], 0.02)
sari = (c[:, 0] - c[:, 2]) / np.maximum(c[:, 0], 0.02)      # gümüş saçı parlak tenden sarılığı ayırır
if AYAR.get('sac_olcu') == 'sari': kirmizi = np.where(kirmizi > 0.2, np.maximum(kirmizi, sari), sari)
sac_mi = (parlak < 0.34).astype(float) if AYAR['sac'] != 'acik' else (kirmizi < AYAR.get('sac_esik', 0.13)).astype(float)
# Komşularla yumuşat: tek tük yanlış renkli üçgen kalmasın (aynı yerdeki köşeler birleşik sayılır)
_, tek = np.unique(np.round(P, 4), axis=0, return_inverse=True)
It = tek.ravel()[I]
sat = np.repeat(np.arange(len(I)), 3)
M = sparse.csr_matrix((np.ones(len(sat)), (sat, It.ravel())), shape=(len(I), It.max() + 1))
K = M @ M.T
K = sparse.diags(1 / np.asarray(K.sum(1)).ravel()) @ K
merkez = P[I].mean(1)
for _ in range(2): sac_mi = 0.4 * sac_mi + 0.6 * (K @ sac_mi)
basta = (en_agir[I] == BAS).any(1)
boyunda = (en_agir[I] == BOYUN).any(1) | basta
ten = (sac_mi < 0.5) & (kirmizi > (0.2 if AYAR['sac'] != 'acik' else AYAR.get('sac_esik', 0.13))) & boyunda
yuz_onu = basta & (merkez[:, 2] > AYAR['on'] - 0.055) & (merkez[:, 1] < AYAR['goz'] + 0.012) & (abs(merkez[:, 0] - AYAR['x']) < 0.06)
ten |= yuz_onu & (AYAR['sac'] != 'acik')      # göz, kaş, sakal koyu ama saç değil
ten |= yuz_onu & (merkez[:, 2] > AYAR['on'] - 0.035) & (abs(merkez[:, 0] - AYAR['x']) < 0.045)
if AYAR['sac'] == 'koyu':      # sakal ve favori de derinin parçasıdır
    ten |= basta & (merkez[:, 1] < AYAR['goz'] - 0.02) & (merkez[:, 2] > AYAR['on'] - 0.10)
if AYAR.get('kulak'):      # eski elf kulakları
    ten |= basta & (abs(merkez[:, 0] - AYAR['x']) > AYAR.get('kulak_kes', 0.084)) & (abs(merkez[:, 1] - AYAR['goz'] - 0.01) < 0.055) & ((c[:, 0] - c[:, 1]) / np.maximum(c[:, 0], .02) > 0.09)
if AYAR['sac'] == 'koyu': ten |= boyunda & (merkez[:, 1] < AYAR['cene'] + 0.04) & (merkez[:, 2] > AYAR['on'] - 0.075)
if AYAR.get('arka_sac'):      # uzun saçın arkasında deri görünmez: kızıl tutam deri sanılıp delik açılmasın
    ten &= ~(basta & (merkez[:, 2] < AYAR['on'] - AYAR['arka_sac']))
sil = ten & (basta | (merkez[:, 1] > AYAR['kesim']))
if AYAR['sac'] == 'yok': sil |= basta & (merkez[:, 1] > AYAR['kesim'])
sac = ~sil & basta & ~ten & (merkez[:, 1] > AYAR['cene'] - 0.03)
eski_ten = ten & ~sil
for x0, x1, y0, y1 in AYAR.get('sac_sil', []):      # alına tek başına düşen tutam (göz hizasına göre, m)
    q = sac & (merkez[:, 0] > x0) & (merkez[:, 0] < x1) & (merkez[:, 1] > AYAR['goz'] + y0) & (merkez[:, 1] < AYAR['goz'] + y1) & (merkez[:, 2] > AYAR['on'] - 0.06)
    sil |= q; sac &= ~q; print('  silinen tutam', q.sum())
# Tek başına kalan küçük deri/saç kırıntıları
et = sparse.csgraph.connected_components((M[~sil] @ M[~sil].T) > 0)[1]
say = np.bincount(et); kirinti = np.zeros(len(I), bool); kirinti[~sil] = (say[et] < 6)
sil |= kirinti & boyunda & (merkez[:, 1] > AYAR['kesim'] - 0.02); sac &= ~sil
if AYAR.get('omuz_ten'):      # boyun yanında omuz kemiğine bağlı eski deri
    sil |= (sac_mi < 0.5) & (kirmizi > 0.25) & (parlak > 0.3) & (merkez[:, 1] > AYAR['omuz_ten']) & (abs(merkez[:, 0] - AYAR['x']) < 0.13)
print('  eski baş: silinen', sil.sum(), 'saç', sac.sum(), 'kalan boyun derisi', eski_ten.sum())

# ---------------------------------------------------------------- kafatasını saçın içine, boynu eski boyna oturt
kul = np.unique(F)
kom = sparse.coo_matrix((np.ones(6 * len(F)), (np.r_[F[:, 0], F[:, 1], F[:, 2], F[:, 1], F[:, 2], F[:, 0]], np.r_[F[:, 1], F[:, 2], F[:, 0], F[:, 0], F[:, 1], F[:, 2]])),
                        shape=(len(V),) * 2).tocsr(); kom.data[:] = 1
yay = sparse.diags(1 / np.maximum(np.asarray(kom.sum(1)).ravel(), 1)) @ kom
kulak_i = np.concatenate([kulak(s)[0] for s in 'lr'])
kulakta = np.isin(np.arange(len(V)), kulak_i)
O = np.array([AYAR['x'], AYAR['goz'] + 0.03, V[kul, 2].min() * 0.5 + AYAR['on'] * 0.5])      # kafanın ortası
ortulu = np.zeros(len(V))
if sac.any():
    sm = trimesh.Trimesh(P, I[sac], process=False)
    d = V[kul] - O; r = np.linalg.norm(d, axis=1); d /= r[:, None]
    yer, isin, _ = sm.ray.intersects_location(np.repeat(O[None], len(kul), 0), d, multiple_hits=True)
    ilk = np.full(len(kul), np.inf); np.minimum.at(ilk, isin, np.linalg.norm(yer - O, axis=1))
    vur = np.isfinite(ilk) & ~kulakta[kul]
    ortulu[kul[vur]] = 1
    hedef_r = np.where(vur, np.minimum(r, ilk - AYAR.get('sac_bosluk', 0.004)), r)
    ic = np.zeros(len(V)); ic[kul] = np.maximum(hedef_r - r, -0.05)
    sabit = ic.copy()
    for _ in range(12): ic = np.minimum(sabit, 0.5 * ic + 0.5 * (yay @ ic) * (ic < 1))   # yakındaki açık deri de yumuşakça iner
    ic *= yumusak(AYAR['goz'] - 0.02, AYAR['goz'] + 0.03, V[:, 1]) * ~kulakta + (sabit < 0) * (1 - yumusak(AYAR['goz'] - 0.02, AYAR['goz'] + 0.03, V[:, 1])) * ~kulakta
    V[kul] += d * ic[kul][:, None]
    # Yüzeyin altında kalan saç köşeleri dışarı alınır
    yeni = trimesh.Trimesh(V, F, process=False)
    si = np.unique(I[sac]); d = P[si] - O; r = np.linalg.norm(d, axis=1); d /= r[:, None]
    yer, isin, _ = yeni.ray.intersects_location(np.repeat(O[None], len(si), 0), d, multiple_hits=False)
    dis = np.zeros(len(si)); dis[isin] = np.linalg.norm(yer - O, axis=1)
    it = np.clip(dis + 0.002 - r, 0, 0.03) * (d[:, 1] > -0.75)
    P[si] += d * it[:, None]

kes = AYAR['kesim']
boyun_v = np.unique(I[eski_ten])
eksen = np.array([AYAR['x'], 0, np.median(P[boyun_v, 2]) if len(boyun_v) else 0.0])
# Adanın alt kenarı (boyun) eski boynun içine iner; aradaki deri yumuşakça uzar
acik_k = trimesh.Trimesh(V, F, process=False); ed = acik_k.edges[trimesh.grouping.group_rows(np.sort(acik_k.edges, 1), require_count=1)]
et_ = sparse.csgraph.connected_components(sparse.coo_matrix((np.ones(len(ed)), ed.T), shape=(len(V),) * 2))[1]
alt_v = max((np.unique(ed[et_[ed[:, 0]] == e]) for e in np.unique(et_[ed[:, 0]])), key=lambda i: np.ptp(V[i], axis=0).sum())
hed = V[alt_v].copy(); hed[:, 1] = np.minimum(hed[:, 1], kes - 0.030)
gerdan = (parlak > 0.34) & (kirmizi > 0.2) & (abs(merkez[:, 0] - AYAR['x']) < 0.12) & (merkez[:, 1] > kes - 0.09)      # göğse inen deri de sayılır
boyun_ten = (ten | gerdan) & (merkez[:, 1] < AYAR['cene'])
if boyun_ten.sum() > 8:
    em = trimesh.Trimesh(P, I[boyun_ten], process=False)
    b0 = np.c_[np.full(len(alt_v), eksen[0]), np.full(len(alt_v), kes - 0.026), np.full(len(alt_v), eksen[2])]
    d = V[alt_v] - b0; d[:, 1] = 0; ru = np.linalg.norm(d, axis=1); d /= ru[:, None]
    yer, isin, _ = em.ray.intersects_location(b0, d, multiple_hits=False)
    er = np.linalg.norm(yer - b0[isin], axis=1); iyi = (er > 0.035) & (er < 0.13); isin, er = isin[iyi], er[iyi]
    if len(isin) > 3:      # ışının boşa gittiği yönlerde komşu yönün yarıçapı
        aci = np.arctan2(d[:, 0], d[:, 2]); q = np.argsort(aci[isin])
        er = np.interp(aci, aci[isin][q], er[q], period=2 * np.pi); isin = np.arange(len(b0))
        t_ = np.linspace(-np.pi, np.pi, 73)[:-1]; e_ = ndimage.gaussian_filter1d(np.interp(t_, aci[np.argsort(aci)], er[np.argsort(aci)], period=2 * np.pi), 3, mode='wrap')
        er = np.interp(aci, t_, e_, period=2 * np.pi)
    hed[isin] = b0[isin] + d[isin] * (er - 0.002)[:, None]
    hed[:, 1] = np.minimum(V[alt_v, 1], kes - 0.030)
kay = np.zeros_like(V); kay[alt_v] = hed - V[alt_v]
sbt = (V[:, 1] > AYAR['cene'] + 0.045) | kulakta | ((V[:, 1] > AYAR['cene'] - 0.012) & (V[:, 2] > AYAR['on'] - 0.075))
ser = np.zeros(len(V), bool); ser[kul] = True; ser[alt_v] = False; ser &= ~sbt
for _ in range(300): kay[ser] = (yay @ kay)[ser]
for _ in range(8): kay = np.where((V[:, 1] < AYAR['cene'] + 0.012)[:, None] & ~np.isin(np.arange(len(V)), alt_v)[:, None], 0.4 * kay + 0.6 * (yay @ kay), kay)
V += kay

# ---------------------------------------------------------------- ışık gölgesi (köşe başına, saçla birlikte)
tam_m = trimesh.Trimesh(V, F, process=False)
VN = tam_m.vertex_normals.copy()
kul = np.unique(F)
engel = trimesh.util.concatenate([trimesh.Trimesh(V, F, process=False)] + ([trimesh.Trimesh(P, I[sac], process=False)] if sac.any() else []))
rng = np.random.default_rng(1); yon = rng.normal(size=(96, 3)); yon /= np.linalg.norm(yon, axis=1)[:, None]
ao = np.ones(len(V)); top = np.zeros(len(kul)); w = np.zeros(len(kul))
for q in yon:
    cs = VN[kul] @ q; g = cs > 0.05
    vur = engel.ray.intersects_any(V[kul][g] + VN[kul][g] * 0.0012, np.repeat(q[None], g.sum(), 0))
    top[g] += cs[g] * ~vur; w[g] += cs[g]
ao[kul] = top / np.maximum(w, 1e-3)

# ---------------------------------------------------------------- yüz dokusu (MakeHuman UV'sinin baş adası, 2 kat büyütülmüş)
ten_ad, ten_renk = AYAR['ten']
kaynak = Image.open(f'{MH}/skins/textures/{ten_ad}.png').convert('RGB')
Wk = kaynak.size[0]; U0, U1, V0, V1 = 0.635, 1.0, 0.14, 0.83
kirp = kaynak.crop((int(U0 * Wk), int((1 - V1) * Wk), Wk, int((1 - V0) * Wk)))
Q = 3000 / kirp.size[1]
kirp = kirp.resize((int(kirp.size[0] * Q), 3000), Image.LANCZOS)
doku = np.asarray(kirp).astype(np.float32) / 255
def uv_px(u): return np.stack([(u[..., 0] - U0) / (U1 - U0) * doku.shape[1], (V1 - u[..., 1]) / (V1 - V0) * doku.shape[0]], -1)

def tara(hedef_boy, px, deger):
    """Üçgenleri (piksel köşeleri px) tarar, köşe değerlerini aradeğerler: (sonuç, dolu)"""
    h, w = hedef_boy; s = np.zeros((h, w, deger.shape[-1]), np.float32); m = np.zeros((h, w), bool)
    for p, v in zip(px, deger):
        x0, y0 = np.floor(p.min(0)).astype(int).clip(0); x1, y1 = np.ceil(p.max(0)).astype(int) + 1
        x1, y1 = min(x1, w), min(y1, h)
        if x1 <= x0 or y1 <= y0: continue
        a, b, c = p; den = (b[1] - c[1]) * (a[0] - c[0]) + (c[0] - b[0]) * (a[1] - c[1])
        if abs(den) < 1e-9: continue
        X, Y = np.meshgrid(np.arange(x0, x1) + .5, np.arange(y0, y1) + .5)
        l0 = ((b[1] - c[1]) * (X - c[0]) + (c[0] - b[0]) * (Y - c[1])) / den
        l1 = ((c[1] - a[1]) * (X - c[0]) + (a[0] - c[0]) * (Y - c[1])) / den; l2 = 1 - l0 - l1
        ic = (l0 >= -0.01) & (l1 >= -0.01) & (l2 >= -0.01)
        s[y0:y1, x0:x1][ic] = (l0[..., None] * v[0] + l1[..., None] * v[1] + l2[..., None] * v[2])[ic]; m[y0:y1, x0:x1] |= ic
    return s, m
def doldur(s, m):
    i = ndimage.distance_transform_edt(~m, return_distances=False, return_indices=True)
    return s[i[0], i[1]]

AZ = 4   # yer, gölge gibi yumuşak alanlar dörtte bir boyda taranır
alan, dolu = tara((doku.shape[0] // AZ, doku.shape[1] // AZ), uv_px(U[FU]) / AZ, np.concatenate([V, ao[:, None], ortulu[:, None]], 1)[F])
alan = doldur(alan, dolu)
alan = np.stack([ndimage.zoom(alan[..., k], (doku.shape[0] / alan.shape[0], doku.shape[1] / alan.shape[1]), order=1) for k in range(5)], -1)
yer, golge, kapali = alan[..., :3], alan[..., 3], alan[..., 4]
X, Y, Zy = yer[..., 0] - AYAR['x'], yer[..., 1] - AYAR['goz'], yer[..., 2]     # göz hizasına göre (m)
CENE = AYAR['cene'] - AYAR['goz']

# Ten tonu: yanakların ortalaması istenen renge gelir; ayrıntı ve renk oynamaları kalır
yanak = (abs(abs(X) - 0.035) < 0.015) & (abs(Y + 0.035) < 0.015) & (Zy > AYAR['on'] - 0.06)
ort = doku[yanak].mean(0)
doku = np.clip(doku * (np.array(ten_renk) / ort), 0, 1)
gri = lambda a: a @ np.array([.3, .59, .11], np.float32)
rastgele = np.random.default_rng(7)
def gurultu(s):
    g = ndimage.gaussian_filter(rastgele.normal(size=doku.shape[:2]).astype(np.float32), s); return g / g.std()
def karis(maske, renk_, guc=1.0):
    global doku
    k = np.clip(maske * guc, 0, 1)[..., None]; doku = doku * (1 - k) + np.array(renk_, np.float32) * k
purur = np.full(doku.shape[:2], 0.62, np.float32)

if AYAR.get('cil'):
    b = np.clip(gurultu(4.5) - 1.75, 0, 1) * np.exp(-((Y + 0.03) / 0.022) ** 2) * (abs(X) < 0.06) * (Zy > AYAR['on'] - 0.07)
    karis(ndimage.gaussian_filter(b, 1), [.58, .32, .2], AYAR['cil'] * 1.6)
if AYAR.get('sakal'):
    guc, srenk, tur = AYAR['sakal']
    agiz = -0.68 * abs(CENE)
    g = yumusak(-0.045, -0.062, Y + 0.25 * np.clip(abs(X) - 0.03, 0, 1) * -1)      # yanakta kulağa doğru yükselir
    g *= yumusak(AYAR['on'] - 0.125, AYAR['on'] - 0.10, Zy) * yumusak(CENE - 0.03, CENE - 0.008, Y)
    if tur == 'keci': g *= np.maximum(yumusak(0.030, 0.018, abs(X)), 0.12)
    g *= 1 - np.exp(-(X / 0.021) ** 4 - ((Y - agiz) / 0.0085) ** 4)                  # dudaklar
    g *= 1 - np.exp(-(X / 0.008) ** 2 - ((Y - agiz - 0.013) / 0.005) ** 2) * 0.5
    kil = 0.86 + 0.14 * np.clip(gurultu((5, 1.2)), -1.5, 1.5)
    g = ndimage.gaussian_filter(g, 10)
    ton = np.clip(0.95 + 0.16 * gurultu((2, 7)), 0.5, 1.5)[..., None]
    k = np.clip(g * guc * kil, 0, 1)[..., None]
    doku = doku * (1 - k) + np.clip(np.array(srenk, np.float32) * ton, 0, 1) * k
    purur += 0.2 * k[..., 0]
if AYAR.get('yara'):
    (ax, ay), (bx, by), guc = AYAR['yara']
    t = np.clip(((X - ax) * (bx - ax) + (Y - ay) * (by - ay)) / ((bx - ax) ** 2 + (by - ay) ** 2), 0, 1)
    egri = 0.002 * np.sin(t * 9)
    uz = np.hypot(X - ax - t * (bx - ax) - egri, Y - ay - t * (by - ay)) + (Zy < AYAR['on'] - 0.09)
    goz_disi = 1 - np.exp(-((Y + 0.001) / 0.010) ** 4)
    inc = np.sin(np.pi * np.clip(t, 0.03, 0.97)) ** 0.5
    YARA = np.exp(-(uz / (0.0021 * inc)) ** 2) * goz_disi * guc
    karis(np.exp(-(uz / (0.0045 * inc)) ** 2) * goz_disi, np.array(ten_renk) * [.82, .55, .52], 0.55 * guc)
    karis(YARA, np.clip(np.array(ten_renk) * [1.12, 1.02, 1.0], 0, 1), 0.7)

# Saç dibi: saçın altında kalan kafatası saç renginde (aradan ten görünmez)
saclar = c[sac] if sac.any() else np.array([[.12, .09, .07]])
sac_r = np.array(AYAR['sac_rengi'] or np.median(saclar, 0))
alin = AYAR.get('sac_cizgisi', 0.056)      # göz hizasından yüksekliği (m)
kisa = AYAR['sac'] == 'yok'      # çok kısa kesilmiş saç yalnız dokudadır
ctr = kisa * yumusak(alin - 0.004, alin + 0.004, Y - 0.012 * np.cos(X / 0.03) + 0.45 * np.clip(AYAR['on'] - 0.045 - Zy, 0, 0.2) + np.clip(abs(X) - 0.045, 0, 1) * 0.2)
kulak_ustu = yumusak(AYAR['on'] - 0.088, AYAR['on'] - 0.10, Zy) * yumusak(-0.035, -0.02, Y + 0.25 * np.clip(AYAR['on'] - 0.12 - Zy, 0, .1))
m = np.maximum(ctr, kulak_ustu)
kul_uv = np.zeros(len(V)); kul_uv[kulak_i] = 1
ku, kd = tara((doku.shape[0] // AZ, doku.shape[1] // AZ), uv_px(U[FU]) / AZ, kul_uv[:, None][F])
ku = ndimage.zoom(ndimage.gaussian_filter(ku[..., 0], 1), (doku.shape[0] / ku.shape[0], doku.shape[1] / ku.shape[1]), order=1)
m = ndimage.gaussian_filter(m, 5) * (1 - np.clip(ku * 1.5, 0, 1)) * ((0.86 if kisa else 0.95) + (0.10 if kisa else 0.05) * np.clip(gurultu(1.6), -1.5, 1.4))
karis(m, sac_r * (1 if kisa else 0.8), 1.0); purur += 0.2 * m
if not kisa: karis(yumusak(0.35, 0.8, ndimage.gaussian_filter(kapali, 14)) * (1 - np.clip(ku * 1.5, 0, 1)), sac_r * AYAR.get('sac_dibi', 0.7))

# Kaşlar: kaş yüzeyi başa izdüşürülüp dokuya işlenir
kf, kfu = ucgenle(kas_q['fvert'], kas_q['fuvs'])
_, _, ti = trimesh.proximity.closest_point(tam_m, kas_P)
kp = trimesh.proximity.closest_point(tam_m, kas_P)[0]
bar = trimesh.triangles.points_to_barycentric(V[F[ti]], kp)
kuv = (U[FU[ti]] * bar[..., None]).sum(1)
kr = Image.open(f'{MH}/eyebrows/eyebrow{kas_no:03d}/eyebrow{kas_no:03d}.png').convert('RGBA').resize((1024, 1024), Image.LANCZOS)
ka = np.asarray(kr)[..., 3].astype(np.float32) / 255
px = uv_px(kuv[kf]); ok = np.ptp(px, axis=1).max(1) < 400
s, m = tara(doku.shape[:2], px[ok], kas_q['texco'][kfu][ok])
al = np.where(m, ka[np.clip(((1 - s[..., 1]) * 1024).astype(int), 0, 1023), np.clip((s[..., 0] * 1024).astype(int), 0, 1023)], 0)
if AYAR.get('yara'): al = al * (1 - np.clip(YARA * 1.5, 0, 1))
al = ndimage.gaussian_filter(al, 1.2)
karis(al, AYAR['kas_rengi'], 1.25 * kas_guc)
karis(ndimage.gaussian_filter(al, 6), AYAR['kas_rengi'], 0.7 * kas_guc)      # uzaktan da seçilsin
purur += 0.15 * al

# Kirpik ve göz çevresi: göz kenarındaki deri koyulaşır
gm = [goz_P[goz_P[:, 0] > AYAR['x']].mean(0), goz_P[goz_P[:, 0] < AYAR['x']].mean(0)]
kenar = trimesh.Trimesh(V, F, process=False)
acik = trimesh.grouping.group_rows(np.sort(kenar.edges, 1), require_count=1)
ak = np.unique(kenar.edges[acik]); ak = ak[(np.min([np.linalg.norm(V[ak] - g, axis=1) for g in gm], 0) < 0.03)]
if len(ak):
    uz, _ = cKDTree(V[ak]).query(yer.reshape(-1, 3)[::1]); uz = uz.reshape(doku.shape[:2])
    ust = yumusak(-0.004, 0.003, Y - 0.0)
    karis(np.exp(-(uz / 0.0022) ** 2) * (0.5 + 0.5 * ust), [.07, .045, .04], 1.0)
    karis(np.exp(-(uz / 0.008) ** 2), np.array(ten_renk) * [.55, .45, .45], 0.5)

# Boyun, gövdede kalan eski derinin rengine geçer
if eski_ten.sum() > 8:
    yakin = eski_ten & (merkez[:, 1] > kes - 0.04)
    eski_r = np.median(c[yakin if yakin.sum() > 3 else eski_ten], 0)
    k = yumusak(kes + 0.035, kes + 0.002, yer[..., 1])[..., None]
    alt = (yer[..., 1] < kes + 0.05) & (abs(X) < 0.08)
    doku = doku * (1 - k) + np.clip(doku * (eski_r / np.maximum(doku[alt].mean(0), .05)), 0, 1) * k
doku = np.clip(doku * (0.5 + 0.5 * np.clip(ndimage.gaussian_filter(golge, 3) * 1.25, 0, 1))[..., None], 0, 1)   # kıvrımlar okunsun

# Kabartma: gözenek ve kırışıklar dokunun ince ayrıntısından
yk = gri(doku); yk = ndimage.gaussian_filter(yk, 1.5) - ndimage.gaussian_filter(yk, 22)
if AYAR.get('yara'): yk = yk - 0.10 * YARA
gx, gy = ndimage.sobel(yk, 1) / 8, ndimage.sobel(yk, 0) / 8
nr = np.stack([-gx * 9, -gy * 9, np.ones_like(gx)], -1)          # MH pikselinde; aşağıda şeridin eksenlerine döner

# ---------------------------------------------------------------- şerit: ada 90 derece döner, yüzün payı büyütülür
def egri(yogun, N=2048):
    x = (np.arange(N) + .5) / N; y = np.cumsum(ndimage.gaussian_filter1d(yogun(x), N / 40, mode='nearest')); return np.r_[0, x + .5 / N], np.r_[0, y / y[-1]]
ax_, ay_ = egri(lambda a: np.where(abs(a - .5) < 0.15, 2.4, np.where(abs(a - .5) < 0.24, 1.3, 0.55)))    # kulaktan kulağa
bx_, by_ = egri(lambda b: np.where((b > .42) & (b < .87), 1.5, np.where(b > .87, .8, .6)))                # tepeden boyna
def serit_uv(u):
    a = (V1 - u[..., 1]) / (V1 - V0); b = (u[..., 0] - U0) / (U1 - U0)
    return np.stack([np.interp(a, ax_, ay_) * (1 - GOZ_PAY), np.interp(b, bx_, by_)], -1)
def seride(kaynak_, w, h):
    s = 2; x = (np.arange(w * s) + .5) / (w * s) / (1 - GOZ_PAY); y = (np.arange(h * s) + .5) / (h * s)
    a = np.interp(x.clip(0, 1), ay_, ax_) * kaynak_.shape[0]; b = np.interp(y, by_, bx_) * kaynak_.shape[1]
    A, B = np.meshgrid(a, b); k3 = kaynak_ if kaynak_.ndim == 3 else kaynak_[..., None]
    o = np.stack([ndimage.map_coordinates(k3[..., k], [A - .5, B - .5], order=1, mode='nearest') for k in range(k3.shape[-1])], -1)
    return o.reshape(h, s, w, s, -1).mean((1, 3))
W = renk.size[0]; Hs = int(W * SERIT) if W <= 1024 else 512
SH = lambda w: int(round(Hs * w / W))
rs = seride(doku, W, Hs)
gozr = Image.open(f"{MH}/eyes/materials/{AYAR['goz_rengi']}_eye.png").convert('RGB')
ge = int(W * GOZ_PAY) - 4
gozd = np.asarray(gozr.resize((ge, ge), Image.LANCZOS)).astype(np.float32) / 255
rs[4:4 + ge, W - ge:W] = np.clip(gozd * 0.66, 0, 1)

# ---------------------------------------------------------------- saçı boya
if AYAR['sac_rengi'] and sac.any():
    h, w = R.shape[:2]
    boya = sac | (np.isin(np.arange(len(I)), np.where(~sil & ~ten & boyunda & (merkez[:, 1] > AYAR.get('sac_alt', 9)))[0]))
    # Boyna ve gövdeye bağlı saç uçları: boyalı saçtan kenar kenar yayılır, saçın kendi rengindeki üçgenlerde kalır
    saca_benzer = (sari < AYAR.get('sac_taskin_sari', 0.16)) & (parlak > 0.3) & (c[:, 0] >= c[:, 1]) if AYAR['sac'] == 'acik' else (parlak < 0.36) & (sari > np.where(merkez[:, 1] > AYAR['cene'] - 0.02, 0.0, 0.12))
    aday = ~sil & ~ten & saca_benzer & (merkez[:, 1] > AYAR.get('sac_taskin', AYAR['cene'] - 0.05)) & (abs(merkez[:, 0] - AYAR['x']) < 0.13)
    KK = (M @ M.T >= 2).astype(np.float32)
    for _ in range(25): boya |= aday & (KK @ boya.astype(np.float32) > 0)
    mk = Image.new('L', (w, h)); dr = ImageDraw.Draw(mk)
    for q in uv[I[boya]]: dr.polygon([tuple(x) for x in q * [w, h]], fill=255, outline=255)
    mk = np.asarray(mk.filter(ImageFilter.MaxFilter(3))).astype(np.float32)[..., None] / 255
    L = gri(R); o = np.median(L[mk[..., 0] > 0]); ton = np.clip(L / o, 0.25, 1.9) ** AYAR.get('sac_kontrast', 1.0)
    R = R * (1 - mk) + np.clip(np.array(AYAR['sac_rengi'], np.float32) * ton[..., None], 0, 1) * mk

# ---------------------------------------------------------------- üçgen azaltma (Blender)
import bpy
# Saçın iyice altında kalan kafatası çizilmez
gizli = ortulu.copy()
for _ in range(2): gizli = np.minimum(gizli, (yay @ gizli) > 0.99) * (V[:, 1] > AYAR['goz'] + 0.01)
F2 = ~(gizli[F] > 0.5).all(1) if AYAR['sac'] != 'yok' else np.ones(len(F), bool)
F, FU = F[F2], FU[F2]
bpy.ops.wm.read_factory_settings(use_empty=True)
kul, ters = np.unique(F, return_inverse=True)
me = bpy.data.meshes.new('bas'); me.from_pydata(V[kul].tolist(), [], ters.reshape(-1, 3).tolist())
ul = me.uv_layers.new(name='uv'); ul.data.foreach_set('uv', serit_uv(U[FU]).reshape(-1).astype(np.float32))
ob = bpy.data.objects.new('bas', me); bpy.context.scene.collection.objects.link(ob); bpy.context.view_layer.objects.active = ob; ob.select_set(True)
if AYAR['sac'] == 'yok': UCGEN += 300
onem = np.exp(-(((V[kul, 0] - AYAR['x']) / 0.05) ** 4)) * yumusak(AYAR['on'] - 0.075, AYAR['on'] - 0.04, V[kul, 2]) * yumusak(AYAR['cene'] - 0.01, AYAR['cene'] + 0.005, V[kul, 1]) * yumusak(AYAR['goz'] + .035, AYAR['goz'] + .02, V[kul, 1])
vg = ob.vertex_groups.new(name='az')
for i, w_ in enumerate(np.clip(1 - 0.97 * onem - 0.35 * kulakta[kul] - (0.45 if AYAR['sac'] == 'yok' else 0), 0.02, 1)): vg.add([i], float(w_), 'REPLACE')
if len(F) > UCGEN:
    md = ob.modifiers.new('d', 'DECIMATE'); md.ratio = UCGEN / len(F); md.use_collapse_triangulate = True; md.vertex_group = 'az'; md.vertex_group_factor = 1.0
    bpy.ops.object.modifier_apply(modifier='d')
me = ob.data; me.calc_loop_triangles()
yP = np.array([v.co for v in me.vertices]); yT = np.array([t.vertices for t in me.loop_triangles]); yL = np.array([t.loops for t in me.loop_triangles])
yU = np.empty(len(me.loops) * 2, np.float32); me.uv_layers[0].data.foreach_get('uv', yU); yU = yU.reshape(-1, 2)
kose, yI = np.unique(np.concatenate([yT.reshape(-1, 1), np.round(yU[yL.ravel()] * 8192)], 1), axis=0, return_inverse=True)
yI = yI.reshape(-1, 3); bP = yP[kose[:, 0].astype(int)]; bU = kose[:, 1:] / 8192
yk_p, _, ti = trimesh.proximity.closest_point(tam_m, bP)
bar = np.clip(trimesh.triangles.points_to_barycentric(tam_m.triangles[ti], yk_p), 0, 1)
bN = (VN[tam_m.faces[ti]] * bar[..., None]).sum(1); bN /= np.linalg.norm(bN, axis=1)[:, None]

# Gözler: yalnız öne bakan yarı
gf, gfu = ucgenle(goz_q['fvert'], goz_q['fuvs'])
gt = trimesh.Trimesh(goz_P, gf, process=False)
g_on = (gt.vertex_normals[gf][..., 2] > 0.25).all(1)
gf, gfu = gf[g_on], gfu[g_on]
gk, gI = np.unique(np.stack([gf.ravel(), gfu.ravel()], 1), axis=0, return_inverse=True)
gP, gN = goz_P[gk[:, 0]], gt.vertex_normals[gk[:, 0]]
gU = goz_q['texco'][gk[:, 1]] % 1
gU = np.stack([(W - ge + gU[:, 0] * ge) / W, (4 + (1 - gU[:, 1]) * ge) / Hs], -1)
yaP, yaN, yaU = np.concatenate([bP, gP]), np.concatenate([bN, gN]), np.concatenate([bU, gU])
yaI = np.concatenate([yI, gI.reshape(-1, 3) + len(bP)])

# Kemik ağırlıkları: baş tamamen Head; boyunda eski derinin ağırlığına geçer
yaJ = np.zeros((len(yaP), 4), int); yaW = np.zeros((len(yaP), 4), np.float32)
yog = np.zeros((len(yaP), len(KEMIK)), np.float32); yog[:, BAS] = 1
if ten.sum():
    tv = np.unique(I[ten]); tv = tv[P[tv, 1] < AYAR['cene'] + 0.02] if (P[tv, 1] < AYAR['cene'] + 0.02).sum() > 6 else tv
    _, yk_ = cKDTree(P[tv]).query(yaP, k=4)
    eskiy = np.zeros((len(P), len(KEMIK)), np.float32)
    for k in range(4): eskiy[np.arange(len(P)), G['JOINTS_0'][:, k]] += G['WEIGHTS_0'][:, k]
    t = yumusak(AYAR['cene'] - 0.012, AYAR['cene'] - 0.045, yaP[:, 1] - 0.35 * np.clip(AYAR['on'] - 0.09 - yaP[:, 2], 0, .06))[:, None]
    yog = yog * (1 - t) + eskiy[tv[yk_]].mean(1) * t
sira = np.argsort(-yog, 1)[:, :4]
yaJ, yaW = sira, np.take_along_axis(yog, sira, 1); yaW /= yaW.sum(1, keepdims=True)

# ---------------------------------------------------------------- birleştir ve yaz
OR = W / (W + Hs)
kal = I[~sil]; ku, ki = np.unique(kal, return_inverse=True)
def ek(a, b, tip): return np.concatenate([a[ku], b]).astype(tip)
eU = uv.copy(); eU[:, 1] = np.clip(eU[:, 1], 0, 1) * OR
yaU = np.stack([yaU[:, 0], OR + yaU[:, 1] * (1 - OR)], -1)
yeni = {'POSITION': ek(P, yaP, '<f4'), 'NORMAL': ek(G['NORMAL'], yaN, '<f4'), 'TEXCOORD_0': ek(eU, yaU, '<f4'),
        'JOINTS_0': ek(G['JOINTS_0'], yaJ, 'u1'), 'WEIGHTS_0': ek(G['WEIGHTS_0'], yaW, '<f4')}
yeni_i = np.concatenate([ki.reshape(-1, 3), yaI + len(ku)])
print('  üçgen', len(I), '->', len(yeni_i), '(yeni baş', len(yaI), ') köşe', len(P), '->', len(yeni['POSITION']))

def ust_uste(im, alt, dolgu=None):
    w = im.size[0]; r = Image.new('RGB', (w, w + alt.shape[0])); r.paste(im, (0, 0))
    r.paste(Image.fromarray((np.clip(alt, 0, 1) * 255 + .5).astype(np.uint8)), (0, w)); return r
Wn, Wo = kabartma.size[0], orm.size[0]
ns = seride(np.stack([nr[..., 1], -nr[..., 0], nr[..., 2]], -1), Wn, SH(Wn))    # ada dönünce: şerit x'i = MH satırı, y'si = MH sütunu
ns /= np.linalg.norm(ns, axis=-1, keepdims=True); gw = int(Wn * GOZ_PAY) + 2; ns[:, Wn - gw:] = [0, 0, 1]
os_ = seride(np.stack([np.clip(golge * 1.2, 0, 1), np.clip(purur, 0, 1), np.zeros_like(golge)], -1), Wo, SH(Wo)); gw = int(Wo * GOZ_PAY) + 2; os_[:, Wo - gw:] = [1, 0.28, 0]
def jpg(im, q):
    b = io.BytesIO(); im.save(b, 'JPEG', quality=q, subsampling=0); return b.getvalue()
gorseller = {gorsel_no[0]: jpg(ust_uste(Image.fromarray((np.clip(R, 0, 1) * 255 + .5).astype(np.uint8)), rs), 90),
             gorsel_no[1]: jpg(ust_uste(kabartma, ns * .5 + .5), 92), gorsel_no[2]: jpg(ust_uste(orm, os_), 88)}
if opt.get('doku'): ust_uste(renk, rs).save(opt['doku'])
yeni_bv = {}
for k, i in prim['attributes'].items():
    a = J['accessors'][i]; x = yeni[k]; a['count'] = len(x); a['componentType'] = {'u1': 5121}.get(x.dtype.str.strip('|<'), 5126); a.pop('byteOffset', None)
    if k == 'POSITION': a['min'], a['max'] = x.min(0).tolist(), x.max(0).tolist()
    yeni_bv[a['bufferView']] = x.tobytes()
a = J['accessors'][prim['indices']]; a['count'] = yeni_i.size; a['componentType'] = 5123 if len(yeni['POSITION']) < 65535 else 5125; a.pop('byteOffset', None)
for s in ('min', 'max'): a.pop(s, None)
yeni_bv[a['bufferView']] = yeni_i.astype('<u2' if a['componentType'] == 5123 else '<u4').tobytes()
for i, b in gorseller.items(): yeni_bv[J['images'][i]['bufferView']] = b
kullanim = [a['bufferView'] for a in J['accessors']]; assert all(kullanim.count(b) <= 1 for b in yeni_bv), 'ortak bufferView'
cik = bytearray()
for i, bv in enumerate(J['bufferViews']):
    while len(cik) % 4: cik.append(0)
    v = yeni_bv.get(i) or BIN[bv.get('byteOffset', 0):bv.get('byteOffset', 0) + bv['byteLength']]
    bv['byteOffset'], bv['byteLength'] = len(cik), len(v); cik.extend(v)
while len(cik) % 4: cik.append(0)
J['buffers'][0]['byteLength'] = len(cik)
js = json.dumps(J, separators=(',', ':'), ensure_ascii=False).encode(); js += b' ' * (-len(js) % 4)
with open(CIKTI, 'wb') as f:
    f.write(struct.pack('<4sII', b'glTF', 2, 28 + len(js) + len(cik)) + struct.pack('<II', len(js), 0x4E4F534A) + js + struct.pack('<II', len(cik), 0x004E4942) + cik)
print('  YAZILDI', CIKTI, os.path.getsize(CIKTI) // 1024, 'KB')
