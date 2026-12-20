# Ayrı parçalardan (göğüslük, etek, ...) gelen zırh setini tek bir statik Giyim/<model>.glb gövde zırhına çevirir.
# Oyunda bu model göğüs soketine konur ve köşeleri gövde kemiklerine (kalça, omurga, omuz, kol, uyluk) o anda bağlanır
# (CharacterGear.SkinToChain); karakterin kendi gövdesi gizlenmez, zırh üstüne giyilir.
#
# python zirh_kit.py -- <ayar.json> <cikti.glb>
#   ayar.json: {"parcalar": [{"dosya": "gogus.glb", "don": [0,0,180], "kutu": [xmin,xmax,ymin,ymax,zmin,zmax]}, ...],
#               "ucgen": 6000, "doku": 1024, "boy": 1.85, "soket": [x, y, z]}
#   kutu: parçanın oturacağı yer, karakterin dinlenme pozunda (m; +Z yukarı, +Y ön, +X sağ, ayak tabanı 0, boy "boy").
#         Parça bu kutuya eksen eksen ölçeklenir. soket: göğüs soketinin aynı uzaydaki yeri (çıktının 0 noktası).
# Çıktı soket uzayında (Giyim/OKU.md): 1,8 m boya göre ölçekli, başlangıç noktası göğsün ortası.
import bpy, sys, json, math
from mathutils import Vector, Euler

a = sys.argv[sys.argv.index('--') + 1:]
J = json.load(open(a[0]))
OUT = a[1]
base = a[0].rsplit('/', 1)[0] + '/' if '/' in a[0] else ''
bpy.ops.wm.read_factory_settings(use_empty=True)
objs = []
for p in J['parcalar']:
    before = set(bpy.context.scene.objects)
    bpy.ops.import_scene.gltf(filepath=base + p['dosya'])
    ms = [o for o in bpy.context.scene.objects if o not in before and o.type == 'MESH']
    for o in bpy.context.scene.objects: o.select_set(o in ms)
    bpy.context.view_layer.objects.active = ms[0]
    if len(ms) > 1: bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active
    o.parent = None
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    if p.get('don'):
        o.rotation_mode = 'XYZ'
        o.rotation_euler = Euler([math.radians(d) for d in p['don']], 'XYZ')
        bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)
    V = [v.co for v in o.data.vertices]
    mn = Vector([min(v[i] for v in V) for i in range(3)]); mx = Vector([max(v[i] for v in V) for i in range(3)])
    k = p['kutu']
    tmn = Vector((k[0], k[2], k[4])); tmx = Vector((k[1], k[3], k[5]))
    for v in o.data.vertices:
        v.co = Vector([tmn[i] + (v.co[i] - mn[i]) / (mx[i] - mn[i]) * (tmx[i] - tmn[i]) for i in range(3)])
    objs.append(o)
for o in bpy.context.scene.objects: o.select_set(o in objs)
bpy.context.view_layer.objects.active = objs[0]
if len(objs) > 1: bpy.ops.object.join()
o = bpy.context.view_layer.objects.active
me = o.data
tris = sum(len(p.vertices) - 2 for p in me.polygons)
if tris > J.get('ucgen', 6000):
    m = o.modifiers.new('d', 'DECIMATE'); m.ratio = J.get('ucgen', 6000) / tris; m.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier='d')
# Soket uzayına: 0 noktası göğüs soketi, 1,8 m boya göre ölçek
k = 1.8 / J.get('boy', 1.85)
s = Vector(J['soket'])
for v in me.vertices: v.co = (v.co - s) * k
for p in me.polygons: p.use_smooth = True
me.update()
# Tek doku: parçalar aynı atlas dokusunu paylaşıyorsa ilk malzeme kalır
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
print('ZIRH ucgen', sum(len(p.vertices) - 2 for p in me.polygons),
      'kutu', [round(min(v[i] for v in V), 3) for i in range(3)], [round(max(v[i] for v in V), 3) for i in range(3)])
