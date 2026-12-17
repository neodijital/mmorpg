# Kalenin ortasını açar: ortadaki Meshy yapılarını (mavi çatılı iç şatolar, arena, bahçeler) vadi_kale.glb'den siler,
# yerlerine tek parça düz bir meydan zemini ("Meydan" nesnesi) koyar. Surlara, anıta ve kenardaki yapılara dokunmaz.
# OKU.md → "Kalenin ortasındaki meydan (kale_meydan.py)".
#
#   python kale_meydan.py -- vadi.json <eski vadi_kale.glb> <yeni vadi_kale.glb> [maske.png]
#
# Ayar: vadi.json → "meydan": {"cokgen": [[x, y], ...]} (kale planı koordinatı: kalenin ortası 0,0; x doğu, y kuzey).
#   - Çokgenin içinde ortası kalan her yüksek yapı (1 m'den yüksek bitişik bölge) bütünüyle silinir (taşan kısmı da).
#   - Ortası dışarıda kalan yapı (sur, anıt, kenardaki şato, çeşme) korunur: çokgen onun 1 m çevresine girmez.
#   - Silinen yerin bütün yüzleri (zemin dahil) gider; yerine "Meydan" (y = 0,04) gelir. İstemci onu taş döşeme
#     gölgelendiricisiyle çizer (Island.cs → BuildCitadel), mini haritada açık taş rengi.
# Sonra vadi_yurunur.py ile vadi.ada yeniden üretilir (meydan yürünür olur).
import bpy, bmesh, sys, json, math
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree
from scipy import ndimage
from matplotlib.path import Path as MPath

a = sys.argv[sys.argv.index('--') + 1:]
cfg = json.load(open(a[0])); src, dst = a[1], a[2]
CX, CZ = cfg['kale_oyun']
poly = np.array(cfg['meydan']['cokgen'], float)
S = 0.5
FLOOR = 0.04

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
kale = [o for o in bpy.data.objects if o.type == 'MESH' and o.name.startswith('Kale_')]
print('kale parçası', len(kale))

def plan_of(bx, by):  # Blender (oyun_x, -oyun_z) → plan
    return bx - CX, CZ + by

# Yükseklik ızgarası (plan), yalnız kalenin kendi yüzeyi.
verts, polys = [], []
for o in kale:
    mw = o.matrix_world; off = len(verts)
    verts += [mw @ v.co for v in o.data.vertices]; polys += [[off + i for i in p.vertices] for p in o.data.polygons]
bvh = BVHTree.FromPolygons(verts, polys)
X0, Y0 = poly.min(0) - 30; X1, Y1 = poly.max(0) + 30
xs = np.arange(X0, X1 + 1e-6, S); ys = np.arange(Y0, Y1 + 1e-6, S)
H = np.full((len(ys), len(xs)), np.nan)
for j, y in enumerate(ys):
    for i, x in enumerate(xs):
        h = bvh.ray_cast(Vector((CX + x, y - CZ, 500)), Vector((0, 0, -1)))
        if h[0] is not None: H[j, i] = h[0].z
GX, GY = np.meshgrid(xs, ys)
inpoly = MPath(poly).contains_points(np.stack([GX.ravel(), GY.ravel()], 1)).reshape(GX.shape)

hi = np.nan_to_num(H, nan=-9) > 1.0
lab, n = ndimage.label(hi)
mask = inpoly.copy()
protect = np.zeros_like(mask)
for k in range(1, n + 1):
    comp = lab == k
    if not (comp & inpoly).any(): continue
    jj, ii = np.nonzero(comp)
    cx, cy = xs[ii].mean(), ys[jj].mean()
    if MPath(poly).contains_point((cx, cy)):
        mask |= ndimage.binary_dilation(comp, iterations=int(2.0 / S))
        print(f'silinen yapı: orta ({cx:.0f}, {cy:.0f}), {comp.sum() * S * S:.0f} m², en yüksek {np.nanmax(H[comp]):.1f} m')
    else:
        protect |= ndimage.binary_dilation(comp, iterations=int(1.0 / S))
        print(f'korunan yapı: orta ({cx:.0f}, {cy:.0f})')
mask &= ~protect
mask = ndimage.binary_opening(mask, iterations=2)       # ince şeritler kalmasın
# Kenar yumuşatılır (testere dişi kalmasın), korunan yapılara yine girilmez.
mask = (ndimage.gaussian_filter(mask.astype(float), 2.0) > 0.5) & ~protect
print('meydan alanı', int(mask.sum() * S * S), 'm²')
if len(a) > 3:
    from PIL import Image
    img = np.zeros(mask.shape + (3,), np.uint8)
    img[..., 0] = np.where(hi, 120, 40); img[..., 1] = np.where(mask, 200, 40); img[..., 2] = np.where(protect, 200, 40)
    Image.fromarray(img[::-1]).save(a[3])

def in_mask(px, py):
    i = np.clip(np.round((px - X0) / S).astype(int), 0, len(xs) - 1)
    j = np.clip(np.round((py - Y0) / S).astype(int), 0, len(ys) - 1)
    inside = (px >= X0) & (px <= X1) & (py >= Y0) & (py <= Y1)
    return inside & mask[j, i]

# Silinecek bölgenin kenarında iri üçgenler bölünür (kenardan taşan zemin silinmesin / delik kalmasın).
band = ndimage.binary_dilation(mask, iterations=4) & ~ndimage.binary_erosion(mask, iterations=4)   # sınırın ±2 m'si
def in_band(px, py):
    i = np.clip(np.round((px - X0) / S).astype(int), 0, len(xs) - 1)
    j = np.clip(np.round((py - Y0) / S).astype(int), 0, len(ys) - 1)
    return (px >= X0) & (px <= X1) & (py >= Y0) & (py <= Y1) & band[j, i]
total = 0
for o in kale:
    bm = bmesh.new(); bm.from_mesh(o.data)
    for it in range(12):
        long_e = [e for e in bm.edges if e.calc_length() > 0.4]
        if long_e:
            mid = np.array([tuple((e.verts[0].co + e.verts[1].co) / 2) for e in long_e])
            ok = in_band(*plan_of(mid[:, 0], mid[:, 1]))
            long_e = [e for e, k in zip(long_e, ok) if k]
        if not long_e: break
        bmesh.ops.subdivide_edges(bm, edges=long_e, cuts=1, use_grid_fill=False)
        bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 3])
    bm.faces.ensure_lookup_table()
    cs = np.array([tuple(f.calc_center_median()) for f in bm.faces]) if len(bm.faces) else np.zeros((0, 3))
    if len(cs):
        px, py = plan_of(cs[:, 0], cs[:, 1])
        kill = in_mask(px, py)
        dead = [f for f, k in zip(bm.faces, kill) if k]
        total += len(dead)
        bmesh.ops.delete(bm, geom=dead, context='FACES')
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
    # Kesik kenara etek: meydanın kenarında kalan zemin (bahçe, kaldırım; meydandan 0,3-0,9 m yüksek) kâğıt gibi havada
    # durmasın, kenarından meydana dik bir taş yüz iner (rengi kenarın kendi dokusundan; yakında taş duvar ayrıntısı).
    uv = bm.loops.layers.uv.active
    bm.edges.ensure_lookup_table()
    bottom = {}
    def low(v):
        if v not in bottom: bottom[v] = bm.verts.new((v.co.x, v.co.y, FLOOR))
        return bottom[v]
    skirt = 0
    for e in list(bm.edges):
        if len(e.link_faces) != 1: continue
        a_, b_ = e.verts
        if a_.co.z < FLOOR + 0.06 and b_.co.z < FLOOR + 0.06: continue
        mid = (a_.co + b_.co) / 2
        mpx, mpy = plan_of(np.array([mid.x]), np.array([mid.y]))
        if not in_band(mpx, mpy)[0]: continue
        f0 = e.link_faces[0]
        uva = uvb = None
        if uv is not None:
            for l in f0.loops:
                if l.vert == a_: uva = l[uv].uv.copy()
                if l.vert == b_: uvb = l[uv].uv.copy()
        out = mid - f0.calc_center_median(); out.z = 0
        quad = [a_, b_, low(b_), low(a_)]
        n = (b_.co - a_.co).cross(Vector((0, 0, -1)))
        if n.dot(out) < 0: quad = quad[::-1]
        try: nf = bm.faces.new(quad)
        except ValueError: continue
        nf.material_index = f0.material_index; nf.smooth = False
        if uv is not None and uva is not None and uvb is not None:
            for l in nf.loops:
                l[uv].uv = uva if l.vert in (a_, bottom.get(a_)) else uvb
        skirt += 1
    print(o.name, 'etek', skirt)
    bm.to_mesh(o.data); bm.free(); o.data.validate(); o.data.update()
print('silinen üçgen', total)
for o in list(kale):
    if len(o.data.polygons) == 0:
        bpy.data.objects.remove(o)

# Meydan zemini: maskenin satır satır dikdörtgenleri (yarım hücre dışa taşar: kalan zeminle arada yarık kalmasın).
bm = bmesh.new()
m2 = ndimage.binary_dilation(mask, iterations=1)
for j in range(len(ys)):
    row = m2[j]; i = 0
    while i < len(xs):
        if not row[i]: i += 1; continue
        k = i
        while k + 1 < len(xs) and row[k + 1]: k += 1
        x0, x1 = xs[i] - S / 2, xs[k] + S / 2; y0, y1 = ys[j] - S / 2, ys[j] + S / 2
        vs = [bm.verts.new((CX + x, y - CZ, FLOOR)) for x, y in ((x0, y0), (x1, y0), (x1, y1), (x0, y1))]
        bm.faces.new(vs)
        i = k + 1
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
for f in bm.faces:
    if f.normal.z < 0: f.normal_flip()
me = bpy.data.meshes.new('Meydan'); bm.to_mesh(me); bm.free()
mat = bpy.data.materials.new('vadi_meydan'); mat.use_nodes = True
mat.node_tree.nodes['Principled BSDF'].inputs['Base Color'].default_value = (0.72, 0.68, 0.6, 1)
me.materials.append(mat)
ob = bpy.data.objects.new('Meydan', me); bpy.context.scene.collection.objects.link(ob)
print('meydan zemini', len(me.polygons), 'dörtgen')

for o in bpy.data.objects: o.select_set(o.type == 'MESH')
bpy.ops.export_scene.gltf(filepath=dst, export_format='GLB', use_selection=True,
                          export_image_format='JPEG', export_jpeg_quality=88, export_normals=True)
np.save(dst + '.maske.npy', np.stack([GX, GY, mask.astype(float)]))
print('BITTI', dst)
