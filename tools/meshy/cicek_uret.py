# Kır çiçeği öbekleri (Doga/Bitki/Kit_CicekMor ve Kit_CicekBeyaz): Poly Haven "periwinkle_plant" (CC0) modelinden, kredisiz.
# Kaynakta yaprak ve çiçek başına yüzlerce üçgen var; burada her biri eğimi korunan 4 üçgenlik bir karta iner, kenarını
# dokunun saydamlığı keser (Doga/Agac/agac_yaprak.gdshader). Beş bitki bir öbek olur, çiçekler biraz büyütülür.
#
#   python cicek_uret.py <periwinkle_plant klasoru> <cikti klasoru>
#   (pip install bpy numpy pillow; Python 3.13)
#   Klasörde (polyhaven.com/a/periwinkle_plant): periwinkle.gltf (1k) + .bin + textures/, diff_2k.jpg, alpha_2k.png
import sys
import bpy, bmesh
import numpy as np
from PIL import Image

KAYNAK, OUT = sys.argv[1], sys.argv[2]
CICEK_BOY, YAPRAK_BOY = 1.9, 1.45   # kaynaktakinin kaç katı (telefonda seçilsin)
# (bitki, x, y, yön derece, ölçek): öbeğin dizilişi, metre
OBEK = [('04', 0, 0, 0, 1.1), ('05', .15, .07, 100, 1.1), ('05', -.13, .10, 230, 1.0), ('06', .05, -.17, 40, 1.35), ('06', -.12, -.11, 170, 1.2)]

# --- doku: iki renk, aynı atlas ---
S = 1024
asil = np.asarray(Image.open(f'{KAYNAK}/diff_2k.jpg').convert('RGB').resize((S, S), Image.LANCZOS)).astype(np.float32) / 255
alfa = np.asarray(Image.open(f'{KAYNAK}/alpha_2k.png').convert('L').resize((S, S), Image.LANCZOS))
r, g, b = asil[..., 0], asil[..., 1], asil[..., 2]
sari = np.clip((r - b - .30) / .2, 0, 1) * np.clip((r - g * .92) / .12, 0, 1)      # sararmış yapraklar: çoğu yeşile döner
asil = asil * (1 - sari[..., None]) + asil * np.array([.52, .74, .75]) * sari[..., None]
tac = np.clip((b - g - .04) / .08, 0, 1)[..., None]                               # pembe taç yaprak
parlak = asil.mean(-1, keepdims=True)
for ad, renk in (('Mor', (1.02, .74, 1.40)), ('Beyaz', (1.36, 1.34, 1.30))):
    d = asil * (1 - tac) + np.clip(parlak ** 1.15 * np.array(renk), 0, .86) * tac
    d = (np.clip(d, 0, 1) * 255).astype(np.uint8)
    d[alfa < 20] = d[alfa > 200].mean(0)          # küçülünce kenar kirlenmesin
    Image.fromarray(np.dstack([d, alfa])).save(f'{OUT}/Kit_Cicek{ad}.png')
    open(f'{OUT}/Kit_Cicek{ad}.mtl', 'w').write(f'newmtl Kit_Cicek{ad}\nKd 1 1 1\nmap_Kd Kit_Cicek{ad}.png\n')

# --- geometri ---
rng = np.random.default_rng(7)
P, U, F, D = [], [], [], []    # köşe, uv, üçgen, dal mı

def egik(v, m):
    """Çiçek yüzünü öbekten dışarı ve yukarı çevirir: düz yatan çiçek göz hizasından çizgi gibi görünür."""
    a = np.arctan2(m[1], m[0]) + rng.uniform(-.9, .9); e = np.deg2rad(rng.uniform(35, 65))
    n = np.linalg.svd(v - v.mean(0))[2][2]; n = n * np.sign(n[2] or 1)
    h = np.array([np.cos(a) * np.sin(e), np.sin(a) * np.sin(e), np.cos(e)])
    x = np.cross(n, h); c = n @ h; K = np.array([[0, -x[2], x[1]], [x[2], 0, -x[0]], [-x[1], x[0], 0]])
    return m + (v - m) @ (np.eye(3) + K + K @ K / (1 + c)).T

def kart(p, uv, carp, cicek):
    """Parçanın köşelerinden eğri yüzey uydurur (uzun eksende 2. derece), 6 köşelik kart döndürür."""
    m = uv.mean(0); _, _, ek = np.linalg.svd(uv - m, full_matrices=False)
    st = (uv - m) @ ek.T; lo, hi = st.min(0) - .003, st.max(0) + .003
    A = lambda s: np.column_stack([np.ones(len(s)), s, s[:, 0] ** 2, s[:, 1] ** 2])
    k = np.linalg.lstsq(A(st), p, rcond=None)[0]
    q = np.array([(s, t) for s in (lo[0], (lo[0] + hi[0]) / 2, hi[0]) for t in (lo[1], hi[1])])
    v = A(q) @ k
    v = p.mean(0) + (v - p.mean(0)) * carp
    if cicek: v = egik(v, p.mean(0))
    return v, m + q @ ek, [(0, 1, 3), (0, 3, 2), (2, 3, 5), (2, 5, 4)]

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=f'{KAYNAK}/periwinkle.gltf')
bitki = {}
for ad in {x[0] for x in OBEK}:
    bm = bmesh.new(); bm.from_mesh(bpy.data.objects[f'periwinkle_plant_{ad}_LOD0'].data)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5); kat = bm.loops.layers.uv.active
    gor, liste, dal = set(), [], []
    for f in bm.faces:
        if f in gor: continue
        yigin, ada = [f], []; gor.add(f)
        while yigin:
            x = yigin.pop(); ada.append(x)
            for e in x.edges:
                for y in e.link_faces:
                    if y not in gor: gor.add(y); yigin.append(y)
        p = np.array([l.vert.co for q in ada for l in q.loops]); uv = np.array([l[kat].uv for q in ada for l in q.loops])
        if uv[:, 0].mean() < .11: dal += ada; continue
        o = (uv.min(0) + uv.max(0)) / 2; o = (o[0] * 900, (1 - o[1]) * 900)
        cicek = (260 < o[0] < 470 and 220 < o[1] < 440) or (715 < o[0] < 870 and 540 < o[1] < 695)
        liste.append((*kart(p, uv, CICEK_BOY if cicek else YAPRAK_BOY, cicek), False))
        # eş: çiçek öbeğin öbür yanına, her üç yapraktan biri dibe (kaynakta sapların altı çıplak)
        d = lambda q, a, z: np.column_stack([q[:, 0] * np.cos(a) - q[:, 1] * np.sin(a), q[:, 0] * np.sin(a) + q[:, 1] * np.cos(a), q[:, 2] * z])
        if cicek: liste.append((*kart(d(p, 2.4, .86), uv, CICEK_BOY, True), False))
        elif len(liste) % 3 == 0: liste.append((*kart(d(p, 1.1, 1) * [1.3, 1.3, 1] - [0, 0, p[:, 2].mean() * .72], uv, YAPRAK_BOY * 1.15, False), False))
    # dallar: yalnız dallar kalır, çoğu üçgen atılır
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f not in set(dal)], context='FACES')
    me = bpy.data.meshes.new('dal' + ad); bm.to_mesh(me); bm.free(); ob = bpy.data.objects.new('dal' + ad, me)
    bpy.context.collection.objects.link(ob); bpy.context.view_layer.objects.active = ob
    m = ob.modifiers.new('d', 'DECIMATE'); m.ratio = .06; bpy.ops.object.modifier_apply(modifier='d')
    me = ob.data; me.calc_loop_triangles(); uvl = me.uv_layers.active.data
    for t in me.loop_triangles:
        liste.append((np.array([me.vertices[i].co for i in t.vertices]), np.array([uvl[l].uv for l in t.loops]), [(0, 1, 2)], True))
    bitki[ad] = liste
for ad, x, y, yon, olcek in OBEK:
    a = np.deg2rad(yon); R = np.array([[np.cos(a), -np.sin(a), 0], [np.sin(a), np.cos(a), 0], [0, 0, 1]])
    for v, uv, uc, dal in bitki[ad]:
        n = len(P); P += list(v @ R.T * olcek + [x, y, 0]); U += list(uv); D += [dal] * len(v); F += [(n + i, n + j, n + k) for i, j, k in uc]
v, uv = np.array(P), np.array(U)
v[:, :2] -= (v[:, :2].min(0) + v[:, :2].max(0)) / 2; v /= np.ptp(v[:, :2], axis=0).max()
nor = np.column_stack([v[:, 0], v[:, 1], .5 + v[:, 2]]); nor /= np.linalg.norm(nor, axis=1)[:, None]
ic = np.clip(.45 + 1.0 * v[:, 2] + .35 * np.linalg.norm(v[:, :2], axis=1), 0, 1)       # öbeğin içi ve dibi koyu
for ad in ('Mor', 'Beyaz'):
    with open(f'{OUT}/Kit_Cicek{ad}.obj', 'w') as f:
        f.write(f'mtllib Kit_Cicek{ad}.mtl\n')
        for p, c, dal in zip(v, ic, D):
            t = c * np.array([.55, .72, .5] if dal else [1, 1, 1])       # kahverengi saplar yeşile yaklaşır
            f.write(f'v {p[0]:.4f} {p[2]:.4f} {-p[1]:.4f} {t[0]:.3f} {t[1]:.3f} {t[2]:.3f}\n')
        for u in uv: f.write(f'vt {u[0]:.4f} {u[1]:.4f}\n')
        for q in nor: f.write(f'vn {q[0]:.3f} {q[2]:.3f} {-q[1]:.3f}\n')
        f.write(f'usemtl Kit_Cicek{ad}\n')
        for t in F: f.write('f ' + ' '.join(f'{i + 1}/{i + 1}/{i + 1}' for i in t) + '\n')
print(f'{len(F)} üçgen, boy {np.ptp(v, axis=0).round(2)}')
