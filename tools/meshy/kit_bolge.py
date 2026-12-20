# kit_bolge.py -- <kit.glb> <bolgeler.json> <cikti_klasoru> : hazır zırh setinin tek sayfasını gevşek parçaların merkezine göre
# adlı bölgelere ayırır; bölgeler.json {"ad": [xmin, xmax, zmin, zmax]} (Blender ekseni). Kopuk kırıntılar (kutusu büyük parçalardan
# GAP m uzak, ortam değişkeni, varsayılan 0,005) atılır. Çift parçalar (eldiven, çizme) sonra sol/sağ ayrılır.
import bpy, sys, json
from mathutils import Vector
a = sys.argv[sys.argv.index('--') + 1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=a[0])
reg = json.load(open(a[1])); import os; GAP = float(os.environ.get("GAP", "0.005"))
o = [x for x in bpy.context.scene.objects if x.type == 'MESH'][0]
for x in bpy.context.scene.objects: x.select_set(x == o)
bpy.context.view_layer.objects.active = o
o.parent = None
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
pts = [Vector(v) for v in o.bound_box]
print('BBOX', [round(min(p[i] for p in pts),3) for i in range(3)], [round(max(p[i] for p in pts),3) for i in range(3)])
if not reg: sys.exit()
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.separate(type='LOOSE'); bpy.ops.object.mode_set(mode='OBJECT')
groups = {}
for x in [x for x in bpy.context.scene.objects if x.type == 'MESH']:
    c = sum((Vector(v) for v in x.bound_box), Vector()) / 8
    for n, (x0, x1, z0, z1) in reg.items():
        if x0 <= c.x <= x1 and z0 <= c.z <= z1:
            groups.setdefault(n, []).append(x); break
for n, objs in list(groups.items()):
    # Kopuk kırıntıları at: büyük parçalardan (köşelerin >=%15'i) başlayıp kutusu GAP m'den yakın olanları ekleyerek büyüt
    tot = sum(len(x.data.vertices) for x in objs)
    def bb(x):
        P = [Vector(v) for v in x.bound_box]
        return [min(p[i] for p in P) for i in range(3)], [max(p[i] for p in P) for i in range(3)]
    B = {x.name: bb(x) for x in objs}
    def near(x, y):
        (a0, a1), (b0, b1) = B[x.name], B[y.name]
        return all(a0[i] - GAP <= b1[i] and b0[i] - GAP <= a1[i] for i in range(3))
    mx_v = max(len(x.data.vertices) for x in objs); keep = [x for x in objs if len(x.data.vertices) >= 0.25 * mx_v] or [max(objs, key=lambda x: len(x.data.vertices))]
    rest = [x for x in objs if x not in keep]
    grew = True
    while grew:
        grew = False
        for x in list(rest):
            if any(near(x, y) for y in keep): keep.append(x); rest.remove(x); grew = True
    for x in rest: print('ATILDI', n, len(x.data.vertices), [round(v, 3) for v in B[x.name][0]])
    groups[n] = objs = keep
    for x in bpy.context.scene.objects: x.select_set(x in objs)
    bpy.context.view_layer.objects.active = objs[0]
    pts = [Vector(v) for x in objs for v in x.bound_box]
    print('PARCA', n, len(objs), [round(min(p[i] for p in pts),3) for i in range(3)], [round(max(p[i] for p in pts),3) for i in range(3)])
    bpy.ops.export_scene.gltf(filepath=a[2] + '/' + n + '.glb', export_format='GLB', use_selection=True)
