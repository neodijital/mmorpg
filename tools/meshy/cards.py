# Ağır bitki modelini (ağaç/çimen, milyonlarca üçgen) telefona uygun "fotoğraf kartı"na çevirir:
# modelin üç açıdan saydam arka planlı görüntüsü çekilir (2x2 doku atlası), her açı için tek dörtgenlik bir OBJ yazılır.
# Sonuç: 2 üçgen + bir doku (milyonlarca üçgen yerine).
# Kullanım: python cards.py -- <model.fbx> <cikti_klasoru> <ad> <agac|cimen> [atlas_px]
import bpy, sys, math, os
from mathutils import Vector

a = sys.argv[sys.argv.index('--') + 1:]
SRC, OUTDIR, NAME, MODE = a[:4]
ATLAS = int(a[4]) if len(a) > 4 else 1024
TREE = MODE == 'agac'
os.makedirs(OUTDIR, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
bpy.ops.import_scene.fbx(filepath=SRC)
objs = [o for o in sc.objects if o.type == 'MESH']
for o in objs:
    o.select_set(True)
bpy.context.view_layer.objects.active = objs[0]
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
pts = [v.co for o in objs for v in o.data.vertices]
zmin = min(p.z for p in pts); zmax = max(p.z for p in pts)
cx = (min(p.x for p in pts) + max(p.x for p in pts)) / 2
cy = (min(p.y for p in pts) + max(p.y for p in pts)) / 2
s = 1.0 / (zmax - zmin)
for o in objs:
    for v in o.data.vertices:
        v.co = Vector(((v.co.x - cx) * s, (v.co.y - cy) * s, (v.co.z - zmin) * s))
    o.data.update()
R = max(math.hypot(v.co.x, v.co.y) for o in objs for v in o.data.vertices)
SIDE = max(1.0, 2 * R) * 1.02           # kart kenarı (model boyu = 1)
print('R', R, 'SIDE', SIDE)

# ışık: yukarıdan güneş + düz ortam (her açıdan aynı)
w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True
w.node_tree.nodes['Background'].inputs['Color'].default_value = (1, 1, 1, 1)
w.node_tree.nodes['Background'].inputs['Strength'].default_value = 0.9
sun = bpy.data.lights.new('sun', 'SUN'); sun.energy = 2.2; sun.angle = 0.3
so = bpy.data.objects.new('sun', sun); sc.collection.objects.link(so); so.rotation_euler = (math.radians(25), 0, math.radians(30))

sc.render.engine = 'CYCLES'; sc.cycles.samples = 24; sc.cycles.device = 'CPU'; sc.cycles.use_denoising = True
sc.render.film_transparent = True
sc.view_settings.view_transform = 'Standard'
sc.render.image_settings.file_format = 'PNG'; sc.render.image_settings.color_mode = 'RGBA'
tile = ATLAS // 2
sc.render.resolution_x = sc.render.resolution_y = tile * 2   # 2x çek, sonra küçült (kenarlar yumuşak)

cam = bpy.data.cameras.new('c'); cam.type = 'ORTHO'; cam.ortho_scale = SIDE; cam.clip_end = 100
co = bpy.data.objects.new('c', cam); sc.collection.objects.link(co); sc.camera = co

views = [0, 60, 120] if TREE else [0, 60, 120]
shots = []
for i, ang in enumerate(views):
    r = math.radians(ang)
    d = Vector((math.sin(r), -math.cos(r), 0))       # kameranın durduğu yön
    co.location = Vector((0, 0, SIDE / 2)) + d * 10
    co.rotation_euler = (math.pi / 2, 0, r)
    p = f'/tmp/cards_{NAME}_{i}.png'; sc.render.filepath = p
    bpy.ops.render.render(write_still=True); shots.append(p)
if TREE:
    co.location = Vector((0, 0, 10)); co.rotation_euler = (0, 0, 0)
    p = f'/tmp/cards_{NAME}_top.png'; sc.render.filepath = p
    bpy.ops.render.render(write_still=True); shots.append(p)

# atlas 2x2: 0 1 / 2 top (çimende 3. kare boş kalmasın diye 0'ın kopyası)
atlas = bpy.data.images.new('atlas', ATLAS, ATLAS, alpha=True)
import numpy as np
A = np.zeros((ATLAS, ATLAS, 4), dtype=np.float32)
cells = [(0, 1), (1, 1), (0, 0), (1, 0)]            # (sütun, satır) — satır 1 = üst yarı (Blender görüntüsü alttan başlar)
srcs = shots + ([shots[0]] if not TREE else [])
for k, p in enumerate(srcs[:4]):
    im = bpy.data.images.load(p); im.scale(tile, tile)
    px = np.array(im.pixels[:], dtype=np.float32).reshape(tile, tile, 4)
    c, rrow = cells[k]
    A[rrow * tile:(rrow + 1) * tile, c * tile:(c + 1) * tile] = px
atlas.pixels = A.ravel()
atlas.filepath_raw = os.path.join(OUTDIR, NAME + '.png'); atlas.file_format = 'PNG'; atlas.save()

def uv_of(k):
    c, rrow = cells[k]
    u0, v0 = c * 0.5, rrow * 0.5
    return u0, v0

# OBJ'ler (Godot doğrudan Mesh olarak alır): her açı için ayrı dosya, <ad>_a/_b/_c.obj, tek dikey dörtgen (2 üçgen).
# Oyun (Nature.cs CardMat) kartı Y ekseninde kameraya döndürür (billboard), bu yüzden kartlar çaprazlanmaz; her ağaç
# rastgele bir açının görüntüsünü alır. Normal yukarı: kart her yandan eşit aydınlanır. Ağacın tepe görüntüsü kullanılmaz.
h = SIDE / 2
eps = 0.004
ztop = min(SIDE, 1.04)          # kartın boyu ≈ modelin boyu (geniş çimende karenin üstü boş: oraya kart koyma)
for k in range(len(views)):
    u0, v0 = uv_of(k)
    vtop = v0 + 0.5 * ztop / SIDE
    sub = NAME + '_' + 'abc'[k]
    lines = [f'mtllib {NAME}.mtl', f'o {sub}', 'vn 0 1 0', f'usemtl {NAME}']
    for (x, y) in ((-h, 0), (h, 0), (h, ztop), (-h, ztop)):
        lines.append(f'v {x:.5f} {y:.5f} 0'.replace(' 0.00000 ', ' 0 '))
    for (u, v) in ((u0 + eps, v0 + eps), (u0 + 0.5 - eps, v0 + eps), (u0 + 0.5 - eps, vtop - eps), (u0 + eps, vtop - eps)):
        lines.append(f'vt {u:.5f} {v:.5f}')
    lines += ['f 1/1/1 2/2/1 3/3/1', 'f 1/1/1 3/3/1 4/4/1']
    open(os.path.join(OUTDIR, sub + '.obj'), 'w').write('\n'.join(lines) + '\n')
open(os.path.join(OUTDIR, NAME + '.mtl'), 'w').write(f'newmtl {NAME}\nKd 1 1 1\nmap_Kd {NAME}.png\n')
print('BITTI', NAME, 'kart', len(views))
