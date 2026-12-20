# Tripo Studio MCP'den inen dokulu GLB (iskeletsiz canavar) -> telefon GLB: tek mesh, üçgen azaltma, ayak yere,
# yüz +Z (Godot ileri), 1024 px doku (adı <ad> ki Godot <ad>_<ad>.jpg çıkarsın), isteğe bağlı önizleme.
# Kullanım: python canavar_glb.py -- <giris.glb> <cikti.glb> <ucgen> <boy_m> <dondur_derece> <ad> [onizleme.png]
# Tripo dışa aktarımı glTF'te +X'e bakar (Godot'ta +X); dondur_derece Blender Z ekseninde (çoğu zaman -90 değil, önizlemeye bak).
import bpy, sys, math
a = sys.argv[sys.argv.index('--') + 1:]
src, out, T, H, yaw, name = a[0], a[1], int(a[2]), float(a[3]), float(a[4]), a[5]
prev = a[6] if len(a) > 6 else None
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
for x in [x for x in bpy.context.scene.objects if x.type == 'ARMATURE']:
    for ch in x.children:
        mw = ch.matrix_world.copy(); ch.parent = None; ch.matrix_world = mw
    bpy.data.objects.remove(x)
ms = [o for o in bpy.context.scene.objects if o.type == 'MESH']
for o in bpy.context.scene.objects: o.select_set(o in ms)
bpy.context.view_layer.objects.active = ms[0]
if len(ms) > 1: bpy.ops.object.join()
o = bpy.context.view_layer.objects.active
for m in list(o.modifiers): o.modifiers.remove(m)
o.vertex_groups.clear()
bpy.ops.object.parent_clear(type='CLEAR_KEEP_TRANSFORM')
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
import mathutils
o.data.transform(mathutils.Matrix.Rotation(math.radians(yaw), 4, 'Z'))  # glTF içe aktarımı kuaterniyon kullanır: döndürmeyi doğrudan mesh'e uygula
me = o.data
# Kaynak dokuyu bul (ilk malzemenin Base Color'ı)
img = None
for mat in me.materials:
    if not mat or not mat.use_nodes: continue
    for n in mat.node_tree.nodes:
        if n.type == 'TEX_IMAGE' and n.image and any(l.to_socket.name == 'Base Color' for l in n.outputs['Color'].links):
            img = n.image; break
    if img: break
tris = sum(len(p.vertices) - 2 for p in me.polygons)
for _ in range(5):
    if tris <= T * 1.05: break
    m = o.modifiers.new('d', 'DECIMATE'); m.ratio = max(T / tris, 0.1); m.use_collapse_triangulate = True
    bpy.ops.object.modifier_apply(modifier='d')
    tris = sum(len(p.vertices) - 2 for p in me.polygons); print('ara', tris, flush=True)
zs = [v.co.z for v in me.vertices]; zmin, zmax = min(zs), max(zs)
xs = [v.co.x for v in me.vertices]; ys = [v.co.y for v in me.vertices]
cx = (min(xs) + max(xs)) / 2; cy = (min(ys) + max(ys)) / 2; s = H / (zmax - zmin)
for v in me.vertices: v.co = ((v.co.x - cx) * s, (v.co.y - cy) * s, (v.co.z - zmin) * s)
me.update()
for p in me.polygons: p.use_smooth = True
mat = bpy.data.materials.new(name); mat.use_nodes = True
b = mat.node_tree.nodes['Principled BSDF']
if img:
    img.pack() if not img.packed_file else None
    if img.size[0] > 1024: img.scale(1024, 1024)
    img.name = name
    t = mat.node_tree.nodes.new('ShaderNodeTexImage'); t.image = img
    mat.node_tree.links.new(t.outputs['Color'], b.inputs['Base Color'])
b.inputs['Roughness'].default_value = 0.85; b.inputs['Metallic'].default_value = 0.0
me.materials.clear(); me.materials.append(mat)
# yalnız bir UV katmanı kalsın
while len(me.uv_layers) > 1: me.uv_layers.remove(me.uv_layers[-1])
o.name = name
bpy.ops.export_scene.gltf(filepath=out, export_format='GLB', use_selection=True, export_image_format='JPEG',
                          export_jpeg_quality=85, export_normals=True)
print('BITTI', name, tris, 'boy', H, 'x', round((max(xs) - min(xs)) * s, 2), 'y', round((max(ys) - min(ys)) * s, 2), 'doku', bool(img), flush=True)
if prev:
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.cycles.samples = 12; sc.cycles.use_denoising = False
    w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[1].default_value = 1.5
    sun = bpy.data.objects.new('s', bpy.data.lights.new('s', 'SUN')); sc.collection.objects.link(sun); sun.data.energy = 3; sun.rotation_euler = (0.6, 0.3, 0.4)
    sc.render.resolution_x = 512; sc.render.resolution_y = 512; sc.render.resolution_percentage = 60
    cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam
    cam.data.type = 'ORTHO'; L = max((max(xs) - min(xs)) * s, (max(ys) - min(ys)) * s, H) * 1.2; cam.data.ortho_scale = L
    views = {'on': ((0, -10, H / 2), (math.radians(90), 0, 0)), 'yan': ((10, 0, H / 2), (math.radians(90), 0, math.radians(90)))}
    for k, (loc, rot) in views.items():
        cam.location = loc; cam.rotation_euler = rot
        sc.render.filepath = prev.replace('.png', f'_{k}.png'); bpy.ops.render.render(write_still=True)
