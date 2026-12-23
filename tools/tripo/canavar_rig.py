# Tripo Studio MCP'den iskeletli + hazır animasyonlu dışa aktarılan GLB -> telefon GLB (iskelet ve klipler korunur).
# Mesh üçgen azaltılır (ağırlıklar korunur), doku 1024 px, kök düğümle döndürülüp boyuna ölçeklenir.
# Klip adları Tripo hazırlarının adıyla kalır (idle, walk, run, slash, hit_to_body_01, fall); MonsterView.AnimAdlari eşler.
# Kullanım: python canavar_rig.py -- <giris_cozulmus.glb> <cikti.glb> <ucgen> <boy_m> <dondur_derece> <ad> [onizleme.png|-] [sert|-] [ucan]
# boy_m 0: boy değişmez (zaten işlenmiş, oyundaki glb yeniden işlenirken).
# Bekleme/saldırı/darbe (ve hiç yoksa yürüme) klibi eksikse canavar_klip.py kodla yazar (insan dışı Tripo iskeletleri).
# ucan: kanatlı yaratık, beklerken de kanat çırpar.
# --kuyruk=<sayı>[,<başlangıç>]: insansı Tripo iskeletinde kuyruk kemiği yoktur (kuyruk kalçaya yapışık gider). Kalçanın
#   arkasında <başlangıç>tan (modelin boyuna oran, 0.12) uzakta kalan köşelere Kuyruk1..n kemikleri verilir;
#   hareketini olum_aktar.py yazar.
# sert: eldeki sert eşya (kalkan, tahta) kemikler arasında harmanlanınca lastik gibi bükülür. "KEMIK:x>0.3" ya da
#   "KEMIK:x<-0.3" (birden çoksa ; ile): Tripo'nun içe aktarılmış koordinatında (boy ~1, ölçeklemeden önce) eşiği geçen
#   köşelerin bütün ağırlığı tek kemiğe verilir, eşya o kemikle katı döner. "HEDEF=kalıp1,kalıp2" (fnmatch): kalıba uyan
#   kemiklerin ağırlığı hedefe katılır (ör. trolün yere kadar inen zırhlı kolu: "L_Forearm=L_Hand,L_Pinky*,...": el ve
#   parmaklar ayrı bükülmez, kolun alt yarısı ön kolla düz kalır).
import bpy, sys, math
a = sys.argv[sys.argv.index('--') + 1:]
kuyruk = next((x[9:].split(',') for x in a if x.startswith('--kuyruk=')), None)
a = [x for x in a if not x.startswith('--kuyruk=')]
src, out, T, H, yaw, name = a[0], a[1], int(a[2]), float(a[3]), float(a[4]), a[5]
prev = a[6] if len(a) > 6 and a[6] != '-' else None
sert = a[7] if len(a) > 7 and a[7] != '-' else ''
ucan = len(a) > 8 and a[8] == 'ucan'
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
arm = [o for o in bpy.context.scene.objects if o.type == 'ARMATURE'][0]
if arm.parent:   # daha önce bu araçla işlenmiş glb: eski kök boşluğu bırakılır, ölçeği iskelete geçer
    eski = arm.parent; mw = arm.matrix_world.copy(); arm.parent = None; arm.matrix_world = mw
    bpy.data.objects.remove(eski)
for o in [o for o in bpy.context.scene.objects if o.type == 'MESH' and o.parent != arm]:
    bpy.data.objects.remove(o)   # Tripo'nun kemik gösterim küresi vb.
ms = [o for o in bpy.context.scene.objects if o.type == 'MESH']
bpy.ops.object.select_all(action='DESELECT')
for o in ms: o.select_set(True)
bpy.context.view_layer.objects.active = ms[0]
if len(ms) > 1: bpy.ops.object.join()
o = bpy.context.view_layer.objects.active
me = o.data
bpy.context.view_layer.update()
_z = [(o.matrix_world @ v.co).z for v in me.vertices]
for x in bpy.data.actions: x.name = x.name.split(':')[-1]
import os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import canavar_klip
canavar_klip.eksikleri_uret(arm, max(_z) - min(_z), min(_z), ucan, yaw)
img = None
for mat in me.materials:
    if mat and mat.use_nodes:
        for n in mat.node_tree.nodes:
            if n.type == 'TEX_IMAGE' and n.image and any(l.to_socket.name == 'Base Color' for l in n.outputs['Color'].links):
                img = n.image; break
    if img: break
import fnmatch
for kural in [k for k in sert.split(';') if k and '=' in k]:
    # "HEDEF=kalip1,kalip2": kalıba uyan kemiklerin ağırlıkları hedefe eklenir (ör. parmaklar ele: bükülmez).
    kemik, kaliplar = kural.split('=')
    hedef = o.vertex_groups.get(kemik) or o.vertex_groups.new(name=kemik)
    kaynak = {g.index for g in o.vertex_groups if g.name != kemik and any(fnmatch.fnmatch(g.name, k) for k in kaliplar.split(','))}
    n = 0
    for v in me.vertices:
        ek = sum(g.weight for g in v.groups if g.group in kaynak)
        if ek > 0:
            for gi in [g.group for g in v.groups if g.group in kaynak]:
                o.vertex_groups[gi].remove([v.index])
            hedef.add([v.index], ek, 'ADD'); n += 1
    print('birlestir', kemik, len(kaynak), 'kemik', n, 'köşe', flush=True)
for kural in [k for k in sert.split(';') if k and '=' not in k]:
    kemik, kosul = kural.split(':')
    eksen = 'xyz'.index(kosul[0]); buyuk = kosul[1] == '>'; esik = float(kosul[2:])
    hedef = o.vertex_groups.get(kemik) or o.vertex_groups.new(name=kemik)
    n = 0
    for v in me.vertices:
        c = (o.matrix_world @ v.co)[eksen]
        if (c > esik) if buyuk else (c < esik):
            for g in list(v.groups):
                o.vertex_groups[g.group].remove([v.index])
            hedef.add([v.index], 1.0, 'REPLACE'); n += 1
    print('sert', kemik, kosul, n, 'köşe', flush=True)
if kuyruk:
    import numpy as np
    from mathutils import Vector
    kn = int(kuyruk[0]); boy = max(_z) - min(_z); esik = float(kuyruk[1] if len(kuyruk) > 1 else 0.12) * boy
    on = Vector((math.sin(math.radians(-yaw)), -math.cos(math.radians(-yaw)), 0))
    W = np.array([o.matrix_world @ v.co for v in me.vertices]); bas = np.array(arm.matrix_world @ arm.data.bones['Hip'].head_local)
    d = (W - bas) @ -np.array(on)                               # kalçadan geriye uzaklık
    ad = {g.index: g.name for g in o.vertex_groups}
    bacak = np.array([sum(g.weight for g in v.groups if any(k in ad[g.group] for k in ('Calf', 'Foot', 'Toe', 'Knee', 'Hand', 'arm'))) for v in me.vertices])
    kq = (d > esik * .5) & ~((bacak > .3) & (d < esik * 1.8))
    son = d[kq].max(); sin = np.linspace(esik, son, kn + 1)
    orta = [np.median(W[kq & (abs(d - s) < (son - esik) / kn * .35)], 0) for s in sin]   # kuyruğun orta çizgisi
    bpy.context.view_layer.objects.active = arm; bpy.ops.object.mode_set(mode='EDIT')
    ters = arm.matrix_world.inverted(); ust = arm.data.edit_bones['Hip']
    for i in range(kn):
        b = arm.data.edit_bones.new(f'Kuyruk{i + 1}'); b.head = ters @ Vector(orta[i]); b.tail = ters @ Vector(orta[i + 1]); b.parent = ust; ust = b
    bpy.ops.object.mode_set(mode='OBJECT'); bpy.context.view_layer.objects.active = o
    vg = [o.vertex_groups.new(name=f'Kuyruk{i + 1}') for i in range(kn)]
    for v in np.flatnonzero(kq):
        v = int(v); w = min(1.0, max(0.0, (d[v] - esik * .5) / esik)); w = w * w * (3 - 2 * w)
        eski = [(g.group, g.weight) for g in me.vertices[v].groups]
        for gi, x in eski: o.vertex_groups[gi].add([v], x * (1 - w), 'REPLACE') if w < 1 else o.vertex_groups[gi].remove([v])
        u = np.interp(d[v], sin, np.arange(kn + 1)) - .5; i = int(np.clip(np.floor(u), 0, kn - 1)); k = float(np.clip(u - i, 0, 1)) if i + 1 < kn else 0.0
        vg[i].add([v], w * (1 - k), 'ADD')
        if k > 0: vg[i + 1].add([v], w * k, 'ADD')
    print('kuyruk', kn, 'kemik', int(kq.sum()), 'köşe', flush=True)
tris = sum(len(p.vertices) - 2 for p in me.polygons)
for _ in range(5):
    if tris <= T * 1.05: break
    m = o.modifiers.new('d', 'DECIMATE'); m.ratio = max(T / tris, 0.1); m.use_collapse_triangulate = True
    bpy.ops.object.modifier_move_to_index(modifier='d', index=0)
    bpy.ops.object.modifier_apply(modifier='d')
    tris = sum(len(p.vertices) - 2 for p in me.polygons); print('ara', tris, flush=True)
for p in me.polygons: p.use_smooth = True
mat = bpy.data.materials.new(name); mat.use_nodes = True
b = mat.node_tree.nodes['Principled BSDF']
if img:
    if img.size[0] > 1024: img.scale(1024, 1024)
    img.name = name
    t = mat.node_tree.nodes.new('ShaderNodeTexImage'); t.image = img
    mat.node_tree.links.new(t.outputs['Color'], b.inputs['Base Color'])
b.inputs['Roughness'].default_value = 0.85; b.inputs['Metallic'].default_value = 0.0
me.materials.clear(); me.materials.append(mat)
while len(me.uv_layers) > 1: me.uv_layers.remove(me.uv_layers[-1])
o.name = name
# dinlenme pozunda boy (dünya koordinatı)
bpy.context.view_layer.update()
ws = [o.matrix_world @ v.co for v in me.vertices]
zmin = min(v.z for v in ws); zmax = max(v.z for v in ws)
s = H / (zmax - zmin) if H > 0 else 1.0
root = bpy.data.objects.new(name + '_kok', None); bpy.context.scene.collection.objects.link(root)
arm.parent = root
root.rotation_euler = (0, 0, math.radians(yaw)); root.scale = (s, s, s); root.location = (0, 0, -zmin * s)
bpy.context.view_layer.update()
for x in bpy.data.actions: x.name = x.name.split(':')[-1]   # 'preset:quadruped:walk' → 'walk'
print('BITTI', name, tris, 'boy', H, 'klipler', [x.name for x in bpy.data.actions], 'doku', bool(img), flush=True)
bpy.ops.object.select_all(action='DESELECT')
for x in (root, arm, o): x.select_set(True)
bpy.ops.export_scene.gltf(filepath=out, export_format='GLB', use_selection=True, export_image_format='JPEG',
                          export_jpeg_quality=85, export_animation_mode='ACTIONS', export_force_sampling=True)
if prev:
    sc = bpy.context.scene
    sc.render.engine = 'CYCLES'; sc.cycles.device = 'CPU'; sc.cycles.samples = 12; sc.cycles.use_denoising = False
    w = bpy.data.worlds.new('w'); sc.world = w; w.use_nodes = True; w.node_tree.nodes['Background'].inputs[1].default_value = 1.5
    sun = bpy.data.objects.new('s', bpy.data.lights.new('s', 'SUN')); sc.collection.objects.link(sun); sun.data.energy = 3; sun.rotation_euler = (0.6, 0.3, 0.4)
    sc.render.resolution_x = 512; sc.render.resolution_y = 512; sc.render.resolution_percentage = 60
    cam = bpy.data.objects.new('c', bpy.data.cameras.new('c')); sc.collection.objects.link(cam); sc.camera = cam
    cam.data.type = 'ORTHO'; cam.data.ortho_scale = H * 1.5
    cam.location = (0, -10, H / 2); cam.rotation_euler = (math.radians(90), 0, 0)
    arm.animation_data_create()
    for i, act in enumerate([x for x in bpy.data.actions][:6]):
        arm.animation_data.action = act
        sc.frame_set(int(act.frame_range[0] + (act.frame_range[1] - act.frame_range[0]) * 0.4))
        sc.render.filepath = prev.replace('.png', f'_{act.name}.png'); bpy.ops.render.render(write_still=True)
