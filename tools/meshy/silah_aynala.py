# Tek yüzlü silahı iki yüzlü yapar: ön yüz (Blender'da -Y tarafı) sapın orta düzleminden kesilip arkaya aynalanır. Tripo
# sayfasında topuz başının arkası çoğu zaman düz ve boş gelir; ikonda ve elde arkası görünür. silah_pisir.py çıktısına,
# silah_ekle.py'den önce uygulanır. Doku ve üçgen sayısı aynı mertebede kalır (iki yüz aynı UV'yi paylaşır).
#   python silah_aynala.py -- <silah.glb> ...    (dosyanın üstüne yazar; ikinci kez çalıştırmak bir şey değiştirmez)
import sys
import bpy, bmesh  # bmesh ancak bpy yüklendikten sonra bulunur
import numpy as np

for yol in sys.argv[sys.argv.index('--') + 1:]:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=yol)
    o = next(x for x in bpy.context.scene.objects if x.type == 'MESH')
    bpy.context.view_layer.objects.active = o; o.select_set(True)
    bpy.ops.object.parent_clear(type='CLEAR_KEEP_TRANSFORM')
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    P = np.array([v.co for v in o.data.vertices])
    z = (P[:, 2] - P[:, 2].min()) / np.ptp(P[:, 2])
    sap = P[(z > 0.2) & (z < 0.5), 1]
    orta = float((sap.min() + sap.max()) / 2)
    if 'custom_normal' in o.data.attributes: o.data.attributes.remove(o.data.attributes['custom_normal'])
    bm = bmesh.new(); bm.from_mesh(o.data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-6)
    bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, orta, 0), plane_no=(0, 1, 0),
                           clear_outer=True, dist=1e-6)
    ek = [g for g in bmesh.ops.duplicate(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:])['geom']]
    for v in (g for g in ek if isinstance(g, bmesh.types.BMVert)): v.co.y = 2 * orta - v.co.y
    bmesh.ops.reverse_faces(bm, faces=[g for g in ek if isinstance(g, bmesh.types.BMFace)])
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    for f in bm.faces: f.smooth = True
    n = len(bm.faces); bm.to_mesh(o.data); bm.free()
    bpy.ops.export_scene.gltf(filepath=yol, export_format='GLB', use_selection=True, export_image_format='AUTO',
                              export_normals=True, export_texcoords=True, export_tangents=False)
    print('AYNA', yol, 'üçgen', n)
