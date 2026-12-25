# Tripo'da üretilen çevre modelini (HD, 40-60 bin üçgen GLB) oyunun süs biçimine çevirir (Doga/Bitki/Kit_*).
#
#   python dekor_hazirla.py <model.glb> <Kit_Ad> <ucgen> [cikti_klasoru] [renk=parlaklik,doygunluk] [gom=pay] [don=derece] [yatir]
#   gom: modelin altından bu kadarı (boyun payı) toprağa gömülür, kaya yere konmuş gibi durmasın
#   don: dikey eksende döndürür; Tripo önü glTF +X verir, oyunda ön +Z (yon 0) olsun diye don=-90
#   yatir: uzun ekseni yatay yap (Tripo devrik gövdeyi eğik üretti)
#   (pip install bpy numpy; Python 3.13. Tripo GLB'si EXT_meshopt_compression kullanır, önce açılmalı:
#    npx @gltf-transform/cli copy model.glb acik.glb)
#
# Oyun modeli hafif kalır, ayrıntı haritaya geçer: model UV'si korunarak azaltılır, yüksek hâlinin kabartması (kendi normal
# haritasıyla birlikte) azaltılmışa pişirilir, temas gölgesi renge işlenir. Çıktı: <ad>.obj (tabanı y=0, ortası x=z=0, en
# büyük boyu 1), <ad>.mtl, <ad>.jpg ve <ad>_normal.jpg (1024). Adı Kit_ ile başladığı için Nature.KitMat kabartmayı kendisi bulur.
import os, sys
import bpy
import numpy as np
from mathutils import Matrix, Vector

SRC, AD, UCGEN = sys.argv[1], sys.argv[2], int(sys.argv[3])
OUT = next((a for a in sys.argv[4:] if '=' not in a and a != 'yatir'), os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../client-godot/Doga/Bitki'))
PARLAK, DOYGUN = next(([float(x) for x in a[5:].split(',')] for a in sys.argv[4:] if a.startswith('renk=')), (1.0, 1.0))
GOM = next((float(a[4:]) for a in sys.argv[4:] if a.startswith('gom=')), 0.0)
DON = next((float(a[4:]) for a in sys.argv[4:] if a.startswith('don=')), 0.0)
BOY, AO_GUC = 1024, 0.6

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=SRC)
parca = [o for o in bpy.context.scene.objects if o.type == 'MESH']
bpy.ops.object.select_all(action='DESELECT')
for o in parca: o.select_set(True)
yuksek = bpy.context.view_layer.objects.active = parca[0]
if len(parca) > 1: bpy.ops.object.join()
bpy.ops.object.parent_clear(type='CLEAR_KEEP_TRANSFORM')
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
# UV dikişlerindeki çift köşeler kaynatılır; kaynatılmazsa azaltma modeli dikişlerden yırtar.
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.mesh.remove_doubles(threshold=max(yuksek.dimensions) * 1e-5)
bpy.ops.object.mode_set(mode='OBJECT')

if DON: yuksek.data.transform(Matrix.Rotation(np.radians(DON), 4, 'Z'))
if 'yatir' in sys.argv[4:]:
    k = np.array([v.co for v in yuksek.data.vertices]); k -= k.mean(0)
    uzun = Vector(np.linalg.eigh(k.T @ k)[1][:, -1])
    yuksek.data.transform(uzun.rotation_difference(Vector((uzun.x, uzun.y, 0)).normalized()).to_matrix().to_4x4())

# En büyük boy 1, taban sıfırda (gom kadarı altında).
k = np.array([v.co for v in yuksek.data.vertices]); lo, hi = k.min(0), k.max(0); s = 1.0 / (hi - lo).max()
for v in yuksek.data.vertices: v.co = Vector((np.array(v.co) - [(lo[0] + hi[0]) / 2, (lo[1] + hi[1]) / 2, lo[2]]) * s - np.array([0, 0, GOM]))
yuksek.data.update()

bpy.ops.object.duplicate()
dusuk = bpy.context.view_layer.objects.active
m = dusuk.modifiers.new('d', 'DECIMATE')
m.ratio = min(1.0, UCGEN / sum(len(p.vertices) - 2 for p in dusuk.data.polygons)); m.use_collapse_triangulate = True
bpy.ops.object.modifier_apply(modifier='d')
bpy.ops.object.shade_smooth()

sahne = bpy.context.scene
sahne.render.engine = 'CYCLES'; sahne.cycles.device = 'CPU'; sahne.cycles.samples = 24
sahne.render.bake.use_selected_to_active = True
sahne.render.bake.cage_extrusion = 0.02; sahne.render.bake.max_ray_distance = 0.05; sahne.render.bake.margin = 12


def pisir(tur, veri, **k):
    img = bpy.data.images.new(tur, BOY, BOY, is_data=veri)
    mat = bpy.data.materials.new(tur); mat.use_nodes = True
    n = mat.node_tree.nodes.new('ShaderNodeTexImage'); n.image = img; mat.node_tree.nodes.active = n
    dusuk.data.materials.clear(); dusuk.data.materials.append(mat)
    bpy.ops.object.select_all(action='DESELECT'); yuksek.select_set(True); dusuk.select_set(True)
    bpy.context.view_layer.objects.active = dusuk
    bpy.ops.object.bake(type=tur, **k)
    return np.array(img.pixels[:], dtype=np.float32).reshape(BOY, BOY, 4)[..., :3]


def yaz(px, yol):
    img = bpy.data.images.new('cikti', BOY, BOY, is_data=True)
    img.pixels[:] = np.dstack([np.clip(px, 0, 1), np.ones((BOY, BOY), np.float32)]).ravel()
    img.filepath_raw = yol; img.file_format = 'JPEG'; img.save(quality=90)


# Metal payı pişirmede rengi karartır; taş ve ağaçta metal yok.
for mat in yuksek.data.materials:
    b = next(n for n in mat.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    for l in list(b.inputs['Metallic'].links): mat.node_tree.links.remove(l)
    b.inputs['Metallic'].default_value = 0.0
renk = pisir('DIFFUSE', False, pass_filter={'COLOR'})
ao = pisir('AO', True)[..., :1]
normal = pisir('NORMAL', True)
gri = renk @ np.array([0.299, 0.587, 0.114], np.float32)
renk = (gri[..., None] + (renk - gri[..., None]) * DOYGUN) * PARLAK * (1 - AO_GUC + AO_GUC * ao)
os.makedirs(OUT, exist_ok=True)
yaz(renk, os.path.join(OUT, AD + '.jpg')); yaz(normal, os.path.join(OUT, AD + '_normal.jpg'))

me = dusuk.data; me.calc_loop_triangles(); uv = me.uv_layers.active.data
sat = [f'mtllib {AD}.mtl', f'o {AD}']
sat += [f'v {v.co.x:.5f} {v.co.z:.5f} {-v.co.y:.5f}' for v in me.vertices]
sat += [f'vt {uv[l.index].uv[0]:.5f} {uv[l.index].uv[1]:.5f}' for l in me.loops]
sat += [f'vn {l.normal.x:.4f} {l.normal.z:.4f} {-l.normal.y:.4f}' for l in me.loops]
sat += [f'usemtl {AD}', 's 1']
for t in me.loop_triangles:
    sat.append('f ' + ' '.join(f'{me.loops[i].vertex_index + 1}/{i + 1}/{i + 1}' for i in t.loops))
open(os.path.join(OUT, AD + '.obj'), 'w').write('\n'.join(sat) + '\n')
open(os.path.join(OUT, AD + '.mtl'), 'w').write(f'newmtl {AD}\nKd 1 1 1\nmap_Kd {AD}.jpg\n')
print(f'YAZILDI {AD}: {len(me.loop_triangles)} üçgen, boyut {tuple(round(x, 2) for x in dusuk.dimensions)}, ortalama renk {renk.mean((0, 1)).round(2)}')
