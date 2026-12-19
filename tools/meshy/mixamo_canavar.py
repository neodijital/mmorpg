"""Mixamo'da iskelet takılmış canavarı ve kliplerini tek, animasyonlu .glb yapar.

Kullanım:
  python mixamo_canavar.py -- <model.fbx (With Skin)> <klasör> <çıktı.glb> Idle=<klip> Walk=<klip> ...
  ör. python mixamo_canavar.py -- 1-tas_dev.fbx indir/ tas_dev.glb "Idle=mutant breathing idle" "Walk=mutant walking" \
      "Run=mutant run" "Attack=mutant punch" "Death=mutant dying"

Klipler "Without Skin" Mixamo FBX'idir (klasör/<klip>.fbx), aynı iskeleti (mixamorig:) kullanır. Klip adları oyundaki
MonsterView.AnimAdlari tablosuna uyar (idle, walk, run, attack, hit, death). Her klipte kalçanın yatay kayması
silinir: canavar sunucunun verdiği yerde oynar ("In Place" işaretlenmemiş olsa bile). Doku 1024 px JPEG olarak gömülür.
"""
import bpy, sys, os
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
model, klasor, cikti = argv[0], argv[1], argv[2]
klipler = [a.split("=", 1) for a in argv[3:]]

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=model)
arm = next(o for o in bpy.data.objects if o.type == "ARMATURE")
for a in list(bpy.data.actions):
    bpy.data.actions.remove(a)   # With Skin dosyasındaki tek karelik T-poz kaydı
# FBX içe aktarımı iskelete 90° dönüş ve ölçek bırakır: dosyaya böyle giderse Godot'da modelin boyu (Bounds) yanlış
# ölçülür. Dönüşü ve ölçeği iskelete ve modele işle, kök kimlik dönüşümlü kalsın.
bpy.ops.object.select_all(action="DESELECT")
for o in bpy.data.objects:
    if o.type in ("ARMATURE", "MESH"):
        o.select_set(True)
bpy.context.view_layer.objects.active = arm
bpy.ops.object.transform_apply(location=False, rotation=True, scale=True)

def yatay_kaymayi_sil(act):
    b = arm.data.bones.get("mixamorig:Hips")
    yol = 'pose.bones["mixamorig:Hips"].location'
    tum = [f for l in act.layers for st in l.strips for cb in st.channelbags for f in cb.fcurves]
    fc = [next((f for f in tum if f.data_path == yol and f.array_index == i), None) for i in range(3)]
    if b is None or any(f is None for f in fc):
        return 0.0
    m = (arm.matrix_world.to_3x3() @ b.matrix_local.to_3x3())
    mi = m.inverted()
    n = len(fc[0].keyframe_points)
    ilk = m @ Vector([fc[i].keyframe_points[0].co[1] for i in range(3)])
    en = 0.0
    for k in range(n):
        d = m @ Vector([fc[i].keyframe_points[k].co[1] for i in range(3)])
        en = max(en, (Vector((d.x, d.y, 0)) - Vector((ilk.x, ilk.y, 0))).length)
        d.x, d.y = ilk.x, ilk.y   # Blender'da z yukarı: x/y yatay
        y = mi @ d
        for i in range(3):
            kp = fc[i].keyframe_points[k]
            kp.co[1] = y[i]
            kp.handle_left[1] = kp.handle_right[1] = y[i]
    for f in fc:
        f.update()
    return en

arm.animation_data_create()
for ad, klip in klipler:
    yol = os.path.join(klasor, klip + ".fbx")
    once = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=yol)
    yeni = [o for o in bpy.data.objects if o not in once]
    act = next(o for o in yeni if o.type == "ARMATURE").animation_data.action
    for o in yeni:
        bpy.data.objects.remove(o, do_unlink=True)
    act.name = ad
    act.use_fake_user = True
    kay = yatay_kaymayi_sil(act)
    tr = arm.animation_data.nla_tracks.new()
    tr.name = ad
    st = tr.strips.new(ad, int(act.frame_range[0]), act)
    if act.slots:
        st.action_slot = act.slots[0]
    print(f"KLIP {ad:7} {klip:28} kare {int(act.frame_range[0])}-{int(act.frame_range[1])}  silinen kayma {kay:.2f} m")

for o in list(bpy.data.objects):
    if o.type not in ("ARMATURE", "MESH"):
        bpy.data.objects.remove(o, do_unlink=True)
for im in bpy.data.images:
    if im.size[0] > 1024:
        im.scale(1024, 1024)

bpy.ops.export_scene.gltf(filepath=cikti, export_format="GLB", export_animation_mode="NLA_TRACKS",
    export_image_format="JPEG", export_jpeg_quality=85, export_apply=False, export_cameras=False,
    export_lights=False, export_force_sampling=True, export_optimize_animation_size=True)
print("OK", cikti, os.path.getsize(cikti))
