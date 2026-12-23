# İnsan biçimli olmayan yaratıklara elle tasarlanmış saldırı, ölüm (ve hazırı olmayana yürüme/uçuş) klibi yazar.
# Tripo bu iskeletlere yalnız yürüme verir; canavar_klip.py'nin genel "eğil-doğrul" kliplerinin yerine geçer.
#   python canavar_hareket.py <Canavarlar klasörü> [ad ...] [--onizleme klasör]     (kredi harcamaz, Blender istemez)
# Ayaklar iki kemikli ters kinematikle yere basar, ölürken gövde yerçekimiyle düşer ve mesh'in en alt noktası yerde tutulur.
# Kemik numaraları iskeletteki sıradır (skins[0].joints); model yeniden iskeletlenirse YARATIK tablosu yenilenmelidir.
# Eksenler (dünya, dinlenme pozu): +Y yukarı, +Z ön, +X yaratığın solu.
#   dönüş X +: burun aşağı.  Y +: sola bakma.  Z +: sola ait taraf kalkar (sağa yatma).
import os, sys
import numpy as np
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from glb_iskelet import Glb, m2q

FPS = 30
I3 = np.eye(3)


def don(x=0, y=0, z=0):
    x, y, z = np.radians([x, y, z])
    X = np.array([[1, 0, 0], [0, np.cos(x), -np.sin(x)], [0, np.sin(x), np.cos(x)]])
    Y = np.array([[np.cos(y), 0, np.sin(y)], [0, 1, 0], [-np.sin(y), 0, np.cos(y)]])
    Z = np.array([[np.cos(z), -np.sin(z), 0], [np.sin(z), np.cos(z), 0], [0, 0, 1]])
    return Y @ X @ Z


def eksen(v, a):
    v = v / (np.linalg.norm(v) + 1e-12)
    K = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]])
    return I3 + np.sin(a) * K + (1 - np.cos(a)) * K @ K


def arasi(a, b):
    """a yönünü b yönüne çeviren en kısa dönüş."""
    a = a / (np.linalg.norm(a) + 1e-12); b = b / (np.linalg.norm(b) + 1e-12)
    c = np.cross(a, b); n = np.linalg.norm(c)
    return I3 if n < 1e-9 else eksen(c, np.arctan2(n, a @ b))


def e(t, *n):
    """(zaman, değer) noktaları arasında yumuşak geçiş; değer sayı ya da vektör."""
    if t <= n[0][0]: return np.asarray(n[0][1], float)
    for (a, x), (b, y) in zip(n, n[1:]):
        if t <= b:
            k = (t - a) / (b - a); k = k * k * (3 - 2 * k)
            return np.asarray(x, float) * (1 - k) + np.asarray(y, float) * k
    return np.asarray(n[-1][1], float)


class Iskelet:
    def __init__(s, g, bacaklar=()):
        s.g = g; s.n = len(g.joints); jx = {n: i for i, n in enumerate(g.joints)}
        s.ust = [jx.get(g.par.get(n), -1) for n in g.joints]
        s.p0 = g.W0[g.joints][:, :3, 3]
        W = g.W0[g.joints][:, :3, :3]
        s.R0 = np.array([w / np.cbrt(np.linalg.det(w)) for w in W])
        s.dis = g.W0[g.par[g.joints[0]]]      # kökün üstü (iskelet boşluğu): sabit
        s.bacaklar = list(bacaklar)
        s.sira = list(range(s.n))
        assert all(s.ust[i] < i for i in s.sira)
        s.alt = {b: [k for k in s.sira if s._icinde(k, b)] for b in s.sira}
        s.H = g.H
        r = np.random.default_rng(0)
        s.kos = np.sort(r.choice(len(g.P), min(3500, len(g.P)), replace=False))

    def _icinde(s, k, b):
        while k >= 0:
            if k == b: return True
            k = s.ust[k]
        return False

    def coz(s, v):
        """v: b (gövde kayması), R (gövde dönüşü), piv, d {kemik: göreli dönüş}, ayak {bacak no: (dünya kayması, gövdeye bağlılık 0-1, gövde uzayında kayma)}."""
        b = np.asarray(v.get('b', (0, 0, 0)), float); R = v.get('R', I3); piv = np.asarray(v.get('piv', (0, 0, 0)), float)
        d = v.get('d', {}); D = np.zeros((s.n, 3, 3)); p = np.zeros((s.n, 3))
        def yurut(liste):
            for i in liste:
                u = s.ust[i]
                if u < 0: D[i] = R @ d.get(i, I3); p[i] = piv + R @ (s.p0[i] - piv) + b
                else: D[i] = D[u] @ d.get(i, I3); p[i] = p[u] + D[u] @ (s.p0[i] - s.p0[u])
        yurut(s.sira)
        for no, (a, k, c) in enumerate(s.bacaklar):
            w, bag, gk = v.get('ayak', {}).get(no, ((0, 0, 0), 0, (0, 0, 0)))
            dunya = s.p0[c] + np.asarray(w, float)
            govde = piv + R @ (s.p0[c] + np.asarray(gk, float) - piv) + b
            h = dunya * (1 - bag) + govde * bag
            u1, u2 = p[k] - p[a], p[c] - p[k]; L1, L2 = np.linalg.norm(u1), np.linalg.norm(u2)
            m = np.clip(np.linalg.norm(h - p[a]), abs(L1 - L2) * 1.02 + 1e-4, (L1 + L2) * 0.999)
            nrm = np.cross(u1, u2)
            if np.linalg.norm(nrm) < 1e-6: nrm = np.array([1.0, 0, 0])
            simdi = np.arctan2(np.linalg.norm(np.cross(u1, u2)), u1 @ u2)
            iste = np.arccos(np.clip((m * m - L1 * L1 - L2 * L2) / (2 * L1 * L2), -1, 1))
            Q2 = eksen(nrm, iste - simdi)
            Q1 = arasi(u1 + Q2 @ u2, h - p[a])
            eskic = D[c].copy()
            for i in s.alt[a]:
                q = Q1 @ Q2 if s._icinde(i, k) else Q1
                D[i] = q @ D[i]
            # ayak: basarken dünyada düz kalır, gövdeye bağlıyken gövdeyle döner
            ay = v.get('ayakd', {}).get(no, I3)
            hedef = arasi_kuat(ay, R @ d.get(c, I3) @ ay, bag)
            duz = hedef @ D[c].T
            for i in s.alt[c]: D[i] = duz @ D[i]
            for i in s.alt[a]:
                u = s.ust[i]
                if i != a: p[i] = p[u] + D[u] @ (s.p0[i] - s.p0[u])
        return D, p

    def yerel(s, D, p, olcek=None):
        """Dünya dönüşlerinden düğüm yerel değerleri: T, R (4'lü) ve dünya matrisleri."""
        g = s.g; T = g.T.copy(); R = g.R.copy(); S = g.S.copy()
        Rd = s.dis[:3, :3] / np.cbrt(np.linalg.det(s.dis[:3, :3]))
        for i, n in enumerate(g.joints):
            u = s.ust[i]
            ur = D[u] @ s.R0[u] if u >= 0 else Rd
            R[n] = m2q(ur.T @ D[i] @ s.R0[i])
        T[g.joints[0]] = np.linalg.inv(s.dis)[:3, :3] @ (p[0] - s.dis[:3, 3])
        if olcek is not None:   # dünya eksenlerinde ezme: kökün yerel eksenlerine en yakın eşleme
            S[g.joints[0]] = S[g.joints[0]] * (1 + np.abs(s.R0[0].T) @ (np.asarray(olcek, float) - 1))
        return T, R, S

    def dunya(s, T, R, S):
        g = s.g; es = g.S; g.S = S
        M = g.fk(T, R); g.S = es
        return M

    def klip(s, ad, sure, fn, yer=None, dongu=False):
        """yer: 'olum' → mesh yerin altına inmez ve düşerken yere oturur; 'alt' → yalnız yerin altına inmesi önlenir."""
        n = int(round(sure * FPS)) + 1
        zs = np.arange(n) / FPS; don_, kon, olc = [], [], []
        for t in zs:
            v = fn(t if not dongu or t < zs[-1] else 0.0)
            D, p = s.coz(v)
            T, R, S = s.yerel(D, p, v.get('olcek'))
            if yer:
                M = s.dunya(T, R, S)
                y = s.g.skin(M, s.g.P[s.kos], s.g.J[s.kos], s.g.W[s.kos])[:, 1]
                alt = np.sort(y)[max(2, len(y) // 400)]       # birkaç tüy/diken yere girebilir
                kal = max(0.0, -alt) if yer == 'alt' else -alt * float(v.get('yerde', 0)) + max(0.0, -alt) * (1 - float(v.get('yerde', 0)))
                p = p + [0, kal, 0]
                T, R, S = s.yerel(D, p, v.get('olcek'))
            don_.append(R); kon.append(T); olc.append(S)
        don_ = np.array(don_); kon = np.array(kon); olc = np.array(olc)
        for k in range(1, n):   # işaret sürekliliği
            ters = (don_[k] * don_[k - 1]).sum(1) < 0; don_[k][ters] *= -1
        k0 = s.g.joints[0]
        s.g.ekle(ad, zs, {j: don_[:, j] for j in s.g.joints}, {k0: kon[:, k0]}, {k0: olc[:, k0]} if np.ptp(olc[:, k0], 0).max() > 1e-6 else None)


def arasi_kuat(A, B, w):
    """İki dönüş arasında w kadar."""
    if w <= 0: return A
    if w >= 1: return B
    Q = B @ A.T
    a = np.arccos(np.clip((np.trace(Q) - 1) / 2, -1, 1))
    v = np.array([Q[2, 1] - Q[1, 2], Q[0, 2] - Q[2, 0], Q[1, 0] - Q[0, 1]])
    return A if a < 1e-6 else eksen(v, a * w) @ A


def dag(zincir, **k):
    """Dönüşü zincire eşit paylaştırır."""
    n = len(zincir)
    return {z: don(**{a: float(v) / n for a, v in k.items()}) for z in zincir}


def bir(*ds):
    s = {}
    for d in ds:
        for k, v in d.items(): s[k] = s[k] @ v if k in s else v
    return s


# ---------------------------------------------------------------- dört ayaklı
def dort_olum(s, c):
    """Sendeler, ön dizler çöker, yana devrilir, baş ve kuyruk en son düşer."""
    H = s.H; yon = c.get('yan', 1); nb = len(s.bacaklar); kalca = c['kalca']
    genis = c.get('genis', 0.3) * H
    def f(t):
        yat = e(t, (0.38, 0), (0.62, 38), (0.86, 88), (0.95, 84), (1.06, 88)) * yon
        cok = e(t, (0.12, 0), (0.5, 1))
        gev = e(t, (0.42, 0), (0.8, 1))
        sars = e(t, (0, 0), (0.12, 1), (0.34, 0))
        bas = e(t, (0, 0), (0.14, -16), (0.5, 22), (0.95, -4), (1.12, 6))
        yana = e(t, (0.72, 0), (1.0, c.get('bas_dus', 14)), (1.1, c.get('bas_dus', 14) * .7), (1.22, c.get('bas_dus', 14))) * yon
        ayak = {}
        for i in range(nb):
            on = c['on'][i]; ust = 1 if s.p0[s.bacaklar[i][0]][0] * yon > 0 else 0
            salla = e(t, (0.8, 0), (0.98, 0.05), (1.15, 0)) * ust
            ayak[i] = ((0, 0, 0), gev, (0, (0.06 + salla) * H, (0.05 if on else -0.05) * H * (1 + ust)))
        return dict(b=(genis * abs(yat) / 88 * yon, -cok * 0.2 * H * (1 - gev), -sars * 0.05 * H), piv=(0, 0, kalca),
                    R=don(x=-4 * sars + 9 * cok * (1 - gev), z=yat), yerde=e(t, (0.55, 0), (0.86, 1)),
                    d=bir(dag(c['boyun'], x=bas, z=yana), dag(c.get('kuyruk', []), z=yana * 1.2, x=e(t, (0, 0), (0.3, 18), (0.9, 0))), {k: don(**{a: v * float(gev) for a, v in q.items()}) for k, q in c.get('kuyruk_ac', {}).items()},
                          dag(c.get('omurga', []), y=-8 * gev * yon), c.get('ek_olum', lambda t: {})(t)), ayak=ayak)
    s.klip('death', 1.5, f, 'olum')


def _geri_ileri(s, c, t, geri=0.10, ileri=0.38):
    return e(t, (0, 0), (0.2, -geri), (0.36, ileri), (0.5, ileri), (0.95, 0)) * s.H


def isir(s, c):
    """Kurt/semender/tavşan/kurbağa: çömelir, ön ayakları havada atılıp ısırır."""
    H = s.H; g = c.get('guc', 1.0)
    def f(t):
        z = _geri_ileri(s, c, t, 0.12, 0.40 * g)
        cok = e(t, (0, 0), (0.18, 1), (0.32, 0), (0.42, .5), (0.6, 0)) * c.get('com', 0.14) * H
        hava = e(t, (0.18, 0), (0.29, 1), (0.42, 0))
        egim = e(t, (0, 0), (0.18, 6), (0.29, -13 * g), (0.42, 7), (0.95, 0))
        bas = e(t, (0, 0), (0.2, -20), (0.29, -14), (0.37, 26), (0.46, 20), (0.95, 0))
        silk = np.sin(np.clip((t - 0.38) / 0.3, 0, 1) * 2 * np.pi) * 12
        ayak = {}
        for i in range(len(s.bacaklar)):
            on = c['on'][i]
            if on: ayak[i] = ((0, hava * 0.24 * H, e(t, (0.18, 0), (0.36, 0.40 * g * H), (0.55, 0.40 * g * H), (0.8, 0.0))), 0, (0, 0, 0))
            else: ayak[i] = ((0, e(t, (0.28, 0), (0.36, .06), (0.44, 0)) * H, e(t, (0.26, 0), (0.42, 0.2 * g * H), (0.65, 0.2 * g * H), (0.9, 0))), 0, (0, 0, 0))
            ayak[i][0] and None
        # geri dönüşte ayaklar sürtünmesin: küçük adım
        for i in ayak:
            w = list(ayak[i][0]); w[1] = float(w[1]) + float(e(t, (0.55 + .08 * (i % 2), 0), (0.7 + .08 * (i % 2), .06), (0.84 + .08 * (i % 2), 0))) * H; ayak[i] = (w, 0, (0, 0, 0))
        return dict(b=(0, -cok + hava * 0.10 * H * g, z), piv=(0, 0, c['kalca']), R=don(x=egim),
                    d=bir(dag(c['boyun'], x=bas, y=silk), dag(c.get('kuyruk', []), x=e(t, (0, 0), (0.2, -18), (0.36, 16), (0.95, 0)), y=-silk), c.get('ek_saldiri', lambda t: {})(t)), ayak=ayak)
    s.klip('attack', 1.0, f, 'alt')


def darbe(s, c):
    """Kısa sarsılma: gövde geri kayar, baş yana savrulur."""
    H = s.H
    def f(t):
        g = e(t, (0, 0), (0.1, 1), (0.22, .7), (0.5, 0))
        return dict(b=(0, -.05 * H * g, -.09 * H * g), piv=(0, 0, c['kalca']), R=don(x=-5 * g, z=4 * g),
                    d=bir(dag(c['boyun'], x=-16 * g, y=22 * g), dag(c.get('kuyruk', []), x=24 * g)))
    s.klip('hit', 0.5, f, 'alt')


def pence(s, c):
    """Ayı: arka ayakları üstünde doğrulur, sağ pençeyi savurup iner."""
    H = s.H; sag = c['pence']; sol = c['pence2']
    def f(t):
        dik = e(t, (0, 0), (0.24, 1), (0.36, .8), (0.56, 0))
        sav = e(t, (0.1, 0), (0.24, -1), (0.38, 1), (0.52, .8), (0.75, 0))
        ayak = {sag: ((-0.16 * H * e(t, (0.08, 0), (0.24, 1), (0.31, .4), (0.38, -1.6), (0.56, 0)), H * e(t, (0, 0), (0.24, 0.62), (0.32, .5), (0.40, .16), (0.56, 0)), H * e(t, (0, 0), (0.24, .22), (0.38, .55), (0.56, .2), (0.95, 0))), 0, (0, 0, 0)),
                sol: ((0, H * e(t, (0, 0), (0.24, 0.34), (0.4, .2), (0.54, 0)), H * e(t, (0, 0), (0.24, .1), (0.54, .2), (0.95, 0))), 0, (0, 0, 0))}
        return dict(b=(0, -0.04 * H * dik, H * e(t, (0, 0), (0.2, -.04), (0.4, .2), (0.56, .2), (0.95, 0))), piv=(0, 0.45 * H, c['kalca']), R=don(x=-30 * dik + e(t, (0.4, 0), (0.56, 5), (0.8, 0)), y=-sav * 9 + 0),
                    d=bir(dag(c['boyun'], x=e(t, (0, 0), (0.24, 10), (0.38, 26), (0.6, 8), (0.95, 0)), y=sav * 14), dag(c['omurga'], y=sav * 14)), ayak=ayak)
    s.klip('attack', 1.0, f, 'alt')


def tos(s, c):
    """Domuz/böcek: başını eğip yüklenir, boynuz/dişle yukarı savurur."""
    H = s.H; g = c.get('guc', 1)
    def f(t):
        z = _geri_ileri(s, c, t, 0.14, 0.42 * g)
        bas = e(t, (0, 0), (0.22, c.get('eg', 24)), (0.33, c.get('eg', 24)), (0.45, -c.get('kal', 30)), (0.6, -c.get('kal', 30) * .7), (0.95, 0))
        ayak = {}
        for i in range(len(s.bacaklar)):
            k = .04 * (i % 2)
            ayak[i] = ((0, H * (e(t, (0.18 + k, 0), (0.27 + k, .09), (0.36 + k, 0)) + e(t, (0.6 + k, 0), (0.72 + k, .06), (0.86 + k, 0))), H * e(t, (0.18 + k, 0), (0.36 + k, .36 * g), (0.6 + k, .36 * g), (0.86 + k, 0))), 0, (0, 0, 0))
        return dict(b=(0, -H * e(t, (0, 0), (0.2, .07), (0.36, .04), (0.46, -.02), (0.7, 0)), z), piv=(0, 0, c['kalca']), R=don(x=e(t, (0, 0), (0.22, 7), (0.34, 7), (0.46, -8), (0.62, -5), (0.95, 0))),
                    d=bir(dag(c['boyun'], x=bas, z=e(t, (0.3, 0), (0.45, 9), (0.95, 0))), dag(c.get('kuyruk', []), x=e(t, (0, 0), (0.3, -25), (0.95, 0)))), ayak=ayak)
    s.klip('attack', 1.0, f, 'alt')


def sahlan(s, c):
    """Demir Aygır: şahlanır, ön toynaklarla vurur."""
    H = s.H; onl = [i for i in range(4) if c['on'][i]]
    def f(t):
        dik = e(t, (0, 0), (0.26, 1), (0.34, 1), (0.48, 0))
        ayak = {}
        for q, i in enumerate(onl):
            k = .05 * q
            ayak[i] = ((0, H * e(t, (0, 0), (0.24, .62), (0.32 + k, .6), (0.46 + k, 0)), H * e(t, (0, 0), (0.2, .1), (0.32 + k, .34), (0.46 + k, .24), (0.7, .24), (0.95, 0))), 0, (0, 0, 0))
        return dict(b=(0, -0.05 * H * dik, H * e(t, (0, 0), (0.22, -.06), (0.46, .16), (0.65, .16), (0.95, 0))), piv=(0, 0.55 * H, c['kalca']), R=don(x=-34 * dik + e(t, (0.42, 0), (0.52, 6), (0.8, 0))),
                    d=bir(dag(c['boyun'], x=e(t, (0, 0), (0.24, 14), (0.48, 24), (0.62, 18), (0.95, 0))), dag(c['kuyruk'], x=30 * dik)), ayak=ayak)
    s.klip('attack', 1.05, f, 'alt')


def ejder(s, c):
    """Kül Ejderi: kanat açıp doğrulur, boynunu geri çekip ısırır."""
    H = s.H
    def kan(t, ac):   # ac>0 kanat yukarı
        return {41: don(z=ac), 42: don(z=ac * .3), 54: don(z=-ac), 55: don(z=-ac * .3)}
    def f(t):
        dik = e(t, (0, 0), (0.26, 1), (0.42, 0))
        ayak = {i: ((0, H * .16 * dik, H * e(t, (0, 0), (0.26, .04), (0.42, .16), (0.7, .16), (0.95, 0))), 0, (0, 0, 0)) for i in range(4) if c['on'][i]}
        return dict(b=(0, 0, H * e(t, (0, 0), (0.24, -.06), (0.42, .2), (0.6, .2), (1.0, 0))), piv=(0, .3 * H, c['kalca']), R=don(x=-15 * dik + e(t, (0.4, 0), (0.48, 4), (0.8, 0))),
                    d=bir({77: don(x=e(t, (0, 0), (0.26, -26), (0.42, 26), (0.56, 22), (1.0, 0))), 78: don(x=e(t, (0, 0), (0.26, -18), (0.42, 20), (1.0, 0))), 80: don(x=e(t, (0, 0), (0.26, 24), (0.42, -16), (1.0, 0)))},
                          kan(t, e(t, (0, 0), (0.26, 22), (0.44, -38), (0.6, -30), (1.05, 0))), dag(c['kuyruk'], y=e(t, (0, 0), (0.3, 30), (0.5, -26), (1.05, 0)))), ayak=ayak)
    s.klip('attack', 1.1, f, 'alt')


# ---------------------------------------------------------------- böcekler
def bocek_olum(s, c):
    """Sıçrayıp sırtüstü döner, bacakları içine kıvrılır, son bir titreme."""
    H = s.H; my = c['govde_y']
    def f(t):
        kiv = e(t, (0.45, 0), (0.95, 1)) + 0.14 * np.sin(t * 38) * e(t, (0.9, 0), (1.0, 1), (1.35, 0))
        ayak = {}
        for i, (a, k, u) in enumerate(s.bacaklar):
            x = s.p0[u]
            kx, ky, kz = c.get('kiv', (.28, .3, .5)); hedef = np.array([x[0] * kx, my - ky * H, x[2] * kz]) - x
            ayak[i] = ((0, 0, 0), e(t, (0.1, 0), (0.28, 1)), hedef * kiv)
        return dict(b=(0, H * e(t, (0, 0), (0.1, -.08), (0.34, c.get('zip', .55)), (0.7, 0)), 0), piv=(0, my, 0), R=don(z=e(t, (0.12, 0), (0.66, 176), (0.8, 170), (0.95, 178)), x=e(t, (0.1, 0), (0.35, -14), (0.7, 0))),
                    yerde=e(t, (0.5, 0), (0.7, 1), (0.71, 1)), d=c.get('ek_olum', lambda t: {})(t), ayak=ayak)
    s.klip('death', 1.5, f, 'olum')


def orumcek(s, c):
    """Ön iki çift bacağı havaya kaldırıp atılarak saplar."""
    H = s.H
    def f(t):
        kal = e(t, (0, 0), (0.22, 1), (0.30, 1), (0.38, 0))
        ayak = {}
        for i, (a, k, u) in enumerate(s.bacaklar):
            x = s.p0[u]
            if x[2] > .4: ayak[i] = ((0, H * .75 * kal, H * e(t, (0, 0), (0.22, -.05), (0.38, .62), (0.55, .62), (0.8, 0)) - x[2] * 0), 0, (0, 0, 0))
            else:
                j = .03 * (i % 3); ayak[i] = ((0, H * (e(t, (0.24 + j, 0), (0.32 + j, .14), (0.4 + j, 0)) + e(t, (0.6 + j, 0), (0.7 + j, .12), (0.8 + j, 0))), H * e(t, (0.24 + j, 0), (0.4 + j, .34), (0.6 + j, .34), (0.8 + j, 0))), 0, (0, 0, 0))
        return dict(b=(0, H * e(t, (0, 0), (0.22, .06), (0.38, -.1), (0.55, -.06), (0.9, 0)), H * e(t, (0, 0), (0.22, -.14), (0.38, .46), (0.55, .42), (0.9, 0))), piv=(0, .45 * H, -.2 * H), R=don(x=e(t, (0, 0), (0.22, -20), (0.38, 12), (0.55, 8), (0.9, 0))),
                    d={49: don(x=e(t, (0, 0), (0.22, 14), (0.38, -14), (0.9, 0))), 5: don(x=e(t, (0.2, 0), (0.3, -30), (0.4, 25), (0.8, 0))), 7: don(x=e(t, (0.2, 0), (0.3, -30), (0.4, 25), (0.8, 0)))}, ayak=ayak)
    s.klip('attack', 0.95, f, 'alt')


def akrep(s, c):
    """Kıskaçlarını açıp kapar, kuyruğu başının üstünden öne saplar."""
    H = s.H; ku = [16, 17, 18, 19, 20]
    def f(t):
        kus = e(t, (0, 0), (0.24, -10), (0.38, 27), (0.5, 24), (0.95, 0))
        ac = e(t, (0, 0), (0.22, 24), (0.38, -16), (0.55, -10), (0.95, 0))
        return dict(b=(0, H * e(t, (0, 0), (0.24, -.05), (0.38, .1), (0.9, 0)), H * e(t, (0, 0), (0.22, -.12), (0.38, .34), (0.55, .32), (0.95, 0))), piv=(0, .3 * H, 0), R=don(x=e(t, (0, 0), (0.24, -7), (0.38, 9), (0.95, 0))),
                    d=bir({17: don(x=kus * 1.9), 18: don(x=kus * 1.5), 19: don(x=kus * .3), 20: don(x=-kus * 1.5)}, {25: don(y=ac, x=-ac * .5), 32: don(y=-ac, x=-ac * .5), 27: don(y=-ac * .6)}),
                    ayak={i: ((0, H * (e(t, (0.22 + .03 * i, 0), (0.3 + .03 * i, .12), (0.38 + .03 * i, 0)) + e(t, (0.58 + .03 * i, 0), (0.68 + .03 * i, .1), (0.78 + .03 * i, 0))), H * e(t, (0.22 + .03 * i, 0), (0.38 + .03 * i, .3), (0.58 + .03 * i, .3), (0.78 + .03 * i, 0))), 0, (0, 0, 0)) for i in range(len(s.bacaklar))})
    s.klip('attack', 1.0, f, 'alt')


def _ari_kanat(t, gen=1.0):
    w = 28 * np.sin(t * 2 * np.pi * 7.5) * gen
    return {5: don(z=-w), 13: don(z=w)}


def ari(s, c):
    """Havalanır, karnını öne kıvırıp iğnesini saplar."""
    H = s.H
    def f(t):
        hav = e(t, (0, 0), (0.2, 1), (0.6, .8), (0.95, 0))
        return dict(b=(0, H * .38 * hav, H * e(t, (0, 0), (0.2, -.15), (0.38, .5), (0.52, .45), (0.95, 0))), piv=(0, .6 * H, 0), R=don(x=e(t, (0, 0), (0.2, 14), (0.38, -58), (0.52, -50), (0.9, 0))),
                    d=bir(_ari_kanat(t, hav), {37: don(x=e(t, (0, 0), (0.38, 38), (0.52, 34), (0.9, 0)))}),
                    ayak={i: ((0, 0, 0), e(t, (0.02, 0), (0.14, 1), (0.74, 1), (0.95, 0)), H * np.array([0, .1, -.06]) * hav) for i in range(len(s.bacaklar))})
    s.klip('attack', 1.0, f, 'alt')


# ---------------------------------------------------------------- yılanlar
def kobra(s, c):
    H = s.H; al = [12, 13, 14]; or_ = [15, 16, 17]; us = [18, 19, 20]
    def f(t):
        v = e(t, (0, 0), (0.24, -1), (0.36, 1), (0.46, .95), (0.95, 0))
        g = max(v, 0); r = max(-v, 0)
        return dict(b=(0, 0, H * (.25 * g - .06 * r)), d=bir(dag(al, x=52 * g - 14 * r), dag(or_, x=18 * g - 22 * r), dag(us, x=-62 * g + 34 * r), {23: don(x=-12 * g)}, dag([2, 3, 4, 5, 6, 7], y=14 * np.sin(t * 2 * np.pi))))
    s.klip('attack', 1.0, f, 'alt')
    def o(t):
        kal = e(t, (0, 0), (0.18, -24), (0.45, 0)); dus = e(t, (0.2, 0), (0.78, 1), (0.86, .94), (0.96, 1))
        kiv = np.sin(t * 16) * e(t, (0.1, 0), (0.3, 1), (1.0, 0)) * 12
        zn = [11, 12, 13, 14, 15, 16, 17, 18, 19, 20]
        yn = [(.1, 0, 1), (.5, 0, 1), (.8, -.03, 1), (.6, -.03, 1), (0, 0, 1), (-.7, 0, 1), (-1, 0, .8), (-1, .03, .5), (-.8, .05, .8), (-.5, .1, 1)]
        d = bir(dag([12, 13, 14], x=kal), duz(s, zn, yn, dus), {k: don(y=kiv + q * dus) for k, q in zip([2, 3, 4, 5, 6, 7], [14, 16, 6, -14, -22, -16])})
        return dict(d=d)
    s.klip('death', 1.4, o, 'alt')


def solucan(s, c):
    H = s.H
    # zincir gövdeden başa: 9 8 7 6 5 4 3; ama iskelette 3 köke bağlı, 4..9 ondan iner. Baş ve gövde ayrı oynatılır.
    def bas(aci, ile, yuk, yan=0):
        """Üst gövdeyi (1-5) boynun dibi (6) çevresinde döndürür; 6-9 yerde kalır."""
        R = don(x=aci, z=yan); q = s.p0[6]
        return R, q
    def yap(ad, sure, fn, yer):
        # 3 ve 1 köke bağlı: kökü gövde gibi döndürüp 6'dan aşağısını ters çevirerek yerde tutar
        def f(t):
            a, z, kafa, ek = fn(t)
            R = don(x=a, z=z); q = s.p0[6] + np.array([0, .1, 0])
            v = dict(R=R, piv=q, d={6: R.T, 5: don(x=-a * .1), 1: don(x=kafa)})
            v['d'][3] = don(x=0)
            v.update(ek); return v
        s.klip(ad, sure, f, yer)
    T = 1.0
    def yuru(t):
        w = 2 * np.pi * t / T; R = don(x=5 + 6 * np.sin(w), z=3 * np.cos(w), y=5 * np.cos(w)); 
        return dict(b=(0, 0, .04 * H * np.sin(w)), R=R, piv=s.p0[6], d={6: R.T, 1: don(x=-5 * np.sin(w - .8)), 7: don(y=5 * np.sin(w)), 8: don(y=-9 * np.sin(w - .7)), 9: don(y=8 * np.sin(w - 1.4))})
    s.klip('walk', T, yuru, 'alt', True)
    yap('attack', 1.05, lambda t: (e(t, (0, 0), (0.26, -17), (0.4, 27), (0.52, 25), (1.0, 0)), 0, e(t, (0, 0), (0.26, -16), (0.4, 14), (1.0, 0)), {}), 'alt')
    yap('death', 1.5, lambda t: (e(t, (0, 0), (0.22, -18), (0.75, 14), (1.0, 14)), e(t, (0.25, 0), (0.9, 76), (1.0, 71), (1.1, 76)), e(t, (0, 0), (0.2, -22), (0.7, 8), (1.0, 0)), {}), 'alt')


def sahmeran(s, c):
    H = s.H; go = [1, 2, 3, 4]; sac = [12, 13, 17, 19, 21, 24]
    kl = lambda a, b=0: {6: don(z=a), 8: don(x=b), 25: don(z=-a), 26: don(x=b)}
    yil = lambda t, g: {k: don(x=g * np.sin(t * 11 + k), z=g * np.cos(t * 9 + k)) for k in sac}
    T = 1.1; halka = list(range(28, 45))
    def yuru(t):
        w = 2 * np.pi * t / T
        return dict(b=(0, 0, .02 * H * np.sin(w)), d=bir({k: don(y=3.2 * np.sin(w - n * 1.3)) for n, k in enumerate(halka)}, {1: don(x=7 + 3 * np.sin(w)), 2: don(x=3, z=3 * np.cos(w)), 4: don(z=-4 * np.cos(w)), 10: don(x=-9 - 2 * np.sin(w))}, kl(9 + 7 * np.sin(w), -10)))
    s.klip('walk', T, yuru, 'alt', True)
    def f(t):
        v = e(t, (0, 0), (0.28, -1), (0.42, 1), (0.54, .9), (1.05, 0)); g = max(v, 0); r = max(-v, 0)
        return dict(d=bir(dag(go, x=48 * g - 20 * r), {5: don(x=8 * g - 10 * r), 10: don(x=-34 * g + 14 * r)}, {6: don(z=62 * r + 30 * g, x=-62 * g), 8: don(x=-30 * g - 24 * r), 25: don(z=-70 * r - 30 * g, x=-70 * g)}, yil(t, 10 * (g + r))))
    s.klip('attack', 1.1, f, 'alt')
    def o(t):
        r = e(t, (0, 0), (0.2, 1), (0.5, 0)); y = e(t, (0.3, 0), (1.0, 1), (1.12, .95), (1.25, 1))
        return dict(d=bir({1: don(x=-14 * r + 40 * y, z=-24 * y), 2: don(x=-8 * r + 28 * y, z=-24 * y), 3: don(x=16 * y, z=-18 * y), 4: don(x=12 * y, z=-10 * y), 10: don(x=-26 * r + 14 * y, z=-18 * y)}, kl(40 * r + 14 * y), yil(t, 14 * (1 - y))))
    s.klip('death', 1.6, o, 'alt')


# ---------------------------------------------------------------- kuşlar
def harpi(s, c):
    """İki ayaklı akbaba yaratığı: koşar adım, çift pençe savurma, dizlerinin üstüne çöküp yüzüstü düşme."""
    H = s.H; T = 0.8
    def y(t):
        f = 2 * np.pi * t / T; ayak, ad = {}, {}
        for i, sg in ((0, 1), (1, -1)):
            q = (t / T + (0 if sg > 0 else .5)) % 1
            if q < .55: z = .2 - .4 * (q / .55); yk = 0; a = e(q, (0, -12), (.12, 0), (.4, 6), (.55, 38))
            else:
                u = (q - .55) / .45; z = -.2 + .4 * (u * u * (3 - 2 * u)); yk = np.sin(u * np.pi) * .15; a = e(u, (0, 38), (.35, 48), (1, -12))
            ayak[i] = ((-sg * .03 * H, yk * H, z * H), 0, (0, 0, 0)); ad[i] = don(x=float(a))
        k = np.sin(f)
        return dict(b=(np.cos(f) * -.012 * H, (-.045 + .022 * np.cos(2 * f)) * H, 0), piv=(0, .5 * H, 0), R=don(x=7, y=-5 * k, z=2.5 * k), ayak=ayak, ayakd=ad,
                    d=bir({17: don(y=7 * k), 18: don(y=5 * k)}, dag([27, 28, 29], x=-5 + 5 * np.cos(2 * f), y=-7 * k), {19: don(x=26 * k), 20: don(x=-12 + 8 * k), 23: don(x=-26 * k), 24: don(x=-12 - 8 * k)}, dag([13, 14, 15], y=16 * k, x=-6 * np.cos(2 * f))))
    s.klip('walk', T, y, 'alt', True)
    def f(t):
        v = e(t, (0, 0), (0.24, -1), (0.38, 1), (0.5, .9), (1.0, 0)); g = max(v, 0); r = max(-v, 0)
        return dict(b=(0, -.05 * H * (g + r), H * (.2 * g - .05 * r)), piv=(0, .5 * H, 0), R=don(x=14 * g - 10 * r),
                    ayak={0: ((0, H * e(t, (0.22, 0), (0.3, .12), (0.38, 0), (.62, 0), (.75, .08), (.9, 0)), H * e(t, (0.22, 0), (0.38, .3), (0.62, .3), (0.9, 0))), 0, (0, 0, 0))},
                    d=bir({17: don(x=12 * g - 10 * r), 18: don(x=8 * g - 12 * r)}, {19: don(x=-125 * r - 62 * g, z=-26 * r + 16 * g), 20: don(x=-42 * r - 22 * g), 23: don(x=-125 * r - 62 * g, z=26 * r - 16 * g), 24: don(x=-42 * r - 22 * g)},
                          dag([27, 28, 29], x=-26 * r + 22 * g), dag([13, 14, 15], x=22 * g - 12 * r)))
    s.klip('attack', 1.05, f, 'alt')
    def o(t):
        r = e(t, (0, 0), (0.16, 1), (0.42, 0)); diz = e(t, (0.14, 0), (0.55, 1)); yt = e(t, (0.55, 0), (1.0, 1), (1.08, .95), (1.18, 1)); gev = e(t, (0.4, 0), (0.7, 1))
        ay = {i: ((0, 0, 0), gev, H * np.array([0, .24, -.2]) * diz * (1 - yt) + H * np.array([0, .02, .05]) * yt) for i in (0, 1)}
        return dict(b=(0, -.24 * H * diz, H * (-.05 * r - .3 * yt)), piv=(0, .5 * H, 0), R=don(x=-12 * r + 8 * diz + 70 * yt, z=8 * yt), yerde=e(t, (0.4, 0), (0.6, 1)), ayak=ay, ayakd={0: don(x=50 * diz + 20 * yt), 1: don(x=50 * diz + 20 * yt)},
                    d=bir({17: don(x=-14 * r + 6 * yt), 18: don(x=-8 * r)}, {19: don(x=-40 * r - 10 * yt, z=-48 * yt), 23: don(x=-40 * r - 10 * yt, z=62 * yt), 20: don(x=12 * yt), 24: don(x=4 * yt)}, dag([27, 28, 29], x=-34 * r + 24 * diz * (1 - yt) - 150 * yt, y=34 * yt), dag([13, 14, 15], x=-46 * yt + 14 * r)))
    s.klip('death', 1.6, o, 'olum')


def kartal(s, c):
    """Alev Kartalı: yürüme yerine kanat çırparak uçar; saldırırken sıçrayıp pençe ve gagayla vurur."""
    H = s.H; T = 0.8; bo = [33, 34, 35, 36, 37]
    def kan(ac, uc, geri=0): return {39: don(z=ac * .35, y=geri), 40: don(z=ac * .65), 41: don(z=uc), 44: don(z=-ac * .35, y=-geri), 45: don(z=-ac * .65), 46: don(z=-uc)}
    ucayak = {i: ((0, 0, 0), 1, (0, 0, 0)) for i in range(2)}
    kuy = {1: 0, 4: 0, 7: 0, 10: 0, 13: 0}
    def y(t):
        f = 2 * np.pi * t / T
        return dict(b=(0, H * (.06 - .06 * np.cos(f + .5)), 0), piv=(0, .55 * H, 0), R=don(x=34 + 3 * np.sin(f)),
                    d=bir(kan(46 + 40 * np.cos(f), 12 + 30 * np.cos(f - .9)), dag(bo, x=-30 - 4 * np.sin(f)), {19: don(x=22), 25: don(x=22), 21: don(x=26), 27: don(x=26), 37: don(x=6)}, {k: don(x=8 * np.sin(f - 1.2)) for k in kuy}))
    s.bacaklar = []
    s.klip('walk', T, y, None, True)
    def f(t):
        hav = e(t, (0.12, 0), (0.28, 1), (0.42, .9), (0.7, 0)); ac = e(t, (0, 0), (0.22, 78), (0.36, 16), (0.52, 70), (0.72, 20), (0.95, 0))
        v = e(t, (0, 0), (0.24, -1), (0.38, 1), (0.48, .9), (0.95, 0)); g = max(v, 0); r = max(-v, 0)
        return dict(b=(0, H * .3 * hav, H * (.36 * g - .08 * r)), piv=(0, .5 * H, 0), R=don(x=-20 * r - 14 * g),
                    d=bir(kan(ac, ac * .3), {33: don(x=-24 * r + 34 * g), 34: don(x=-14 * r + 30 * g), 35: don(x=14 * r), 36: don(x=16 * r - 26 * g), 37: don(x=10 * r - 18 * g)}, {19: don(x=-48 * hav), 25: don(x=-36 * hav), 21: don(x=20 * hav), 27: don(x=20 * hav)}))
    s.klip('attack', 1.0, f, 'alt')
    def o(t):
        r = e(t, (0, 0), (0.16, 1), (0.45, 0)); y = e(t, (0.22, 0), (0.75, 1), (0.84, .95), (0.95, 1)); bs = e(t, (0.4, 0), (0.95, 1), (1.05, .92), (1.15, 1))
        return dict(b=(0, 0, -.25 * H * y), piv=(0, .5 * H, 0), R=don(x=-14 * r + 74 * y, z=14 * y), yerde=e(t, (0.25, 0), (0.6, 1)),
                    d=bir(kan(70 * r + 52 * y, 20 * r + 18 * y, 10 * y), dag(bo, x=-20 * r - 20 * bs, y=60 * bs, z=-20 * bs), {19: don(x=-6 * y), 25: don(x=-22 * y), 20: don(x=-4 * y), 26: don(x=14 * y)}))
    s.klip('death', 1.5, o, 'olum')


def kanatli(s, c):
    """Akbaba, ejder yavrusu, yarasa: dinlenme pozunda kanatları açık iki ayaklılar. Beklerken kanatlar yana iner (havada=True:
    asılı kalıp çırpar), yürürken alçaktan uçar, vururken kanat açıp atılır, ölünce kanatları serili yüzüstü düşer.
    sol/sag: kanadın [kök, dirsek, uç...] kemikleri; bacaklar: (kalça, diz, bilek)."""
    H = s.H; T = c.get('adim', .8); L, R_ = c['sol'], c['sag']; bo = c['boyun']; ku = c['kuyruk']; hv = c.get('havada', False)
    nb = len(s.bacaklar); my = c.get('govde_y', .5) * H; yk = c.get('yuk', .12); eg = c.get('egik', 26); gn = c.get('genlik', 40)
    ka = c.get('kapa', (-48, 34, 30))      # beklerken: aşağı inme, geri dönme, dirsekten kıvrılma
    def kan(z1, z2=0, y1=0, y2=0, x1=0):
        d = {L[0]: don(z=z1, y=y1, x=x1), R_[0]: don(z=-z1, y=-y1, x=x1), L[1]: don(z=z2, y=y2), R_[1]: don(z=-z2, y=-y2)}
        return d
    def bacak(w, geri=.12, yukari=.10):    # gövdeye bağlı, havada geriye sarkan ayaklar
        return {i: ((0, 0, 0), w, (0, yukari * H, -geri * H)) for i in range(nb)}
    def cirp(f, g=1.0): return kan(6 + gn * g * np.cos(f), gn * .55 * g * np.cos(f - 1.0), 4 * np.sin(f), 0, 6 * np.sin(f))
    # ---- bekleme
    def bek(t):
        if hv:
            f = 2 * np.pi * t / T
            return dict(b=(0, H * (yk * .8 - .05 * np.cos(f + .5)), 0), piv=(0, my, 0), R=don(x=4 + 2 * np.sin(f)), ayak=bacak(1, .05, .04), d=bir(cirp(f, .8), dag(bo, x=-3 * np.sin(f)), dag(ku, x=8 * np.sin(f - 1))))
        w = 2 * np.pi * t / TB; n = np.sin(w); bak = e(t, (0, 0), (.9, 0), (1.3, 1), (2.2, 1), (2.6, -.6), (3.3, -.6), (3.7, 0))
        return dict(b=(0, -.008 * H * (1 + n), 0), piv=(0, my, 0), R=don(x=1.5 * n), d=bir(kan(ka[0] + 2.5 * n, 0, ka[1], ka[2] + 2 * n), dag(bo, x=-3 * n, y=24 * bak, z=5 * bak), dag(ku, y=9 * np.sin(w - .8), x=2 * n)))
    TB = 4.0
    s.klip('idle', T if hv else TB, bek, None if hv else 'alt', True)
    # ---- uçuş (yürüme)
    def uc(t):
        f = 2 * np.pi * t / T
        return dict(b=(0, H * (yk - .06 * np.cos(f + .5)), 0), piv=(0, my, 0), R=don(x=eg + 3 * np.sin(f)), ayak=bacak(1), d=bir(cirp(f), dag(bo, x=-eg * .9 - 4 * np.sin(f)), dag(ku, x=9 * np.sin(f - 1.2) + c.get('kuyruk_uc', 0))))
    s.klip('walk', T, uc, None, True)
    # ---- saldırı: kanatlar havaya, geri çekilme, atılıp gaga/diş
    def f(t):
        hav = e(t, (0, 0), (0.24, 1), (0.42, .85), (0.75, 0)); v = e(t, (0, 0), (0.24, -1), (0.38, 1), (0.5, .9), (0.95, 0)); g = max(v, 0); r = max(-v, 0)
        ac = e(t, (0, ka[0] if not hv else 0), (0.22, 48), (0.38, -26), (0.52, 34), (0.95, ka[0] if not hv else 0)); kp = 0 if hv else e(t, (0, 1), (0.16, 0), (0.7, 0), (0.95, 1))
        return dict(b=(0, H * (.16 * hav + (yk * .8 if hv else 0)), H * (.36 * g - .1 * r)), piv=(0, my, 0), R=don(x=-20 * r + 12 * g), ayak=bacak(1 if hv else hav, -.1, .08),
                    d=bir(kan(ac, ac * .3, ka[1] * kp, ka[2] * kp), dag(bo, x=-46 * r + 34 * g), dag(ku, x=-20 * r + 14 * g)))
    s.klip('attack', 1.0, f, None if hv else 'alt')
    def dr(t):
        g = e(t, (0, 0), (0.1, 1), (0.22, .7), (0.5, 0)); kp = 0 if hv else 1
        return dict(b=(0, H * ((yk * .8 if hv else 0) - .03 * g), -.09 * H * g), piv=(0, my, 0), R=don(x=-9 * g, z=6 * g), ayak=bacak(1 if hv else 0, .05, .04), d=bir(kan(ka[0] * kp + 30 * g, 0, ka[1] * kp, ka[2] * kp), dag(bo, x=-24 * g, y=22 * g), dag(ku, x=16 * g)))
    s.klip('hit', 0.5, dr, None if hv else 'alt')
    # ---- ölüm
    ol = c.get('olum', dict(kok=(4, 0), dirsek=(6, 0), boyun=(-30, 50), don=78))
    def o(t):
        r = e(t, (0, 0), (0.16, 1), (0.42, 0)); y = e(t, (0.22, 0), (0.78, 1), (0.86, .95), (0.96, 1)); bs = e(t, (0.4, 0), (0.95, 1), (1.05, .92), (1.15, 1)); kp = 0 if hv else (1 - y) * (1 - r)
        return dict(b=(0, H * (yk * .8 if hv else 0) * (1 - y), -.2 * H * y), piv=(0, my, 0), R=don(x=-14 * r + ol['don'] * y, z=9 * y), yerde=e(t, (0.3, 0), (0.7, 1)), ayak=bacak(e(t, (0.1, 1 if hv else 0), (0.5, 1)), .06, .02),
                    d=bir(kan(ka[0] * kp + 58 * r + ol['kok'][0] * y, 16 * r + ol['dirsek'][0] * y, ka[1] * kp + ol['kok'][1] * y, ka[2] * kp + ol['dirsek'][1] * y), dag(bo, x=-20 * r + ol['boyun'][0] * bs, y=ol['boyun'][1] * bs), dag(ku, x=14 * r + ol.get('kuyruk', 0) * y)))
    s.klip('death', 1.5, o, 'olum')


# ---------------------------------------------------------------- dokunaçlılar
def suluk(s, c):
    H = s.H; T = 1.2
    kol = [([7, 8], -1), ([10, 11], 1), ([14, 15], -1), ([18, 19], -1), ([29, 30], 1), ([33, 34], -1), ([38, 39], 1), ([21, 22], -1), ([24, 25], 1), ([31, 32], 0), ([4], 1), ([3], -1), ([5], 1)]
    def dal(t, f, g, sac=0, one=0):
        d = {}
        for n, (z, sg) in enumerate(kol):
            a = .35 if z[0] in (18, 21, 24) else 1      # yere yakın kollar az oynar, aşağı inmez
            for m, k in enumerate(z): d[k] = don(z=sg * (g * a * np.sin(f - n * .9 - m * .9) + sac * a), x=g * .7 * a * np.cos(f - n * 1.3 - m * .9) + (one if a == 1 else min(one, 0) * .5))
        return d
    def y(t):
        f = 2 * np.pi * t / T; i = np.sin(f)
        return dict(b=(0, 0, .05 * H * np.sin(f - .6)), olcek=(1 - .05 * i, 1 + .07 * i, 1 + .06 * np.cos(f)), d=bir({1: don(x=9 * np.sin(f), z=3 * np.cos(f)), 2: don(x=8 * np.sin(f - .9), z=-4 * np.cos(f))}, dal(t, f, 17)))
    s.klip('walk', T, y, None, True)
    def a(t):
        v = e(t, (0, 0), (0.26, -1), (0.4, 1), (0.52, .9), (1.0, 0)); g = max(v, 0); r = max(-v, 0)
        return dict(b=(0, 0, H * (.24 * g - .06 * r)), olcek=(1 + .06 * r - .05 * g, 1 - .12 * r + .06 * g, 1 + .08 * g), d=bir({1: don(x=20 * g - 12 * r), 2: don(x=24 * g - 16 * r), 32: don(x=-20 * g)}, dal(t, 12 * t, 8 * (g + r), 26 * r - 14 * g, 38 * g - 30 * r)))
    s.klip('attack', 1.05, a, None)
    def o(t):
        r = e(t, (0, 0), (0.18, 1), (0.42, 0)); y = e(t, (0.2, 0), (1.05, 1), (1.15, .96), (1.25, 1))
        return dict(olcek=(1 + .3 * y - .06 * r, 1 - .66 * y + .1 * r, 1 + .3 * y - .06 * r), d=bir({1: don(x=-14 * r + 10 * y, z=10 * y), 2: don(x=-12 * r + 26 * y, z=14 * y)}, dal(t, 14 * t, 14 * (1 - y), 24 * r - 40 * y, 22 * y)))
    s.klip('death', 1.5, o, 'alt')


def sarmasik(s, c):
    H = s.H; T = 1.2
    kol = [([2, 3, 4], -1), ([6, 7, 8, 9], -1), ([10, 12, 13], -1), ([18, 19], 1), ([22, 23, 24, 25], 1)]
    def dal(f, g, sac=0, one=0):
        d = {}
        for n, (z, sg) in enumerate(kol):
            for m, k in enumerate(z): d[k] = don(z=sg * (g * np.sin(f - n * 1.1 - m * .8) + sac), x=g * .8 * np.cos(f - n * 1.4 - m * .8) + one)
        return d
    def y(t):
        f = 2 * np.pi * t / T
        return dict(b=(0, .035 * H * abs(np.sin(f)), .03 * H * np.sin(2 * f)), R=don(z=5 * np.sin(f), x=3 + 3 * np.sin(2 * f), y=4 * np.cos(f)), d=bir({1: don(x=6 * np.sin(2 * f - 1), z=-4 * np.sin(f)), 16: don(x=-10 * max(np.sin(f), 0), y=8 * np.sin(f)), 14: don(x=-10 * max(-np.sin(f), 0), y=8 * np.sin(f))}, dal(f, 11)))
    s.klip('walk', T, y, 'alt', True)
    def a(t):
        v = e(t, (0, 0), (0.26, -1), (0.39, 1), (0.5, .92), (1.0, 0)); g = max(v, 0); r = max(-v, 0)
        return dict(b=(0, 0, H * (.2 * g - .05 * r)), piv=(0, 0, 0), R=don(x=17 * g - 13 * r), d=bir({1: don(x=20 * g - 20 * r)}, {16: don(x=-26 * r + 6 * g)}, dal(12 * t, 6 * (g + r), 16 * r - 10 * g, 26 * g - 22 * r)))
    s.klip('attack', 1.05, a, 'alt')
    def o(t):
        r = e(t, (0, 0), (0.18, 1), (0.42, 0)); y = e(t, (0.2, 0), (1.05, 1), (1.15, .96), (1.25, 1))
        return dict(olcek=(1 + .16 * y, 1 - .5 * y + .05 * r, 1 + .16 * y), R=don(x=-9 * r + 8 * y, z=13 * y), d=bir({1: don(x=-18 * r + 30 * y, z=10 * y)}, dal(14 * t, 10 * (1 - y), 16 * r - 24 * y, 14 * y)))
    s.klip('death', 1.5, o, 'olum')


# ---------------------------------------------------------------- yürüyüşler (Tripo'nunki yere batanlara)
def _adim(q, boy, yuk, basma=.55):
    """Adım döngüsü (q 0-1): ayak yerde geri kayar, sonra kalkıp öne gelir → (yükseklik, ileri)."""
    if q < basma: return 0.0, boy * (.5 - q / basma)
    u = (q - basma) / (1 - basma)
    return yuk * np.sin(u * np.pi), boy * (-.5 + u * u * (3 - 2 * u))


def yuru_bocek(s, c):
    """Çapraz bacaklar sırayla: örümcek, akrep, kükürt böceği."""
    H = s.H; T = c.get('adim', .55); faz = c['faz']
    def f(t):
        w = 2 * np.pi * t / T; ay = {}
        for i in range(len(s.bacaklar)):
            y, z = _adim((t / T + faz[i]) % 1, .42 * H, .2 * H); ay[i] = ((0, y, z), 0, (0, 0, 0))
        return dict(b=(0, H * .02 * np.cos(2 * w), 0), piv=(0, .4 * H, 0), R=don(x=1.5 * np.cos(2 * w), y=3 * np.sin(w), z=2 * np.sin(w)), ayak=ay, d=c.get('ek_yuru', lambda w: {})(w))
    s.klip('walk', T, f, 'alt', True)


def kos_dort(s, c):
    """Dört nala koşu: arka ayaklar birlikte iter, gövde uzar, ön ayaklar karşılar; omurga açılıp kapanır."""
    H = s.H; T = c.get('kos', .5); B = c.get('kos_boy', .95) * H; sol = [s.p0[b[2]][0] > np.mean([s.p0[x[2]][0] for x in s.bacaklar]) for b in s.bacaklar]
    def f(t):
        q = t / T; w = 2 * np.pi * q; ay = {}
        for i in range(4):
            on = c['on'][i]; y, z = _adim((q + (.5 if on else 0) + (.1 if sol[i] else 0)) % 1, B, (.22 if on else .18) * H, .36)
            ay[i] = ((0, y, z + (.04 if on else -.02) * H), 0, (0, 0, 0))
        a = np.sin(w - .3)
        return dict(b=(0, H * (.05 * np.cos(2 * w + .6) - c.get('kos_cok', .05)), .03 * H * np.sin(w)), piv=(0, 0, 0), R=don(x=6 * a), ayak=ay,
                    d=bir(dag(c.get('omurga', []), x=9 * np.cos(w)), dag(c['boyun'], x=-9 * a + c.get('kos_bas', 6)), dag(c.get('kuyruk', []), x=c.get('kos_kuyruk', 26) + 9 * np.sin(w - 1.2))))
    s.klip('run', T, f, 'alt', True)


def yuru_dort(s, c):
    """Çapraz tırıs; omurga ve kuyruk yılankavi (semender)."""
    H = s.H; T = c.get('adim', .7); faz = [0, .5, .5, 0]
    def f(t):
        w = 2 * np.pi * t / T; ay = {}
        for i in range(4):
            y, z = _adim((t / T + faz[i]) % 1, .5 * H, .16 * H); ay[i] = ((0, y, z), 0, (0, 0, 0))
        return dict(b=(0, H * .02 * np.cos(2 * w), 0), piv=(0, 0, 0), R=don(y=6 * np.sin(w), z=2.5 * np.sin(w)), ayak=ay,
                    d=bir(dag(c['omurga'], y=-12 * np.sin(w)), dag(c['boyun'], y=5 * np.sin(w)), {k: don(y=9 * np.sin(w - .8 * n - .6)) for n, k in enumerate(c['kuyruk'])}))
    s.klip('walk', T, f, 'alt', True)


def zipla(s, c):
    """Tavşan ve kurbağa: arka ayaklarla itip zıplayarak ilerler."""
    H = s.H; T = c.get('adim', .6); yk = c.get('zipla', .26)
    def f(t):
        q = t / T
        hav = np.sin(np.clip((q - .2) / .55, 0, 1) * np.pi)
        egim = e(q, (0, 0), (.14, 5), (.32, -15), (.55, 0), (.72, 11), (.86, 4), (1, 0)) * c.get('egim', 1)
        cok = e(q, (0, .5), (.12, 1), (.24, 0), (.7, 0), (.85, .8), (1, .5)) * .1 * H
        ay = {}
        for i in range(4):
            if c['on'][i]: y, z = e(q, (0, (0, -.05)), (.14, (0, -.16)), (.3, (.24, .02)), (.5, (yk + .08, .24)), (.7, (0, .2)), (1, (0, -.05))) * H
            else: y, z = e(q, (0, (0, .12)), (.2, (0, -.1)), (.34, (.12, -.3)), (.55, (yk + .06, -.16)), (.8, (.02, .16)), (.86, (0, .16)), (1, (0, .12))) * H
            ay[i] = ((0, y, z), 0, (0, 0, 0))
        return dict(b=(0, yk * H * hav - cok, 0), piv=(0, .4 * H, 0), R=don(x=egim), ayak=ay,
                    d=bir(dag(c['omurga'], x=e(q, (0, 6), (.3, -10), (.55, 0), (.8, 10), (1, 6)) * c.get('egim', 1)), dag(c['boyun'], x=-egim * .8), c.get('ek_yuru', lambda w: {})(2 * np.pi * q)))
    s.klip('walk', T, f, 'alt', True)


def uc_ari(s, c):
    """Eşekarısı yürümek yerine uçar: hızlı kanat, sarkık bacaklar."""
    H = s.H; T = 0.8
    def f(t):
        w = 2 * np.pi * t / T; k = 30 * np.sin(w * 6)
        return dict(b=(0, H * (.42 + .05 * np.sin(w)), 0), piv=(0, .6 * H, 0), R=don(x=12, z=3 * np.sin(w)), d={5: don(z=-k + 8), 13: don(z=k - 8), 6: don(z=-k * .3), 14: don(z=k * .3), 37: don(x=-8)},
                    ayak={i: ((0, 0, 0), 1, H * np.array([0, .07, -.05 + .01 * np.sin(w + i)])) for i in range(len(s.bacaklar))})
    s.klip('walk', T, f, None, True)


# ---------------------------------------------------------------- özel ölümler
def duz(s, zincir, yonler, w):
    """Zincirdeki her kemiği verilen dünya yönüne yatırır (w: 0-1); sonuç göreli dönüş. Gövde dönmüyor sayılır.
    Önce öne yatırılır, sonra yana çevrilir: karın altta kalır (kobranın yassı boynu yan dönüp yere batmaz)."""
    d, onceki = {}, I3
    for n, k in enumerate(zincir):
        uc = zincir[n + 1] if n + 1 < len(zincir) else None
        v = s.p0[uc] - s.p0[k] if uc is not None else s.p0[k] - s.p0[zincir[n - 1]]
        x, y, z = yonler[n]; D = arasi_kuat(I3, don(y=np.degrees(np.arctan2(x, z))) @ arasi(v, np.array([0, y, np.hypot(x, z)])), w)
        d[k] = onceki.T @ D; onceki = D
    return d


def yayil(s, c):
    """Semender: silkinip kıvranır, bacakları iki yana açılır, gövdesi ve başı yere yapışır."""
    H = s.H; ku = c['kuyruk']
    def f(t):
        r = e(t, (0, 0), (0.16, 1), (0.42, 0)); y = e(t, (0.25, 0), (0.7, 1), (0.78, .93), (0.9, 1)); b = e(t, (0.4, 0), (0.95, 1), (1.04, .94), (1.14, 1))
        kv = np.sin(t * 17) * e(t, (0.05, 0), (0.25, 1), (1.05, 0))
        ay = {i: (((1 if s.p0[u][0] > s.p0[0][0] - .17 else -1) * .22 * H * y, 0, (.1 if c['on'][i] else -.2) * H * y), 0, (0, 0, 0)) for i, (_, _, u) in enumerate(s.bacaklar)}
        return dict(b=(0, -.2 * H * y, 0), piv=(0, .3 * H, 0), R=don(x=-10 * r + 9 * y, y=7 * kv, z=-9 * y + 6 * kv), ayak=ay,
                    d=bir(dag(c['omurga'], y=16 * kv - 10 * y, x=7 * y), dag(c['boyun'], x=-22 * r + 24 * b, z=26 * b, y=10 * kv - 22 * b), {k: don(y=12 * kv * (-1) ** n - 9 * y) for n, k in enumerate(ku)}))
    s.klip('death', 1.4, f, 'alt')


def ejder_olum(s, c):
    """Kükrer gibi doğrulur, bacakları açılıp karnının üstüne yığılır; boyun, kuyruk ve kanatlar yere serilir."""
    H = s.H
    def f(t):
        r = e(t, (0, 0), (0.2, 1), (0.5, 0)); y = e(t, (0.3, 0), (0.8, 1), (0.88, .94), (0.98, 1)); b = e(t, (0.5, 0), (1.15, 1), (1.24, .95), (1.34, 1)); k = e(t, (0.45, 0), (1.25, 1))
        ay = {}
        for i, (a, _, u) in enumerate(s.bacaklar):
            sg = 1 if s.p0[u][0] > 0 else -1
            ay[i] = ((sg * .16 * H * y, 0, (.12 if c['on'][i] else -.14) * H * y), 0, (0, 0, 0))
        kn = {41: don(z=26 * r - 58 * k, y=22 * k), 42: don(z=8 * r - 18 * k), 43: don(z=-16 * k), 54: don(z=-26 * r + 66 * k, y=-30 * k), 55: don(z=-8 * r + 14 * k), 56: don(z=16 * k)}
        return dict(b=(0, -.25 * H * y, .02 * H * y), piv=(0, .3 * H, c['kalca']), R=don(x=-13 * r + 2 * y, z=5 * y), ayak=ay,
                    d=bir({77: don(x=-20 * r + 62 * b, y=16 * b), 78: don(x=-14 * r + 26 * b, y=14 * b), 79: don(x=-10 * r - 20 * b), 80: don(x=14 * r - 24 * b, y=12 * b), 81: don(x=-12 * b, z=16 * b)}, kn,
                          {n: don(x=-a * y, y=7 * y) for n, a in zip([9, 10, 11, 12, 13, 14, 15], [2, 4, 0, 8, 14, 14, 16])}))
    s.klip('death', 1.7, f, 'alt')


ON4 = [0, 0, 1, 1]
YARATIK = {
    # bacaklar: (kalça, diz, bilek); on: ön ayak mı; kalca: gövde dönüş merkezi (z)
    'boz_kurt': dict(b=[(1, 2, 3), (5, 6, 7), (20, 21, 22), (25, 26, 27)], on=ON4, kalca=-.35, boyun=[30, 31, 32, 33], kuyruk=[10, 11, 12], omurga=[14, 15, 16], yan=-1, kuyruk_ac={10: dict(z=-46)}, f=[kos_dort, isir, dort_olum]),
    'boz_ayi': dict(b=[(4, 5, 6), (9, 10, 11), (18, 19, 20), (25, 26, 27)], on=ON4, kalca=-.9, boyun=[30, 31], omurga=[14, 15, 16], pence=2, pence2=3, kos=.62, kos_boy=.7, f=[kos_dort, pence, dort_olum]),
    'yaban_domuzu': dict(b=[(3, 4, 5), (6, 7, 8), (15, 16, 17), (20, 21, 22)], on=ON4, kalca=-.5, boyun=[24, 25, 26], kuyruk=[2], omurga=[10, 11, 12], kos=.42, kos_boy=.85, kos_kuyruk=0, f=[kos_dort, tos, dort_olum]),
    'ates_semenderi': dict(b=[(8, 9, 10), (13, 14, 15), (24, 25, 26), (29, 30, 31)], on=ON4, kalca=-.25, boyun=[36], kuyruk=[1, 2, 3, 4], omurga=[21, 22], guc=.9, com=.06, f=[yuru_dort, isir, yayil]),
    'bataklik_kurbagasi': dict(b=[(10, 11, 12), (4, 5, 6), (17, 18, 19), (21, 22, 23)], on=ON4, kalca=-.35, boyun=[24, 25], omurga=[15], guc=1.1, com=.08, govde_y=.4, zip=.3, kiv=(1.0, .3, 1.0), adim=.7, zipla=.3, egim=.7, f=[zipla, isir, bocek_olum]),
    'cayir_tavsani': dict(b=[(2, 3, 4), (7, 8, 9), (16, 17, 18), (21, 22, 23)], on=ON4, kalca=-.25, boyun=[25, 26], kuyruk=[12], omurga=[13, 14], guc=.9, adim=.5, ek_yuru=lambda w: {28: don(x=-14 - 12 * np.cos(w)), 30: don(x=-14 - 12 * np.cos(w + .4))}, f=[zipla, isir, dort_olum]),
    'demir_tulpar': dict(b=[(10, 11, 12), (14, 15, 16), (24, 25, 26), (29, 30, 31)], on=ON4, kalca=-.5, boyun=[28, 33], kuyruk=[2, 3], omurga=[18, 19], kos=.55, kos_boy=.85, kos_kuyruk=18, f=[kos_dort, sahlan, dort_olum]),
    'kul_ejderi': dict(b=[(1, 2, 3), (17, 18, 19), (29, 30, 31), (68, 69, 71)], on=ON4, kalca=-.2, boyun=[77, 78, 79, 80], kuyruk=[9, 10, 11, 12, 13, 14, 15], omurga=[25, 26], kos=.7, kos_boy=.6, kos_kuyruk=6, kos_bas=0, f=[kos_dort, ejder, ejder_olum]),
    'dev_orumcek': dict(b=[(10, 12, 14), (16, 17, 18), (27, 28, 30), (42, 43, 45), (2, 3, 4), (20, 22, 24), (32, 33, 35), (37, 38, 40)], govde_y=.45, faz=[0, .5, .25, .75, .5, .25, .75, 0], f=[yuru_bocek, orumcek, bocek_olum]),
    'kara_cam_akrebi': dict(b=[(5, 6, 7), (9, 10, 11), (13, 14, 15), (22, 23, 24), (29, 30, 31)], govde_y=.35, zip=.4, adim=.6, faz=[0, .5, .15, .5, .85], ek_yuru=lambda w: {17: don(z=5 * np.sin(w), x=3 * np.cos(2 * w)), 18: don(z=5 * np.sin(w - .6)), 25: don(y=6 * np.sin(w)), 32: don(y=6 * np.sin(w + .8))}, f=[yuru_bocek, akrep, bocek_olum]),
    'kukurt_bocegi': dict(b=[(12, 13, 14), (15, 16, 17), (18, 19, 20), (21, 22, 23)], govde_y=.45, kalca=-.4, boyun=[25], eg=20, kal=26, guc=.8, zip=.4, adim=.6, faz=[0, .5, .5, 0], ek_yuru=lambda w: {25: don(x=3 * np.cos(2 * w), y=-4 * np.sin(w)), 7: don(y=14 * np.sin(w)), 9: don(y=14 * np.sin(w))}, f=[yuru_bocek, tos, bocek_olum]),
    'dev_esekarisi': dict(b=[(21, 22, 24), (25, 26, 28), (29, 31, 32), (33, 35, 36), (38, 39, 40)], govde_y=.55, zip=.5, ek_olum=lambda t: {5: don(z=24 * e(t, (0.2, 0), (0.6, 1)), y=-30 * e(t, (0.2, 0), (0.6, 1))), 13: don(z=-24 * e(t, (0.2, 0), (0.6, 1)), y=30 * e(t, (0.2, 0), (0.6, 1)))}, f=[uc_ari, ari, bocek_olum]),
    'quaternius/kurt': dict(b=[(18, 19, 20), (22, 23, 24), (5, 6, 7), (9, 10, 11)], on=ON4, kalca=-1.76, boyun=[2, 3], kuyruk=[13, 14, 15, 16], omurga=[1], yan=-1, f=[isir, darbe, dort_olum]),
    'kobra': dict(f=[kobra]), 'solucan': dict(f=[solucan]), 'sahmeran': dict(f=[sahmeran]),
    'harpi': dict(b=[(2, 3, 4), (7, 8, 9)], f=[harpi]), 'alev_kartali': dict(b=[], f=[kartal]),
    'tilki': dict(b=[(1, 2, 3), (5, 6, 7), (16, 17, 18), (26, 27, 28)], on=ON4, kalca=-.2, boyun=[20, 21], kuyruk=[30, 31, 32], omurga=[11, 12, 13], f=[kos_dort, isir, darbe, dort_olum]),
    'tavsan': dict(b=[(6, 7, 8), (9, 10, 11), (15, 16, 17), (20, 21, 22)], on=ON4, kalca=-.25, boyun=[25, 26], kuyruk=[5], omurga=[13, 14], guc=.9, adim=.5, ek_yuru=lambda w: {29: don(x=-14 - 12 * np.cos(w))}, f=[zipla, isir, darbe, dort_olum]),
    'akbaba': dict(b=[(9, 10, 11), (21, 22, 23)], kapa=(-56, 48, 62), sol=[40, 41], sag=[35, 36], boyun=[32, 33], kuyruk=[19, 20], olum=dict(kok=(-6, 0), dirsek=(-10, 0), boyun=(-10, 55), don=50, kuyruk=-34), f=[kanatli]),
    'ejder_yavrusu': dict(b=[(12, 13, 14), (19, 20, 21)], kapa=(-52, 30, 24), sol=[45, 46], sag=[29, 30], boyun=[61, 62, 63], kuyruk=[3, 4, 5, 6, 7], adim=.9, olum=dict(kok=(-14, 10), dirsek=(-14, 0), boyun=(-20, 60), don=66, kuyruk=-78), f=[kanatli]),
    'harpya': dict(b=[(3, 4, 7), (12, 13, 16)], kapa=(-30, 40, 40), sol=[25, 26], sag=[55, 56], boyun=[49, 50], kuyruk=[], adim=.85, genlik=34, olum=dict(kok=(-8, 0), dirsek=(-8, 0), boyun=(-20, 55), don=74), f=[kanatli]),
    'yarasa': dict(b=[(12, 14, 15), (18, 19, 20)], sol=[27, 28], sag=[39, 40], boyun=[25, 26], kuyruk=[2, 3], adim=.5, havada=True, yuk=.35, genlik=46, olum=dict(kok=(-46, 0), dirsek=(-30, 0), boyun=(-30, 40), don=70, kuyruk=-20), f=[kanatli]),
    'suluk_yigini': dict(f=[suluk]), 'zehirli_sarmasik': dict(f=[sarmasik]),
}


def onizle(g, klasor, ad, klipler, yaw=60, n=10, sz=230):
    from PIL import Image, ImageDraw
    out = Image.new('RGB', (sz * n, sz * len(klipler)))
    for r, k in enumerate(klipler):
        ch, d = g.clip(k)
        for i in range(n):
            t = d * i / (n - 1)
            T, R = g.pose(ch, t); es = g.S
            g.S = g.S.copy()
            for nd, yol, tt, v, _ in ch:
                if yol == 'scale': g.S[nd] = [np.interp(t, tt, v[:, q]) for q in range(3)]
            M = g.fk(T, R); g.S = es
            c = g.draw(M, yaw, sz, span=max(g.H * 1.9, np.ptp(g.P @ g.W0[g.joints[0]][:3, :3].T * 1.0, 0).max() * 1.0) if False else g.genis * 1.55)
            ImageDraw.Draw(c).text((4, 4), f'{k} {t:.2f}', fill=(0, 0, 0))
            out.paste(c, (i * sz, r * sz))
    out.save(os.path.join(klasor, ad.replace('/', '_') + '.jpg'), quality=88)


if __name__ == '__main__':
    a = sys.argv[1:]; on = None
    if '--onizleme' in a: k = a.index('--onizleme'); on = a[k + 1]; del a[k:k + 2]
    kok = a[0]
    for ad in a[1:] or YARATIK:
        c = YARATIK[ad]; g = Glb(os.path.join(kok, ad + '.glb'))
        s = Iskelet(g, c.get('b', []))
        for f in c['f']: f(s, c)
        g.genis = np.ptp(g.skin(g.W0), 0).max()
        g.kaydet(os.path.join(kok, ad + '.glb'))
        if on: onizle(g, on, ad, [k['name'] for k in g.j['animations'] if k['name'] in ('walk', 'attack', 'hit', 'death')])
        print(ad, [k['name'] for k in g.j['animations']], flush=True)
