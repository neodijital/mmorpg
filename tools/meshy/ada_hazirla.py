# Meshy ada/harita modelini oyun haritası yapar: 1) küçült (bu betik), 2) ada_kur.py ile yükseklik haritası + parçalar.
# python ada_hazirla.py -- <texture.fbx> <cikti.blend> <genislik_m> <dikey_carpan> <ucgen>
#   genislik_m: modelin en geniş yatay kenarı oyunda kaç metre olsun; dikey_carpan: yükseklik ayrıca bu kadar çarpılır.
import bpy, sys
a = sys.argv[sys.argv.index('--') + 1:]
src, out, width, vmul, target = a[0], a[1], float(a[2]), float(a[3]), int(a[4])
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
o = [x for x in bpy.context.scene.objects if x.type == 'MESH'][0]
bpy.context.view_layer.objects.active = o; o.select_set(True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
me = o.data
xs = [v.co.x for v in me.vertices]; ys = [v.co.y for v in me.vertices]; zs = [v.co.z for v in me.vertices]
cx, cy = (min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2
s = width / max(max(xs) - min(xs), max(ys) - min(ys))
import numpy as np
co = np.empty(len(me.vertices) * 3, dtype=np.float32); me.vertices.foreach_get('co', co); co = co.reshape(-1, 3)
co[:, 0] = (co[:, 0] - cx) * s; co[:, 1] = (co[:, 1] - cy) * s; co[:, 2] = (co[:, 2] - min(zs)) * s * vmul
me.vertices.foreach_set('co', co.ravel()); me.update()
tris = sum(len(p.vertices) - 2 for p in me.polygons)
m = o.modifiers.new('d', 'DECIMATE'); m.ratio = target / tris; m.use_collapse_triangulate = True
bpy.ops.object.modifier_apply(modifier='d')
o.name = 'Ada'
bpy.ops.wm.save_as_mainfile(filepath=out)
print('BITTI', tris, '->', len(me.polygons), 'olcek', s, 'boy', (max(zs) - min(zs)) * s * vmul)
