# Orman tabanı süsleri (Doga/Bitki/Kit_Mantar*, Kit_Kutuk, Kit_KutukBos, Kit_TasYosun, Kit_Devrik): kredisiz. Kütük, kesik gövde ve taş
# Poly Haven taramalarından (CC0), yosun ambientCG'den (CC0), mantarlar burada matematikle kurulur. Hepsi yüksek üçgenli
# kopyadan pişirilir: ortak atlas Kit_Orman.jpg (renk + temas gölgesi) ve Kit_Orman_normal.jpg (kabartma), devrik ağaç ayrı.
#
#   python orman_uret.py <kaynak klasoru> <cikti klasoru> [atlas boyu, 2048]
#   (pip install bpy numpy pillow; Python 3.13; 4 çekirdekte birkaç dakika)
#   Kaynak klasöründe: tree_stump_01/, dead_tree_trunk/, dead_tree_trunk_02/, rock_moss_set_02/ (polyhaven.com, 1k gltf + textures/ + diff_2k.jpg)
#   ve Moss002/ (ambientcg.com, 1K-JPG).
import os, sys
import bpy
import numpy as np
from mathutils import Matrix, Vector
from PIL import Image

KAYNAK, OUT = sys.argv[1], sys.argv[2]
S = int(sys.argv[3]) if len(sys.argv) > 3 else 2048
rng = np.random.default_rng(5)
bpy.ops.wm.read_factory_settings(use_empty=True)
sahne = bpy.context.scene
sahne.render.engine = 'CYCLES'; sahne.cycles.samples = 24; sahne.cycles.device = 'CPU'
sahne.world = bpy.data.worlds.new('d')

def sec(*obs):
    bpy.ops.object.select_all(action='DESELECT')
    for o in obs: o.select_set(True)
    bpy.context.view_layer.objects.active = obs[-1]

def ucgen(o): return sum(len(p.vertices) - 2 for p in o.data.polygons)

def noktalar(o): return np.array([v.co for v in o.data.vertices])

def oturt(o, *es):
    """Birim boya indirir (en uzun kenar 1), ortalar, tabanı z=0'a koyar."""
    v = noktalar(o); lo, hi = v.min(0), v.max(0); m = (lo + hi) / 2; m[2] = lo[2]; s = 1 / (hi - lo).max()
    for x in (o, *es): x.data.transform(Matrix.Scale(s, 4) @ Matrix.Translation(-Vector(m)))

# --- kaynak modeller ---
def yukle(ad, parca, donusum):
    bpy.ops.import_scene.gltf(filepath=f'{KAYNAK}/{ad}/{ad}.gltf')
    o = bpy.data.objects[parca]
    for x in list(bpy.data.objects):
        if x.name.startswith(ad) and x is not o: bpy.data.objects.remove(x)
    o.data.transform(donusum @ o.matrix_world); o.matrix_world = Matrix()
    im = bpy.data.images.load(f'{KAYNAK}/{ad}/diff_2k.jpg')
    for n in o.data.materials[0].node_tree.nodes:
        if n.type == 'TEX_IMAGE' and '_diff_' in n.image.filepath: n.image = im
    return o

def yosunla(o, az, cok, olcek, koyu=.72):
    """Yukarı bakan yüzlere yosun: az/cok = eğim eşiği (z), sınırı gürültüyle dağılır."""
    t = o.data.materials[0].node_tree; N, L = t.nodes, t.links
    b = next(n for n in N if n.type == 'BSDF_PRINCIPLED'); eski = b.inputs['Base Color'].links[0].from_socket
    k = N.new('ShaderNodeTexCoord'); g = N.new('ShaderNodeNewGeometry'); ay = N.new('ShaderNodeSeparateXYZ'); L.new(g.outputs['Normal'], ay.inputs[0])
    gu = N.new('ShaderNodeTexNoise'); gu.inputs['Scale'].default_value = 7; gu.inputs['Detail'].default_value = 6; L.new(k.outputs['Object'], gu.inputs['Vector'])
    top = N.new('ShaderNodeMath'); top.operation = 'MULTIPLY_ADD'; top.inputs[1].default_value = 1.5; top.inputs[2].default_value = -.75; L.new(gu.outputs[0], top.inputs[0])
    ek = N.new('ShaderNodeMath'); L.new(ay.outputs[2], ek.inputs[0]); L.new(top.outputs[0], ek.inputs[1])
    ar = N.new('ShaderNodeMapRange'); ar.inputs[1].default_value = az; ar.inputs[2].default_value = cok; L.new(ek.outputs[0], ar.inputs[0])
    es = N.new('ShaderNodeMapping'); es.inputs['Scale'].default_value = (olcek,) * 3; L.new(k.outputs['Object'], es.inputs[0])
    d = N.new('ShaderNodeTexImage'); d.image = bpy.data.images.load(f'{KAYNAK}/Moss002/Moss002_1K-JPG_Color.jpg', check_existing=True); d.projection = 'BOX'; d.projection_blend = .3; L.new(es.outputs[0], d.inputs[0])
    hs = N.new('ShaderNodeHueSaturation'); hs.inputs['Saturation'].default_value = .72; hs.inputs['Value'].default_value = koyu; L.new(d.outputs[0], hs.inputs['Color'])
    ka = N.new('ShaderNodeMixRGB'); L.new(ar.outputs[0], ka.inputs[0]); L.new(eski, ka.inputs[1]); L.new(hs.outputs[0], ka.inputs[2]); L.new(ka.outputs[0], b.inputs['Base Color'])

def sadelestir(yuk, hedef, alt=None):
    """Yüksek kopyadan oyun modeli; alt: bu yüksekliğin altındaki yüzler atılır (toprağın içinde kalır)."""
    d = yuk.copy(); d.data = yuk.data.copy(); bpy.context.collection.objects.link(d); d.data.materials.clear(); sec(d)
    bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.remove_doubles(threshold=1e-4)
    if alt is not None: bpy.ops.mesh.bisect(plane_co=(0, 0, alt), plane_no=(0, 0, 1), clear_inner=True)
    bpy.ops.mesh.separate(type='LOOSE'); bpy.ops.object.mode_set(mode='OBJECT')
    parca = sorted(bpy.context.selected_objects, key=ucgen); d = parca.pop()          # kopuk kırıntılar atılır
    for x in parca: bpy.data.objects.remove(x)
    sec(d); m = d.modifiers.new('d', 'DECIMATE'); m.ratio = min(1, hedef / ucgen(d)); bpy.ops.object.modifier_apply(modifier='d')
    return d

# --- mantar: dönel yüzey; yüksek ve oyun kopyası aynı formülden ---
def mantar(P, seg, sik, uc_renk):
    """P: konum, boy, şapka yarıçapı, basıklık, eğim, tohum. sik: şapka/lamel/sap halka sayıları."""
    x, y, boy, R, kub, egim, yon, toh = P
    r = np.random.default_rng(toh); faz = r.uniform(0, 6.28, 6); a = np.linspace(0, 2 * np.pi, seg + 1)
    n1, n2, n3 = sik; Hs = R * kub; halka = []          # (yarıçap, yükseklik, bölge, konum 0-1)
    for t in np.linspace(0, 1, n1): halka.append((R * np.sin(t * np.pi / 2) ** .9 if t else 0, boy - Hs + Hs * np.cos(t * np.pi / 2) ** .8 if t < 1 else boy - Hs, 0, t))
    halka.append((R * .97, boy - Hs - R * .05, 1, 0))
    for t in np.linspace(0, 1, n2)[1:]: halka.append((R * (.97 - .80 * t), boy - Hs - R * .05 + R * .16 * t, 1, t))
    sap = R * .17 + boy * .018; ust = halka[-1][1]
    for t in np.linspace(0, 1, n3): halka.append((sap * (1 + .55 * t ** 3 - .1 * np.sin(t * 3)), ust * (1 - t) - .02 * t, 2, t))
    v, c = [], []
    for q, h, b, t in halka:
        dal = 1 + (.05 * np.sin(3 * a + faz[0]) + .035 * np.sin(5 * a + faz[1])) * (q / R if b < 2 else 0)
        z = h + (R * .05 * np.sin(2 * a + faz[2]) * (q / R) ** 2 if b < 2 else 0)
        qq = q * dal
        if b == 1 and seg > 60: z = z + R * .012 * np.sin(a * 46)
        rk = uc_renk(b, t, a, r, faz)
        if b == 0 and seg > 60 and rk[1] is not None: z = z + rk[1] * R * .05; qq = qq + rk[1] * R * .03
        e = np.clip(h / boy, 0, 1) ** 2 * egim * boy          # sap yukarıda yana yatar
        v.append(np.column_stack([x + qq * np.cos(a) + e * np.cos(yon), y + qq * np.sin(a) + e * np.sin(yon), np.broadcast_to(z, a.shape)])); c.append(rk[0])
    v, c = np.concatenate(v), np.concatenate(c); k = seg + 1
    f = [(i * k + j, i * k + j + 1, (i + 1) * k + j + 1, (i + 1) * k + j) for i in range(len(halka) - 1) for j in range(seg)]
    return v, [tuple(reversed(q)) for q in f], c

def gurultu(a, t, faz, f): return np.sin(a * f + faz[3] + 5 * t) * .5 + np.sin(a * (f * 2 + 1) + faz[4] - 9 * t) * .3 + np.sin(a * (f * 4 + 3) + faz[5] + 17 * t) * .2

KOYU = .5            # oyunun güneşi güçlü: gerçek renkler soluk pembe görünüyordu
BENEK = {}
def renk(tur):
    ana = dict(kirmizi=((.42, .035, .018), (.62, .13, .035)), mor=((.15, .085, .165), (.31, .21, .28)), turuncu=((.36, .13, .03), (.60, .30, .09)))[tur]
    lam = dict(kirmizi=(.72, .66, .52), mor=(.33, .20, .27), turuncu=(.55, .37, .17))[tur]; sapr = dict(kirmizi=(.70, .65, .54), mor=(.44, .34, .42), turuncu=(.58, .44, .27))[tur]
    def f(b, t, a, r, faz):
        g = gurultu(a, t, faz, 7)[:, None]
        if b == 0:
            c = np.array(ana[0]) * (1 - t ** 2.2) + np.array(ana[1]) * t ** 2.2
            c = c * (1 + .22 * g * (.3 + t)) * (1 - .25 * np.clip(np.sin(a * 60 + faz[1]) * (t - .72) * 4, 0, 1))[:, None]
            if tur != 'kirmizi': return c, None
            b_ = BENEK.setdefault(tuple(faz), [(rr, rng.uniform(0, 6.28), rng.uniform(.035, .085)) for rr in np.linspace(.08, .97, 30) for _ in range(1 + int(rr * 3))])
            w = np.zeros_like(a)
            for rr, aa, bo in b_:
                q = np.hypot(t * np.cos(a) - rr * np.cos(aa), t * np.sin(a) - rr * np.sin(aa)); w = np.maximum(w, np.clip((bo - q) / .018, 0, 1))
            return c * (1 - w[:, None]) + np.array((.78, .72, .58)) * w[:, None] * (1 + .1 * g), w
        if b == 1: return np.array(lam) * (.62 + .38 * (np.sin(a * 46) * .5 + .5)[:, None]) * (1 - .35 * t), None
        c = np.array(sapr) * (1 + .16 * np.sin(a * 21 + faz[2] + 3 * np.sin(t * 6))[:, None] + .08 * g)
        return c * (1 - .55 * np.clip(t - .55, 0, 1) / .45), None
    return f

def obek(tur, liste, boylar):
    ciftler = []
    for yuksek in (True, False):
        V, F, C = [], [], []
        for i, P in enumerate(liste):
            buyuk = P[3] > .13
            v, f, c = mantar(P, 180 if yuksek else (14 if buyuk else 9), (90, 24, 30) if yuksek else ((6, 2, 4) if buyuk else (4, 2, 3)), renk(tur))
            F += [tuple(k + len(V) for k in q) for q in f]; V += v.tolist(); C += c.tolist()
        me = bpy.data.meshes.new(tur); me.from_pydata(V, [], F); o = bpy.data.objects.new(tur + str(yuksek), me); bpy.context.collection.objects.link(o)
        if yuksek:
            k = me.color_attributes.new('renk', 'FLOAT_COLOR', 'POINT'); k.data.foreach_set('color', np.column_stack([np.clip(np.array(C) * KOYU, 0, 1), np.ones(len(C))]).ravel())
            m = bpy.data.materials.new(tur); m.use_nodes = True; n = m.node_tree.nodes.new('ShaderNodeVertexColor'); n.layer_name = 'renk'
            m.node_tree.links.new(n.outputs[0], next(x for x in m.node_tree.nodes if x.type == 'BSDF_PRINCIPLED').inputs['Base Color']); me.materials.append(m)
        sec(o); bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT'); bpy.ops.mesh.remove_doubles(threshold=1e-5); bpy.ops.mesh.normals_make_consistent(inside=False); bpy.ops.object.mode_set(mode='OBJECT')
        ciftler.append(o)
    return ciftler

# x, y, boy, şapka yarıçapı, basıklık, eğim, yön, tohum
kirmizi = obek('kirmizi', [(0, 0, .52, .24, .55, .12, .4, 1), (.33, .10, .33, .15, .72, .2, .2, 2), (-.27, .20, .25, .115, .9, .15, 2.4, 3), (-.20, -.24, .38, .17, .6, .22, 4.1, 4), (.17, -.30, .17, .085, 1.05, .1, 5, 5)], 0)
mor = obek('mor', [(0, .03, .50, .20, .62, .14, 1.2, 11), (.24, -.05, .40, .165, .55, .25, 6, 12), (-.23, -.04, .43, .17, .5, .22, 3.3, 13), (.05, -.27, .28, .125, .75, .25, 4.7, 14), (-.14, .26, .30, .12, .7, .2, 2.1, 15), (.24, .24, .20, .09, .95, .2, .8, 16)], 0)
turuncu = obek('turuncu', [(0, 0, .46, .15, .42, .16, .2, 21), (.17, .08, .38, .135, .45, .3, .4, 22), (-.15, .10, .41, .14, .4, .3, 2.6, 23), (.05, -.17, .33, .13, .45, .35, 5, 24), (-.17, -.13, .28, .115, .5, .35, 3.9, 25), (.25, -.13, .22, .09, .6, .3, 5.8, 26), (-.02, .25, .24, .10, .55, .3, 1.6, 27)], 0)

kesik = yukle('tree_stump_01', 'tree_stump_01', Matrix.Diagonal((1, 1, 2.5, 1)))
govde = yukle('dead_tree_trunk', 'dead_tree_trunk', Matrix.Diagonal((1, 2.6, 2.6, 1)))
tas = yukle('rock_moss_set_02', 'rock_moss_set_02_rock11', Matrix())
for o in (kesik, govde, tas): oturt(o)
yosunla(kesik, .85, 1.25, 1.6); yosunla(govde, .55, 1.0, 2.2); yosunla(tas, .25, .75, 1.4)

# ad: (yüksek, oyun modeli, atlas karesi (x, y, kenar), köşeler sert mi)
q = .5
ORMAN = {
    'Kit_KutukBos': (kesik, sadelestir(kesik, 1700, .38), (0, 0, q)),
    'Kit_Kutuk': (govde, sadelestir(govde, 900), (q, 0, q)),
    'Kit_TasYosun': (tas, sadelestir(tas, 700), (0, q, q)),
    'Kit_MantarKirmizi': (*kirmizi, (q, q, q / 2)), 'Kit_MantarMor': (*mor, (q + q / 2, q, q / 2)), 'Kit_MantarTuruncu': (*turuncu, (q, q + q / 2, q / 2)),
}
devrik = yukle('dead_tree_trunk_02', 'dead_tree_trunk_02', Matrix.Diagonal((1, 1.4, 1.4, 1)))
# yere otursun: uzun ekseninde, ağırlık merkezi tabana en yakın olacak kadar döner (yoksa bir dalın üstünde havada durur)
yk = noktalar(devrik)[::20]
aci = min(np.deg2rad(np.arange(0, 360, 5)), key=lambda a: (lambda z: z.mean() - z.min())(yk[:, 1] * np.sin(a) + yk[:, 2] * np.cos(a)))
devrik.data.transform(Matrix.Rotation(aci, 4, 'X'))
oturt(devrik); yosunla(devrik, .7, 1.1, 2.0)

def pisir(atlas, S, MODEL):
  resim = {k: bpy.data.images.new(atlas + k, S, S) for k in ('renk', 'golge', 'normal')}
  resim['normal'].colorspace_settings.name = 'Non-Color'; resim['golge'].colorspace_settings.name = 'Non-Color'
  mat = bpy.data.materials.new('atlas'); mat.use_nodes = True; dugum = mat.node_tree.nodes.new('ShaderNodeTexImage'); mat.node_tree.nodes.active = dugum
  for ad, (yuk, oyun, (ax, ay, ak)) in MODEL.items():
      oyun.data.materials.clear(); oyun.data.materials.append(mat); sec(oyun)
      for k in list(oyun.data.uv_layers): oyun.data.uv_layers.remove(k)
      oyun.data.uv_layers.new(name='uv')
      bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
      bpy.ops.uv.smart_project(angle_limit=1.15, island_margin=.012 if ak < .5 else .005); bpy.ops.object.mode_set(mode='OBJECT')
      for l in oyun.data.uv_layers.active.data: l.uv = (ax + (.006 + l.uv[0] * .988) * ak, 1 - ay - ak + (.006 + l.uv[1] * .988) * ak)
      bpy.ops.object.shade_smooth()
      for o in bpy.data.objects: o.hide_render = o not in (yuk, oyun)
      sec(yuk, oyun); b = sahne.render.bake
      b.use_selected_to_active = True; b.cage_extrusion = .03; b.max_ray_distance = .08; b.margin = 8; b.use_clear = False
      for tur, kanal in (('DIFFUSE', 'renk'), ('NORMAL', 'normal')):
          dugum.image = resim[kanal]; b.use_pass_direct = b.use_pass_indirect = False; b.use_pass_color = True
          bpy.ops.object.bake(type=tur)
      # temas gölgesi yüksek kopyada (oyun kopyası gizli), yoksa ikisi birbirini gölgeler
      dugum.image = resim['golge']; oyun.hide_render = False
      bpy.ops.object.bake(type='AO')
      print(ad, ucgen(oyun), 'üçgen')

  oku = lambda k: np.array(resim[k].pixels[:], np.float32).reshape(S, S, 4)[::-1, :, :3]
  renkli, golge = oku('renk'), oku('golge')
  renkli = np.clip(renkli * (.35 + .65 * np.clip(golge * 1.15, 0, 1)), 0, 1)
  bos = renkli.max(-1) < .004; renkli[bos] = renkli[~bos].mean(0)
  Image.fromarray((renkli * 255).astype(np.uint8)).save(f'{OUT}/{atlas}.jpg', quality=90)
  n = oku('normal'); n[n.max(-1) < .02] = (.5, .5, 1)
  Image.fromarray((np.clip(n, 0, 1) * 255).astype(np.uint8)).save(f'{OUT}/{atlas}_normal.jpg', quality=90)
  open(f'{OUT}/{atlas}.mtl', 'w').write(f'newmtl {atlas}\nKd 1 1 1\nmap_Kd {atlas}.jpg\n')

  for ad, (_, o, _) in MODEL.items():
      oturt(o); d = o.data
      if ad == 'Kit_Devrik': d.transform(Matrix.Translation((0, 0, -.045)))     # biraz toprağa gömülü
      d.calc_loop_triangles(); v = noktalar(o); uv = np.array([l.uv for l in d.uv_layers.active.data])
      nor = np.array([k.vector for k in d.vertex_normals])
      with open(f'{OUT}/{ad}.obj', 'w') as f:
          f.write(f'mtllib {atlas}.mtl\no {ad}\n')
          for p in v: f.write(f'v {p[0]:.5f} {p[2]:.5f} {-p[1]:.5f}\n')
          for u in uv: f.write(f'vt {u[0]:.5f} {u[1]:.5f}\n')
          for p in nor: f.write(f'vn {p[0]:.3f} {p[2]:.3f} {-p[1]:.3f}\n')
          f.write(f'usemtl {atlas}\n')
          for t in d.loop_triangles: f.write('f ' + ' '.join(f'{i + 1}/{l + 1}/{i + 1}' for i, l in zip(t.vertices, t.loops)) + '\n')
      print(ad, 'boy', np.ptp(v, axis=0).round(2))

pisir('Kit_Orman', S, ORMAN)
pisir('Kit_Devrik', S // 2, {'Kit_Devrik': (devrik, sadelestir(devrik, 2200), (0, 0, 1))})
