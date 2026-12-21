# giysi_uydur.py -- <giysi.glb> <karakter.glb> <cikti.glb> [alt_z=0.10] [pay=0.015] : hazır setteki tek parça iç giysiyi
# (gambeson: gövde, kol, pantolon) karakterin dinlenme pozuna oturtur. Boy yakadan (boyun +5 cm) paça ucuna (alt_z),
# en ve derinlik gövdenin bel üstü kesitine (+pay) göre; kollar omuzdan, bacaklar kalçadan döndürülüp bilek ve ayak
# bileğine uzatılır. Çıktı karakterin Blender ekseninde (ön -Y); zirh_kit.py'ye don [0,0,180] ile verilir.
import bpy, sys, math
from mathutils import Vector, Quaternion
a = sys.argv[sys.argv.index('--') + 1:]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=a[1])
arm = next(o for o in bpy.context.scene.objects if o.type == 'ARMATURE')
arm.data.pose_position = 'REST'; bpy.context.view_layer.update()
B = {b.name.lower(): arm.matrix_world @ b.head_local for b in arm.data.bones}
def bone(*names):
    for n in names:
        if n.lower() in B: return B[n.lower()]
    raise SystemExit('kemik yok: %s' % names[0])
body = max((o for o in bpy.context.scene.objects if o.type == 'MESH'), key=lambda o: len(o.data.vertices))
import random
def ornek(o, n):
    random.seed(2); m = o.data; m.calc_loop_triangles(); A = sum(t.area for t in m.loop_triangles); out = []
    for t in m.loop_triangles:
        a0, a1, a2 = (m.vertices[i].co for i in t.vertices)
        for _ in range(max(1, int(n * t.area / A))):
            u, w = random.random(), random.random()
            if u + w > 1: u, w = 1 - u, 1 - w
            out.append(o.matrix_world @ (a0 + (a1 - a0) * u + (a2 - a0) * w))
    return out
BV = ornek(body, 80000)
def slice_torso(P, z, tol):
    s = sorted(p.x for p in P if abs(p.z - z) < tol)
    # orta küme: 0'dan iki yana boşluğa (>2 cm) kadar
    mid = min(range(len(s)), key=lambda i: abs(s[i]))
    lo = hi = mid
    while lo > 0 and s[lo] - s[lo - 1] < 0.02: lo -= 1
    while hi < len(s) - 1 and s[hi + 1] - s[hi] < 0.02: hi += 1
    return s[lo], s[hi]
neck = bone('neck'); la, ra = bone('LeftArm'), bone('RightArm'); lh, rh = bone('LeftHand'), bone('RightHand')
lu, ru = bone('LeftUpLeg'), bone('RightUpLeg'); lf, rf = bone('LeftFoot'), bone('RightFoot')
zb = 1.15
bx0, bx1 = slice_torso(BV, zb, 0.02)
bys = [p.y for p in BV if abs(p.z - zb) < 0.02 and bx0 <= p.x <= bx1]
by0, by1 = min(bys), max(bys)
for o in list(bpy.context.scene.objects): bpy.data.objects.remove(o)
bpy.ops.import_scene.gltf(filepath=a[0])
ms = [o for o in bpy.context.scene.objects if o.type == 'MESH']
for o in bpy.context.scene.objects: o.select_set(o in ms)
bpy.context.view_layer.objects.active = ms[0]
if len(ms) > 1: bpy.ops.object.join()
g = bpy.context.view_layer.objects.active; g.parent = None
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
me = g.data
import random
random.seed(1)
NV = len(me.vertices)
V = [v.co.copy() for v in me.vertices]
me.calc_loop_triangles()
area = sum(t.area for t in me.loop_triangles)
for t in me.loop_triangles:
    a0, a1, a2 = (me.vertices[i].co for i in t.vertices)
    for _ in range(max(1, int(60000 * t.area / area))):
        u, w = random.random(), random.random()
        if u + w > 1: u, w = 1 - u, 1 - w
        V.append(a0 + (a1 - a0) * u + (a2 - a0) * w)
mn = Vector([min(v[i] for v in V) for i in range(3)]); mx = Vector([max(v[i] for v in V) for i in range(3)])
Z0, Z1 = float(a[3]) if len(a) > 3 else 0.10, neck.z + 0.05
kz = (Z1 - Z0) / (mx.z - mn.z); cx = (mn.x + mx.x) / 2
P = [Vector(((v.x - cx) * kz, v.y * kz, Z0 + (v.z - mn.z) * kz)) for v in V]
gx0, gx1 = slice_torso(P, zb, 0.02)
gys = [p.y for p in P if abs(p.z - zb) < 0.02 and gx0 <= p.x <= gx1]
gy0, gy1 = min(gys), max(gys)
pad = float(a[4]) if len(a) > 4 else 0.015
kx = (bx1 - bx0 + 2 * pad) / (gx1 - gx0); ky = (by1 - by0 + 2 * pad) / (gy1 - gy0)
gxc, gyc, bxc, byc = (gx0 + gx1) / 2, (gy0 + gy1) / 2, (bx0 + bx1) / 2, (by0 + by1) / 2
P = [Vector((bxc + (p.x - gxc) * kx, byc + (p.y - gyc) * ky, p.z)) for p in P]
print('OLCEK kz %.3f kx %.3f ky %.3f govde x %.3f..%.3f y %.3f..%.3f' % (kz, kx, ky, bx0, bx1, by0, by1))
half = (bx1 - bx0) / 2 + pad
def smooth(t): t = max(0.0, min(1.0, t)); return t * t * (3 - 2 * t)
def limb(P, side, piv, tgt, sel, wfun, name):
    pts = [p for p in P if sel(p)]
    far = sorted(pts, key=lambda p: (p - piv).length)[-max(5, len(pts) // 40):]
    cuff = sum(far, Vector()) / len(far)
    dg, dc = cuff - piv, tgt - piv
    R = dg.rotation_difference(dc); L = dc.length / dg.length
    print(name, 'aci %.1f boy %.2f' % (math.degrees(R.angle), L))
    out = []
    for p in P:
        w = wfun(p) if sel(p) else 0.0
        if w <= 0: out.append(p); continue
        q = Quaternion().slerp(R, w)
        out.append(piv + q @ ((p - piv) * (1 + (L - 1) * w)))
    return out
for s, A, H in ((1, la, lh), (-1, ra, rh)):
    piv = Vector((A.x, byc, A.z))
    P = limb(P, s, piv, H, lambda p, s=s: s * p.x > half - 0.03 and p.z > 0.95,
             lambda p, s=s: smooth((s * p.x - (half - 0.03)) / 0.10), 'KOL%+d' % s)
for s, U, F in ((1, lu, lf), (-1, ru, rf)):
    piv = Vector((U.x, byc, U.z))
    tgt = Vector((F.x, F.y, Z0))
    P = limb(P, s, piv, tgt, lambda p, s=s: s * p.x > 0 and p.z < U.z,
             lambda p, s=s, U=U: smooth((U.z - p.z) / 0.25), 'BACAK%+d' % s)
for v, p in zip(me.vertices, P[:NV]): v.co = p
me.update()
for x in bpy.context.scene.objects: x.select_set(x == g)
bpy.ops.export_scene.gltf(filepath=a[2], export_format='GLB', use_selection=True)
print('GIYSI kutu', [round(min(p[i] for p in P[:NV]), 3) for i in range(3)], [round(max(p[i] for p in P[:NV]), 3) for i in range(3)])
