# Canavar .glb'sinden yere serilmiş küçük kopuk parçaları (kan gölü, taban lekesi) siler: en üst noktası zmax'tan alçak parçalar.
# python kopuk_temizle.py -- <girdi.glb> <cikti.glb> <zmax_m>
import bpy, sys, bmesh
a = sys.argv[sys.argv.index('--') + 1:]
bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.gltf(filepath=a[0])
o = next(x for x in bpy.context.scene.objects if x.type == 'MESH'); ZM = float(a[2])
bm = bmesh.new(); bm.from_mesh(o.data); bm.verts.ensure_lookup_table()
seen = set(); dead = []
for v0 in bm.verts:
    if v0.index in seen: continue
    st = [v0]; comp = []; seen.add(v0.index)
    while st:
        x = st.pop(); comp.append(x)
        for e in x.link_edges:
            y = e.other_vert(x)
            if y.index not in seen: seen.add(y.index); st.append(y)
    if max((o.matrix_world @ v.co).z for v in comp) < ZM: dead += comp
bmesh.ops.delete(bm, geom=dead, context='VERTS'); bm.to_mesh(o.data); bm.free()
print('SILINEN_KOSE', len(dead))
for x in bpy.context.scene.objects: x.select_set(x == o)
bpy.ops.export_scene.gltf(filepath=a[1], export_format='GLB', use_selection=True, export_image_format='JPEG', export_jpeg_quality=85)
