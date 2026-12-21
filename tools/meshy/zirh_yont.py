# Oyundaki hafif modelin (zırh, karakter, silah) yüksek detaylı kopyasını Blender'da (ekransız, işlemciyle) yontar ve
# kabartmasını oyun modelinin UV'sine aktarır. Kredi harcamaz; yüksek kopya yalnız bellekte durur, oyuna girmez.
#   1. Kaynak (Tripo dosyası; yoksa oyun modelinin kendisi) kaynatılıp alt bölmeyle ~4 milyon yüze çıkar, keskin kenar korunur.
#   2. Yontma (gerçek köşe kaydırma, mm): kenar ve kıvrımlar belirginleşir; oyma, perçin, dikiş ve zincir halkaları dokuda
#      boyalı oldukları yere işlenir; metalde çok hafif çekiç izi. Süzgeçler doku üzerinde değil yüzey üzerinde çalışır:
#      UV adacıklarının kenarında çizgi çıkmaz.
#   3. Normal, temas gölgesi (AO), metal ve pürüzlülük UV'ye yazılır. Kaynak ile oyun modelinin UV'si aynı olduğu için ışın
#      gerekmez (üst üste binen plakada yanlış katman lekesi olmaz); yön ve ölçek de UV eşleşmesinden bulunur.
# Çıktı klasörü doku_ayrinti.py'ye verilir: d_basecolor (metalde boyalı parlama yumuşatılmış), d_normal, d_ao, d_oyuk,
# d_metallic, d_roughness. Hepsini birden: kabartma_toplu.py.
#
# python zirh_yont.py -- <kaynak.fbx|glb|-> <oyun ya da statik.glb> <renk.jpg|-> <cikti_klasoru> [--boyut=2048]
#        [--notr=1] [--altin=0] [--bas=1] [--kenar=0.6] [--oyma=1.6] [--cekic=1] [--duzle=0.6] [--ton=0.66] [--onizleme=x.png]
#   statik.glb: iskeletli modelde tripo_karakter.py çıktısı (kaynakla aynı poz). Kaynak "-": oyun modelinin kendisi.
#   renk "-": glb'nin içindeki renk dokusu.   --notr: gri/gümüş yerin metalliği (kumaş giyside 0)
#   --altin: altın sarısı yerin metalliği     --bas=0: başta metal yok (saç ve ten altın sanılmasın)
import bpy, sys, math, os, time
import numpy as np
from PIL import Image
from scipy import ndimage, sparse
from scipy.spatial import cKDTree
a = sys.argv[sys.argv.index('--') + 1:]
opt = dict((x[2:] + '=1').split('=')[:2] for x in a if x.startswith('--'))
SRC, LOW, RENK, OUT = [x for x in a if not x.startswith('--')][:4]
N = int(opt.get('boyut', 2048))
NOTR, ALTIN, BAS, DUZLE, TON = (float(opt.get(k, v)) for k, v in (('notr', 1), ('altin', 0), ('bas', 1), ('duzle', 0.6), ('ton', 0.66)))
KENAR, OYMA, CEKIC = (float(opt.get(k, v)) for k, v in (('kenar', 0.6), ('oyma', 1.6), ('cekic', 1)))
os.makedirs(OUT, exist_ok=True)
t0 = time.time()
def yaz(*x): print('[%4.0f sn]' % (time.time() - t0), *x, flush=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
S = bpy.context.scene
def tek(o):
    for q in S.objects: q.select_set(q == o)
    bpy.context.view_layer.objects.active = o
def al(path):
    once = set(S.objects)
    (bpy.ops.import_scene.fbx if path.lower().endswith('.fbx') else bpy.ops.import_scene.gltf)(filepath=path)
    o = max((o for o in S.objects if o not in once and o.type == 'MESH'), key=lambda o: len(o.data.polygons))   # gövde
    tek(o)
    o.modifiers.clear()
    bpy.ops.object.parent_clear(type='CLEAR_KEEP_TRANSFORM')
    bpy.ops.object.make_single_user(object=True, obdata=True)
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    uvs = o.data.uv_layers
    if len(uvs) > 1: uvs.active = next((u for u in uvs if u.name.endswith('NewUVMap')), uvs[-1])   # Tripo yeniden dokulama
    return o
def uvler(me):
    x = np.empty(len(me.loops) * 2, np.float32); me.uv_layers.active.data.foreach_get('uv', x); return x.reshape(-1, 2)
def koseler(me):
    x = np.empty(len(me.loops), np.int32); me.loops.foreach_get('vertex_index', x); return x
def gecis(x0, x1, x):
    t = np.clip((x - x0) / (x1 - x0), 0, 1); return t * t * (3 - 2 * t)
def noktalar(me):
    p = np.empty(len(me.vertices) * 3, np.float32); me.vertices.foreach_get('co', p); return p.reshape(-1, 3)

# ---------------------------------------------------------------- 1. alt bölme
low = al(LOW)
rk = next((n.image for m in low.data.materials if m and m.node_tree for n in m.node_tree.nodes
           if n.type == 'TEX_IMAGE' and any(l.to_socket.name == 'Base Color' for l in n.outputs[0].links)), None)
yuk = al(LOW if SRC == '-' else SRC)
if SRC != '-':     # kaynağı oyun modeline oturt: aynı UV'deki köşelerden dönme + ölçek (Kabsch)
    p, q = noktalar(yuk.data), noktalar(low.data)
    uz, ix = cKDTree(uvler(yuk.data)).query(uvler(low.data))
    ic = uz < 2e-3
    a_, b_ = p[koseler(yuk.data)[ix[ic]]].astype(float), q[koseler(low.data)[ic]].astype(float)
    ma, mb = a_.mean(0), b_.mean(0)
    U, D, Vt = np.linalg.svd((b_ - mb).T @ (a_ - ma))
    d = np.diag([1, 1, np.sign(np.linalg.det(U @ Vt))]); R = U @ d @ Vt
    k = np.trace(np.diag(D) @ d) / ((a_ - ma) ** 2).sum()
    hata = np.sqrt(((((a_ - ma) @ R.T) * k + mb - b_) ** 2).sum(1).mean()) / np.ptp(q, 0).max()
    yaz('HIZALA eslesen %.2f hata %.4f' % (ic.mean(), hata))
    if hata > 0.02 or ic.mean() < 0.5: sys.exit('Kaynak ile model tutmuyor (UV ya da poz farkli)')
    yuk.data.vertices.foreach_set('co', (((p - ma) @ R.T) * k + mb).astype(np.float32).ravel())
if 'olcekle' in opt:   # derinlikler mm: her boydaki model (ev, tavşan) insan boyundaymış gibi yontulsun
    k = 1.85 / float(np.ptp(noktalar(yuk.data), 0).max())
    for o in (yuk, low): o.data.vertices.foreach_set('co', (noktalar(o.data) * k).ravel()); o.data.update()
tek(yuk)
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.mesh.remove_doubles(threshold=2e-5)
bpy.ops.object.mode_set(mode='OBJECT')
me = yuk.data
if me.has_custom_normals: bpy.ops.mesh.customdata_custom_splitnormals_clear()
# keskin kenar (45°+) alt bölmede yuvarlanıp kaybolmasın
yn = np.empty(len(me.polygons) * 3); me.polygons.foreach_get('normal', yn); yn = yn.reshape(-1, 3)
le = np.empty(len(me.loops), np.int32); me.loops.foreach_get('edge_index', le)
pi = np.repeat(np.arange(len(me.polygons)), [f.loop_total for f in me.polygons])
s = np.argsort(le, kind='stable'); e, ilk, say = np.unique(le[s], return_index=True, return_counts=True)
iki = say == 2
kosi = (yn[pi[s[ilk[iki]]]] * yn[pi[s[ilk[iki] + 1]]]).sum(1)
crease = np.zeros(len(me.edges), np.float32)
crease[e[iki]] = np.clip((math.cos(math.radians(35)) - kosi) / 0.35, 0, 1) * 0.75
crease[e[~iki]] = 1
SEV = 0 if len(yn) > 4e5 else max(1, math.floor(math.log((4.2e6 if N > 1024 else 1.1e6) / (3 * len(yn)), 4)) + 1)
ke = np.empty(len(me.edges) * 2, np.int32); me.edges.foreach_get('vertices', ke); ke = ke.reshape(-1, 2)
kp = noktalar(me); uzun = np.sqrt(((kp[ke[:, 0]] - kp[ke[:, 1]]) ** 2).sum(1)) * 1000
crease *= gecis(10, 22, uzun)      # kısa kenarlar perçin/çıkıntı: piramit değil yuvarlak olsun
me.attributes.new('crease_edge', 'FLOAT', 'EDGE').data.foreach_set('value', crease)
if SEV: mod = yuk.modifiers.new('bol', 'SUBSURF'); mod.levels = mod.render_levels = SEV; mod.uv_smooth = 'NONE'
if SEV: bpy.ops.object.modifier_apply(modifier='bol')
me = yuk.data
yaz('KAYNAK', len(yn), 'ucgen; YUKSEK', len(me.polygons), 'yuz =', sum(f.loop_total - 2 for f in me.polygons), 'ucgen')

# ---------------------------------------------------------------- 2. yontma
nv, nl = len(me.vertices), len(me.loops)
lv = koseler(me)
uv = uvler(me)
im = rk if RENK == '-' else bpy.data.images.load(os.path.abspath(RENK)); im.colorspace_settings.name = 'Non-Color'
W, H = im.size
c = np.empty(W * H * 4, np.float32); im.pixels.foreach_get(c); c = c.reshape(H, W, 4)[..., :3]
def ornekle(uv):   # çift doğrusal
    x, y = np.clip(uv[:, 0] * W - 0.5, 0, W - 1.001), np.clip(uv[:, 1] * H - 0.5, 0, H - 1.001)
    i, j = x.astype(np.int32), y.astype(np.int32); fx, fy = (x - i)[:, None], (y - j)[:, None]
    return (c[j, i] * (1 - fx) + c[j, i + 1] * fx) * (1 - fy) + (c[j + 1, i] * (1 - fx) + c[j + 1, i + 1] * fx) * fy
adet = np.maximum(np.bincount(lv, minlength=nv), 1)
ren = ornekle(uv)
ren = np.stack([np.bincount(lv, ren[:, i], nv) / adet for i in range(3)], 1).astype(np.float32)   # dikişin iki yanı ortalanır
ev = np.empty(len(me.edges) * 2, np.int32); me.edges.foreach_get('vertices', ev); ev = ev.reshape(-1, 2)
A = sparse.coo_matrix((np.ones(len(ev) * 2, np.float32), (np.r_[ev[:, 0], ev[:, 1]], np.r_[ev[:, 1], ev[:, 0]])), (nv, nv)).tocsr()
A = sparse.diags((1 / np.maximum(np.diff(A.indptr), 1)).astype(np.float32)) @ A
P = noktalar(me)
adim = np.sqrt(((P[ev[:, 0]] - P[ev[:, 1]]) ** 2).sum(1).mean()) * 1000   # mm
def yumusat(x, mm):   # yüzey üzerinde ~mm yarıçaplı yumuşatma
    for _ in range(max(1, round((mm / adim) ** 2 * 2))): x = 0.5 * x + 0.5 * (A @ x)
    return x
L = ren @ np.array([0.299, 0.587, 0.114], np.float32)
ince = yumusat(np.log(L + 0.04), 1.2); orta = yumusat(ince, 5); genis = yumusat(orta, 12)
Lg = np.exp(genis) - 0.04
doygun = (ren.max(1) - ren.min(1)) / np.maximum(ren.max(1), 0.05)
notr = NOTR * (1 - gecis(0.22, 0.42, doygun)) * gecis(0.14, 0.28, Lg)
R_, G_, B_ = ren.T
ton_ = 60 * (G_ - B_) / np.maximum(R_ - B_, 0.02) * (R_ >= G_) * (G_ >= B_)      # renk açısı: ten 10-28, altın 33-55
altin = ALTIN * gecis(30, 36, ton_) * (1 - gecis(54, 60, ton_)) * gecis(0.38, 0.5, doygun) * gecis(0.2, 0.32, Lg)
z = P[:, 2]; ust = z.min() + 0.83 * np.ptp(z)
metal = yumusat((np.maximum(notr, altin) * (1 if BAS else z < ust)).astype(np.float32), 3)
yaz('kose araligi %.2f mm, metal %.2f' % (adim, metal.mean()))
d1, d2 = ince - orta, orta - genis
# oyma/perçin/halka derinliği (mm): yerel karşıtlığa göre, tavanlı (boyalı gölge derin çukur olmasın)
h_metal = 1.0 * np.tanh(d1 * 2.6) + 0.7 * np.tanh(d2 * 1.6)
h_orgu = 1.3 * np.tanh(d1 * 2.2) + 0.3 * np.tanh(d2)
h = OYMA * (metal * h_metal + (1 - metal) * h_orgu)
Ps = yumusat(P.copy(), 9)
nrm = np.empty(nv * 3, np.float32); me.vertex_normals.foreach_get('vector', nrm); nrm = nrm.reshape(-1, 3)
egri = ((P - Ps) * nrm).sum(1) * 1000              # mm; + çıkıntı, - oyuk
h += KENAR * np.clip(egri, -3, 3)
rng = np.random.default_rng(7)                      # çekiç izi: 3B gürültü, ~35 mm dalga, 0,15 mm
yon = rng.normal(size=(24, 3)); yon /= np.linalg.norm(yon, axis=1)[:, None]
boy = rng.uniform(25, 50, 24)
gur = sum(np.sin((P @ (y * 2 * math.pi * 1000 / b)).astype(np.float32) + f) for y, b, f in zip(yon, boy, rng.uniform(0, 6.3, 24)))
h += CEKIC * metal * 0.15 * gur / math.sqrt(12)
h = yumusat(h.astype(np.float32), 0.8)
me.vertices.foreach_set('co', (P + nrm * h[:, None] / 1000).ravel()); me.update()
me.polygons.foreach_set('use_smooth', np.ones(len(me.polygons), bool))
oyuk = np.clip(0.5 + 0.5 * (np.tanh(d1 * 2.6) * 0.6 + np.clip(egri, -2, 2) * 0.35), 0, 1)
ayr = np.exp(ince) - np.exp(orta)                  # ince ayrıntı: açık yer parlak, çizik ve kir mat
pur = np.clip(metal * (0.42 - 0.5 * ayr) + (1 - metal) * (0.85 - 0.6 * ayr) + 0.25 * (0.5 - oyuk), 0.25, 1)
# metalde dokuya boyanmış geniş parlama ve gölge ortak tona çekilir (parlamayı oyundaki ışık yapar)
kat = 1 + ((np.maximum(Lg, 0.05) / TON) ** (-DUZLE) - 1) * metal
yaz('YONTULDU', 'derinlik mm: %5.2f .. %5.2f (yuzde 1-99)' % tuple(np.percentile(h, (1, 99))))

# ---------------------------------------------------------------- 3. pişirme
me.vertex_normals.foreach_get('vector', nv3 := np.empty(nv * 3, np.float32)); yn3 = nv3.reshape(-1, 3)
uy, ly = [uv], [lv[:, None]]      # yazılacak noktalar: köşeler; alt bölünmeyen (seyrek) kaynakta kenar ortaları da
if SEV == 0:
    t3 = np.arange(nl).reshape(-1, 3)
    for x_, y_ in ((0, 1), (1, 2), (2, 0)):
        uy.append((uv[t3[:, x_]] + uv[t3[:, y_]]) / 2); ly.append(np.stack([lv[t3[:, x_]], lv[t3[:, y_]]], 1))
def yay(deger, n):       # yüksek kopyanın köşe değerlerini dokuya yazar; boş kalan texel en yakın doludan
    deger = deger.reshape(nv, -1)
    say = np.zeros(n * n); x = np.zeros((n * n, deger.shape[1]))
    for u_, l_ in zip(uy, ly):
        ix = np.clip((u_[:, 1] * n).astype(np.int32), 0, n - 1) * n + np.clip((u_[:, 0] * n).astype(np.int32), 0, n - 1)
        say += np.bincount(ix, minlength=n * n)
        for i in range(deger.shape[1]): x[:, i] += np.bincount(ix, deger[l_, i].mean(1), n * n)
    x /= np.maximum(say, 1)[:, None]
    y = ndimage.distance_transform_edt((say == 0).reshape(n, n), return_distances=False, return_indices=True)
    return x.reshape(n, n, -1)[y[0], y[1]].astype(np.float32)
harita = {'d_normal': yay(yn3, N) * 0.5 + 0.5}
for ad, d in (('d_oyuk', oyuk), ('d_metallic', metal), ('d_roughness', pur)): harita[ad] = yay(d, N // 2)[..., 0]
kd = yay(kat, W)[..., 0] if W == H else None
if kd is not None:
    rd = c * kd[..., None]
    harita['d_basecolor'] = np.where(rd > 0.75, 0.75 + (rd - 0.75) * 0.4, rd)
yaz('HARITALAR')
S.render.engine = 'CYCLES'; S.cycles.device = 'CPU'
S.render.bake.margin = 8
mh = bpy.data.materials.new('yuksek'); yuk.data.materials.clear(); yuk.data.materials.append(mh); mh.use_nodes = True
nt = mh.node_tree; tn = nt.nodes.new('ShaderNodeTexImage')
w = bpy.data.worlds.new('w'); S.world = w; w.light_settings.distance = 0.06
low.hide_render = True; tek(yuk); nt.nodes.active = tn
g = bpy.data.images.new('ao', N // 4, N // 4, alpha=False, float_buffer=True); g.colorspace_settings.name = 'Non-Color'
tn.image = g; S.cycles.samples = 32
bpy.ops.object.bake(type='AO')
x = np.empty((N // 4) ** 2 * 4, np.float32); g.pixels.foreach_get(x); harita['d_ao'] = x.reshape(N // 4, N // 4, 4)[..., 0]
yaz('PISTI d_ao')

# düşük modelin teğet uzayı (MikkTSpace; Godot da bunu kullanır) dokuda taranır, yüksek kopyanın normali ona çevrilir
lm = low.data; lm.calc_tangents()
def dizi(ad, k):
    x = np.empty(len(lm.loops) * k, np.float32); lm.loops.foreach_get(ad, x); return x.reshape(-1, 3, k)
ln, lt, ls = dizi('normal', 3), dizi('tangent', 3), dizi('bitangent_sign', 1)
lu = uvler(lm).reshape(-1, 3, 2) * N - 0.5
hn = harita['d_normal'] * 2 - 1
# --taban=k (0..1): kaynak oyun modelinin kendisiyse yalnız yontulan fark aktarılır, alt bölmenin değiştirdiği genel
# eğimin k kadarı kalır. Parça parça UV'li eski modellerde yama sınırları görünmesin.
TABAN = float(opt.get('taban', 1)); hb = yay(nrm, N) if TABAN < 1 else None
cikti = np.zeros((N, N, 3), np.float32); dolu = np.zeros((N, N), bool)
for t in range(len(lu)):
    (ax, ay), (bx, by), (cx, cy) = lu[t]
    det = (bx - ax) * (cy - ay) - (cx - ax) * (by - ay)
    if abs(det) < 1e-9: continue
    x0, x1 = max(int(min(ax, bx, cx)), 0), min(int(max(ax, bx, cx)) + 2, N)
    y0, y1 = max(int(min(ay, by, cy)), 0), min(int(max(ay, by, cy)) + 2, N)
    X, Y = np.meshgrid(np.arange(x0, x1), np.arange(y0, y1))
    w1 = ((X - ax) * (cy - ay) - (cx - ax) * (Y - ay)) / det
    w2 = ((bx - ax) * (Y - ay) - (X - ax) * (by - ay)) / det
    w0 = 1 - w1 - w2; ic = (w0 >= -1e-3) & (w1 >= -1e-3) & (w2 >= -1e-3)
    if not ic.any(): continue
    ag = np.stack([w0[ic], w1[ic], w2[ic]], 1)
    n_, t_ = ag @ ln[t], ag @ lt[t]
    b_ = np.cross(n_, t_) * ls[t, 0, 0]
    v = hn[Y[ic], X[ic]]
    if hb is not None: v = v - (1 - TABAN) * (hb[Y[ic], X[ic]] - n_)
    cikti[Y[ic], X[ic]] = np.stack([(v * t_).sum(1), (v * b_).sum(1), (v * n_).sum(1)], 1); dolu[Y[ic], X[ic]] = True
u = np.linalg.norm(cikti, axis=2, keepdims=True); cikti /= np.maximum(u, 1e-6)
ters = dolu & (cikti[..., 2] < 0.25)               # düşük modelde yok olan ince kıvrımın arkası: en çok ~75 derece eğik kalsın
xy = cikti[..., :2]; xy[ters] *= (0.968 / np.maximum(np.linalg.norm(xy[ters], axis=1), 1e-6))[:, None]
cikti[..., 2][ters] = 0.25
yaz('TEGET', 'dolu %.2f, duzeltilen %.4f, ort egim z %.3f' % (dolu.mean(), ters.sum() / dolu.sum(), cikti[..., 2][dolu].mean()))
yakin = ndimage.distance_transform_edt(~dolu, return_distances=False, return_indices=True)
harita['d_normal'] = cikti[yakin[0], yakin[1]] * 0.5 + 0.5
for ad, x in harita.items():
    Image.fromarray((x[::-1].clip(0, 1) * 255 + 0.5).astype(np.uint8)).save(f'{OUT}/{ad}.png')

if 'onizleme' in opt:   # yüksek kopyanın boyasız görüntüsü
    from mathutils import Vector
    nt.nodes.clear(); bs = nt.nodes.new('ShaderNodeBsdfPrincipled'); cik = nt.nodes.new('ShaderNodeOutputMaterial')
    bs.inputs['Base Color'].default_value = (0.45, 0.45, 0.47, 1); bs.inputs['Roughness'].default_value = 0.45
    nt.links.new(bs.outputs[0], cik.inputs[0])
    w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (0.25, 0.27, 0.32, 1)
    l = bpy.data.objects.new('g', bpy.data.lights.new('g', 'SUN')); l.data.energy = 3.5; l.data.angle = 0.05
    l.rotation_euler = (math.radians(55), 0, math.radians(-50)); S.collection.objects.link(l)
    cm = bpy.data.objects.new('k', bpy.data.cameras.new('k')); S.collection.objects.link(cm); S.camera = cm
    cm.data.type = 'ORTHO'; cm.data.ortho_scale = 1.0; cm.location = (0, -4, 1.33); cm.rotation_euler = (math.radians(90), 0, 0)
    S.cycles.samples = 24; S.render.resolution_x = S.render.resolution_y = 1200; S.view_settings.view_transform = 'Standard'
    S.render.filepath = os.path.abspath(opt['onizleme']); bpy.ops.render.render(write_still=True)
    yaz('ONIZLEME')
