# cift_ayir.py -- <parca.glb> <cikti_oneki> : iki tekli parçayı (eldiven, çizme çifti) x ortasından ayırır: _a küçük x (sayfa önden
# -Y bakıyorsa karakterin sağı), _b büyük x.
import bpy, sys
from mathutils import Vector
a = sys.argv[sys.argv.index('--') + 1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=a[0])
ms = [x for x in bpy.context.scene.objects if x.type == 'MESH']
pts = [x.matrix_world @ Vector(v) for x in ms for v in x.bound_box]
mid = (min(p.x for p in pts) + max(p.x for p in pts)) / 2
for tag, f in (('a', lambda c: c < mid), ('b', lambda c: c >= mid)):
    sel = [x for x in ms if f((sum((x.matrix_world @ Vector(v) for v in x.bound_box), Vector()) / 8).x)]
    for x in bpy.context.scene.objects: x.select_set(x in sel)
    bpy.context.view_layer.objects.active = sel[0]
    print('CIFT', tag, len(sel))
    bpy.ops.export_scene.gltf(filepath=a[1] + '_' + tag + '.glb', export_format='GLB', use_selection=True)
