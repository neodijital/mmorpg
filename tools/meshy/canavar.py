# Meshy canavar/eşya modeli (iskeletsiz) -> telefon GLB: üçgen azaltma, ayak yere, yüz +Z (oyunda ileri), 1024 px doku.
# Kullanım: python canavar.py -- <texture.fbx> <texture.png> <cikti.glb> <ucgen> <boy_m> <dondur_derece> <ad> [onizleme.png]
# Önizleme (Cycles, CPU) <ad>_on/_yan/_ust.png yazar: "on" görüntüsünde hayvanın yüzü görünmeli; değilse dondur_derece ver.
import bpy, sys, math, mathutils
a=sys.argv[sys.argv.index('--')+1:]
src, albedo, out, T, H, yaw, name = a[0],a[1],a[2],int(a[3]),float(a[4]),float(a[5]),a[6]
prev=a[7] if len(a)>7 else None
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=src)
o=[x for x in bpy.context.scene.objects if x.type=='MESH'][0]
# Tripo'nun iskeletli (rig) FBX'i: iskelet atılır, mesh dinlenme pozunda kalır (hareket oyunda koddan).
for x in [x for x in bpy.context.scene.objects if x.type=='ARMATURE']:
    for ch in x.children:
        mw=ch.matrix_world.copy(); ch.parent=None; ch.matrix_world=mw
    bpy.data.objects.remove(x)
for m in list(o.modifiers): o.modifiers.remove(m)
o.vertex_groups.clear()
bpy.context.view_layer.objects.active=o; o.select_set(True)
o.rotation_euler.z += math.radians(yaw)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
me=o.data
tris=sum(len(p.vertices)-2 for p in me.polygons)
if tris>T:
    # büyük modelde iki adım daha kararlı
    for _ in range(4):
        if tris <= T*1.05: break
        r=max(T/tris, 0.1)
        m=o.modifiers.new('d','DECIMATE'); m.ratio=r; m.use_collapse_triangulate=True
        bpy.ops.object.modifier_apply(modifier='d')
        tris=sum(len(p.vertices)-2 for p in me.polygons); print('ara', tris, flush=True)
zs=[v.co.z for v in me.vertices]; zmin,zmax=min(zs),max(zs)
xs=[v.co.x for v in me.vertices]; ys=[v.co.y for v in me.vertices]
cx=(min(xs)+max(xs))/2; cy=(min(ys)+max(ys))/2; s=H/(zmax-zmin)
for v in me.vertices: v.co=((v.co.x-cx)*s,(v.co.y-cy)*s,(v.co.z-zmin)*s)
me.update()
for p in me.polygons: p.use_smooth=True
img=bpy.data.images.load(albedo); img.scale(1024,1024); img.name=name  # Godot dokuyu <ad>_<ad>.jpg çıkarır
mat=bpy.data.materials.new(name); mat.use_nodes=True
b=mat.node_tree.nodes['Principled BSDF']; t=mat.node_tree.nodes.new('ShaderNodeTexImage'); t.image=img
mat.node_tree.links.new(t.outputs['Color'], b.inputs['Base Color']); b.inputs['Roughness'].default_value=0.85
b.inputs['Metallic'].default_value=0.0
me.materials.clear(); me.materials.append(mat)
o.name=name
bpy.ops.export_scene.gltf(filepath=out, export_format='GLB', use_selection=True, export_image_format='JPEG', export_jpeg_quality=85, export_normals=True)
print('BITTI', name, tris, 'boy', H, 'genislik(x)', round((max(xs)-min(xs))*s,2), 'boy(y)', round((max(ys)-min(ys))*s,2), flush=True)
if prev:
    sc=bpy.context.scene
    sc.render.engine='CYCLES'; sc.cycles.device='CPU'; sc.cycles.samples=12; sc.cycles.use_denoising=False
    w=bpy.data.worlds.new('w'); sc.world=w; w.use_nodes=True; w.node_tree.nodes['Background'].inputs[1].default_value=1.5
    sun=bpy.data.objects.new('s', bpy.data.lights.new('s','SUN')); sc.collection.objects.link(sun); sun.data.energy=3; sun.rotation_euler=(0.6,0.3,0.4)
    sc.render.resolution_x=512; sc.render.resolution_y=512; sc.render.resolution_percentage=60
    cam=bpy.data.objects.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera=cam
    cam.data.type='ORTHO'; L=max((max(xs)-min(xs))*s,(max(ys)-min(ys))*s,H)*1.2; cam.data.ortho_scale=L
    # Godot +Z (ileri) = Blender -Y. Kamera -Y yönünden ve yandan (+X)
    views={'on':((0,-10,H/2),(math.radians(90),0,0)),'yan':((10,0,H/2),(math.radians(90),0,math.radians(90))),'ust':((0,0,10),(0,0,0))}
    for k,(loc,rot) in views.items():
        cam.location=loc; cam.rotation_euler=rot
        sc.render.filepath=prev.replace('.png',f'_{k}.png'); bpy.ops.render.render(write_still=True)
