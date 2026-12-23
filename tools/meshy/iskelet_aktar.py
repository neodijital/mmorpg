# Mevcut (Meshy iskeletli, animasyonlu) bir karakter .glb'sinin iskeletini ve animasyonlarını iskeletsiz yeni bir
# modele aktarır. Eklem yerleri json'dan (x, z; y modelden ölçülür).
# python iskelet_aktar.py -- <eski.glb> <yeni_statik.glb> <eklemler.json> <cikti.glb> [klipler: Idle,Walk,...|hepsi] [silah:1|0]
import bpy, sys, json, math
from mathutils import Vector, Matrix
from mathutils.kdtree import KDTree

a = sys.argv[sys.argv.index('--') + 1:]
OLD, NEW, JS, OUT = a[:4]
CLIPS = a[4] if len(a) > 4 else 'hepsi'
WEAPON = (a[5] if len(a) > 5 else '1') == '1'
J = json.load(open(JS))

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene

def sel(objs, active=None):
    if bpy.context.object and bpy.context.object.mode != 'OBJECT': bpy.ops.object.mode_set(mode='OBJECT')
    for o in scene.objects: o.select_set(False)
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = active or objs[0]

# ---------------------------------------------------------------- eski karakter
bpy.ops.import_scene.gltf(filepath=OLD)
old = next(o for o in scene.objects if o.type == 'ARMATURE')
old_body = next(o for o in scene.objects if o.type == 'MESH' and o.name.startswith('Govde'))
old_wpn = next((o for o in scene.objects if o.type == 'MESH' and o.name.startswith('Silah')), None)
if old.animation_data: old.animation_data.action = None
old.data.pose_position = 'REST'
# armatür nesnesinin ölçeği (glTF'de 0,01) bone heat'i bozar: ölçeği kemiklere uygula, konum anahtarlarını ölçekle
OLDSCALE = old.scale.x
print('ESKI_OLCEK', OLDSCALE, tuple(round(x, 3) for x in old.rotation_quaternion))
for o in scene.objects: o.select_set(o == old)
bpy.context.view_layer.objects.active = old
bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
bpy.context.view_layer.update()
MW = old.matrix_world.copy()
SB = {b.name: (MW @ b.head_local, MW @ b.tail_local, (MW.to_3x3() @ b.matrix_local.to_3x3()).normalized(),
               b.parent.name if b.parent else None, b.use_deform) for b in old.data.bones}
ORDER = [b.name for b in old.data.bones]
if 'head_end' not in SB:   # oyundaki karakterlerde baş ucu kemikleri atılmış: boy oranı için yerleri insan ölçüsünden
    _h, _t, _r, _p, _d = SB['Head']
    SB['head_end'] = (_h + Vector((0, 0, .2)), _h + Vector((0, 0, .25)), _r, 'Head', False)
    SB['headfront'] = (_h + Vector((0, -.1, .08)), _h + Vector((0, -.15, .08)), _r, 'Head', False)
SL = {b.name: (b.head_local.copy(), b.tail_local.copy(), b.matrix_local.to_3x3().normalized()) for b in old.data.bones}
inv = MW.inverted()
actions = list(bpy.data.actions)
wpn_rel = None
if old_wpn is not None and WEAPON:
    hb = old.data.bones['RightHand']
    wpn_rel = (MW @ hb.matrix_local).inverted() @ old_wpn.matrix_world
    old_wpn.parent = None
    old_wpn.matrix_world = MW @ hb.matrix_local @ wpn_rel
    wpn_src_world = old_wpn.matrix_world.copy()
old_hand_len = (SB['RightHand'][1] - SB['RightHand'][0]).length

# ---------------------------------------------------------------- yeni model
before = set(scene.objects)
bpy.ops.import_scene.gltf(filepath=NEW)
newobjs = [o for o in scene.objects if o not in before]
body = next(o for o in newobjs if o.type == 'MESH')
sel([body]); body.parent = None
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
me = body.data
# Modelin içindeki fazlalığı sil (asa, kitap): kutular [xmin,xmax,ymin,ymax,zmin,zmax], korunacak kutular
import bmesh
def inbox(p, b): return b[0] <= p.x <= b[1] and b[2] <= p.y <= b[3] and b[4] <= p.z <= b[5]
def online(p, c):  # [[x0,y0,z0],[x1,y1,z1],r]: z'ye göre doğru üzerindeki noktaya yatay uzaklık
    (x0, y0, z0), (x1, y1, z1), r = c
    if not (z0 - r <= p.z <= z1 + r): return False
    t = (p.z - z0) / (z1 - z0)
    return math.hypot(p.x - (x0 + t * (x1 - x0)), p.y - (y0 + t * (y1 - y0))) < r
if J.get('sil_cizgi'):
    J.setdefault('sil', [])
    _ib = inbox
    def inbox(p, b, _ib=_ib):
        return _ib(p, b) if len(b) == 6 else online(p, b)
    J['sil'] += J['sil_cizgi']
if J.get('sil'):
    bm = bmesh.new(); bm.from_mesh(me)
    dead = [f for f in bm.faces if any(inbox(f.calc_center_median(), b) for b in J['sil'])
            and not any(inbox(f.calc_center_median(), b) for b in J.get('koru', []))]
    bmesh.ops.delete(bm, geom=dead, context='FACES')
    loose = [v for v in bm.verts if not v.link_faces]
    bmesh.ops.delete(bm, geom=loose, context='VERTS')
    bm.to_mesh(me); bm.free()
    print('SILINDI', len(dead))
dx = J.get('kaydir', 0.0)
if dx:
    for v in me.vertices: v.co.x += dx
for poly in me.polygons: poly.use_smooth = True
me.update()
V = [v.co.copy() for v in me.vertices]

def ymid(x, z, r=0.05, rx=None):
    rx = rx or r
    pts = [p.y for p in V if abs(p.x - x) < rx and abs(p.z - z) < r]
    if not pts: return 0.0
    return (min(pts) + max(pts)) / 2

def P(xz, r=0.05, rx=None):  # [x, z] (derinlik modelden ölçülür) ya da [x, z, y] (öne/arkaya bükük kolda derinlik elle)
    return Vector((xz[0], xz[2] if len(xz) > 2 else ymid(xz[0], xz[1], r, rx), xz[1]))

# ---------------------------------------------------------------- eklemler
top = max(p.z for p in V)
hipz, neckz = J['kalca_z'], J['boyun_z']
o_hip, o_neck = SB['Hips'][0].z, SB['neck'][0].z
def mapz(z):  # omurga: eski kalça..boyun aralığını yeniye eşle
    return hipz + (z - o_hip) * (neckz - hipz) / (o_neck - o_hip)
spine_x = J.get('govde_x', 0.0)
H = {}
for n in ('Hips', 'Spine02', 'Spine01', 'Spine', 'neck'):
    z = mapz(SB[n][0].z)
    H[n] = Vector((spine_x, ymid(spine_x, z, 0.04, 0.12), z))
H['Head'] = Vector((J.get('bas_x', spine_x), 0, J['bas_z'])); H['Head'].y = ymid(H['Head'].x, H['Head'].z, 0.04, 0.08)
for side, S in ((1, 'Left'), (-1, 'Right')):
    k = J['sol' if side > 0 else 'sag']
    H[S + 'Arm'] = P(k['omuz'], 0.05)
    H[S + 'ForeArm'] = P(k['dirsek'], 0.04)
    H[S + 'Hand'] = P(k['bilek'], 0.035)
    H['_' + S + 'tip'] = P(k['parmak'], 0.03)
    sh = H[S + 'Arm']
    H[S + 'Shoulder'] = Vector((spine_x + side * abs(SB[S + 'Shoulder'][0].x), sh.y, sh.z + (SB[S + 'Shoulder'][0].z - SB[S + 'Arm'][0].z)))
    H[S + 'UpLeg'] = P(k['kalca'], 0.06)
    H[S + 'Leg'] = P(k['diz'], 0.05)
    H[S + 'Foot'] = P(k['bilek_ayak'], 0.05)
    # ayak parmağı: eski ayak→parmak vektörü, bacak boyuna göre ölçekli
    kl = (H[S + 'UpLeg'] - H[S + 'Foot']).length / (SB[S + 'UpLeg'][0] - SB[S + 'Foot'][0]).length
    H[S + 'ToeBase'] = H[S + 'Foot'] + (SB[S + 'ToeBase'][0] - SB[S + 'Foot'][0]) * kl
    H[S + 'ToeBase'].z = max(H[S + 'ToeBase'].z, 0.03)
kh = (top - H['Head'].z) / (SB['head_end'][0].z - SB['Head'][0].z)
H['head_end'] = H['Head'] + (SB['head_end'][0] - SB['Head'][0]) * kh * 0.92
H['headfront'] = H['Head'] + (SB['headfront'][0] - SB['Head'][0]) * kh
kleg = H['LeftUpLeg'].z / SB['LeftUpLeg'][0].z
# Çömelik/bacakları açık modeller (Tripo çevik): ölçek bacak boyundan; dinlenme pozunda bacaklar düzelince ayaklar
# yerin altına iner, model sonradan yukarı kaydırılır (ayak_yere).
def leglen(D, S='Left'): return (D[S + 'UpLeg'] - D[S + 'Leg']).length + (D[S + 'Leg'] - D[S + 'Foot']).length
if J.get('ayak_yere'):
    kleg = (leglen(H) + leglen(H, 'Right')) / 2 / leglen({k: v[0] for k, v in SB.items()})
    print('BACAK_OLCEK', round(kleg, 3))

# ---------------------------------------------------------------- yeni iskelet (eskiyle aynı ad/hiyerarşi)
ad = bpy.data.armatures.new('CharacterArmature')
arm = bpy.data.objects.new('CharacterArmature', ad)
scene.collection.objects.link(arm)
arm.matrix_world = MW
sel([arm]); bpy.ops.object.mode_set(mode='EDIT')
eb = ad.edit_bones
children = {n: [m for m in ORDER if SB[m][3] == n] for n in ORDER}
CHAIN = {'Hips': 'Spine02', 'Spine': 'neck', 'LeftShoulder': 'LeftArm', 'RightShoulder': 'RightArm'}
for n in ORDER:
    e = eb.new(n)
    hw = H[n]
    c = CHAIN.get(n) or (children[n][0] if len(children[n]) == 1 else None)
    if n.endswith('Hand'): tail = H['_' + n.replace('Hand', '') + 'tip']
    elif c: tail = H[c]
    else: tail = H[n] + (SB[n][1] - SB[n][0]) * (kh if 'head' in n else kleg)
    if (tail - hw).length < 0.01: tail = hw + (SB[n][1] - SB[n][0]).normalized() * 0.03
    e.head = inv @ hw; e.tail = inv @ tail
for n in ORDER:
    if SB[n][3]: eb[n].parent = eb[SB[n][3]]
for n in ORDER: eb[n].use_deform = SB[n][4] and n not in ('head_end', 'headfront')
bpy.ops.object.mode_set(mode='OBJECT')

# ---------------------------------------------------------------- deri ağırlıkları
# Meshy modelleri kopuk parçalardan oluşur, bone heat doğrudan çalışmaz: kapalı bir vekil (voxel remesh) üzerinde
# hesapla, ağırlıkları en yakın yüzeyden gerçek modele aktar.
proxy = body.copy(); proxy.data = body.data.copy(); scene.collection.objects.link(proxy)
rm = proxy.modifiers.new('r', 'REMESH'); rm.mode = 'VOXEL'; rm.voxel_size = J.get('voxel', 0.02)
sel([proxy]); bpy.ops.object.modifier_apply(modifier='r')
pbm = bmesh.new(); pbm.from_mesh(proxy.data); pbm.verts.ensure_lookup_table()
seen = set(); comps = []
for v0 in pbm.verts:
    if v0.index in seen: continue
    st = [v0]; comp = []; seen.add(v0.index)
    while st:
        x = st.pop(); comp.append(x)
        for ed in x.link_edges:
            y = ed.other_vert(x)
            if y.index not in seen: seen.add(y.index); st.append(y)
    comps.append(comp)
comps.sort(key=len, reverse=True)
print('VEKIL_PARCA', [len(c) for c in comps[:5]], len(comps))
bmesh.ops.delete(pbm, geom=[v for cc in comps[1:] if len(cc) < 0.15 * len(comps[0]) for v in cc], context='VERTS')  # küçük kabuklar bone heat'i bozar
pbm.to_mesh(proxy.data); pbm.free()
if len(proxy.data.polygons) > 60000:
    dm = proxy.modifiers.new('d', 'DECIMATE'); dm.ratio = 60000 / len(proxy.data.polygons)
    bpy.ops.object.modifier_apply(modifier='d')
print('VEKIL', len(proxy.data.polygons))
sel([proxy, arm], arm)
bpy.ops.object.parent_set(type='ARMATURE_AUTO')
pu = sum(1 for v in proxy.data.vertices if not any(g.weight > 0.01 for g in v.groups))
print('VEKIL_AGIRLIKSIZ', pu, '/', len(proxy.data.vertices))
if pu > 0.5 * len(proxy.data.vertices): print('UYARI: bone heat tutmadi, "voxel" degerini degistir (0.015, 0.025)')
for b in ad.bones:
    if b.use_deform and b.name not in body.vertex_groups: body.vertex_groups.new(name=b.name)
dt = body.modifiers.new('dt', 'DATA_TRANSFER'); dt.object = proxy
dt.use_vert_data = True; dt.data_types_verts = {'VGROUP_WEIGHTS'}; dt.vert_mapping = 'POLYINTERP_NEAREST'
dt.layers_vgroup_select_src = 'ALL'; dt.layers_vgroup_select_dst = 'NAME'
sel([body]); bpy.ops.object.modifier_apply(modifier='dt')
# Vekilde olmayan yerler (ince, açık yüzeyler: kol, pelerin ucu): kemiğe uzaklıkla ağırlık
from mathutils.bvhtree import BVHTree
pbm2 = bmesh.new(); pbm2.from_mesh(proxy.data); tree = BVHTree.FromBMesh(pbm2)
segs = [(b.name, arm.matrix_world @ b.head_local, arm.matrix_world @ b.tail_local) for b in ad.bones if b.use_deform]
far = 0
for v in me.vertices:
    loc, nrm, idx, dist = tree.find_nearest(v.co)
    if dist is not None and dist < J.get('uzak', 0.03): continue
    far += 1
    ds = []
    for nm, hh, tt in segs:
        ab = tt - hh; t = max(0, min(1, (v.co - hh).dot(ab) / ab.length_squared))
        ds.append(((hh + ab * t - v.co).length, nm))
    ds.sort(); ds = ds[:2]
    w = [1 / max(d, 0.005) ** 4 for d, _ in ds]; tot = sum(w)
    for g in list(v.groups): body.vertex_groups[g.group].remove([v.index])
    for (d, nm), wi in zip(ds, w): body.vertex_groups[nm].add([v.index], wi / tot, 'REPLACE')
print('UZAK_KOSE', far, '/', len(me.vertices))
pbm2.free()
if J.get('debug'):
    for q in J['debug']:
        for nm, ob in (('vekil', proxy), ('govde', body)):
            best = min(ob.data.vertices, key=lambda v: (v.co - Vector(q)).length)
            gs = sorted(((ob.vertex_groups[g.group].name, round(g.weight, 2)) for g in best.groups), key=lambda t: -t[1])[:3]
            print('DEBUG', nm, q, [round(c, 2) for c in best.co], gs)
bpy.data.objects.remove(proxy, do_unlink=True)
body.parent = arm
am = body.modifiers.new('Armature', 'ARMATURE'); am.object = arm
# Başın üstündeki her şey (geniş şapka kenarı, kukuletanın tepesi) yalnız başa bağlansın: uzaklıkla omza/boyna
# bağlanırsa giyim kodu "başlık takılı değil" deyip başı kesince kenar parçaları havada kalır. "bas_ustu": z (m);
# "bas_yani": [|x| en az, z en az] (aşağı eğilen şapka kenarı: boyunluktan uzakta, omuzluğun üstünde).
if J.get('bas_ustu'):
    bz = J['bas_ustu']; nb = 0
    yx, yz = J.get('bas_yani', [9, 9])
    for v in me.vertices:
        if v.co.z < bz and not (abs(v.co.x) >= yx and v.co.z >= yz): continue
        for g in list(v.groups): body.vertex_groups[g.group].remove([v.index])
        body.vertex_groups['Head'].add([v.index], 1.0, 'REPLACE'); nb += 1
    print('BAS_USTU', nb)
# Yukarı uzanan omuzluk (tüy, diken) başa yakınsa uçları başa/boyna bağlanır, baş kesilince ya da dönünce uzar.
# "bas_disi": |x|; bundan dıştaki köşeler baş ve boyundan ayrılır, o yanın omuz ve üst kol ağırlığı kalır.
if J.get('bas_disi'):
    nd = 0
    for v in me.vertices:
        if abs(v.co.x) < J['bas_disi'] or not v.groups: continue   # ağırlıksızlar aşağıda en yakın kemiğe bağlanır
        for ad_ in ('Head', 'neck'):
            gi = body.vertex_groups[ad_].index if ad_ in body.vertex_groups else -1
            if any(g.group == gi and g.weight > 0 for g in v.groups):
                body.vertex_groups[gi].remove([v.index]); nd += 1
        kalan = sum(g.weight for g in v.groups)
        if kalan < 0.05: body.vertex_groups[('Left' if v.co.x > 0 else 'Right') + 'Shoulder'].add([v.index], 1.0, 'REPLACE')
        else:
            for g in v.groups: g.weight /= kalan
    print('BAS_DISI', nd)
# Uzun cübbe/pelerin (etek): kumaşın üst üste katmanları (cübbe, pelerin, önlük) farklı kemiklere bağlanırsa yürürken
# birbirinin içinden geçer, kumaş yırtık gibi görünür. "etek": [z_alt, z_ust, r]: bu yükseklikte bacak ekseninden r'den
# uzak (bacağın kendisi değil, kumaş) köşelerin ağırlığı yalnız (x, z)'ye göre verilir: ortada kalça, yanlara ve aşağı
# indikçe o yanın uyluğu. Aynı (x, z)'deki katmanlar aynı ağırlığı alır, birlikte hareket eder.
# "etek_uyluk": [güç, üs] (0.75, 1): uyluğun payı güç * t^üs; adımda diz kumaşı deliyorsa büyüt (0.95, 0.5).
# "etek_baldir": 0-1, arkadaki kumaşın diz altında baldıra bağlanan payı.
# İsteğe bağlı 4. değer x_max: |x| bundan büyükse dokunulmaz (kola bağlı sarkık geniş yenler etekten sayılmasın).
if J.get('etek'):
    za, zu, rr = J['etek'][:3]; xm = J['etek'][3] if len(J['etek']) > 3 else 9.0; ne = 0
    guc, us = J.get('etek_uyluk', (0.75, 1))
    def legdist(p, S):
        hh, tt = H[S + 'UpLeg'], H[S + 'Foot']; ab = tt - hh
        t = max(0, min(1, (p - hh).dot(ab) / ab.length_squared))
        q = hh + ab * t
        return math.hypot(p.x - q.x, p.y - q.y)
    for v in me.vertices:
        p = v.co
        if not (za <= p.z <= zu) or abs(p.x) > xm: continue
        S = 'Left' if p.x > 0 else 'Right'
        if legdist(p, S) < rr: continue
        t = (zu - p.z) / (zu - za)
        sx = min(1.0, abs(p.x) / 0.15); sx = sx * sx * (3 - 2 * sx)
        wl = guc * t ** us * sx
        for g in list(v.groups): body.vertex_groups[g.group].remove([v.index])
        body.vertex_groups['Hips'].add([v.index], 1 - wl, 'REPLACE')
        # arkadaki kumaş diz altında baldırla kalkar (koşuda geri kalkan ayak deliyordu)
        diz, on = H[S + 'Leg'], H[S + 'ToeBase'].y - H[S + 'Foot'].y
        ark = min(1.0, max(0.0, (p.y - diz.y) * (-1 if on > 0 else 1) / 0.08 + 0.5))
        wb = wl * J.get('etek_baldir', 0) * ark * max(0, min(1, (diz.z + 0.08 - p.z) / 0.25))
        if wb > 0.001: body.vertex_groups[S + 'Leg'].add([v.index], wb, 'REPLACE')
        if wl > 0.001: body.vertex_groups[S + 'UpLeg'].add([v.index], wl - wb, 'REPLACE')
        ne += 1
    print('ETEK', ne)
unw = [v for v in me.vertices if not any(g.weight > 0.01 for g in v.groups)]
print('AGIRLIKSIZ', len(unw), '/', len(me.vertices))
for v in unw:
    best, bd = None, 1e9
    for b in ad.bones:
        if not b.use_deform: continue
        hh, tt = b.head_local, b.tail_local; ab = tt - hh
        t = max(0, min(1, (v.co - hh).dot(ab) / ab.length_squared))
        d = (hh + ab * t - v.co).length
        if d < bd: best, bd = b.name, d
    body.vertex_groups[best].add([v.index], 1.0, 'REPLACE')

# ---------------------------------------------------------------- uzuvları eski dinlenme pozuna çevir, yeni dinlenme pozu yap
sel([arm]); bpy.ops.object.mode_set(mode='POSE')
LIMBS = ('Shoulder', 'Arm', 'ForeArm', 'Hand', 'UpLeg', 'Leg', 'Foot', 'ToeBase')
for n in ORDER:
    if not any(n == s + l for s in ('Left', 'Right') for l in LIMBS): continue
    bpy.context.view_layer.update()
    pb = arm.pose.bones[n]
    cur = (pb.tail - pb.head).normalized()
    want = (SL[n][1] - SL[n][0]).normalized()
    R = cur.rotation_difference(want).to_matrix().to_4x4()
    hd = pb.head.copy()
    pb.matrix = Matrix.Translation(hd) @ R @ Matrix.Translation(-hd) @ pb.matrix
bpy.context.view_layer.update()
bpy.ops.object.mode_set(mode='OBJECT')
sel([body])
mod = next(m for m in body.modifiers if m.type == 'ARMATURE')
bpy.ops.object.modifier_apply(modifier=mod.name)
sel([arm]); bpy.ops.object.mode_set(mode='POSE')
bpy.ops.pose.select_all(action='SELECT'); bpy.ops.pose.armature_apply(selected=False)
bpy.ops.object.mode_set(mode='EDIT')
for e in ad.edit_bones:  # yönelim (roll dahil) eskiyle birebir: klipler aynen oynar
    L = e.length; hd = e.head.copy()
    e.matrix = Matrix.Translation(hd) @ SL[e.name][2].to_4x4()
    e.length = L
if J.get('ayak_yere'):
    want = SB['LeftFoot'][0].z * kleg
    cur = min((arm.matrix_world @ ad.edit_bones[n].head).z for n in ('LeftFoot', 'RightFoot'))
    dz = want - cur
    d_loc = arm.matrix_world.inverted().to_3x3() @ Vector((0, 0, dz))
    for e in ad.edit_bones: e.head += d_loc; e.tail += d_loc
    bpy.ops.object.mode_set(mode='OBJECT')
    d_m = body.matrix_world.inverted().to_3x3() @ Vector((0, 0, dz))
    for v in me.vertices: v.co += d_m
    me.update()
    print('YUKARI', round(dz, 3))
bpy.ops.object.mode_set(mode='OBJECT')
body.parent = arm; body.matrix_parent_inverse = arm.matrix_world.inverted()
m = body.modifiers.new('Armature', 'ARMATURE'); m.object = arm

# ---------------------------------------------------------------- silah (eskisi, yeni elin aynı yerine)
wpn = None
if wpn_rel is not None:
    hb = arm.data.bones['RightHand']
    wpn = old_wpn
    wpn.matrix_world = arm.matrix_world @ hb.matrix_local @ wpn_rel
    for mm in list(wpn.modifiers): wpn.modifiers.remove(mm)
    wpn.parent = arm; wpn.matrix_parent_inverse = arm.matrix_world.inverted()
    wpn.vertex_groups.clear()
    vg = wpn.vertex_groups.new(name='RightHand'); vg.add(list(range(len(wpn.data.vertices))), 1.0, 'REPLACE')
    mm = wpn.modifiers.new('Armature', 'ARMATURE'); mm.object = arm
    wpn.name = 'Silah'

# ---------------------------------------------------------------- klipler
keep = None if CLIPS == 'hepsi' else set(CLIPS.split(','))
clips = []
kloc = kleg * OLDSCALE
for act in actions:
    nm = act.name.split('|')[-1]
    if keep and nm not in keep: bpy.data.actions.remove(act); continue
    for fc in [f for l in act.layers for st in l.strips for cb in st.channelbags for f in cb.fcurves]:
        if fc.data_path.endswith('location'):
            for kp in fc.keyframe_points:
                kp.co.y *= kloc; kp.handle_left.y *= kloc; kp.handle_right.y *= kloc
    act.name = nm; act.use_fake_user = True
    clips.append(act)
print('KLIPLER', sorted(c.name for c in clips))

arm.animation_data_create()
def stride_speed(act):
    arm.animation_data.action = act
    if act.slots: arm.animation_data.action_slot = act.slots[0]
    fps = scene.render.fps
    f0, f1 = int(act.frame_range[0]), int(act.frame_range[1])
    speeds = []
    for bone in ('LeftToeBase', 'RightToeBase'):
        pts = []
        for f in range(f0, f1 + 1):
            scene.frame_set(f); pts.append(arm.matrix_world @ arm.pose.bones[bone].head)
        zmin = min(p.z for p in pts)
        for i in range(1, len(pts)):
            if pts[i].z < zmin + 0.03 and pts[i - 1].z < zmin + 0.03:
                d = pts[i] - pts[i - 1]; speeds.append(math.hypot(d.x, d.y) * fps)
    arm.animation_data.action = None
    speeds.sort()
    return speeds[len(speeds) // 2] if speeds else 0
byname = {c.name: c for c in clips}
if 'Walk' in byname and 'Run' in byname:
    print('ADIM_HIZI walk=%.2f run=%.2f' % (stride_speed(byname['Walk']), stride_speed(byname['Run'])))

# ---------------------------------------------------------------- dışa aktar
for o in list(scene.objects):
    if o not in (arm, body, wpn): bpy.data.objects.remove(o, do_unlink=True)
for x in list(bpy.data.actions):
    if x not in clips: bpy.data.actions.remove(x)
idle = byname.get('Idle', clips[0])
arm.animation_data.action = idle
if idle.slots: arm.animation_data.action_slot = idle.slots[0]
objs = [o for o in (arm, body, wpn) if o]
sel(objs, arm)
bpy.ops.export_scene.gltf(filepath=OUT, export_format='GLB', use_selection=True, export_animation_mode='ACTIONS',
                          export_image_format='JPEG', export_jpeg_quality=85, export_def_bones=True,
                          export_anim_single_armature=True, export_force_sampling=True, export_optimize_animation_size=True)
print('BITTI', OUT, 'tri', sum(len(p.vertices) - 2 for p in me.polygons))
