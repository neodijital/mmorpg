# Meshy'nin kendi iskeletiyle (Meshy Rigging API) rig'lenmiş karakteri, Meshy animasyon kütüphanesinden gelen
# klipleri ve Quaternius silahını tek bir .glb'de birleştirir.
# Kullanım:
#   python animasyon.py -- <rig.glb> <walk.glb> <run.glb> <anim.glb> <quaternius.fbx> <silah_obje> <silah_doku.png> <sinif> <cikti.glb>
# rig/walk/run: rigging görevinin rigged_character_glb_url ve basic_animations walking/running çıktıları,
# anim: action_ids ile istenen birleşik animasyon dosyası (animation_glb_url). Sınıf: savasci|cevik|buyucu|saglikci.
import bpy, sys, math
from mathutils import Vector, Matrix

a = sys.argv[sys.argv.index('--') + 1:]
RIG, WALK, RUN, ANIM, SRC, WEAPON, WEAPON_TEX, CLS, OUT = a[:9]

# Meshy klip adı (küçük harf) → oyunun beklediği ad (CharacterView.Pick bu adlarla eşleştirir)
NAMES = {
    'idle': 'Idle',
    'combat_stance': 'Idle_Combat',
    'hit_reaction': 'RecieveHit',
    'dying_backwards': 'Death',
}
CLASS_NAMES = {
    'savasci': {'right_hand_sword_slash': 'Sword_Attack', 'charged_slash': 'Sword_AttackFast',
                'double_combo_attack': 'Sword_Attack3'},
    'cevik': {'thrust_slash': 'Dagger_Attack', 'left_slash': 'Dagger_Attack2', 'double_blade_spin': 'Dagger_Attack3'},
    'buyucu': {'mage_soell_cast_1': 'Staff_Attack', 'mage_soell_cast': 'Spell1', 'charged_spell_cast': 'Spell2'},
    'saglikci': {'mage_soell_cast_3': 'Staff_Attack', 'mage_soell_cast_2': 'Spell1', 'charged_spell_cast_1': 'Spell2'},
}[CLS]
NAMES.update(CLASS_NAMES)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene

def sel(objs, active=None):
    for o in scene.objects: o.select_set(False)
    for o in objs: o.select_set(True)
    bpy.context.view_layer.objects.active = active or objs[0]

def fcurves(act):
    return [f for l in act.layers for st in l.strips for cb in st.channelbags for f in cb.fcurves]

def load(path):
    before = set(scene.objects)
    acts = set(bpy.data.actions)
    bpy.ops.import_scene.gltf(filepath=path)
    new = [o for o in scene.objects if o not in before]
    return new, [x for x in bpy.data.actions if x not in acts]

# ---------------------------------------------------------------- karakter
objs, _ = load(RIG)
arm = next(o for o in objs if o.type == 'ARMATURE')
body = next(o for o in objs if o.type == 'MESH' and o.parent == arm)
for o in objs:
    if o not in (arm, body): bpy.data.objects.remove(o, do_unlink=True)
arm.name = 'CharacterArmature'; body.name = 'Govde'
for x in list(bpy.data.actions): bpy.data.actions.remove(x)

# ---------------------------------------------------------------- klipler
clips = {}
for path, forced in ((WALK, 'Walk'), (RUN, 'Run'), (ANIM, None)):
    objs, acts = load(path)
    for act in acts:
        full = act.name.lower()
        key = full.split('|')[-1]
        name = forced or NAMES.get(key)
        if forced and 'walk' not in full and 'run' not in full: name = None
        if not name or name in clips:
            bpy.data.actions.remove(act); continue
        act.name = name
        act.use_fake_user = True
        clips[name] = act
    for o in objs: bpy.data.objects.remove(o, do_unlink=True)
print('KLIPLER', sorted(clips))

# Klipler yerinde oynamalı (konumu sunucu belirler): kalçanın baştan sona yatay kaymasını klip boyunca
# doğrusal olarak geri al. Saldırıda ileri atılan karakter sonda geri ışınlanmasın. Ölüm hariç (yere düşüş kalsın).
for name in [n for n in clips if n != 'Death']:
    for fc in fcurves(clips[name]):
        if fc.data_path == 'pose.bones["Hips"].location' and fc.array_index in (0, 2):
            ks = fc.keyframe_points
            k0, k1 = ks[0].co.y, ks[-1].co.y
            f0, f1 = ks[0].co.x, ks[-1].co.x
            for k in ks:
                t = (k.co.x - f0) / max(f1 - f0, 1e-6)
                d = k0 + (k1 - k0) * t - k0
                k.co.y -= d; k.handle_left.y -= d; k.handle_right.y -= d

# ---------------------------------------------------------------- doğal adım hızı (m/sn): ayak yerdeyken geriye kayma hızı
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
            scene.frame_set(f)
            pts.append(arm.matrix_world @ arm.pose.bones[bone].head)
        zmin = min(p.z for p in pts)
        for i in range(1, len(pts)):
            if pts[i].z < zmin + 0.03 and pts[i - 1].z < zmin + 0.03:
                d = pts[i] - pts[i - 1]
                speeds.append(math.hypot(d.x, d.y) * fps)
    arm.animation_data.action = None
    speeds.sort()
    return speeds[len(speeds) // 2] if speeds else 0
print('ADIM_HIZI walk=%.2f run=%.2f' % (stride_speed(clips['Walk']), stride_speed(clips['Run'])))

# ---------------------------------------------------------------- silah (Quaternius RPG Characters, sağ el)
before = set(scene.objects)
bpy.ops.import_scene.fbx(filepath=SRC)
src_objs = [o for o in scene.objects if o not in before]
src = next(o for o in src_objs if o.type == 'ARMATURE')
if src.animation_data: src.animation_data.action = None
src.data.pose_position = 'REST'
bpy.context.view_layer.update()
weapon = next(o for o in src_objs if o.name.startswith(WEAPON))

tb = arm.data.bones['RightHand']
tgt_hand_m = arm.matrix_world @ tb.matrix_local
tgt_dir = (arm.matrix_world.to_3x3() @ (tb.tail_local - tb.head_local)).normalized()
tgt_h = max(v.co.z for v in body.data.vertices) * body.matrix_world.to_scale().z
k = 1.85 / 2.756 * 0.95

# Silahın orijini kabzadır; en uzun ekseninin artı ucu namlu/asa ucu. Dinlenme pozunda (A-pozu, kol aşağıda)
# kılıç/hançer öne ve hafif aşağı, asa başı yukarı ve hafif öne baksın; geniş yüzü kol doğrultusunda dursun.
wd = weapon.data
loc = [Vector(v.co) for v in wd.vertices]
ext = [max(p[i] for p in loc) - min(p[i] for p in loc) for i in range(3)]
ax = ext.index(max(ext))
sign = 1 if max(p[ax] for p in loc) >= -min(p[ax] for p in loc) else -1
if CLS in ('buyucu', 'saglikci'): sign = -sign   # asanın süslü başı uzun ucunda değil: başı yukarı çevir
wa = max((i for i in range(3) if i != ax), key=lambda i: ext[i])
if CLS in ('buyucu', 'saglikci'): d = Vector((0, -0.25, 1)).normalized()
else: d = Vector((0, -1, -0.35)).normalized()
w = (tgt_dir - d * tgt_dir.dot(d)).normalized()
L = [None, None, None]
L[ax] = d * sign
L[wa] = w
third = 3 - ax - wa
c = L[ax].cross(L[wa]) if (third - ax) % 3 == 2 else L[wa].cross(L[ax])
L[third] = c
Rm = Matrix((L[0], L[1], L[2])).transposed()   # sütunlar: yerel x, y, z → dünya
if Rm.determinant() < 0:
    L[third] = -L[third]; Rm = Matrix((L[0], L[1], L[2])).transposed()
grip = tgt_hand_m.to_translation() + tgt_dir * 0.075
sc = weapon.matrix_world.to_scale().x * k
wpn = bpy.data.objects.new('Silah', wd.copy())
scene.collection.objects.link(wpn)
wpn.matrix_world = Matrix.Translation(grip) @ Rm.to_4x4() @ Matrix.Diagonal((sc, sc, sc, 1))
sel([wpn]); bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
wtex = bpy.data.images.load(WEAPON_TEX)
wmat = bpy.data.materials.new(WEAPON); wmat.use_nodes = True
bsdf = wmat.node_tree.nodes['Principled BSDF']
tn = wmat.node_tree.nodes.new('ShaderNodeTexImage'); tn.image = wtex
wmat.node_tree.links.new(tn.outputs['Color'], bsdf.inputs['Base Color'])
bsdf.inputs['Roughness'].default_value = 0.6
wpn.data.materials.clear(); wpn.data.materials.append(wmat)
vg = wpn.vertex_groups.new(name='RightHand'); vg.add(list(range(len(wpn.data.vertices))), 1.0, 'REPLACE')
mw = wpn.matrix_world.copy()
wpn.parent = arm; wpn.matrix_world = mw
mod = wpn.modifiers.new('Armature', 'ARMATURE'); mod.object = arm
for o in src_objs: bpy.data.objects.remove(o, do_unlink=True)

# ---------------------------------------------------------------- gövde malzemesi: yalnız renk dokusu, mat
for m in body.data.materials:
    if m and m.use_nodes:
        b = m.node_tree.nodes.get('Principled BSDF')
        if b:
            b.inputs['Metallic'].default_value = 0.0
            b.inputs['Roughness'].default_value = 0.8
            for l in list(m.node_tree.links):
                if l.to_node == b and l.to_socket.name not in ('Base Color',): m.node_tree.links.remove(l)

# ---------------------------------------------------------------- dışa aktar (her klip ayrı animasyon)
for x in list(bpy.data.actions):
    if x not in clips.values(): bpy.data.actions.remove(x)
for t in list(arm.animation_data.nla_tracks): arm.animation_data.nla_tracks.remove(t)
arm.animation_data.action = clips['Idle']
arm.animation_data.action_slot = clips['Idle'].slots[0]
sel([arm, body, wpn], arm)
bpy.ops.export_scene.gltf(filepath=OUT, export_format='GLB', use_selection=True, export_animation_mode='ACTIONS',
                          export_image_format='JPEG', export_jpeg_quality=85, export_def_bones=True,
                          export_anim_single_armature=True, export_force_sampling=True, export_optimize_animation_size=True)
print('BITTI', OUT, 'tri', sum(len(p.vertices) - 2 for p in body.data.polygons), 'boy', round(tgt_h, 2))
