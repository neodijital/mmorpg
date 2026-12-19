# Birden çok silahın tek mesh'te yan yana durduğu Tripo/Meshy "sayfa" modelini silah silah ayırır (yüz merkezine göre kutu),
# her birini en çok <ucgen> üçgene indirip 512 px renk dokulu GLB yazar. Sonra her çıktı silah_hazirla.py ile yönlendirilir.
#   python silah_kit.py -- <sayfa.fbx|.glb> <basecolor.png|-> <cikti_klasoru> "ad:xmin,xmax,zmin,zmax:ucgen[:egik=k,c,sol|sag]" ...
# Doku '-' ise modelin kendi dokusu (GLB içindeki) kullanılır.
# egik: yan yana eğik duran iki silahı ayırır; x - k*z < c olan yüzler "sol", büyük olanlar "sag".
# Kutular modelin kendi ölçüsünde (önden bakış: x sağ, z yukarı). Parçaları görmek için kitsplit.py ... list.
import bpy, bmesh, sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from silah_ortak import ice_aktar, doku
a = sys.argv[sys.argv.index('--') + 1:]
SRC, ALB, OUT, specs = a[0], a[1], a[2], a[3:]
os.makedirs(OUT, exist_ok=True)
for spec in specs:
    name, box, tris, *ek = spec.split(':')
    x0, x1, z0, z1 = (float(t) for t in box.split(','))
    bpy.ops.wm.read_factory_settings(use_empty=True)
    ice_aktar(SRC)
    ms = [x for x in bpy.context.scene.objects if x.type == 'MESH']
    for x in bpy.context.scene.objects: x.select_set(x.type == 'MESH')
    bpy.context.view_layer.objects.active = ms[0]
    if len(ms) > 1: bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    me = o.data
    bm = bmesh.new(); bm.from_mesh(me)
    def tut(c):
        if not (x0 <= c.x <= x1 and z0 <= c.z <= z1): return False
        for e in ek:
            if e.startswith('egik='):
                k, cc, yan = e[5:].split(',')
                s = c.x - float(k) * c.z
                if (s < float(cc)) != (yan == 'sol'): return False
        return True
    sil = [f for f in bm.faces if not tut(f.calc_center_median())]
    bmesh.ops.delete(bm, geom=sil, context='FACES')
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context='VERTS')
    bm.to_mesh(me); bm.free()
    n = sum(len(p.vertices) - 2 for p in me.polygons)
    if n > int(tris):
        m = o.modifiers.new('d', 'DECIMATE'); m.ratio = int(tris) / n; m.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier='d')
    img = doku(ALB, o)
    mat = bpy.data.materials.new('Silah'); mat.use_nodes = True
    b = mat.node_tree.nodes['Principled BSDF']; t = mat.node_tree.nodes.new('ShaderNodeTexImage'); t.image = img
    mat.node_tree.links.new(t.outputs['Color'], b.inputs['Base Color'])
    me.materials.clear(); me.materials.append(mat)
    o.name = 'Silah'
    bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, name + '.glb'), export_format='GLB', use_selection=True,
                              export_image_format='JPEG', export_jpeg_quality=85, export_normals=True,
                              export_texcoords=True, export_tangents=False)
    print('BITTI', name, n, '->', sum(len(p.vertices) - 2 for p in me.polygons), flush=True)
