# ust_uste.py -- <alt.glb> <ust.glb> <cikti.glb> <bindirme> : üst parçayı (dizlik) alt parçanın (çizme) üstüne x/y ortalı koyar;
# üstün tabanı altın tepesinden "bindirme" kadar aşağıda
import bpy, sys
from mathutils import Vector
a = sys.argv[sys.argv.index('--') + 1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
def load(f):
    before = set(bpy.context.scene.objects)
    bpy.ops.import_scene.gltf(filepath=f)
    ms = [o for o in bpy.context.scene.objects if o not in before and o.type == 'MESH']
    for o in bpy.context.scene.objects: o.select_set(o in ms)
    bpy.context.view_layer.objects.active = ms[0]
    if len(ms) > 1: bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active; o.parent = None
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    return o
lo, up = load(a[0]), load(a[1])
def bb(o):
    V = [v.co for v in o.data.vertices]
    return Vector([min(v[i] for v in V) for i in range(3)]), Vector([max(v[i] for v in V) for i in range(3)])
l0, l1 = bb(lo); u0, u1 = bb(up)
d = Vector(((l0.x + l1.x - u0.x - u1.x) / 2, (l0.y + l1.y - u0.y - u1.y) / 2, l1.z - float(a[3]) - u0.z))
if len(a) > 4: d.y += float(a[4])
for v in up.data.vertices: v.co += d
for o in bpy.context.scene.objects: o.select_set(o in (lo, up))
bpy.context.view_layer.objects.active = lo
bpy.ops.object.join()
bpy.ops.export_scene.gltf(filepath=a[2], export_format='GLB', use_selection=True)
print('UST_USTE', [round(x, 3) for x in bb(lo)[0]], [round(x, 3) for x in bb(lo)[1]])
