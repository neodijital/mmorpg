# Tripo Studio MCP'den iskeletli + hazır animasyonlu dışa aktarılan GLB -> telefon GLB (iskelet ve klipler korunur).
# Mesh üçgen azaltılır (ağırlıklar korunur), doku 1024 px, kök düğümle döndürülüp boyuna ölçeklenir.
# Klip adları Tripo hazırlarının adıyla kalır (idle, walk, run, slash, hit_to_body_01, fall); MonsterView.AnimAdlari eşler.
# Kullanım: python canavar_rig.py -- <giris_cozulmus.glb> <cikti.glb> <ucgen> <boy_m> <dondur_derece> <ad> [onizleme.png]
import bpy, sys, math
a = sys.argv[sys.argv.index('--') + 1:]
src, out, T, H, yaw, name = a[0], a[1], int(a[2]), float(a[3]), float(a[4]), a[5]
prev = a[6] if len(a) > 6 else None
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
arm = [o for o in bpy.context.scene.objects if o.type == 'ARMATURE'][0]
for o in [o for o in bpy.context.scene.objects if o.type == 'MESH' and o.parent != arm]:
    bpy.data.objects.remove(o)   # Tripo'nun kemik gösterim küresi vb.
ms = [o for o in bpy.context.scene.objects if o.type == 'MESH']
bpy.ops.object.select_all(action='DESELECT')
for o in ms: o.select_set(True)
bpy.context.view_layer.objects.active = ms[0]
if len(ms) > 1: bpy.ops.object.join()
o = bpy.context.view_layer.objects.active
me = o.data
img = None
for mat in me.materials:
    if mat and mat.use_nodes:
        for n in mat.node_tree.nodes:
            if n.type == 'TEX_IMAGE' and n.image and any(l.to_socket.name == 'Base Color' for l in n.outputs['Color'].links):
                img = n.image; break
    if img: break
tris = sum(len(p.vertices) - 2 for p in me.polygons)
for _ in range(5):
    if tris <= T * 1.05: break
    m = o.modifiers.new('d', 'DECIMATE'); m.ratio = max(T / tris, 0.1); m.use_collapse_triangulate = True
    bpy.ops.object.modifier_move_to_index(modifier='d', index=0)
    bpy.ops.object.modifier_apply(modifier='d')
    tris = sum(len(p.vertices) - 2 for p in me.polygons); print('ara', tris, flush=True)
for p in me.polygons: p.use_smooth = True
mat = bpy.data.materials.new(name); mat.use_nodes = True
b = mat.node_tree.nodes['Principled BSDF']
if img:
    if img.size[0] > 1024: img.scale(1024, 1024)
    img.name = name
    t = mat.node_tree.nodes.new('ShaderNodeTexImage'); t.image = img
    mat.node_tree.links.new(t.outputs['Color'], b.inputs['Base Color'])
b.inputs['Roughness'].default_value = 0.85; b.inputs['Metallic'].default_value = 0.0
me.materials.clear(); me.materials.append(mat)
while len(me.uv_layers) > 1: me.uv_layers.remove(me.uv_layers[-1])
o.name = name
# dinlenme pozunda boy (dünya koordinatı)
bpy.context.view_layer.update()
ws = [o.matrix_world @ v.co for v in me.vertices]
zmin = min(v.z for v in ws); zmax = max(v.z for v in ws)
s = H / (zmax - zmin)
root = bpy.data.objects.new(name + '_kok', None); bpy.context.scene.collection.objects.link(root)
arm.parent = root
root.rotation_euler = (0, 0, math.radians(yaw)); root.scale = (s, s, s); root.location = (0, 0, -zmin * s)
bpy.context.view_layer.update()
for x in bpy.data.actions: x.name = x.name.split(':')[-1]   # 'preset:quadruped:walk' → 'walk'
print('BITTI', name, tris, 'boy', H, 'klipler', [x.name for x in bpy.data.actions], 'doku', bool(img), flush=True)
bpy.ops.object.select_all(action='DESELECT')
for x in (root, arm, o): x.select_set(True)
bpy.ops.export_scene.gltf(filepath=out, export_format='GLB', use_selection=True, export_image_format='JPEG',
                          export_jpeg_quality=85, export_animation_mode='ACTIONS', export_force_sampling=True)
if prev:
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.cycles.samples = 12; sc.cycles.use_denoising = False
    w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[1].default_value = 1.5
    sun = bpy.data.objects.new('s', bpy.data.lights.new('s', 'SUN')); sc.collection.objects.link(sun); sun.data.energy = 3; sun.rotation_euler = (0.6, 0.3, 0.4)
    sc.render.resolution_x = 512; sc.render.resolution_y = 512; sc.render.resolution_percentage = 60
    cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam
    cam.data.type = 'ORTHO'; cam.data.ortho_scale = H * 1.5
    cam.location = (0, -10, H / 2); cam.rotation_euler = (math.radians(90), 0, 0)
    arm.animation_data_create()
    for i, act in enumerate([x for x in bpy.data.actions][:6]):
        arm.animation_data.action = act
        sc.frame_set(int(act.frame_range[0] + (act.frame_range[1] - act.frame_range[0]) * 0.4))
        sc.render.filepath = prev.replace('.png', f'_{act.name}.png'); bpy.ops.render.render(write_still=True)
