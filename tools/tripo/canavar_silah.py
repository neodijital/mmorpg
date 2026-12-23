# Yaratıkların elindeki silahlar: oyuncu silahlarının (client-godot/Silahlar) sadeleştirilmiş, küçük dokulu kopyaları.
# Kalabalıkta on yaratığın silahı on binlerce üçgen olmasın diye. Kredi harcamaz (pip install bpy).
#   python canavar_silah.py -- <Silahlar klasörü> <cikti klasörü> <ucgen> <doku px> ad ...
# Silah dosyaları: uzun eksen yukarı (+Y), kabza y = 0, uzunluk 1; MonsterView.SilahTak elin kemiklerine göre yerleştirir.
import bpy, sys, os
a = sys.argv[sys.argv.index('--') + 1:]
kok, cik, T, px = a[0], a[1], int(a[2]), int(a[3])
for ad in a[4:]:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=os.path.join(kok, ad + '.glb'))
    ms = [o for o in bpy.context.scene.objects if o.type == 'MESH']
    bpy.ops.object.select_all(action='DESELECT')
    for o in ms: o.select_set(True)
    bpy.context.view_layer.objects.active = ms[0]
    if len(ms) > 1: bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active
    bpy.ops.object.parent_clear(type='CLEAR_KEEP_TRANSFORM')
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    me = o.data
    # aynı yerdeki köşeler birleşsin (doku dikişi köşe verisinde kalır), yoksa sadeleştirme dikişlerden yırtar
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.mesh.remove_doubles(threshold=1e-5); bpy.ops.object.mode_set(mode='OBJECT')
    n = lambda: sum(len(p.vertices) - 2 for p in me.polygons)
    for _ in range(5):
        if n() <= T * 1.05: break
        m = o.modifiers.new('d', 'DECIMATE'); m.ratio = T / n(); m.use_collapse_triangulate = True
        bpy.ops.object.modifier_apply(modifier='d')
    for p in me.polygons: p.use_smooth = True
    img = next((x.image for mt in me.materials if mt and mt.use_nodes for x in mt.node_tree.nodes if x.type == 'TEX_IMAGE' and x.image
                and any(l.to_socket.name == 'Base Color' for l in x.outputs['Color'].links)), None)
    mat = bpy.data.materials.new('silah'); mat.use_nodes = True; b = mat.node_tree.nodes['Principled BSDF']
    b.inputs['Roughness'].default_value = .6; b.inputs['Metallic'].default_value = 0
    if img:
        img.scale(px, px); img.name = ad
        t = mat.node_tree.nodes.new('ShaderNodeTexImage'); t.image = img; mat.node_tree.links.new(t.outputs['Color'], b.inputs['Base Color'])
    me.materials.clear(); me.materials.append(mat); o.name = ad
    d = o.dimensions
    bpy.ops.export_scene.gltf(filepath=os.path.join(cik, ad + '.glb'), export_format='GLB', use_selection=True, export_image_format='JPEG', export_jpeg_quality=85)
    print('BITTI', ad, n(), [round(x, 2) for x in d], 'doku', bool(img), flush=True)
