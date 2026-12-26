# Geçit kapısını iki yüzlü yapar: Meshy'nin portalının arkası düz bir taş duvardı, arkadan gelen oyuncu geçit olduğunu
# anlamıyordu. Kapı duvarının ortasından kesilir, ön yarısı 180° döndürülüp arkaya da konur; iki yandaki yüzen kristaller
# (gövdeye bağlı olmayan yüksek parçalar) bir kez kalır. Doku ve UV aynıdır, kredi harcamaz.
#
#   python3 gecit_cift_yuz.py <eski gecit.glb> <çıktı gecit.glb> <üçgen> [kesme düzlemi z]
#   (pip install bpy; girdi git geçmişindeki ilk model: git show 29733d9:client-godot/Gecit/gecit.glb)
import sys
import bpy, bmesh
from mathutils import Matrix, Vector

src, dst, ucgen = sys.argv[1], sys.argv[2], int(sys.argv[3])
kes = float(sys.argv[4]) if len(sys.argv) > 4 else -1.12   # glTF z'si; Blender'da y = -z
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
o, = [q for q in bpy.context.scene.objects if q.type == 'MESH']
o.data.transform(o.matrix_world); o.matrix_world = Matrix.Identity(4)
o.data.transform(Matrix.Translation((0, kes, 0)))          # kesme düzlemi y = 0; ön yüz -y

bm = bmesh.new(); bm.from_mesh(o.data)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
# Bağlı parçalar: kristaller gövdenin dışında (|x| > 1,5) ve yerden yüksekte başlar.
gorulen, kristal = set(), []
for v0 in bm.verts:
    if v0 in gorulen: continue
    parca, yigin = [], [v0]; gorulen.add(v0)
    while yigin:
        v = yigin.pop(); parca.append(v)
        for e in v.link_edges:
            w = e.other_vert(v)
            if w not in gorulen: gorulen.add(w); yigin.append(w)
    if min(v.co.z for v in parca) > 1.25 and max(v.co.z for v in parca) > 2.3 and min(abs(v.co.x) for v in parca) > 1.3 and len(parca) < 1500:
        kristal.append(parca)
print('parça', len(kristal), 'kristal köşesi', sum(map(len, kristal)))
ks = {v for p in kristal for v in p}
if ks:
    lo, hi = min(v.co.y for v in ks), max(v.co.y for v in ks)
    print('kristal y', lo, hi)
    for v in ks: v.co.y -= (lo + hi) / 2                  # kristaller duvarın hizasına, iki yüzden de aynı
katman = bm.faces.layers.int.new('kristal')
for f in bm.faces: f[katman] = 1 if all(v in ks for v in f.verts) else 0
geom = [f for f in bm.faces if not f[katman]]
geom = geom + list({e for f in geom for e in f.edges}) + list({v for f in geom for v in f.verts})
bmesh.ops.bisect_plane(bm, geom=geom, plane_co=(0, 0, 0), plane_no=(0, 1, 0), clear_outer=True)
bm.to_mesh(o.data); bm.free()

m = o.modifiers.new('d', 'DECIMATE')
o.data.calc_loop_triangles()
kris = sum(1 for p in o.data.polygons if o.data.attributes['kristal'].data[p.index].value)
govde = len(o.data.loop_triangles) - kris
m.ratio = min(1.0, ucgen / (govde * 2 + kris)); m.use_collapse_triangulate = True
bpy.context.view_layer.objects.active = o; o.select_set(True)
bpy.ops.object.modifier_apply(modifier='d')

bm = bmesh.new(); bm.from_mesh(o.data)
katman = bm.faces.layers.int['kristal']
d = bmesh.ops.duplicate(bm, geom=[f for f in bm.faces if not f[katman]])
bmesh.ops.rotate(bm, verts=[g for g in d['geom'] if isinstance(g, bmesh.types.BMVert)], cent=(0, 0, 0), matrix=Matrix.Rotation(3.141592653589793, 3, 'Z'))
bm.faces.layers.int.remove(bm.faces.layers.int['kristal'])
bm.to_mesh(o.data); bm.free()
o.data.shade_flat()
o.name = o.data.name = 'Gecit'
bpy.ops.export_scene.gltf(filepath=dst, export_format='GLB', use_selection=True, export_image_format='AUTO', export_normals=True)
k = [v.co for v in o.data.vertices]
print('üçgen', len(o.data.polygons), 'kutu', [round(min(v[i] for v in k), 2) for i in range(3)], [round(max(v[i] for v in k), 2) for i in range(3)])
