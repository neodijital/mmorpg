# Mixamo iskeletli, T-pozlu karakter FBX'i (animasyonsuz "With Skin") → iskeletsiz canavar .glb: kollar aşağı indirilir
# (omuzdan aşağı, dirsekten hafif öne bükük), poz mesh'e işlenir, iskelet atılır; boy ayarlanır, renk dokusu 1024 px.
# Hareket oyunda kodla verilir (MonsterView, "iki"). Kullanım:
# python mixamo_statik.py -- <model.fbx> <cikti.glb> <boy_m> <ad> [kol_acisi_derece=65] [dirsek_derece=25]
import bpy, sys, math
from mathutils import Vector, Matrix
a = sys.argv[sys.argv.index('--') + 1:]
SRC, OUT, H, NAME = a[0], a[1], float(a[2]), a[3]
KOL = math.radians(float(a[4]) if len(a) > 4 else 65); DIR = math.radians(float(a[5]) if len(a) > 5 else 25)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=SRC)
sc = bpy.context.scene
arm = next(o for o in sc.objects if o.type == 'ARMATURE')
body = next(o for o in sc.objects if o.type == 'MESH')
if arm.animation_data: arm.animation_data.action = None
for o in sc.objects: o.select_set(o == arm)
bpy.context.view_layer.objects.active = arm
bpy.ops.object.mode_set(mode='POSE')
for pb in arm.pose.bones: pb.matrix_basis = Matrix()
def rot_world(name, axis, ang):
    bpy.context.view_layer.update()
    pb = arm.pose.bones['mixamorig:' + name]
    hd = pb.head.copy()
    # dünya ekseni → armatür uzayı
    ax = (arm.matrix_world.inverted().to_3x3() @ Vector(axis)).normalized()
    R = Matrix.Rotation(ang, 4, ax)
    pb.matrix = Matrix.Translation(hd) @ R @ Matrix.Translation(-hd) @ pb.matrix
for side, s in (('Left', 1), ('Right', -1)):
    rot_world(side + 'Arm', (0, 1, 0), s * KOL)        # kol aşağı (dünya Y ekseni etrafında)
    rot_world(side + 'ForeArm', (1, 0, 0), -DIR)      # dirsek öne (-Y ön)
bpy.context.view_layer.update()
bpy.ops.object.mode_set(mode='OBJECT')
for o in sc.objects: o.select_set(o == body)
bpy.context.view_layer.objects.active = body
mod = next(m for m in body.modifiers if m.type == 'ARMATURE')
bpy.ops.object.modifier_apply(modifier=mod.name)
body.parent = None
mw = body.matrix_world.copy(); body.data.transform(mw); body.matrix_world = Matrix()
bpy.data.objects.remove(arm, do_unlink=True)
me = body.data
body.vertex_groups.clear()
zs = [v.co.z for v in me.vertices]; zmin, zmax = min(zs), max(zs)
xs = [v.co.x for v in me.vertices]; ys = [v.co.y for v in me.vertices]
cx = (min(xs) + max(xs)) / 2; cy = (min(ys) + max(ys)) / 2; k = H / (zmax - zmin)
for v in me.vertices: v.co = ((v.co.x - cx) * k, (v.co.y - cy) * k, (v.co.z - zmin) * k)
me.update()
img = next(i for i in bpy.data.images if 'diffuse' in i.filepath.lower() or 'diffuse' in i.name.lower()) \
    if any('diffuse' in (i.filepath + i.name).lower() for i in bpy.data.images) else bpy.data.images[0]
img.scale(1024, 1024); img.name = NAME
mat = bpy.data.materials.new(NAME); mat.use_nodes = True
b = mat.node_tree.nodes['Principled BSDF']; t = mat.node_tree.nodes.new('ShaderNodeTexImage'); t.image = img
mat.node_tree.links.new(t.outputs['Color'], b.inputs['Base Color']); b.inputs['Roughness'].default_value = 0.85
me.materials.clear(); me.materials.append(mat); body.name = NAME
for p in me.polygons: p.use_smooth = True
for o in sc.objects: o.select_set(o == body)
bpy.ops.export_scene.gltf(filepath=OUT, export_format='GLB', use_selection=True, export_image_format='JPEG', export_jpeg_quality=85)
print('BITTI', NAME, sum(len(p.vertices) - 2 for p in me.polygons), 'genislik', round((max(xs) - min(xs)) * k, 2), 'derinlik', round((max(ys) - min(ys)) * k, 2))
