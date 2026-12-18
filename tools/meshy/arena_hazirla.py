# Düello Sezonu arenası (Tripo "hellish arena" FBX'i) → telefona uygun, iskeletsiz .glb (client-godot/Harita/duello_arena.glb).
# Kaynak: Tripo'dan inen FBX (1 birim genişlik, z yukarı) ve yanındaki .fbm klasöründeki *_basecolor.png.
# Ne yapar: parçaları birleştirir, üçgenleri azaltır; dövüş zemininin (yuvarlak taş döşeme) merkezini (0, 0)'a, üst
# yüzeyini y = 0'a getirir; yürünen dairenin yarıçapı (modelde 0,17 birim) istenen metreye denk gelecek kadar büyütür;
# yalnız renk dokusunu (2048 px, JPEG) gömer.
# Kullanım: python arena_hazirla.py -- <tripo.fbx> <basecolor.png> <cikti.glb> <ucgen> <yaricap_m>
import bpy, sys, os
from mathutils import Vector
from mathutils.bvhtree import BVHTree
a = sys.argv[sys.argv.index('--') + 1:]
FBX, PNG, OUT, TRIS, R = a[0], a[1], a[2], int(a[3]), float(a[4])
ZEMIN_MERKEZ = Vector((-0.02, 0.0))  # modelin kendi biriminde dövüş zemininin ortası (zemin.py ölçümü)
ZEMIN_YARICAP = 0.17                 # bu yarıçapın içi her yönde düz (duvar/sütun yok)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=FBX)
ms = [o for o in bpy.context.scene.objects if o.type == 'MESH']
for o in bpy.context.scene.objects: o.select_set(o in ms)
bpy.context.view_layer.objects.active = ms[0]
if len(ms) > 1: bpy.ops.object.join()
o = bpy.context.view_layer.objects.active
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
t = BVHTree.FromObject(o, bpy.context.evaluated_depsgraph_get())
top = t.ray_cast(Vector((ZEMIN_MERKEZ.x, ZEMIN_MERKEZ.y, 5)), Vector((0, 0, -1)))[0].z
n0 = sum(len(p.vertices) - 2 for p in o.data.polygons)
if n0 > TRIS:
    d = o.modifiers.new('az', 'DECIMATE'); d.ratio = TRIS / n0
    bpy.ops.object.modifier_apply(modifier=d.name)
me = o.data
s = R / ZEMIN_YARICAP
c = Vector((ZEMIN_MERKEZ.x, ZEMIN_MERKEZ.y, top))
for v in me.vertices:
    v.co = (v.co - c) * s
me.update()
img = bpy.data.images.load(PNG)
img.scale(2048, 2048)
img.name = 'doku'
mat = bpy.data.materials.new('arena'); mat.use_nodes = True
bsdf = mat.node_tree.nodes['Principled BSDF']
tx = mat.node_tree.nodes.new('ShaderNodeTexImage'); tx.image = img
mat.node_tree.links.new(tx.outputs['Color'], bsdf.inputs['Base Color'])
bsdf.inputs['Roughness'].default_value = 0.85
bsdf.inputs['Metallic'].default_value = 0.0
me.materials.clear(); me.materials.append(mat)
o.name = me.name = 'DuelloArena'
bpy.ops.export_scene.gltf(filepath=OUT, export_format='GLB', export_image_format='JPEG', export_jpeg_quality=85,
                          export_normals=True, export_texcoords=True, use_selection=False)
xs = [v.co.x for v in me.vertices]; ys = [v.co.y for v in me.vertices]; zs = [v.co.z for v in me.vertices]
print('UCGEN', sum(len(p.vertices) - 2 for p in me.polygons), 'X', round(min(xs), 1), round(max(xs), 1),
      'Y', round(min(ys), 1), round(max(ys), 1), 'Z', round(min(zs), 1), round(max(zs), 1), 'BOYUT_KB', os.path.getsize(OUT) // 1024)
