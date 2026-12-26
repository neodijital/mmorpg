"""Resmî sitenin sınıf resimlerini Blender Cycles ile çizer: gerçek ışık, yansıma, temas gölgesi, kor parıltısı.

    pip install bpy numpy pillow
    python3 tools/site/karakter_ciz.py <kaynak klasörü> <asıllar klasörü> <çıktı klasörü> [ad ...] [--boy=1500] [--ornek=64]

Kaynak: istemcinin yazdığı karakterler (client-godot/Scripts/Dev/SiteModelleriTest.cs, --sinif-modelleri).
Asıllar klasörü: yüksek ayrıntılı Tripo FBX'leri, proje dosyalarındaki zip'lerden açılmış. Silahlar Blade/, Bow/, Scepter/, Staff/
("Dragonlord ....zip"), Fang/ ("çevik silah.zip"); insan başları mage/ ("İnsan Büyücü.zip"), priest/ ("İnsan Sağlıkçı.zip"). Asıl
model, oyundaki parçanın yerine kendiliğinden oturur; "-" verilirse ya da asıl yoksa oyundaki model çizilir. Çıktı <ırk>_<sınıf>.png'yi tools/site/resimler.py siteye koyar.
"""
import glob
import json
import math
import os
import sys

import bpy
import bmesh  # bpy yüklendikten sonra bulunur
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree
from mathutils.kdtree import KDTree

SECENEK = dict((a[2:] + "=").split("=")[:2] for a in sys.argv[1:] if a.startswith("--"))
KAYNAK, ASILLAR, CIKTI, *ADLAR = [a for a in sys.argv[1:] if not a.startswith("--")]
BOY, ORNEK = int(SECENEK.get("boy", 1500)), int(SECENEK.get("ornek", 64))
ASIL = {"kilic_dragonlord": "Blade", "yay_dragonlord": "Bow", "topuz_dragonlord": "Scepter", "asa_dragonlord": "Staff", "hancer_kor": "Fang"}
YAKIN = {"mage": 0.014, "priest": 0.01}   # metre; Sağlıkçı'da daha uzağı asıl modelin yakasını da getirir
# Karakterin kameraya dönüşü (derece) ve sınıfın arka ışığı.
YON = {"insan_warrior": 14, "elf_warrior": 14, "insan_rogue": 0, "elf_rogue": 12, "insan_mage": 10, "elf_mage": 10, "insan_priest": 10, "elf_priest": 10}
ARKA = {"warrior": (1.0, 0.30, 0.12), "rogue": (0.42, 0.85, 0.66), "mage": (0.30, 0.48, 1.0), "priest": (1.0, 0.72, 0.30)}


def oku(klasor, no, p):
    ham = open(f"{klasor}/{no}.bin", "rb").read()
    k = np.frombuffer(ham, "<f4", p["kose"] * 8).reshape(-1, 8)
    u = np.frombuffer(ham, "<i4", p["ucgen"] * 3, p["kose"] * 32).reshape(-1, 3)
    # Godot (y yukarı, sağ el, saat yönü yüz) → Blender (z yukarı, ters yön yüz)
    cev = lambda a: np.stack([a[:, 0], -a[:, 2], a[:, 1]], 1)
    return cev(k[:, 0:3]), np.stack([k[:, 6], 1 - k[:, 7]], 1), u[:, ::-1]


def mesh_kur(ad, konum, uv, ucgen):
    """Oyunun az üçgenli örgüsü: doku dikişlerinde ayrılan köşeler birleşir, yüzey bir kat yumuşatılır."""
    m = bpy.data.meshes.new(ad)
    m.from_pydata(konum.tolist(), [], ucgen.tolist())
    kat = m.uv_layers.new(name="UV")
    dizi = np.empty(len(m.loops), np.int32)
    m.loops.foreach_get("vertex_index", dizi)
    kat.data.foreach_set("uv", uv[dizi].astype(np.float32).ravel())
    bm = bmesh.new()
    bm.from_mesh(m)
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=0.0002)
    bm.to_mesh(m)
    m.polygons.foreach_set("use_smooth", [True] * len(m.polygons))
    o = bpy.data.objects.new(ad, m)
    bpy.context.collection.objects.link(o)
    y = o.modifiers.new("yumusat", "SUBSURF")
    y.levels = y.render_levels = 1
    y.boundary_smooth = "PRESERVE_CORNERS"
    return o


def benzerlik(p, q):
    """p noktalarını q noktalarına götüren en iyi ölçek, dönme, öteleme (Umeyama)."""
    pm, qm = p.mean(0), q.mean(0)
    U, S, Vt = np.linalg.svd((q - qm).T @ (p - pm))
    D = np.diag([1, 1, np.sign(np.linalg.det(U @ Vt))])
    r = U @ D @ Vt
    s = (S * np.diag(D)).sum() / ((p - pm) ** 2).sum()
    return s, r, qm - s * r @ pm


def matris(s, r, t):
    m = np.eye(4)
    m[:3, :3], m[:3, 3] = s * r, t
    return Matrix(m.tolist())


def agac_kur(noktalar):
    a = KDTree(len(noktalar))
    for i, p in enumerate(noktalar):
        a.insert(p, i)
    a.balance()
    return a


def oturt(asil, hedef):
    """Asıl silahı oyundaki silahın üstüne getirir: temel eksenlerden dört başlangıç, ICP, en iyisi. (matris, uzaklık)"""
    agac = agac_kur(hedef)
    ornek = asil[np.random.default_rng(1).choice(len(asil), min(600, len(asil)), False)]
    en_iyi = None
    for s, r, t in eksenler(asil, hedef):
        for _ in range(30):
            b = [agac.find(p) for p in s * (ornek @ r.T) + t]
            s, r, t = benzerlik(ornek, np.array([x[0] for x in b]))
        h = np.mean([x[2] for x in b])
        if en_iyi is None or h < en_iyi[0]:
            en_iyi = (h, s, r, t)
    print(f"  silah oturdu: ortalama uzaklık {en_iyi[0] * 1000:.1f} mm, ölçek {en_iyi[1]:.3f}")
    return matris(*en_iyi[1:]), en_iyi[0]


def eksenler(asil, hedef):
    """Uzun ve yassı parça (silah) için dört başlangıç: temel eksenler üst üste, iki yönün işaretleri denenir."""
    def eksen(a):
        _, v = np.linalg.eigh(np.cov((a - a.mean(0)).T))
        v = v[:, ::-1]
        v[:, 2] = np.cross(v[:, 0], v[:, 1])
        return a.mean(0), v
    (oa, va), (oh, vh) = eksen(asil), eksen(hedef)
    s = np.ptp((hedef - oh) @ vh, 0)[0] / np.ptp((asil - oa) @ va, 0)[0]
    for x, y in ((1, 1), (1, -1), (-1, 1), (-1, -1)):
        r = vh @ np.diag([x, y, x * y]) @ va.T
        yield s, r, oh - s * r @ oa


def doku(ag, yol, renk):
    n = ag.nodes.new("ShaderNodeTexImage")
    n.image = bpy.data.images.load(yol, check_existing=True)
    n.image.colorspace_settings.name = "sRGB" if renk else "Non-Color"
    n.interpolation = "Cubic"
    return n


# Asanın dokusu açık turuncu kemiktir: öbür silahların ayarıyla bütün sap kor sanılıp parlar. Yalnız gözündeki ateş yansın.
SILAH_AYARI = {"asa_dragonlord": dict(koyu=1.7, kor_alt=0.8, ton_ayari=(0.525, 0.85, 0.5))}


def malzeme(ad, renk, normal, puruz, metal, orm=None, silah=False, ten=False, koyu=None, kor_alt=None, ton_ayari=None):
    m = bpy.data.materials.new(ad)
    m.use_nodes = True
    ag = m.node_tree
    b = ag.nodes["Principled BSDF"]
    bag = ag.links.new

    def hesap(tur, a, c, sinir=True):
        n = ag.nodes.new("ShaderNodeMath")
        n.operation, n.use_clamp = tur, sinir
        for i, x in enumerate((a, c)):
            if isinstance(x, (int, float)):
                n.inputs[i].default_value = x
            else:
                bag(x, n.inputs[i])
        return n.outputs[0]

    def gecis(x, a, c):
        n = ag.nodes.new("ShaderNodeMapRange")
        n.interpolation_type = "SMOOTHSTEP"
        bag(x, n.inputs["Value"])
        n.inputs["From Min"].default_value, n.inputs["From Max"].default_value = a, c
        return n.outputs[0]

    ham = doku(ag, renk, True)
    r = ag.nodes.new("ShaderNodeGamma")   # Tripo dokusu ışığı boyalı ve soluk gelir: koyulaşır, doygunlaşır
    r.inputs["Gamma"].default_value = koyu or (1.25 if silah else 1.0 if ten else 1.2)
    bag(ham.outputs[0], r.inputs["Color"])
    if ton_ayari:   # ton (0,5 değişmez), doygunluk, parlaklık
        h = ag.nodes.new("ShaderNodeHueSaturation")
        for g, x in zip(("Hue", "Saturation", "Value"), ton_ayari):
            h.inputs[g].default_value = x
        bag(r.outputs[0], h.inputs["Color"])
        r = h
    ayir = ag.nodes.new("ShaderNodeSeparateColor")
    ayir.mode = "HSV"
    bag(ham.outputs[0], ayir.inputs[0])
    ton, doygun, parlak = ayir.outputs
    # Kor: turuncu-sarı (ton 0-0,16), doygun ve parlak yer kendi ışığını verir.
    kor = hesap("MULTIPLY", gecis(doygun, 0.62, 0.9), gecis(parlak, kor_alt or (0.32 if silah else 0.45), 0.95))
    kor = hesap("MULTIPLY", kor, gecis(ton, 0.008 if silah else 0.022, 0.045))
    if not ten:
        bag(ham.outputs[0], b.inputs["Emission Color"])
        bag(hesap("MULTIPLY", kor, 2.6 if silah else 2.2, False), b.inputs["Emission Strength"])
    bag(r.outputs[0], b.inputs["Base Color"])
    if orm:
        o = doku(ag, orm, False)
        s = ag.nodes.new("ShaderNodeSeparateColor")
        bag(o.outputs[0], s.inputs[0])
        p_cikis, m_cikis = s.outputs[1], s.outputs[2]
        ao = ag.nodes.new("ShaderNodeMix")
        ao.data_type, ao.blend_type = "RGBA", "MULTIPLY"
        ao.inputs["Factor"].default_value = 0.6
        bag(r.outputs[0], ao.inputs["A"])
        bag(s.outputs[0], ao.inputs["B"])
        bag(ao.outputs["Result"], b.inputs["Base Color"])
    elif puruz:
        p_cikis, m_cikis = doku(ag, puruz, False).outputs[0], doku(ag, metal, False).outputs[0]
    else:
        p_cikis = m_cikis = None
        b.inputs["Roughness"].default_value = 0.4
    if p_cikis:
        bag(hesap("MULTIPLY", p_cikis, 0.85), b.inputs["Roughness"])
        bag(m_cikis, b.inputs["Metallic"])
    if normal:
        n = ag.nodes.new("ShaderNodeNormalMap")
        n.inputs["Strength"].default_value = 1.0
        bag(doku(ag, normal, False).outputs[0], n.inputs["Color"])
        bag(n.outputs[0], b.inputs["Normal"])
    if ten:   # yüz: metal yok, en az yarı mat
        for ad in ("Metallic", "Roughness"):
            for l in list(b.inputs[ad].links):
                ag.links.remove(l)
        b.inputs["Metallic"].default_value, b.inputs["Roughness"].default_value = 0, 0.55
        b.inputs["Subsurface Weight"].default_value = 0.12
        b.inputs["Subsurface Radius"].default_value = (0.012, 0.004, 0.002)
        b.inputs["Subsurface Scale"].default_value = 1.0
    return m


def eldiven():
    m = bpy.data.materials.new("eldiven")
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value, b.inputs["Roughness"].default_value = (0.012, 0.011, 0.014, 1), 0.5
    return m


def bogaz(konum, bas):
    """İnsan Büyücü'nün boynu oyunda sakalın altında testere dişi gibi biter, yakanın içi boştur: yakın çekimde görünmesin diye
    boyna koyu kumaştan dik bir boğazlık giydirilir."""
    alt = konum[:, 2].min()
    bm = bmesh.new()
    bm.from_mesh(bas.data)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.z < alt + 0.053], context="VERTS")   # sakalın altından sarkan dişler
    bm.to_mesh(bas.data)
    x, y = konum[konum[:, 2] < alt + 0.03][:, :2].mean(0)
    kesit = [(-0.03, 0.056), (0.0, 0.054), (0.03, 0.0535), (0.062, 0.054), (0.076, 0.0545), (0.081, 0.053), (0.079, 0.05), (0.04, 0.048)]
    n = 72
    kose = [(x + r * math.cos(a), y + 0.04 - 0.46 * z + 1.06 * r * math.sin(a), alt + z + 0.006 * math.sin(a) * (z > 0.04) + 0.0012 * math.sin(3 * a + 90 * z))
            for z, r in kesit for a in (2 * math.pi * i / n for i in range(n))]
    m = bpy.data.meshes.new("bogaz")
    m.from_pydata(kose, [], [(h * n + i, h * n + (i + 1) % n, (h + 1) * n + (i + 1) % n, (h + 1) * n + i) for h in range(len(kesit) - 1) for i in range(n)])
    m.shade_smooth()
    o = bpy.data.objects.new("bogaz", m)
    bpy.context.collection.objects.link(o)
    mat = eldiven()
    b = mat.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value, b.inputs["Roughness"].default_value = (0.009, 0.007, 0.009, 1), 0.7
    m.materials.append(mat)
    return o


def fbx_ac(klasor):
    """Klasördeki asıl modeli açar: (nesne, köşeler, malzeme). Yoksa None."""
    fbx = glob.glob(f"{ASILLAR}/{klasor}/*.fbx") if ASILLAR != "-" else []
    if not fbx:
        return None
    once = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=fbx[0])
    o = next(o for o in bpy.data.objects if o not in once and o.type == "MESH")
    bpy.context.view_layer.update()
    o.data.transform(o.matrix_world)
    o.parent = None
    o.matrix_world = Matrix.Identity(4)
    k = np.empty(len(o.data.vertices) * 3, np.float32)
    o.data.vertices.foreach_get("co", k)
    return o, k.reshape(-1, 3).astype(float), glob.glob(fbx[0][:-4] + ".fbm")[0]


def asil_malzeme(ad, kl, **ek):
    d = lambda son: (glob.glob(f"{kl}/*_{son}.png") or [None])[0]
    return malzeme(ad, d("basecolor") or glob.glob(f"{kl}/*.png")[0], d("normal"), d("roughness"), d("metallic"), **ek)


def asil_silah(ad, hedef):
    a = fbx_ac(ASIL[ad])
    if a is None:
        return None
    o, k, kl = a
    m, hata = oturt(k, hedef)
    if hata > 0.012:
        print("  UYARI: asıl silah oturmadı, oyundaki model çiziliyor")
        bpy.data.objects.remove(o)
        return None
    o.data.transform(m)
    # Tripo'da yeniden dokulanan modelde (yay) iki doku katmanı var; kaplama "_NewUVMap" adlı olana göre çizilmiştir.
    for kat in o.data.uv_layers:
        if kat.name.endswith("_NewUVMap"):
            kat.active = kat.active_render = True
            break
    o.data.materials.clear()
    o.data.materials.append(asil_malzeme(ad, kl, silah=True, **SILAH_AYARI.get(ad, {})))
    return o


def asil_bas(sinif, konum, uv, ucgen):
    """Oyundaki başın yerine asıl modelin aynı yeri. Oyundaki örgü asıldan seyreltildiği için doku koordinatı aynıdır: köşeler
    onunla eşlenir. Oyunda görünen yüzeye YAKIN'dan yakın üçgenler kalır (kaskın içinde kalan saç oyunda başa çekilir, taşmaz)."""
    a = fbx_ac(sinif)
    if a is None:
        return None
    o, k, kl = a
    kose = np.empty(len(o.data.loops), np.int32)
    o.data.loops.foreach_get("vertex_index", kose)
    en_iyi, rng = None, np.random.default_rng(1)
    for kat in o.data.uv_layers:
        u = np.empty(len(kose) * 2, np.float32)
        kat.data.foreach_get("uv", u)
        u = u.reshape(-1, 2)
        agac = agac_kur(np.pad(u[::3], ((0, 0), (0, 1))).tolist())
        es = [agac.find((*x, 0)) for x in uv]
        p = k[kose[[e[1] * 3 for e in es]]]
        yakin = np.flatnonzero(np.array([e[2] for e in es]) < 0.004)
        for _ in range(1500):   # RANSAC: dikişte yanlış parçaya düşen köşeler çoktur
            sec = rng.choice(yakin, 4, False)
            s, r, t = benzerlik(p[sec], konum[sec])
            if not 1.5 < s * np.ptp(k[:, 2]) < 2.2:
                continue
            uyan = np.linalg.norm(s * p[yakin] @ r.T + t - konum[yakin], axis=1) < 0.012
            if en_iyi is None or uyan.sum() > en_iyi[0]:
                en_iyi = uyan.sum(), len(yakin), p, yakin[uyan], kat.name
    uyan, hepsi, p, sec, kat = en_iyi
    s, r, t = benzerlik(p[sec], konum[sec])
    # İnce ayar: oyundaki köşeler asıl yüzeye en yakın noktaya çekilir (en iyi %60'ı; yakaya ve kaska çekilenler dışarıda).
    asil = BVHTree.FromObject(o, bpy.context.evaluated_depsgraph_get())
    for _ in range(20):
        ters = ((konum - t) @ r) / s
        b = [asil.find_nearest(x) for x in ters]
        d = np.array([x[3] for x in b]) * s
        sec = np.argsort(d)[:int(len(d) * 0.6)]
        s, r, t = benzerlik(np.array([b[i][0] for i in sec]), konum[sec])
    print(f"  baş oturdu: {uyan}/{hepsi} eşleşme, ortalama uzaklık {d[sec].mean() * 1000:.1f} mm, ölçek {s:.3f}")
    o.data.uv_layers.active = o.data.uv_layers[kat]
    o.data.uv_layers[kat].active_render = True
    if d[sec].mean() > 0.004:
        print("  UYARI: asıl baş oturmadı, oyundaki model çiziliyor")
        bpy.data.objects.remove(o)
        return None
    o.data.transform(matris(s, r, t))
    yuzey = BVHTree.FromPolygons(konum.tolist(), ucgen.tolist())
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if yuzey.find_nearest(v.co, YAKIN[sinif])[0] is None], context="VERTS")
    # Kesimden artan kopuk kırıntılar (kulak ve boyun çevresinde havada duran sivri parçalar) atılır.
    kalan, kirinti = set(bm.verts), []
    while kalan:
        ada, sira = set(), [kalan.pop()]
        while sira:
            v = sira.pop()
            ada.add(v)
            for e in v.link_edges:
                w = e.other_vert(v)
                if w in kalan:
                    kalan.discard(w)
                    sira.append(w)
        if len(ada) < 0.01 * len(bm.verts):
            kirinti += ada
    bmesh.ops.delete(bm, geom=kirinti, context="VERTS")
    bm.to_mesh(o.data)
    o.data.materials.clear()
    o.data.materials.append(asil_malzeme("bas", kl, ten=True))
    return o


def alan(ad, yer, hedef, boy, guc, renk):
    l = bpy.data.lights.new(ad, "AREA")
    l.shape, l.size, l.energy, l.color = "DISK", boy, guc, renk
    o = bpy.data.objects.new(ad, l)
    o.location = yer
    o.rotation_euler = (Vector(hedef) - Vector(yer)).to_track_quat("-Z", "Y").to_euler()
    bpy.context.collection.objects.link(o)


def ciz(klasor, ad):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sahne = bpy.context.scene
    kimlik = "_".join(ad.split("_")[:2])
    don = Matrix.Rotation(math.radians(float(SECENEK.get("yon", YON[kimlik]))), 4, "Z")
    parcalar, hepsi = json.load(open(f"{klasor}/model.json")), []
    for no, p in enumerate(parcalar):
        konum, uv, ucgen = oku(klasor, no, p)
        silah_adi = next((s for s in p["yol"].split("/") if s in ASIL), None)
        o = asil_silah(silah_adi, konum) if silah_adi else None
        if p["ad"].startswith("Govde") and kimlik.startswith("insan"):
            o = asil_bas(kimlik.split("_")[1], konum, uv, ucgen)
            if o and kimlik == "insan_mage":
                bogaz(konum, o).matrix_world = don
            if o:   # asıl başın açık kaldığı yerleri (alın, boyun) 4 mm içeriden oyundaki baş kapatır
                ic, d = mesh_kur("ic_bas", konum, uv, ucgen), p["doku"]
                ic.data.materials.append(malzeme("ic_bas", d["albedo_tex"], d.get("normal_tex"), None, None, orm=d["orm_tex"], ten=True))
                sis = ic.modifiers.new("ice", "DISPLACE")
                sis.strength, sis.mid_level = -0.004, 0
                ic.matrix_world = don
        if o is None:
            o = mesh_kur(p["ad"], konum, uv, ucgen)
            d = p["doku"]
            if not d:
                o.data.materials.append(eldiven())
            else:
                o.data.materials.append(malzeme(p["ad"] + str(no), d["albedo_tex"], d.get("normal_tex"), None, None, orm=d["orm_tex"],
                                                silah="Silah" in p["yol"], ten=p["ad"].startswith("Govde")))
        o.matrix_world = don @ o.matrix_world
        bpy.context.view_layer.update()
        k = np.empty(len(o.data.vertices) * 3, np.float32)
        o.data.vertices.foreach_get("co", k)
        w = np.array(o.matrix_world)
        hepsi.append(k.reshape(-1, 3) @ w[:3, :3].T + w[:3, 3])
    k = np.concatenate(hepsi)
    alt, ust = k.min(0), k.max(0)
    yer = bpy.data.meshes.new("yer")
    yer.from_pydata([(-4, -4, 0), (4, -4, 0), (4, 4, 0), (-4, 4, 0)], [], [(0, 1, 2, 3)])
    y = bpy.data.objects.new("yer", yer)
    y.location.z = alt[2]
    y.is_shadow_catcher = True
    bpy.context.collection.objects.link(y)

    # Kamera: 85 mm, göğüs altından hafif yukarı bakar; bütün köşeler kareye sığacak kadar geniş çizilir.
    kam = bpy.data.cameras.new("kam")
    kam.lens, kam.sensor_width, kam.sensor_height, kam.sensor_fit = 85, 36, 36, "VERTICAL"
    ko = bpy.data.objects.new("kam", kam)
    ko.location = (0, -7.6, 0.95)
    ko.rotation_euler = (math.radians(90), 0, 0)
    bpy.context.collection.objects.link(ko)
    sahne.camera = ko
    derin = k[:, 1] + 7.6
    px, pz = k[:, 0] / derin, (k[:, 2] - 0.95) / derin
    pay = 0.012
    x0, x1, z0, z1 = px.min() - pay, px.max() + pay, pz.min() - 0.02, pz.max() + pay
    # Kadraj: her karakter aynı ölçekte (2,3 m = tam boy) çizilir, kare içeriğe göre kesilir.
    birim = BOY / (2.3 / 7.6)
    sahne.render.resolution_x, sahne.render.resolution_y = round((x1 - x0) * birim), round((z1 - z0) * birim)
    kam.lens = 36 / (z1 - z0)
    kam.shift_x, kam.shift_y = (x0 + x1) / 2 / (z1 - z0), (z0 + z1) / 2 / (z1 - z0)

    arka = ARKA[kimlik.split("_")[1]]
    alan("ana", (-2.6, -3.6, 3.6), (0, 0, 1.25), 1.5, 330, (1.0, 0.93, 0.84))
    alan("dolgu", (3.2, -4.2, 1.6), (0, 0, 1.0), 3.0, 75, (0.72, 0.82, 1.0))
    alan("kenar_sol", (-2.4, 2.6, 2.6), (0, 0, 1.2), 0.9, 260, arka)
    alan("kenar_sag", (2.6, 2.2, 2.9), (0, 0, 1.3), 0.9, 340, (0.80, 0.88, 1.0))
    alan("alt", (0.3, -2.4, 0.15), (0, 0, 0.8), 1.6, 26, (1.0, 0.45, 0.18))
    dunya = bpy.data.worlds.new("dunya")
    dunya.use_nodes = True
    dunya.node_tree.nodes["Background"].inputs[0].default_value = (0.32, 0.36, 0.5, 1)
    dunya.node_tree.nodes["Background"].inputs[1].default_value = 0.2
    sahne.world = dunya

    r = sahne.render
    r.engine, r.film_transparent, r.filepath = "CYCLES", True, f"{CIKTI}/{ad}.png"
    r.image_settings.file_format, r.image_settings.color_mode, r.image_settings.color_depth = "PNG", "RGBA", "8"
    c = sahne.cycles
    c.samples, c.use_adaptive_sampling, c.adaptive_threshold = ORNEK, True, 0.04
    c.adaptive_min_samples, c.denoising_prefilter = 16, "ACCURATE"
    c.use_denoising, c.denoiser, c.sample_clamp_indirect = True, "OPENIMAGEDENOISE", 6
    c.max_bounces = 4
    sahne.view_settings.view_transform = SECENEK.get("gorunum", "Khronos PBR Neutral")
    sahne.view_settings.look = SECENEK.get("look", "None")
    sahne.view_settings.exposure = float(SECENEK.get("poz", 0.35))
    if "yalniz-maske" not in SECENEK:
        bpy.ops.render.render(write_still=True)
    # Yalnız gövdenin örtüsü: resimler.py gölgeyi bununla ayırır, kenarını yumuşatır.
    y.hide_render = True
    c.samples, c.use_adaptive_sampling, c.use_denoising, c.max_bounces = 16, False, False, 0
    r.filepath = f"{CIKTI}/{ad}_maske.png"
    bpy.ops.render.render(write_still=True)
    print(ad, r.resolution_x, r.resolution_y)


os.makedirs(CIKTI, exist_ok=True)
for ad in ADLAR or sorted(os.listdir(KAYNAK)):
    if os.path.exists(f"{KAYNAK}/{ad}/model.json"):
        ciz(f"{KAYNAK}/{ad}", ad)
