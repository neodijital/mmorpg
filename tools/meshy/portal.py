import bpy, sys
a=sys.argv[sys.argv.index('--')+1:]
src, albedo, out, target_tris, height = a[0], a[1], a[2], int(a[3]), float(a[4])
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
o=[x for x in bpy.context.scene.objects if x.type=='MESH'][0]
bpy.context.view_layer.objects.active=o; o.select_set(True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
me=o.data
tris=sum(len(p.vertices)-2 for p in me.polygons)
m=o.modifiers.new('d','DECIMATE'); m.ratio=target_tris/tris; m.use_collapse_triangulate=True
bpy.ops.object.modifier_apply(modifier='d')
zs=[v.co.z for v in me.vertices]; zmin,zmax=min(zs),max(zs)
xs=[v.co.x for v in me.vertices]; ys=[v.co.y for v in me.vertices]
cx=(min(xs)+max(xs))/2; cy=(min(ys)+max(ys))/2; s=height/(zmax-zmin)
for v in me.vertices: v.co=((v.co.x-cx)*s,(v.co.y-cy)*s,(v.co.z-zmin)*s)
me.update()
for p in me.polygons: p.use_smooth=False
img=bpy.data.images.load(albedo); img.scale(1024,1024)
mat=bpy.data.materials.new(a[5] if len(a)>5 else 'Portal'); mat.use_nodes=True
b=mat.node_tree.nodes['Principled BSDF']; t=mat.node_tree.nodes.new('ShaderNodeTexImage'); t.image=img
mat.node_tree.links.new(t.outputs['Color'], b.inputs['Base Color']); b.inputs['Roughness'].default_value=0.85
me.materials.clear(); me.materials.append(mat)
o.name=a[5] if len(a)>5 else 'Portal'
bpy.ops.export_scene.gltf(filepath=out, export_format='GLB', use_selection=True, export_image_format='JPEG', export_jpeg_quality=85, export_normals=True)
print('BITTI', sum(len(p.vertices)-2 for p in me.polygons), 'boy', zmax-zmin, '->', height, 'genislik', (max(xs)-min(xs))*s, 'derinlik', (max(ys)-min(ys))*s)
