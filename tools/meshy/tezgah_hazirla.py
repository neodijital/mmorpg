# Tripo3D pazar tezgâhı (satıcı masası) FBX'i → telefona uygun, iskeletsiz .glb (client-godot/NPC/tezgah.glb).
# Kaynak: Tripo'dan inen FBX (1 birim genişlik, z yukarı, taburesi -y'de) ve yanındaki .fbm klasöründeki tripo_rgb_*.png.
# Ne yapar: parçaları birleştirir, üçgenleri azaltır, 180° döndürür (tabure, yani satıcının tarafı oyunda -Z'ye,
# müşterinin baktığı ön +Z'ye düşer), genişliği istenen metreye getirir, ayakları yere oturtur, ortalar,
# yalnız renk dokusunu (1024 px, JPEG) gömer.
# Kullanım: python tezgah_hazirla.py -- <tripo.fbx> <tripo_rgb.png> <cikti.glb> <ucgen> <genislik_m>
import bpy, sys, os
from mathutils import Vector
a = sys.argv[sys.argv.index('--') + 1:]
FBX, PNG, OUT, TRIS, W = a[0], a[1], a[2], int(a[3]), float(a[4])
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=FBX)
ms = [o for o in bpy.context.scene.objects if o.type == 'MESH']
for o in bpy.context.scene.objects: o.select_set(o in ms)
bpy.context.view_layer.objects.active = ms[0]
if len(ms) > 1: bpy.ops.object.join()
o = bpy.context.view_layer.objects.active
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
n0 = sum(len(p.vertices) - 2 for p in o.data.polygons)
if n0 > TRIS:
    d = o.modifiers.new('az', 'DECIMATE'); d.ratio = TRIS / n0
    bpy.ops.object.modifier_apply(modifier=d.name)
me = o.data
xs = [v.co.x for v in me.vertices]; ys = [v.co.y for v in me.vertices]; zs = [v.co.z for v in me.vertices]
s = W / (max(xs) - min(xs))
c = Vector(((max(xs) + min(xs)) / 2, (max(ys) + min(ys)) / 2, min(zs)))
for v in me.vertices:
    p = (v.co - c) * s
    v.co = Vector((-p.x, -p.y, p.z))  # z ekseninde 180°
me.update()
img = bpy.data.images.load(PNG)
img.scale(1024, 1024)
img.name = 'doku'
mat = bpy.data.materials.new('tezgah'); mat.use_nodes = True
bsdf = mat.node_tree.nodes['Principled BSDF']
t = mat.node_tree.nodes.new('ShaderNodeTexImage'); t.image = img
mat.node_tree.links.new(t.outputs['Color'], bsdf.inputs['Base Color'])
bsdf.inputs['Roughness'].default_value = 0.85
bsdf.inputs['Metallic'].default_value = 0.0
me.materials.clear(); me.materials.append(mat)
o.name = me.name = 'Tezgah'
bpy.ops.export_scene.gltf(filepath=OUT, export_format='GLB', export_image_format='JPEG', export_jpeg_quality=85,
                          export_normals=True, export_texcoords=True, use_selection=False)
zs = [v.co.z for v in me.vertices]; ys = [v.co.y for v in me.vertices]
print('UCGEN', sum(len(p.vertices) - 2 for p in me.polygons), 'BOY', round(max(zs), 3), 'DERINLIK', round(max(ys) - min(ys), 3),
      'BOYUT_KB', os.path.getsize(OUT) // 1024)
