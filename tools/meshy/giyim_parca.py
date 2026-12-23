# Tripo/Meshy'den gelen tek parça giyim modelini (kask, eldiven, çizme) Giyim/<model>.glb biçimine çevirir:
# yön, boy, başlangıç noktası (soket), üçgen sayısı ve doku. Biçim kuralları: client-godot/Giyim/OKU.md.
#
# python giyim_parca.py -- <girdi.glb|fbx> <cikti.glb> <tur> [ayar.json|-]
#   tur: kask    -> genişlik (sağ-sol) 0,30 m, başlangıç = kutunun ortası (baş ortası)
#        eldiven -> SAĞ el; parmaklar +X (T-pozunda sağa), avuç aşağı; boy (bilek-parmak ucu) 0,24 m, başlangıç =
#                   kutunun ortası biraz bileğe doğru (elin ortası)
#        cizme   -> SAĞ ayak; burun öne, boy (taban-üst) 0,55 m, başlangıç = tabanın ortası
#   ayar.json (isteğe bağlı): {"don": [x, y, z] (derece, Blender ekseni, ölçeklemeden önce), "boy": m,
#                              "ucgen": N, "doku": px, "kaydir": [x, y, z] (m, Blender ekseni, en son),
#                              "pca": 1 (eğik eldiveni eksenlere oturt), "ayna": 1 (sol el/ayak geldiyse sağa çevir),
#                              "esnet": [sx, sy, sz] (boydan sonra eksen eksen çarpan), "kanat": [x, oran] (başın
#                              dışına taşan kanadın x'ten sonrası bu oranda kısalır),
#                              "orta": eldivende elin ortasının dirsekten parmağa oranı (0,42)}
# Blender ekseni: +Z yukarı, +Y karakterin önü (glTF'e -Z olarak çıkar), +X karakterin sağı.
# Tripo Studio GLB'si +X'e bakar ve meshopt sıkıştırmalıdır: önce `gltf-transform copy`.
import bpy, sys, json, math
from mathutils import Vector, Euler

a = sys.argv[sys.argv.index('--') + 1:]
SRC, OUT, TUR = a[0], a[1], a[2]
J = json.load(open(a[3])) if len(a) > 3 and a[3] != '-' else {}
VARS = {
    'kask': {'eksen': 0, 'boy': 0.30, 'ucgen': 5000},
    'eldiven': {'eksen': 0, 'boy': 0.24, 'ucgen': 3500},
    'cizme': {'eksen': 2, 'boy': 0.55, 'ucgen': 3500},
}[TUR]

bpy.ops.wm.read_factory_settings(use_empty=True)
if SRC.lower().endswith('.fbx'): bpy.ops.import_scene.fbx(filepath=SRC)
else: bpy.ops.import_scene.gltf(filepath=SRC)
ms = [o for o in bpy.context.scene.objects if o.type == 'MESH']
for o in bpy.context.scene.objects: o.select_set(o in ms)
bpy.context.view_layer.objects.active = ms[0]
if len(ms) > 1: bpy.ops.object.join()
o = bpy.context.view_layer.objects.active
o.parent = None
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
if J.get('don'):
    o.rotation_mode = 'XYZ'   # glTF içe aktarımı kuaterniyon modunda bırakır
    o.rotation_euler = Euler([math.radians(d) for d in J['don']], 'XYZ')
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)
me = o.data
if J.get('pca'):
    # Eğik gelen eldiven: uzun eksen (bilek→parmak, +Z'ye yakın uç parmak sayılır) +X'e, ikinci eksen (el genişliği)
    # +Y'ye, kalınlık (avuç yönü) Z'ye. "isaret": [sy, sz] ikinci/üçüncü eksenin yönünü çevirir (başparmak öne, avuç aşağı).
    import numpy as np
    P = np.array([v.co[:] for v in me.vertices]); c0 = P.mean(0)
    w, E = np.linalg.eigh(np.cov((P - c0).T)); E = E[:, ::-1]
    if E[2, 0] < 0: E[:, 0] *= -1
    sy, sz = J.get('isaret', [1, 1]); E[:, 1] *= sy
    E[:, 2] = np.cross(E[:, 0], E[:, 1]) * sz
    if sz < 0: E[:, 1] *= -1   # sağ el kalsın (aynalanmasın): iki eksen birlikte döner
    R = E.T
    for v in me.vertices: v.co = Vector(R @ (np.array(v.co[:]) - c0))
    print('PCA', np.round(w[::-1], 4))
if J.get('ayna'):
    # Tripo sol el/ayak üretmişse: önden arkaya aynala (Y), yüzleri çevir. Sonuç sağ el/ayak olur.
    for v in me.vertices: v.co.y = -v.co.y
    me.flip_normals()
if len(me.uv_layers) > 1:
    keep = next((u.name for u in me.uv_layers if u.name.endswith('NewUVMap')), me.uv_layers[-1].name)
    for n in [u.name for u in me.uv_layers if u.name != keep]: me.uv_layers.remove(me.uv_layers[n])

# Üçgen sayısı
tris = sum(len(p.vertices) - 2 for p in me.polygons)
target = J.get('ucgen', VARS['ucgen'])
if tris > target:
    m = o.modifiers.new('d', 'DECIMATE'); m.ratio = target / tris; m.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier='d')
for p in me.polygons: p.use_smooth = True

# Boy ve başlangıç noktası
V = [v.co for v in me.vertices]
mn = Vector([min(v[i] for v in V) for i in range(3)]); mx = Vector([max(v[i] for v in V) for i in range(3)])
k = J.get('boy', VARS['boy']) / (mx - mn)[VARS['eksen']]
c = (mn + mx) / 2
if TUR == 'cizme': piv = Vector((c.x, c.y, mn.z))
elif TUR == 'eldiven': piv = Vector((mn.x + (mx.x - mn.x) * J.get('orta', 0.42), c.y, c.z))   # bilekten parmağa (uzun kolluklu eldivende büyük)
else: piv = c
sh = Vector(J.get('kaydir', (0, 0, 0)))
es = J.get('esnet', (1, 1, 1))
kx, kk = J.get('kanat', (9, 1))
for v in me.vertices:
    c_ = (v.co - piv) * k
    if abs(c_.x) > kx: c_.x = math.copysign(kx + (abs(c_.x) - kx) * kk, c_.x)
    v.co = Vector((c_.x * es[0], c_.y * es[1], c_.z * es[2])) + sh
me.update()

# Doku: modelin kendi renk dokusu, küçültülmüş; malzeme yalnız renk (toon stili oyunda kodla)
def renk_dokusu():
    # Base Color'a bağlı doku (Tripo FBX'inde normal/metal/pürüz dokuları da gelir); yoksa ilk doku.
    for m in bpy.data.materials:
        if not m.use_nodes: continue
        for n in m.node_tree.nodes:
            if n.type == 'BSDF_PRINCIPLED' and n.inputs['Base Color'].is_linked:
                src = n.inputs['Base Color'].links[0].from_node
                if src.type == 'TEX_IMAGE' and src.image and src.image.size[0] > 0: return src.image
    return next((im for im in bpy.data.images if im.size[0] > 0), None)
img = renk_dokusu()
if img is None: raise SystemExit('modelde doku yok')
img = img.copy(); px = J.get('doku', 1024); img.scale(px, px); img.name = OUT.rsplit('/', 1)[-1].replace('.glb', '')
mat = bpy.data.materials.new('giyim'); mat.use_nodes = True
b = mat.node_tree.nodes['Principled BSDF']; t = mat.node_tree.nodes.new('ShaderNodeTexImage'); t.image = img
mat.node_tree.links.new(t.outputs['Color'], b.inputs['Base Color'])
b.inputs['Roughness'].default_value = 0.6; b.inputs['Metallic'].default_value = 0.0
me.materials.clear(); me.materials.append(mat)
o.name = 'Giyim'
for x in bpy.context.scene.objects: x.select_set(x == o)
bpy.ops.export_scene.gltf(filepath=OUT, export_format='GLB', use_selection=True, export_image_format='JPEG',
                          export_jpeg_quality=85, export_normals=True, export_texcoords=True, export_tangents=False)
V = [v.co for v in me.vertices]
print('GIYIM', TUR, 'ucgen', sum(len(p.vertices) - 2 for p in me.polygons),
      'kutu', [round(min(v[i] for v in V), 3) for i in range(3)], [round(max(v[i] for v in V), 3) for i in range(3)])
