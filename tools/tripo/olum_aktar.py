# İnsan biçimli Tripo iskeletlerine (BoneRoot/Hip/L_Thigh ...) depodaki Mixamo kliplerinden gerçek ölüm hareketi aktarır.
# Tripo'nun hazır kliplerinde yere yatan ölüm yok ("fall" havada kalıyor); eski hâlde MonsterView gövdeyi kütük gibi deviriyordu.
#   python olum_aktar.py <Canavarlar klasörü> [ad ...] [--onizleme klasör]     (pip install bpy; kredi harcamaz)
# Ayrıca --oturt <ad ...>: hazır kliplerde yere gömülen ayakları kaldırır (klip başına sabit dikey kaydırma).
import os, sys
import numpy as np
BU = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, BU)
from glb_iskelet import Glb
from canavar_hareket import Iskelet, arasi, don, arasi_kuat, eksen, onizle, I3, FPS

KOK = os.path.join(BU, '..', '..', 'mixamo')
KLIP = {   # ad: (dosya, başlangıç sn, bitiş sn, hedef süre sn). Ceset 3 sn görünür: klip 2,2 sn'yi geçmesin.
    'agir': ('canavar/tas_dev/mutant dying.fbx', 0, None, 2.2),
    'geri': ('cevik/yay_olum.fbx', 0, None, 2.0),
    # Bütün hareketi Mixamo'dan alan ağır devler (HEPSI): süre None = klibin kendi süresi.
    'idle': ('canavar/tas_dev/mutant breathing idle.fbx', 0, None, None),
    'walk': ('canavar/tas_dev/mutant walking.fbx', 0, None, None),
    'run': ('canavar/tas_dev/mutant run.fbx', 0, None, None),
    'attack': ('canavar/tas_dev/mutant punch.fbx', 0, None, None),
}
HEPSI = ['tas_dev']   # bekleme, yürüme, koşu ve yumruk da aktarılır; yürüme/koşu hızı yazdırılır (MonsterView → Yuru, Kos)
YARATIK = {
    'agir': ['ogre', 'bataklik_trolu', 'tas_golem', 'tepegoz', 'lav_titani', 'jungle_fat_warrior', 'agac_ruhu', 'kara_cam_muhafiz', 'curuk_zombi', 'iblis', 'tas_dev'],
    'geri': ['cadi', 'ork_buyucusu', 'ork_okcusu', 'ork_savascisi', 'orman_goblini', 'goblin_cekicli', 'kertenkele_adam', 'kanatli_iblis', 'ates_elementali', 'kor_sovalyesi'],
}
# Elinde uzun/büyük eşya olanlar: yere düşerken kollar gövdenin yanına iner, asa/kalkan yere saplanmaz, gövdeye koşut yatar.
KOL_IN = ['bataklik_trolu', 'cadi', 'ork_buyucusu', 'kertenkele_adam', 'iblis', 'kanatli_iblis', 'ork_savascisi', 'ates_elementali']
# Kalın kuyruklu ya da kanatlılar sırtüstü yatamaz (kuyruk cesedi havaya kaldırır): yana devrilir (derece).
YAN = {'kertenkele_adam': 75, 'kanatli_iblis': 176}   # iblis yüzüstü döner, kanatları sırtında açık kalır
ETEK = {'cadi': .1}   # cübbe eteği: en alttaki bu kadar köşe yere girebilir (yoksa ceset eteğin üstünde durur)
ESLE = {'Hips': 'Hip', 'Spine': 'Waist', 'Spine1': 'Spine01', 'Spine2': 'Spine02', 'Neck': 'NeckTwist01', 'Head': 'Head'}
for m, k in (('Left', 'L_'), ('Right', 'R_')):
    ESLE.update({m + 'Shoulder': k + 'Clavicle', m + 'Arm': k + 'Upperarm', m + 'ForeArm': k + 'Forearm', m + 'Hand': k + 'Hand',
                 m + 'UpLeg': k + 'Thigh', m + 'Leg': k + 'Calf', m + 'Foot': k + 'Foot', m + 'ToeBase': k + 'ToeBase'})
UC = {'Arm': 'ForeArm', 'ForeArm': 'Hand', 'UpLeg': 'Leg', 'Leg': 'Foot'}
C = np.array([[1, 0, 0], [0, 0, 1], [0, -1, 0.0]])   # Blender (Z yukarı, -Y ön) → glTF (Y yukarı, +Z ön)


def mixamo_oku(ad):
    """Klibin her karesinde kemiklerin dinlenmeye göre dünya dönüşü ve kalçanın yeri (kalça boyuna oranla)."""
    import bpy
    yol, bas, bit, sure = KLIP[ad]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=os.path.join(KOK, yol))
    arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
    act = arm.animation_data.action; sc = bpy.context.scene
    f0, f1 = act.frame_range; fps = sc.render.fps
    f1 = min(f1, f0 + bit * fps) if bit else f1; f0 += bas * fps
    sure = sure or (f1 - f0) / fps
    kisa = {b.name.split(':')[-1]: b.name for b in arm.data.bones}
    mw = np.array(arm.matrix_world); Rw = mw[:3, :3] / np.cbrt(np.linalg.det(mw[:3, :3]))
    din = {k: Rw @ np.array(arm.data.bones[n].matrix_local)[:3, :3] for k, n in kisa.items()}
    yer = {k: C @ (mw @ np.array(list(arm.data.bones[n].head_local) + [1]))[:3] for k, n in kisa.items()}
    n = int(round(sure * FPS)) + 1; D, h = [], []
    for i in range(n):
        f = f0 + (f1 - f0) * i / (n - 1)
        sc.frame_set(int(f), subframe=f - int(f))
        D.append({k: C @ (Rw @ np.array(arm.pose.bones[kisa[k]].matrix)[:3, :3]) @ din[k].T @ C.T for k in ESLE if k in kisa})
        h.append(C @ (mw @ np.array(arm.pose.bones[kisa['Hips']].matrix))[:3, 3])
    boy = yer['Hips'][1] - min(v[1] for v in yer.values())
    h = np.array(h); h = (h - [h[0][0], 0, h[0][2]]) / boy
    return D, h, yer


def aktar(g, veri, ad, klip='death'):
    s = Iskelet(g); D, h, yer = veri
    ix = {g.names[n]: i for i, n in enumerate(g.joints)}
    ters = {ix[t]: m for m, t in ESLE.items() if t in ix}
    A = {}
    for m, t in ESLE.items():
        for on in ('Left', 'Right'):
            if m.startswith(on) and m[len(on):] in UC and t in ix:
                u = on + UC[m[len(on):]]
                A[ix[t]] = arasi(s.p0[ix[ESLE[u]]] - s.p0[ix[t]], yer[u] - yer[m])   # yaratığın duruşu → Mixamo T-pozu
    kalca = ix['Hip']; boy = s.p0[kalca][1]
    # yere değme gövdeden ölçülür: eldeki kalkan/asa/sopa ölçüye girerse ceset onun üstünde havada kalır
    kol = {i for i in s.sira if any(k in g.names[g.joints[i]] for k in ('Forearm', 'Hand', 'Elbow', 'Thumb', 'Index', 'Mid', 'Ring', 'Pinky'))}
    ana = g.J[np.arange(len(g.J)), g.W.argmax(1)]
    gv = np.array([v for v in s.kos if ana[v] not in kol])
    n = len(D); don_, kon = [], []
    yt = .7 if klip == 'death' else 0      # ölüm dışında yatay kayma yok: canavar sunucunun verdiği yerde oynar
    zs = np.arange(n) / FPS
    for f in range(n):
        Q = np.zeros((s.n, 3, 3)); p = np.zeros((s.n, 3))
        gir = min(1.0, f / 5) if klip == 'death' else 1.0      # ilk karelerde yaratığın kendi duruşundan geçiş
        q = f / (n - 1); in_ = np.clip((q - .45) / .3, 0, 1); in_ = in_ * in_ * (3 - 2 * in_) if ad in KOL_IN and klip == 'death' else 0
        yn = np.clip((q - .42) / .34, 0, 1); yan = don(z=(YAN.get(ad, 0) if klip == 'death' else 0) * yn * yn * (3 - 2 * yn))
        for i in s.sira:
            u = s.ust[i]
            if i in ters:
                Q[i] = D[f][ters[i]] @ A.get(i, I3)
                if gir < 1: Q[i] = arasi_kuat(I3, Q[i], gir)
                Q[i] = yan @ Q[i]
                if in_ and ters[i][-3:] in ('Arm', 'and'): Q[i] = arasi_kuat(Q[i], Q[ix['Spine02']], in_)
            else: Q[i] = Q[u] if u >= 0 else D[f]['Hips'] if gir == 1 else arasi_kuat(I3, D[f]['Hips'], gir)
            p[i] = s.p0[i] if u < 0 else p[u] + Q[u] @ (s.p0[i] - s.p0[u])
        hed = s.p0[kalca] + (np.array([h[f][0] * yt, h[f][1] - 1, h[f][2] * yt])) * boy * gir
        p = p + (hed - p[kalca])
        T, R, S = s.yerel(Q, p)
        y = g.skin(s.dunya(T, R, S), g.P[gv], g.J[gv], g.W[gv])[:, 1]
        p = p + [0, -np.sort(y)[int(len(y) * ETEK.get(ad, 1 / 60))], 0]     # mesh hep yere değer: göbekli/kambur gövde gömülmez, havada kalmaz
        T, R, S = s.yerel(Q, p)
        don_.append(R); kon.append(T)
    don_ = np.array(don_); kon = np.array(kon)
    # yere değme düzeltmesinin kare kare titremesini yumuşat
    k0 = g.joints[0]; y = kon[:, k0].copy(); yp = np.pad(y, ((2, 2), (0, 0)), 'edge')
    kon[:, k0] = sum(yp[i:i + n] * w for i, w in enumerate((.1, .2, .4, .2, .1)))
    for k in range(1, n):
        t = (don_[k] * don_[k - 1]).sum(1) < 0; don_[k][t] *= -1
    if klip in ('walk', 'run'): print(ad, klip, 'hız', round(float(np.hypot(*(h[-1] - h[0])[[0, 2]])) * boy / zs[-1], 2), 'm/sn')
    g.ekle(klip, zs, {j: don_[:, j] for j in g.joints}, {k0: kon[:, k0]})


def oturt(g):
    """Hazır kliplerde tabanı yere getirir. Koşu ve düşüş dışında en alt noktanın ortancası, koşuda alt çeyreği sıfırlanır."""
    k0 = g.joints[0]; s = Iskelet(g); ters = np.linalg.inv(s.dis)[:3, :3]; rapor = []
    for a in list(g.j['animations']):
        ad = a['name']
        if ad in ('death', 'Death', 'fall'): continue
        ch, d = g.clip(ad); al = []
        for t in np.linspace(0, d, 16):
            y = g.skin(g.fk(*g.pose(ch, t)), g.P[s.kos], g.J[s.kos], g.W[s.kos])[:, 1]; al.append(np.sort(y)[len(y) // 300])
        k = -np.quantile(al, .25 if ad == 'run' else .5)
        if abs(k) < .008 * g.H: continue
        for c in a['channels']:
            if c['target'] == {'node': k0, 'path': 'translation'}:
                sm = a['samplers'][c['sampler']]; v = (g.acc(sm['output']) + (ters @ [0, k, 0])).astype(np.float32)
                while len(g.bin) % 4: g.bin += b'\0'       # çıktı birkaç klipte ortak olabilir: yenisi yazılır
                g.j['bufferViews'].append({'buffer': 0, 'byteOffset': len(g.bin), 'byteLength': v.nbytes}); g.bin += v.tobytes()
                g.j['accessors'].append({'bufferView': len(g.j['bufferViews']) - 1, 'componentType': 5126, 'count': len(v), 'type': 'VEC3'})
                sm['output'] = len(g.j['accessors']) - 1
                rapor.append(f'{ad} {k / g.H * 100:+.0f}%'); break
        else: raise SystemExit(f'{ad}: kökte konum kanalı yok')
    return rapor


if __name__ == '__main__':
    a = sys.argv[1:]; on = None; kok = a.pop(0)
    if '--onizleme' in a: k = a.index('--onizleme'); on = a[k + 1]; del a[k:k + 2]
    yalniz = '--oturt' in a
    if yalniz: a.remove('--oturt')
    veri = {}
    for tur, adlar in YARATIK.items():
        for ad in adlar:
            if a and ad not in a: continue
            g = Glb(os.path.join(kok, ad + '.glb'))
            if not yalniz:
                if tur not in veri: veri[tur] = mixamo_oku(tur)
                aktar(g, veri[tur], ad)
                for k in ('idle', 'walk', 'run', 'attack') if ad in HEPSI else ():
                    aktar(g, mixamo_oku(k), ad, k)
            r = oturt(g); g.kaydet(os.path.join(kok, ad + '.glb'))
            g.genis = g.H * 1.15
            if on: onizle(g, on, ad, ['idle', 'walk', 'run', 'attack', 'death'] if ad in HEPSI else ['death'])
            print(ad, tur, r, flush=True)
    for ad in [x for x in a if not any(x in v for v in YARATIK.values())]:   # insan biçimli olmayan: yalnız ayakları oturt
        g = Glb(os.path.join(kok, ad + '.glb')); print(ad, oturt(g)); g.kaydet(os.path.join(kok, ad + '.glb'))
