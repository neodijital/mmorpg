# Meshy iki ayaklı binek kuşu (koşucu kuş, kartal başlı binek...) -> iskeletli, animasyonlu binek GLB.
# binek.py'nin iki ayaklı sürümü (Meshy'nin rig API'si yalnız insan biçimlileri iskeletler):
#   1. Modeli küçültür (üçgen azaltma), ayak tabanı yerde, yüzü +Z (oyunda ileri), istenen boya getirir.
#   2. İki bacağı mesh'ten bulur (yere değen iki küme); gövde, boyun, baş, kuyruk, iki kanat ve her bacağa
#      üç kemik (uyluk, inik, ayak) koyar.
#   3. Deri ağırlıklarını Blender'ın "bone heat" yöntemiyle verir.
#   4. Üç döngü animasyonu yazar: Idle (soluma, baş çevirme, kanat oynatma), Walk (boyun öne arkaya),
#      Run (iki ayaklı koşu, gövde iner kalkar, kanatlar hafif açılır).
#   5. Eyerin oturma yerini ve animasyonların doğal hızlarını yazar.
# Kullanım:
#   python binek_kus.py -- <texture.fbx> <texture.png> <cikti.glb> <ucgen> <boy_m> <dondur_derece> <ad> [onizleme.png]
# Çıktıdaki "EYER x y z" ve "ADIM_HIZI walk=.. run=.." satırlarını Scripts/Entities/MountView.cs'teki tabloya gir.
import bpy, sys, math
from mathutils import Vector

a = sys.argv[sys.argv.index('--') + 1:]
src, albedo, out, T, H, yaw, name = a[0], a[1], a[2], int(a[3]), float(a[4]), float(a[5]), a[6]
prev = a[7] if len(a) > 7 else None
FPS = 30

bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.render.fps = FPS
bpy.ops.import_scene.fbx(filepath=src)
for o in list(sc.objects):
    if o.type != 'MESH':
        bpy.data.objects.remove(o)
o = [x for x in sc.objects if x.type == 'MESH'][0]
bpy.context.view_layer.objects.active = o
o.select_set(True)
o.rotation_euler.z += math.radians(yaw)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
me = o.data
tris = sum(len(p.vertices) - 2 for p in me.polygons)
for _ in range(5):
    if tris <= T * 1.05:
        break
    m = o.modifiers.new('d', 'DECIMATE')
    m.ratio = max(T / tris, 0.1)
    m.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier='d')
    tris = sum(len(p.vertices) - 2 for p in me.polygons)
zs = [v.co.z for v in me.vertices]; xs = [v.co.x for v in me.vertices]; ys = [v.co.y for v in me.vertices]
cx = (min(xs) + max(xs)) / 2; cy = (min(ys) + max(ys)) / 2; zmin = min(zs); s = H / (max(zs) - zmin)
for v in me.vertices:
    v.co = ((v.co.x - cx) * s, (v.co.y - cy) * s, (v.co.z - zmin) * s)
me.update()
for p in me.polygons:
    p.use_smooth = True
V = [v.co.copy() for v in me.vertices]
L = max(v.y for v in V) - min(v.y for v in V)
W = max(v.x for v in V) - min(v.x for v in V)

# ---- Bacaklar: yere yakın (boyun %10'u) noktalar sol/sağ iki kümeye ayrılır.
low = [v for v in V if v.z < 0.10 * H]
legs = {}
for key, fx in (('Sol', 1), ('Sag', -1)):
    pts = [v for v in low if v.x * fx > 0]
    c = sum(pts, Vector()) / len(pts)
    legs[key] = Vector((c.x, c.y, min(p.z for p in pts)))
yl = (legs['Sol'].y + legs['Sag'].y) / 2
# Gövde dilimi: bacakların üstünde, ortada.
mid = [v for v in V if abs(v.y - yl) < 0.08 * L and abs(v.x) < 0.06 * W]
belly = min(v.z for v in mid if v.z > 0.25 * H)
top = max(v.z for v in mid)
body_z = belly + 0.4 * (top - belly)
hip_z = belly + 0.25 * (top - belly)
print('BACAK', {k: tuple(round(x, 2) for x in v) for k, v in legs.items()}, 'karin', round(belly, 2), 'sirt', round(top, 2))

# Baş: en öndeki ve yüksekteki noktalar.
front_y = min(v.y for v in V)
hp = [v for v in V if v.y < front_y + 0.2 * L and v.z > 0.6 * H]
head_c = sum(hp, Vector()) / len(hp)
# Göğüs (gövdenin önü) ve kuyruk.
chest_y = yl - 0.22 * L
tail_pts = [v for v in V if v.y > yl + 0.3 * L]
tail_c = sum(tail_pts, Vector()) / len(tail_pts)
tail_end = Vector((0, max(v.y for v in V), tail_c.z))
# Kanatlar: yanlarda dışarıda kalan noktalar.
wings = {}
for key, fx in (('Sol', 1), ('Sag', -1)):
    pts = [v for v in V if v.x * fx > 0.32 * W and v.z > belly]
    c = sum(pts, Vector()) / len(pts)
    back = max(pts, key=lambda v: v.y)
    wings[key] = (Vector((fx * 0.22 * W, chest_y + 0.05 * L, top - 0.15 * (top - belly))), Vector((c.x, back.y, back.z)))

# ---- İskelet
arm_data = bpy.data.armatures.new('Iskelet')
arm = bpy.data.objects.new('Iskelet', arm_data)
sc.collection.objects.link(arm)
bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode='EDIT')
eb = arm_data.edit_bones
def bone(n, h, t, parent=None, roll_to=Vector((0, 1, 0))):
    b = eb.new(n); b.head = h; b.tail = t
    b.align_roll(roll_to)
    if parent: b.parent = eb[parent]
    return b
bone('Kok', (0, 0, 0), (0, 0, 0.3 * H), roll_to=Vector((0, -1, 0)))
bone('Govde', (0, yl + 0.2 * L, body_z), (0, chest_y, body_z), 'Kok', roll_to=Vector((0, 0, 1)))
neck_base = Vector((0, chest_y + 0.02 * L, top - 0.1 * (top - belly)))
neck_end = Vector((0, (neck_base.y + head_c.y) / 2 + 0.04 * L, (neck_base.z + head_c.z) / 2 + 0.05 * H))
bone('Boyun', neck_base, neck_end, 'Govde', roll_to=Vector((0, 0, 1)))
bone('Bas', neck_end, Vector((0, front_y + 0.02 * L, head_c.z)), 'Boyun', roll_to=Vector((0, 0, 1)))
bone('Kuyruk', Vector((0, yl + 0.22 * L, body_z + 0.1 * (top - belly))), tail_end, 'Govde', roll_to=Vector((0, 0, 1)))
for k, (r, tip) in wings.items():
    bone('Kanat' + k, r, tip, 'Govde', roll_to=Vector((0, 0, 1)))
for k, foot in legs.items():
    hip = Vector((foot.x * 0.8, yl - 0.02 * L, hip_z))
    knee = Vector((foot.x, yl - 0.04 * L, 0.36 * H))  # tüylü uyluğun alt ucu (kuşun geri kırılan eklemi)
    ankle = Vector((foot.x, foot.y + 0.02 * L, foot.z + 0.05 * H))
    bone(k + 'Ust', hip, knee, 'Govde')
    bone(k + 'Alt', knee, ankle, k + 'Ust')
    bone(k + 'Ayak', ankle, Vector((foot.x, foot.y - 0.09 * L, foot.z + 0.02 * H)), k + 'Alt')
bpy.ops.object.mode_set(mode='OBJECT')

bpy.ops.object.select_all(action='DESELECT')
o.select_set(True); arm.select_set(True)
bpy.context.view_layer.objects.active = arm
try:
    bpy.ops.object.parent_set(type='ARMATURE_AUTO')
except Exception as e:
    print('bone heat olmadı, zarf:', e)
    bpy.ops.object.parent_set(type='ARMATURE_ENVELOPE')
used = set(g.group for v in me.vertices for g in v.groups if g.weight > 0.01)
print('AGIRLIK bos gruplar:', [g.name for g in o.vertex_groups if g.index not in used])
if 'Kok' in o.vertex_groups:
    o.vertex_groups.remove(o.vertex_groups['Kok'])

# ---- Malzeme (yalnız renk dokusu, 1024 px)
img = bpy.data.images.load(albedo); img.scale(1024, 1024)
mat = bpy.data.materials.new(name); mat.use_nodes = True
bsdf = mat.node_tree.nodes['Principled BSDF']; t = mat.node_tree.nodes.new('ShaderNodeTexImage'); t.image = img
mat.node_tree.links.new(t.outputs['Color'], bsdf.inputs['Base Color'])
bsdf.inputs['Roughness'].default_value = 0.85; bsdf.inputs['Metallic'].default_value = 0.0
me.materials.clear(); me.materials.append(mat)
o.name = name

# ---- Animasyonlar. Bacak kemikleri aşağı bakar, yerel X = dünya X: +açı ayağı geriye (+Y), -açı ileri atar.
pb = arm.pose.bones
for b in pb:
    b.rotation_mode = 'XYZ'
def sinp(t, ph): return math.sin(2 * math.pi * (t + ph))
def cosp(t, ph): return math.cos(2 * math.pi * (t + ph))

def make(action_name, frames, fn):
    arm.animation_data_create()
    act = bpy.data.actions.new(action_name)
    act.use_fake_user = True
    arm.animation_data.action = act
    for f in range(frames + 1):
        t = f / frames
        sc.frame_set(f)
        for b in pb:
            b.rotation_euler = (0, 0, 0); b.location = (0, 0, 0)
        fn(t)
        for b in pb:
            b.keyframe_insert('rotation_euler', frame=f)
            b.keyframe_insert('location', frame=f)
    tr = arm.animation_data.nla_tracks.new(); tr.name = action_name
    tr.strips.new(action_name, 0, act)
    arm.animation_data.action = None
    return act

def legs_cycle(t, amp, fold, toe):
    for k, ph in (('Sol', 0.0), ('Sag', 0.5)):
        sw = sinp(t, ph)                  # +: geride, -: önde
        rec = max(0.0, -cosp(t, ph))      # bacak öne gelirken: ayak yerden kalkar, inik bükülür
        pb[k + 'Ust'].rotation_euler.x = amp * sw - fold * 0.35 * rec
        pb[k + 'Alt'].rotation_euler.x = fold * rec ** 1.3
        pb[k + 'Ayak'].rotation_euler.x = -toe * rec + toe * 0.4 * max(0.0, sw)

RUN_T, WALK_T, IDLE_T = 16, 30, 90
AR, AW = math.radians(32), math.radians(18)
def run(t):
    legs_cycle(t, AR, math.radians(70), math.radians(40))
    pb['Kok'].location = (0, 0.03 * H * (0.5 + 0.5 * cosp(2 * t, 0.05)), 0)  # Kok yukarı bakar: yerel Y = yukarı
    pb['Govde'].rotation_euler.x = math.radians(-6)  # gövde öne eğik
    pb['Govde'].rotation_euler.y = math.radians(3) * sinp(t, 0)
    pb['Boyun'].rotation_euler.x = math.radians(10) + math.radians(5) * sinp(2 * t, 0.2)
    pb['Bas'].rotation_euler.x = math.radians(-8)
    pb['Kuyruk'].rotation_euler.x = math.radians(-6) + math.radians(5) * sinp(2 * t, 0.3)
    for k, sx in (('Sol', 1), ('Sag', -1)):
        pb['Kanat' + k].rotation_euler.z = sx * (math.radians(12) + math.radians(8) * sinp(2 * t, 0.1))
def walk(t):
    legs_cycle(t, AW, math.radians(55), math.radians(35))
    pb['Kok'].location = (0, 0.012 * H * (0.5 + 0.5 * cosp(2 * t, 0)), 0)
    pb['Govde'].rotation_euler.y = math.radians(2) * sinp(t, 0)
    # Kuş yürüyüşü: baş her adımda öne uzanıp geri çekilir.
    pb['Boyun'].rotation_euler.x = math.radians(7) * sinp(2 * t, 0.1)
    pb['Bas'].rotation_euler.x = math.radians(-6) * sinp(2 * t, 0.1)
    pb['Kuyruk'].rotation_euler.z = math.radians(5) * sinp(t, 0)
def idle(t):
    pb['Kok'].location = (0, 0.004 * H * sinp(2 * t, 0), 0)
    pb['Boyun'].rotation_euler.x = math.radians(3) * sinp(t, 0)
    pb['Bas'].rotation_euler.z = math.radians(18) * sinp(t, 0.1) * abs(sinp(t, 0.1))  # sağa sola bakar
    pb['Kuyruk'].rotation_euler.z = math.radians(6) * sinp(2 * t, 0)
    for k, sx in (('Sol', 1), ('Sag', -1)):
        pb['Kanat' + k].rotation_euler.z = sx * math.radians(4) * max(0.0, sinp(3 * t, 0.3)) ** 4
make('Run', RUN_T, run)
make('Walk', WALK_T, walk)
make('Idle', IDLE_T, idle)

leg_len = hip_z - min(v.z for v in legs.values())
v_run = leg_len * AR * 2 * math.pi / (RUN_T / FPS)
v_walk = leg_len * AW * 2 * math.pi / (WALK_T / FPS)
# Eyer: sırtın orta çizgisinin profilinde ön kaş (en yüksek tepe) ile arka kaşın arasındaki çukur.
prof = {}
for v in V:
    if abs(v.x) < 0.03 * W and yl - 0.15 * L < v.y < yl + 0.35 * L:
        k = round(v.y / (0.02 * L))
        prof[k] = max(prof.get(k, -1), v.z)
prof = {k: z for k, z in prof.items() if z > top - 0.15 * H}  # seyrek dilimlerdeki boşlukları at
ks = sorted(prof)
pommel = max(ks[:len(ks) // 2], key=lambda k: prof[k])
cantle = max([k for k in ks if k > pommel + 0.1 / 0.02], key=lambda k: prof[k])
between = [k for k in ks if pommel < k < cantle]
low_k = min(between, key=lambda k: prof[k])
sad = Vector((0, (pommel + cantle) / 2 * 0.02 * L, prof[low_k]))
print('EYER_KAS on', round(pommel * 0.02 * L, 2), round(prof[pommel], 2), 'arka', round(cantle * 0.02 * L, 2), round(prof[cantle], 2))
print(f'EYER {sad.x:.3f} {sad.z:.3f} {-sad.y:.3f}')
print(f'ADIM_HIZI walk={v_walk:.2f} run={v_run:.2f}')

bpy.ops.object.select_all(action='DESELECT')
o.select_set(True); arm.select_set(True)
bpy.ops.export_scene.gltf(filepath=out, export_format='GLB', use_selection=True, export_image_format='JPEG',
                          export_jpeg_quality=85, export_normals=True, export_animations=True,
                          export_animation_mode='NLA_TRACKS', export_force_sampling=True, export_skins=True,
                          export_def_bones=False)
print('BITTI', name, tris, 'boy', H, 'uzunluk', round(L, 2))

if prev:
    sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.cycles.samples = 10; sc.cycles.use_denoising = False
    w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[1].default_value = 3
    sun = bpy.data.objects.new('s', bpy.data.lights.new('s', 'SUN')); sc.collection.objects.link(sun); sun.data.energy = 4; sun.rotation_euler = (0.6, 0.3, 0.4)
    sc.render.resolution_x = 512; sc.render.resolution_y = 512; sc.render.resolution_percentage = 60
    cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam
    cam.data.type = 'ORTHO'; cam.data.ortho_scale = max(L, H) * 1.2
    cam.location = (10, 0, H / 2); cam.rotation_euler = (math.radians(90), 0, math.radians(90))
    for act_name, frames in (('Run', RUN_T), ('Walk', WALK_T), ('Idle', IDLE_T)):
        arm.animation_data.action = bpy.data.actions[act_name]
        for tr in arm.animation_data.nla_tracks: tr.mute = True
        for i, f in enumerate((0, frames // 4, frames // 2, 3 * frames // 4)):
            sc.frame_set(f)
            sc.render.filepath = prev.replace('.png', f'_{act_name}_{i}.png'); bpy.ops.render.render(write_still=True)
