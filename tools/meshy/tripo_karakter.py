# Tripo3D karakter FBX'i (iskeletsiz, 50 bin üçgen, 1 birim boy, ayrı .fbm doku klasörü) → telefona uygun, iskeletsiz .glb.
# karakter_kucult.py'nin aynısı, ek olarak modelin elindeki silahı (balta, hançer) ölçeklemeden ÖNCE siler: böylece
# boy silaha göre değil karaktere göre ayarlanır. Silme kutuları kaynak koordinatında (Tripo: x sağ/sol, y derinlik
# (-y ön), z yukarı, boy 0..1). Sonra iskelet_aktar.py ile oyundaki karakterin iskeleti ve klipleri aktarılır.
# Kullanım: python tripo_karakter.py -- <tripo.fbx|glb> <basecolor.png|-> <cikti.glb> <ucgen> <boy_m> <sil.json|->
# sil.json: {"sil": [[xmin,xmax,ymin,ymax,zmin,zmax], ...], "sil_cizgi": [[[x0,y0,z0],[x1,y1,z1],r], ...],
#            "koru": [[...kutu...]], "kopuk_esik": 0.002, "don_z": -90}
# don_z: model yana bakıyorsa Z ekseninde döndürme (derece). Tripo Studio MCP dışa aktarımı +x'e bakar → -90 ile öne (-y).
# kopuk_esik: silmeden sonra kalan, toplam yüzün bu oranından küçük kopuk parçalar da silinir (silahın kalıntısı).
import bpy, sys, math, json, bmesh
from mathutils import Vector
a = sys.argv[sys.argv.index('--') + 1:]
FBX, PNG, OUT, TRIS, H = a[0], a[1], a[2], int(a[3]), float(a[4])
J = json.load(open(a[5])) if len(a) > 5 and a[5] != '-' else {}
bpy.ops.wm.read_factory_settings(use_empty=True)
(bpy.ops.import_scene.gltf if FBX.lower().endswith('.glb') else bpy.ops.import_scene.fbx)(filepath=FBX)
ms = [o for o in bpy.context.scene.objects if o.type == 'MESH']
for o in bpy.context.scene.objects: o.select_set(o in ms)
bpy.context.view_layer.objects.active = ms[0]
if len(ms) > 1: bpy.ops.object.join()
o = bpy.context.view_layer.objects.active
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
if J.get('don_z'):
    o.rotation_mode = 'XYZ'   # glTF içe aktarımı kuaterniyon modunda bırakır
    o.rotation_euler = (0, 0, math.radians(J['don_z']))
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)
me = o.data
# Tripo'nun yeniden dokulanmış modellerinde iki UV katmanı gelir: doku ikincisine (…_NewUVMap) göredir. Onu bırak.
if len(me.uv_layers) > 1:
    keep = next((u.name for u in me.uv_layers if u.name.endswith('NewUVMap')), me.uv_layers[-1].name)
    for n in [u.name for u in me.uv_layers if u.name != keep]: me.uv_layers.remove(me.uv_layers[n])
    me.uv_layers[keep].active = True; me.uv_layers[keep].active_render = True
    print('UV', keep)

def inbox(p, b): return b[0] <= p.x <= b[1] and b[2] <= p.y <= b[3] and b[4] <= p.z <= b[5]
def online(p, c):
    (x0, y0, z0), (x1, y1, z1), r = c
    if not (min(z0, z1) <= p.z <= max(z0, z1)): return False
    t = (p.z - z0) / (z1 - z0)
    return math.hypot(p.x - (x0 + t * (x1 - x0)), p.y - (y0 + t * (y1 - y0))) < r
def dead_at(p):
    if any(inbox(p, b) for b in J.get('koru', [])): return False
    return any(inbox(p, b) for b in J.get('sil', [])) or any(online(p, c) for c in J.get('sil_cizgi', []))

bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.remove_doubles(threshold=1e-5)
bpy.ops.object.mode_set(mode='OBJECT')
if J:
    bm = bmesh.new(); bm.from_mesh(me)
    dead = [f for f in bm.faces if dead_at(f.calc_center_median())]
    bmesh.ops.delete(bm, geom=dead, context='FACES')
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
    # kopuk küçük parçalar (silahın kalıntısı)
    bm.faces.ensure_lookup_table()
    seen = set(); comps = []
    for f0 in bm.faces:
        if f0.index in seen: continue
        st = [f0]; comp = []; seen.add(f0.index)
        while st:
            f = st.pop(); comp.append(f)
            for e in f.edges:
                for g in e.link_faces:
                    if g.index not in seen: seen.add(g.index); st.append(g)
        comps.append(comp)
    tot = len(bm.faces); esik = J.get('kopuk_esik', 0.002)
    small = [f for c in comps if len(c) < esik * tot for f in c]
    bmesh.ops.delete(bm, geom=small, context='FACES')
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
    bm.to_mesh(me); bm.free()
    print('SILINDI', len(dead), 'KOPUK', len(small), 'PARCA', len(comps))
t = sum(len(p.vertices) - 2 for p in me.polygons)
if t > TRIS:
    m = o.modifiers.new('d', 'DECIMATE'); m.ratio = TRIS / t; m.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier='d')
pts = [v.co for v in me.vertices]
mn = Vector([min(p[i] for p in pts) for i in range(3)]); mx = Vector([max(p[i] for p in pts) for i in range(3)])
k = H / (mx.z - mn.z)
print('KAYNAK_OLCEK', round(k, 4), 'x_orta', round((mn.x + mx.x) / 2, 4), 'y_orta', round((mn.y + mx.y) / 2, 4), 'zmin', round(mn.z, 4))
for v in me.vertices:
    v.co = Vector(((v.co.x - (mn.x + mx.x) / 2) * k, (v.co.y - (mn.y + mx.y) / 2) * k, (v.co.z - mn.z) * k))
pts = [v.co for v in me.vertices]
print('OUT TRIS', sum(len(p.vertices) - 2 for p in me.polygons), 'BBOX',
      [round(min(p[i] for p in pts), 3) for i in range(3)], [round(max(p[i] for p in pts), 3) for i in range(3)])
if PNG == '-':   # glb'nin içindeki renk dokusu
    img = next(n.image for m in me.materials for n in m.node_tree.nodes if n.type == 'TEX_IMAGE' and
               any(l.to_socket.name == 'Base Color' for l in n.outputs['Color'].links)).copy(); img.name = 'model_basecolor'
else: img = bpy.data.images.load(PNG)
img.scale(1024, 1024)
mat = bpy.data.materials.new('Govde'); mat.use_nodes = True
nt = mat.node_tree; b = nt.nodes['Principled BSDF']; tx = nt.nodes.new('ShaderNodeTexImage'); tx.image = img
nt.links.new(tx.outputs['Color'], b.inputs['Base Color']); b.inputs['Roughness'].default_value = 0.8
b.inputs['Metallic'].default_value = 0.0
me.materials.clear(); me.materials.append(mat); o.name = 'Govde'
for p in me.polygons: p.use_smooth = True
bpy.ops.export_scene.gltf(filepath=OUT, export_format='GLB', export_image_format='JPEG', export_jpeg_quality=85)
