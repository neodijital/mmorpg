# Meydanın yanındaki anıtın (vadi_kale.glb → "Anit", 80 bin üçgen) UZAK kopyasını yapar: üçgeni azaltır, UV'yi yeniden açar
# ve eski modelin rengini yeni dokuya pişirir. Yakında özgün model çizilir (Island.cs, AnitUzak); düz sadeleştirme
# merdiveni, korkuluğu ve heykelleri yakından belli olacak kadar bozuyor. kale_kur.py yeniden çalışırsa bu da çalıştırılır.
#
#   python anit_sade.py <vadi_kale.glb> <vadi_anit_uzak.glb> [üçgen=34000] [doku px=2048]
#   (pip install bpy; Python 3.13; ~1 dk)
import os
import sys

import bpy

GIRDI, CIKTI = sys.argv[1], sys.argv[2]
UCGEN = int(sys.argv[3]) if len(sys.argv) > 3 else 34000
PX = int(sys.argv[4]) if len(sys.argv) > 4 else 2048
AD = 'Anit'
# Ana merdiven (oyun koordinatı x, z): basamaklar uzaktan da çizgi çizgi seçiliyor, sadeleştirmeden korunur.
MERDIVEN = (504.0, 518.0, 383.0, 402.0)
CEKIM = 0.02      # merdivenin sadeleşme payı (0: hiç, 1: her yer kadar)

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=GIRDI)
for o in list(bpy.data.objects):
    if o.name != AD:
        bpy.data.objects.remove(o)
eski = bpy.data.objects[AD]
once = len(eski.data.polygons)


def sec(o):
    bpy.ops.object.select_all(action='DESELECT')
    o.select_set(True)
    bpy.context.view_layer.objects.active = o


# UV dikişlerinde ayrılmış köşeler kaynaşmadan sadeleştirme yüzeyi yırtar.
yeni = eski.copy()
yeni.data = eski.data.copy()
yeni.name = 'yeni'
bpy.context.collection.objects.link(yeni)
sec(yeni)
if yeni.data.has_custom_normals:
    bpy.ops.mesh.customdata_custom_splitnormals_clear()
bpy.ops.object.mode_set(mode='EDIT')
bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.mesh.remove_doubles(threshold=0.002)
bpy.ops.mesh.dissolve_degenerate(threshold=0.002)
bpy.ops.object.mode_set(mode='OBJECT')
md = yeni.modifiers.new('sade', 'DECIMATE')
md.ratio = UCGEN / len(yeni.data.polygons)
md.use_collapse_triangulate = True
grup = yeni.vertex_groups.new(name='pay')
x0, x1, z0, z1 = MERDIVEN
for v in yeni.data.vertices:
    p = yeni.matrix_world @ v.co          # Blender'da y = -z
    icte = x0 < p.x < x1 and z0 < -p.y < z1
    grup.add([v.index], CEKIM if icte else 1.0, 'REPLACE')
md.vertex_group = 'pay'
bpy.ops.object.modifier_apply(modifier='sade')

while yeni.data.uv_layers:
    yeni.data.uv_layers.remove(yeni.data.uv_layers[0])
yeni.data.uv_layers.new(name='UVMap')
bpy.ops.object.mode_set(mode='EDIT')
bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.smart_project(angle_limit=1.15, island_margin=0.0015, area_weight=0.0)
bpy.ops.object.mode_set(mode='OBJECT')
bpy.ops.object.shade_smooth_by_angle(angle=0.7)
# Yüzey yönleri özgünden: basamak ve oyma gölgeleri ile yosun (gölgelendirici yöne göre seçer) aynı yerde kalır.
md = yeni.modifiers.new('yon', 'DATA_TRANSFER')
md.object = eski
md.use_loop_data = True
md.data_types_loops = {'CUSTOM_NORMAL'}
md.loop_mapping = 'POLYINTERP_NEAREST'
bpy.ops.object.modifier_apply(modifier='yon')

# Eski renk (ışıksız) → yeni doku.
m = eski.data.materials[0]
nt = m.node_tree
resim = next(n for n in nt.nodes if n.type == 'TEX_IMAGE')
isi = nt.nodes.new('ShaderNodeEmission')
nt.links.new(resim.outputs['Color'], isi.inputs['Color'])
nt.links.new(isi.outputs['Emission'], next(n for n in nt.nodes if n.type == 'OUTPUT_MATERIAL').inputs['Surface'])
hedef = bpy.data.images.new('anit', PX, PX, alpha=False)
ym = bpy.data.materials.new('yeni')
ym.use_nodes = True
tn = ym.node_tree.nodes.new('ShaderNodeTexImage')
tn.image = hedef
ym.node_tree.nodes.active = tn
yeni.data.materials.clear()
yeni.data.materials.append(ym)
sc = bpy.context.scene
sc.render.engine = 'CYCLES'
sc.cycles.samples = 4
sc.render.bake.use_selected_to_active = True
sc.render.bake.cage_extrusion = 0.12
sc.render.bake.max_ray_distance = 0.8
sc.render.bake.margin = 8
eski.hide_render = False
sec(yeni)
eski.select_set(True)
bpy.context.view_layer.objects.active = yeni
bpy.ops.object.bake(type='EMIT')
# Dokusuyla birlikte tek parçalık küçük bir glb.
sec(yeni)
bpy.data.objects.remove(eski)
yeni.name = AD
for x in list(ym.node_tree.nodes):
    if x.type == 'BSDF_PRINCIPLED':
        ym.node_tree.links.new(tn.outputs['Color'], x.inputs['Base Color'])
        x.inputs['Roughness'].default_value = 1.0
ym.name = 'vadi_anit_uzak'
hedef.name = 'renk'
bpy.ops.export_scene.gltf(filepath=CIKTI, use_selection=True, export_yup=True, export_apply=True,
                          export_image_format='JPEG', export_image_quality=90)
print(f"anıt: {once} → {len(yeni.data.polygons)} üçgen, doku {PX} px, {os.path.getsize(CIKTI) / 1e6:.2f} MB")
