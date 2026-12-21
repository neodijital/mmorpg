# Quaternius kurdunu (Sinsi Tilki) .fbx'ten oyunun .glb düzenine çevirir: önü +Z'ye döner (FBX'te +X'e bakıyordu,
# oyunda yan yan yürüyordu), gövde ortalanır, klipler Idle ve Walking adını alır.
#   python kurt_glb.py <kurt.fbx> <kurt.glb>      (bpy gerekir: pip install bpy)
# Ardından saldırı, darbe ve ölüm: python tools/tripo/canavar_hareket.py client-godot/Canavarlar quaternius/kurt
import bpy, math, sys
from mathutils import Matrix

giris, cikis = sys.argv[-2:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=giris)
bpy.context.scene.render.fps = 24
arm = bpy.data.objects['WolfArmature']
for a in bpy.data.actions: a.name = a.name.split('|')[-1]
# İskelet nesnesinin kendisi de animasyonlu: dönüş üstüne konan boş nesneye verilir.
kok = bpy.data.objects.new('Kurt', None)
bpy.context.scene.collection.objects.link(kok)
arm.parent = kok
kok.matrix_world = Matrix.Rotation(-math.pi / 2, 4, 'Z') @ Matrix.Translation((0.57, -0.31, 0))
bpy.context.view_layer.update()
bpy.ops.export_scene.gltf(filepath=cikis, export_format='GLB', export_animation_mode='ACTIONS', export_force_sampling=True, export_yup=True)
