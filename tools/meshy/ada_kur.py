# Meshy adasını oyun haritası yapar (ada_hazirla.py'nin çıktısından). OKU.md → "Ada haritası".
#   python ada_kur.py -- <hazir.blend> <texture.png> <cikti_klasoru> <ad> <dikey_carpan> <sehir_mx> <sehir_my> \
#                        <harita_x> <harita_z> <duz_yaricap> <duz_gecis> [boyut=1024] [doku=4096]
# sehir_mx/my: şehrin modeldeki yeri (hazirla'nın metre ölçeğinde, adanın ortası 0,0; +y kuzey).
# harita_x/z: şehrin oyundaki yeri (genel.yaml → sehir.x/z). Şehrin yüksekliği 0 olur, duz_yaricap içi dümdüz,
# duz_gecis boyunca yavaşça adaya karışır (sunucudaki düzleştirmeyle aynı eğri).
# Çıktı:
#   <ad>.glb          128 m'lik parçalar (Ada_i_j), tek doku (doku px, JPEG)
#   <ad>.ada          yükseklik haritası + yürünemez kareler (sunucu ve istemci AYNI dosyayı okur)
#   <ad>_harita.jpg   mini harita için üstten görünüş (1 px = 1 m; satır = z, sütun = x)
import bpy, bmesh, sys, struct, math, numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

a = sys.argv[sys.argv.index('--') + 1:]
blend, tex, outdir, name = a[0], a[1], a[2], a[3]
vmul, smx, smy, cx, cz, R, B = map(float, a[4:11])
size = float(a[11]) if len(a) > 11 else 1024.0
texpx = int(a[12]) if len(a) > 12 else 4096
CELL = 2.0
CHUNK = 128.0

bpy.ops.wm.open_mainfile(filepath=blend)
o = bpy.data.objects['Ada']
me = o.data

def smooth(e0, e1, x):
    t = min(max((x - e0) / (e1 - e0), 0.0), 1.0)
    return t * t * (3 - 2 * t)

# 1) Şehrin yerindeki yükseklik (modelde, dikey çarpandan sonra): ortanca.
bvh0 = BVHTree.FromObject(o, bpy.context.evaluated_depsgraph_get())
hs = []
for r in range(0, int(R) + 1, 6):
    for k in range(max(1, int(2 * math.pi * r / 6))):
        t = 2 * math.pi * k / max(1, int(2 * math.pi * r / 6))
        h = bvh0.ray_cast(Vector((smx + r * math.cos(t), smy + r * math.sin(t), 5000)), Vector((0, 0, -1)))
        if h[0] is not None: hs.append(h[0].z * vmul)
city_h = float(np.median(hs))
print('sehir yuksekligi (model)', city_h, 'olcum', len(hs))

# 2) Köşeleri oyun koordinatına taşı: Blender (x, y, z) = (harita_x, -harita_z, yükseklik); glTF→Godot (x, z, -y).
co = np.empty(len(me.vertices) * 3, dtype=np.float64); me.vertices.foreach_get('co', co); co = co.reshape(-1, 3)
mx = co[:, 0] - smx + cx
mz = -(co[:, 1] - smy) + cz
h = co[:, 2] * vmul - city_h
d = np.hypot(mx - cx, mz - cz)
t = np.clip((d - R) / B, 0, 1); flat = 1 - t * t * (3 - 2 * t)
h = h * (1 - flat)
co[:, 0] = mx; co[:, 1] = -mz; co[:, 2] = h
me.vertices.foreach_set('co', co.astype(np.float32).ravel()); me.update()

# 3) Yükseklik haritası: her 2 m'de yukarıdan ışın, ilk çarptığı yüzey. Çarpmazsa boşluk (ada dışı).
bvh = BVHTree.FromObject(o, bpy.context.evaluated_depsgraph_get())
N = int(round(size / CELL)); V = N + 1
H = np.full((V, V), np.nan)
for j in range(V):
    for i in range(V):
        hit = bvh.ray_cast(Vector((i * CELL, -j * CELL, 5000)), Vector((0, 0, -1)))
        if hit[0] is not None: H[j, i] = hit[0].z
void = np.isnan(H)
# Ham değer: uint16, yükseklik = ham / 50 - 200 (2 cm hassasiyet). 0 = boşluk.
raw = np.where(void, 0, np.clip(np.round((np.nan_to_num(H) + 200) * 50), 1, 65535)).astype('<u2')
Hq = raw.astype(np.float64) / 50.0 - 200.0
# Sunucudaki eğim kuralı (2 m'de 2 m'den fazla fark) + boşluk; şehirden ulaşılamayan yerler de kapalı.
lim = 1.0 * CELL
blk = np.zeros((N, N), bool)
blk |= np.abs(Hq[:-1, :-1] - Hq[:-1, 1:]) > lim
blk |= np.abs(Hq[1:, :-1] - Hq[1:, 1:]) > lim
blk |= np.abs(Hq[:-1, :-1] - Hq[1:, :-1]) > lim
blk |= np.abs(Hq[:-1, 1:] - Hq[1:, 1:]) > lim
blk |= void[:-1, :-1] | void[:-1, 1:] | void[1:, :-1] | void[1:, 1:]
from collections import deque
reach = np.zeros((N, N), bool)
si, sj = int(cx / CELL), int(cz / CELL)
assert not blk[sj, si], 'şehir merkezi yürünemez çıktı'
q = deque([(si, sj)]); reach[sj, si] = True
while q:
    i, j = q.popleft()
    for di, dj in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        ni, nj = i + di, j + dj
        if 0 <= ni < N and 0 <= nj < N and not reach[nj, ni] and not blk[nj, ni]:
            reach[nj, ni] = True; q.append((ni, nj))
mask = ~reach  # sunucu eğim kuralını kendisi de uygular; dosyadaki maske "ulaşılamaz/boşluk"
with open(f'{outdir}/{name}.ada', 'wb') as f:
    f.write(b'ADA1'); f.write(struct.pack('<If', N, CELL))
    f.write(raw.tobytes()); f.write(mask.astype(np.uint8).tobytes())
print('yukseklik', np.nanmin(H), np.nanmax(H), 'yurunur', round(reach.mean(), 3), 'alan m2', int(reach.sum() * CELL * CELL))
np.save(f'{outdir}/{name}_reach.npy', reach)

# 4) Doku: tek malzeme, küçültülmüş renk dokusu.
img = bpy.data.images.load(tex); img.scale(texpx, texpx); img.name = name
mat = bpy.data.materials.new(name); mat.use_nodes = True
bs = mat.node_tree.nodes['Principled BSDF']; tn = mat.node_tree.nodes.new('ShaderNodeTexImage'); tn.image = img
mat.node_tree.links.new(tn.outputs['Color'], bs.inputs['Base Color']); bs.inputs['Roughness'].default_value = 0.9
me.materials.clear(); me.materials.append(mat)
for p in me.polygons: p.use_smooth = True

# 5) Mini harita: üstten dik görüntü (doku, ışıksız).
sc = bpy.context.scene
sc.render.engine = 'CYCLES'; sc.cycles.samples = 4; sc.cycles.device = 'CPU'
sc.render.resolution_x = sc.render.resolution_y = int(size)
w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True
w.node_tree.nodes['Background'].inputs[0].default_value = (0.05, 0.07, 0.10, 1)
mm = bpy.data.materials.new('mini'); mm.use_nodes = True; nt = mm.node_tree
em = nt.nodes.new('ShaderNodeEmission'); t2 = nt.nodes.new('ShaderNodeTexImage'); t2.image = img
nt.links.new(t2.outputs['Color'], em.inputs['Color']); nt.links.new(em.outputs[0], nt.nodes['Material Output'].inputs[0])
me.materials[0] = mm
cam = bpy.data.cameras.new('c'); cam.type = 'ORTHO'; cam.ortho_scale = size; cam.clip_end = 20000
co_ = bpy.data.objects.new('c', cam); sc.collection.objects.link(co_); sc.camera = co_
co_.location = (size / 2, -size / 2, 3000); co_.rotation_euler = (0, 0, 0)
sc.render.image_settings.file_format = 'JPEG'; sc.render.image_settings.quality = 85
sc.render.filepath = f'{outdir}/{name}_harita.jpg'
bpy.ops.render.render(write_still=True)
me.materials[0] = mat

# 6) 128 m'lik parçalara böl (yüzün ortasına göre), her parça ayrı nesne (uzaktakiler çizilmez).
nc = int(math.ceil((size + 400) / CHUNK))
bm = bmesh.new(); bm.from_mesh(me)
groups = {}
for f in bm.faces:
    c = f.calc_center_median()
    key = (int(math.floor((c.x + 200) / CHUNK)), int(math.floor((-c.y + 200) / CHUNK)))
    groups.setdefault(key, []).append(f.index)
bm.free()
objs = []
for (gi, gj), faces in sorted(groups.items()):
    bm = bmesh.new(); bm.from_mesh(me); bm.faces.ensure_lookup_table()
    keep = set(faces)
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.index not in keep], context='FACES')
    nm = bpy.data.meshes.new(f'Ada_{gi}_{gj}'); bm.to_mesh(nm); bm.free()
    nm.materials.append(mat)
    ob = bpy.data.objects.new(f'Ada_{gi}_{gj}', nm); sc.collection.objects.link(ob); objs.append(ob)
bpy.data.objects.remove(o)
for ob in bpy.data.objects: ob.select_set(ob in objs)
bpy.ops.export_scene.gltf(filepath=f'{outdir}/{name}.glb', export_format='GLB', use_selection=True,
                          export_image_format='JPEG', export_jpeg_quality=88, export_normals=True)
print('BITTI parcalar', len(objs), 'ucgen', sum(len(ob.data.polygons) for ob in objs))
