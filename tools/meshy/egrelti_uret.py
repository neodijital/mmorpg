# Eğrelti otları (Doga/Bitki/Kit_Egrelti_a ve _b): Poly Haven "fern_02" (CC0) modelinden, kredisiz.
# Yapraklar kıvrık 3B şerit, kenarları dokunun saydamlığıyla kesilir. Normaller dışa ve yukarı bakar (öbek tek yumuşak
# hacim gibi aydınlanır, Doga/Agac/agac_yaprak.gdshader), köşe rengi öbeğin içini koyultur.
#
#   python egrelti_uret.py <fern_02 klasoru> <cikti klasoru>
#   (pip install bpy numpy pillow; Python 3.13)
#   Klasörde (polyhaven.com/a/fern_02): fern_02.gltf + .bin + textures/, diff_2k.jpg, alpha_2k.png
import sys
import bpy
import numpy as np
from mathutils import Vector
from PIL import Image

KAYNAK, OUT = sys.argv[1], sys.argv[2]
# ad: (kaynak parça, üçgen sınırı)
CESIT = {'a': ('fern_02_c', 1100), 'b': ('fern_02_a', 784)}

# Doku: renk + saydamlık tek PNG. Yaprak dışındaki pikseller yaprağın ortalama rengi (küçülünce kenar kirlenmesin).
renk = np.asarray(Image.open(f'{KAYNAK}/diff_2k.jpg').convert('RGB').resize((1024, 1024), Image.LANCZOS)).copy()
alfa = np.asarray(Image.open(f'{KAYNAK}/alpha_2k.png').convert('L').resize((1024, 1024), Image.LANCZOS))
renk[alfa < 20] = renk[alfa > 200].mean(0)
Image.fromarray(np.dstack([renk, alfa])).save(f'{OUT}/Kit_Egrelti.png')
open(f'{OUT}/Kit_Egrelti.mtl', 'w').write('newmtl Kit_Egrelti\nKd 1 1 1\nmap_Kd Kit_Egrelti.png\n')

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=f'{KAYNAK}/fern_02.gltf')
for ek, (ad, sinir) in CESIT.items():
    o = bpy.data.objects[ad]
    bpy.context.view_layer.objects.active = o
    n = sum(len(p.vertices) - 2 for p in o.data.polygons)
    if n > sinir:
        # glTF köşeleri UV dikişinde ayrı: önce birleştir, yoksa sadeleştirme yaprakları koparır.
        bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
        bpy.ops.mesh.remove_doubles(threshold=1e-5); bpy.ops.object.mode_set(mode='OBJECT')
        m = o.modifiers.new('d', 'DECIMATE'); m.ratio = sinir / n; bpy.ops.object.modifier_apply(modifier='d')
    d = o.data; d.calc_loop_triangles()
    v = np.array([p.co for p in d.vertices])          # Blender: z yukarı
    v[:, :2] -= (v[:, :2].min(0) + v[:, :2].max(0)) / 2
    v[:, 2] = np.where(v[:, 2] > 0, v[:, 2] * 1.4, v[:, 2] * 0.12)   # asma saksı bitkisi: sarkan yapraklar yere yatar, öbek dikleşir
    v /= max(np.ptp(v, axis=0))
    yay = np.linalg.norm(v[:, :2], axis=1)
    nor = np.column_stack([v[:, 0], v[:, 1], np.full(len(v), 0.45) + v[:, 2]]); nor /= np.linalg.norm(nor, axis=1)[:, None]
    ic = np.clip(0.42 + 1.1 * yay + 0.7 * np.clip(v[:, 2], 0, 1), 0, 1)
    uv = np.array([l.uv for l in d.uv_layers.active.data])
    with open(f'{OUT}/Kit_Egrelti_{ek}.obj', 'w') as f:
        f.write('mtllib Kit_Egrelti.mtl\n')
        for p, c in zip(v, ic): f.write(f'v {p[0]:.4f} {p[2]:.4f} {-p[1]:.4f} {c:.3f} {c:.3f} {c:.3f}\n')
        for u in uv: f.write(f'vt {u[0]:.4f} {u[1]:.4f}\n')
        for q in nor: f.write(f'vn {q[0]:.3f} {q[2]:.3f} {-q[1]:.3f}\n')
        f.write('usemtl Kit_Egrelti\n')
        for t in d.loop_triangles:
            f.write('f ' + ' '.join(f'{i + 1}/{l + 1}/{i + 1}' for i, l in zip(t.vertices, t.loops)) + '\n')
    print(f'Kit_Egrelti_{ek}: {len(d.loop_triangles)} üçgen, boy {np.ptp(v, axis=0).round(2)}')
