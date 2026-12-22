# Kalenin gölge modeli: vadi_kale.glb'nin her parçasının sade kopyası (Harita/vadi_kale_golge.glb). Oyunda görünmez, yalnız
# güneş gölgesini düşürür (Scripts/World/GolgeVekili.cs). Kale her değiştiğinde EN SON (kale_kaya.py'den sonra) çalıştır.
#
#   python kale_golge.py <vadi_kale.glb> <vadi_kale_golge.glb>
#   (pip install bpy; Python 3.13)
import sys
import bpy
from mathutils import Vector

GIRDI, CIKTI = sys.argv[1], sys.argv[2]
EN_AZ = 800                    # bundan küçük parça kendi gölgesini düşürür
ORAN = {'Anit': 0.05}          # ortadaki anıt 80 bin üçgen, ince süsü gölgede seçilmez
VARSAYILAN = 0.35

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=GIRDI)
once = sonra = 0
for o in list(bpy.data.objects):
    if o.type != 'MESH': continue
    n = sum(len(p.vertices) - 2 for p in o.data.polygons)
    if o.name.startswith('Meydan') or n < EN_AZ:
        bpy.data.objects.remove(o); continue
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
    if o.data.users > 1: o.data = o.data.copy()
    d = o.data
    d.materials.clear()
    while d.uv_layers: d.uv_layers.remove(d.uv_layers[0])
    while d.color_attributes: d.color_attributes.remove(d.color_attributes[0])
    if d.has_custom_normals: bpy.ops.mesh.customdata_custom_splitnormals_clear()
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.mesh.remove_doubles(threshold=0.01); bpy.ops.object.mode_set(mode='OBJECT')
    # Zemin ve alçak yamaçlar biraz aşağı iner: sadeleşince asıl zeminin üstüne çıkıp çizgi çizgi gölge yapıyorlardı.
    # (Silinirlerse duvarların dibinden ışık sızar.)
    M = o.matrix_world; N = M.to_3x3().normalized(); asagi = M.inverted().to_3x3() @ Vector((0, 0, -0.3))
    zemin = {i for p in d.polygons if (N @ p.normal).z > 0.45 and (M @ p.center).z < 2.5 for i in p.vertices}
    for i in zemin: d.vertices[i].co += asagi
    m = o.modifiers.new('sade', 'DECIMATE'); m.ratio = ORAN.get(o.name, VARSAYILAN)
    if o.name not in ORAN:
        # Açık kenarlar yerinde kalsın: 64 m'lik parçalar birbirinden ayrılırsa aralarından ışık sızar.
        say = {}
        for p in d.polygons:
            for k in p.edge_keys: say[k] = say.get(k, 0) + 1
        kenar = {i for k, c in say.items() if c == 1 for i in k}
        # Surların ve kulelerin üst kenarı da kalsın: gölgenin dişli dış çizgisi oradan geliyor.
        dunya = [M @ v.co for v in d.vertices]; tepe = {}
        for v in dunya:
            for a in (-1, 0, 1):
                for b in (-1, 0, 1):
                    h = (int(v.x // 2) + a, int(v.y // 2) + b); tepe[h] = max(tepe.get(h, -99), v.z)
        kenar |= {i for i, v in enumerate(dunya) if v.z > 6 and v.z > tepe[int(v.x // 2), int(v.y // 2)] - 2.0}
        print(o.name, len(dunya), 'nokta, korunan', len(kenar))
        g = o.vertex_groups.new(name='ic'); g.add([v.index for v in d.vertices if v.index not in kenar], 1.0, 'REPLACE')
        m.vertex_group = 'ic'; m.vertex_group_factor = 1000
    bpy.ops.object.modifier_apply(modifier='sade')
    for p in d.polygons: p.use_smooth = True      # köşeler bölünmesin (küçük dosya)
    k = sum(len(p.vertices) - 2 for p in d.polygons); once += n; sonra += k
bpy.ops.object.select_all(action='SELECT')
bpy.ops.export_scene.gltf(filepath=CIKTI, export_format='GLB', export_normals=False, export_texcoords=False, export_materials='NONE')
print(f'{once} -> {sonra} üçgen')
