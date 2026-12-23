# Klan Kale Savaşı'nın kalesi (Harita/savas_kalesi.glb), kapı kanatları (Harita/savas_kapisi.glb) ve sunucunun yürünmez
# kutuları (server/data/savas_kalesi.json). Kredisiz: Poly Haven taramaları (CC0): modular_fort_01, large_castle_door,
# gothic_statue, quatrefoil_jacquard_fabric (dokuma), dark_wood; ambientCG Metal048A (altın). Taht ve basamakları burada
# modellenir, halının deseni burada çizilir.
#
#   python -I kale_savas.py <poly haven klasörü> <client-godot/Harita> <server/data/savas_kalesi.json> [önizleme.jpg]
#   (pip install bpy pillow; klasörde <ad>/<ad>.gltf, 2k dokular; taht/ altında 1k: quatrefoil_jacquard_fabric_diff.jpg
#    ve _nor_gl.jpg, dark_wood_diff.jpg ve _nor_gl.jpg, m/Metal048A_1K-JPG_Color.jpg ve _NormalGL.jpg)
#
# Yerleşim (kalenin ortası 0,0; oyun ekseni x doğu, z güney; açı x'ten z'ye): altıgen, köşeleri 60 m'de. Kapılar 90, 210
# ve 330 derecede, dışarıdaki savaş kuleleri 30, 150 ve 270 derecede 200 m'de, taht ortada, iç avlu 270 derecede.
# Duvarların yeri değişirse etkinlikler.yaml → kale bölümündeki ölçüler de değişmeli.
import json, math, sys
import bpy, bmesh
from mathutils import Matrix, Vector

KAYNAK, HARITA, KUTU = sys.argv[1:4]
ONIZLEME = sys.argv[4] if len(sys.argv) > 4 else None
KOSE, APOTEM = 60.0, 60.0 * math.sqrt(3) / 2
KULE_R = 200.0
KAPILAR, KULELER = (90, 210, 330), (30, 150, 270)
DUVAR_Z, KAPI_X, KAPI_Z = 1.25, 1.7, 1.3        # duvarın yükseklik, kapı parçasının en ve yükseklik çarpanı
HUCRE = 2.0

bpy.ops.wm.read_factory_settings(use_empty=True)
kol = bpy.context.scene.collection


def yukle(ad):
    once = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=f'{KAYNAK}/{ad}/{ad}.gltf')
    return {o.name: o for o in bpy.data.objects if o not in once and o.type == 'MESH'}


KIT = {k.replace('modular_fort_01_', ''): o for k, o in yukle('modular_fort_01').items()}
KAPI = {k.replace('large_castle_door_', ''): o for k, o in yukle('large_castle_door').items()}
HEYKEL = next(iter(yukle('gothic_statue').values()))
kaynaklar = list(bpy.data.objects)

ayak = []            # yürünmez alanlar: ('daire', x, y, r) ya da ('kutu', merkez x, y, eksen açısı, yarı en, yarı boy); Blender ekseni


def yon(derece): return math.radians(-derece)                     # oyun açısı -> Blender açısı (y = -z)


def parca(o, M, liste):
    y = o.copy(); y.data = o.data.copy(); y.data.transform(M)
    y.matrix_world = Matrix.Identity(4); kol.objects.link(y); liste.append(y)
    return y


def birlestir(ad, liste):
    bpy.ops.object.select_all(action='DESELECT')
    for o in liste: o.select_set(True)
    bpy.context.view_layer.objects.active = liste[0]
    if len(liste) > 1: bpy.ops.object.join()
    o = bpy.context.view_layer.objects.active; o.name = o.data.name = ad
    return o


def kopya(o, ad, M):
    y = bpy.data.objects.new(ad, o.data); y.matrix_world = M; kol.objects.link(y); return y


# Duvar parçaları kendi ekseninde: x 0 dış yüz (içe doğru artar), y 0'dan eksiye. Kenar ekseni: X = teğet, Y = dışarı.
def duvar(ad, t, en=1.0, zc=DUVAR_Z, d=0.0, derin=1.0, z0=0.0):
    """t: parçanın teğet üzerindeki başlangıcı; d: dış yüzün apothemden uzaklığı."""
    boy = -min(v.co.y for v in KIT[ad].data.vertices)
    return KIT[ad], Matrix.Translation((t + boy * en, d, z0)) @ Matrix.Rotation(-math.pi / 2, 4, 'Z') @ Matrix.Diagonal((derin, en, zc, 1))


def koy(liste, tanim):
    parca(*tanim, liste)


def kenar_ayak(derece, t0, t1, d0, d1):
    a = yon(derece); n = Vector((math.cos(a), math.sin(a))); s = Vector((math.sin(a), -math.cos(a)))
    m = n * (APOTEM + (d0 + d1) / 2) + s * ((t0 + t1) / 2)
    ayak.append(('kutu', m.x, m.y, math.atan2(s.y, s.x), (t1 - t0) / 2, (d1 - d0) / 2))


def kenar_M(derece):                       # kenar ekseninden dünyaya: Y dışarı baksın
    return Matrix.Rotation(yon(derece) - math.pi / 2, 4, 'Z') @ Matrix.Translation((0, APOTEM, 0))


DIS, IC = 2.1, -2.1                        # duvar kalınlığı 4,2 m, ortası altıgenin kenarında
BOY = 14.56

# 1) Düz kenar: üç sur parçası. İçerideki merdiven iç avlunun olmadığı iki kenarda.
l = []
for i, ad in enumerate(('wall_thick_straight_01', 'wall_thick_straight_02', 'wall_thick_straight_01')):
    koy(l, duvar(ad, -1.5 * BOY + i * BOY, d=DIS))
duz = birlestir('SurDuz', l)
l = []
koy(l, duvar('wall_stairs_straight_01', -21.0, zc=DUVAR_Z * 0.93, d=IC + 0.3))
merdiven = birlestir('Merdiven', l)

# 2) Kapılı kenar: iki sur, ortada kapı parçası ve iki yanında küçük kule.
l = []
KAPI_EN = 7.41 * KAPI_X
for t in (-1.5 * BOY - 0.2, 1.5 * BOY + 0.2 - BOY): koy(l, duvar('wall_thick_straight_01', t, d=DIS))
koy(l, duvar('wall_thin_gate_01', -KAPI_EN / 2, en=KAPI_X, zc=KAPI_Z, derin=KAPI_X, d=DIS + 0.1, z0=-0.31 * KAPI_Z))
YAN = 0.56
for s in (-1, 1):
    parca(KIT['tower_round'], Matrix.Translation((s * 8.1, 0.6, 0)) @ Matrix.Rotation(s, 4, 'Z') @ Matrix.Diagonal((YAN, YAN, 1.02, 1)), l)
kapili = birlestir('SurKapi', l)

for k in KULELER:
    kopya(duz, f'SurDuz_{k}', kenar_M(k)); kenar_ayak(k, -22, 22, IC, DIS)
    if k != 270: kopya(merdiven, f'Merdiven_{k}', kenar_M(k)); kenar_ayak(k, -21.0, -21.0 + 14.8, IC - 3.0, IC)
for k in KAPILAR:
    kopya(kapili, f'SurKapi_{k}', kenar_M(k))
    # Kapı açıklığı 5,95 m: iki yanı duvar.
    kenar_ayak(k, -22, -3.0, IC, DIS); kenar_ayak(k, 3.0, 22, IC, DIS)
    a = yon(k); n = Vector((math.cos(a), math.sin(a))); s = Vector((math.sin(a), -math.cos(a)))
    for i in (-1, 1):
        m = n * (APOTEM + 0.6) + s * (i * 8.1); ayak.append(('daire', m.x, m.y, 7.92 * YAN))
bpy.data.objects.remove(duz); bpy.data.objects.remove(merdiven); bpy.data.objects.remove(kapili)

# 3) Köşe kuleleri.
kose = birlestir('Kose', [parca(KIT['tower_round'], Matrix.Diagonal((1.06, 1.06, 1.2, 1)), [])])
for i in range(6):
    a = math.radians(60 * i)
    x, y = KOSE * math.cos(a), KOSE * math.sin(a)
    kopya(kose, f'Kose_{i}', Matrix.Translation((x, y, 0)) @ Matrix.Rotation(1.3 * i, 4, 'Z')); ayak.append(('daire', x, y, 8.4))
bpy.data.objects.remove(kose)

# 4) Baş kule: iki kat; iç avlunun arkasında, surun üstüne taşar.
l = []
parca(KIT['tower_round'], Matrix.Diagonal((1.3, 1.3, 1.45, 1)), l)
parca(KIT['tower_round'], Matrix.Translation((0, 0, 15.6)) @ Matrix.Rotation(0.6, 4, 'Z') @ Matrix.Diagonal((0.86, 0.86, 1.0, 1)), l)
bas = birlestir('BasKule', l)
BAS_Y = APOTEM + 6.5
bas.matrix_world = Matrix.Translation((0, BAS_Y, 0)); ayak.append(('daire', 0, BAS_Y, 10.2))

# 5) İç avlu: sahip klanın dirildiği üstü açık oda; ağzı kemerli kapı, tahta bakar.
AVLU_ON, AVLU_EN = 31.0, 11.4
l = []
zc = 0.92
koy(l, duvar('wall_thin_gate_01', -KAPI_EN / 2, en=KAPI_X, zc=KAPI_Z * 0.86, derin=1.35, d=-AVLU_ON, z0=-0.31 * KAPI_Z * 0.86))
for o in l: o.data.transform(Matrix.Rotation(math.pi, 4, 'Z'))      # dış yüzü tahta baksın
for s in (-1, 1):
    # Yan duvarlar: ön köşeden sura kadar 1,3 parça.
    M = Matrix.Translation((s * (AVLU_EN + 2.55), AVLU_ON + (19.2 if s < 0 else 0), 0)) @ Matrix.Rotation(math.pi if s > 0 else 0, 4, 'Z')
    parca(KIT['wall_thin_straight_02'], M @ Matrix.Diagonal((1, 19.2 / 14.82, zc, 1)), l)
    parca(KIT['wall_thin_straight_04'], Matrix.Translation(((-13.9 if s < 0 else 5.6), AVLU_ON, 0)) @ Matrix.Rotation(math.pi / 2, 4, 'Z')
          @ Matrix.Diagonal((1, 8.3 / 7.41, zc, 1)), l)
    parca(KIT['tower_round'], Matrix.Translation((s * (AVLU_EN + 1.0), AVLU_ON + 1.2, 0)) @ Matrix.Diagonal((0.36, 0.36, 0.78, 1)), l)
    ayak.append(('kutu', s * (AVLU_EN + 1.27), AVLU_ON + 9.6, 0, 1.27, 9.6))
    ayak.append(('kutu', s * 8.2, AVLU_ON + 1.3, 0, 5.2, 1.3))
    ayak.append(('daire', s * (AVLU_EN + 1.0), AVLU_ON + 1.2, 2.9))
avlu = birlestir('IcAvlu', l)

# 6) Taht: üç basamaklı yuvarlak kaide, taş arkalık, iki yanda heykel, ortada taht.
TRIM = next(m for m in bpy.data.materials if m.name.startswith('modular_fort_01_trim'))


def dokular():
    """Tahtın dokuları: koyu kızıl zeminde altın işlemeli halı (kenarda bordür), koyu ceviz, eskimiş altın."""
    import tempfile
    from PIL import Image, ImageChops, ImageDraw, ImageFilter
    d, N, K = tempfile.mkdtemp(), 512, 4
    ac = lambda ad: Image.open(f'{KAYNAK}/taht/{ad}').convert('RGB').resize((N, N), Image.LANCZOS)
    ton = lambda im, r: ImageChops.multiply(im, Image.new('RGB', (N, N), r))
    ince = Image.open(f'{KAYNAK}/taht/quatrefoil_jacquard_fabric_diff.jpg').convert('L').resize((N, N), Image.LANCZOS)
    ort = sum(ince.getdata()) / (N * N)
    ince = ince.point(lambda v: max(0, min(255, int(200 + (v - ort) * 9))))          # dokumanın iplikleri
    m = Image.new('L', (N * K, N * K), 0); c = ImageDraw.Draw(m); B = N * K
    for x0, x1 in ((0.035, 0.05), (0.13, 0.142)):
        for a0, a1 in ((x0, x1), (1 - x1, 1 - x0)): c.rectangle((a0 * B, 0, a1 * B, B), fill=255)
    def baklava(x, y, r, dolu=255): c.polygon([(x, y - r), (x + r, y), (x, y + r), (x - r, y)], fill=dolu)
    for i in range(12):                                                              # bordürde baklava dizisi
        for x in (0.09, 0.91): baklava(x * B, (i + 0.5) / 12 * B, 0.022 * B)
    def cicek(x, y, r):
        for k in range(8):
            a = k * math.pi / 4; q = r * (1.0 if k % 2 == 0 else 0.7); w = r * 0.24
            ux, uy = math.cos(a), math.sin(a)
            c.polygon([(x, y), (x + ux * q * 0.55 - uy * w, y + uy * q * 0.55 + ux * w), (x + ux * q, y + uy * q), (x + ux * q * 0.55 + uy * w, y + uy * q * 0.55 - ux * w)], fill=255)
        c.ellipse((x - r * 0.24, y - r * 0.24, x + r * 0.24, y + r * 0.24), fill=0); c.ellipse((x - r * 0.15, y - r * 0.15, x + r * 0.15, y + r * 0.15), fill=255)
    for y in (0.25, 0.75):                                                           # kafes içinde çiçekler
        cicek(0.5 * B, y * B, 0.115 * B)
    for y in (0, 0.5, 1):
        for x in (0.28, 0.72): cicek(x * B, y * B, 0.062 * B)
    for y in (0, 0.5):
        for s0 in (-1, 1):
            c.line([((0.5 + s0 * 0.33) * B, (y + 0.0) * B), (0.5 * B, (y + 0.02) * B)], fill=0, width=1)
            c.line([(0.5 * B, (y + 0.03) * B), ((0.5 + s0 * 0.31) * B, (y + 0.25) * B), (0.5 * B, (y + 0.47) * B)], fill=190, width=int(0.007 * B))
    m = m.resize((N, N), Image.LANCZOS)
    zemin = ton(Image.merge('RGB', [ince] * 3), (92, 10, 16))
    kenar = ton(Image.merge('RGB', [ince] * 3), (52, 8, 16))
    bant = Image.new('L', (N, N), 0); bc = ImageDraw.Draw(bant)
    for a0, a1 in ((0.05, 0.13), (0.87, 0.95)): bc.rectangle((a0 * N, 0, a1 * N, N), fill=255)
    zemin.paste(kenar, mask=bant)
    zemin.paste(ton(Image.merge('RGB', [ince] * 3), (176, 118, 44)), mask=m)
    zemin.save(f'{d}/taht_hali_diff.png'); ac('quatrefoil_jacquard_fabric_nor_gl.jpg').save(f'{d}/taht_hali_nor.png')
    ton(ac('dark_wood_diff.jpg'), (165, 140, 120)).save(f'{d}/taht_ahsap_diff.png'); ac('dark_wood_nor_gl.jpg').save(f'{d}/taht_ahsap_nor.png')
    ton(ac('m/Metal048A_1K-JPG_Color.jpg'), (150, 112, 66)).save(f'{d}/taht_altin_diff.png'); ac('m/Metal048A_1K-JPG_NormalGL.jpg').save(f'{d}/taht_altin_nor.png')
    return d


def malzeme(klasor, ad, metal, puruz):
    m = bpy.data.materials.new(ad); m.use_nodes = True; t = m.node_tree; b = t.nodes['Principled BSDF']
    b.inputs['Metallic'].default_value = metal; b.inputs['Roughness'].default_value = puruz
    r = t.nodes.new('ShaderNodeTexImage'); r.image = bpy.data.images.load(f'{klasor}/{ad}_diff.png'); t.links.new(r.outputs[0], b.inputs['Base Color'])
    n = t.nodes.new('ShaderNodeTexImage'); n.image = bpy.data.images.load(f'{klasor}/{ad}_nor.png'); n.image.colorspace_settings.name = 'Non-Color'
    nm = t.nodes.new('ShaderNodeNormalMap'); t.links.new(n.outputs[0], nm.inputs['Color']); t.links.new(nm.outputs[0], b.inputs['Normal'])
    return m


DOKU = dokular()
ALTIN, KADIFE, AHSAP = malzeme(DOKU, 'taht_altin', 0.85, 0.42), malzeme(DOKU, 'taht_hali', 0, 0.9), malzeme(DOKU, 'taht_ahsap', 0, 0.5)


def kutu_uv(o, fn):
    """Yüzün yönüne göre düz izdüşüm: fn(x, y, z, normal) → (u, v)."""
    uv = o.data.uv_layers.new(name='UVMap')
    for p in o.data.polygons:
        for li in p.loop_indices: uv.data[li].uv = fn(*o.data.vertices[o.data.loops[li].vertex_index].co, p.normal)


def olcekli(olcek):
    def fn(x, y, z, n):
        if abs(n.z) > 0.6: return x / olcek, y / olcek
        return ((z / olcek, x / olcek) if abs(n.y) > abs(n.x) else (z / olcek, y / olcek))
    return fn


def orgu(ad, kur, mat, pah=0.0, puruzsuz=False):
    bm = bmesh.new(); kur(bm)
    if pah: bmesh.ops.bevel(bm, geom=[e for e in bm.edges if e.calc_face_angle(0) > 0.5], offset=pah, segments=2, affect='EDGES', profile=0.6)
    me = bpy.data.meshes.new(ad); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(ad, me); kol.objects.link(o); me.materials.append(mat)
    for p in me.polygons: p.use_smooth = puruzsuz
    return o


def kutu(bm, x0, x1, y0, y1, z0, z1):
    r = bmesh.ops.create_cube(bm, size=1)
    bmesh.ops.transform(bm, matrix=Matrix.Translation(((x0 + x1) / 2, (y0 + y1) / 2, (z0 + z1) / 2)) @ Matrix.Diagonal((x1 - x0, y1 - y0, z1 - z0, 1)), verts=r['verts'])


# Taş dokusunun bantları (yukarıdan aşağı, 0..1): üstte silmeler, ortada blok sıraları, altta düz taş.
def tas_uv(o, sira=(0.375, 0.5), duz_bant=(0.775, 0.99), olcek=4.0, bant=0):
    uv = o.data.uv_layers.new(name='UVMap')
    zs = [v.co.z for v in o.data.vertices]
    for p in o.data.polygons:
        ust = abs(p.normal.z) > 0.5
        for li in p.loop_indices:
            c = o.data.vertices[o.data.loops[li].vertex_index].co
            if ust:
                h = (duz_bant[1] - duz_bant[0]) * olcek      # düz bant bu kadar metre
                q = (c.y / h) % 2; q = q if q <= 1 else 2 - q
                uv.data[li].uv = (c.x / olcek, 1 - (duz_bant[0] + q * (duz_bant[1] - duz_bant[0])))
            else:
                u = (math.atan2(c.y, c.x) * 5 if o.get('yuvarlak') else (c.x if abs(p.normal.y) > abs(p.normal.x) else c.y)) / olcek
                pz = [o.data.vertices[i].co.z for i in p.vertices]
                q = (c.z - min(zs)) / max(max(zs) - min(zs), 0.01) if not bant else (c.z - math.floor((min(pz) + 0.01) / bant) * bant) / bant
                uv.data[li].uv = (u, 1 - (sira[1] + (sira[0] - sira[1]) * q))
    # Dikişte ters dönen dilim
    if o.get('yuvarlak'):
        for p in o.data.polygons:
            us = [uv.data[i].uv.x for i in p.loop_indices]
            if max(us) - min(us) > 3:
                for i in p.loop_indices:
                    if uv.data[i].uv.x < 0: uv.data[i].uv.x += 2 * math.pi * 5 / olcek


l = []
for r, z0, z1 in ((5.6, -0.3, 0.32), (4.7, 0.3, 0.64), (3.8, 0.62, 0.98)):
    # Üst yüz halkalara bölünür: aynalanan taş bandı doğru okunsun.
    def disk(bm, r=r, z0=z0, z1=z1):
        bmesh.ops.create_cone(bm, cap_ends=True, segments=48, radius1=r, radius2=r, depth=z1 - z0, matrix=Matrix.Translation((0, 0, (z0 + z1) / 2)))
        for i in range(-13, 14):
            g = bm.verts[:] + bm.edges[:] + bm.faces[:]
            bmesh.ops.bisect_plane(bm, geom=g, plane_co=(0, i * 0.86, 0), plane_no=(0, 1, 0))
    o = orgu('basamak', disk, TRIM); o['yuvarlak'] = 1; tas_uv(o); l.append(o)
KZ = 0.98
# Arkalık: kademeli taş duvar, üstü sivri.
def arkalik(bm):
    kutu(bm, -2.2, 2.2, 1.65, 2.25, KZ - 0.05, KZ + 4.6)
    for s in (-1, 1): kutu(bm, s * 2.2 - 0.32, s * 2.2 + 0.32, 1.55, 2.35, KZ - 0.05, KZ + 5.0)
    for i in range(1, 5): bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=(0, 0, i * BANT), plane_no=(0, 0, 1))
BANT = 1.5
o = orgu('arkalik', arkalik, TRIM); tas_uv(o, sira=(0.375, 0.75), bant=BANT); l.append(o)
def tepe(bm):
    v = [bm.verts.new((x, y, z)) for y in (1.6, 2.3) for x, z in ((-2.3, KZ + 4.55), (2.3, KZ + 4.55), (1.5, KZ + 5.35), (0, KZ + 6.3), (-1.5, KZ + 5.35))]
    n = 5
    bm.faces.new(v[:n]); bm.faces.new(v[n:][::-1])
    for i in range(n): bm.faces.new((v[(i + 1) % n], v[i], v[n + i], v[n + (i + 1) % n]))
o = orgu('tepe', tepe, TRIM, 0.04); tas_uv(o, sira=(0.375, 0.8)); l.append(o)
# Taht
T = KZ
def ahsap(bm):
    kutu(bm, -0.95, 0.95, -0.55, 1.25, T, T + 0.22)
    kutu(bm, -0.85, 0.85, -0.4, 1.2, T + 0.2, T + 0.72)
    kutu(bm, -0.85, 0.85, 0.95, 1.25, T + 0.7, T + 2.9)
    for s in (-1, 1):
        kutu(bm, s * 0.82 - 0.14, s * 0.82 + 0.14, -0.45, 1.2, T + 0.7, T + 1.22)
        kutu(bm, s * 0.85 - 0.13, s * 0.85 + 0.13, 0.9, 1.3, T + 0.7, T + 3.25)
o = orgu('taht', ahsap, AHSAP, 0.03); kutu_uv(o, olcekli(0.9)); l.append(o)
def kumas(bm):
    kutu(bm, -0.66, 0.66, -0.42, 0.95, T + 0.7, T + 0.86)
    kutu(bm, -0.62, 0.62, 0.86, 0.98, T + 0.95, T + 2.65)
    # Tahttan güney kapısına inen halı: basamaklara oturur
    for y0, y1, z in ((-3.78, -0.5, 0.98), (-4.68, -3.72, 0.64), (-5.58, -4.62, 0.32)): kutu(bm, -0.85, 0.85, y0, y1, z - 0.02, z + 0.025)
    for y, z0, z1 in ((-3.8, 0.62, 1.0), (-4.7, 0.3, 0.66), (-5.6, 0.0, 0.34)): kutu(bm, -0.85, 0.85, y - 0.03, y + 0.02, z0, z1)
o = orgu('kumas', kumas, KADIFE, 0.02)
kutu_uv(o, lambda x, y, z, n: ((x + 0.85) / 1.7, (y if abs(n.z) > 0.6 else z) / 1.7)); l.append(o)
def altin(bm):
    for s in (-1, 1):
        kutu(bm, s * 0.82 - 0.17, s * 0.82 + 0.17, -0.5, 1.0, T + 1.2, T + 1.28)
        kutu(bm, s * 0.68 - 0.04, s * 0.68 + 0.04, 0.84, 0.97, T + 0.92, T + 2.72)
        kutu(bm, s * 0.9 - 0.03, s * 0.9 + 0.03, -5.6, -4.62, 0.3, 0.352); kutu(bm, s * 0.9 - 0.03, s * 0.9 + 0.03, -4.7, -3.72, 0.62, 0.672); kutu(bm, s * 0.9 - 0.03, s * 0.9 + 0.03, -3.8, -0.5, 0.96, 1.012)
        bmesh.ops.create_uvsphere(bm, u_segments=16, v_segments=10, radius=0.17, matrix=Matrix.Translation((s * 0.85, 1.1, T + 3.4)))
        bmesh.ops.create_uvsphere(bm, u_segments=14, v_segments=8, radius=0.13, matrix=Matrix.Translation((s * 0.82, -0.42, T + 1.3)))
        bmesh.ops.create_cone(bm, cap_ends=False, segments=12, radius1=0.09, radius2=0.0, depth=0.45, matrix=Matrix.Translation((s * 0.85, 1.1, T + 3.75)))
    kutu(bm, -0.72, 0.72, 0.84, 0.97, T + 2.66, T + 2.76)
    # Taç: ortası yüksek beş diş
    for i, h in enumerate((0.35, 0.6, 0.95, 0.6, 0.35)):
        x = (i - 2) * 0.3
        bmesh.ops.create_cone(bm, cap_ends=True, segments=4, radius1=0.2, radius2=0.015, depth=h, matrix=Matrix.Translation((x, 1.1, T + 2.9 + h / 2)) @ Matrix.Diagonal((1, 0.5, 1, 1)))
    # Arkalıktaki güneş kabartması
    bmesh.ops.create_cone(bm, cap_ends=True, segments=24, radius1=0.55, radius2=0.5, depth=0.12, matrix=Matrix.Translation((0, 1.6, T + 4.45)) @ Matrix.Rotation(math.pi / 2, 4, 'X'))
    bmesh.ops.create_cone(bm, cap_ends=True, segments=24, radius1=0.36, radius2=0.28, depth=0.1, matrix=Matrix.Translation((0, 1.52, T + 4.45)) @ Matrix.Rotation(math.pi / 2, 4, 'X'))
    bmesh.ops.create_uvsphere(bm, u_segments=16, v_segments=8, radius=0.2, matrix=Matrix.Translation((0, 1.48, T + 4.45)) @ Matrix.Diagonal((1, 0.6, 1, 1)))
    for i in range(12):
        a = i * math.pi / 6; u = 0.42 if i % 2 else 0.62
        bmesh.ops.create_cone(bm, cap_ends=True, segments=4, radius1=0.11, radius2=0.01, depth=u,
            matrix=Matrix.Translation((math.cos(a) * (0.5 + u / 2), 1.62, T + 4.45 + math.sin(a) * (0.5 + u / 2))) @ Matrix.Rotation(math.pi / 2 - a, 4, 'Y') @ Matrix.Diagonal((1, 0.4, 1, 1)))
o = orgu('altin', altin, ALTIN, 0.0); kutu_uv(o, olcekli(0.8)); l.append(o)
for o in l:
    if not o.data.uv_layers: o.data.uv_layers.new(name='UVMap')
    o.data.uv_layers[0].name = 'UVMap'
taht = birlestir('Taht', l)
ayak.append(('daire', 0, 0, 5.4))

hm = HEYKEL
m = hm.modifiers.new('sade', 'DECIMATE'); m.ratio = 0.3
bpy.ops.object.select_all(action='DESELECT'); hm.select_set(True); bpy.context.view_layer.objects.active = hm
bpy.ops.object.modifier_apply(modifier='sade')
hb = [hm.matrix_world @ v.co for v in hm.data.vertices]
hz = min(v.z for v in hb); hx = (min(v.x for v in hb) + max(v.x for v in hb)) / 2; hy = (min(v.y for v in hb) + max(v.y for v in hb)) / 2
print('## heykel boyu', max(v.z for v in hb) - hz, len(hm.data.polygons))
heykel = birlestir('Heykel', [parca(hm, Matrix.Diagonal((1.75, 1.75, 1.75, 1)) @ Matrix.Translation((-hx, -hy, -hz)) @ hm.matrix_world, [])])


def kaide(bm): kutu(bm, -1.35, 1.35, -1.35, 1.35, -0.2, 0.35); kutu(bm, -1.15, 1.15, -1.15, 1.15, 0.3, 1.25); kutu(bm, -1.3, 1.3, -1.3, 1.3, 1.2, 1.42)
k = orgu('kaide', kaide, TRIM, 0.04); tas_uv(k, sira=(0.375, 0.75))
heykel.data.transform(Matrix.Translation((0, 0, 1.4)))
heykel.data.uv_layers[0].name = 'UVMap'
heykel = birlestir('Heykel', [heykel, k])
# Heykeller iç avlunun ağzında ve kapı yollarının iki yanında, yüzleri tahta.
yerler = [(-9.3, 28.0), (9.3, 28.0)]
for k in KAPILAR:
    a = yon(k); n = Vector((math.cos(a), math.sin(a))); s = Vector((math.sin(a), -math.cos(a)))
    for i in (-1, 1): p = n * 27 + s * (i * 8.5); yerler.append((p.x, p.y))
for i, (x, y) in enumerate(yerler):
    kopya(heykel, f'Heykel_{i}', Matrix.Translation((x, y, 0)) @ Matrix.Rotation(math.atan2(-y, -x) + math.pi / 2, 4, 'Z'))
    ayak.append(('daire', x, y, 1.4))
bpy.data.objects.remove(heykel)

# 7) Dışarıdaki savaş kuleleri: iki kat, üstte bayrak direği (bayrağı istemci çizer).
l = []
parca(KIT['tower_round'], Matrix.Diagonal((0.62, 0.62, 0.85, 1)), l)
parca(KIT['tower_round'], Matrix.Translation((0, 0, 9.3)) @ Matrix.Rotation(0.5, 4, 'Z') @ Matrix.Diagonal((0.42, 0.42, 0.5, 1)), l)
sk = birlestir('SavasKulesi', l)
for k in KULELER:
    a = yon(k); x, y = KULE_R * math.cos(a), KULE_R * math.sin(a)
    kopya(sk, f'SavasKulesi_{k}', Matrix.Translation((x, y, 0)) @ Matrix.Rotation(a, 4, 'Z')); ayak.append(('daire', x, y, 5.0))
bpy.data.objects.remove(sk)

for o in kaynaklar: o.hide_render = True
sahne = [o for o in kol.objects if o not in kaynaklar and o.type == 'MESH']


def kucult(ad, boy):
    for im in bpy.data.images:
        if ad in im.name and im.size[0] > boy: im.scale(boy, boy)


for ad in ('trim', 'arm', 'gothic', 'door'): kucult(ad, 1024)
# Taramalar oyunun ışığında soluk kalıyor: renk dokuları koyultulur.
import numpy as np
for im in bpy.data.images:
    if 'diff' not in im.name: continue
    p = np.empty(len(im.pixels), 'f'); im.pixels.foreach_get(p); p = p.reshape(-1, 4)
    k = 0.8 if 'fort' in im.name else 0.72
    p[:, :3] *= k; im.pixels.foreach_set(p.ravel()); im.update()


def yaz(nesneler, dosya):
    bpy.ops.object.select_all(action='DESELECT')
    for o in nesneler: o.select_set(True)
    bpy.ops.export_scene.gltf(filepath=dosya, export_format='GLB', use_selection=True, export_image_format='JPEG', export_jpeg_quality=88,
                              export_yup=True, export_animations=False)


yaz(sahne, f'{HARITA}/savas_kalesi.glb')
print('## kale üçgen', sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in sahne))

# Kapı kanatları: menteşe (0,0,0)'da, sol kanat +x'e, sağ kanat -x'e uzanır. Açıklık 5,95 x 7 m.
kanat = []
for ad, s in (('left', 1), ('right', -1)):
    o = KAPI[ad]
    b = [v.co for v in o.data.vertices]; z0 = min(v.z for v in b); gen = max(abs(v.x) for v in b)
    en, boy = 3.35 / gen, 7.0 / (max(v.z for v in b) - z0)
    y = parca(o, Matrix.Diagonal((en, 2.6, boy, 1)) @ Matrix.Translation((0, 0, -z0)), kanat); y.name = y.data.name = 'Kanat' + ('Sol' if s > 0 else 'Sag')
yaz(kanat, f'{HARITA}/savas_kapisi.glb')
for o in kanat: o.hide_render = True

# Yürünmez hücreler (2 m): alanın en az üçte biri doluysa. Haritanın ortası hücre köşesindedir.
def dolu(x, y):
    for f in ayak:
        if f[0] == 'daire':
            if (x - f[1]) ** 2 + (y - f[2]) ** 2 <= f[3] ** 2: return True
        else:
            dx, dy = x - f[1], y - f[2]; c, s = math.cos(f[3]), math.sin(f[3])
            if abs(dx * c + dy * s) <= f[4] and abs(-dx * s + dy * c) <= f[5]: return True
    return False


N = 110
hucre = set()
for j in range(-N, N):
    for i in range(-N, N):
        n = sum(dolu((i + (a + .5) / 6) * HUCRE, -(j + (b + .5) / 6) * HUCRE) for a in range(6) for b in range(6))
        if n >= 12: hucre.add((i, j))
kutular = []
while hucre:
    i, j = min(hucre, key=lambda c: (c[1], c[0])); g = 1
    while (i + g, j) in hucre: g += 1
    d = 1
    while all((i + a, j + d) in hucre for a in range(g)): d += 1
    for a in range(g):
        for b in range(d): hucre.discard((i + a, j + b))
    kutular.append([round((i + g / 2) * HUCRE, 2), round((j + d / 2) * HUCRE, 2), g * HUCRE / 2 - 0.1, d * HUCRE / 2 - 0.1])
with open(KUTU, 'w') as f:
    f.write('[\n' + ',\n'.join('  ' + json.dumps(k) for k in kutular) + '\n]\n')
print('## kutu', len(kutular))

if ONIZLEME:
    zem = orgu('zem', lambda bm: kutu(bm, -300, 300, -300, 300, -1, 0), TRIM)
    S = bpy.context.scene; w = bpy.data.worlds.new('w'); S.world = w; w.use_nodes = True
    w.node_tree.nodes['Background'].inputs[0].default_value = (.5, .6, .75, 1); w.node_tree.nodes['Background'].inputs[1].default_value = .7
    g = bpy.data.objects.new('s', bpy.data.lights.new('s', 'SUN')); g.data.energy = 4; g.rotation_euler = (0.9, 0.1, 0.6); kol.objects.link(g)
    cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); kol.objects.link(cam); cam.data.clip_end = 2000; cam.data.lens = 26; S.camera = cam
    S.render.engine = 'CYCLES'; S.cycles.samples = 10; S.cycles.use_denoising = False
    S.render.resolution_x, S.render.resolution_y = 1100, 620; S.render.image_settings.file_format = 'JPEG'
    for i, (p, h) in enumerate((((-70, -110, 75), (0, 0, 0)), ((0, -95, 6), (0, 0, 8)), ((4, -16, 5), (0, 4, 3.5)), ((0, -3, 26), (0, 45, 3)), ((150, -120, 12), (173, -100, 7)))):
        cam.location = p; cam.rotation_euler = (Vector(h) - Vector(p)).to_track_quat('-Z', 'Y').to_euler()
        S.render.filepath = ONIZLEME.replace('.jpg', f'_{i}.jpg'); bpy.ops.render.render(write_still=True)
