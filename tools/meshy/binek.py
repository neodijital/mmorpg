# Meshy dört ayaklı hayvan (at, ayı...) -> iskeletli, animasyonlu binek GLB.
# Meshy'nin rig API'si yalnız insan biçimli karakterleri iskeletler; dört ayaklılar için iskeleti bu betik kurar:
#   1. Modeli küçültür (üçgen azaltma), ayak tabanı yerde, yüzü +Z (oyunda ileri), istenen boya getirir.
#   2. Bacakları mesh'ten bulur (yere değen dört küme), gövde/boyun/baş/kuyruk ve her bacağa iki kemik koyar.
#   3. Deri ağırlıklarını Blender'ın "bone heat" yöntemiyle verir.
#   4. Üç döngü animasyonu yazar: Idle (soluma, baş ve kuyruk), Walk (dört vuruşlu yürüyüş), Run (dörtnala).
#   5. Eyerin üstünün yerini (binicinin oturacağı nokta) ve animasyonların doğal hızlarını yazar.
# Kullanım:
#   python binek.py -- <texture.fbx> <texture.png> <cikti.glb> <ucgen> <boy_m> <dondur_derece> <ad> [onizleme.png]
# Çıktıdaki "EYER x y z" ve "ADIM_HIZI walk=.. run=.." satırlarını Scripts/Entities/MountView.cs'teki tabloya gir.
import bpy, sys, math, mathutils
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
for _ in range(4):
    if tris <= T * 1.05:
        break
    m = o.modifiers.new('d', 'DECIMATE')
    m.ratio = max(T / tris, 0.1)
    m.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier='d')
    tris = sum(len(p.vertices) - 2 for p in me.polygons)
# Boy ve merkez: ayak tabanı z=0, gövde ortası x=y=0. Baş -Y'de (glTF'de +Z, oyunda ileri).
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

# ---- Bacaklar: yere yakın (boyun %12'si) noktalar dört kümeye ayrılır (ön/arka × sol/sağ).
low = [v for v in V if v.z < 0.12 * H]
ys_low = sorted(v.y for v in low)
ymid = (ys_low[0] + ys_low[-1]) / 2
legs = {}
for key, fy, fx in (('OnSol', -1, 1), ('OnSag', -1, -1), ('ArkaSol', 1, 1), ('ArkaSag', 1, -1)):
    pts = [v for v in low if (v.y - ymid) * fy > 0 and v.x * fx > 0]
    if not pts:
        pts = [v for v in low if (v.y - ymid) * fy > 0]
    c = sum(pts, Vector()) / len(pts)
    legs[key] = Vector((c.x, c.y, min(p.z for p in pts)))
yf = (legs['OnSol'].y + legs['OnSag'].y) / 2
yb = (legs['ArkaSol'].y + legs['ArkaSag'].y) / 2
# Karın: iki bacak çiftinin ortasındaki en alçak gövde noktası.
mid = [v for v in V if abs(v.y - (yf + yb) / 2) < 0.12 * L and abs(v.x) < 0.1 * W]
belly = min(v.z for v in mid)
top = max(v.z for v in mid)  # sırt (eyerin üstü)
if belly < 0.3 * top:  # orta dilime bir bacak girdiyse (adım ortasında model) karın sırtın %45'i sayılır
    belly = 0.45 * top
leg_top = belly + 0.35 * (top - belly)
print('BACAK', {k: tuple(round(x, 2) for x in v) for k, v in legs.items()}, 'karin', round(belly, 2), 'sirt', round(top, 2))

# Baş: önde, bacak çiftinden ileride ve yüksekte kalan noktalar.
head_pts = [v for v in V if v.y < yf - 0.1 * L and v.z > belly]
hy = min(v.y for v in head_pts)
hp = [v for v in head_pts if v.y < hy + 0.18 * L]
head_c = sum(hp, Vector()) / len(hp)
# Kuyruk: arka bacakların gerisi.
tail_pts = [v for v in V if v.y > yb + 0.12 * L and v.z > 0.12 * H]
tail_c = sum(tail_pts, Vector()) / len(tail_pts) if tail_pts else Vector((0, yb + 0.3 * L, belly))
tail_root = Vector((0, max(v.y for v in mid) if False else yb + 0.08 * L, top - 0.08 * (top - belly)))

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
    if parent: b.parent = eb[parent]; b.use_connect = (parent and (eb[parent].tail - Vector(h)).length < 1e-4)
    return b
body_z = (belly + top) / 2
bone('Kok', (0, 0, 0), (0, 0, 0.3 * H), roll_to=Vector((0, -1, 0)))
bone('Govde', (0, yb, body_z), (0, yf, body_z), 'Kok', roll_to=Vector((0, 0, 1)))
neck_base = Vector((0, yf - 0.05 * L, top))
neck_end = Vector((0, (yf + head_c.y) / 2 - 0.05 * L, (top + head_c.z) / 2 + 0.1 * (head_c.z - top)))
bone('Boyun', neck_base, neck_end, 'Govde', roll_to=Vector((0, 0, 1)))
bone('Bas', neck_end, head_c + (head_c - neck_end) * 0.6, 'Boyun', roll_to=Vector((0, 0, 1)))
bone('Kuyruk', tail_root, tail_c + (tail_c - tail_root) * 0.4, 'Govde', roll_to=Vector((0, 0, 1)))
for k, hoof in legs.items():
    front = k.startswith('On')
    knee_z = hoof.z + (0.42 if front else 0.5) * (leg_top - hoof.z)
    up = Vector((hoof.x * 0.9, hoof.y, leg_top))
    knee = Vector((hoof.x, hoof.y + (0.0 if front else 0.03 * L), knee_z))
    bone(k + 'Ust', up, knee, 'Govde')
    bone(k + 'Alt', knee, Vector((hoof.x, hoof.y, hoof.z + 0.02 * H)), k + 'Ust')
bpy.ops.object.mode_set(mode='OBJECT')

# ---- Deri ağırlıkları (bone heat), olmazsa zarf
bpy.ops.object.select_all(action='DESELECT')
o.select_set(True); arm.select_set(True)
bpy.context.view_layer.objects.active = arm
try:
    bpy.ops.object.parent_set(type='ARMATURE_AUTO')
except Exception as e:
    print('bone heat olmadı, zarf:', e)
    bpy.ops.object.parent_set(type='ARMATURE_ENVELOPE')
empty_groups = [g.name for g in o.vertex_groups if not any(g.index in [x.group for x in v.groups] for v in me.vertices[:])]
print('AGIRLIK bos gruplar:', empty_groups)
# Kök kemiği hiçbir noktayı taşımasın.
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

# ---- Animasyonlar. Bacak kemikleri aşağı bakar, yerel X = dünya X: +açı toynağı geriye (+Y), -açı ileri atar.
pb = arm.pose.bones
for b in pb:
    b.rotation_mode = 'XYZ'
LEGS = ['OnSol', 'OnSag', 'ArkaSol', 'ArkaSag']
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

def legs_cycle(t, phases, amp, bend_f, bend_b, lift):
    for k in LEGS:
        ph = phases[k]
        sw = sinp(t, ph)          # +: geride, -: önde
        pb[k + 'Ust'].rotation_euler.x = amp * sw
        # Bacak öne giderken (sw azalırken, cos<0) diz/bilek kırılır, toynak yerden kalkar.
        rec = max(0.0, -cosp(t, ph))
        pb[k + 'Alt'].rotation_euler.x = (bend_f if k.startswith('On') else -bend_b) * rec ** 1.5 + lift * 0

# Dörtnala (Run): 0,6 sn; ön bacaklar birlikte biraz kaymış, arkalar yarım tur sonra.
RUN_T, WALK_T, IDLE_T = 18, 36, 90
AR, AW = math.radians(34), math.radians(17)
def run(t):
    legs_cycle(t, {'OnSol': 0.0, 'OnSag': 0.08, 'ArkaSol': 0.5, 'ArkaSag': 0.58}, AR, math.radians(85), math.radians(30), 0)
    pb['Govde'].rotation_euler.x = math.radians(4) * sinp(t, 0.15)
    pb['Kok'].location.y = 0.05 * H * abs(sinp(t, 0.15)) * 0  # kök yerinde
    pb['Govde'].location.z = 0  # kemik yerel Y ileri; yükselme kök kemiğinde
    pb['Kok'].location = (0, 0.035 * H * (0.5 + 0.5 * sinp(t, 0.4)), 0)  # Kok yukarı bakar: yerel Y = yukarı
    pb['Boyun'].rotation_euler.x = math.radians(-7) * sinp(t, 0.3)
    pb['Bas'].rotation_euler.x = math.radians(5) * sinp(t, 0.45)
    pb['Kuyruk'].rotation_euler.x = math.radians(-18) + math.radians(8) * sinp(t, 0.2)
def walk(t):
    legs_cycle(t, {'ArkaSol': 0.0, 'OnSol': 0.25, 'ArkaSag': 0.5, 'OnSag': 0.75}, AW, math.radians(50), math.radians(30), 0)
    pb['Kok'].location = (0, 0.012 * H * (0.5 + 0.5 * sinp(2 * t, 0)), 0)
    pb['Boyun'].rotation_euler.x = math.radians(-4) * sinp(2 * t, 0.1)
    pb['Kuyruk'].rotation_euler.z = math.radians(6) * sinp(t, 0)
def idle(t):
    pb['Kok'].location = (0, 0.004 * H * sinp(2 * t, 0), 0)
    pb['Boyun'].rotation_euler.x = math.radians(3) * sinp(t, 0) + math.radians(2) * sinp(3 * t, 0.2)
    pb['Bas'].rotation_euler.z = math.radians(4) * sinp(t, 0.3)
    pb['Kuyruk'].rotation_euler.z = math.radians(10) * sinp(2 * t, 0)
make('Run', RUN_T, run)
make('Walk', WALK_T, walk)
make('Idle', IDLE_T, idle)

# Doğal hızlar: duruş evresinin ortasında toynağın geriye kayma hızı = bacak boyu × açısal hız.
leg_len = leg_top - min(v.z for v in legs.values())
v_run = leg_len * AR * 2 * math.pi / (RUN_T / FPS)
v_walk = leg_len * AW * 2 * math.pi / (WALK_T / FPS)
# Eyer: sırtın en yüksek noktası (iki bacak çifti arasında).
sad = max(mid, key=lambda v: v.z)
# glTF/Godot: (x, z, -y)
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
    w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[1].default_value = 1.5
    sun = bpy.data.objects.new('s', bpy.data.lights.new('s', 'SUN')); sc.collection.objects.link(sun); sun.data.energy = 3; sun.rotation_euler = (0.6, 0.3, 0.4)
    sc.render.resolution_x = 512; sc.render.resolution_y = 512; sc.render.resolution_percentage = 60
    cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam
    cam.data.type = 'ORTHO'; cam.data.ortho_scale = max(L, H) * 1.2
    cam.location = (10, 0, H / 2); cam.rotation_euler = (math.radians(90), 0, math.radians(90))
    for act_name, frames in (('Run', RUN_T), ('Walk', WALK_T)):
        arm.animation_data.action = bpy.data.actions[act_name]
        for tr in arm.animation_data.nla_tracks: tr.mute = True
        for i, f in enumerate((0, frames // 4, frames // 2, 3 * frames // 4)):
            sc.frame_set(f)
            sc.render.filepath = prev.replace('.png', f'_{act_name}_{i}.png'); bpy.ops.render.render(write_still=True)
