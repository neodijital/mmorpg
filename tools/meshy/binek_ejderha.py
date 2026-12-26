# Kanatlı dört ayaklı (ejderha) -> iskeletli, animasyonlu uçan binek GLB. Kredi harcamaz; binek.py'nin kanatlı kardeşi.
#   1. Modeli küçültür, yüzünü +Z'ye (oyunda ileri) çevirir, sırtını (eyerin üstü) istenen yüksekliğe getirir.
#   2. Bacakları, kanatları, boynu ve kuyruğu mesh'ten bulur; kanada üç, boyna iki, kuyruğa dört kemik koyar.
#   3. Kanat ağırlığını açıklık boyunca kendisi verir (zar yırtılmaz), geri kalanı kemiğe uzaklıkla.
#   4. Beş döngü yazar: Idle, Walk, Run (kanatlar toplu), Fly (kanat çırpma), Glide (süzülme).
#   5. MountView.Specs'e girecek ölçüleri yazar: "EYER x y z", "ADIM_HIZI walk=.. run=..".
# Model: ayakta, kanatları iki yana açık durmalı.
# Kullanım (Python 3.13, pip install bpy; meshopt sıkıştırmalı glb önce `gltf-transform copy` ile açılır):
#   python binek_ejderha.py -- <giris.glb> <cikti.glb> <ucgen> <sirt_m> <dondur_derece> <ad> [kanat_olcegi] [renk_ussu] [onizleme_klasoru]
# renk_ussu < 1: koyu dokuyu açar (0.7: siyah pullar oyunda kara leke gibi durmasın).
import bpy, sys, math, os
import numpy as np
from mathutils import Vector, Quaternion, Matrix

a = sys.argv[sys.argv.index('--') + 1:]
src, out, T, SIRT, yaw, name = a[0], a[1], int(a[2]), float(a[3]), float(a[4]), a[5]
KANAT = float(a[6]) if len(a) > 6 else 1.0
PARLAK = float(a[7]) if len(a) > 7 else 1.0
prev = a[8] if len(a) > 8 else None
FPS = 30
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.render.fps = FPS
bpy.ops.import_scene.gltf(filepath=src)
ms = [x for x in sc.objects if x.type == 'MESH' and len(x.data.vertices) > 100]
for x in ms:
    mw = x.matrix_world.copy()
    x.modifiers.clear(); x.parent = None; x.matrix_world = mw; x.vertex_groups.clear()
for x in list(sc.objects):
    if x not in ms: bpy.data.objects.remove(x)
for act in list(bpy.data.actions): bpy.data.actions.remove(act)
bpy.ops.object.select_all(action='DESELECT')
for x in ms: x.select_set(True)
o = ms[0]
bpy.context.view_layer.objects.active = o
if len(ms) > 1: bpy.ops.object.join()
o.rotation_mode = 'QUATERNION'
o.matrix_world = Matrix.Rotation(math.radians(yaw), 4, 'Z') @ o.matrix_world
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
me = o.data
# Tripo'nun UV dikişleri köşeleri ayırır; birleştirilmeden azaltılırsa dikişler açılıp delik görünür.
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.mesh.remove_doubles(threshold=1e-5); bpy.ops.object.mode_set(mode='OBJECT')
if me.has_custom_normals: bpy.ops.mesh.customdata_custom_splitnormals_clear()
def tri_say(): return sum(len(p.vertices) - 2 for p in me.polygons)
for _ in range(5):
    if tri_say() <= T * 1.03: break
    m = o.modifiers.new('d', 'DECIMATE'); m.ratio = max(T / tri_say(), 0.08); m.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier='d')
for p in me.polygons: p.use_smooth = True

def oku():
    v = np.empty(len(me.vertices) * 3); me.vertices.foreach_get('co', v); return v.reshape(-1, 3)
P = oku()
P -= [(P[:, 0].min() + P[:, 0].max()) / 2, 0, P[:, 2].min()]
H0 = P[:, 2].max()
LEGS = ['OnSol', 'OnSag', 'ArkaSol', 'ArkaSag']
# Bacaklar: yere yakın noktalar dört kümeye ayrılır (ön/arka × sol/sağ). Baş -Y'de.
def bacaklar(P, H):
    low = P[P[:, 2] < 0.08 * H]
    ym = (np.quantile(low[:, 1], 0.05) + np.quantile(low[:, 1], 0.85)) / 2
    r = {}
    for k, fy, fx in (('OnSol', -1, 1), ('OnSag', -1, -1), ('ArkaSol', 1, 1), ('ArkaSag', 1, -1)):
        s = low[((low[:, 1] - ym) * fy > 0) & (low[:, 0] * fx > 0)]
        r[k] = np.median(s, 0)   # yere değen kuyruk ucu ortalamayı kaydırmasın
    # Yerde duran kuyruk bir arka bacağın kümesine karışabilir: arka ayaklar gövdeye yakın olanın hizasına alınır.
    y = min(r['ArkaSol'][1], r['ArkaSag'][1]); x = min(r['ArkaSol'][0], -r['ArkaSag'][0])
    r['ArkaSol'][:2] = x, y; r['ArkaSag'][:2] = -x, y
    return r
def govde(P, legs):
    yf = (legs['OnSol'][1] + legs['OnSag'][1]) / 2; yb = (legs['ArkaSol'][1] + legs['ArkaSag'][1]) / 2
    d = yb - yf
    # Orta dilim, omurga çizgisi: sırtın üstü (eyer) ve karın.
    s = P[(abs(P[:, 1] - (yf + 0.5 * yb - 0.5 * yf)) < 0.2 * d) & (abs(P[:, 0]) < 0.12 * d)]
    return yf, yb, s[:, 2].min(), s[:, 2].max()
legs = bacaklar(P, H0)
yf, yb, belly, top = govde(P, legs)
s = SIRT / top
P = (P - [0, (yf + yb) / 2, 0]) * s
me.vertices.foreach_set('co', P.ravel()); me.update()
H = H0 * s
legs = {k: Vector(v) for k, v in bacaklar(P, H).items()}
yf, yb, belly, top = govde(P, {k: np.array(v) for k, v in legs.items()})
if belly < 0.3 * top: belly = 0.5 * top
D = yb - yf
leg_top = belly + 0.45 * (top - belly)
body_z = (belly + top) / 2
bacak_x = max(abs(v.x) for v in legs.values())
print('BACAK', {k: tuple(round(x, 2) for x in v) for k, v in legs.items()}, 'karin', round(belly, 2), 'sirt', round(top, 2))
def dilim(maske, yedek):
    q = P[maske]
    return Vector(q.mean(0)) if len(q) else Vector(yedek)

# Kanat: gövdenin dışında, karından yukarıda kalan her şey. Omuz gövdeye yakın, eklemler açıklığın dilimlerinde.
KOK_X = bacak_x * 0.75
uc_x = abs(P[:, 0]).max()
# Ucu aşağı sarkan kanat: bacaklardan açıkta kalan alçak köşeler de kanattır.
kanat_mi = (abs(P[:, 0]) > KOK_X) & ((P[:, 2] > leg_top) | (abs(P[:, 0]) > 1.7 * bacak_x))
kanat_mi &= P[:, 1] < yb + 0.6 * D
if KANAT != 1:   # kanatlar omuzdan büyütülür, kökte yumuşak geçişle
    for yon in (1, -1):
        m = kanat_mi & (P[:, 0] * yon > 0)
        kok = P[m & (abs(P[:, 0]) < KOK_X * 1.4)]; kok = np.array([KOK_X * yon, kok[:, 1].mean(), np.quantile(kok[:, 2], 0.7)])
        g = np.clip((abs(P[m][:, 0]) - KOK_X) / (0.3 * (uc_x - KOK_X)), 0, 1)[:, None]
        P[m] += (P[m] - kok) * (KANAT - 1) * g
    me.vertices.foreach_set('co', P.ravel()); me.update(); uc_x = abs(P[:, 0]).max()
ekl = {}
for ad, yon in (('Sol', 1), ('Sag', -1)):
    n = []
    for t in (0.0, 0.33, 0.66, 0.985):
        x = KOK_X + (uc_x - KOK_X) * t
        w = (uc_x - KOK_X) * 0.06
        q = P[kanat_mi & (abs(P[:, 0] * yon - x) < w)]
        # Kol kemiği kanadın ön kenarındadır.
        q = q[q[:, 1] <= np.quantile(q[:, 1], 0.35)]
        if t == 0: q = q[q[:, 2] >= np.quantile(q[:, 2], 0.6)]   # kökte eyer örtüsü ve üzengi değil, omuz
        n.append(Vector((x * yon, q[:, 1].mean(), q[:, 2].mean())))
    ekl[ad] = n
print('KANAT aciklik', round(2 * uc_x, 2), [tuple(round(c, 2) for c in v) for v in ekl['Sol']])
# Boyun ve baş: ön bacaklardan ileride, gövde ekseninde.
orta = abs(P[:, 0]) < bacak_x * 1.2
on = orta & (P[:, 1] < yf - 0.12 * D) & (P[:, 2] > belly)
y0 = P[on][:, 1].min()
bas = dilim(on & (P[:, 1] < y0 + 0.3 * (yf - y0)), (0, y0, top)); bas.x = 0
burun = Vector((0, y0, dilim(on & (P[:, 1] < y0 + 0.06 * (yf - y0)), bas).z))
boyun0 = Vector((0, yf + 0.05 * D, body_z + 0.25 * (top - belly)))
boyun1 = dilim(on & (abs(P[:, 1] - (yf * 0.55 + bas.y * 0.45)) < 0.08 * D), (boyun0 + bas) / 2); boyun1.x = 0
# Kuyruk: arka bacakların gerisi, uzunluğu boyunca dört eşit parça.
y1 = P[:, 1][orta].max()
kuy = [Vector((0, yb + 0.1 * D, body_z))]
for t in (0.25, 0.5, 0.75, 1.0):
    y = kuy[0].y + (y1 - kuy[0].y) * t
    kuy.append(dilim(orta & (abs(P[:, 1] - y) < 0.05 * (y1 - yb)), (0, y, kuy[-1].z)))

arm_data = bpy.data.armatures.new('Iskelet'); arm = bpy.data.objects.new('Iskelet', arm_data)
sc.collection.objects.link(arm); bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode='EDIT')
def kemik(n, h, t, ust=None):
    b = arm_data.edit_bones.new(n); b.head = h; b.tail = t
    if ust: b.parent = arm_data.edit_bones[ust]
kemik('Kok', (0, 0, 0), (0, 0, 0.3))
kemik('Govde', (0, yb, body_z), (0, yf, body_z), 'Kok')
kemik('Boyun', boyun0, boyun1, 'Govde'); kemik('Boyun2', boyun1, bas, 'Boyun')
kemik('Bas', bas, burun if (burun - bas).length > 0.05 else bas + Vector((0, -0.3, 0)), 'Boyun2')
for i in range(4): kemik(f'Kuyruk{i+1}', kuy[i], kuy[i + 1], f'Kuyruk{i}' if i else 'Govde')
for k, f in legs.items():
    onb = k.startswith('On')
    ust = Vector((f.x * 0.85, f.y, leg_top)); diz = Vector((f.x, f.y + (0.03 if onb else -0.05) * D, f.z + 0.5 * (leg_top - f.z)))
    kemik(k + 'Ust', ust, diz, 'Govde'); kemik(k + 'Alt', diz, (f.x, f.y, 0.02), k + 'Ust')
for ad in ('Sol', 'Sag'):
    e = ekl[ad]
    for i in range(3): kemik(f'Kanat{ad}{i+1}', e[i], e[i + 1], f'Kanat{ad}{i}' if i else 'Govde')
    kemik(f'KanatUc{ad}', e[3], e[3] + (e[3] - e[2]).normalized() * 0.1, f'Kanat{ad}3')
bpy.ops.object.mode_set(mode='OBJECT')

# ---- Ağırlıklar: kanat dışı köşe kemiklere uzaklığın 4. kuvvetiyle bağlanır, sonra ağ boyunca yumuşatılır. (Blender'ın
# "bone heat"i bu ince ve iç içe geçen yüzeylerde tutmuyor.) Bacak kemikleri yalnız kendi köşelerini ve bacak yüksekliğini alır.
def uzaklik(b):
    h, t = np.array(b.head_local), np.array(b.tail_local); d = t - h
    u = np.clip(((P - h) @ d) / (d @ d), 0, 1)
    return np.linalg.norm(P - (h + u[:, None] * d), axis=1)
govde_k = [b.name for b in arm_data.bones if b.name != 'Kok' and not b.name.startswith('Kanat')]
A = np.zeros((len(P), len(govde_k)))
for i, n in enumerate(govde_k):
    A[:, i] = 1 / np.maximum(uzaklik(arm_data.bones[n]), 0.02) ** 4
    k = n[:-3]
    if k in LEGS:
        ic = (P[:, 0] * legs[k].x > 0) & ((P[:, 1] < 0) == (legs[k].y < 0))
        A[:, i] *= ic * np.clip((leg_top + 0.18 * SIRT - P[:, 2]) / (0.3 * SIRT), 0, 1)
A /= A.sum(1, keepdims=True)
# Dikişte ayrılmış köşeler tek köşe sayılır.
_, ayni = np.unique(np.round(P / 0.0008).astype(np.int64), axis=0, return_inverse=True); ayni = ayni.ravel()
E = np.empty(len(me.edges) * 2, np.int64); me.edges.foreach_get('vertices', E); E = ayni[E.reshape(-1, 2)]
say = np.bincount(ayni); B = np.zeros((len(say), A.shape[1])); np.add.at(B, ayni, A); B /= say[:, None]
der = np.bincount(E.ravel(), minlength=len(say))
for _ in range(6):
    C = np.zeros_like(B); np.add.at(C, E[:, 0], B[E[:, 1]]); np.add.at(C, E[:, 1], B[E[:, 0]])
    B = 0.4 * B + 0.6 * np.where(der[:, None] > 0, C / np.maximum(der, 1)[:, None], B)
A = B[ayni]
# Yana savrulan kuyruk ucu kanat sayılmaz: kuyruğa kanattan yakın.
kuyruk_u = np.min([uzaklik(arm_data.bones[f'Kuyruk{i+1}']) for i in range(4)], axis=0)
kanat_u = np.min([uzaklik(b) for b in arm_data.bones if b.name.startswith('Kanat')], axis=0)
kuyruk_mu = (P[:, 1] > yb) & (kuyruk_u < kanat_u)
W = []
def yumusak(x): x = min(1, max(0, x)); return x * x * (3 - 2 * x)
for i, v in enumerate(me.vertices):
    w = {govde_k[j]: A[i, j] for j in np.nonzero(A[i] > 0.01)[0]}
    if (v.co.z > leg_top or abs(v.co.x) > 1.7 * bacak_x) and not kuyruk_mu[i]:   # kanat
        ad = 'Sol' if v.co.x > 0 else 'Sag'
        u = (abs(v.co.x) - KOK_X) / (uc_x - KOK_X)
        g = yumusak((u + 0.05) / 0.12)
        if g > 0:
            ikinci, ucuncu = yumusak((u - 0.24) / 0.18), yumusak((u - 0.57) / 0.18)
            k = {f'Kanat{ad}1': 1 - ikinci, f'Kanat{ad}2': ikinci * (1 - ucuncu), f'Kanat{ad}3': ikinci * ucuncu}
            w = {n: x * (1 - g) for n, x in w.items()}
            for n, x in k.items(): w[n] = x * g
    en = sorted(w.items(), key=lambda q: -q[1])[:4]; t = sum(x for _, x in en)
    W.append([(n, x / t) for n, x in en if x > 0.005])
for b in arm_data.bones:
    if b.name != 'Kok' and not b.name.startswith('KanatUc'): o.vertex_groups.new(name=b.name)
for i, w in enumerate(W):
    for n, x in w: o.vertex_groups[n].add([i], x, 'REPLACE')
o.parent = arm; o.modifiers.new('Iskelet', 'ARMATURE').object = arm
for b in arm_data.bones: b.use_deform = True
o.name = me.name = name

# ---- Doku: renk, normal ve pürüzlülük 1024 px
for img in bpy.data.images:
    if img.size[0] > 1024: img.scale(1024, 1024)
    for tur, ek in (('Color', ''), ('Normal', '_normal'), ('ORM', '_orm')):   # Godot'un çıkardığı dosya adları
        if img.name.startswith(tur): img.name = name + ek
if PARLAK != 1:
    for m in me.materials:
        img = next(l.from_node.image for l in m.node_tree.links if l.to_socket.name == 'Base Color' and l.from_node.type == 'TEX_IMAGE')
        px = np.empty(len(img.pixels), np.float32); img.pixels.foreach_get(px); px = px.reshape(-1, 4)
        px[:, :3] = np.clip(px[:, :3], 0, 1) ** PARLAK; img.pixels.foreach_set(px.ravel()); img.update(); img.pack()
for i, m in enumerate(me.materials):
    if m: m.name = name

# ---- Animasyonlar: dönüşler modelin eksenlerinde. x+: burun aşağı / bacak geriye, y+: sağ yan yukarı, z+: sola dönüş.
pb = arm.pose.bones
dunya = {b.name: b.matrix_local.to_quaternion() for b in arm_data.bones}
def don(n, x=0, y=0, z=0):
    q = Quaternion((0, 0, 1), math.radians(z)) @ Quaternion((0, 1, 0), math.radians(y)) @ Quaternion((1, 0, 0), math.radians(x))
    r = dunya[n]; pb[n].rotation_quaternion = r.inverted() @ q @ r
def yuksel(z, y=0): pb['Kok'].location = dunya['Kok'].inverted() @ Vector((0, y, z))
def sn(t): return math.sin(2 * math.pi * t)
def cs(t): return math.cos(2 * math.pi * t)
for b in pb: b.rotation_mode = 'QUATERNION'

def kanat(yukari, geri, k2=0, k3=0, g2=0, g3=0):
    """yukari: kökte kalkış, geri: arkaya süpürme; k2/k3 ve g2/g3 dirsek ve bilekte ek açı (derece)."""
    for ad, s in (('Sol', 1), ('Sag', -1)):
        don(f'Kanat{ad}1', y=-s * yukari, z=s * geri)
        don(f'Kanat{ad}2', y=-s * k2, z=s * g2)
        don(f'Kanat{ad}3', y=-s * k3, z=s * g3)
def toplu(t, salla=2.0): kanat(-2 + salla * sn(t), 46, 4, -8 + salla * sn(t - .1), 20, 16)   # arkaya, sağrının iki yanına; binicinin önü açık
def kuyruk(t, yan, dik=0, taban=0):
    for i in range(4): don(f'Kuyruk{i+1}', x=taban + dik * sn(t - 0.12 * i), z=yan * sn(t - 0.13 * i))
def bacak(t, faz, gen, kir_on, kir_arka):
    for k in LEGS:
        p = t + faz[k]
        don(k + 'Ust', x=gen * sn(p))
        kalk = max(0.0, -cs(p)) ** 1.5
        don(k + 'Alt', x=(kir_on if k.startswith('On') else kir_arka) * kalk)

IDLE_T, WALK_T, RUN_T, FLY_T, GLIDE_T = 90, 36, 18, 26, 60
GW, GR = 17, 32
def idle(t):
    yuksel(0.012 * sn(2 * t)); toplu(t, 3)
    don('Boyun', x=2.5 * sn(2 * t)); don('Boyun2', x=-2 * sn(2 * t - .1), z=6 * sn(t)); don('Bas', x=2 * sn(2 * t - .2), z=5 * sn(t - .08))
    kuyruk(t, 9)
def walk(t):
    bacak(t, {'ArkaSol': 0.0, 'OnSol': 0.25, 'ArkaSag': 0.5, 'OnSag': 0.75}, GW, 45, 32)
    yuksel(0.02 * sn(2 * t)); toplu(2 * t, 2.5); don('Govde', y=1.5 * sn(t))
    don('Boyun', x=3 * sn(2 * t)); don('Boyun2', x=-3 * sn(2 * t - .1)); kuyruk(t, 8)
def run(t):
    bacak(t, {'OnSol': 0.0, 'OnSag': 0.08, 'ArkaSol': 0.5, 'ArkaSag': 0.58}, GR, 70, 40)
    yuksel(0.06 * (0.5 + 0.5 * sn(t + .4))); don('Govde', x=4 * sn(t + .15)); toplu(t, 5)
    don('Boyun', x=5 + 4 * sn(t + .3)); don('Boyun2', x=-3 * sn(t + .3)); don('Bas', x=-4); kuyruk(t, 3, 5, 3)
def havada_bacak(t):
    # Ön bacaklar göğse, arka bacaklar geriye toplanır.
    for k in LEGS:
        o_ = k.startswith('On'); q = 3 * sn(t + (0.1 if k.endswith('Sag') else 0))
        don(k + 'Ust', x=(-28 if o_ else 48) + q); don(k + 'Alt', x=(82 if o_ else 4) + q)
def fly(t):
    # İniş vuruşu hızlı ve düz kanatla; kalkışta uçlar geriden gelir ve kanat hafif toplanır.
    f = t + 0.06 * sn(t)
    kanat(12 + 34 * cs(f), 4 + 7 * sn(f), 20 * cs(f - .1), 24 * cs(f - .2), 5 * max(0, -sn(f)), 9 * max(0, -sn(f)))
    yuksel(-0.10 * cs(f - .08)); don('Govde', x=-2 + 2 * sn(f)); havada_bacak(t)
    don('Boyun', x=8 + 2 * cs(f - .1)); don('Boyun2', x=4 - 3 * cs(f - .15)); don('Bas', x=-8); kuyruk(t, 2, 5, 1)
def glide(t):
    kanat(14 + 3 * sn(t), 5, 4 + 2 * sn(t - .1), 7 + 3 * sn(2 * t - .2)); havada_bacak(t); yuksel(0.02 * sn(t))
    don('Boyun', x=8); don('Boyun2', x=4 + sn(t), z=3 * sn(t)); don('Bas', x=-8, z=3 * sn(t - .1)); kuyruk(t, 5, 2, 1)
KLIP = [('Idle', IDLE_T, idle), ('Walk', WALK_T, walk), ('Run', RUN_T, run), ('Fly', FLY_T, fly), ('Glide', GLIDE_T, glide)]
arm.animation_data_create()
for ad, n, fn in KLIP:
    act = bpy.data.actions.new(ad); act.use_fake_user = True; arm.animation_data.action = act
    for f in range(n + 1):
        for b in pb: b.rotation_quaternion = (1, 0, 0, 0); b.location = (0, 0, 0)
        fn(f / n)
        for b in pb:
            b.keyframe_insert('rotation_quaternion', frame=f)
            if b.name == 'Kok': b.keyframe_insert('location', frame=f)
    tr = arm.animation_data.nla_tracks.new(); tr.name = ad; tr.strips.new(ad, 0, act)
    arm.animation_data.action = None

bl = leg_top
print(f'ADIM_HIZI walk={bl * math.radians(GW) * 2 * math.pi / (WALK_T / FPS):.2f} run={bl * math.radians(GR) * 2 * math.pi / (RUN_T / FPS):.2f}')
q = P[(abs(P[:, 1]) < 0.3 * D) & (abs(P[:, 0]) < 0.1)]
# Oturma yeri: eyerin iki kaşı arasındaki en alçak sırt noktası.
en_iyi = min(((P[(abs(P[:, 1] - y) < 0.05) & (abs(P[:, 0]) < 0.1)][:, 2].max(), y) for y in np.arange(-0.3 * D, 0.3 * D, 0.05)
              if ((abs(P[:, 1] - y) < 0.05) & (abs(P[:, 0]) < 0.1)).any()))
print(f'EYER 0.000 {en_iyi[0]:.3f} {-en_iyi[1]:.3f}')

bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); arm.select_set(True)
for b in pb: b.rotation_quaternion = (1, 0, 0, 0); b.location = (0, 0, 0)
bpy.ops.export_scene.gltf(filepath=out, export_format='GLB', use_selection=True, export_image_format='JPEG', export_jpeg_quality=88,
                          export_animations=True, export_animation_mode='NLA_TRACKS', export_force_sampling=True, export_skins=True, export_def_bones=False)
print('BITTI', name, tri_say(), 'boy', round(H, 2), 'uzunluk', round(P[:, 1].max() - P[:, 1].min(), 2), os.path.getsize(out) // 1024, 'KB')

if prev:
    os.makedirs(prev, exist_ok=True)
    sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.cycles.samples = 8; sc.cycles.use_denoising = False
    w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[1].default_value = 1.6
    sun = bpy.data.objects.new('s', bpy.data.lights.new('s', 'SUN')); sc.collection.objects.link(sun); sun.data.energy = 3; sun.rotation_euler = (0.6, 0.3, 0.4)
    sc.render.resolution_x = 420; sc.render.resolution_y = 320
    cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam
    cam.data.type = 'ORTHO'; cam.data.ortho_scale = max(P[:, 1].max() - P[:, 1].min(), 2 * uc_x) * 1.1
    yon = Vector((0.75, -1, 0.35)).normalized(); cam.location = yon * 20 + Vector((0, 0, SIRT * 0.8)); cam.rotation_euler = yon.to_track_quat('Z', 'Y').to_euler()
    for tr in arm.animation_data.nla_tracks: tr.mute = True
    for ad, n, _ in [('Dinlenme', 1, None)] + KLIP:
        arm.animation_data.action = bpy.data.actions[ad] if ad != 'Dinlenme' else None
        for b in pb: b.rotation_quaternion = (1, 0, 0, 0); b.location = (0, 0, 0)
        for i in range(1 if ad == 'Dinlenme' else 3):
            sc.frame_set(n * i // 3)
            sc.render.filepath = os.path.join(prev, f'{ad}_{i}.png'); bpy.ops.render.render(write_still=True)
