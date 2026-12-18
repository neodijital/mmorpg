# Kızıl Kanyon taşları: Meshy'nin kumtaşı modellerinden (sütun, bakır cevheri kümesi, kaya kayrağı) telefona uygun
# OBJ'ler ve türevleri (kesilmiş, basık, inceltilmiş, dikilmiş sürümler) üretir.
#
#   python kizil_kaya.py -- <texture.fbx|model.glb> <texture.png|-> <cikti_klasoru> <ad> <ucgen> [islem ...]
#   (.glb verilirse ve doku "-" ise renk dokusu modelin kendi malzemesinden alınır; Tripo/Meshy GLB'leri)
#
# işlemler (sırayla uygulanır, ölçüler normalize edilmeden önceki modele göre):
#   ust=0.45     → modelin yalnız üst %45'ini bırak (alt kesik toprağa gömülür; alçak tepe/kaya basamağı)
#   alt=0.6      → modelin yalnız alt %60'ını bırak
#   olcek=1,1,0.55 → x,y,z (Blender ekseni, z yukarı) ölçekle (basık / inceltilmiş türev)
#   dik          → uzun ekseni (x) dikey yap (yatan kayrak → dikili taş)
#   doku=<ad>    → doku dosyasının adı (aynı dokuyu paylaşan türevler için; varsayılan <ad>)
#   birlestir    → azaltmadan önce aynı yerdeki köşeleri kaynat (GLB'de her UV dikişinde ayrık köşe var; kaynatılmazsa
#                  azaltma modeli parçalara ayırır, Tripo çiti gibi ince modellerde gerekli)
#   renk=1.2,0.9[,0.7] → dokunun parlaklık, doygunluk ve (isteğe bağlı) karşıtlık çarpanı (kanyon zeminiyle aynı
#                  tonda dursun, açık-koyu katman çizgileri göze batmasın diye)
#
# Çıktı Doga/Bitki biçiminde: <ad>.obj (tabanı y=0, ortası x=z=0, en büyük boyu 1), <doku>.mtl, <doku>.jpg (1024 px).
# Adı Kit_ ile başladığı için oyunda dokulu gerçek 3B malzeme alır (Nature.cs → KitMat).
import bpy, bmesh, sys, os
from mathutils import Vector, Matrix

a = sys.argv[sys.argv.index('--') + 1:]
SRC, TEX, OUT, NAME, TRIS = a[0], a[1], a[2], a[3], int(a[4])
ops = a[5:]
texname = NAME
bright, sat, con = 1.0, 1.0, 1.0
for o in ops:
    if o.startswith('doku='): texname = o[5:]
    if o.startswith('renk='):
        v = [float(t) for t in o[5:].split(',')]
        bright, sat = v[0], v[1]
        if len(v) > 2: con = v[2]

bpy.ops.wm.read_factory_settings(use_empty=True)
if SRC.lower().endswith(('.glb', '.gltf')): bpy.ops.import_scene.gltf(filepath=SRC)
else: bpy.ops.import_scene.fbx(filepath=SRC)
meshes = [o for o in bpy.context.scene.objects if o.type == 'MESH']
for o in bpy.context.scene.objects: o.select_set(o.type == 'MESH')
obj = meshes[0]
bpy.context.view_layer.objects.active = obj
if len(meshes) > 1: bpy.ops.object.join()
if TEX == '-':
    # Modelin kendi renk dokusu (Base Color'a bağlı resim) geçici dosyaya yazılır.
    for m in obj.data.materials:
        b = m and m.node_tree and next((n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None)
        if b and b.inputs['Base Color'].links and b.inputs['Base Color'].links[0].from_node.type == 'TEX_IMAGE':
            img = b.inputs['Base Color'].links[0].from_node.image
            TEX = os.path.join(bpy.app.tempdir or '/tmp', NAME + '_renk.png')
            img.filepath_raw = TEX; img.file_format = 'PNG'; img.save()
            break
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
me = obj.data

def bounds():
    xs = [v.co for v in me.vertices]
    lo = Vector((min(p.x for p in xs), min(p.y for p in xs), min(p.z for p in xs)))
    hi = Vector((max(p.x for p in xs), max(p.y for p in xs), max(p.z for p in xs)))
    return lo, hi

if 'birlestir' in ops:
    lo0 = Vector((min(v.co.x for v in me.vertices), min(v.co.y for v in me.vertices), min(v.co.z for v in me.vertices)))
    hi0 = Vector((max(v.co.x for v in me.vertices), max(v.co.y for v in me.vertices), max(v.co.z for v in me.vertices)))
    bm = bmesh.new(); bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=max(hi0 - lo0) * 1e-4)
    bm.to_mesh(me); bm.free(); me.update()

# Önce kabaca azalt (milyonlarca üçgenle kesmek yavaş), kesimden sonra hedefe indir.
cur = len(me.polygons)
if cur > TRIS * 8:
    m = obj.modifiers.new('d0', 'DECIMATE'); m.ratio = TRIS * 8 / cur
    bpy.ops.object.modifier_apply(modifier='d0')

for o in ops:
    lo, hi = bounds()
    if o.startswith('ust=') or o.startswith('alt='):
        k = float(o[4:])
        top = o.startswith('ust=')
        zc = hi.z - (hi.z - lo.z) * k if top else lo.z + (hi.z - lo.z) * k
        bm = bmesh.new(); bm.from_mesh(me)
        geom = bm.verts[:] + bm.edges[:] + bm.faces[:]
        bmesh.ops.bisect_plane(bm, geom=geom, plane_co=(0, 0, zc), plane_no=(0, 0, 1),
                               clear_inner=top, clear_outer=not top)
        bm.to_mesh(me); bm.free()
    elif o.startswith('olcek='):
        sx, sy, sz = (float(t) for t in o[6:].split(','))
        me.transform(Matrix.Diagonal((sx, sy, sz, 1)))
    elif o == 'dik':
        me.transform(Matrix.Rotation(1.5708, 4, 'Y'))
me.update()

cur = sum(len(p.vertices) - 2 for p in me.polygons)
if cur > TRIS:
    m = obj.modifiers.new('d', 'DECIMATE'); m.ratio = TRIS / cur; m.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier='d')

lo, hi = bounds()
s = 1.0 / max(hi - lo)
cx, cy = (lo.x + hi.x) / 2, (lo.y + hi.y) / 2
for v in me.vertices:
    v.co = Vector(((v.co.x - cx) * s, (v.co.y - cy) * s, (v.co.z - lo.z) * s))
me.update()
for p in me.polygons: p.use_smooth = True

me.calc_loop_triangles()
uvl = me.uv_layers.active.data
lines = [f'mtllib {texname}.mtl', f'o {NAME}']
for v in me.vertices: lines.append(f'v {v.co.x:.5f} {v.co.z:.5f} {-v.co.y:.5f}')
for l in me.loops: lines.append(f'vt {uvl[l.index].uv[0]:.5f} {uvl[l.index].uv[1]:.5f}')
for l in me.loops:
    n = l.normal; lines.append(f'vn {n.x:.4f} {n.z:.4f} {-n.y:.4f}')
lines.append(f'usemtl {texname}'); lines.append('s 1')
for t in me.loop_triangles:
    L = [li + 1 for li in t.loops]; V = [me.loops[li].vertex_index + 1 for li in t.loops]
    lines.append('f ' + ' '.join(f'{V[k]}/{L[k]}/{L[k]}' for k in range(3)))
os.makedirs(OUT, exist_ok=True)
open(os.path.join(OUT, NAME + '.obj'), 'w').write('\n'.join(lines) + '\n')

jpg = os.path.join(OUT, texname + '.jpg')
if not os.path.exists(jpg):
    img = bpy.data.images.load(TEX); img.scale(1024, 1024)
    if bright != 1.0 or sat != 1.0 or con != 1.0:
        import numpy as np
        px = np.array(img.pixels[:], dtype=np.float32).reshape(-1, 4)
        g = px[:, :3] @ np.array([0.299, 0.587, 0.114], dtype=np.float32)
        c = g[:, None] + (px[:, :3] - g[:, None]) * sat
        mean = c.mean(axis=0)
        px[:, :3] = np.clip((mean + (c - mean) * con) * bright, 0, 1)
        img.pixels[:] = px.ravel()
    img.filepath_raw = jpg; img.file_format = 'JPEG'
    bpy.context.scene.render.image_settings.quality = 88
    img.save_render(jpg)
    open(os.path.join(OUT, texname + '.mtl'), 'w').write(f'newmtl {texname}\nKd 1 1 1\nmap_Kd {texname}.jpg\n')
d = (hi - lo) * s
print(f'YAZILDI {NAME} ucgen={len(me.loop_triangles)} boyut(x,y,z)=({d.x:.2f},{d.z:.2f},{d.y:.2f})')
