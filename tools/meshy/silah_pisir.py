# Tripo'nun milyon üçgenli "silah sayfasını" (tek mesh'te yan yana silahlar) silah silah ayırır ve her birine KENDİ dokusunu
# pişirir. silah_kit.py sayfanın ortak dokusunu 512 px'e küçülttüğü için 5-6 silahlık sayfada silah başına ~200 px kalıyordu;
# burada her silah yeni UV ile 512 px renk + kabartma + metal/pürüzlülük alır (Cycles, işlemciyle; silah başına ~10-20 sn).
#   python silah_pisir.py -- <sayfa.glb> liste                         # sayfadaki parçalar ve yerleri (x sırası soldan sağa)
#   python silah_pisir.py -- <sayfa.glb> <cikti_klasoru> "ad:xmin,xmax,zmin,zmax[:ucgen]" ...   # ortası kutuda olan parçalar
#   --kes=x,pay   birbirine değen iki silahı en dar yerinden ayırır (en küçük kesit): x-pay'ın solu ilk, x+pay'ın sağı
#                 ikinci silah sayılır, aradaki şeritte en az kenarı kesen sınır bulunur; tekrarlanabilir
# Çıktı: <ad>.glb (yalnız renk; silah_ekle.py'ye verilir) ve <ad>/ klasörü (basecolor, normal, metallic, roughness, ao png;
# oyuna girdikten sonra doku_ayrinti.py'ye verilir). Tripo glb'si meshopt sıkıştırmalıysa önce gltf-transform ile çöz.
import bpy, bmesh, os, sys
import numpy as np
from scipy.sparse import coo_matrix
from scipy.sparse.csgraph import breadth_first_order, connected_components, maximum_flow
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from silah_harita import toparla
a = sys.argv[sys.argv.index('--') + 1:]
KES = [tuple(map(float, x[6:].split(','))) for x in a if x.startswith('--kes=')]
a = [x for x in a if not x.startswith('--')]
SRC, OUT, specs = a[0], a[1], a[2:]
N = 512
bpy.ops.wm.read_factory_settings(use_empty=True)
S = bpy.context.scene
bpy.ops.import_scene.gltf(filepath=SRC)
ms = [o for o in S.objects if o.type == 'MESH']
for o in S.objects: o.select_set(o.type == 'MESH')
bpy.context.view_layer.objects.active = ms[0]
if len(ms) > 1: bpy.ops.object.join()
ana = bpy.context.view_layer.objects.active
bpy.ops.object.parent_clear(type='CLEAR_KEEP_TRANSFORM')
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
bpy.context.view_layer.update()
if ana.dimensions.y > ana.dimensions.x:   # Tripo kimi sayfayı yana dönük verir: sıra hep x boyunca olsun
    ana.rotation_mode = 'XYZ'; ana.rotation_euler = (0, 0, -1.5707963267948966)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)
P = np.empty(len(ana.data.vertices) * 3, np.float32); ana.data.vertices.foreach_get('co', P); P = P.reshape(-1, 3)
print('KUTU', P.min(0).round(3), P.max(0).round(3))

# Bağlı parçalar (UV dikişindeki ayrık köşeler aynı yerde sayılır): kutu seçimi parçanın ortasına bakar, böylece
# balçakları yan yana birbirinin sütununa taşan silahlar da temiz ayrılır.
E = np.empty(len(ana.data.edges) * 2, np.int32); ana.data.edges.foreach_get('vertices', E); E = E.reshape(-1, 2)
_, tek = np.unique(np.round(P, 5), axis=0, return_inverse=True); tek = tek.ravel()
A, B = tek[E[:, 0]], tek[E[:, 1]]
nk = tek.max() + 1
X = np.empty(nk, np.float32); X[tek] = P[:, 0]
for kx, pay in KES:
    no = np.arange(nk) + 2
    no[X < kx - pay] = 0; no[X > kx + pay] = 1
    u, d = np.unique(no, return_inverse=True)
    a1, b1 = d[A], d[B]; m = a1 != b1
    g = coo_matrix((np.ones(m.sum() * 2, np.int32), (np.r_[a1[m], b1[m]], np.r_[b1[m], a1[m]])), shape=(len(u),) * 2).tocsr()
    akis = maximum_flow(g, 0, 1)
    kalan = g - akis.flow; kalan.data = np.maximum(kalan.data, 0); kalan.eliminate_zeros()
    sol = np.zeros(len(u), bool); sol[breadth_first_order(kalan, 0, return_predecessors=False)] = True
    tut = sol[a1] == sol[b1]
    print(f'KES x={kx}: {akis.flow_value} kenar'); A, B = A[tut], B[tut]
_, parca = connected_components(coo_matrix((np.ones(len(A), np.int8), (A, B)), shape=(nk, nk)), directed=False)
parca = parca[tek]
K = parca.max() + 1
alt = np.full((K, 3), 9.0, np.float32); ust = -alt
np.minimum.at(alt, parca, P); np.maximum.at(ust, parca, P)
orta, say = (alt + ust) / 2, np.bincount(parca)

if OUT == 'liste':
    for k in sorted(np.flatnonzero(say > 300), key=lambda k: orta[k, 0]):
        print(f'orta x {orta[k, 0]:.3f} z {orta[k, 2]:.3f}  x {alt[k, 0]:.3f},{ust[k, 0]:.3f}  z {alt[k, 2]:.3f},{ust[k, 2]:.3f}  köşe {say[k]}')
    print('küçük parça:', (say <= 300).sum(), 'köşe', say[say <= 300].sum())
    sys.exit()

os.makedirs(OUT, exist_ok=True)
S.render.engine = 'CYCLES'; S.cycles.device = 'CPU'; S.cycles.samples = 1
S.render.bake.use_selected_to_active = True
S.render.bake.margin = 8
mat = ana.data.materials[0]
nt = mat.node_tree
bsdf = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
cikis = next(n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL')
isima = nt.nodes.new('ShaderNodeEmission')

def kaynak(ad):
    s = bsdf.inputs[ad]
    return s.links[0].from_socket if s.links else s.default_value

def pisir(o, yuksek, tur, soket, yol, renkli):
    S.cycles.samples = 24 if tur == 'AO' else 1
    img = bpy.data.images.new(os.path.basename(yol), N, N, alpha=False)
    if not renkli: img.colorspace_settings.name = 'Non-Color'
    hedef.node_tree.nodes['Doku'].image = img
    hedef.node_tree.nodes.active = hedef.node_tree.nodes['Doku']
    if tur == 'EMIT':
        for l in list(isima.inputs['Color'].links): nt.links.remove(l)
        k = kaynak(soket)
        if isinstance(k, bpy.types.NodeSocket): nt.links.new(k, isima.inputs['Color'])
        else: isima.inputs['Color'].default_value = tuple(k)[:4] if hasattr(k, '__len__') else (k, k, k, 1)
        nt.links.new(isima.outputs[0], cikis.inputs['Surface'])
    else:
        nt.links.new(bsdf.outputs[0], cikis.inputs['Surface'])
    for x in S.objects: x.select_set(x in (o, yuksek))
    bpy.context.view_layer.objects.active = o
    boy = max(o.dimensions)
    S.render.bake.cage_extrusion = boy * 0.012
    S.render.bake.max_ray_distance = boy * 0.03
    bpy.ops.object.bake(type=tur)
    img.filepath_raw = yol; img.file_format = 'PNG'; img.save(); img.source = 'FILE'
    return img

for spec in specs:
    ad, kutu, *ek = spec.split(':')
    x0, x1, z0, z1 = map(float, kutu.split(','))
    ucgen = int(ek[0]) if ek else 4000
    yuksek = ana.copy(); yuksek.data = ana.data.copy(); S.collection.objects.link(yuksek)
    bm = bmesh.new(); bm.from_mesh(yuksek.data)
    tut = ((orta[:, 0] >= x0) & (orta[:, 0] <= x1) & (orta[:, 2] >= z0) & (orta[:, 2] <= z1))[parca]
    sil = [v for v in bm.verts if not tut[v.index]]
    bmesh.ops.delete(bm, geom=sil, context='VERTS')
    bm.to_mesh(yuksek.data); bm.free()
    o = yuksek.copy(); o.data = yuksek.data.copy(); S.collection.objects.link(o)
    for x in S.objects: x.select_set(x == o)
    bpy.context.view_layer.objects.active = o
    # UV dikişlerinde ayrık köşeler birleşir (delik açılmasın), sonra küçültülür
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.mesh.remove_doubles(threshold=1e-5); bpy.ops.object.mode_set(mode='OBJECT')
    n = sum(len(p.vertices) - 2 for p in o.data.polygons)
    if n > ucgen:
        m = o.modifiers.new('d', 'DECIMATE'); m.ratio = ucgen / n; m.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier='d')
    while o.data.uv_layers: o.data.uv_layers.remove(o.data.uv_layers[0])
    o.data.uv_layers.new(name='UVMap')
    if 'custom_normal' in o.data.attributes: o.data.attributes.remove(o.data.attributes['custom_normal'])
    for p in o.data.polygons: p.use_smooth = True
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=1.15, island_margin=0.006, area_weight=0.0, scale_to_bounds=False)
    bpy.ops.object.mode_set(mode='OBJECT')
    hedef = bpy.data.materials.new('Silah'); hedef.use_nodes = True
    t = hedef.node_tree.nodes.new('ShaderNodeTexImage'); t.name = 'Doku'
    o.data.materials.clear(); o.data.materials.append(hedef)
    D = os.path.join(OUT, ad); os.makedirs(D, exist_ok=True)
    renk = pisir(o, yuksek, 'EMIT', 'Base Color', f'{D}/basecolor.png', True)
    pisir(o, yuksek, 'EMIT', 'Metallic', f'{D}/metallic.png', False)
    pisir(o, yuksek, 'EMIT', 'Roughness', f'{D}/roughness.png', False)
    pisir(o, yuksek, 'NORMAL', None, f'{D}/normal.png', False)
    pisir(o, yuksek, 'AO', None, f'{D}/ao.png', False)
    toparla(D)
    renk.reload()
    renk.name = '0'; t.image = renk
    hedef.node_tree.links.new(t.outputs['Color'], hedef.node_tree.nodes['Principled BSDF'].inputs['Base Color'])
    o.name = 'Silah'
    for x in S.objects: x.select_set(x == o)
    bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, ad + '.glb'), export_format='GLB', use_selection=True,
                              export_image_format='JPEG', export_jpeg_quality=90, export_normals=True,
                              export_texcoords=True, export_tangents=False)
    print('BITTI', ad, n, '->', len(o.data.polygons), flush=True)
    bpy.data.objects.remove(yuksek); bpy.data.objects.remove(o); bpy.data.images.remove(renk)
