"""Tanıtım videolarının müziği ve ses efektleri: hepsi burada hesaplanır, hazır kayıt yok (telif sorunu çıkmaz)."""
import numpy as np
from scipy.signal import butter, sosfilt, fftconvolve

SR = 48000
rng = np.random.default_rng(7)


def _n(sn): return int(round(sn * SR))
def _t(sn): return np.arange(_n(sn)) / SR
def gurultu(sn): return rng.standard_normal(_n(sn)).astype(np.float32)


def suz(x, tur, f, derece=2):
    return sosfilt(butter(derece, f, tur, fs=SR, output="sos"), x).astype(np.float32)


def zarf(sn, atak, sonum):
    """Hızlı yükselip üstel sönen zarf (sonum: 1/e süresi)."""
    t = _t(sn)
    return np.minimum(t / max(atak, 1e-4), 1) * np.exp(-np.maximum(t - atak, 0) / sonum) * np.minimum((sn - t) / 0.01, 1).clip(0, 1)


def kayan(sn, f0, f1, hiz):
    """f0'dan f1'e üstel inen sinüs (davul gövdesi, patlama altı)."""
    t = _t(sn)
    return np.sin(2 * np.pi * (f1 * t + (f0 - f1) * hiz * (1 - np.exp(-t / hiz))))


def testere(f, sn, ses=5, kayma=0.006, kesim=None):
    """Hafif akortsuz testere kümesi: yaylı ve bakırın ham sesi (bant sınırlı toplam)."""
    t = _t(sn); y = np.zeros(len(t), np.float32)
    ust = min(kesim or 9000, 12000) * 1.6
    for d in np.linspace(-kayma, kayma, ses):
        g = f * (1 + d); faz = rng.random()
        k = np.arange(1, max(2, int(ust / g)) + 1)[:40]
        for n in k: y += (np.sin(2 * np.pi * n * (g * t + faz)) / n).astype(np.float32)
    y /= ses
    return suz(y, "low", kesim) if kesim else y


# ---------- efektler (mono) ----------
def davul(guc=1.0):
    y = kayan(1.4, 130, 48, 0.05) * zarf(1.4, 0.002, 0.33) + 0.8 * suz(gurultu(1.4), "band", [180, 2600]) * zarf(1.4, 0.001, 0.045)
    return np.tanh(1.8 * y) * guc


def bum(sn=3.5):
    y = kayan(sn, 95, 27, 0.22) * zarf(sn, 0.004, 0.95) + 0.5 * suz(gurultu(sn), "low", 260) * zarf(sn, 0.004, 0.6)
    return np.tanh(1.7 * y)


def patlama():
    sn = 2.6
    y = 1.0 * bum(sn) + 0.7 * suz(gurultu(sn), "low", 1400) * zarf(sn, 0.004, 0.32) + 0.22 * suz(gurultu(sn), "band", [900, 5000]) * zarf(sn, 0.002, 0.12)
    cit = (rng.random(_n(sn)) > 0.9994) * rng.standard_normal(_n(sn))
    return np.tanh(1.3 * (y + 1.5 * suz(cit, "band", [700, 5000]) * zarf(sn, 0.1, 0.8)))


def islik(sn, f0, f1, q=0.5, tepe=0.6):
    """Bandı f0'dan f1'e süzülen gürültü: savurma, ok, meteor sesi."""
    x = gurultu(sn); y = np.zeros_like(x); adim = 24
    b = len(x) // adim + 1; pen = np.hanning(2 * b)
    x = np.pad(x, (b, 2 * b)); y = np.zeros_like(x)
    for i in range(adim + 1):
        f = f0 * (f1 / f0) ** (i / adim)
        p = x[i * b:(i + 2) * b] * pen
        y[i * b:(i + 2) * b] += suz(p, "band", [f * (1 - q / 2), min(f * (1 + q / 2), 20000)])
    y = y[b:b + _n(sn)]; t = np.linspace(0, 1, len(y))
    return y * np.where(t < tepe, (t / tepe) ** 2, ((1 - t) / (1 - tepe)) ** 1.5) * 2.0


def metal(sn=0.9, taban=1900):
    t = _t(sn); y = np.zeros(len(t))
    for o, g, s in [(1, 1, .22), (1.483, .8, .17), (2.11, .6, .12), (2.87, .5, .08), (3.61, .35, .06), (4.7, .25, .04)]:
        y += g * np.sin(2 * np.pi * taban * o * rng.uniform(.98, 1.02) * t) * np.exp(-t / s)
    y = 0.22 * y * np.minimum(t / .001, 1) + 0.6 * suz(gurultu(sn), "band", [2500, 9000]) * zarf(sn, 0.001, 0.02) + 0.5 * kayan(sn, 210, 90, .03) * zarf(sn, .002, .06)
    return y * np.minimum((sn - t) / .02, 1)


def girtlak(sn, f, bicim, pus=0.5, titreme=26, egri=None):
    """Yaratık gırtlağı: titrek alçak testere + soluk, ağız boşluğu bantlarından geçer."""
    t = _t(sn); u = t / sn
    p = f * (egri(u) if egri else 1) * (1 + 0.06 * suz(gurultu(sn), "low", 18) * 6)
    faz = np.cumsum(p) / SR
    k = sum(np.sin(2 * np.pi * n * faz) / n ** 0.7 for n in range(1, 26))
    k = k * (1 + 0.6 * np.sign(np.sin(2 * np.pi * titreme * t + 2 * np.sin(9 * t)))) / 2
    x = np.tanh(k) * (1 - pus * .5) + pus * gurultu(sn) * (0.6 + .4 * np.sin(2 * np.pi * titreme * t))
    y = sum(g * suz(x, "band", [a, b]) for a, b, g in bicim) + 0.4 * suz(x, "low", 160)
    return np.tanh(2.2 * y)


def kukreme():
    sn = 2.6; u = np.linspace(0, 1, _n(sn))
    y = girtlak(sn, 62, [(260, 560, 1.1), (700, 1300, .9), (1900, 3000, .35)], .7, 31, lambda v: .8 + .55 * np.sin(np.pi * np.minimum(v * 1.3, 1)) - .25 * v)
    return y * np.minimum(u / .06, 1) * np.minimum((1 - u) / .45, 1) ** 1.3


def hirilti():
    sn = 1.3; u = np.linspace(0, 1, _n(sn))
    return girtlak(sn, 48, [(180, 420, 1), (600, 1000, .5)], .45, 19) * np.sin(np.pi * u) ** .7


def yilan(): return islik(1.1, 5200, 7600, .7, .35) * (1 + .3 * np.sin(2 * np.pi * 34 * _t(1.1)))


def adim(): return np.tanh(1.5 * kayan(.9, 85, 34, .05) * zarf(.9, .003, .22) + .5 * suz(gurultu(.9), "low", 700) * zarf(.9, .002, .09))


def nal():
    """Birkaç atın dörtnala koşusu (3 sn, sona doğru söner)."""
    sn = 3.4; y = np.zeros(_n(sn) + SR)
    for at in range(3):
        bas = at * .11; hiz = .43 + .012 * at
        while bas < sn - .4:
            for d, g in ((0, 1), (.09, .8), (.18, .95)):
                v = (kayan(.16, 190, 70, .02) * zarf(.16, .002, .035) + .5 * suz(gurultu(.16), "band", [300, 1700]) * zarf(.16, .001, .02)) * g * rng.uniform(.6, 1)
                i = _n(bas + d + rng.uniform(-.008, .008)); y[max(i, 0):max(i, 0) + len(v)] += v
            bas += hiz
    y = y[:_n(sn)]; return y * np.minimum((sn - _t(sn)) / .8, 1)


def kosu():
    sn = 2.2; y = np.zeros(_n(sn) + SR)
    for _ in range(46):
        v = (kayan(.14, 130, 60, .02) * zarf(.14, .002, .03) + .7 * suz(gurultu(.14), "band", [250, 2200]) * zarf(.14, .001, .02)) * rng.uniform(.2, .7)
        i = _n(rng.uniform(0, sn - .2)); y[i:i + len(v)] += v
    y = y[:_n(sn)]; return y * np.minimum((sn - _t(sn)) / .6, 1)


def nara():
    sn = 1.7; u = np.linspace(0, 1, _n(sn)); y = 0
    for f in (98, 113, 124, 131, 147, 165):
        g = f * rng.uniform(.97, 1.03)
        y = y + np.roll(girtlak(sn, g, [(520, 880, 1), (1050, 1500, .7), (2400, 3100, .25)], .35, 7), _n(rng.uniform(0, .07)))
    return .4 * y * np.minimum(u / .08, 1) * np.minimum((1 - u) / .5, 1) ** 1.2


def buyu():
    t = _t(.8); return islik(.8, 500, 3800, .6, .75) * .8 + .12 * sum(np.sin(2 * np.pi * f * t) for f in (587, 880, 1175)) * (t / .8) ** 2 * np.minimum((.8 - t) / .1, 1)


def ates(): return np.tanh(1.6 * (suz(gurultu(1.4), "low", 1100) * zarf(1.4, .02, .32) + .7 * kayan(1.4, 120, 42, .08) * zarf(1.4, .004, .25)))


def buz():
    t = _t(1.1); y = .35 * suz(gurultu(1.1), "high", 4200) * zarf(1.1, .001, .07)
    for _ in range(14):
        b = rng.uniform(0, .28); f = rng.uniform(2300, 6800); u = np.maximum(t - b, 0)
        y = y + .1 * np.sin(2 * np.pi * f * u) * np.exp(-u / .1) * (t > b)
    return y * np.minimum((1.1 - t) / .05, 1)


def simsek():
    sn = 1.9; catlak = (rng.random(_n(sn)) > .996) * rng.standard_normal(_n(sn))
    y = suz(gurultu(sn), "high", 1500) * zarf(sn, .001, .05) + 1.6 * suz(catlak, "high", 900) * zarf(sn, .001, .2) + .9 * suz(gurultu(sn), "low", 240) * 2 * zarf(sn, .02, .5)
    return np.tanh(1.6 * y)


def kutsal():
    t = _t(1.8); y = sum(np.sin(2 * np.pi * f * t + i) * np.exp(-np.maximum(t - .05 * i, 0) / .55) * (t > .05 * i) for i, f in enumerate((587, 880, 1175, 1480, 1760)))
    return .16 * y * np.minimum(t / .01, 1) * np.minimum((1.8 - t) / .2, 1)


def nefes():
    sn = 2.2; u = np.linspace(0, 1, _n(sn)); x = gurultu(sn)
    y = suz(x, "low", 900) * 1.2 + .5 * suz(x, "band", [900, 3200]); y *= 1 + .4 * suz(gurultu(sn), "low", 14) * 8
    return np.tanh(1.4 * y * np.minimum(u / .06, 1) * np.minimum((1 - u) / .35, 1))


def meteor(): return np.tanh(1.6 * islik(1.0, 2600, 260, .8, .9)) + .4 * suz(gurultu(1.0), "low", 200) * np.linspace(0, 1, _n(1.0)) ** 2


EFEKT = {
    "nal": (nal, .8), "hirilti": (hirilti, .5), "yilan": (yilan, .45), "adim": (adim, .9), "kukreme": (kukreme, .85), "patlama": (patlama, 1.0),
    "savurma": (lambda: islik(.34, 700, 3000, .8, .6), .5), "kilic": (metal, .5), "yay": (lambda: islik(.4, 1400, 4200, .5, .25) + .5 * kayan(.4, 260, 150, .03) * zarf(.4, .001, .05), .55),
    "ok_isabet": (lambda: kayan(.35, 320, 110, .02) * zarf(.35, .001, .05) + .5 * suz(gurultu(.35), "band", [1200, 5000]) * zarf(.35, .001, .02), .5),
    "buyu": (buyu, .45), "ates": (ates, .7), "buz": (buz, .6), "simsek": (simsek, .7), "kutsal": (kutsal, .5), "meteor_dus": (meteor, .6),
    "nefes": (nefes, .75), "kosu": (kosu, .6), "nara": (nara, .6),
}


# ---------- müzik ----------
NOTA = {n: i for i, n in enumerate(["C", "C#", "D", "Eb", "E", "F", "F#", "G", "Ab", "A", "Bb", "B"])}
def hz(n): return 440 * 2 ** ((NOTA[n[:-1]] + 12 * (int(n[-1]) + 1) - 69) / 12)

# Re minör: Dm, Bb, F, C (son ölçülerde Gm, A): kök, akor sesleri
AKOR = {"Dm": ("D", ["D", "F", "A"]), "Bb": ("Bb", ["Bb", "D", "F"]), "F": ("F", ["F", "A", "C"]), "C": ("C", ["C", "E", "G"]), "Gm": ("G", ["G", "Bb", "D"]), "A": ("A", ["A", "C#", "E"])}


class Miks:
    def __init__(self, sure):
        self.sure = sure; n = _n(sure) + 6 * SR
        self.kuru = np.zeros((n, 2), np.float32); self.islak = np.zeros((n, 2), np.float32)

    def koy(self, y, t, guc=1.0, yan=0.0, yanki=.25):
        i = _n(t)
        if i < 0: y = y[-i:]; i = 0
        y = y[:len(self.kuru) - i]
        if len(y) == 0: return
        iki = np.stack([y * np.cos((yan + 1) * np.pi / 4), y * np.sin((yan + 1) * np.pi / 4)], 1).astype(np.float32) * 1.3 * guc
        self.kuru[i:i + len(y)] += iki; self.islak[i:i + len(y)] += iki * yanki

    def bitir(self):
        t = _t(2.8); ir = np.stack([suz(gurultu(2.8), "low", 5200) * np.exp(-t / .62) for _ in range(2)], 1); ir[:_n(.012)] *= .2
        ir /= np.sqrt((ir ** 2).sum(0))
        y = self.kuru + np.stack([fftconvolve(self.islak[:, k], ir[:, k])[:len(self.islak)] for k in (0, 1)], 1)
        return y[:_n(self.sure)]


def muzik(m, bolumler, vurus, son_vurus):
    """bolumler: [(başlangıç, akor, yoğunluk 0..1)], her biri bir sonrakine kadar sürer; vurus: çeyrek süresi (sn)."""
    for i, (b, ad, y) in enumerate(bolumler):
        bit = bolumler[i + 1][0] if i + 1 < len(bolumler) else son_vurus
        if bit - b < .05: continue
        kok, sesler = AKOR[ad]; sn = bit - b; t = _t(sn + .5)
        kenar = np.minimum(t / .12, 1) * np.minimum((sn + .5 - t) / .5, 1)
        # sürekli bas ve koro pedi
        m.koy(testere(hz(kok + "1"), sn + .5, 3, .004, 320 + 700 * y) * kenar, b, .15)
        for k, s in enumerate(sesler):
            p = testere(hz(s + "3"), sn + .5, 5, .009, 700 + 1500 * y)
            m.koy(p * kenar * (1 + .05 * np.sin(2 * np.pi * 5 * t)), b, .11 + .07 * y, (-.6, 0, .6)[k], .7)
            if y >= .8: m.koy(testere(hz(s + "4"), sn + .5, 5, .008, 2600) * kenar, b, .06, (.5, -.5, 0)[k], .7)   # üst yaylılar
        # bakır: yoğun yerde kök ve beşli vurgulu girer
        if y >= .55:
            br = np.minimum(t / .05, 1) * (.55 + .45 * np.exp(-t / .5)) * np.minimum((sn + .5 - t) / .5, 1)
            for s, g in ((kok + "2", 1), (sesler[2] + "2", .7), (kok + "3", .6)):
                m.koy(np.tanh(1.5 * testere(hz(s), sn + .5, 4, .005, 900 + 1300 * y)) * br, b, .24 * y, 0, .5)
        # yaylı ostinato: onaltılık (yarım yoğunlukta sekizlik)
        if y >= .3:
            ad16 = vurus / 4 if y >= .5 else vurus / 2; desen = [0, 0, 2, 0, 1, 0, 2, 1]; j = 0; u = b
            while u < bit - .01:
                f = hz(sesler[desen[j % 8]] + ("3" if j % 8 else "2"))
                v = testere(f, .2, 3, .004, 1500 + 2500 * y) * zarf(.2, .006, .07)
                m.koy(v, u, (.55 if j % 4 == 0 else .34) * (.5 + .6 * y), -.35 if j % 2 else .35, .3); u += ad16; j += 1
        # davullar
        if y >= .35:
            u = b; j = 0
            while u < bit - .01:
                v = [1, 0, .35, .5, .9, .3, .35, .6][j % 8] if y >= .7 else [1, 0, 0, 0, .7, 0, .35, 0][j % 8]
                if v: m.koy(davul(v), u, .5 * (.4 + .6 * y), (-.25, .25)[j % 2], .35)
                u += vurus / 2; j += 1


def yukselis(m, bas, bit, guc=.4):
    sn = bit - bas; y = islik(sn, 250, 7000, .9, .97); t = _t(sn)
    f = 110 * 2 ** (2 * (t / sn) ** 2); m.koy(y + .25 * np.sin(2 * np.pi * np.cumsum(f) / SR) * (t / sn) ** 2, bas, guc, 0, .4)


def final(m, t):
    """Logo vuruşu: bum + açık Re akoru + çan."""
    m.koy(bum(4), t, .95, 0, .4); m.koy(davul(1.1), t, .8, 0, .5)
    sn = 3.6; u = _t(sn); z = np.minimum(u / .02, 1) * np.exp(-u / 1.5) * np.minimum((sn - u) / .6, 1)
    for s, g in (("D2", 1), ("A2", .8), ("D3", .8), ("F3", .5), ("A3", .5), ("D4", .4)):
        m.koy(np.tanh(1.4 * testere(hz(s), sn, 4, .005, 2000)) * z, t, .13 * g, rng.uniform(-.4, .4), .7)
    m.koy(kutsal(), t + .15, .5, .2, .8)


def usta(y, tepe=.84, ses_gucu=-14.0):
    """Son işlem: alt kesim, yumuşak sıkıştırma, sınır, uç sönümleri."""
    y = np.stack([suz(suz(y[:, k], "high", 42, 4), "high", 105, 1) + .35 * suz(y[:, k], "band", [900, 7000], 1) for k in (0, 1)], 1)
    guc = np.sqrt(suz((y ** 2).mean(1), "low", 5, 1).clip(1e-9)); hedef = np.sqrt((y ** 2).mean()) * 1.1
    y = y * np.where(guc > hedef, (hedef / guc) ** .4, 1)[:, None]
    # kulağa göre (alt frekansı az sayan) ortalama güç hedefe getirilir; tepeler yumuşak sınıra girer
    kulak = np.sqrt(np.mean([suz(y[:, k], "high", 120) ** 2 for k in (0, 1)])); y *= 10 ** ((ses_gucu + 1) / 20) / kulak / 1.9
    y = np.where(np.abs(y) > .6 * tepe, np.sign(y) * tepe * (.6 + .4 * np.tanh((np.abs(y) / tepe - .6) / .4)), y)
    n = _n(.5); y[-n:] *= np.linspace(1, 0, n)[:, None] ** 1.5; y[:200] *= np.linspace(0, 1, 200)[:, None]
    return y
