# Meshy "kit" modelini (birçok nesnenin tek mesh'te yan yana durduğu sayfa) parçalara ayırır.
# Kullanım:
#   python kitsplit.py -- <kit.fbx> list                        → parçaları listeler (numara, boyut, üçgen)
#   python kitsplit.py -- <kit.fbx> export <outdir> <kitname> <texture.png> <tex_px> <spec>
#      spec: "idx:ad:tris,idx:ad:tris,..."  (aynı ada birden çok idx '+' ile: "3+4:Ad:2000")
# Her parça ayrı OBJ olur: tabanı y=0'da, ortası x=z=0'da, en büyük boyutu 1 (oyun ölçeği metre cinsinden boy verir).
# Hepsi aynı doku atlasını (<kitname>.jpg) kullanır.
import bpy, bmesh, sys, os, math
import numpy as np
from mathutils import Vector

a = sys.argv[sys.argv.index('--') + 1:]
SRC, MODE = a[0], a[1]

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=SRC)
obj = [o for o in bpy.context.scene.objects if o.type == 'MESH'][0]
bpy.context.view_layer.objects.active = obj
obj.select_set(True)
bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
me = obj.data
nv = len(me.vertices)
co = np.zeros(nv * 3, dtype=np.float32); me.vertices.foreach_get('co', co); co = co.reshape(-1, 3)
ne = len(me.edges)
ed = np.zeros(ne * 2, dtype=np.int64); me.edges.foreach_get('vertices', ed); ed = ed.reshape(-1, 2)

# Bağlı bileşenler (union-find)
parent = np.arange(nv)
def find(x):
    r = x
    while parent[r] != r: r = parent[r]
    while parent[x] != r: parent[x], x = r, parent[x]
    return r
for u, v in ed:
    ru, rv = find(u), find(v)
    if ru != rv: parent[ru] = rv
roots = np.array([find(i) for i in range(nv)])
uniq, comp = np.unique(roots, return_inverse=True)
nc = len(uniq)
mn = np.full((nc, 3), 1e9); mx = np.full((nc, 3), -1e9)
np.minimum.at(mn, comp, co); np.maximum.at(mx, comp, co)

# Adaları XY kutuları değen/çok yakın olanlarla birleştir → nesneler
GAP = 0.004
cp = np.arange(nc)
def f2(x):
    while cp[x] != x:
        cp[x] = cp[cp[x]]; x = cp[x]
    return x
order = np.argsort(mn[:, 0])
changed = True
while changed:
    changed = False
    groups = {}
    for i in range(nc): groups.setdefault(f2(i), []).append(i)
    keys = list(groups)
    gmn = {k: mn[groups[k]].min(0) for k in keys}; gmx = {k: mx[groups[k]].max(0) for k in keys}
    ks = sorted(keys, key=lambda k: gmn[k][0])
    for i, k in enumerate(ks):
        for k2 in ks[i + 1:]:
            if gmn[k2][0] > gmx[k][0] + GAP: break
            if f2(k) == f2(k2): continue
            if gmn[k2][1] <= gmx[k][1] + GAP and gmx[k2][1] >= gmn[k][1] - GAP:
                cp[f2(k2)] = f2(k); changed = True
obj_of_comp = np.array([f2(i) for i in range(nc)])
_, objid = np.unique(obj_of_comp, return_inverse=True)
vobj = objid[comp]
nobj = objid.max() + 1

# Üçgen sayısı
nf = len(me.polygons)
fv = np.zeros(nf, dtype=np.int64)
lt = np.zeros(nf, dtype=np.int64); me.polygons.foreach_get('loop_total', lt)
ls = np.zeros(nf, dtype=np.int64); me.polygons.foreach_get('loop_start', ls)
lv = np.zeros(len(me.loops), dtype=np.int64); me.loops.foreach_get('vertex_index', lv)
fobj = vobj[lv[ls]]
tris = np.bincount(fobj, weights=lt - 2, minlength=nobj)
omn = np.full((nobj, 3), 1e9); omx = np.full((nobj, 3), -1e9)
np.minimum.at(omn, vobj, co); np.maximum.at(omx, vobj, co)
# Sırala: önce -Y (sayfanın üstü... ), sonra X
idx = sorted(range(nobj), key=lambda i: (round(-((omn[i][1] + omx[i][1]) / 2) * 4), (omn[i][0] + omx[i][0]) / 2))
if MODE == 'list':
    for n, i in enumerate(idx):
        d = omx[i] - omn[i]; c = (omx[i] + omn[i]) / 2
        print(f'PARCA {n:2d} merkez=({c[0]:+.2f},{c[1]:+.2f}) boyut=({d[0]:.3f},{d[1]:.3f},{d[2]:.3f}) ucgen={int(tris[i])}')
    sys.exit(0)

OUT, KIT, TEX, TEXPX, SPEC = a[2], a[3], a[4], int(a[5]), a[6]
os.makedirs(OUT, exist_ok=True)
from PIL import Image
Image.open(TEX).convert('RGB').resize((TEXPX, TEXPX), Image.LANCZOS).save(os.path.join(OUT, KIT + '.jpg'), quality=88)
open(os.path.join(OUT, KIT + '.mtl'), 'w').write(f'newmtl {KIT}\nKd 1 1 1\nmap_Kd {KIT}.jpg\n')

# Her parçaya yüz seçip ayrı nesne yap
for item in SPEC.split(','):
    ids, name, target = item.split(':')
    target = int(target)
    # "1<0.26": parçanın yalnız merkezi x<0.26 olan adaları (birbirine değen iki ağacı ayırmak için)
    keepc = np.zeros(nc, dtype=bool)
    ctr = (mn + mx) / 2
    for s_ in ids.split('+'):
        if '<' in s_ or '>' in s_:
            op = '<' if '<' in s_ else '>'
            p_, x_ = s_.split(op); x_ = float(x_)
            m_ = (objid == idx[int(p_)]) & ((ctr[:, 0] < x_) if op == '<' else (ctr[:, 0] > x_))
        else:
            m_ = objid == idx[int(s_)]
        keepc |= m_
    vkeep = keepc[comp]
    bpy.ops.object.select_all(action='DESELECT')
    src = obj
    dup = src.copy(); dup.data = src.data.copy(); bpy.context.scene.collection.objects.link(dup)
    bm = bmesh.new(); bm.from_mesh(dup.data)
    bm.verts.ensure_lookup_table()
    kill = [v for v in bm.verts if not vkeep[v.index]]
    bmesh.ops.delete(bm, geom=kill, context='VERTS')
    bm.to_mesh(dup.data); bm.free()
    cur = sum(len(p.vertices) - 2 for p in dup.data.polygons)
    if cur > target:
        m = dup.modifiers.new('d', 'DECIMATE'); m.ratio = target / cur
        bpy.context.view_layer.objects.active = dup; dup.select_set(True)
        bpy.ops.object.modifier_apply(modifier='d')
    pts = [v.co for v in dup.data.vertices]
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    s = 1.0 / max(hi - lo)
    cx, cy = (lo.x + hi.x) / 2, (lo.y + hi.y) / 2
    for v in dup.data.vertices:
        v.co = Vector(((v.co.x - cx) * s, (v.co.y - cy) * s, (v.co.z - lo.z) * s))
    dup.data.update()
    # OBJ yaz (Y yukarı): Blender (x, y, z) → OBJ (x, z, -y)
    m2 = dup.data
    m2.calc_loop_triangles()
    uvl = m2.uv_layers.active.data
    lines = [f'mtllib {KIT}.mtl', f'o {name}']
    for v in m2.vertices: lines.append(f'v {v.co.x:.5f} {v.co.z:.5f} {-v.co.y:.5f}')
    for l in m2.loops: lines.append(f'vt {uvl[l.index].uv[0]:.5f} {uvl[l.index].uv[1]:.5f}')
    m2.calc_normals_split() if hasattr(m2, 'calc_normals_split') else None
    for l in m2.loops:
        n = l.normal; lines.append(f'vn {n.x:.4f} {n.z:.4f} {-n.y:.4f}')
    lines.append(f'usemtl {KIT}'); lines.append('s 1')
    for t in m2.loop_triangles:
        L = [li + 1 for li in t.loops]; V = [m2.loops[li].vertex_index + 1 for li in t.loops]
        lines.append('f ' + ' '.join(f'{V[k]}/{L[k]}/{L[k]}' for k in range(3)))
    open(os.path.join(OUT, name + '.obj'), 'w').write('\n'.join(lines) + '\n')
    d = (hi - lo) * s
    print(f'YAZILDI {name} ucgen={len(m2.loop_triangles)} boyut=({d.x:.2f},{d.z:.2f},{d.y:.2f})')
    bpy.data.objects.remove(dup)
