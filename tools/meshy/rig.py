# Meshy (iskeletsiz, A-pozu) karakter modelini Quaternius "RPG Characters" iskeletine oturtur,
# animasyonları aktarır, silahı ekler ve .glb olarak dışa aktarır.
# Kullanım: python rig.py -- <meshy.fbx> <meshy_albedo.png> <quaternius.fbx> <silah_obje_adi> <silah_doku.png> <cikti.glb> [boy_m]
import bpy, sys, math, os
from mathutils import Vector, Matrix, Quaternion
from mathutils.kdtree import KDTree

a = sys.argv[sys.argv.index('--') + 1:]
MESHY, ALBEDO, SRC, WEAPON, WEAPON_TEX, OUT = a[:6]
H = float(a[6]) if len(a) > 6 else 1.85
TEX_SIZE = 1024

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene

def sel(objs, active=None):
    bpy.ops.object.mode_set(mode='OBJECT') if bpy.context.object and bpy.context.object.mode != 'OBJECT' else None
    for o in scene.objects: o.select_set(False)
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = active or (objs[0] if objs else None)

# ---------------------------------------------------------------- kaynak iskelet + animasyonlar
bpy.ops.import_scene.fbx(filepath=SRC)
src = [o for o in scene.objects if o.type == 'ARMATURE'][0]
src.name = 'SRC'
src_objs = [o for o in scene.objects if o is not src]
if src.animation_data: src.animation_data.action = None
src.data.pose_position = 'REST'
bpy.context.view_layer.update()
weapon = next(o for o in src_objs if o.name.startswith(WEAPON))
fps = scene.render.fps
SB = {b.name: (src.matrix_world @ b.head_local, src.matrix_world @ b.tail_local,
               (src.matrix_world.to_3x3() @ b.matrix_local.to_3x3()).normalized()) for b in src.data.bones}
src_actions = [act for act in bpy.data.actions]

# ---------------------------------------------------------------- Meshy modeli
before = set(scene.objects)
bpy.ops.import_scene.fbx(filepath=MESHY)
body = [o for o in scene.objects if o not in before and o.type == 'MESH'][0]
body.name = 'Govde'
sel([body]); bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
me = body.data
zs = [v.co.z for v in me.vertices]
zmin, zmax = min(zs), max(zs)
s = H / (zmax - zmin)
cx = sum(v.co.x for v in me.vertices) / len(me.vertices)
for v in me.vertices:
    v.co = Vector(((v.co.x - cx) * s, v.co.y * s, (v.co.z - zmin) * s))
me.update()
V = [v.co.copy() for v in me.vertices]
kd = KDTree(len(V))
for i, p in enumerate(V): kd.insert(p, i)
kd.balance()

def centroid(p, r, side=0):
    pts = [co for co, i, d in kd.find_range(p, r) if side == 0 or co.x * side > 0]
    if not pts: return p.copy()
    return sum(pts, Vector()) / len(pts)

def slice_centroid(z, xmin, xmax, band=0.012):
    pts = [p for p in V if abs(p.z - z) < band * H and xmin <= p.x <= xmax]
    if not pts: return None
    return sum(pts, Vector()) / len(pts)

# Gövde ekseni (y) farklı yüksekliklerde
def spine_y(z):
    c = slice_centroid(z, -0.06 * H, 0.06 * H)
    return c.y if c else 0.0

J = {}
# omurga: kaynak z değerlerini parça parça doğrusal eşle
src_lm = [0.0, SB['UpperLeg.L'][0].z, SB['UpperArm.L'][0].z, SB['Neck'][0].z, SB['Head'][0].z, SB['Head'][1].z]
tgt_lm = [0.0, 0.515 * H, 0.815 * H, 0.835 * H, 0.865 * H, 0.985 * H]
def mapz(z):
    for i in range(len(src_lm) - 1):
        if z <= src_lm[i + 1] or i == len(src_lm) - 2:
            t = (z - src_lm[i]) / (src_lm[i + 1] - src_lm[i])
            return tgt_lm[i] + t * (tgt_lm[i + 1] - tgt_lm[i])
k_spine = (tgt_lm[-1] - tgt_lm[1]) / (src_lm[-1] - src_lm[1])

# kollar
for side, sfx in ((1, '.L'), (-1, '.R')):
    side_pts = [p for p in V if p.x * side > 0.16 * H and p.z > 0.35 * H]
    tip = max(side_pts, key=lambda p: p.x * side)
    tipc = centroid(tip, 0.04 * H, side)
    sh = Vector((side * 0.105 * H, 0, 0.812 * H)); sh.y = spine_y(sh.z)
    d = (tipc - sh).normalized()
    wrist = tipc - d * 0.085 * H
    wrist = centroid(wrist, 0.03 * H, side)
    elbow = sh.lerp(wrist, 0.48)
    elbow = centroid(elbow, 0.035 * H, side)
    clav = Vector((side * 0.02 * H, sh.y, 0.79 * H))
    J['Shoulder' + sfx] = (clav, sh)
    J['UpperArm' + sfx] = (sh, elbow)
    J['LowerArm' + sfx] = (elbow, wrist)
    J['_wrist' + sfx] = wrist
    J['_tip' + sfx] = tipc
    # bacaklar
    def leg_x(z):
        c = slice_centroid(z, 0.01 * H if side > 0 else -0.14 * H, 0.14 * H if side > 0 else -0.01 * H)
        x = abs(c.x) if c else 0.055 * H
        return side * min(max(x, 0.035 * H), 0.08 * H), (c.y if c else 0.0)
    hx, hy = leg_x(0.47 * H)
    kx, ky = leg_x(0.28 * H)
    ax, ay = leg_x(0.06 * H)
    hip = Vector((hx, spine_y(0.5 * H), 0.505 * H))
    knee = Vector((kx, ky, 0.28 * H))
    ankle = Vector((ax, ay, 0.055 * H))
    J['UpperLeg' + sfx] = (hip, knee)
    J['LowerLeg' + sfx] = (knee, ankle)

# ---------------------------------------------------------------- hedef iskelet
arm_data = bpy.data.armatures.new('CharacterArmature')
arm = bpy.data.objects.new('CharacterArmature', arm_data)
scene.collection.objects.link(arm)
sel([arm]); bpy.ops.object.mode_set(mode='EDIT')
eb = arm_data.edit_bones
HAND = {'Fist', 'Fist1', 'Fist2', 'Fist2.L_end', 'Thumb1', 'Thumb2', 'Weapon'}
def base(n): return n.split('.')[0]
src_arm_len = {sfx: (SB['LowerArm' + sfx][1] - SB['UpperArm' + sfx][0]).length for sfx in ('.L', '.R')}
for b in src.data.bones:
    n = b.name
    if n.endswith('_end'): continue
    h, t, R = SB[n]
    e = eb.new(n)
    sfx = '.L' if n.endswith('.L') else '.R' if n.endswith('.R') else ''
    if n in J:
        e.head, e.tail = J[n]
    elif base(n) in HAND and sfx:
        # el: kaynağın el ağacını bileğe katı olarak taşı (ölçek + kol yönüne döndür)
        w_s = SB['LowerArm' + sfx][1]
        w_t = J['_wrist' + sfx]
        k = (w_t - J['UpperArm' + sfx][0]).length / src_arm_len[sfx]
        rot = (SB['LowerArm' + sfx][1] - SB['LowerArm' + sfx][0]).normalized().rotation_difference(
            (w_t - J['LowerArm' + sfx][0]).normalized())
        e.head = w_t + rot @ ((h - w_s) * k)
        e.tail = w_t + rot @ ((t - w_s) * k)
    elif base(n) in ('Foot', 'PoleTarget'):
        ankle = J['LowerLeg' + sfx][1]
        k = 0.66
        e.head = Vector((ankle.x, ankle.y, 0)) + (h - Vector((SB['LowerLeg' + sfx][1].x, SB['LowerLeg' + sfx][1].y, 0))) * k
        e.tail = e.head + (t - h) * k
    else:
        # omurga, kök
        def mp(p): return Vector((p.x * k_spine, spine_y(mapz(p.z)) + p.y * 0.3, mapz(p.z)))
        e.head = mp(h)
        e.tail = e.head + (t - h).normalized() * max((mp(t) - mp(h)).length, 0.02)
    e.roll = 0
for b in src.data.bones:
    if b.name.endswith('_end') or not b.parent: continue
    eb[b.name].parent = eb[b.parent.name]
    if (eb[b.name].head - eb[b.parent.name].tail).length < 1e-4: eb[b.name].use_connect = True
DEFORM = {'Body', 'Hips', 'Abdomen', 'Torso', 'Neck', 'Head', 'Shoulder', 'UpperArm', 'LowerArm', 'Fist', 'Fist1', 'Fist2',
          'Thumb1', 'Thumb2', 'UpperLeg', 'LowerLeg'}
for e in eb: e.use_deform = base(e.name) in DEFORM
bpy.ops.object.mode_set(mode='OBJECT')

# ---------------------------------------------------------------- deri ağırlıkları (bone heat)
sel([body, arm], arm)
bpy.ops.object.parent_set(type='ARMATURE_AUTO')
unweighted = sum(1 for v in me.vertices if not any(g.weight > 0.01 for g in v.groups))
print('AGIRLIKSIZ_KOSE', unweighted, '/', len(me.vertices))
if unweighted > 0.02 * len(me.vertices):
    # bone heat başarısız: zarf (envelope) yerine en yakın kemik
    print('UYARI: bone heat eksik, en yakın kemik ağırlıkları ekleniyor')
for v in me.vertices:
    if any(g.weight > 0.01 for g in v.groups): continue
    best, bd = None, 1e9
    for b in arm_data.bones:
        if not b.use_deform: continue
        hh, tt = b.head_local, b.tail_local
        ab = tt - hh
        tpar = max(0, min(1, (v.co - hh).dot(ab) / ab.length_squared))
        d = (hh + ab * tpar - v.co).length
        if d < bd: best, bd = b.name, d
    body.vertex_groups[best].add([v.index], 1.0, 'REPLACE')

# ---------------------------------------------------------------- A-pozundan kaynağın T-pozuna getir, dinlenme pozu yap
sel([arm]); bpy.ops.object.mode_set(mode='POSE')
def order(b, out):
    out.append(b.name)
    for c in b.children: order(c, out)
names = []
for b in arm_data.bones:
    if not b.parent: order(b, names)
for n in names:
    if base(n) not in ('UpperArm', 'LowerArm', 'UpperLeg', 'LowerLeg', 'Shoulder'): continue
    bpy.context.view_layer.update()
    pb = arm.pose.bones[n]
    cur = (pb.tail - pb.head).normalized()
    want = (SB[n][1] - SB[n][0]).normalized()
    R = cur.rotation_difference(want).to_matrix().to_4x4()
    hd = pb.head.copy()
    pb.matrix = Matrix.Translation(hd) @ R @ Matrix.Translation(-hd) @ pb.matrix
bpy.context.view_layer.update()
bpy.ops.object.mode_set(mode='OBJECT')
sel([body])
mod = next(m for m in body.modifiers if m.type == 'ARMATURE')
bpy.ops.object.modifier_apply(modifier=mod.name)
sel([arm]); bpy.ops.object.mode_set(mode='POSE')
bpy.ops.pose.select_all(action='SELECT')
bpy.ops.pose.armature_apply(selected=False)
bpy.ops.object.mode_set(mode='EDIT')
# dinlenme yönelimlerini (roll dahil) kaynakla birebir aynı yap
for e in arm_data.edit_bones:
    R = SB[e.name][2]
    L = e.length
    hd = e.head.copy()
    e.matrix = Matrix.Translation(hd) @ R.to_4x4()
    e.length = L
bpy.ops.object.mode_set(mode='OBJECT')
m = body.modifiers.new('Armature', 'ARMATURE'); m.object = arm

# ---------------------------------------------------------------- silah
arm_data.bones['Weapon.R'].use_deform = True
wtex = bpy.data.images.load(WEAPON_TEX)
wm = bpy.data.materials.new(WEAPON); wm.use_nodes = True
bsdf = wm.node_tree.nodes['Principled BSDF']
tn = wm.node_tree.nodes.new('ShaderNodeTexImage'); tn.image = wtex
wm.node_tree.links.new(tn.outputs['Color'], bsdf.inputs['Base Color'])
bsdf.inputs['Roughness'].default_value = 0.6
wpn = bpy.data.objects.new('Silah', weapon.data.copy())
scene.collection.objects.link(wpn)
wpn.data.materials.clear(); wpn.data.materials.append(wm)
pbone = weapon.parent_bone
sb_mat = Matrix.Translation(SB[pbone][0]) @ SB[pbone][2].to_4x4()
rel = sb_mat.inverted() @ weapon.matrix_world
kw = 0.55
tb = arm_data.bones[pbone]
tmat = arm.matrix_world @ tb.matrix_local
rel_t = Matrix.Translation(rel.to_translation() * kw) @ rel.to_quaternion().to_matrix().to_4x4() @ Matrix.Diagonal(rel.to_scale() * kw).to_4x4()
wpn.matrix_world = tmat @ rel_t
sel([wpn]); bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
vg = wpn.vertex_groups.new(name=pbone); vg.add(list(range(len(wpn.data.vertices))), 1.0, 'REPLACE')
wpn.parent = arm
wm2 = wpn.modifiers.new('Armature', 'ARMATURE'); wm2.object = arm

# ---------------------------------------------------------------- gövde malzemesi (yalnız renk dokusu, 1024)
img = bpy.data.images.load(ALBEDO)
img.scale(TEX_SIZE, TEX_SIZE)
bm = bpy.data.materials.new('Govde'); bm.use_nodes = True
bsdf = bm.node_tree.nodes['Principled BSDF']
tn = bm.node_tree.nodes.new('ShaderNodeTexImage'); tn.image = img
bm.node_tree.links.new(tn.outputs['Color'], bsdf.inputs['Base Color'])
bsdf.inputs['Roughness'].default_value = 0.8
bsdf.inputs['Metallic'].default_value = 0.0
me.materials.clear(); me.materials.append(bm)

# ---------------------------------------------------------------- animasyonlar
k_loc = J['UpperLeg.L'][0].z / SB['UpperLeg.L'][0].z
arm.animation_data_create()
KEEP = ('idle', 'walk', 'run', 'attack', 'spell', 'death', 'recievehit')
for act in src_actions:
    short = act.name.split('|')[-1]
    sl = short.lower()
    if not any(k in sl for k in KEEP) or 'recievehit_' in sl: continue
    na = act.copy(); na.name = short
    for fc in [f for l in na.layers for st in l.strips for cb in st.channelbags for f in cb.fcurves]:
        if fc.data_path.endswith('location'):
            for kp in fc.keyframe_points:
                kp.co.y *= k_loc; kp.handle_left.y *= k_loc; kp.handle_right.y *= k_loc
    tr = arm.animation_data.nla_tracks.new(); tr.name = short
    st = tr.strips.new(short, int(na.frame_range[0]), na)
    if na.slots: st.action_slot = na.slots[0]
    tr.mute = False

# ---------------------------------------------------------------- dışa aktar
for o in list(scene.objects):
    if o not in (arm, body, wpn): bpy.data.objects.remove(o, do_unlink=True)
body.parent = arm
sel([arm, body, wpn], arm)
bpy.ops.export_scene.gltf(filepath=OUT, export_format='GLB', use_selection=True, export_animation_mode='NLA_TRACKS',
                          export_image_format='JPEG', export_jpeg_quality=85, export_def_bones=True,
                          export_anim_single_armature=True, export_force_sampling=True, export_optimize_animation_size=True)
print('BITTI', OUT, 'tri', sum(len(p.vertices) - 2 for p in me.polygons))
