# Tripo'nun insan dışı iskeletlerine (dört/altı ayaklı, kuş, yılan, "others") kodla klip yazar.
# Tripo bu iskeletlere yalnız yürüme (yılanda "march") verir, kuşa ve "others"a hiçbir şey vermez. Eksik olanlar
# üretilir: idle (nefes, baş/kuyruk salınımı, kanat çırpma), attack (geri çekilip öne saldırma), hit (geri sarsılma),
# hiç yürüme yoksa walk (aynı salınımlar daha hızlı ve geniş). Ölüm üretilmez.
# Buradaki attack/walk genel yedektir: türüne özgü saldırı, ölüm ve yürüme için ardından canavar_hareket.py çalıştırılır.
# canavar_rig.py çağırır (eksik klip varsa); klip adları MonsterView.AnimAdlari'ndaki adlardır.
#
# Kemik adlarına güvenilmez (Tripo'da "Left_Limb" kuyruğun altında çıkabiliyor): kemikler konumla sınıflanır.
#   gövde zinciri: kökten "baş ucuna" (en önde ve yukarıda biten kemik) giden yol. Öne eğilme/baş çevirme buna.
#   bacak: zincirde olmayan ve alt ağacı yere (boyun %12'si) inen kemik dalı. Kıpırdamaz; zincir eğilince
#     ayak yerde kalsın diye bacak kökü zincirin dönüşünün tersini alır.
#   kanat/yan uzantı: kalan dallardan yana (x) açılanlar; kendi yönünde (sağ/sol) ileri eksen etrafında çırpılır.
#   kuyruk: kalan dallardan arkada olanlar; sağa sola dalga.
#   kalan dallar (dokunaç, yaprak): küçük dalga.
# Modelin önü oyunda -Y (Blender; glTF +Z), yukarısı +Z. Kemik adları yönü güvenilir göstermez (akrepte Spine kuyruğa
# gider), o yüzden önü canavar_rig'in dondur açısından hesaplanır: içe aktarılan iskelette ön = Rz(-dondur)·(-Y).
import bpy, math
from mathutils import Vector, Quaternion

ONU = Vector((0, -1, 0))
YAN = Vector((1, 0, 0))   # bu eksen etrafında + açı: burun aşağı (öne eğilme)
UST = Vector((0, 0, 1))   # + açı: sola bakma


def _dunya(arm, b, uc=False):
    return arm.matrix_world @ (b.tail_local if uc else b.head_local)


def _alt_agac(b):
    yield b
    for c in b.children:
        yield from _alt_agac(c)


def siniflandir(arm, H, z0, yaw=0.0):
    """Kemikleri gruplara ayırır. H: dinlenme boyu (dünya), z0: en alt nokta."""
    bones = arm.data.bones
    kok = [b for b in bones if b.parent is None][0]
    uclar = {b.name: _dunya(arm, b, True) for b in bones}
    merkez = sum((_dunya(arm, b) for b in bones), Vector()) / len(bones)
    global ONU, YAN
    ONU = Vector((math.sin(math.radians(-yaw)), -math.cos(math.radians(-yaw)), 0))
    YAN = UST.cross(ONU).normalized()
    print('kod_klip on', tuple(round(c, 2) for c in ONU), flush=True)
    # baş ucu: önde ve yukarıda (yılanda baş kalkık; dört ayaklıda öne uzanan boyun)
    bas = max(bones, key=lambda b: (uclar[b.name] - merkez).dot(ONU) + (uclar[b.name].z - z0) * 0.6)
    zincir = []
    b = bas
    while b is not None and b != kok:
        zincir.append(b.name); b = b.parent
    zincir.reverse()
    zset = set(zincir)
    yer = z0 + H * 0.12
    bacak, kanat, kuyruk, diger = set(), {}, set(), set()
    genislik = max(abs((_dunya(arm, b) - merkez).dot(YAN)) for b in bones) or 1
    for b in bones:
        if b.name in zset or b == kok or (b.parent and b.parent.name not in zset and b.parent != kok):
            continue
        # b: zincirden ya da kökten ayrılan bir dalın ilk kemiği
        dal = list(_alt_agac(b))
        if any(x.name in zset for x in dal):
            continue
        uc = max(dal, key=lambda x: (uclar[x.name] - _dunya(arm, b)).length)
        yon = uclar[uc.name] - _dunya(arm, b)
        # yere inen ya da belirgin aşağı uzanan dal (örümcek bacağının Tripo kemiği ayağa kadar inmeyebilir)
        if min(min(uclar[x.name].z, _dunya(arm, x).z) for x in dal) < yer or yon.z < -H * 0.1:
            bacak.update(x.name for x in dal); continue
        yan = (uclar[uc.name] - merkez).dot(YAN)
        if abs(yon.dot(YAN)) > max(abs(yon.dot(ONU)), 0.25 * yon.length) and abs(yan) > genislik * 0.35:
            isaret = 1 if yan > 0 else -1
            for x in dal: kanat[x.name] = isaret
        elif (uclar[uc.name] - merkez).dot(ONU) < 0:
            kuyruk.update(x.name for x in dal)
        else:
            diger.update(x.name for x in dal)
    return kok.name, zincir, bacak, kanat, kuyruk, diger


def _derinlik(b):
    d = 0
    while b.parent is not None:
        d += 1; b = b.parent
    return d


def _yerel(arm, b, eksen, aci):
    # dünya eksenini kemiğin dinlenme uzayına çevirip o eksen etrafında dönüş
    a = arm.matrix_world.to_3x3().normalized().inverted() @ eksen
    a = b.matrix_local.to_3x3().normalized().inverted() @ a
    return Quaternion(a.normalized(), aci)


def klip_yaz(arm, ad, sure, ornek, H, gruplar, uc_kanat):
    """ornek(t) -> dict: egil (zincirin toplam öne eğilmesi, derece), bak (baş çevirme), kuyruk, kanat, dal, ileri (H oranı)."""
    kok, zincir, bacak, kanat, kuyruk, diger = gruplar
    sc = bpy.context.scene
    fps = sc.render.fps
    act = bpy.data.actions.new(ad); act.use_fake_user = True
    arm.animation_data_create(); arm.animation_data.action = act
    bones = arm.data.bones
    pb = arm.pose.bones
    for p in pb:
        p.rotation_mode = 'QUATERNION'
    n = max(len(zincir), 1)
    zsira = {z: i for i, z in enumerate(zincir)}
    son = int(round(sure * fps))
    for f in range(0, son + 1, 2 if son > 20 else 1):
        t = f / fps
        v = ornek(t)
        zt_egil = {}   # zincirde bu kemiğe kadar birikmiş eğilme/bakma (bacak kökü tersini alır)
        for p in pb:
            p.rotation_quaternion = Quaternion(); p.location = Vector()
        birik_e, birik_b = 0.0, 0.0
        for z in zincir:
            i = zsira[z]
            e = math.radians(v.get('egil', 0)) / n
            # bakma başa yakın kemiklerde
            bk = math.radians(v.get('bak', 0)) * (2 * (i + 1) / (n * (n + 1)))
            pb[z].rotation_quaternion = _yerel(arm, bones[z], UST, bk) @ _yerel(arm, bones[z], YAN, e)
            birik_e += e; birik_b += bk
            zt_egil[z] = (birik_e, birik_b)
        for nm in bacak:
            b = bones[nm]
            if b.parent and b.parent.name in zt_egil:
                e, bk = zt_egil[b.parent.name]
                pb[nm].rotation_quaternion = _yerel(arm, b, YAN, -e) @ _yerel(arm, b, UST, -bk)
        for nm, isaret in kanat.items():
            b = bones[nm]
            d = _derinlik(b)
            pb[nm].rotation_quaternion = _yerel(arm, b, ONU, -isaret * math.radians(v.get('kanat', 0)) * (1 if d <= uc_kanat.get(nm, d) else 0.5))
        for nm in kuyruk:
            b = bones[nm]
            pb[nm].rotation_quaternion = _yerel(arm, b, UST, math.radians(v.get('kuyruk', 0)) * (0.6 + 0.15 * _derinlik(b)))
        for nm in diger:
            b = bones[nm]
            pb[nm].rotation_quaternion = _yerel(arm, b, YAN, math.radians(v.get('dal', 0)) * math.sin(t * 2 * math.pi / sure * 1 + _derinlik(b) * 0.8))
        ileri = v.get('ileri', 0) * H
        if ileri:
            a = arm.matrix_world.to_3x3().normalized().inverted() @ (ONU * ileri / arm.matrix_world.to_scale().x)
            pb[kok].location = bones[kok].matrix_local.to_3x3().normalized().inverted() @ a
        for p in pb:
            p.keyframe_insert('rotation_quaternion', frame=f)
            p.keyframe_insert('location', frame=f)
    arm.animation_data.action = None
    return act


def eksikleri_uret(arm, H, z0, ucan=False, yaw=0.0):
    """Eksik idle/attack/hit/walk kliplerini yazar. ucan: kanatlı (idle'da da çırpar)."""
    var = {a.name for a in bpy.data.actions}
    # Tripo hazır adları da sayılır (insan biçimlide slash/hit_to_body_01 var: dokunulmaz)
    if var & {'slash', 'cast_a_spell', 'box_01', 'bite'}: var.add('attack')
    if var & {'hit_to_body_01', 'hit_to_body_02', 'hurt'}: var.add('hit')
    if 'march' in var and 'walk' not in var:   # yılanın hazır klibi: MonsterView "walk" arar
        bpy.data.actions['march'].name = 'walk'; var.add('walk')
    gruplar = siniflandir(arm, H, z0, yaw)
    kok, zincir, bacak, kanat, kuyruk, diger = gruplar
    print('kod_klip zincir', len(zincir), 'bacak', len(bacak), 'kanat', len(kanat), 'kuyruk', len(kuyruk), 'diger', len(diger), flush=True)
    uc_kanat = {}
    T = 2 * math.pi
    kanat_bekle = 22 if ucan else 4
    if 'idle' not in var:
        s = 2.4
        klip_yaz(arm, 'idle', s, lambda t: {
            'egil': 3 * math.sin(T * t / s), 'bak': 7 * math.sin(T * t / s + 1.2),
            'kuyruk': 10 * math.sin(T * t / s), 'kanat': kanat_bekle * math.sin(T * t / s * (3 if ucan else 1)),
            'dal': 5}, H, gruplar, uc_kanat)
    if 'walk' not in var:
        s = 1.0
        klip_yaz(arm, 'walk', s, lambda t: {
            'egil': 4 * math.sin(T * t / s * 2), 'bak': 5 * math.sin(T * t / s),
            'kuyruk': 14 * math.sin(T * t / s), 'kanat': 35 * math.sin(T * t / s * 2), 'dal': 10}, H, gruplar, uc_kanat)

    def egri(t, noktalar):
        # (zaman, değer) noktaları arasında yumuşak geçiş
        for (t0, v0), (t1, v1) in zip(noktalar, noktalar[1:]):
            if t0 <= t <= t1:
                k = (t - t0) / (t1 - t0) if t1 > t0 else 1
                k = k * k * (3 - 2 * k)
                return v0 + (v1 - v0) * k
        return noktalar[-1][1]
    if 'attack' not in var:
        s = 1.0
        klip_yaz(arm, 'attack', s, lambda t: {
            'egil': egri(t, [(0, 0), (0.3, -14), (0.48, 24), (0.62, 20), (1.0, 0)]),
            'ileri': egri(t, [(0, 0), (0.3, -0.04), (0.48, 0.12), (0.62, 0.1), (1.0, 0)]),
            'kuyruk': egri(t, [(0, 0), (0.3, 18), (0.5, -14), (1.0, 0)]),
            'kanat': egri(t, [(0, 0), (0.3, 45), (0.5, -25), (1.0, 0)]),
            'dal': 14}, H, gruplar, uc_kanat)
    if 'hit' not in var:
        s = 0.5
        klip_yaz(arm, 'hit', s, lambda t: {
            'egil': egri(t, [(0, 0), (0.12, -12), (0.5, 0)]),
            'ileri': egri(t, [(0, 0), (0.12, -0.05), (0.5, 0)]),
            'bak': egri(t, [(0, 0), (0.12, 8), (0.5, 0)]),
            'kanat': egri(t, [(0, 0), (0.12, 20), (0.5, 0)]),
            'kuyruk': egri(t, [(0, 0), (0.12, -10), (0.5, 0)]), 'dal': 8}, H, gruplar, uc_kanat)
