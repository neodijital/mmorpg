# Ana harita + kale + anıt: Meshy haritası (zemin), Meshy kalesi (surlar, şehir) ve anıt tek bir oyun haritası olur.
# OKU.md → "Kale ve ana harita (kale_kur.py)".
#
#   python kale_kur.py -- <ayar.json> <cikti_klasoru>
#
# Önce üç model ada_hazirla.py ile küçültülür (metre ölçeğinde, ortası 0,0, en alt z = 0; nesne adı "Ada").
# Ayar dosyası (örnek: vadi.json) yerleri "kale planı" koordinatında verir: kalenin ortası 0,0; x doğu, y plan-kuzey
# (mini haritada yukarı). Oyunda: x_oyun = kale_x + x, z_oyun = kale_z - y.
#
# Yapılanlar:
#   1. Zemin: şehrin yeri (modelde sehir_model) oyunda kale_oyun'a gelir, yükseklik 0; duz_yaricap içi dümdüz.
#      Kalenin zemininin altında kalan zemin üçgenleri silinir (üst üste binmesin).
#   2. Kale: döndürülür, büyük şato (sil) silinir, surlarda kapı açılır (iki kule arası; kule yoksa bir kule kopyalanır),
#      arsaların taş kenarları "duzle" dikdörtgenlerinde yere yatırılır (pazar tezgâhları düz zeminde dursun).
#   3. Anıt şatonun yerine konur (bahçe seviyesi yerde, merdiveni şehre bakar).
#   4. Şehir yapıları (Doga/Sehir/Yapi/*.glb: ev, dükkân, han, çeşme, heykel) arsalara/meydanlara konur.
#   5. Yükseklik haritası (2 m) hepsinden: duvarlar, binalar, ağaçlar dik olduğu için kendiliğinden yürünemez.
#      Doğuş noktasından yürünerek ulaşılamayan her yer kapalı (sunucu ve istemci aynı .ada dosyasını okur).
# Çıktı: <ad>.glb (zemin, 128 m parçalar), <ad>_kale.glb (kale 64 m parçalar + anıt + yapılar), <ad>.ada,
#        <ad>_harita.jpg (mini harita), <ad>_fener.json (fener direkleri: x, z, yön), <ad>_plan.png (yürünebilir yerler).
import bpy, bmesh, sys, json, math, struct, os
import numpy as np
from mathutils import Vector, Matrix
from mathutils.bvhtree import BVHTree
from collections import deque

a = sys.argv[sys.argv.index('--') + 1:]
cfg = json.load(open(a[0])); outdir = a[1]
base = os.path.dirname(os.path.abspath(a[0]))
def P(p): return p if os.path.isabs(p) else os.path.normpath(os.path.join(base, p))
name = cfg['ad']; SIZE = float(cfg.get('boyut', 1024)); CELL = 2.0
CX, CZ = cfg['kale_oyun']; SMX, SMY = cfg['sehir_model']
GROUND = 0.05  # kale zemini (zemin modelinin hemen üstü)

bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene

def load(blend, newname):
    with bpy.data.libraries.load(P(blend), link=False) as (src, dst):
        dst.objects = ['Ada']
    o = dst.objects[0]; o.name = newname; o.data.name = newname
    sc.collection.objects.link(o)
    return o

def bvh_of(o):
    # Mesh'in şu anki köşelerinden (depsgraph önbelleği eski kalabilir), dünya koordinatında.
    mw = o.matrix_world
    return BVHTree.FromPolygons([mw @ v.co for v in o.data.vertices], [list(p.vertices) for p in o.data.polygons])

def coords(me):
    co = np.empty(len(me.vertices) * 3, dtype=np.float64); me.vertices.foreach_get('co', co); return co.reshape(-1, 3)

def setco(me, co):
    me.vertices.foreach_set('co', co.astype(np.float32).ravel()); me.update()

def face_centers(me):
    co = coords(me)
    li = np.empty(len(me.loops), dtype=np.int64); me.loops.foreach_get('vertex_index', li)
    ls = np.empty(len(me.polygons), dtype=np.int64); me.polygons.foreach_get('loop_start', ls)
    lt = np.empty(len(me.polygons), dtype=np.int64); me.polygons.foreach_get('loop_total', lt)
    sums = np.add.reduceat(co[li], ls, axis=0)
    return sums / lt[:, None]

def delete_faces(o, mask):
    idx = set(np.nonzero(mask)[0].tolist())
    if not idx: return 0
    bm = bmesh.new(); bm.from_mesh(o.data); bm.faces.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[bm.faces[i] for i in idx], context='FACES')
    bm.to_mesh(o.data); bm.free(); o.data.update()
    return len(idx)

def ground_level(o):
    # Yürünen zemin: üstten 1 m'de bir ışın, en kalabalık yükseklik (20 cm'lik kutular; alanla ağırlıklı).
    bv = bvh_of(o)
    c = coords(o.data); zs = []
    for x in np.arange(c[:, 0].min(), c[:, 0].max(), 1.0):
        for y in np.arange(c[:, 1].min(), c[:, 1].max(), 1.0):
            h = bv.ray_cast(Vector((x, y, 1000)), Vector((0, 0, -1)))
            if h[0] is not None: zs.append(h[0].z)
    zs = np.array(zs)
    h, e = np.histogram(zs, bins=np.arange(zs.min(), zs.min() + 8, 0.2))
    return float(e[np.argmax(h)] + 0.1)

def to_game(xy):  # plan (x, y) → Blender (oyun_x, -oyun_z)
    return np.stack([CX + xy[:, 0], -(CZ - xy[:, 1])], 1)

def rot2(xy, deg):
    t = math.radians(deg); c, s = math.cos(t), math.sin(t)
    return np.stack([xy[:, 0] * c - xy[:, 1] * s, xy[:, 0] * s + xy[:, 1] * c], 1)

# ---------------------------------------------------------------- 2. Kale (plan koordinatında düzenlenir)
K = cfg['kale']
kale = load(K['blend'], 'Kale')
me = kale.data
co = coords(me)
co[:, :2] *= K.get('olcek', 1.0); co[:, 2] *= K.get('olcek', 1.0)
co[:, :2] = rot2(co[:, :2], K['donus'])
setco(me, co)
g0 = ground_level(kale); co[:, 2] -= g0      # kale zemini = 0 (sonra GROUND)
setco(me, co)
print('kale zemini', round(g0, 2))
bvhK = bvh_of(kale)

def hgrid(bvh, x0, y0, x1, y1, step):
    xs = np.arange(x0, x1 + 1e-6, step); ys = np.arange(y0, y1 + 1e-6, step)
    H = np.full((len(ys), len(xs)), np.nan)
    for j, y in enumerate(ys):
        for i, x in enumerate(xs):
            h = bvh.ray_cast(Vector((x, y, 500)), Vector((0, 0, -1)))
            if h[0] is not None: H[j, i] = h[0].z
    return xs, ys, H

def wall_r(ang_deg):  # surun dış yarıçapı (plan): o yönde en dıştaki > 3 m yükseklik
    d = np.array([math.cos(math.radians(ang_deg)), math.sin(math.radians(ang_deg))])
    for r in np.arange(125, 40, -0.25):
        h = bvhK.ray_cast(Vector((d[0] * r, d[1] * r, 500)), Vector((0, 0, -1)))
        if h[0] is not None and h[0].z > 3: return r
    return None

fc = face_centers(me)
ang = np.degrees(np.arctan2(fc[:, 1], fc[:, 0])) % 360
rad = np.hypot(fc[:, 0], fc[:, 1])
kill = np.zeros(len(fc), bool)

# 2a. Büyük şato: tohum noktasından başlayıp yerden 1,5 m'den yüksek bitişik bölge (+ kenar payı), surlar hariç.
S = K['sil']
sx, sy, H = hgrid(bvhK, S['merkez'][0] - 60, S['merkez'][1] - 60, S['merkez'][0] + 60, S['merkez'][1] + 60, 0.5)
hi = np.nan_to_num(H, nan=-9) > S.get('esik', 1.5)
from scipy import ndimage
lab, _ = ndimage.label(hi)
j0 = int(round((S['merkez'][1] - sy[0]) / 0.5)); i0 = int(round((S['merkez'][0] - sx[0]) / 0.5))
core = lab == lab[j0, i0]
keepmask = ndimage.binary_dilation(core, iterations=int(S.get('pay', 4.0) / 0.5))
ii = np.clip(np.round((fc[:, 0] - sx[0]) / 0.5).astype(int), 0, len(sx) - 1)
jj = np.clip(np.round((fc[:, 1] - sy[0]) / 0.5).astype(int), 0, len(sy) - 1)
inbox = (fc[:, 0] >= sx[0]) & (fc[:, 0] <= sx[-1]) & (fc[:, 1] >= sy[0]) & (fc[:, 1] <= sy[-1])
wallr = {d: wall_r(d) for d in range(0, 360, 2)}
wr = np.array([wallr[int(x // 2 * 2) % 360] or 999 for x in ang])
kill |= inbox & (keepmask[jj, ii] & (fc[:, 2] > 0.4) | core[jj, ii]) & (rad < wr - S.get('sur_payi', 7.0))
print('şato silindi:', int(kill.sum()), 'üçgen')

# 2b. Kapılar: surda 'aci' yönünde 'genislik' m'lik açıklık. Açıklığın iki yanına kaynak kulenin kopyası konur;
# sur, kulenin ortasına kadar silinir (kesik ucu kulenin içinde kalır, dışarıdan görünmez).
KS = np.array(K['kule_kaynak'], float); kr, kd = K.get('kule_yari', 4.4), K.get('kule_derin', 6.0)
ka = math.atan2(KS[1], KS[0]); ku = np.array([math.cos(ka), math.sin(ka)]); kt = np.array([-ku[1], ku[0]])
rel_ = fc[:, :2] - KS
ktop, kh = K.get('kule_ust_yari', 4.4), K.get('sur_boy', 11.0)
tsel = (np.abs(rel_ @ kt) < np.where(fc[:, 2] > kh, ktop, kr)) & (np.abs(rel_ @ ku) < kd) & (fc[:, 2] > -0.5)
k_off = wall_r(math.degrees(ka) % 360) - np.hypot(*KS)   # kulenin sur dış yüzüne göre yeri
tower_faces = np.nonzero(tsel)[0]
# Kulenin sura bitişik yanlarında yüz yok (içi boş görünür): kapıya bakan yana, kulenin dış yüzünden bir şerit
# 90° döndürülüp konur.
front = (rel_ @ ku)[tsel].max()
_fz = tsel & ((rel_ @ ku) > front - 1.0) & (fc[:, 2] > 2) & (fc[:, 2] < 9)
print('kule ön yüz', round(front, 2), 'yarı genişlik', np.percentile(np.abs(rel_ @ kt)[_fz], [50, 90, 99]).round(2), 'arka', round((rel_ @ ku)[tsel].min(), 2))
facade = np.nonzero(tsel & ((rel_ @ ku) > front - 1.6) & (np.abs(rel_ @ kt) < 2.4) & (fc[:, 2] < kh))[0]
extra = []
for g in K['kapilar']:
    ga_ = g['aci']; W = g.get('genislik', 12.0)
    rw = wall_r(ga_)
    rc = rw - k_off
    dt = W / 2 + kr - 0.4                        # kule ortasının kapı ortasına uzaklığı (sur boyunca)
    u = np.array([math.cos(math.radians(ga_)), math.sin(math.radians(ga_))]); t_ = np.array([-u[1], u[0]])
    along = fc[:, :2] @ t_; radial = fc[:, :2] @ u
    cut = (np.abs(along) < dt) & (radial > rw - g.get('ic', 9.0)) & (radial < rw + 6) & (fc[:, 2] > 0.3)
    # eşikteki sur tabanı (alçak taş kırıntıları) da gitsin: geçit düz zemin olsun
    cut |= (np.abs(along) < W / 2) & (radial > rw - 4.5) & (radial < rw + 6)
    kill |= cut
    for sg in (-1, 1):
        # kulenin hedef yeri: açısı
        tgt = u * rc + t_ * sg * dt
        da = math.degrees(math.atan2(tgt[1], tgt[0])) - math.degrees(ka)
        extra.append((tower_faces, da, tgt, 0))
        extra.append((facade, da, tgt, 90 if sg < 0 else -90))
    print('kapı', g.get('ad', ''), 'açıldı:', int(cut.sum()), 'üçgen')

# Kopya kuleleri ayrı nesne olarak çıkar (silmeden önce).
copies = []
for idxs, da, tgt, spin in extra:
    bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table()
    keepset = set(idxs.tolist())
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.index not in keepset], context='FACES')
    nm = bpy.data.meshes.new('KuleKopya'); bm.to_mesh(nm); bm.free()
    c2 = coords(nm)
    c2[:, :2] -= KS
    if spin:  # kulenin kendi ekseni çevresinde (kaynak çerçevesinde)
        c2[:, :2] = rot2(rot2(c2[:, :2], -math.degrees(ka)), spin)
        # şerit kulenin yan yüzüne (t = ±kr) ve surun kesitinin hizasına (dış yüzden 2 m içeri) gelsin
        c2[:, 1] += (front - kr) * (1 if spin < 0 else -1)
        c2[:, 0] += k_off - 2.0
        c2[:, :2] = rot2(c2[:, :2], math.degrees(ka))
    c2[:, :2] = rot2(c2[:, :2], da)
    c2[:, :2] += tgt
    setco(nm, c2); copies.append(nm)
delete_faces(kale, kill)
if copies:
    bm = bmesh.new(); bm.from_mesh(me)
    for nm in copies: bm.from_mesh(nm)
    bm.to_mesh(me); bm.free(); me.update()
# 2c. Arsaların kenarlarını yere yatır (dikdörtgenlerde, yerden 'en_fazla' m'den alçak her şey).
co = coords(me)
fz = {}
for r in K.get('duzle', []):
    x0, y0, x1, y1 = r['alan']; mx = r.get('en_fazla', 2.2)
    inr = (co[:, 0] >= x0) & (co[:, 0] <= x1) & (co[:, 1] >= y0) & (co[:, 1] <= y1)
    # bir köşe, değdiği her yüz alçaksa yatırılır (ağaç gövdesi gibi yüksek şeylerin parçası değilse)
    low = np.ones(len(co), bool)
    for p in me.polygons:
        vs = p.vertices
        if max(co[v, 2] for v in vs) > mx:
            for v in vs: low[v] = False
    sel = inr & low & (co[:, 2] > 0.05)
    co[sel, 2] = 0.0
    print('düzlenen köşe', int(sel.sum()))
co[:, 2] += GROUND
xy = to_game(co[:, :2]); co[:, 0], co[:, 1] = xy[:, 0], xy[:, 1]
setco(me, co)
for p in me.polygons: p.use_smooth = True

# ---------------------------------------------------------------- 3. Anıt
A_ = cfg['anit']
anit = load(A_['blend'], 'Anit')
co = coords(anit.data)
co *= A_.get('olcek', 1.0)
co[:, :2] = rot2(co[:, :2], A_['donus'])
setco(anit.data, co)
ga = ground_level(anit); co[:, 2] += -ga + GROUND + A_.get('yukseklik', 0.0)
co[:, :2] += np.array(A_['merkez'])
xy = to_game(co[:, :2]); co[:, 0], co[:, 1] = xy[:, 0], xy[:, 1]
setco(anit.data, co)
for p in anit.data.polygons: p.use_smooth = True
print('anıt bahçe seviyesi', round(ga, 2))

# ---------------------------------------------------------------- 4. Şehir yapıları
ydir = P(cfg['yapi_klasoru'])
protos = {}
yapilar = []
for y in cfg.get('yapilar', []):
    m = y['model']
    if m not in protos:
        before = set(bpy.data.objects)
        bpy.ops.import_scene.gltf(filepath=os.path.join(ydir, m + '.glb'))
        objs = [o for o in bpy.data.objects if o not in before]
        meshes = [o for o in objs if o.type == 'MESH']
        # tek mesh'e indir, dönüşleri işle
        for o in objs: o.select_set(o in meshes)
        bpy.context.view_layer.objects.active = meshes[0]
        if len(meshes) > 1: bpy.ops.object.join()
        mo = bpy.context.view_layer.objects.active
        mo.parent = None
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
        for o in objs:
            if o != mo and o.name in bpy.data.objects: bpy.data.objects.remove(o)
        c = coords(mo.data)
        # Blender: ön yüz (Godot +Z) = Blender -Y. Kutunun ortası x,y'de 0, tabanı 0.
        c[:, 0] -= (c[:, 0].min() + c[:, 0].max()) / 2; c[:, 1] -= (c[:, 1].min() + c[:, 1].max()) / 2; c[:, 2] -= c[:, 2].min()
        setco(mo.data, c)
        mo.data.name = 'Yapi_' + m
        sc.collection.objects.unlink(mo)
        protos[m] = (mo.data, c[:, 0].max() * 2, c[:, 1].max() * 2, c[:, 2].max())
    mesh, w, d, h = protos[m]
    k = y['boy'] / h if 'boy' in y else min(y['w'] / w, y['d'] / d)
    gx, gz = CX + y['x'], CZ - y['y']
    o = bpy.data.objects.new(f"Yapi_{m}_{len(yapilar)}", mesh)
    sc.collection.objects.link(o)
    # Godot yaw (Up ekseni) θ ↔ Blender Z ekseni θ (Godot Y = Blender Z, sağ el kuralı korunur).
    o.matrix_world = Matrix.Translation((gx, -gz, GROUND - 0.05)) @ Matrix.Rotation(math.radians(y.get('yaw', 0)), 4, 'Z') @ Matrix.Scale(k, 4)
    yapilar.append(o)
print('yapı', len(yapilar))

# ---------------------------------------------------------------- 1. Zemin
Z = cfg['zemin']
ada = load(Z['blend'], 'Zemin')
me = ada.data
co = coords(me)
co[:, 2] *= Z.get('dikey', 1.0)
bvh0 = bvh_of(ada)
R, BL = cfg['duz_yaricap'], cfg['duz_gecis']
hs = []
for r in range(0, int(R) + 1, 8):
    n = max(1, int(2 * math.pi * r / 8))
    for k_ in range(n):
        t = 2 * math.pi * k_ / n
        h = bvh0.ray_cast(Vector((SMX + r * math.cos(t), SMY + r * math.sin(t), 5000)), Vector((0, 0, -1)))
        if h[0] is not None: hs.append(h[0].z * Z.get('dikey', 1.0))
city_h = float(np.median(hs))
# Düz yerlerde üçgenler çok iri (yüz metreyi aşan); düzleştirmeden önce şehrin çevresinde 8 m'ye kadar böl,
# yoksa düzlüğün kenarından içeri uzanan eğik üçgenler kalenin zeminini örter.
setco(me, co)
bm = bmesh.new(); bm.from_mesh(me)
for it in range(12):
    long_e = [e for e in bm.edges if e.calc_length() > 8.0 and
              math.hypot((e.verts[0].co.x + e.verts[1].co.x) / 2 - SMX, (e.verts[0].co.y + e.verts[1].co.y) / 2 - SMY) < R + BL + 40]
    if not long_e: break
    bmesh.ops.subdivide_edges(bm, edges=long_e, cuts=1, use_grid_fill=False)
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
bm.to_mesh(me); bm.free(); me.update()
co = coords(me)
print('zemin bölündü:', len(me.polygons), 'üçgen')
mx = co[:, 0] - SMX + CX; mz = -(co[:, 1] - SMY) + CZ
h = co[:, 2] - city_h
d = np.hypot(mx - CX, mz - CZ)
t = np.clip((d - R) / BL, 0, 1); flat = 1 - t * t * (3 - 2 * t)
co[:, 0] = mx; co[:, 1] = -mz; co[:, 2] = h * (1 - flat)
setco(me, co)
print('şehir yüksekliği (model)', round(city_h, 1))

# Kalenin/anıtın altında kalan zemini sil (zemin hücresinin 2 m çevresi de kalede ise).
bvhC = bvh_of(kale)
bvhA = bvh_of(anit)
fx0, fz0 = CX - 130, CZ - 130
nF = int(260 / 2) + 1
foot = np.zeros((nF, nF), bool)
for j in range(nF):
    for i in range(nF):
        x, z = fx0 + i * 2, fz0 + j * 2
        for b in (bvhC, bvhA):
            hh = b.ray_cast(Vector((x, -z, 500)), Vector((0, 0, -1)))
            if hh[0] is not None and hh[0].z > -3:
                foot[j, i] = True; break
print("ayak izi", int(foot.sum()))
foot = ndimage.binary_erosion(foot, iterations=2)
print("ayak izi (aşınmış)", int(foot.sum()), "zemin yüz", len(face_centers(ada.data)))
# Karar: zemin modeli düz yerlerde çok iri üçgenli (silinirse kalenin dışında da delik açılır); kalenin altındaki köşeler
# 30 cm aşağı indirilir, kale zemini (0,05 m) üstte kalır.
co = coords(me)
vi = np.round((co[:, 0] - fx0) / 2).astype(int); vj = np.round((-co[:, 1] - fz0) / 2).astype(int)
ok = (vi >= 0) & (vi < nF) & (vj >= 0) & (vj < nF)
under = np.zeros(len(co), bool); under[ok] = foot[vj[ok], vi[ok]]
co[under, 2] = np.minimum(co[under, 2], -0.3)
setco(me, co)
print('kale altındaki zemin köşesi indirildi:', int(under.sum()))
for p in me.polygons: p.use_smooth = True

# ---------------------------------------------------------------- 5. Yükseklik haritası
dg = bpy.context.evaluated_depsgraph_get()
tmp = bpy.data.meshes.new('tum'); bm = bmesh.new()
for o in [ada, kale, anit] + yapilar:
    m2 = o.data.copy(); m2.transform(o.matrix_world); bm.from_mesh(m2); bpy.data.meshes.remove(m2)
bm.to_mesh(tmp); bm.free()
bvh = BVHTree.FromPolygons([v.co.copy() for v in tmp.vertices], [list(p.vertices) for p in tmp.polygons])
N = int(round(SIZE / CELL)); V = N + 1
H = np.full((V, V), np.nan)
for j in range(V):
    for i in range(V):
        hit = bvh.ray_cast(Vector((i * CELL, -j * CELL, 5000)), Vector((0, 0, -1)))
        if hit[0] is not None: H[j, i] = hit[0].z
void = np.isnan(H)
raw = np.where(void, 0, np.clip(np.round((np.nan_to_num(H) + 200) * 50), 1, 65535)).astype('<u2')
Hq = raw.astype(np.float64) / 50.0 - 200.0
lim = 1.0 * CELL
blk = np.zeros((N, N), bool)
blk |= np.abs(Hq[:-1, :-1] - Hq[:-1, 1:]) > lim
blk |= np.abs(Hq[1:, :-1] - Hq[1:, 1:]) > lim
blk |= np.abs(Hq[:-1, :-1] - Hq[1:, :-1]) > lim
blk |= np.abs(Hq[:-1, 1:] - Hq[1:, 1:]) > lim
blk |= void[:-1, :-1] | void[:-1, 1:] | void[1:, :-1] | void[1:, 1:]
# Harita kenarı: dışarı düşülmesin diye son 4 m kapalı.
blk[:2, :] = blk[-2:, :] = blk[:, :2] = blk[:, -2:] = True
reach = np.zeros((N, N), bool)
dx, dz = cfg['dogus']
si, sj = int((CX + dx) / CELL), int((CZ - dz) / CELL)
assert not blk[sj, si], 'doğuş noktası yürünemez çıktı'
q = deque([(si, sj)]); reach[sj, si] = True
while q:
    i, j = q.popleft()
    for di, dj in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        ni, nj = i + di, j + dj
        if 0 <= ni < N and 0 <= nj < N and not reach[nj, ni] and not blk[nj, ni]:
            reach[nj, ni] = True; q.append((ni, nj))
mask = ~reach
with open(f'{outdir}/{name}.ada', 'wb') as f:
    f.write(b'ADA1'); f.write(struct.pack('<If', N, CELL))
    f.write(raw.tobytes()); f.write(mask.astype(np.uint8).tobytes())
np.save(f'{outdir}/{name}_reach.npy', reach); np.save(f'{outdir}/{name}_H.npy', Hq)
print('yukseklik', np.nanmin(H), np.nanmax(H), 'yurunur', round(reach.mean(), 3))
bpy.data.meshes.remove(tmp)

# Yürünebilirlik planı (kale çevresi, 1 px = 0,5 m): yeşil yürünür, kırmızı kapalı.
try:
    from PIL import Image
    x0, z0 = CX - 125, CZ - 125
    img = np.zeros((500, 500, 3), np.uint8)
    for j in range(500):
        for i in range(500):
            ci, cj = int((x0 + i * 0.5) / CELL), int((z0 + j * 0.5) / CELL)
            img[j, i] = (60, 170, 70) if reach[cj, ci] else (150, 40, 40)
    Image.fromarray(img).save(f'{outdir}/{name}_plan.png')
except Exception as e:
    print('plan çizilemedi', e)

# ---------------------------------------------------------------- 6. Malzemeler, mini harita, dışa aktarma
def tex_mat(nm_, path, px):
    img = bpy.data.images.load(P(path)); img.scale(px, px); img.name = nm_
    mat = bpy.data.materials.new(nm_); mat.use_nodes = True
    bs = mat.node_tree.nodes['Principled BSDF']; tn = mat.node_tree.nodes.new('ShaderNodeTexImage'); tn.image = img
    mat.node_tree.links.new(tn.outputs['Color'], bs.inputs['Base Color']); bs.inputs['Roughness'].default_value = 0.9
    bs.inputs['Metallic'].default_value = 0.0
    return mat, img

mz_, iz = tex_mat(name, Z['doku'], Z.get('doku_px', 4096))
mk, ik = tex_mat(name + '_kale', K['doku'], K.get('doku_px', 4096))
ma, ia = tex_mat(name + '_anit', A_['doku'], A_.get('doku_px', 2048))
for o, m in ((ada, mz_), (kale, mk), (anit, ma)):
    o.data.materials.clear(); o.data.materials.append(m)

# Mini harita: üstten dik, ışıksız (doku rengi).
sc.render.engine = 'CYCLES'; sc.cycles.samples = 4; sc.cycles.device = 'CPU'
sc.render.resolution_x = sc.render.resolution_y = int(SIZE)
w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True
w.node_tree.nodes['Background'].inputs[0].default_value = (0.05, 0.07, 0.10, 1)
saved = {}
def emis(img):
    mm = bpy.data.materials.new('mini'); mm.use_nodes = True; nt = mm.node_tree
    em = nt.nodes.new('ShaderNodeEmission'); t2 = nt.nodes.new('ShaderNodeTexImage'); t2.image = img
    nt.links.new(t2.outputs['Color'], em.inputs['Color']); nt.links.new(em.outputs[0], nt.nodes['Material Output'].inputs[0])
    return mm
for o, img in ((ada, iz), (kale, ik), (anit, ia)):
    saved[o.name] = o.data.materials[0]; o.data.materials[0] = emis(img)
yapi_saved = {}
for o in yapilar:
    if o.data.name in yapi_saved: continue
    mats = list(o.data.materials); yapi_saved[o.data.name] = mats
    for k_, mt in enumerate(mats):
        imgs = [n.image for n in mt.node_tree.nodes if n.type == 'TEX_IMAGE'] if mt and mt.use_nodes else []
        if imgs: o.data.materials[k_] = emis(imgs[0])
cam = bpy.data.cameras.new('c'); cam.type = 'ORTHO'; cam.ortho_scale = SIZE; cam.clip_end = 20000
co_ = bpy.data.objects.new('c', cam); sc.collection.objects.link(co_); sc.camera = co_
co_.location = (SIZE / 2, -SIZE / 2, 3000)
sc.render.image_settings.file_format = 'JPEG'; sc.render.image_settings.quality = 85
sc.render.filepath = f'{outdir}/{name}_harita.jpg'
bpy.ops.render.render(write_still=True)
for o in (ada, kale, anit): o.data.materials[0] = saved[o.name]
for nm_, mats in yapi_saved.items():
    me_ = bpy.data.meshes[nm_]
    for k_, mt in enumerate(mats): me_.materials[k_] = mt

def chunks(o, size, prefix, mat, off=200.0):
    bm = bmesh.new(); bm.from_mesh(o.data)
    groups = {}
    for f in bm.faces:
        c = f.calc_center_median()
        groups.setdefault((int(math.floor((c.x + off) / size)), int(math.floor((-c.y + off) / size))), []).append(f.index)
    bm.free()
    out = []
    for (gi, gj), faces in sorted(groups.items()):
        bm = bmesh.new(); bm.from_mesh(o.data); bm.faces.ensure_lookup_table()
        keep = set(faces)
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.index not in keep], context='FACES')
        nm = bpy.data.meshes.new(f'{prefix}_{gi}_{gj}'); bm.to_mesh(nm); bm.free()
        nm.materials.append(mat)
        ob = bpy.data.objects.new(f'{prefix}_{gi}_{gj}', nm); sc.collection.objects.link(ob); out.append(ob)
    bpy.data.objects.remove(o)
    return out

def export(objs, path):
    for ob in bpy.data.objects: ob.select_set(ob in objs)
    bpy.ops.export_scene.gltf(filepath=path, export_format='GLB', use_selection=True,
                              export_image_format='JPEG', export_jpeg_quality=88, export_normals=True)

zc = chunks(ada, 128.0, 'Ada', mz_)
export(zc, f'{outdir}/{name}.glb')
kc = chunks(kale, 64.0, 'Kale', mk)
anit.name = 'Anit'
export(kc + [anit] + yapilar, f'{outdir}/{name}_kale.glb')

# Fenerler: [oyun_x, oyun_z, yön (derece; fenerin kolu bu yöne bakar)]
fen = [[CX + f[0], CZ - f[1], f[2] if len(f) > 2 else 0] for f in cfg.get('fenerler', [])]
json.dump(fen, open(f'{outdir}/{name}_fener.json', 'w'))
print('BITTI zemin', sum(len(o.data.polygons) for o in zc), 'kale', sum(len(o.data.polygons) for o in kc),
      'anit', len(anit.data.polygons), 'yapi', sum(len(o.data.polygons) for o in yapilar))
