# Kale girişindeki dev at heykelleri (0.182.0): Tripo'dan gelen dokusuz at → taş dokulu, kaideli heykel (Doga/Sehir/dev_at.glb) ve
# aynadaki eşi (dev_at_ayna.glb). Doku burada pişirilir: renk (zemin taşı + oyuklarda koyuluk + yosun) ve yüksek modelin kabartması.
#
#   python3 -I dev_at.py <açık at.glb> <taş dokusu.jpg> <çıktı klasörü> [üçgen]     (1-2 dk; bpy gerekir)
#     açık: npx gltf-transform copy ham.glb acik.glb (Tripo'nun sıkıştırması Blender'da açılmaz)
#     taş dokusu: client-godot/Doga/Zemin/aerial_rocks_02.jpg
#
# Ölçü: kaide 6 m, bütün boy 30 m (kuleler 24,5 m). dev_at.glb +x'e bakar. Eksi ölçekle aynalamak ışığı bozduğu için eşi ayrı dosya.
import bpy, sys, math, bmesh
from mathutils import Matrix, Vector

src, zemin, cikti = sys.argv[1:4]; UCGEN = int(sys.argv[4]) if len(sys.argv) > 4 else 26000
KAIDE, BOY, EGIM = 6.0, 30.0, 13.0      # EGIM: at biraz daha dik şaha kalksın (derece)
ILERI, UZUN = 0.6, 5.6                  # atın kaidedeki yeri; kaidenin boyu eninden bu kadar uzun (kuyruk da üstünde kalsın)

bpy.ops.wm.read_factory_settings(use_empty=True); s = bpy.context.scene
s.render.engine = 'CYCLES'; s.cycles.samples = 12
bpy.ops.import_scene.gltf(filepath=src)
yuksek = max((o for o in s.objects if o.type == 'MESH'), key=lambda o: len(o.data.vertices))
yuksek.data.transform(Matrix.Rotation(math.radians(-90), 4, 'Z') @ yuksek.matrix_world); yuksek.matrix_world = Matrix(); yuksek.parent = None
v = [p.co for p in yuksek.data.vertices]; alt, arka = min(p.z for p in v), min(p.x for p in v)
ayak = [p for p in v if p.z < alt + .05 and p.x > arka + .25]
m = sum(ayak, Vector()) / len(ayak); m.z = alt
yuksek.data.transform(Matrix.Rotation(math.radians(-EGIM), 4, 'Y') @ Matrix.Translation(-m))
K = (BOY - KAIDE) / max(p.co.z for p in yuksek.data.vertices)
x0, x1 = min(p.co.x for p in yuksek.data.vertices), max(p.co.x for p in yuksek.data.vertices)
yuksek.data.transform(Matrix.Translation((ILERI, 0, KAIDE - .05)) @ Matrix.Scale(K, 4)); print('ölçek', K, 'x', x0 * K + ILERI, x1 * K + ILERI)

def sec(*o):
    bpy.ops.object.select_all(action='DESELECT')
    for k in o: k.select_set(True)
    bpy.context.view_layer.objects.active = o[-1]

def uv(o, aci=66):
    sec(o); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=math.radians(aci), island_margin=.003); bpy.ops.object.mode_set(mode='OBJECT')

alcak = yuksek.copy(); alcak.data = yuksek.data.copy(); s.collection.objects.link(alcak); alcak.name = 'At'
d = alcak.modifiers.new('d', 'DECIMATE'); d.ratio = UCGEN / len(yuksek.data.polygons); sec(alcak); bpy.ops.object.modifier_apply(modifier='d')
bpy.ops.object.shade_smooth(); uv(alcak)

def kutu(b, h, z0, pah):
    bpy.ops.mesh.primitive_cube_add(size=1); o = bpy.context.object; o.data.transform(Matrix.Translation((0, 0, z0 + h / 2)) @ Matrix.Diagonal((b + UZUN, b, h, 1)))
    k = o.modifiers.new('b', 'BEVEL'); k.width = pah; k.segments = 2; bpy.ops.object.modifier_apply(modifier='b'); return o
P = [kutu(16.4, 1.6, -1.0, .25), kutu(15.2, .8, .6, .25), kutu(13.4, 3.6, 1.4, .12), kutu(14.2, .45, 4.75, .15), kutu(15.0, .8, 5.2, .2)]
sec(*P); bpy.ops.object.join(); kaide = bpy.context.object; kaide.name = 'Kaide'; bpy.ops.object.shade_flat(); uv(kaide)

def tas(o, tugla):
    m = bpy.data.materials.new(o.name + '_pisir'); m.use_nodes = True; n, l = m.node_tree.nodes, m.node_tree.links; n.clear()
    def N(t, **k):
        q = n.new(t)
        for a, b in k.items(): setattr(q, a, b)
        return q
    def aralik(g, a, b, c, e):
        r = N('ShaderNodeMapRange')
        for i, x in enumerate((a, b, c, e)): r.inputs[i + 1].default_value = x
        l.new(g, r.inputs[0]); return r.outputs[0]
    def carp(a, b):
        q = N('ShaderNodeVectorMath', operation='MULTIPLY'); l.new(a, q.inputs[0]); l.new(b, q.inputs[1]); return q.outputs[0]
    g = N('ShaderNodeNewGeometry'); olc = N('ShaderNodeVectorMath', operation='SCALE'); olc.inputs[3].default_value = .17; l.new(g.outputs['Position'], olc.inputs[0])
    t = N('ShaderNodeTexImage', projection='BOX', projection_blend=.3); t.image = bpy.data.images.load(zemin, check_existing=True); l.new(olc.outputs[0], t.inputs[0])
    bw = N('ShaderNodeRGBToBW'); l.new(t.outputs[0], bw.inputs[0]); h = bw.outputs[0]
    leke = N('ShaderNodeTexNoise'); leke.inputs['Scale'].default_value = .22; leke.inputs['Detail'].default_value = 6; l.new(g.outputs['Position'], leke.inputs['Vector'])
    ton = N('ShaderNodeValToRGB'); e = ton.color_ramp.elements; e[0].position, e[1].position = .35, .68; e[0].color, e[1].color = (.19, .175, .15, 1), (.35, .325, .285, 1); l.new(leke.outputs[0], ton.inputs[0])
    c = carp(ton.outputs[0], aralik(h, .03, .35, .6, 1.12))
    for uzak, en_koyu in ((2.5, .32), (.45, .45)):          # geniş gölge ve oyma çizgilerinin kiri
        a = N('ShaderNodeAmbientOcclusion'); a.inputs['Distance'].default_value = uzak; a.samples = 8; c = carp(c, aralik(a.outputs['AO'], .25, 1, en_koyu, 1))
    if tugla:
        sx = N('ShaderNodeSeparateXYZ'); l.new(g.outputs['Position'], sx.inputs[0]); ad = N('ShaderNodeMath', operation='ADD'); l.new(sx.outputs[0], ad.inputs[0]); l.new(sx.outputs[1], ad.inputs[1])
        cb = N('ShaderNodeCombineXYZ'); l.new(ad.outputs[0], cb.inputs[0]); l.new(sx.outputs[2], cb.inputs[1]); b = N('ShaderNodeTexBrick')
        for k, x in {'Scale': 1, 'Brick Width': 2.1, 'Row Height': .9, 'Mortar Size': .035, 'Color1': (1, 1, 1, 1), 'Color2': (.72, .72, .72, 1), 'Mortar': (.3, .3, .3, 1)}.items(): b.inputs[k].default_value = x
        l.new(cb.outputs[0], b.inputs['Vector'])
        c = carp(c, b.outputs[0])
        ck = N('ShaderNodeMath', operation='SUBTRACT'); l.new(h, ck.inputs[0]); l.new(b.outputs['Fac'], ck.inputs[1]); h = ck.outputs[0]
    sn = N('ShaderNodeSeparateXYZ'); l.new(g.outputs['Normal'], sn.inputs[0]); y = N('ShaderNodeMath', operation='MULTIPLY', use_clamp=True)
    l.new(aralik(sn.outputs[2], .55, 1, 0, 1), y.inputs[0]); l.new(aralik(leke.outputs[0], .42, .62, 0, .5), y.inputs[1])
    mx = N('ShaderNodeMix', data_type='RGBA'); l.new(y.outputs[0], mx.inputs[0]); l.new(c, mx.inputs[6]); mx.inputs[7].default_value = (.075, .09, .035, 1)
    em = N('ShaderNodeEmission'); l.new(mx.outputs[2], em.inputs[0]); out = N('ShaderNodeOutputMaterial'); l.new(em.outputs[0], out.inputs[0])
    bp = N('ShaderNodeBump'); bp.inputs['Strength'].default_value = .5; bp.inputs['Distance'].default_value = .3; l.new(h, bp.inputs['Height'])
    pb = N('ShaderNodeBsdfPrincipled'); l.new(bp.outputs[0], pb.inputs['Normal'])
    o.data.materials.clear(); o.data.materials.append(m)
    return lambda: l.new(pb.outputs[0], out.inputs[0])

def pisir(kaynak, hedef, px, tugla):
    kabartma = tas(kaynak, tugla); R = []
    ayni = kaynak is hedef
    if not ayni: hm = bpy.data.materials.new('hedef'); hm.use_nodes = True; hedef.data.materials.clear(); hedef.data.materials.append(hm)
    n = hedef.data.materials[0].node_tree.nodes; ti = n.new('ShaderNodeTexImage'); n.active = ti
    sec(hedef) if ayni else sec(kaynak, hedef)
    ek = {} if ayni else dict(use_selected_to_active=True, cage_extrusion=.35, max_ray_distance=1.0)
    for ad, tur in (('renk', 'EMIT'), ('normal', 'NORMAL')):
        im = bpy.data.images.new(f'{hedef.name.lower()}_{ad}', px, px); R.append(im); ti.image = im
        if tur == 'NORMAL': im.colorspace_settings.name = 'Non-Color'; kabartma(); s.cycles.samples = 4
        bpy.ops.object.bake(type=tur, margin=8, **ek); s.cycles.samples = 12
    m = bpy.data.materials.new(hedef.name + '_tas'); m.use_nodes = True; n, l = m.node_tree.nodes, m.node_tree.links; b = n['Principled BSDF']; b.inputs['Roughness'].default_value = .95
    a = n.new('ShaderNodeTexImage'); a.image = R[0]; l.new(a.outputs[0], b.inputs[0]); a = n.new('ShaderNodeTexImage'); a.image = R[1]; k = n.new('ShaderNodeNormalMap'); l.new(a.outputs[0], k.inputs['Color']); l.new(k.outputs[0], b.inputs['Normal'])
    hedef.data.materials.clear(); hedef.data.materials.append(m)

kaide.hide_render = True; pisir(yuksek, alcak, 2048, False); kaide.hide_render = False
yuksek.hide_render = True; pisir(kaide, kaide, 1024, True)
bpy.data.objects.remove(yuksek)
print('üçgen', [sum(len(p.vertices) - 2 for p in o.data.polygons) for o in (alcak, kaide)], 'tepe', max(p.co.z for p in alcak.data.vertices))
def yaz(ad, malzeme='EXPORT'):
    sec(alcak, kaide); bpy.ops.export_scene.gltf(filepath=f'{cikti}/{ad}.glb', use_selection=True, export_materials=malzeme, export_image_format='JPEG', export_jpeg_quality=88, export_tangents=True)
yaz('dev_at')
for o in (alcak, kaide):
    bm = bmesh.new(); bm.from_mesh(o.data)
    for p in bm.verts: p.co.x *= -1
    bmesh.ops.reverse_faces(bm, faces=bm.faces); bm.to_mesh(o.data); bm.free()
yaz('dev_at_ayna', 'NONE')     # dokuları dev_at.glb'ninkiler (SehirSusleri.cs), APK'da iki kez yer tutmasın
