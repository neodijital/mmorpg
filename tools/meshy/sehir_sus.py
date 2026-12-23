# Tripo'nun şehir süsünü (GLB) oyuna hazırlar: boyu metreye getirir, tabanı y = 0'a ve ortaya alır, döndürür, dokuları küçültür.
# Üçgen sayısı verilirse model UV'si korunarak azaltılır (saksının çiçekleri oyunda cicekli_uret.py'nin öbeğiyle örtülür). Kredi harcamaz.
#
#   python3 sehir_sus.py <model.glb> <çıktı.glb> <genişlik m> [yön derece] [doku px] [üçgen] [sakin]
#   (pip install bpy; Tripo'nun EXT_meshopt_compression'ını önce açın: npx @gltf-transform/cli copy model.glb acik.glb)
#
# sakin: pembe çiçekler yaprak yeşiline döner, beyazlar kırılır, renkler soluklaşır (Yavuz, 23.12.2026: "kemer çok renkli").
#
# Kullanılanlar: cicek_kemer.glb 6.2 90 1024 9000 sakin, cicek_saksi.glb 1.5 0 1024 1000 sakin (Doga/Sehir, SehirSusleri.cs).
import sys, math
import bpy
import numpy as np
from mathutils import Matrix, Vector

src, dst, gen = sys.argv[1], sys.argv[2], float(sys.argv[3])
yon = float(sys.argv[4]) if len(sys.argv) > 4 else 0.0
px = int(sys.argv[5]) if len(sys.argv) > 5 else 1024
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
o, = [q for q in bpy.context.scene.objects if q.type == 'MESH']
o.data.transform(o.matrix_world); o.parent = None; o.matrix_world = Matrix.Identity(4)
o.data.transform(Matrix.Rotation(math.radians(yon), 4, 'Z'))
k = [v.co for v in o.data.vertices]
lo = Vector([min(v[i] for v in k) for i in range(3)]); hi = Vector([max(v[i] for v in k) for i in range(3)])
s = gen / (hi.x - lo.x)
o.data.transform(Matrix.Scale(s, 4) @ Matrix.Translation(-Vector(((lo.x + hi.x) / 2, (lo.y + hi.y) / 2, lo.z))))
if len(sys.argv) > 6:
    bpy.context.view_layer.objects.active = o; o.select_set(True)
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.mesh.remove_doubles(threshold=gen * 1e-5)   # dikişler kaynatılmazsa azaltma modeli yırtar
    bpy.ops.object.mode_set(mode='OBJECT')
    m = o.modifiers.new('d', 'DECIMATE'); m.ratio = min(1.0, int(sys.argv[6]) / len(o.data.polygons))
    bpy.ops.object.modifier_apply(modifier='d'); bpy.ops.object.shade_smooth()
ad = dst.replace('\\', '/').split('/')[-1][:-4]
o.name = o.data.name = o.data.materials[0].name = ad
for im in bpy.data.images:
    if im.size[0] > px: im.scale(px, px)
    if 'Color' in im.name and 'sakin' in sys.argv:
        p = np.array(im.pixels[:], np.float32).reshape(-1, 4); c = p[:, :3]
        l = (c @ np.array([.299, .587, .114], np.float32))[:, None]
        pembe = np.clip((c[:, :1] - c[:, 1:2]) / .10 - .3, 0, 1) * np.clip((c[:, 2:3] - c[:, 1:2] * .88) / .06, 0, 1) * np.clip((l - .25) / .1, 0, 1)
        c = c * (1 - pembe) + l * .72 * np.array([.80, 1.0, .52], np.float32) * pembe
        l = (c @ np.array([.299, .587, .114], np.float32))[:, None]
        c = l + (c - l) * .82; c *= 1 - .22 * np.clip((l - .45) / .4, 0, 1)
        p[:, :3] = np.clip(c, 0, 1); im.pixels[:] = p.ravel(); im.update(); im.pack()
    im.name = 'normal' if 'Normal' in im.name else 'orm' if 'ORM' in im.name else 'renk'
for q in list(bpy.context.scene.objects):
    if q is not o: bpy.data.objects.remove(q)
bpy.ops.export_scene.gltf(filepath=dst, export_format='GLB', export_image_format='JPEG', export_jpeg_quality=88, export_animations=False)
print(ad, 'boyut', [round(x, 2) for x in (hi - lo) * s], 'üçgen', len(o.data.polygons))
