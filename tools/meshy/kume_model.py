# Ortam kümelerinin (Doga/kumeler.json) küçük eşyaları: Tripo kredisi harcamadan, Blender'da koddan kurulur ve gerçek doku
# fotoğraflarıyla (Poly Haven, CC0) tek 1024 dokuya pişirilir. Çıktı Doga/Bitki biçiminde: <ad>.obj (tabanı y=0, ortası
# x=z=0, en büyük boyu 1), <ad>.mtl, <ad>.jpg, <ad>_normal.jpg.
#
#   python kume_model.py <poly haven klasoru> <cikti klasoru> [ad ...]
#   (pip install bpy numpy; Python 3.13)
#   Klasörde: doku/<ad>_Diffuse.jpg ve <ad>_nor_gl.jpg (pine_bark, bark_brown_02, weathered_planks, thatch_roof_angled),
#   doku/mossy_rock_Diffuse.jpg (Doga/Zemin'den), wooden_axe_03/ (gltf, 2k). Kit_Demirhane için: grey_roof_tiles_02,
#   medieval_blocks_02, cobblestone_floor_08 (dokusu 2048 pişirilir, kabartması 1024).
import glob, math, os, random, sys
import bpy, bmesh
import numpy as np
from mathutils import Matrix, Vector, noise

KAYNAK, OUT, ISTEK = sys.argv[1], sys.argv[2], sys.argv[3:]
BOY, AO_GUC = 1024, 0.55
D = math.radians


# ---------------------------------------------------------------- malzemeler
def malzeme(ad, doku=None, ton=(1, 1, 1), doygun=1.0, parlak=1.0, kur=None):
    m = bpy.data.materials.get(ad)
    if m: return m
    m = bpy.data.materials.new(ad); m.use_nodes = True; nt = m.node_tree; b = nt.nodes['Principled BSDF']; b.inputs['Roughness'].default_value = .9
    if doku:
        uv = nt.nodes.new('ShaderNodeUVMap'); uv.uv_map = 'doku'
        t = nt.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images.load(f'{KAYNAK}/doku/{doku}_Diffuse.jpg', check_existing=True); nt.links.new(uv.outputs[0], t.inputs[0])
        h = nt.nodes.new('ShaderNodeHueSaturation'); h.inputs['Saturation'].default_value = doygun; h.inputs['Value'].default_value = parlak; nt.links.new(t.outputs[0], h.inputs['Color'])
        k = nt.nodes.new('ShaderNodeMix'); k.data_type = 'RGBA'; k.blend_type = 'MULTIPLY'; k.inputs[0].default_value = 1; k.inputs[7].default_value = (*ton, 1)
        nt.links.new(h.outputs[0], k.inputs[6]); nt.links.new(k.outputs[2], b.inputs['Base Color'])
        nor = f'{KAYNAK}/doku/{doku}_nor_gl.jpg'
        if os.path.exists(nor):
            t2 = nt.nodes.new('ShaderNodeTexImage'); t2.image = bpy.data.images.load(nor, check_existing=True); t2.image.colorspace_settings.name = 'Non-Color'; nt.links.new(uv.outputs[0], t2.inputs[0])
            n = nt.nodes.new('ShaderNodeNormalMap'); n.uv_map = 'doku'; nt.links.new(t2.outputs[0], n.inputs['Color']); nt.links.new(n.outputs[0], b.inputs['Normal'])
    elif kur: kur(nt, b)
    return m


def halkali(koyu, acik):
    """Kesilmiş odun ucu: yıl halkaları ('doku' UV'sinin ortası 0,0)."""
    def f(nt, b):
        uv = nt.nodes.new('ShaderNodeUVMap'); uv.uv_map = 'doku'
        w = nt.nodes.new('ShaderNodeTexWave'); w.wave_type = 'RINGS'; w.rings_direction = 'Z'; w.inputs['Scale'].default_value = 3.2
        w.inputs['Distortion'].default_value = 2.2; w.inputs['Detail'].default_value = 3; w.inputs['Detail Scale'].default_value = 1.6; nt.links.new(uv.outputs[0], w.inputs[0])
        g = nt.nodes.new('ShaderNodeTexNoise'); g.inputs['Scale'].default_value = 2.5; g.inputs['Detail'].default_value = 6; nt.links.new(uv.outputs[0], g.inputs[0])
        o = nt.nodes.new('ShaderNodeMath'); o.operation = 'MULTIPLY_ADD'; o.inputs[1].default_value = .45; nt.links.new(w.outputs[1], o.inputs[0])
        g2 = nt.nodes.new('ShaderNodeMath'); g2.inputs[1].default_value = .55; g2.operation = 'MULTIPLY'; nt.links.new(g.outputs[0], g2.inputs[0]); nt.links.new(g2.outputs[0], o.inputs[2])
        r = nt.nodes.new('ShaderNodeValToRGB'); r.color_ramp.elements[0].color = (*koyu, 1); r.color_ramp.elements[1].color = (*acik, 1)
        r.color_ramp.elements[0].position = .2; r.color_ramp.elements[1].position = .75; nt.links.new(o.outputs[0], r.inputs[0]); nt.links.new(r.outputs[0], b.inputs['Base Color'])
    return f


def benek(renkler, olcek=9.0):
    """Gürültüyle karışan renkler (demir pası, kül, kor). renkler: [(konum, rgb), ...]"""
    def f(nt, b):
        c = nt.nodes.new('ShaderNodeTexCoord'); g = nt.nodes.new('ShaderNodeTexNoise'); g.inputs['Scale'].default_value = olcek; g.inputs['Detail'].default_value = 8; nt.links.new(c.outputs['Object'], g.inputs[0])
        r = nt.nodes.new('ShaderNodeValToRGB'); e = r.color_ramp.elements
        while len(e) < len(renkler): e.new(.5)
        for k, (p, rgb) in enumerate(renkler): e[k].position = p; e[k].color = (*rgb, 1)
        nt.links.new(g.outputs[0], r.inputs[0]); nt.links.new(r.outputs[0], b.inputs['Base Color'])
        bu = nt.nodes.new('ShaderNodeBump'); bu.inputs['Strength'].default_value = .5; bu.inputs['Distance'].default_value = .02; nt.links.new(g.outputs[0], bu.inputs['Height']); nt.links.new(bu.outputs[0], b.inputs['Normal'])
    return f


KABUK = lambda: malzeme('kabuk', 'pine_bark', (.95, .9, .85), .55, 1.0)
KABUK2 = lambda: malzeme('kabuk2', 'bark_brown_02', (.95, .85, .72), .7, 1.0)
KESIT = lambda: malzeme('kesit', kur=halkali((.17, .095, .045), (.50, .34, .19)))
YARIK = lambda: malzeme('yarik', 'weathered_planks', (1.0, .84, .62), .8, 4.2)
TAHTA = lambda: malzeme('tahta', 'weathered_planks', (1.0, .93, .84), .85, 2.3)
DEMIR = lambda: malzeme('demir', kur=benek([(.35, (.028, .026, .025)), (.55, (.075, .055, .042)), (.72, (.17, .075, .035))], 14))
YANIK = lambda: malzeme('yanik', 'pine_bark', (.16, .145, .135), .15, 1.0)
KUL = lambda: malzeme('kul', kur=benek([(.36, (.015, .013, .012)), (.5, (.05, .045, .042)), (.60, (.13, .12, .11)), (.66, (.5, .09, .015)), (.74, (1.0, .32, .04))], 6))
TAS = lambda: malzeme('tas', 'mossy_rock', (1.12, 1.04, .92), .75, 1.25)
CEVHER = lambda: malzeme('cevher', 'mossy_rock', (.72, .62, .54), .12, 1.0)
SAMAN = lambda: malzeme('saman', 'thatch_roof_angled', (1.0, .74, .34), .15, 3.6)
IP = lambda: malzeme('ip', kur=benek([(.3, (.16, .11, .06)), (.7, (.34, .25, .15))], 40))


# ---------------------------------------------------------------- parçalar
class Kur:
    def __init__(s): s.bm = bmesh.new(); s.uv = s.bm.loops.layers.uv.new('doku'); s.mat = []

    def no(s, m):
        if m not in s.mat: s.mat.append(m)
        return s.mat.index(m)

    def yuz(s, vs, uv, m):
        try: f = s.bm.faces.new(vs)
        except ValueError: return
        f.material_index = s.no(m); f.smooth = True
        for l, t in zip(f.loops, uv): l[s.uv].uv = t

    def kutuk(s, M, boy, r, kenar=10, dilim=1, m=None, uc=None, dalga=.06, bas=0, son=360, r2=None):
        """Ekseni Z olan gövde; bas-son derece arası (yarılmış odun: 0-90). Yarık yüzler YARIK."""
        m, uc = m or KABUK(), uc or KESIT(); tam = son - bas >= 360; n = kenar if tam else kenar + 1; tohum = random.uniform(0, 99); o = random.random(); r2 = r2 or r
        hal = []
        for d in range(dilim + 1):
            t = d / dilim; sat = []
            for k in range(n):
                a = D(bas + (son - bas) * k / kenar); q = (r + (r2 - r) * t) * (1 + dalga * noise.noise(Vector((math.cos(a) * 1.5, math.sin(a) * 1.5, tohum + t * 2))) * 2)
                sat.append(s.bm.verts.new(M @ Vector((q * math.cos(a), q * math.sin(a), boy * (t - .5)))))
            hal.append(sat)
        cev = math.tau * r * (son - bas) / 360
        for d in range(dilim):
            for k in range(kenar):
                k2 = (k + 1) % n; u0, u1 = cev * k / kenar + o, cev * (k + 1) / kenar + o; v0, v1 = boy * d / dilim + o, boy * (d + 1) / dilim + o
                s.yuz([hal[d][k], hal[d][k2], hal[d + 1][k2], hal[d + 1][k]], [(u0, v0), (u1, v0), (u1, v1), (u0, v1)], m)
        aci = [D(bas + (son - bas) * k / kenar) for k in range(n)]; ox = random.uniform(-.05, .05)
        for sat, ust in ((hal[0], 0), (hal[-1], 1)):
            z = M @ Vector((0, 0, boy * (ust - .5)))
            if tam: vs = sat; uv = [(math.cos(a) + ox, math.sin(a)) for a in aci]
            else: vs = sat + [s.bm.verts.new(z)]; uv = [(math.cos(a), math.sin(a)) for a in aci] + [(0, 0)]
            if not ust: vs, uv = vs[::-1], uv[::-1]
            s.yuz(vs, uv, uc)
        if not tam:
            za, zu = M @ Vector((0, 0, -boy / 2)), M @ Vector((0, 0, boy / 2))
            for k, ters in ((0, 0), (n - 1, 1)):
                q = [s.bm.verts.new(p) for p in (za, hal[0][k].co, hal[-1][k].co, zu)]; uv = [(o, o), (o + r, o), (o + r, o + boy), (o, o + boy)]
                if ters: q, uv = q[::-1], uv[::-1]
                s.yuz(q, uv, YARIK())

    def kutu(s, M, x, y, z, m=None, pah=.0, sap=0.0):
        """Ortası M'de, uzun kenarı X olan tahta; doku boyuna akar. sap: köşe oynaması (m)."""
        m = m or TAHTA(); o1, o2 = random.random(), random.random(); b2 = bmesh.new(); bmesh.ops.create_cube(b2, size=1)
        for v in b2.verts: v.co = Vector((v.co.x * x, v.co.y * y, v.co.z * z)) + Vector([random.uniform(-sap, sap) for _ in range(3)])
        if pah: bmesh.ops.bevel(b2, geom=list(b2.edges), offset=pah, segments=1, affect='EDGES')
        b2.normal_update(); esle = {v: s.bm.verts.new(M @ v.co) for v in b2.verts}
        for f in b2.faces:
            n = f.normal; e = max(range(3), key=lambda k: abs(n[k])); uv = []
            for v in f.verts:
                c = v.co; uv.append(((c.y if e == 2 else c.z if e == 1 else c.y) + o1, (c.x if e != 0 else c.z) + o2))
            s.yuz([esle[v] for v in f.verts], uv, m)
        b2.free()

    def blok(s, M, x, y, z, m, olcek=.5, ust=None):
        """Ortası M'de büyük kutu: dokusu her yüzde dik durur (duvar, çatı, döşeme). olcek: metre başına doku; ust: üst yüzün malzemesi."""
        o1, o2 = random.random(), random.random(); b2 = bmesh.new(); bmesh.ops.create_cube(b2, size=1)
        for v in b2.verts: v.co = Vector((v.co.x * x, v.co.y * y, v.co.z * z))
        b2.normal_update(); esle = {v: s.bm.verts.new(M @ v.co) for v in b2.verts}
        for f in b2.faces:
            e = max(range(3), key=lambda k: abs(f.normal[k])); i, k = [(1, 2), (0, 2), (0, 1)][e]
            s.yuz([esle[v] for v in f.verts], [(v.co[i] * olcek + o1, v.co[k] * olcek + o2) for v in f.verts], ust if ust and e == 2 and f.normal.z > 0 else m)
        b2.free()

    def cember(s, M, r, en, kal, kenar, m, bas=0, son=360):
        """Dikdörtgen kesitli halka (ekseni Z): tekerlek çemberi, demir kuşak."""
        n = kenar if son - bas >= 360 else kenar + 1; h = []
        for k in range(n):
            a = D(bas + (son - bas) * k / kenar); c = Vector((math.cos(a), math.sin(a), 0))
            h.append([s.bm.verts.new(M @ (c * q + Vector((0, 0, z)))) for q, z in ((r, -en / 2), (r, en / 2), (r - kal, en / 2), (r - kal, -en / 2))])
        for k in range(kenar):
            a, b = h[k], h[(k + 1) % n]; u0, u1 = math.tau * r * k / kenar, math.tau * r * (k + 1) / kenar
            for q in range(4): w = en if q % 2 == 0 else kal; s.yuz([a[q], b[q], b[(q + 1) % 4], a[(q + 1) % 4]], [(q * .2, u0), (q * .2, u1), (q * .2 + w, u1), (q * .2 + w, u0)], m)

    def kaya(s, M, x, y, z, bol=3, puruz=.12, m=None, tohum=None):
        """Küreye yakın, gürültüyle yontulmuş taş."""
        t = random.uniform(0, 99) if tohum is None else tohum; b2 = bmesh.new(); bmesh.ops.create_cube(b2, size=1); bmesh.ops.subdivide_edges(b2, edges=list(b2.edges), cuts=bol, use_grid_fill=True)
        for v in b2.verts:
            p = v.co.copy(); q = p.lerp(p.normalized() * .62, .45); g = noise.fractal(q * 2.3 + Vector((t, t, t)), 1, 2, 3); v.co = Vector((q.x * x, q.y * y, q.z * z)) * (1 + puruz * g)
        b2.normal_update(); esle = {v: s.bm.verts.new(M @ v.co) for v in b2.verts}
        for f in b2.faces:
            e = max(range(3), key=lambda k: abs(f.normal[k])); i, k = [(1, 2), (0, 2), (0, 1)][e]
            s.yuz([esle[v] for v in f.verts], [(v.co[i] * .5 + t, v.co[k] * .5 + t) for v in f.verts], m or TAS())
        b2.free()

    def gltf(s, yol, M, ucgen):
        """Poly Haven modelini kendi malzemesiyle ekler."""
        once = set(bpy.data.objects); bpy.ops.import_scene.gltf(filepath=yol); yeni = [o for o in bpy.data.objects if o not in once and o.type == 'MESH']
        for o in yeni:
            me = o.data; top = sum(len(p.vertices) - 2 for p in me.polygons)
            bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
            bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.remove_doubles(threshold=1e-5); bpy.ops.object.mode_set(mode='OBJECT')
            d = o.modifiers.new('d', 'DECIMATE'); d.ratio = min(1, ucgen / top); bpy.ops.object.modifier_apply(modifier='d')
            uv = o.data.uv_layers.active.data; W = (M([o.matrix_world @ v.co for v in o.data.vertices]) if callable(M) else M) @ o.matrix_world; vs = [s.bm.verts.new(W @ v.co) for v in o.data.vertices]
            mats = list(o.data.materials)
            for mt in mats:
                b = next(n for n in mt.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
                for l in list(b.inputs['Metallic'].links): mt.node_tree.links.remove(l)
                b.inputs['Metallic'].default_value = 0
                k = mt.node_tree.nodes.new('ShaderNodeUVMap'); k.uv_map = 'doku'
                for n in mt.node_tree.nodes:
                    if n.type == 'TEX_IMAGE': mt.node_tree.links.new(k.outputs[0], n.inputs[0])
                    if n.type == 'NORMAL_MAP': n.uv_map = 'doku'
            for p in o.data.polygons: s.yuz([vs[v] for v in p.vertices], [tuple(uv[l].uv) for l in p.loop_indices], mats[p.material_index])
            bpy.data.objects.remove(o)


def T(x=0, y=0, z=0, rx=0, ry=0, rz=0): return Matrix.Translation((x, y, z)) @ Matrix.Rotation(D(rz), 4, 'Z') @ Matrix.Rotation(D(ry), 4, 'Y') @ Matrix.Rotation(D(rx), 4, 'X')


# ---------------------------------------------------------------- eşyalar (ölçüler m)
def Kit_OdunYigini(k):
    r = .105; y = 0
    for kat, n in enumerate((9, 8, 7, 5, 3)):
        for i in range(n):
            x = (i - (n - 1) / 2) * r * 2.05 + random.uniform(-.012, .012); z = r + kat * r * 1.74; boy = random.uniform(.62, .72)
            M = T(x, random.uniform(-.045, .045), z, 90, 0, random.uniform(-3, 3)) @ Matrix.Rotation(random.uniform(0, 6.28), 4, 'Z')
            if random.random() < .42: k.kutuk(M @ T(-.03, -.03), boy, r * 1.55, 4, bas=0, son=95)
            else: k.kutuk(M, boy, r * random.uniform(.86, 1.04), 8)
    for x in (-1, 1):                                                            # yığını tutan kazıklar
        for y in (-.2, .2): k.kutuk(T(x * 1.03, y, .42, 0, x * 5), .95, .035, 6, m=KABUK2())


def Kit_Ates(k):
    k.kutuk(T(0, 0, .0), .09, .6, 22, 1, KUL(), KUL(), .12, r2=.5)
    for i in range(7):
        a = i * 360 / 7 + random.uniform(-12, 12); e = random.uniform(48, 60); boy = random.uniform(.72, .9)
        M = T(rz=a) @ T(.27, 0, .27) @ T(ry=-(90 - e)); k.kutuk(M, boy, random.uniform(.045, .065), 7, 2, YANIK(), YANIK(), .12)
    for i in range(4): k.kutuk(T(random.uniform(-.3, .3), random.uniform(-.3, .3), .1, 90, 0, random.uniform(0, 180)), random.uniform(.4, .6), .05, 7, 1, YANIK(), KUL(), .12)


def balta_yeri(vs):
    """Balta (sapı Z, başı tepede): ağzı kütüğe saplı, sapı 38 derece yukarı."""
    zu, za = max(v.z for v in vs), min(v.z for v in vs); bas = [v for v in vs if v.z > zu - (zu - za) * .22]; sap = [v for v in vs if v.z < za + (zu - za) * .6]
    ort = lambda q: sum(q, Vector()) / len(q); eks = ort(sap); uc = max(bas, key=lambda v: (v.xy - eks.xy).length); b = Vector((uc.x - eks.x, uc.y - eks.y, 0)).normalized(); z = Vector((0, 0, 1))
    a = D(38); hz, hb = Vector((-math.cos(a), 0, -math.sin(a))), Vector((math.sin(a), 0, -math.cos(a)))      # sap yönü -z → dışarı yukarı
    R = Matrix((hz, hb, hz.cross(hb))).transposed() @ Matrix((z, b, z.cross(b)))
    return Matrix.Translation(Vector((-.04, .03, .435)) - R @ uc) @ R.to_4x4()


def Kit_BaltaliKutuk(k):
    k.kutuk(T(0, 0, .24), .48, .36, 18, 3, KABUK2(), KESIT(), .07, r2=.32)
    k.gltf(glob.glob(f'{KAYNAK}/wooden_axe_03/*.gltf')[0], balta_yeri, 900)
    for i in range(4): k.kutuk(T(*[(.52, .1), (-.5, .26), (.35, -.45), (-.42, -.35)][i], .07, 90, random.uniform(0, 90), random.uniform(0, 180)), .42, .13, 4, bas=0, son=100)


def tekerlek(k, M, r=.5, cubuk=10, en=.07):
    k.cember(M, r, en, .075, 22, TAHTA()); k.cember(M, r + .012, en * .8, .014, 22, DEMIR())
    k.kutuk(M, en * 2.6, .085, 10, 1, TAHTA(), KESIT(), 0); k.cember(M @ T(0, 0, en * 1.15), .092, .025, .02, 10, DEMIR()); k.cember(M @ T(0, 0, -en * 1.15), .092, .025, .02, 10, DEMIR())
    for i in range(cubuk): k.kutu(M @ T(rz=i * 360 / cubuk) @ T((r + .02) / 2, 0, 0), r - .1, .042, .036, TAHTA(), .006)


def Kit_Tekerlek(k): tekerlek(k, T(0, 0, .5, 90))


def Kit_SandikEski(k):
    for y in (-.27, .27):
        for i in range(3): k.kutu(T(0, y, .1 + i * .155), .92, .035, .148, TAHTA(), .006, .003)
    for x in (-.45, .45):
        for i in range(3): k.kutu(T(x, 0, .1 + i * .155, rz=90), .54, .035, .148, TAHTA(), .006, .003)
    for i in range(5):                                                           # kubbeli kapak
        a = 30 + i * 30; k.kutu(T(0, -.235 * math.cos(D(a)), .47 + .16 * math.sin(D(a)), 90 - a), .97, .142, .03, TAHTA(), .005, .003)
    for x in (-.47, .47): k.kutuk(T(x, 0, .49, 0, 90), .025, .2, 12, 1, TAHTA(), TAHTA(), 0)
    for x in (-.3, .3):
        for y in (-.293, .293): k.kutu(T(x, y, .26), .06, .014, .5, DEMIR(), .003)
        for i in range(5): a = 30 + i * 30; k.kutu(T(x, -.254 * math.cos(D(a)), .47 + .18 * math.sin(D(a)), 90 - a), .06, .146, .014, DEMIR(), .003)
    k.kutu(T(0, -.3, .47), .13, .03, .16, DEMIR(), .008); k.kutu(T(0, 0, .02), .97, .6, .04, TAHTA(), .006)


def Kit_Sutun(k):
    n, r = 20, .42
    k.kutu(T(0, 0, .11), 1.25, 1.25, .24, TAS(), .03, .015); k.kutuk(T(0, 0, .31), .18, .54, 20, 1, TAS(), TAS(), .02); k.kutuk(T(0, 0, .44), .1, .48, 20, 1, TAS(), TAS(), .02)
    yuk = 2.5; hal = []                                                       # yivli gövde; tepesi eğri kırık
    for d in range(7):
        t = d / 6; sat = []
        for i in range(n * 2):
            a = math.tau * i / (n * 2); q = r * (1 - .1 * t) * (1 if i % 2 else .93) * (1 + .03 * noise.noise(Vector((math.cos(a), math.sin(a), t * 6))))
            z = .48 + yuk * t
            if d == 6: z += .42 * math.cos(a - .7) + .3 * noise.noise(Vector((math.cos(a) * 2.4, math.sin(a) * 2.4, 7)))
            sat.append(k.bm.verts.new((q * math.cos(a), q * math.sin(a), z)))
        hal.append(sat)
    for d in range(6):
        for i in range(n * 2):
            j = (i + 1) % (n * 2); u0, u1 = i * .034, (i + 1) * .034; k.yuz([hal[d][i], hal[d][j], hal[d + 1][j], hal[d + 1][i]], [(u0, d * .22), (u1, d * .22), (u1, d * .22 + .22), (u0, d * .22 + .22)], TAS())
    orta = k.bm.verts.new((.03, .05, .48 + yuk - .12))
    for i in range(n * 2): j = (i + 1) % (n * 2); k.yuz([hal[6][i], hal[6][j], orta], [(hal[6][i].co.x * .5, hal[6][i].co.y * .5), (hal[6][j].co.x * .5, hal[6][j].co.y * .5), (0, 0)], TAS())
    k.kutuk(T(1.12, -.35, .34, 90, 0, 35), .8, .37, 18, 2, TAS(), TAS(), .09)                # yere düşmüş parça
    for x, y, b in ((.85, .55, .34), (-.8, .5, .26), (.3, -.95, .3), (1.6, .3, .2)): k.kaya(T(x, y, b * .3, rz=random.uniform(0, 90)), b * 1.3, b, b * .9, 2, .2)


def Kit_DikiliTas(k):
    k.kaya(T(0, 0, 1.35, 3, -4, 20), 1.0, .62, 3.1, 7, .16, tohum=11)
    for x, y, b in ((.62, .3, .4), (-.6, -.25, .34), (.1, -.6, .26)): k.kaya(T(x, y, b * .25, rz=random.uniform(0, 90)), b * 1.3, b, b, 3, .2)


def Kit_Saman(k):
    k.kutu(T(0, 0, .27), 1.15, .56, .54, SAMAN(), .06, .02)
    for x in (-.3, .3):
        for M, a, b in ((T(x, 0, .553), .03, .5), (T(x, .293, .27, 90), .03, .46), (T(x, -.293, .27, 90), .03, .46)): k.kutu(M, a, b, .025, IP())
    for i in range(46):                                                         # dağınık saplar
        a = random.uniform(0, 6.28); q = random.uniform(.5, .82); k.kutu(T(q * math.cos(a) * 1.05, q * math.sin(a) * .75, random.uniform(.008, .05), 0, random.uniform(-14, 14), random.uniform(0, 180)), random.uniform(.14, .3), .012, .01, SAMAN())
    for i in range(30): k.kutu(T(random.uniform(-.55, .55), random.choice((-1, 1)) * random.uniform(.2, .3), random.uniform(.45, .56), random.uniform(-40, 40), random.uniform(-30, 30), random.uniform(0, 180)), random.uniform(.1, .2), .01, .01, SAMAN())


def Kit_ElArabasi(k):
    M = T(0, 0, .52, 0, 7)
    for i in range(4): k.kutu(M @ T(0, -.225 + i * .15, 0), 1.0, .143, .03, TAHTA(), .005, .004)
    for y in (-.33, .33):
        for z in (.1, .245): k.kutu(M @ T(0, y, z, y * 24), 1.04, .03, .135, TAHTA(), .005, .004)
        k.kutu(M @ T(-.25, y * .85, -.05), 2.0, .055, .06, TAHTA(), .01)
        for x in (-.42, .42): k.kutu(M @ T(x, y * 1.05, .13, y * 24), .05, .03, .34, TAHTA(), .005)
        k.kutu(M @ T(-.42, y * .8, -.27, y * -14), .05, .05, .44, TAHTA(), .008)
    for x in (-.5, .5):
        for z in (.1, .245): k.kutu(M @ T(x, 0, z, 0, 0, 90), .6, .028, .135, TAHTA(), .005, .004)
    tekerlek(k, T(.66, 0, .3, 90), .3, 8, .05); k.kutuk(T(.66, 0, .3, 90), .62, .025, 8, 1, DEMIR(), DEMIR(), 0)
    k.kaya(M @ T(.02, 0, .14), .95, .6, .4, 5, .2, SAMAN(), 5)


def Kit_MadenVagonu(k):
    for y in (-.36, .36): k.kutu(T(0, y, .06), 2.1, .06, .1, DEMIR(), .01)
    for x in (-.8, -.27, .27, .8): k.kutu(T(x, 0, .0, rz=90 + random.uniform(-3, 3)), 1.2, .17, .09, TAHTA(), .015, .008)
    for x in (-.4, .4):
        for y in (-.36, .36): k.kutuk(T(x, y, .27, 90), .06, .17, 14, 1, DEMIR(), DEMIR(), 0); k.cember(T(x, y * .93, .27, 90), .2, .025, .05, 14, DEMIR())
        k.kutuk(T(x, 0, .27, 90), .8, .03, 8, 1, DEMIR(), DEMIR(), 0)
    k.kutu(T(0, 0, .42), 1.3, .62, .08, TAHTA(), .01)
    for i in range(4):
        z = .54 + i * .155; g = i * .035
        for y in (-1, 1): k.kutu(T(0, y * (.36 + g), z, -y * 13), 1.24 + g * 2, .04, .15, TAHTA(), .006, .004)
        for x in (-1, 1): k.kutu(T(x * (.62 + g), 0, z, rz=90), .72 + g * 2, .04, .15, TAHTA(), .006, .004)
    for x in (-.6, .6):
        for y in (-1, 1): k.kutu(T(x, y * .44, .78, -y * 13), .07, .02, .66, DEMIR(), .004)
    for i in range(16): b = random.uniform(.2, .34); k.kaya(T(random.uniform(-.48, .48), random.uniform(-.27, .27), random.uniform(1.0, 1.14), random.uniform(0, 90), 0, random.uniform(0, 90)), b * 1.2, b, b, 1, .25, CEVHER())


CATI = lambda: malzeme('cati', 'grey_roof_tiles_02', (.62, .82, 1.12), 1.0, .85)
DUVAR = lambda: malzeme('duvar', 'medieval_blocks_02', (.96, 1.0, 1.0), .38, .95)
DOSEME = lambda: malzeme('doseme', 'cobblestone_floor_08', (1.0, .96, .88), .7, .85)
KIRIS = lambda: malzeme('kiris', 'weathered_planks', (1.0, .84, .68), .9, 1.5)
CELIK = lambda: malzeme('celik', kur=benek([(.35, (.16, .165, .175)), (.6, (.30, .31, .33)), (.75, (.42, .42, .43))], 10))
KOR = lambda: malzeme('kor', kur=benek([(.34, (.02, .015, .012)), (.46, (.10, .02, .005)), (.56, (.85, .14, .01)), (.70, (1.0, .50, .08))], 5))


def Kit_Demirhane(k):
    """Şehrin demirhanesi: önü açık, taş duvarlı, arduvaz çatılı; içinde ocak, önünde örs. Önü -y (oyunda +z)."""
    k.blok(T(0, 0, .06), 10.0, 7.4, .3, DUVAR(), .5, DOSEME())
    zem = .21
    k.blok(T(0, 3.1, zem + 1.6), 9.2, .5, 3.2, DUVAR(), .42)                             # arka duvar
    k.blok(T(-4.35, 1.2, zem + 1.6), .5, 3.4, 3.2, DUVAR(), .42)                         # sol duvar (yarım boy derin)
    k.blok(T(4.35, .6, zem + .55), .5, 4.6, 1.1, DUVAR(), .42); k.blok(T(4.35, .6, zem + 1.16), .64, 4.7, .12, DUVAR(), .6)
    for x in (-4.35, -1.5, 1.5, 4.35):                                                  # ön direkler ve payandalar
        k.blok(T(x, -3.0, zem + .15), .52, .52, .32, DUVAR(), .6); k.kutu(T(x, -3.0, zem + 1.75, 0, 90), 3.1, .27, .27, KIRIS(), .025)
        for y in (-1, 1):
            if abs(x + y * .5) < 4.4: k.kutu(T(x + y * .45, -3.0, zem + 2.85, 0, -y * 45), 1.25, .14, .16, KIRIS(), .015)
    k.kutu(T(4.35, 2.9, zem + 2.2, 0, 90), 2.2, .26, .26, KIRIS(), .02); k.kutu(T(4.35, -.9, zem + 2.2, 0, 90), 2.1, .24, .24, KIRIS(), .02)
    for y in (-3.0, 3.0): k.kutu(T(0, y, zem + 3.32), 9.9, .3, .3, KIRIS(), .025)
    for x in (-4.35, -1.5, 1.5, 4.35): k.kutu(T(x, 0, zem + 3.36, rz=90), 6.6, .22, .24, KIRIS(), .02)
    egim, saf = 36.0, 4.75; tz = zem + 3.45 + 3.0 * math.tan(D(egim))                   # beşik çatı: mahya X boyunca
    for y in (-1, 1):
        M = T(0, 0, tz, y * -egim) @ T(0, y * saf / 2, .02)
        k.blok(M @ T(0, 0, .07), 10.6, saf, .13, CATI(), .4); k.blok(M @ T(0, 0, -.04), 10.3, saf - .15, .07, KIRIS(), .5)
        for x in (-5.22, 5.22): k.kutu(M @ T(x, 0, -.02, rz=90), saf, .1, .3, KIRIS(), .015)
    k.kutu(T(0, 0, tz + .16), 10.7, .3, .16, CATI(), .03)
    for x in (-4.6, 4.6):                                                               # üçgen alınlıklar: dikey tahta
        for i in range(11):
            y = -2.75 + i * .55; b = (3.0 - abs(y)) * math.tan(D(egim)) + .1
            if b > .15: k.kutu(T(x, y, zem + 3.45 + b / 2, 0, 90), b, .53, .07, KIRIS(), .008)
    ox, oy = -1.9, 2.1                                                                  # ocak, davlumbaz, baca
    k.blok(T(ox, oy, zem + .45), 2.6, 1.6, .9, DUVAR(), .5); k.blok(T(ox, oy - .05, zem + .94), 2.75, 1.75, .12, DUVAR(), .6)
    k.kaya(T(ox, oy - .12, zem + 1.0), 1.9, 1.1, .42, 6, .22, KOR(), 3)
    for x in (-1.2, 1.2): k.blok(T(ox + x, oy + .25, zem + 1.5), .32, 1.1, 1.1, DUVAR(), .6)
    alt = [(-1.45, -.95), (1.45, -.95), (1.45, .7), (-1.45, .7)]; ust = [(-.55, -.15), (.55, -.15), (.55, .75), (-.55, .75)]
    for i in range(4):
        a, b, c, d = alt[i], alt[(i + 1) % 4], ust[(i + 1) % 4], ust[i]; g = math.hypot(b[0] - a[0], b[1] - a[1]) * .5
        k.yuz([k.bm.verts.new((ox + p[0], oy + p[1], zem + z)) for p, z in ((a, 2.0), (b, 2.0), (c, 3.4), (d, 3.4))], [(0, 0), (g, 0), (g * .75, .8), (g * .25, .8)], DUVAR())
    k.blok(T(ox, oy + .3, zem + 5.0), 1.1, .95, 3.9, DUVAR(), .5); k.blok(T(ox, oy + .3, zem + 6.95), 1.35, 1.2, .22, DUVAR(), .6); k.blok(T(ox, oy + .3, zem + 7.12), .7, .6, .16, YANIK(), .6)
    k.kutuk(T(.35, -1.35, zem + .32), .64, .4, 14, 1, KABUK2(), KESIT(), .05)           # örs kütüğü ve örs
    O = T(.35, -1.35, zem + .64, rz=-18)
    k.kutu(O @ T(0, 0, .06), .52, .34, .12, CELIK(), .03); k.kutu(O @ T(0, 0, .2), .3, .2, .2, CELIK(), .03); k.kutu(O @ T(.02, 0, .37), .66, .27, .17, CELIK(), .02)
    k.kutuk(O @ T(.52, 0, .38, 0, 90), .42, .12, 10, 1, CELIK(), CELIK(), 0, r2=.015); k.kutu(O @ T(-.4, 0, .4), .2, .2, .1, CELIK(), .015)
    k.kutu(O @ T(-.05, .02, .51, 0, 0, 35), .62, .045, .045, TAHTA(), .01); k.kutu(O @ T(.17, .17, .53, 0, 0, 125), .24, .1, .1, DEMIR(), .012)
    for x, y, r in ((3.45, -2.2, .4), (2.55, 2.35, .36)):                                # su fıçısı, kömür fıçısı
        for a, b, z in ((r * .86, r, .24), (r, r * .86, .72)): k.kutuk(T(x, y, zem + z), .48, a, 14, 1, TAHTA(), KESIT() if x < 3 else CELIK(), 0, r2=b)
        for z in (.14, .5, .82): k.cember(T(x, y, zem + z), r * (1.03 if z == .5 else .93) + .012, .06, .03, 14, DEMIR())
    k.kutu(T(1.5, 2.55, zem + .88), 2.0, .7, .09, TAHTA(), .012)                         # tezgâh ve arkadaki alet askısı
    for x in (.6, 2.4):
        for y in (2.3, 2.75): k.kutu(T(x, y, zem + .43, 0, 90), .84, .1, .1, TAHTA(), .01)
    k.kutu(T(1.6, 2.8, zem + 2.1), 2.6, .07, .14, KIRIS(), .01)
    for i in range(6):
        x = .5 + i * .44; b = (.75, .55, .85, .6, .8, .5)[i]; k.kutu(T(x, 2.74, zem + 2.05 - b / 2, 0, 90), b, .045, .04, DEMIR() if i % 2 else TAHTA(), .006)
        if i % 2 == 0: k.kutu(T(x, 2.7, zem + 2.0 - b), .26, .11, .12, DEMIR(), .012)
        else: k.kutu(T(x + .03, 2.72, zem + 2.0 - b, 0, 25), .2, .05, .04, DEMIR(), .006)
    for i in range(4):                                                                   # alçak duvara dayalı kılıçlar
        M = T(4.0 - i * .02, -.6 + i * .62, zem + .72, 0, 97); k.kutu(M, 1.0, .075, .02, CELIK(), .006); k.kutu(M @ T(-.5, 0, 0, rz=90), .3, .05, .05, DEMIR(), .008); k.kutu(M @ T(-.63, 0, 0), .24, .045, .045, TAHTA(), .008)
    k.kutu(T(1.5, -3.45, zem + 3.05, rz=90), .95, .1, .1, KIRIS(), .01)                  # asma tabela: örs
    for y in (-3.8, -3.3): k.kutu(T(1.5, y, zem + 2.86, 0, 90), .34, .03, .03, DEMIR(), .004)
    k.kutu(T(1.5, -3.55, zem + 2.4), .07, .95, .66, TAHTA(), .015)
    for x in (-.045, .045):
        N = T(1.5 + x, -3.55, zem + 2.4); k.kutu(N @ T(0, 0, -.17), .03, .36, .09, CELIK(), .004); k.kutu(N @ T(0, 0, -.05), .03, .18, .16, CELIK(), .004); k.kutu(N @ T(0, .04, .1), .03, .56, .14, CELIK(), .004)


ESYA = {f.__name__: f for f in (Kit_OdunYigini, Kit_Ates, Kit_BaltaliKutuk, Kit_Tekerlek, Kit_SandikEski, Kit_Sutun, Kit_DikiliTas, Kit_Saman, Kit_ElArabasi, Kit_MadenVagonu, Kit_Demirhane)}


# ---------------------------------------------------------------- pişirme ve yazma
def pisir(o, tur, veri, **a):
    img = bpy.data.images.new(tur, BOY, BOY, is_data=veri)
    for m in o.data.materials: n = m.node_tree.nodes.new('ShaderNodeTexImage'); n.image = img; n.name = 'hedef'; m.node_tree.nodes.active = n
    bpy.ops.object.bake(type=tur, margin=10, **a); px = np.array(img.pixels[:], np.float32).reshape(BOY, BOY, 4)[..., :3]
    for m in o.data.materials: m.node_tree.nodes.remove(m.node_tree.nodes.active)
    return px


def yaz(px, yol):
    img = bpy.data.images.new('cikti', BOY, BOY, is_data=True); img.pixels[:] = np.dstack([np.clip(px, 0, 1), np.ones((BOY, BOY), np.float32)]).ravel()
    if yol.endswith('_normal.jpg') and BOY > 1024: img.scale(1024, 1024)
    img.filepath_raw = yol; img.file_format = 'JPEG'; img.save(quality=90)


os.makedirs(OUT, exist_ok=True)
for ad in ISTEK or ESYA:
    bpy.ops.wm.read_factory_settings(use_empty=True); random.seed(ad); BOY = 2048 if ad == 'Kit_Demirhane' else 1024; k = Kur(); ESYA[ad](k)
    me = bpy.data.meshes.new(ad); o = bpy.data.objects.new(ad, me); bpy.context.collection.objects.link(o)
    for m in k.mat: me.materials.append(m)
    k.bm.normal_update(); k.bm.to_mesh(me); me.set_sharp_from_angle(angle=D(42))
    c = np.array([v.co for v in me.vertices]); lo, hi = c.min(0), c.max(0); s = 1 / (hi - lo).max(); taban = 0 if ad in ('Kit_Ates', 'Kit_DikiliTas', 'Kit_Sutun') else lo[2]
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
    me.uv_layers.new(name='atlas'); me.uv_layers.active = me.uv_layers['atlas']; me.uv_layers['atlas'].active_render = True
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.uv.smart_project(angle_limit=D(60), island_margin=.003); bpy.ops.object.mode_set(mode='OBJECT')
    bpy.ops.mesh.primitive_plane_add(size=20, location=(0, 0, taban)); zemin = bpy.context.object      # temas gölgesi için yer
    bpy.ops.object.select_all(action='DESELECT'); o.select_set(True); bpy.context.view_layer.objects.active = o
    sc = bpy.context.scene; sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.cycles.samples = 16
    if not sc.world: sc.world = bpy.data.worlds.new('w')
    sc.world.light_settings.distance = .5
    renk = pisir(o, 'DIFFUSE', False, pass_filter={'COLOR'}); normal = pisir(o, 'NORMAL', True); ao = pisir(o, 'AO', True)[..., :1]
    yaz(renk * (1 - AO_GUC + AO_GUC * ao), f'{OUT}/{ad}.jpg'); yaz(normal, f'{OUT}/{ad}_normal.jpg')
    orta = ((lo + hi) / 2) * [1, 1, 0] + [0, 0, taban]; P = (c - orta) * s; me.calc_loop_triangles(); uv = me.uv_layers['atlas'].data
    sat = [f'mtllib {ad}.mtl', f'o {ad}'] + [f'v {x:.5f} {z:.5f} {-y:.5f}' for x, y, z in P] + [f'vt {l.uv[0]:.5f} {l.uv[1]:.5f}' for l in uv]
    sat += [f'vn {n.x:.4f} {n.z:.4f} {-n.y:.4f}' for n in (l.vector for l in me.corner_normals)] + [f'usemtl {ad}', 's 1']
    for t in me.loop_triangles: sat.append('f ' + ' '.join(f'{me.loops[i].vertex_index + 1}/{i + 1}/{i + 1}' for i in t.loops))
    open(f'{OUT}/{ad}.obj', 'w').write('\n'.join(sat) + '\n'); open(f'{OUT}/{ad}.mtl', 'w').write(f'newmtl {ad}\nKd 1 1 1\nmap_Kd {ad}.jpg\n')
    print(f'YAZILDI {ad}: {len(me.loop_triangles)} üçgen, boyut {np.round(hi - lo, 2)}, ortalama renk {renk.mean((0, 1)).round(2)}', flush=True)
