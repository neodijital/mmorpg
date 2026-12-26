# İnsan biçimli Tripo iskeletlerine (BoneRoot/Hip/L_Thigh ...) depodaki Mixamo kliplerinden gerçek ölüm hareketi aktarır.
# Tripo'nun hazır kliplerinde yere yatan ölüm yok ("fall" havada kalıyor); eski hâlde MonsterView gövdeyi kütük gibi deviriyordu.
#   python olum_aktar.py <Canavarlar klasörü> [ad ...] [--onizleme klasör]     (pip install bpy; kredi harcamaz)
# Ayrıca --oturt <ad ...>: hazır kliplerde yere gömülen ayakları kaldırır (klip başına sabit dikey kaydırma).
import os, sys
import numpy as np
BU = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, BU)
from glb_iskelet import Glb, m2q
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
    # Silahlı insansıların vuruşları (silah MonsterView'da sağ ele takılır).
    'kesik': ('cevik/kesik.fbx', 1.0, 2.4, None),
    'savurma': ('saglikci/savurma.fbx', .5, 1.9, None),
    'yarma': ('savasci/yarma.fbx', .4, 1.75, None),
    'yay_atis': ('cevik/yay_atis.fbx', 0, None, 1.25),
    'tek_el': ('buyucu/tek_el.fbx', .35, 1.75, None),
    'iki_el': ('buyucu/iki_el.fbx', .45, 1.85, None),
    'guclu_darbe': ('savasci/guclu_darbe.fbx', .35, 1.75, None),
}
DEV = {k: k for k in ('idle', 'walk', 'run', 'attack')}
# Ölüm dışında Mixamo'dan gelen klipler: yaratık → {klip adı: KLIP}. Yürüme/koşu hızı yazdırılır (MonsterView → Yuru, Kos).
def _ikili(a, b): return {'attack': a, 'attack2': b}      # iki ayrı vuruş: MonsterView rastgele birini oynatır


HEPSI = {'tas_dev': {**DEV, 'attack2': 'yarma'}, 'gulyabani': {**{k: v for k, v in DEV.items() if k != 'run'}, 'attack2': 'savurma'},
         'lav_golemi': {**DEV, 'attack2': 'yarma'},
         'haydut': _ikili('kesik', 'savurma'), 'haydut_reisi': _ikili('guclu_darbe', 'yarma'), 'ustabasi': _ikili('yarma', 'guclu_darbe'),
         'goblin': {**_ikili('savurma', 'kesik'), 'attack_yay': 'yay_atis', 'attack_asa': 'tek_el'}, 'kertenkele': _ikili('attack', 'savurma'),
         'tepegoz': _ikili('guclu_darbe', 'yarma'), 'kor_sovalyesi': _ikili('guclu_darbe', 'kesik'), 'mezar_krali': _ikili('guclu_darbe', 'yarma'), 'ork_savascisi': _ikili('guclu_darbe', 'kesik'),
         'iblis': _ikili('guclu_darbe', 'tek_el'), 'kanatli_iblis': _ikili('savurma', 'kesik'), 'kara_cam_muhafiz': _ikili('attack', 'savurma'),
         'bataklik_trolu': _ikili('guclu_darbe', 'yarma'), 'ork_okcusu': {'attack': 'yay_atis'},
         **{k: _ikili('tek_el', 'iki_el') for k in ('cadi', 'ork_buyucusu', 'ates_elementali')},
         **{k: _ikili('attack', 'yarma') for k in ('agac_ruhu', 'curuk_zombi', 'jungle_fat_warrior', 'lav_titani', 'ogre', 'tas_golem')}}
# Tripo'nun 5-7 saniyelik hazır vuruşları oyunda 1,3 sn'ye sıkıştırılıyordu (kopuk, titrek görünüyordu): artık atılır.
ESKI_VURUS = ('slash', 'cast_a_spell', 'box_01', 'fall')
YARATIK = {
    'agir': ['ogre', 'bataklik_trolu', 'tas_golem', 'tepegoz', 'lav_titani', 'jungle_fat_warrior', 'agac_ruhu', 'kara_cam_muhafiz', 'curuk_zombi', 'iblis', 'tas_dev', 'gulyabani', 'ustabasi', 'lav_golemi'],
    'geri': ['cadi', 'ork_buyucusu', 'ork_okcusu', 'ork_savascisi', 'kanatli_iblis', 'ates_elementali', 'kor_sovalyesi', 'mezar_krali',
             'haydut', 'haydut_reisi', 'goblin', 'kertenkele'],
}
# Elinde uzun/büyük eşya olanlar: yere düşerken kollar gövdenin yanına iner, asa/kalkan yere saplanmaz, gövdeye koşut yatar.
KOL_IN = ['bataklik_trolu', 'cadi', 'ork_buyucusu', 'iblis', 'kanatli_iblis', 'ork_savascisi', 'ates_elementali']
# Kalın kuyruklu ya da kanatlılar sırtüstü yatamaz (kuyruk cesedi havaya kaldırır): yana devrilir (derece).
YAN = {'kertenkele_adam': 75, 'kertenkele': 176, 'kanatli_iblis': 176}   # iblis yüzüstü döner, kanatları sırtında açık kalır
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
    (bpy.ops.import_scene.gltf if yol.endswith('.glb') else bpy.ops.import_scene.fbx)(filepath=os.path.join(KOK, yol))
    arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
    act = max(bpy.data.actions, key=lambda x: x.frame_range[1] - x.frame_range[0]); arm.animation_data.action = act; sc = bpy.context.scene
    f0, f1 = act.frame_range; fps = sc.render.fps
    f1 = min(f1, f0 + bit * fps) if bit else f1; f0 += bas * fps
    sure = sure or (f1 - f0) / fps
    kisa = {b.name.split(':')[-1].removeprefix('mixamorig_'): b.name for b in arm.data.bones}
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
    kalca = ix[ESLE['Hips']]; boy = s.p0[kalca][1]
    # yere değme gövdeden ölçülür: eldeki kalkan/asa/sopa ölçüye girerse ceset onun üstünde havada kalır
    kol = {i for i in s.sira if any(k in g.names[g.joints[i]] for k in ('Forearm', 'Hand', 'Elbow', 'Thumb', 'Index', 'Mid', 'Ring', 'Pinky', 'Kuyruk'))}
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
                if in_ and ters[i][-3:] in ('Arm', 'and'): Q[i] = arasi_kuat(Q[i], Q[ix[ESLE['Spine2']]], in_)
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


def kuyruk_yaz(g):
    """canavar_rig.py --kuyruk ile eklenen Kuyruk1..n kemikleri: yürürken adımla, beklerken yavaşça salınır, vuruşta savrulur.
    Her karede kuyruk yere girmeyecek kadar kaldırılır; ölümde gövdenin arkasına yere serilir. Ayaklar oturtulduktan SONRA."""
    kem = [n for n in g.joints if g.names[n].startswith('Kuyruk')]
    if not kem: return
    s = Iskelet(g); ix = {n: i for i, n in enumerate(g.joints)}; n = len(kem); no = [ix[k] for k in kem]
    P0 = s.R0[s.ust[no[0]]]; uz = s.p0[no]; uc = uz[-1] + (uz[-1] - uz[-2]); hat = np.vstack([uz, uc])   # dinlenmedeki orta çizgi
    kalin = np.linspace(.07, .02, n + 1) * g.H
    def cizgi(M, yon):
        """Kuyruğun dünyadaki noktaları (yon: kemik başına göreli dönüş)."""
        kok = M[g.par[kem[0]]]; R = kok[:3, :3] / np.cbrt(np.linalg.det(kok[:3, :3])) @ P0.T
        p = [(M @ np.array([[0, 0, 0, 1.0]]).T)[kem[0], :3, 0]]; Q = R
        for m in range(n): Q = Q @ yon[m]; p.append(p[-1] + Q @ (hat[m + 1] - hat[m]))
        return np.array(p)
    acilar = np.arange(-150, 100, 3)
    for a in g.j['animations']:
        ad = a['name']; ch, d = g.clip(ad); zs = np.arange(int(round(d * FPS)) + 1) / FPS
        # genlik (kemik başına derece), dalga sayısı (klip boyunca)
        gen, tur = {'idle': (5, max(1, round(d / 3.2))), 'walk': (9, max(1, round(d / 1.2))), 'run': (11, max(1, round(d / .7))), 'attack': (16, 1)}.get(ad, (7, 1))
        sal, kal = [], []
        for t in zs:
            zarf = np.sin(np.pi * t / d) if ad not in ('idle', 'walk', 'run') else 1
            sal.append([gen * zarf * np.array([.25 * np.cos(2 * f), np.sin(f)]) for f in (2 * np.pi * tur * t / d - m * .9 for m in range(n))])
            M = g.fk(*g.pose(ch, t)); ser = ad == 'death' and t > .45 * d; en = None
            for q in acilar:
                y = cizgi(M, [don(x=sal[-1][m][0] + q / n, y=sal[-1][m][1]) for m in range(n)])[:, 1] - kalin
                puan = 40 * max(0, -y[1:].min()) / g.H + (y.mean() / g.H * 3 if ser else abs(q) / 90)
                if en is None or puan < en[0]: en = (puan, q)
            kal.append(en[1])
        # döngülü kliplerde sar, diğerlerinde uçları uzat; açı sıçramasın
        kal = np.array(kal, float); pad = np.pad(kal, 6, 'wrap' if ad in ('idle', 'walk', 'run') else 'edge'); w = np.hanning(15)[1:-1]
        kal = np.convolve(pad, w / w.sum(), 'valid'); donus = {}
        for m, nd in enumerate(kem):
            Pm = s.R0[s.ust[no[m]]]; L0 = Pm.T @ s.R0[no[m]]
            q = np.array([m2q(Pm.T @ don(x=sal[i][m][0] + kal[i] / n, y=sal[i][m][1]) @ Pm @ L0) for i in range(len(zs))])
            for k in range(1, len(q)):
                if q[k] @ q[k - 1] < 0: q[k] *= -1
            donus[nd] = q
        # kuyruğun eski (sabit) kanalları atılır, yenileri aynı klibe eklenir
        a['channels'] = [c for c in a['channels'] if c['target']['node'] not in kem]
        eski = [(c, a['samplers'][c['sampler']]) for c in a['channels']]
        g.ekle('_kuyruk', zs, donus); y = g.j['animations'].pop()
        a['samplers'] = [x for _, x in eski]
        for i, (c, _) in enumerate(eski): c['sampler'] = i
        for c in y['channels']: a['channels'].append({'sampler': c['sampler'] + len(eski), 'target': c['target']})
        a['samplers'] += y['samplers']


def oturt(g):
    """Hazır kliplerde tabanı yere getirir. Koşu ve düşüş dışında en alt noktanın ortancası, koşuda alt çeyreği sıfırlanır."""
    k0 = g.joints[0]; s = Iskelet(g); ters = np.linalg.inv(s.dis)[:3, :3]; rapor = []
    ana = g.J[np.arange(len(g.J)), g.W.argmax(1)]; kq = [i for i, n in enumerate(g.joints) if g.names[n].startswith('Kuyruk')]
    kos = s.kos[~np.isin(ana[s.kos], kq)]      # kuyruk ölçüye girmez, kuyruk_yaz ayrıca kaldırır
    for a in list(g.j['animations']):
        ad = a['name']
        if ad in ('death', 'Death', 'fall'): continue
        ch, d = g.clip(ad); al = []
        for t in np.linspace(0, d, 16):
            y = g.skin(g.fk(*g.pose(ch, t)), g.P[kos], g.J[kos], g.W[kos])[:, 1]; al.append(np.sort(y)[len(y) // 300])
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
    veri, kaynaklar = {}, {}
    for tur, adlar in YARATIK.items():
        for ad in adlar:
            if a and ad not in a: continue
            g = Glb(os.path.join(kok, ad + '.glb'))
            if not yalniz:
                if tur not in veri: veri[tur] = mixamo_oku(tur)
                aktar(g, veri[tur], ad)
                for k, kaynak in HEPSI.get(ad, {}).items():
                    if kaynak not in kaynaklar: kaynaklar[kaynak] = mixamo_oku(kaynak)
                    aktar(g, kaynaklar[kaynak], ad, k)
                if 'attack' in HEPSI.get(ad, {}): g.j['animations'] = [x for x in g.j['animations'] if x['name'] not in ESKI_VURUS]
            r = oturt(g)
            if not yalniz: kuyruk_yaz(g)
            g.kaydet(os.path.join(kok, ad + '.glb'))
            g.genis = g.H * 1.15
            if on: onizle(g, on, ad, [k for k in ('idle', 'walk', 'run', 'attack', 'death') if any(x['name'] == k for x in g.j['animations'])] if ad in HEPSI else ['death'])
            print(ad, tur, r, flush=True)
    for ad in [x for x in a if not any(x in v for v in YARATIK.values())]:   # insan biçimli olmayan: yalnız ayakları oturt
        g = Glb(os.path.join(kok, ad + '.glb')); print(ad, oturt(g)); g.kaydet(os.path.join(kok, ad + '.glb'))
