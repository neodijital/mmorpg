# Meshy silah FBX'ini (doku paketi: *_texture.fbx + *_texture.png) GLB'ye çevirir: tek mesh, en çok <hedef_ucgen> üçgen,
# yalnız renk dokusu 512 px JPEG. Sonra silah_hazirla.py ile yönlendir.
# blender -b -P silah_fbx.py -- <texture.fbx|.glb> <albedo.png|-> <out.glb> <hedef_ucgen>
# (ya da python silah_fbx.py -- ..., bpy modülüyle). Doku '-' ise modelin kendi dokusu (GLB içindeki) kullanılır.
import bpy, sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from silah_ortak import ice_aktar, doku
a=sys.argv[sys.argv.index('--')+1:]
src, albedo, out, target = a[0], a[1], a[2], int(a[3])
bpy.ops.wm.read_factory_settings(use_empty=True)
ice_aktar(src)
ms=[x for x in bpy.context.scene.objects if x.type=='MESH']
for o in bpy.context.scene.objects: o.select_set(o.type=='MESH')
bpy.context.view_layer.objects.active=ms[0]
if len(ms)>1: bpy.ops.object.join()
o=bpy.context.view_layer.objects.active
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
me=o.data
tris=sum(len(p.vertices)-2 for p in me.polygons)
if tris>target:
    m=o.modifiers.new('d','DECIMATE'); m.ratio=target/tris; m.use_collapse_triangulate=True
    bpy.ops.object.modifier_apply(modifier='d')
else:
    m=o.modifiers.new('t','TRIANGULATE'); bpy.ops.object.modifier_apply(modifier='t')
img=doku(albedo, o)  # Godot dokuyu <model>_0.jpg diye çıkarır
mat=bpy.data.materials.new('Silah'); mat.use_nodes=True
b=mat.node_tree.nodes['Principled BSDF']; t=mat.node_tree.nodes.new('ShaderNodeTexImage'); t.image=img
mat.node_tree.links.new(t.outputs['Color'], b.inputs['Base Color'])
me.materials.clear(); me.materials.append(mat)
o.name='Silah'
bpy.ops.export_scene.gltf(filepath=out, export_format='GLB', use_selection=True, export_image_format='JPEG', export_jpeg_quality=85, export_normals=True, export_texcoords=True, export_tangents=False)
print('BITTI', tris, '->', sum(len(p.vertices)-2 for p in me.polygons))
