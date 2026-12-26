# Oyuncu karakterlerinin hareket (selam, dans, oturma...) kliplerini yazar. Kredi harcamaz, hazır klip kullanmaz:
# pozlar burada elle tasarlanır, sekiz karakterin iskeletine aynı dünya yönleriyle uygulanır (pip install numpy pillow).
#   python karakter_jest.py                       hepsi → client-godot/Animasyonlar/<sinif>_<irk>.glb içine "jest_<ad>"
#   python karakter_jest.py --onizleme klasör     klip yazmaz, savasci_insan ve buyucu_elf'ten kare kare resim çizer
# Yeni hareket: POZ'a bir işlev ekle, server/data/basarimlar.yaml → hareketler'e satır yaz.
# "surer" olan hareketin klibi döngüdür (ilk ve son kare aynı); başlangıcı olan (oturma) iki kliptir: jest_otur, jest_otur_dongu.
# Eksenler: +X karakterin solu, +Y yukarı, +Z önü. Kol ve bacak yönleri gövdenin dönüşüyle birlikte döner.
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from canavar_hareket import I3, Iskelet, arasi, don, e
from glb_iskelet import Glb, m2q
from karakter_bekleme import IskeletGlb, donusler

FPS = 20
AGIR = {'zeybek', 'otur_dongu'}          # ağır hareketler 10 karede saklanır (dosya küçük kalsın, arası yumuşak)
KOK = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), '..', '..', 'client-godot'))
KARAKTER = [f'{s}_{i}' for s in ('savasci', 'cevik', 'buyucu', 'saglikci') for i in ('insan', 'elf')]
TAU = 2 * np.pi


def yon(*v): return np.asarray(v, float) / np.linalg.norm(v)


def kar(a, b, k):
    """İki yön arasında yumuşak karışım."""
    v = np.asarray(a, float) * (1 - k) + np.asarray(b, float) * k
    return v / (np.linalg.norm(v) + 1e-9)


# Bir poz: kalca (kayma, boyun oranı), don (kalça dönüşü), bel/bas (ek dönüş), sag/sol = (üst kol yönü, ön kol yönü, pay),
# ayak_sag/ayak_sol (ayağın kayması), bacak_sag/bacak_sol = (uyluk yönü, baldır yönü): verilirse ayak yere bağlanmaz.
YAN = {'sag': ((-.22, -.95, .02), (-.12, -.95, .25)), 'sol': ((.22, -.95, .02), (.12, -.95, .25))}


def selam(t):
    a = float(e(t, (0, 0), (.4, 1), (1.75, 1), (2.2, 0)))
    s = np.sin((t - .4) * TAU * 2.1) * float(e(t, (.35, 0), (.55, 1), (1.55, 1), (1.75, 0)))
    return dict(bel=don(z=4 * a), bas=don(x=-3 * a, z=-7 * a, y=-6 * a),
                sag=(yon(-.80, .28, .40), yon(-.10 - .42 * s, 1, .22), a), el_sag=don(z=16 * s))


def reverans(t):
    a = float(e(t, (0, 0), (.75, 1), (1.6, 1), (2.4, 0)))
    return dict(kalca=(0, -.035 * a, -.05 * a), don=don(x=14 * a), bel=don(x=30 * a), bas=don(x=10 * a),
                sag=(yon(-.45, -.80, .45), yon(.78, .05, .55), a), sol=(yon(.85, -.45, -.35), yon(.80, -.30, -.55), a),
                ayak_sol=(.01 * a, 0, -.13 * a))


def alkis(t):
    a = float(e(t, (0, 0), (.35, 1), (2.15, 1), (2.6, 0)))
    v = .5 - .5 * np.cos(max(0, min(t, 2.15) - .35) * TAU / .30)      # 0 eller birlikte, 1 açık
    ac = .10 + .50 * v
    return dict(kalca=(0, -.006 * a * (1 - v), 0), bel=don(x=-2 * a), bas=don(x=-4 * a, z=3 * a * np.sin(t * 3)),
                sag=(yon(-.42, -.72, .52), yon(.52 - ac, .42, .80), a), sol=(yon(.42, -.72, .52), yon(-.52 + ac, .42, .80), a))


def zafer(t):
    a = float(e(t, (0, 0), (.25, 0), (.5, 1), (1.9, 1), (2.4, 0)))
    cok = float(e(t, (0, 0), (.25, 1), (.42, 0), (.72, 0), (.85, .8), (1.05, 0)))
    zip_ = max(0.0, 1 - ((t - .57) / .17) ** 2)
    v = np.sin(max(0, t - 1.0) * TAU * 1.7) * float(e(t, (1.0, 0), (1.15, 1), (1.7, 1), (1.9, 0)))
    y = -.075 * cok + .13 * zip_
    return dict(kalca=(0, y, 0), don=don(x=8 * cok), bel=don(x=6 * cok - 9 * a), bas=don(x=-10 * a),
                sag=(yon(-.50, .80, .15 + .1 * v), yon(-.12, 1, .10 + .25 * v), a),
                sol=(yon(.50, .80, .15 + .1 * v), yon(.12, 1, .10 + .25 * v), a),
                ayak_sag=(-.02 * a, .11 * zip_, 0), ayak_sol=(.02 * a, .11 * zip_, 0))


def dans(t):
    """4 sn, 8 vuruş: kalça sağa sola, kollar sırayla yukarı, her vuruşta diz yaylanır."""
    b = t / .5                                   # vuruş
    s = np.sin(b * np.pi)                        # +1 sola, -1 sağa
    yay = abs(np.cos(b * np.pi))
    yar = .5 - .5 * np.cos(np.clip((b % 8 - 3.5), 0, 1) * np.pi) - (.5 - .5 * np.cos(np.clip((b % 8 - 7.5) * 2, 0, 1) * np.pi))
    # İlk yarıda kollar göğüs önünde yumruk çevirir, ikinci yarıda sırayla havaya kalkar.
    c, d = np.cos(b * TAU), np.sin(b * TAU)
    sag1 = (yon(-.42, -.80, .42), yon(.45, .22 + .30 * c, .75 + .22 * d)); sol1 = (yon(.42, -.80, .42), yon(-.45, .22 - .30 * c, .75 - .22 * d))
    u = .5 + .5 * s
    sag2 = (kar((-.75, -.55, .30), (-.55, .75, .25), 1 - u), kar((.05, .30, .95), (.05, 1, .15), 1 - u))
    sol2 = (kar((.75, -.55, .30), (.55, .75, .25), u), kar((-.05, .30, .95), (-.05, 1, .15), u))
    return dict(kalca=(.035 * s, -.028 * (1 - yay) - .010, 0), don=don(y=13 * s, z=-5 * s), bel=don(y=-17 * s, z=7 * s, x=2),
                bas=don(y=6 * s, z=5 * s, x=-3 + 5 * yay),
                sag=(kar(sag1[0], sag2[0], yar), kar(sag1[1], sag2[1], yar), 1), sol=(kar(sol1[0], sol2[0], yar), kar(sol1[1], sol2[1], yar), 1),
                ayak_sag=(-.035, .030 * max(0, s) ** 2, 0), ayak_sol=(.035, .030 * max(0, -s) ** 2, 0))


def zeybek(t):
    """8 sn, ağır: kollar kartal kanadı gibi açık, dizler sırayla kalkar, sonunda diz yere iner ve kalkar."""
    s = np.sin(t * TAU / 4)
    k1 = float(e(t, (.4, 0), (1.1, 1), (1.7, 1), (2.3, 0)))          # sağ diz kalkar
    k2 = float(e(t, (2.4, 0), (3.1, 1), (3.7, 1), (4.3, 0)))         # sol diz kalkar
    cok = float(e(t, (4.7, 0), (5.6, 1), (6.3, 1), (7.2, 0)))        # diz vurma
    don_ = 0.0
    kan = 6 * s
    return dict(kalca=(.030 * k1 - .030 * k2, -.012 - .235 * cok, .02 * cok), don=don(y=don_ + 8 * k1 - 8 * k2, z=3 * k1 - 3 * k2),
                bel=don(z=.7 * kan - 3 * k1 + 3 * k2, x=-5 + 8 * cok), bas=don(x=-5 + 6 * cok, y=14 * s, z=0),
                sag=(yon(-1, .12 - .10 * s, .16), yon(-.42, .88 + .1 * s, .16), 1), sol=(yon(1, .12 + .10 * s, .16), yon(.42, .88 - .1 * s, .16), 1),
                el_sag=don(z=14 * np.sin(t * TAU / 1.0)), el_sol=don(z=-14 * np.sin(t * TAU / 1.0)),
                ayak_sag=(-.02, .155 * k1 + .03 * cok, .13 * k1 - .20 * cok), ayak_sol=(.02, .155 * k2, .13 * k2 + .10 * cok),
                topuk_sag=48 * cok)


OTUR = dict(bacak_sag=(yon(-.80, -.10, .62), yon(.86, -.26, .30)), bacak_sol=(yon(.80, -.10, .62), yon(-.86, -.30, .14)),
            sag=(yon(-.42, -.80, .42), yon(-.10, -.28, .95)), sol=(yon(.42, -.80, .42), yon(.10, -.28, .95)))


def oturma(a, n):
    """a: 0 ayakta, 1 bağdaş; n: soluk."""
    p = dict(kalca=(0, 0, -.05 * a), don=don(x=10 * np.sin(a * np.pi)), bel=don(x=5 * a + 24 * np.sin(a * np.pi) + .9 * n), bas=don(x=-3 * a - 1.0 * n),
             sag=(*OTUR['sag'], a), sol=(*OTUR['sol'], a), otur=a)
    p['bacak_sag'] = (*OTUR['bacak_sag'], a); p['bacak_sol'] = (*OTUR['bacak_sol'], a)
    return p


def otur(t): return oturma(float(e(t, (0, 0), (1.1, 1))), 0.0)
def otur_dongu(t): return oturma(1.0, np.sin(t * TAU / 4))


POZ = {'selam': (selam, 2.2), 'reverans': (reverans, 2.4), 'alkis': (alkis, 2.6), 'zafer': (zafer, 2.4), 'dans': (dans, 4.0),
       'zeybek': (zeybek, 8.0), 'otur': (otur, 1.1), 'otur_dongu': (otur_dongu, 4.0)}


class Jest:
    def __init__(s, g):
        s.g, s.i = g, Iskelet(g)
        s.ad = [g.names[j] for j in g.joints]; s.no = {a: k for k, a in enumerate(s.ad)}
        ch, _ = g.clip('Idle'); s.Q0 = donusler(s.i, g, ch, 0.0)
        s.H = g.H
        s.kemik = np.array(s.ad)[g.J[np.arange(len(g.J)), g.W.argmax(1)]]
        M = g.fk(*g.pose(ch, 0.0)); s.p1 = M[g.joints][:, :3, 3]
        s.taban = np.flatnonzero(np.isin(s.kemik, ['LeftFoot', 'RightFoot', 'LeftToeBase', 'RightToeBase']))
        s.govde = np.flatnonzero(np.isin(s.kemik, ['Hips', 'LeftUpLeg', 'RightUpLeg', 'LeftLeg', 'RightLeg', 'LeftFoot', 'RightFoot']))
        s.kay0 = s._kur({})                     # duruşta tabanın yerden yüksekliği

    def _kur(s, v, y=0.0):
        k, no, Q0, H = s.i, s.no, s.Q0, s.H
        D = np.zeros((k.n, 3, 3)); p = np.zeros((k.n, 3))
        A = v.get('don', I3); bel, bas = v.get('bel', I3), v.get('bas', I3)
        kok = no['Hips']
        D[kok] = A @ Q0[kok]; p[kok] = s.p1[kok] + np.asarray(v.get('kalca', (0, 0, 0))) * H + [0, y, 0]
        ek = {'Spine02': bel, 'Spine01': bel, 'Spine': bel}        # üçe bölünür
        ucte = lambda R: arasi_pay(R, 1 / 3)
        T = A.copy()                                                # gövdenin dönüşü (kollar buna göre)
        for i in k.sira:
            if i == kok: continue
            u = k.ust[i]; ad = s.ad[i]
            p[i] = p[u] + D[u] @ (k.p0[i] - k.p0[u])
            R = D[u] @ Q0[u].T @ Q0[i]                              # üst kemikle birlikte
            if ad in ek:
                q = ucte(ek[ad]); R = (T @ q @ T.T) @ R; T = T @ q
            elif ad == 'neck': R = T @ arasi_pay(bas, .4) @ T.T @ R
            elif ad == 'Head': R = T @ arasi_pay(bas, .6) @ T.T @ R
            for yan, on in (('sag', 'Right'), ('sol', 'Left')):
                if yan in v:
                    ust, onk, a = v[yan]
                    for kem, alt, d in ((on + 'Arm', on + 'ForeArm', ust), (on + 'ForeArm', on + 'Hand', onk)):
                        if ad == kem:
                            j = no[alt]; w = R @ (k.p0[j] - k.p0[i]); w /= np.linalg.norm(w)
                            C = arasi(w, T @ kar(T.T @ w, d, a) if a < 1 else T @ yon(*d)); R = C @ R
                if ad == on + 'Hand' and 'el_' + yan in v: R = T @ v['el_' + yan] @ T.T @ R
                b = v.get('bacak_' + yan)
                if b is not None:
                    for kem, alt, d in ((on + 'UpLeg', on + 'Leg', b[0]), (on + 'Leg', on + 'Foot', b[1])):
                        if ad == kem:
                            j = no[alt]; w = R @ (k.p0[j] - k.p0[i]); w /= np.linalg.norm(w)
                            R = arasi(w, kar(w, d, b[2])) @ R
            D[i] = R
        # Ayaklar yerde: iki kemikli ters kinematik.
        for yan, on in (('sag', 'Right'), ('sol', 'Left')):
            if 'bacak_' + yan in v and v['bacak_' + yan][2] >= 1: continue
            a, b, c, d = (no[on + x] for x in ('UpLeg', 'Leg', 'Foot', 'ToeBase'))
            hedef = s.p1[c] + np.asarray(v.get('ayak_' + yan, (0, 0, 0))) * H
            pay = 1 - v['bacak_' + yan][2] if 'bacak_' + yan in v else 1.0
            l1, l2 = np.linalg.norm(k.p0[b] - k.p0[a]), np.linalg.norm(k.p0[c] - k.p0[b])
            kalca = p[a]; h = hedef - kalca; L = min(np.linalg.norm(h), (l1 + l2) * .9995); h = h / np.linalg.norm(h)
            on_ = A @ np.array([0, 0, 1.0]) + np.array([(-.12 if on == 'Right' else .12), 0, 0]); on_ = on_ - h * (on_ @ h); on_ /= np.linalg.norm(on_)
            cs = np.clip((l1 * l1 + L * L - l2 * l2) / (2 * l1 * L), -1, 1)
            diz = kalca + h * l1 * cs + on_ * l1 * np.sqrt(1 - cs * cs); bilek = kalca + h * L
            Ra = arasi(D[a] @ (k.p0[b] - k.p0[a]), diz - kalca) @ D[a]
            Rb = arasi(Ra @ Q0[a].T @ Q0[b] @ (k.p0[c] - k.p0[b]), bilek - diz) @ Ra @ Q0[a].T @ Q0[b]
            Rc = don(x=v.get('topuk_' + yan, 0)) @ Q0[c]
            if pay < 1:
                f = lambda x, y_: arasi_kuat_(y_, x, pay)
                Ra, Rb, Rc = f(Ra, D[a]), f(Rb, D[b]), f(Rc, D[c])
                diz = kalca + Ra @ (k.p0[b] - k.p0[a]); bilek = diz + Rb @ (k.p0[c] - k.p0[b])
            D[a], D[b], D[c], D[d] = Ra, Rb, Rc, Rc @ Q0[c].T @ Q0[d]
            p[b], p[c] = diz, bilek; p[d] = bilek + Rc @ (k.p0[d] - k.p0[c])
        s.D, s.p = D, p
        return s._alt(s.taban if not v.get('otur') else s.govde)

    def _alt(s, kos):
        M = s.i.dunya(*s.i.yerel(s.D, s.p)); g = s.g
        return g.skin(M, g.P[kos], g.J[kos], g.W[kos])[:, 1].min()

    def poz(s, v):
        """Karenin (kök konumu, dönüşler)'i. Otururken gövdenin en alt noktası yere değecek kadar iner."""
        a = v.get('otur', 0)
        if a:
            for _ in range(3): y = s._kur(v, getattr(s, '_y', 0.0)); s._y = getattr(s, '_y', 0.0) - (y - s.kay0)
            s._kur(v, s._y)
        else: s._kur(v)
        return s.i.yerel(s.D, s.p)

    def klip(s, ad):
        f, sure = POZ[ad]; fps = 10 if ad in AGIR else FPS; n = int(round(sure * fps)) + 1; s._y = 0.0
        T, R = zip(*[(lambda r: (r[0], r[1]))(s.poz(f(sure * i / (n - 1)))) for i in range(n)])
        T, R = np.array(T)[:, s.g.joints], np.array(R)[:, s.g.joints]
        for i in range(1, n):
            t = (R[i] * R[i - 1]).sum(1) < 0; R[i][t] *= -1
        return np.arange(n) / fps, T, R


def arasi_pay(R, k):
    """R dönüşünün k payı."""
    a = np.arccos(np.clip((np.trace(R) - 1) / 2, -1, 1))
    if a < 1e-6: return I3
    v = np.array([R[2, 1] - R[1, 2], R[0, 2] - R[2, 0], R[1, 0] - R[0, 1]])
    from canavar_hareket import eksen
    return eksen(v, a * k)


def arasi_kuat_(A, B, k): return arasi_pay(B @ A.T, k) @ A


if __name__ == '__main__':
    if '--onizleme' in sys.argv:
        from PIL import Image
        kl = sys.argv[sys.argv.index('--onizleme') + 1]; os.makedirs(kl, exist_ok=True)
        adlar = [a for a in sys.argv[1:] if a in POZ] or list(POZ)
        for k in ('savasci_insan', 'buyucu_elf'):
            g = Glb(f'{KOK}/Karakterler/{k}.glb'); j = Jest(g); k0 = g.joints[0]
            for ad in adlar:
                z, T, R = j.klip(ad); sat = []
                for yaw in (20, 90):
                    kare = []
                    for i in np.linspace(0, len(z) - 1, 9).astype(int):
                        t, r = g.T.copy(), g.R.copy(); r[g.joints] = R[i]; t[k0] = T[i][0]
                        kare.append(g.draw(g.fk(t, r), yaw=yaw, sz=190, span=g.H * 1.5, cy=g.H * .55, pitch=6))
                    sat.append(np.hstack([np.asarray(x) for x in kare]))
                Image.fromarray(np.vstack(sat)).save(f'{kl}/{k}_{ad}.png')
        sys.exit()
    for k in KARAKTER:
        g = Glb(f'{KOK}/Karakterler/{k}.glb'); j = Jest(g); yol = f'{KOK}/Animasyonlar/{k}.glb'; a = IskeletGlb(yol)
        for ad in POZ:
            z, T, R = j.klip(ad)
            a.ekle('jest_' + ad, z, {a.ix[s]: R[:, i] for i, s in enumerate(j.ad) if s in a.ix}, {a.ix[j.ad[0]]: T[:, 0]})
        a.kaydet(yol); print(k, flush=True)
