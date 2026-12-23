# Oyuncu karakterlerine dik bekleme duruşu yazar (kredi harcamaz, pip install bpy numpy pillow).
# Eski bekleme Mixamo/Meshy'nin savaş beklemesiydi: dizler 36°, gövde 43° yan, baş 13° öne eğik (Yavuz 23.12.2026: "kambur").
#   python karakter_bekleme.py            sekiz karakter
#   python karakter_bekleme.py savasci    yalnız bu sınıf
# Yazdıkları:
#   Karakterler/<sinif>_<irk>.glb  Idle         = gündelik ayakta duruş (mixamo/npc, npc_bekleme.py ile aynı kaynak)
#                                  Idle_Combat  = eski dövüş beklemesinin dikleştirilmişi: kollar hazır, gövde dik, baş karşıda
#   Animasyonlar/cevik_<irk>.glb   yay_dur      = Longbow beklemesi, gövde ve bacaklar gündelik duruştan, yay kolu eskisi gibi
# Kaynak dövüş ve yay klipleri depodaki .glb'lerden okunur; ikinci kez çalıştırılınca daha da dikleşmesin diye ilk halleri
# git'ten (ESKI) alınır.
import os, subprocess, sys, tempfile
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import npc_bekleme as nb          # ESLE tablosunu oyundaki insan iskeletine çevirir
import olum_aktar as o
from canavar_hareket import I3, Iskelet, arasi, arasi_kuat, eksen
from glb_iskelet import Glb

ESKI = '3ff76c9'                  # eski Idle_Combat ve yay_dur'un olduğu son sürüm
KOK = os.path.abspath(os.path.join(o.BU, '..', '..'))
KAYNAK = {'savasci': 'tuccar', 'cevik': 'pazarci', 'buyucu': 'tuccar:ayna', 'saglikci': 'pazarci:ayna'}
# Eski klipten kalan pay (0 = gündelik duruş, 1 = eski klip), kemiğin dünyadaki yönü üzerinden.
DOVUS = {'Hips': .35, 'Spine': .25, 'neck': .1, 'Head': .05, 'Shoulder': .35, 'Arm': .6, 'ForeArm': .7, 'Hand': .7, 'Leg': .42, 'Foot': .3, 'Toe': .3}
YAY = {'Hips': 0, 'Spine': 0, 'neck': 0, 'Head': 0, 'Shoulder': .5, 'Arm': 1, 'ForeArm': 1, 'Hand': 1, 'Leg': 0, 'Foot': 0, 'Toe': 0}


# Silah elde nasıl durur (dünya yönü: x karakterin solu, y yukarı, z önü). kol: ön kolun yönü, uc: silahın ucu. Kol yana
# sarkınca silah göbeğin önünde yatay kalıyordu. Çeviğin sol hançeri sağın aynasıdır.
SILAH = {'savasci': dict(kol=(-.14, -.93, .34), uc=(-.22, -.50, .84)), 'cevik': dict(kol=(-.14, -.93, .34), uc=(-.12, -.42, .90)),
         'buyucu': dict(kol=(-.30, -.28, .91), uc=(-.06, .99, .10)), 'saglikci': dict(kol=(-.25, -.50, .83), uc=(-.10, .90, .42))}


def silah_ekseni(g, asa):
    """Karakterin kendi silahının (oyunda bütün silahlar onun yerine geçer) saptan uca yönü, dinlenme pozunda."""
    d = next(n for n in g.N if n.get('name') == 'Silah'); p = g.j['meshes'][d['mesh']]['primitives'][0]['attributes']
    V = g.skin(g.W0, g.acc(p['POSITION']).astype(float), g.acc(p['JOINTS_0']).astype(int), g.acc(p['WEIGHTS_0']).astype(float))
    e = np.linalg.svd(V - V.mean(0), full_matrices=False)[2][0]; el = g.W0[g.ix['RightHand']][:3, 3]
    if asa: return e if e[1] > 0 else -e       # asa ve topuzda baş yukarıda takılır (CharacterWeapon.WeaponFit.headUp)
    u = (V - el) @ e
    return e if u.max() > -u.min() else -e


def silah_tut(s, g, sinif, Q0):
    """İlk karede kolu ve bileği istenen yöne getiren sabit dönüşler: {kemik no: dönüş}. Soluma hareketi klipte kalır."""
    ad = [g.names[j] for j in g.joints]; c = {}; a = silah_ekseni(g, sinif in ('buyucu', 'saglikci'))
    for yan in ('Right', 'Left') if sinif == 'cevik' else ('Right',):
        m = np.array([-1.0 if yan == 'Left' else 1.0, 1, 1])
        k, e = ad.index(yan + 'ForeArm'), ad.index(yan + 'Hand')
        kol, uc = (np.array(SILAH[sinif][x]) * m for x in ('kol', 'uc'))
        kol = kol / np.linalg.norm(kol); uc = uc / np.linalg.norm(uc)
        C = arasi(Q0[k] @ (s.p0[e] - s.p0[k]), kol)
        w = C @ Q0[e] @ (a * m)                                  # silah şimdi buraya bakıyor
        dik = lambda v: v - kol * (v @ kol)
        burul = np.arctan2(np.cross(dik(w), dik(uc)) @ kol, dik(w) @ dik(uc))    # ön kol kendi ekseninde döner
        el = eksen(kol, burul); bilek = arasi(el @ w, uc)        # kalanı bilek büker
        c[k] = eksen(kol, burul * .5) @ C; c[e] = bilek @ el @ C
        print(f'  {yan}: ön kol {np.degrees(burul):.0f}° döndü, bilek {np.degrees(np.arccos(np.clip((np.trace(bilek) - 1) / 2, -1, 1))):.0f}° büküldü')
    return c


def pay(tablo, ad):
    if tablo is YAY and ad.startswith('Right'): return 0      # yay sol elde, sağ kol yanda durur
    for k in ('ForeArm', 'Shoulder', 'Arm', 'Hand', 'Leg', 'Foot', 'Toe', 'Spine', 'neck', 'Hips'):
        if k in ad: return tablo[k]
    return tablo['Head']          # Head ve başın uç kemikleri


def eski_hali(yol):
    b = subprocess.run(['git', '-C', KOK, 'show', f'{ESKI}:{yol}'], check=True, capture_output=True).stdout
    with tempfile.NamedTemporaryFile(suffix='.glb', delete=False) as f: f.write(b)
    g = Glb(f.name) if 'Karakterler' in yol else IskeletGlb(f.name)
    os.unlink(f.name)
    return g


class IskeletGlb(Glb):
    """Animasyonlar/*.glb: mesh yok, yalnız iskelet ve klipler."""
    def __init__(s, f):
        import json, struct
        b = open(f, 'rb').read(); n = struct.unpack('<I', b[12:16])[0]
        s.j = j = json.loads(b[20:20 + n]); s.bin = bytearray(b[28 + n:]); s.f = f; s.N = j['nodes']
        s.par = {c: i for i, x in enumerate(s.N) for c in x.get('children', [])}
        s.names = [x.get('name', '') for x in s.N]; s.ix = {n: i for i, n in enumerate(s.names)}
        s.T = np.array([x.get('translation', [0, 0, 0]) for x in s.N], float)
        s.R = np.array([x.get('rotation', [0, 0, 0, 1]) for x in s.N], float)


def donusler(s, g, ch, t):
    """Klibin t anında kemiklerin dünya dönüşü (dinlenmeye göre)."""
    M = g.fk(*g.pose(ch, t))[g.joints][:, :3, :3]
    return np.array([m / np.cbrt(np.linalg.det(m)) @ r.T for m, r in zip(M, s.R0)])


def karistir(g, dik, eski=None, tablo=None, silah=None):
    """dik klibin gövdesiyle eski klibin kollarını birleştirir → (zaman, {düğüm: dönüş}, kök konumu). eski yoksa dik klibin
    kendisi. Taban hep yere basar, ayaklar kaymaz: ağırlık değişince ayak değil kalça oynar."""
    s = Iskelet(g); dc, sure = dik
    if eski: ec, sure = eski
    n = int(round(sure * o.FPS)) + 1
    ad = [g.names[j] for j in g.joints]; w = [pay(tablo, a) for a in ad] if eski else None
    D0 = donusler(s, g, dc, 0.0)     # karışımda dik klibin yalnız ilk karesi: süreleri farklı iki klip birlikte dönmez
    # Kaynak klibin sonu başına tam uymuyor (1,5 cm sıçrıyordu): fark bütün klibe yayılır.
    ek = None if eski else [a @ b.T for a, b in zip(D0, donusler(s, g, dc, sure))]
    tut = silah_tut(s, g, silah, D0) if silah else {}
    kemik = np.array(ad)[g.J[np.arange(len(g.J)), g.W.argmax(1)]]
    taban = [np.flatnonzero(np.isin(kemik, [y + 'Foot', y + 'ToeBase'])) for y in ('Left', 'Right')]
    ayak = [ad.index('LeftFoot'), ad.index('RightFoot')]
    don, kon, bas = [], [], None
    for f in range(n):
        t = sure * f / (n - 1)
        Q = np.array([arasi_kuat(a, b, k) for a, b, k in zip(D0, donusler(s, g, ec, t % sure), w)]) if eski else donusler(s, g, dc, t)
        if ek is not None: Q = np.array([arasi_kuat(I3, k, f / (n - 1)) @ q for k, q in zip(ek, Q)])
        for i, c in tut.items(): Q[i] = c @ Q[i]
        p = np.zeros((s.n, 3))
        for i in s.sira: p[i] = s.p0[i] if s.ust[i] < 0 else p[s.ust[i]] + Q[s.ust[i]] @ (s.p0[i] - s.p0[s.ust[i]])
        M = s.dunya(*s.yerel(Q, p))
        orta = p[ayak].mean(0); bas = orta if bas is None else bas
        y = np.mean([g.skin(M, g.P[v], g.J[v], g.W[v])[:, 1].min() for v in taban])
        p = p + [bas[0] - orta[0], -y, bas[2] - orta[2]]
        T, R, S = s.yerel(Q, p); don.append(R); kon.append(T)
    don, kon = np.array(don), np.array(kon)
    for k in range(1, n):
        t = (don[k] * don[k - 1]).sum(1) < 0; don[k][t] *= -1
    k0 = g.joints[0]
    return np.arange(n) / o.FPS, {j: don[:, j] for j in g.joints}, {k0: kon[:, k0]}


if __name__ == '__main__':
    veri = {k: o.mixamo_oku(k) for k in ('tuccar', 'pazarci')}
    veri.update({k + ':ayna': nb.aynala(v) for k, v in list(veri.items())})
    for sinif in sys.argv[1:] or KAYNAK:
        for irk in ('insan', 'elf'):
            yol = f'client-godot/Karakterler/{sinif}_{irk}.glb'
            kar = os.path.join(KOK, yol); g = Glb(kar); e = eski_hali(yol)
            o.aktar(g, veri[KAYNAK[sinif]], sinif, 'Idle')
            g.ekle('Idle', *karistir(g, g.clip('Idle')))
            g.ekle('Idle_Combat', *karistir(g, g.clip('Idle'), e.clip('Idle_Combat'), DOVUS))
            if sinif == 'cevik':
                yol = f'client-godot/Animasyonlar/{sinif}_{irk}.glb'
                a = IskeletGlb(os.path.join(KOK, yol)); b = eski_hali(yol)
                cev = lambda ch: [(g.ix[b.names[n]], *k) for n, *k in ch if b.names[n] in g.ix]
                ch, d = b.clip('yay_dur')
                zs, don, kon = karistir(g, g.clip('Idle'), (cev(ch), d), YAY)
                k = lambda x: {a.ix[g.names[n]]: v for n, v in x.items() if g.names[n] in a.ix}
                a.ekle('yay_dur', zs, k(don), k(kon)); a.kaydet(os.path.join(KOK, yol))
            g.ekle('Idle', *karistir(g, g.clip('Idle'), silah=sinif)); g.kaydet(kar)
            print(sinif, irk, KAYNAK[sinif], flush=True)
