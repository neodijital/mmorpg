# Meshy'de yapılmış bir adayı/haritayı şehirsiz bir oyun haritası yapar (ada_hazirla.py'nin çıktısından).
# ada_kur.py'den farkı: tek şehir yerine birden çok düz alan (PvP kampları, geçitler) ve ayarlar bir JSON dosyasında.
# OKU.md → "PvP haritası".
#   python harita_kur.py -- <ayar.json> <cikti_klasoru>
# ayar.json:
#   ad          çıktı dosyalarının adı (<ad>.glb, <ad>.ada, <ad>_harita.jpg)
#   blend       ada_hazirla.py'nin çıktısı; doku: Meshy'nin renk dokusu (png); doku_px: oyundaki doku boyu
#   dikey       yükseklik çarpanı (yamaçlar yürünebilsin diye basık)
#   model_merkez / oyun_merkez: modeldeki bu nokta (ada_hazirla ölçeği, +y kuzey) oyunda bu noktaya (x, z) gelir
#   duzler      [{x, z, yaricap, gecis}] oyun koordinatında düzlenecek daireler (yarıçap içi dümdüz, geçiş boyunca karışır).
#               İlk düz alanın yüksekliği 0 olur; ulaşılabilirlik oradan başlar.
#   ulasilmali  [[x, z], ...] ilk düz alandan yürünerek ulaşılması gereken yerler (kamplar, geçitler, giriş)
import bpy, bmesh, sys, json, struct, math, numpy as np
from collections import deque
from mathutils import Vector
from mathutils.bvhtree import BVHTree

a = sys.argv[sys.argv.index('--') + 1:]
cfg = json.load(open(a[0], encoding='utf-8'))
outdir = a[1]
name = cfg['ad']
vmul = float(cfg.get('dikey', 1.0))
size = float(cfg.get('boyut', 1024))
texpx = int(cfg.get('doku_px', 4096))
mcx, mcy = cfg.get('model_merkez', [0, 0])
gcx, gcz = cfg.get('oyun_merkez', [size / 2, size / 2])
flats = cfg.get('duzler', [])
CELL = 2.0
CHUNK = 128.0

bpy.ops.wm.open_mainfile(filepath=cfg['blend'])
o = bpy.data.objects['Ada']
me = o.data

# 1) Köşeleri oyun koordinatına taşı: Blender (x, y, z) = (harita_x, -harita_z, yükseklik); glTF→Godot (x, z, -y).
co = np.empty(len(me.vertices) * 3, dtype=np.float64); me.vertices.foreach_get('co', co); co = co.reshape(-1, 3)
mx = co[:, 0] - mcx + gcx
mz = -(co[:, 1] - mcy) + gcz
h = co[:, 2] * vmul
co[:, 0] = mx; co[:, 1] = -mz; co[:, 2] = h
me.vertices.foreach_set('co', co.astype(np.float32).ravel()); me.update()

# 2) Düz alanlar: her dairenin içindeki yüzeyin ortanca yüksekliği; ilk dairenin yüksekliği 0 olur.
bvh0 = BVHTree.FromObject(o, bpy.context.evaluated_depsgraph_get())
targets = []
for f in flats:
    hs = []
    R = f['yaricap']
    for r in range(0, int(R) + 1, 3):
        n = max(1, int(2 * math.pi * r / 3))
        for k in range(n):
            t = 2 * math.pi * k / n
            hit = bvh0.ray_cast(Vector((f['x'] + r * math.cos(t), -(f['z'] + r * math.sin(t)), 5000)), Vector((0, 0, -1)))
            if hit[0] is not None: hs.append(hit[0].z)
    assert hs, f'düz alan ({f["x"]}, {f["z"]}) modelin dışında'
    targets.append(float(np.median(hs)))
base = targets[0] if targets else 0.0
print('duz alan yukseklikleri', [round(t - base, 2) for t in targets])
h = h - base
# Yalnız üst yüzeydeki köşeler düzlenir: adanın altı (uçan adanın alt yüzü) yukarı çekilirse zeminin içinden çıkar.
top = np.zeros(len(h), bool)
for f in flats:
    near = np.nonzero(np.hypot(mx - f['x'], mz - f['z']) < f['yaricap'] + f.get('gecis', 20))[0]
    for k in near:
        hit = bvh0.ray_cast(Vector((mx[k], -mz[k], 5000)), Vector((0, 0, -1)))
        top[k] = hit[0] is not None and co[k, 2] > hit[0].z - 2.0
for f, tgt in zip(flats, targets):
    d = np.hypot(mx - f['x'], mz - f['z'])
    t = np.clip((d - f['yaricap']) / max(f.get('gecis', 20), 1e-3), 0, 1); w = (1 - t * t * (3 - 2 * t)) * top
    h = h * (1 - w) + (tgt - base) * w
co[:, 2] = h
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
# Sunucudaki eğim kuralı (2 m'de 2 m'den fazla fark) + boşluk; ilk düz alandan ulaşılamayan yerler de kapalı.
lim = 1.0 * CELL
blk = np.zeros((N, N), bool)
blk |= np.abs(Hq[:-1, :-1] - Hq[:-1, 1:]) > lim
blk |= np.abs(Hq[1:, :-1] - Hq[1:, 1:]) > lim
blk |= np.abs(Hq[:-1, :-1] - Hq[1:, :-1]) > lim
blk |= np.abs(Hq[:-1, 1:] - Hq[1:, 1:]) > lim
blk |= void[:-1, :-1] | void[:-1, 1:] | void[1:, :-1] | void[1:, 1:]
reach = np.zeros((N, N), bool)
si, sj = int(flats[0]['x'] / CELL), int(flats[0]['z'] / CELL)
assert not blk[sj, si], 'ilk düz alanın ortası yürünemez çıktı'
q = deque([(si, sj)]); reach[sj, si] = True
while q:
    i, j = q.popleft()
    for di, dj in ((1, 0), (-1, 0), (0, 1), (0, -1)):
        ni, nj = i + di, j + dj
        if 0 <= ni < N and 0 <= nj < N and not reach[nj, ni] and not blk[nj, ni]:
            reach[nj, ni] = True; q.append((ni, nj))
for x, z in cfg.get('ulasilmali', []):
    assert reach[int(z / CELL), int(x / CELL)], f'({x}, {z}) ilk düz alandan yürünerek ulaşılamıyor'
mask = ~reach  # sunucu eğim kuralını kendisi de uygular; dosyadaki maske "ulaşılamaz/boşluk"
with open(f'{outdir}/{name}.ada', 'wb') as fo:
    fo.write(b'ADA1'); fo.write(struct.pack('<If', N, CELL))
    fo.write(raw.tobytes()); fo.write(mask.astype(np.uint8).tobytes())
print('yukseklik', np.nanmin(H), np.nanmax(H), 'yurunur', round(reach.mean(), 3), 'alan m2', int(reach.sum() * CELL * CELL))

# 4) Doku: tek malzeme, küçültülmüş renk dokusu.
img = bpy.data.images.load(cfg['doku']); img.scale(texpx, texpx); img.name = name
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
