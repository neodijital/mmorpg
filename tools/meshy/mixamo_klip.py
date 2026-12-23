"""Mixamo kliplerini Meshy karakter iskeletine aktarır: client-godot/Animasyonlar/<sinif>_<irk>.glb (yalnız iskelet + klipler).

Kullanım (depo kökünden; Python 3.13 + `pip install bpy numpy`, Blender kurmak gerekmez):
  python tools/meshy/mixamo_klip.py                 # dört sınıf
  python tools/meshy/mixamo_klip.py savasci cevik   # yalnız bunlar

Girdi : mixamo/<sinif>/<klip>.fbx (Mixamo "Without Skin", mixamorig: kemikleri; With Skin de olur, mesh atılır).
        Klip adı = dosya adı (ör. mixamo/savasci/guclu_darbe.fbx → "guclu_darbe"). <klip>.2.fbx varsa <klip>'in
        arkasına eklenir (ör. yay_atis = ok çekme + bırakma). mixamo/ortak/ içindeki klipler dört sınıfa da eklenir.
        AYNA listesindeki klip bir de sağ sol çevrilmiş olarak "<klip>_ayna" adıyla yazılır (koşudan duruş: hangi ayak
        öndeyse ona uyan).
Çıktı : client-godot/Animasyonlar/<sinif>_insan.glb ve <sinif>_elf.glb: karakterin kendi iskeleti (mesh yok), her klip bir
        animasyon. client-godot/Animasyonlar/vurus.json: klip başına süre ve vuruş anı (saniye), oyun klibi bu ana göre
        hızlandırır (CharacterView.PlaySkill). İleri giden kliplerde (yürüme, koşma) "adim": ırk başına doğal hız (m/sn).
        DURAN kliplerde (koşudan duruş) "adim" yerine "kalan": kare başına kalçanın duracağı yere kalan yolu (m, ırk
        başına). Oyun karakteri bu eğriyle kaydırır, basan ayak yerde kalır (CharacterView.Kosu.cs).

Neden karakter başına ayrı dosya: sekiz Meshy karakterinin kemik adları aynı (22 kemik, bazılarında başta 2 uç kemik),
ama dinlenme pozları, boyları ve birimleri (m / cm) farklı. Godot'da kemik dönüşü dinlenme pozuna göre değil mutlak
yazıldığı için klip her karakterin kendi dinlenme pozuna göre hesaplanır.

Nasıl aktarılır:
- Kemik eşlemesi karakter .glb'sinin hiyerarşisinden okunur: Hips'ten başa giden omurga zinciri sırasıyla
  mixamorig:Spine, Spine1, Spine2'ye (Meshy'de adlar ters: Spine02 → Spine01 → Spine), neck → Neck, kol/bacak kemikleri
  adıyla. Parmaklar ve Mixamo'nun uç kemikleri (HeadTop_End, Toe_End) atılır; karakterin fazla uç kemikleri
  (head_end, headfront) dinlenme pozunda kalır.
- Dinlenme pozu farkı (Mixamo T-pozu, Meshy A-pozu): her kemik için dinlenme pozundaki dünya yönleri (kemikten çocuğuna)
  arasındaki en kısa dönüş Q hesaplanır. Karede hedef kemiğin dünya dönüşü = kaynak(kare) · kaynak_dinlenme⁻¹ · Q ·
  hedef_dinlenme. Böylece kaynak T-pozundayken hedef de T-pozuna geçer, kol ve bacaklar kaynakla aynı yöne bakar.
- Kök: Hips'in yatay konumu sabit (yerinde oynar), yüksekliği kaynaktaki değişimin karakterin kalça boyu oranıyla
  ölçeklenmişi.
"""
import json, os, struct, sys
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, '..', '..'))
MIXAMO = os.path.join(ROOT, 'mixamo')
KARAKTER = os.path.join(ROOT, 'client-godot', 'Karakterler')
CIKTI = os.path.join(ROOT, 'client-godot', 'Animasyonlar')
SINIFLAR = ['savasci', 'cevik', 'buyucu', 'saglikci']
IRKLAR = ['insan', 'elf']
ORTAK = 'ortak'
AYNA = {'kos_dur'}
DURAN = {'kos_dur'}
# Bacağı ayak yolundan çözülen koşular {(sınıf, klip): adım katı} (ayak_yolu). Klibin doğal hızı oyundaki hızın çok
# altındaysa oyun yetişemez (CharacterView klibi en çok 1,5 kat hızlandırır) ve ayak kayar: adım bu katla uzatılır.
ADIM_KATI = {('cevik', 'yay_kos'): 1.6}
AYAK_KALDIRMA = 2.0   # bu kliplerde öne giden ayağın yerden yüksekliği de artırılır (uzun adımda ayak sürünmesin)
# Silahsız klipte yay tutan sol kol {(sınıf, klip): (kaynak klip, salınım, el dönüşü)}: kolun ortalama duruşu kaynak klipten gelir (yay
# dik, gövdenin solunda), klibin kendi kol salınımından yalnız bu oran kalır. Yoksa yay kolla savrulup gövdeye girer.
# El ayrıca düşey eksende bu kadar (derece) dışa döner: yayın arkada kalan alt ucu bacağa değmesin.
YAY_KOLU = {('cevik', 'yay_kos'): ('yay_yuru', 0.10, -20)}

# Adıyla eşlenen kemikler (Meshy adı → mixamorig adı). Omurga zinciri hiyerarşiden bulunur.
AD_ESLEME = {
    'Hips': 'Hips', 'neck': 'Neck', 'Head': 'Head',
    **{f'{y}{k}': f'{y}{k}' for y in ('Left', 'Right')
       for k in ('Shoulder', 'Arm', 'ForeArm', 'Hand', 'UpLeg', 'Leg', 'Foot', 'ToeBase')},
}
MIXAMO_OMURGA = ['Spine', 'Spine1', 'Spine2']


# ------------------------------------------------------------------ dönüş yardımcıları (glTF sırası: x, y, z, w)

def qmul(a, b):
    ax, ay, az, aw = a[..., 0], a[..., 1], a[..., 2], a[..., 3]
    bx, by, bz, bw = b[..., 0], b[..., 1], b[..., 2], b[..., 3]
    return np.stack([aw * bx + ax * bw + ay * bz - az * by,
                     aw * by - ax * bz + ay * bw + az * bx,
                     aw * bz + ax * by - ay * bx + az * bw,
                     aw * bw - ax * bx - ay * by - az * bz], -1)


def qinv(q):
    return q * np.array([-1, -1, -1, 1.0])


def qrot(q, v):
    p = np.concatenate([v, np.zeros(v.shape[:-1] + (1,))], -1)
    return qmul(qmul(q, p), qinv(q))[..., :3]


def qbetween(a, b):
    """a yönünü b yönüne çeviren en kısa dönüş."""
    a = a / np.linalg.norm(a); b = b / np.linalg.norm(b)
    c = np.cross(a, b); d = float(np.dot(a, b))
    if d < -0.9999:
        ax = np.cross(a, [1, 0, 0]) if abs(a[0]) < 0.9 else np.cross(a, [0, 1, 0])
        ax /= np.linalg.norm(ax)
        return np.array([*ax, 0.0])
    q = np.array([*c, 1 + d]); return q / np.linalg.norm(q)


def mat_to_q(m):
    """3x3 (ölçeksiz) → quaternion."""
    m = m / np.linalg.norm(m, axis=0)
    t = np.trace(m)
    if t > 0:
        s = np.sqrt(t + 1) * 2
        q = [(m[2, 1] - m[1, 2]) / s, (m[0, 2] - m[2, 0]) / s, (m[1, 0] - m[0, 1]) / s, 0.25 * s]
    elif m[0, 0] > m[1, 1] and m[0, 0] > m[2, 2]:
        s = np.sqrt(1 + m[0, 0] - m[1, 1] - m[2, 2]) * 2
        q = [0.25 * s, (m[0, 1] + m[1, 0]) / s, (m[0, 2] + m[2, 0]) / s, (m[2, 1] - m[1, 2]) / s]
    elif m[1, 1] > m[2, 2]:
        s = np.sqrt(1 + m[1, 1] - m[0, 0] - m[2, 2]) * 2
        q = [(m[0, 1] + m[1, 0]) / s, 0.25 * s, (m[1, 2] + m[2, 1]) / s, (m[0, 2] - m[2, 0]) / s]
    else:
        s = np.sqrt(1 + m[2, 2] - m[0, 0] - m[1, 1]) * 2
        q = [(m[0, 2] + m[2, 0]) / s, (m[1, 2] + m[2, 1]) / s, 0.25 * s, (m[1, 0] - m[0, 1]) / s]
    q = np.array(q); return q / np.linalg.norm(q)


def trs(node):
    t = np.array(node.get('translation', [0, 0, 0]), float)
    r = np.array(node.get('rotation', [0, 0, 0, 1]), float)
    s = np.array(node.get('scale', [1, 1, 1]), float)
    return t, r, s


# ------------------------------------------------------------------ karakter (hedef) iskeleti

def glb_oku(path):
    b = open(path, 'rb').read()
    n = struct.unpack('<I', b[12:16])[0]
    return json.loads(b[20:20 + n])


class Hedef:
    """Karakter .glb'sinin iskeleti: düğümler, ebeveynler, dinlenme pozunda dünya dönüş/konumları, eşleme."""

    def __init__(self, path):
        self.j = j = glb_oku(path)
        self.N = N = j['nodes']
        self.par = {c: i for i, nd in enumerate(N) for c in nd.get('children', [])}
        self.joints = j['skins'][0]['joints']
        self.ad = {N[i]['name']: i for i in self.joints}
        # Dünya dinlenme dönüşümü (yalnız düzgün ölçek varsayılır: Meshy karakterlerinde ata düğüm 1 ya da 0.01).
        self.wq, self.wp, self.ws = {}, {}, {}
        for i in range(len(N)):
            self._dunya(i)
        hips = self.ad['Hips']
        self.kok = hips
        while hips in self.par:
            hips = self.par[hips]
        self.kok = hips  # iskeletin en üst atası (CharacterArmature)
        self.esleme = self._esle()

    def _dunya(self, i):
        if i in self.wq:
            return
        t, r, s = trs(self.N[i])
        if i in self.par:
            p = self.par[i]
            self._dunya(p)
            self.wq[i] = qmul(self.wq[p], r)
            self.wp[i] = self.wp[p] + qrot(self.wq[p], t * self.ws[p])
            self.ws[i] = self.ws[p] * s
        else:
            self.wq[i], self.wp[i], self.ws[i] = r, t, s

    def _esle(self):
        e = {}
        for ad, i in self.ad.items():
            if ad in AD_ESLEME:
                e[i] = AD_ESLEME[ad]
        # Omurga: Hips'ten neck'e giden zincir (Hips hariç, neck hariç), sırayla Spine, Spine1, Spine2.
        zincir, k = [], self.ad['neck']
        while self.par.get(k) is not None and self.par[k] != self.ad['Hips']:
            k = self.par[k]
            zincir.append(k)
        zincir.reverse()
        if len(zincir) != 3:
            raise SystemExit(f'omurga zinciri 3 kemik değil: {[self.N[x]["name"] for x in zincir]}')
        for i, m in zip(zincir, MIXAMO_OMURGA):
            e[i] = m
        return e

    def cocuk(self, i):
        """Eşlenmiş ilk çocuk kemik (yön için)."""
        for c in self.N[i].get('children', []):
            if c in self.esleme:
                ad = self.N[c]['name']
                # Hips'in çocuğu olarak omurgayı, Spine'ın çocuğu olarak boynu seç (bacak/omuz değil).
                if self.N[i]['name'] == 'Hips' and 'Leg' in ad:
                    continue
                if 'Shoulder' in ad:
                    continue
                return c
        return None


# ------------------------------------------------------------------ Mixamo (kaynak) klip

C = np.array([[1, 0, 0], [0, 0, 1], [0, -1, 0]], float)  # Blender (Z yukarı) → glTF (Y yukarı)


def mixamo_oku(yollar):
    """FBX(ler)i okur: {kemik: (dinlenme_q, dinlenme_p)}, {kemik: [kare q]}, {kemik: [kare p]}, fps."""
    import bpy
    rest, Q, P, fps = {}, {}, {}, 30
    for yol in yollar:
        bpy.ops.wm.read_factory_settings(use_empty=True)
        bpy.ops.import_scene.fbx(filepath=yol)
        for o in list(bpy.data.objects):
            if o.type == 'MESH':
                bpy.data.objects.remove(o)  # With Skin: mesh atılır, yalnız iskelet ve klip
        arm = [o for o in bpy.data.objects if o.type == 'ARMATURE'][0]
        sc = bpy.context.scene
        fps = sc.render.fps / sc.render.fps_base
        f0, f1 = (int(round(x)) for x in arm.animation_data.action.frame_range)
        W = np.array(arm.matrix_world)

        def donus(m4):
            m = C @ (W @ np.array(m4))[:3, :3]
            return mat_to_q(m)

        def konum(v):
            return C @ (W @ np.array([*v, 1.0]))[:3]

        if not rest:
            for b in arm.data.bones:
                k = b.name.split(':')[-1]
                rest[k] = (donus(b.matrix_local), konum(b.head_local))
        for f in range(f0, f1 + 1):
            sc.frame_set(f)
            for pb in arm.pose.bones:
                k = pb.name.split(':')[-1]
                Q.setdefault(k, []).append(donus(pb.matrix))
                P.setdefault(k, []).append(konum(pb.head))
    Q = {k: np.array(v) for k, v in Q.items()}
    P = {k: np.array(v) for k, v in P.items()}
    # quaternion işaretini kareden kareye sürekli yap (Godot ara değerlemesi ters yoldan dönmesin)
    for k, q in Q.items():
        for i in range(1, len(q)):
            if np.dot(q[i], q[i - 1]) < 0:
                q[i] = -q[i]
    return rest, Q, P, fps


def aynala(Q, P, rest):
    """Klibin sağı solu çevrilmiş hali (x ekseninde ayna). Mixamo'nun dinlenme pozu bakışımlıdır: kemiğin dinlenmeye göre
    dünya dönüşü aynalanıp öbür yandaki eşine yazılır."""
    def es(k):
        return k.replace('Left', 'Right') if 'Left' in k else k.replace('Right', 'Left')
    q2, p2 = {}, {}
    for k in Q:
        e = es(k)
        d = qmul(Q[e], qinv(rest[e][0])) * np.array([1, -1, -1, 1.0])
        q2[k] = qmul(d, rest[k][0])
        p2[k] = P[e] * np.array([-1, 1, 1.0])
    return q2, p2


def vurus_ani(P, fps):
    """Vuruş anı: ellerin en hızlı olduğu karenin (klibin %15–%85'i arasında) ardından hızın tepenin %35'inin altına
    düştüğü ilk kare: savuruş orada durur, darbe orada iner (zıplayıp vurmada yere değme, büyüde el ileri uzanmış)."""
    hiz = None
    for el in ('RightHand', 'LeftHand'):
        v = np.linalg.norm(np.diff(P[el], axis=0), axis=1) * fps
        hiz = v if hiz is None else np.maximum(hiz, v)
    n = len(hiz)
    a, b = int(n * 0.15), max(int(n * 0.85), int(n * 0.15) + 1)
    tepe = a + int(np.argmax(hiz[a:b]))
    k = tepe
    while k + 1 < n and hiz[k] > hiz[tepe] * 0.35:
        k += 1
    return (k + 1) / fps


def ayak_yolu(h, wt, P, hips_y, oran, kat):
    """Bacakların dünya dönüşlerini (wt), parmak kökü kaynaktaki yolu izleyecek biçimde değiştirir. Kaynak iskeletin bacak
    oranları karakterinkinden çok farklıysa açıları kopyalamak ayağı yerden kaldırır ve kaydırır. Yol `oran` ile
    ölçeklenir, öne arkaya ayrıca `kat` ile uzatılır; diz iki kemik çözümüyle bulunur, ayağın dünya dönüşü değişmez."""
    ustu = 0.0
    hips = h.ad['Hips']
    for yan in ('Left', 'Right'):
        ust, alt, ayak, parmak = (h.ad[yan + k] for k in ('UpLeg', 'Leg', 'Foot', 'ToeBase'))

        def kemik(i, c):   # dünya vektörü: dinlenme pozundaki vektör, dinlenmeden bu kareye dönüşle
            return qrot(qmul(wt[i], qinv(h.wq[i])), np.broadcast_to(h.wp[c] - h.wp[i], (len(wt[i]), 3)))
        k, u, a, f = kemik(hips, ust), kemik(ust, alt), kemik(alt, ayak), kemik(ayak, parmak)
        lu, la = np.linalg.norm(u[0]), np.linalg.norm(a[0])
        kaynak = P[yan + 'ToeBase']
        yer = np.median(np.sort(kaynak[:, 1])[:8])   # basarken parmak kökünün yüksekliği
        hedef = k + u + a + f                        # kalçaya göre parmak kökü; yana açıklık olduğu gibi kalır
        hedef[:, 1] = h.wp[parmak][1] + (kaynak[:, 1] - yer) * oran * AYAK_KALDIRMA - hips_y
        hedef[:, 2] = (kaynak[:, 2] - P['Hips'][:, 2]) * oran * kat
        hedef = hedef - f - k
        boy = np.linalg.norm(hedef, axis=1)
        ustu = max(ustu, float((boy / (lu + la)).max()))
        yon = hedef / boy[:, None]
        boy = np.minimum(boy, (lu + la) * 0.995)
        hedef = yon * boy[:, None]
        # Diz, eski dizin baktığı yanda.
        bx = (lu ** 2 - la ** 2 + boy ** 2) / (2 * boy)
        by = np.sqrt(np.maximum(lu ** 2 - bx ** 2, 0))
        d = u - yon * np.sum(u * yon, 1)[:, None]
        d /= np.linalg.norm(d, axis=1)[:, None]
        u2 = yon * bx[:, None] + d * by[:, None]
        for i, eski, yeni in ((ust, u, u2), (alt, a, hedef - u2)):
            wt[i] = qmul(np.array([qbetween(e, y) for e, y in zip(eski, yeni)]), wt[i])
    print(f'  adım {kat} kat: bacak en çok boyunun %{ustu * 100:.0f} kadarına uzanıyor')


def yay_kolu(rest, Q, rest2, Q2, salinim, el):
    """Q'nun sol kolunu (omuz hariç) Q2'nin ortalama duruşuna çeker; kendi salınımının `salinim` kadarı kalır."""
    def ortalama(q):
        o = (q * np.sign(q @ q[0])[:, None]).sum(0)
        return o / np.linalg.norm(o)
    Q = dict(Q)
    for k in ('LeftArm', 'LeftForeArm', 'LeftHand'):
        fark = qmul(Q[k], qinv(ortalama(Q[k])))
        fark *= np.where(fark[:, 3] < 0, -1.0, 1.0)[:, None]
        fark = fark * salinim + np.array([0, 0, 0, 1.0]) * (1 - salinim)
        fark /= np.linalg.norm(fark, axis=1)[:, None]
        durus = qmul(qmul(ortalama(Q2[k]), qinv(rest2[k][0])), rest[k][0])   # dinlenmeden dönüş aynı, dinlenme pozu bu klibin
        if k == 'LeftHand':
            y = np.radians(el) / 2
            durus = qmul(np.array([0, np.sin(y), 0, np.cos(y)]), durus)
        Q[k] = qmul(fark, durus)
    return Q


def aktar(h, rest, Q, P, adim_kati=None):
    """Hedef iskelet için kare kare yerel dönüşler {düğüm: [kare q]} ve Hips yerel konumları."""
    n = len(Q['Hips'])
    # Kemik başına dinlenme yönü farkı Q_b (dünya), yaprak kemiklerde ebeveyninki.
    qb = {}
    for i in sorted(h.esleme, key=lambda x: len(self_zincir(h, x))):
        c = h.cocuk(i)
        if c is not None:
            dt = h.wp[c] - h.wp[i]
            m, mc = h.esleme[i], h.esleme[c]
            ds = rest[mc][1] - rest[m][1]
            qb[i] = qbetween(dt, ds)
        else:
            qb[i] = qb.get(h.par.get(i), np.array([0, 0, 0, 1.0]))
    wt = {}
    for i, m in h.esleme.items():
        sr = rest[m][0]
        wt[i] = qmul(qmul(qmul(Q[m], qinv(sr)), qb[i]), h.wq[i])
    # Kök: yatay sabit, yükseklik farkı kalça boyu oranıyla.
    hips = h.ad['Hips']
    oran = h.wp[hips][1] / rest['Hips'][1][1]
    dy = (P['Hips'][:, 1] - rest['Hips'][1][1]) * oran
    if adim_kati:
        ayak_yolu(h, wt, P, h.wp[hips][1] + dy, oran, adim_kati)
    yerel = {}
    for i in h.esleme:
        p = h.par[i]
        pw = wt[p] if p in wt else np.broadcast_to(h.wq[p], (n, 4))
        yerel[i] = qmul(qinv(pw), wt[i])
        for k in range(1, n):
            if np.dot(yerel[i][k], yerel[i][k - 1]) < 0:
                yerel[i][k] = -yerel[i][k]
    t0, _, _ = trs(h.N[hips])
    p = h.par[hips]
    yukari = qrot(qinv(h.wq[p]), np.array([0, 1.0, 0])) / h.ws[p]  # dünya 1 m yukarı → ebeveyn uzayında
    hips_t = t0[None, :] + dy[:, None] * yukari[None, :]
    return yerel, hips_t


def self_zincir(h, i):
    z = [i]
    while i in h.par:
        i = h.par[i]
        z.append(i)
    return z


# ------------------------------------------------------------------ glb yazma

def glb_yaz(h, klipler, path):
    """klipler: [(ad, zamanlar, {düğüm: q[n,4]}, hips_t[n,3])]. Karakterin iskelet düğümleri (mesh'siz) + animasyonlar."""
    N = h.N
    tut = []

    def gez(i):
        tut.append(i)
        for c in N[i].get('children', []):
            if 'mesh' not in N[c] or N[c].get('children'):
                gez(c)
    gez(h.kok)
    yeni = {o: k for k, o in enumerate(tut)}
    nodes = []
    for o in tut:
        nd = {k: v for k, v in N[o].items() if k in ('name', 'translation', 'rotation', 'scale')}
        ch = [yeni[c] for c in N[o].get('children', []) if c in yeni]
        if ch:
            nd['children'] = ch
        nodes.append(nd)
    joints = [yeni[i] for i in h.joints if i in yeni]
    buf = bytearray()
    views, accs = [], []

    def ekle(arr, tur, mn=False):
        arr = np.ascontiguousarray(arr, dtype='<f4')
        while len(buf) % 4:
            buf.append(0)
        views.append({'buffer': 0, 'byteOffset': len(buf), 'byteLength': arr.nbytes})
        buf.extend(arr.tobytes())
        a = {'bufferView': len(views) - 1, 'componentType': 5126, 'count': int(arr.shape[0]), 'type': tur}
        if mn:
            a['min'] = [float(arr.min())]; a['max'] = [float(arr.max())]
        accs.append(a)
        return len(accs) - 1

    anims = []
    hips = yeni[h.ad['Hips']]
    for ad, zaman, yerel, hips_t in klipler:
        t = ekle(zaman.reshape(-1, 1), 'SCALAR', True)
        samplers, channels = [], []
        for i, q in yerel.items():
            samplers.append({'input': t, 'output': ekle(q, 'VEC4'), 'interpolation': 'LINEAR'})
            channels.append({'sampler': len(samplers) - 1, 'target': {'node': yeni[i], 'path': 'rotation'}})
        samplers.append({'input': t, 'output': ekle(hips_t, 'VEC3'), 'interpolation': 'LINEAR'})
        channels.append({'sampler': len(samplers) - 1, 'target': {'node': hips, 'path': 'translation'}})
        anims.append({'name': ad, 'samplers': samplers, 'channels': channels})
    j = {'asset': {'version': '2.0', 'generator': 'tools/meshy/mixamo_klip.py'}, 'scene': 0,
         'scenes': [{'nodes': [0]}], 'nodes': nodes, 'skins': [{'joints': joints, 'skeleton': 0}],
         'animations': anims, 'accessors': accs, 'bufferViews': views, 'buffers': [{'byteLength': len(buf)}]}
    js = json.dumps(j, separators=(',', ':')).encode()
    js += b' ' * ((4 - len(js) % 4) % 4)
    while len(buf) % 4:
        buf.append(0)
    out = (struct.pack('<III', 0x46546C67, 2, 12 + 8 + len(js) + 8 + len(buf)) + struct.pack('<II', len(js), 0x4E4F534A)
           + js + struct.pack('<II', len(buf), 0x004E4942) + bytes(buf))
    os.makedirs(os.path.dirname(path), exist_ok=True)
    open(path, 'wb').write(out)
    return len(out)


# ------------------------------------------------------------------ ana

def klip_dosyalari(sinif):
    d = os.path.join(MIXAMO, sinif)
    if not os.path.isdir(d):
        return []
    out = klip_dosyalari(ORTAK) if sinif != ORTAK else []
    for f in sorted(os.listdir(d)):
        if f.endswith('.fbx') and not f.endswith('.2.fbx'):
            ad = f[:-4]
            yol = [os.path.join(d, f)]
            ek = os.path.join(d, ad + '.2.fbx')
            if os.path.exists(ek):
                yol.append(ek)
            out.append((ad, yol))
    return out


def main():
    siniflar = [a for a in sys.argv[1:] if not a.startswith('-')] or SINIFLAR
    vurus_yol = os.path.join(CIKTI, 'vurus.json')
    vurus = json.load(open(vurus_yol, encoding='utf-8')) if os.path.exists(vurus_yol) else {}
    for sinif in siniflar:
        dosyalar = klip_dosyalari(sinif)
        if not dosyalar:
            print(f'{sinif}: mixamo/{sinif}/ boş, atlandı')
            continue
        hedefler = {irk: Hedef(os.path.join(KARAKTER, f'{sinif}_{irk}.glb')) for irk in IRKLAR}
        klipler = {irk: [] for irk in IRKLAR}
        vurus[sinif] = {}

        def ekle(sinif, ad, rest, Q, P, fps):
            n = len(Q['Hips'])
            zaman = np.arange(n) / fps
            vurus[sinif][ad] = {'sure': round(float(zaman[-1]), 3), 'vurus': round(vurus_ani(P, fps), 3)}
            # Yürüme/koşma klibinin doğal hızı (m/sn, ırk başına): kalçanın yatay yolu / süre, karakterin kalça boyu
            # oranıyla. Klip yerinde oynar; oyun bu hıza göre klip hızını ayarlar (ayak kaymasın).
            yol = float(np.linalg.norm((P['Hips'][-1] - P['Hips'][0])[[0, 2]]))
            kat = ADIM_KATI.get((sinif, ad))
            hiz = yol / float(zaman[-1]) * (kat or 1) if zaman[-1] > 0 else 0.0
            for irk, h in hedefler.items():
                yerel, hips_t = aktar(h, rest, Q, P, kat)
                klipler[irk].append((ad, zaman, yerel, hips_t))
                oran = h.wp[h.ad['Hips']][1] / rest['Hips'][1][1]
                if ad.removesuffix('_ayna') in DURAN:
                    ileri = np.maximum.accumulate(P['Hips'][:, 2])
                    vurus[sinif][ad].setdefault('kalan', {})[irk] = [round(float(x), 3) for x in (ileri[-1] - ileri) * oran]
                elif hiz > 0.3:
                    vurus[sinif][ad].setdefault('adim', {})[irk] = round(hiz * oran, 3)
            print(f'{sinif}/{ad}: {n} kare, {zaman[-1]:.2f} sn, vuruş {vurus[sinif][ad]["vurus"]:.2f} sn', flush=True)
        for ad, yollar in dosyalar:
            rest, Q, P, fps = mixamo_oku(yollar)
            if (sinif, ad) in YAY_KOLU:
                kaynak, salinim, el = YAY_KOLU[sinif, ad]
                rest2, Q2, _, _ = mixamo_oku(dict(dosyalar)[kaynak])
                Q = yay_kolu(rest, Q, rest2, Q2, salinim, el)
            ekle(sinif, ad, rest, Q, P, fps)
            if ad in AYNA:
                ekle(sinif, ad + '_ayna', rest, *aynala(Q, P, rest), fps)
        for irk, h in hedefler.items():
            yol = os.path.join(CIKTI, f'{sinif}_{irk}.glb')
            boy = glb_yaz(h, klipler[irk], yol)
            print(f'→ {os.path.relpath(yol, ROOT)}: {len(klipler[irk])} klip, {boy / 1024:.0f} KB')
    with open(vurus_yol, 'w', encoding='utf-8') as f:
        json.dump(vurus, f, ensure_ascii=False, indent=1, sort_keys=True)


if __name__ == '__main__':
    main()
