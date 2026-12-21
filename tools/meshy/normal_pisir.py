# Yüksek üçgenli kaynak modelin (Tripo FBX, 1 milyona kadar üçgen) kabartmasını oyun modelinin UV'sine normal haritası
# olarak pişirir (Cycles, işlemciyle; ekran kartı gerekmez). Kaynağın kendi normal dokusu yoksa kullanılır.
# Oyun modeli: tripo_karakter.py çıktısı (iskelet aktarılmadan önce; UV'si oyundakiyle aynı).
# python normal_pisir.py -- <kaynak.fbx> <statik.glb> <cikti.png> [boyut=2048] [don_z=-90]
import bpy, sys, math
from mathutils import Vector
a = sys.argv[sys.argv.index('--') + 1:]
FBX, LOW, OUT = a[:3]
N = int(a[3]) if len(a) > 3 else 2048
DON = float(a[4]) if len(a) > 4 else -90.0
bpy.ops.wm.read_factory_settings(use_empty=True)
S = bpy.context.scene

def al(fn, path):
    once = set(S.objects); fn(filepath=path)
    ms = [o for o in S.objects if o not in once and o.type == 'MESH']
    for o in S.objects: o.select_set(o in ms)
    bpy.context.view_layer.objects.active = ms[0]
    if len(ms) > 1: bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active
    bpy.ops.object.parent_clear(type='CLEAR_KEEP_TRANSFORM')
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    return o
def kutu(o):
    p = [v.co for v in o.data.vertices]
    return Vector([min(q[i] for q in p) for i in range(3)]), Vector([max(q[i] for q in p) for i in range(3)])

low = al(bpy.ops.import_scene.gltf, LOW)
high = al(bpy.ops.import_scene.fbx, FBX)
if DON:
    high.rotation_euler = (0, 0, math.radians(DON))
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)
lm, lx = kutu(low); hm, hx = kutu(high)
k = (lx.z - lm.z) / (hx.z - hm.z)
high.data.transform(__import__('mathutils').Matrix.Translation((lm + lx) / 2) @ __import__('mathutils').Matrix.Scale(k, 4)
                    @ __import__('mathutils').Matrix.Translation(-(hm + hx) / 2))
for p in high.data.polygons: p.use_smooth = True
print('KUTU', [round(x, 3) for x in lx - lm], [round(x * k, 3) for x in hx - hm], 'YUKSEK', len(high.data.polygons))

img = bpy.data.images.new('normal', N, N, alpha=False); img.colorspace_settings.name = 'Non-Color'
img.generated_color = (0.5, 0.5, 1, 1)
mat = bpy.data.materials.new('b'); mat.use_nodes = True
t = mat.node_tree.nodes.new('ShaderNodeTexImage'); t.image = img; mat.node_tree.nodes.active = t
low.data.materials.clear(); low.data.materials.append(mat)
S.render.engine = 'CYCLES'; S.cycles.device = 'CPU'; S.cycles.samples = 4
b = S.render.bake
b.use_selected_to_active = True; b.cage_extrusion = 0.012; b.max_ray_distance = 0.03; b.margin = 8
for o in S.objects: o.select_set(o in (low, high))
bpy.context.view_layer.objects.active = low
bpy.ops.object.bake(type='NORMAL', normal_space='TANGENT')
img.filepath_raw = OUT; img.file_format = 'PNG'; img.save()
print('PISTI', OUT)
