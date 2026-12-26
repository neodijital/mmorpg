# varyant.py tarifleri: hangi canavar hangi modelden, hangi değişikliklerle üretilir.
# Yerler metre: X yaratığın solu, Y yukarı, Z ön; bekleme klibinin ilk karesinde ölçülür.
import numpy as np
from varyant import birim, yumusak

LAV = ((255, 238, 140), (255, 135, 25), (150, 25, 5))
BUZ = ((225, 255, 255), (90, 200, 255), (20, 60, 140))
RUH = ((235, 255, 240), (80, 235, 190), (10, 90, 90))
A = np.array


def don(p, m, yaw=0, pitch=0, roll=0):
    """p noktalarını m çevresinde döndürür (derece): yaw Y, pitch X, roll Z ekseni"""
    y, x, z = np.radians([yaw, pitch, roll]); c, s = np.cos, np.sin
    R = A([[c(y), 0, s(y)], [0, 1, 0], [-s(y), 0, c(y)]]) @ A([[1, 0, 0], [0, c(x), -s(x)], [0, s(x), c(x)]]) @ A([[c(z), -s(z), 0], [s(z), c(z), 0], [0, 0, 1]])
    return (p - m) @ R.T + m


def cehennem_tazisi(v):
    """Üç başlı kor tazı"""
    boyun = v.yer['tripo::Spine_5'] + [0, .05, 0]; bas = v.agirlik('Head_', 'Spine_6') > .4
    v.boya((52, 36, 34), .88); v.boya((120, 40, 22), .55, yumusak(v.P3[..., 2], .50, .66)); v.nokta_boya([v.yuzey((x, 1.063, .45), (0, 0, 1)) for x in (-.308, -.19)], .034, ((255, 250, 190), (255, 170, 30), (190, 40, 8), (25, 12, 12))); v.catlak(.24, .075, LAV, yumusak(v.gurultu(.45), .35, .65) * yumusak(-v.P3[..., 1], -1.0, -.35))
    for yon in (-1, 1):
        sec = lambda V, b=bas: b if len(V) == len(b) else None
        v.kopya(sec, lambda p, y=yon: don(p, boyun, yaw=52 * y, pitch=12, roll=-10 * y) + [.13 * y, -.07, -.05])
    kor = v.renk_yeri(v.gecis((30, 24, 24), (60, 30, 22), (255, 120, 20)))
    diken = [(k, v.yuzey(v.yer[k], (0, 1, 0))) for k in ('tripo::Spine_4', 'tripo::Spine_3', 'tripo::Spine_2', 'tripo::Spine_1', 'tripo::Spine_0')]
    for i, (k, p) in enumerate(diken):
        for d in (-.045, .045): v.boynuz(p + [d, -.05, 0], (d * 6, 1, -.45), .30 - .03 * abs(i - 1), .032, k, kor, (0, 0, -.35))
    alev = v.renk_yeri(v.gecis((150, 25, 5), (255, 120, 20), (255, 225, 120), benek=.25))
    for p, n in v.noktalar(34, lambda c, n: (c[:, 2] > .02) & (c[:, 2] < .34) & (c[:, 1] > .82) & (n[:, 2] < .55), .075):      # alev yele
        d = birim(n * .55 + [0, .75, -.55] + v.r.normal(size=3) * .2); v.levha(p - d * .03, d, birim(np.cross(d, v.r.normal(size=3))), v.r.uniform(.17, .30), .085, v.yakin_kemik(p), alev, (0, .25, -.3), kalinlik=.012, dilim=4)
    for yaw, kay in ((0, 0), (52, 1), (-52, -1)):
        for d in (-1, 1):
            p = v.yer['tripo::Head_1'] + [.075 * d, .10, -.06]; q = p + [.09 * d, .13, -.12]
            if kay: p, q = (don(x, boyun, yaw=yaw, pitch=12, roll=-10 * kay) + [.13 * kay, -.07, -.05] for x in (p, q))
            v.boynuz(p, q - p, .24, .028, 'tripo::Head_0', kor, (0, .35, 0))


def goblin_krali(v):
    """Taçlı, kürklü, göbekli goblin kralı"""
    v.kalin('Hip', 'Spine02', 1.32, 'Waist', 'Spine01', 'Hip', 'Pelvis'); v.buyut('Head', 1.16, 'Head', 'Facial', 'Eye')
    v.boya((110, 125, 62), .55, v.bolge('Head', 'Forearm', 'Hand', 'Index', 'Mid', 'Ring', 'Pinky', 'Thumb'))
    altin = v.renk_yeri(v.gecis((150, 95, 20), (235, 180, 55), (255, 232, 130))); tas = v.renk_yeri(v.gecis((120, 0, 15), (230, 30, 45), (255, 150, 150)), 24, 24)
    kurk = v.renk_yeri(v.gecis((70, 25, 20), (150, 40, 35), (215, 190, 165), benek=.4)); bez = v.renk_yeri(v.gecis((120, 14, 22), (150, 20, 28), (80, 8, 16), benek=.12))
    h = v.V[v.agirlik('Head') > .8]; tepe = v.yuzey(v.yer['Head'] + [0, .02, 0], (0, 1, 0)); c = tepe - [0, .055, .0]; r = .125
    v.halka(c, (0, 1, -.12), r, .016, 'Head', altin, basik=2.0)
    for i in range(8):
        a = i / 8 * 2 * np.pi; d = A([np.sin(a), 0, np.cos(a)]); p = c + d * r
        v.boynuz(p, d * .25 + [0, 1, 0], .15 if i % 2 == 0 else .10, .030, 'Head', altin, halka=4, kenar=5)
        if i % 2 == 0: v.kristal(p + d * .012 + [0, -.008, 0], d, .028, .018, 'Head', tas)
    s2 = v.yer['Spine02'] + [0, .07, 0]
    for i in range(26):
        a = i / 26 * 2 * np.pi; d = A([np.sin(a), 0, np.cos(a)]); p = s2 + d * [.20, 0, .13] + [0, .03, 0]
        for k in range(2): v.levha(p + [0, -.035 * k, 0] + d * .015 * k, d * [1, 0, 1] + [0, -.55 - .4 * k, 0], np.cross(d, (0, 1, 0)), .15, .10, 'Spine02', kurk, (0, -.3, 0), kalinlik=.02, dilim=4)
    for i in range(5):
        x = (i - 2) * .095; v.levha(s2 + [x, .02, -.15 + abs(i - 2) * .02], (x * .5, -1, -.22), (1, 0, 0), .82 - .06 * abs(i - 2), .125, 'Spine02', bez, (0, 0, -.12), sekil=lambda t: 1 - .15 * t, kalinlik=.012)
    v.kristal(v.yuzey(v.yer['Spine01'], (0, .1, 1)) - [0, 0, .01], (0, 0, 1), .04, .035, 'Spine01', tas)


def kara_cam_kolosu(v):
    """Sırtından ve omuzlarından mor obsidyen fışkıran dev"""
    for a in 'LR':
        v.kalin(f'{a}_Upperarm', f'{a}_Forearm', 1.35, f'{a}_Upperarm', f'{a}_Elbow'); v.kalin(f'{a}_Forearm', f'{a}_Hand', 1.25, f'{a}_Forearm')
    v.kalin('Waist', 'Spine02', 1.18, 'Spine', 'Clavicle'); v.boya((58, 52, 66), .8); v.ton_cevir(.42, .58, (185, 80, 255), .35)
    v.catlak(.26, .07, ((250, 220, 255), (190, 80, 255), (70, 15, 120)), v.gurultu(.5) ** .7)
    k = v.renk_yeri(v.gecis((18, 14, 26), (70, 35, 110), (205, 130, 255), benek=.25))
    v.kristaller(v.noktalar(9, lambda c, n: (c[:, 1] > 1.32) & (c[:, 1] < 1.62) & (n[:, 2] < -.2), .13), .52, .062, k, (0, .75, -.75), .35, 3)
    for a, d in (('L', 1), ('R', -1)):
        p = v.yer[f'{a}_Upperarm']; v.kristaller([(v.yuzey(p, (d, 1, 0)), A([d * .6, 1, 0])), (v.yuzey(p, (d, .3, .2)), A([d, .5, .1]))], .34, .055, k, (d * .5, 1, -.1), .5, 4)
    h = v.yer['Head']; v.kristaller([(v.yuzey(h + [x, .05, 0], (x * 2, 1, 0)), A([x * 3, 1, -.2])) for x in (-.07, 0, .07)], .26, .036, k, (0, 1, -.3), .5, 2)


def volkan_devi(v):
    """Sırtında yanardağ ağzı taşıyan golem"""
    v.boya((66, 56, 54), .85); v.catlak(.42, .06, LAV, yumusak(v.gurultu(.7, tohum=4), .4, .6) * .95)
    kaya = v.renk_yeri(v.gecis((52, 44, 44), (62, 52, 50), (84, 60, 50), benek=.35)); lav = v.renk_yeri(v.gecis((255, 90, 10), (255, 190, 50), (255, 245, 170), benek=.3))
    eks = birim(A([0, 1, -.55])); a = A([1.0, 0, 0]); b = np.cross(eks, a); dip = v.yer['Spine02'] + [0, .22, -.30]      # bazalt sütunları, tepeleri kor
    for i in range(-2, 3):
        for k in range(-2, 2):
            x, y = (i + (k % 2) * .5) * .185, k * .16; u = np.hypot(x, y + .06)
            if u > .43: continue
            h = .72 - u * .95 + v.r.uniform(-.09, .09); p = dip + a * x + b * y; v.tup([p - eks * .2, p + eks * h], [.104, .098], 'Spine02', kaya, 6, duz=True, yon=a)
            v.tup([p + eks * h, p + eks * (h + .03)], [.098, .002], 'Spine02', lav, 6, duz=True, yon=a)
    for s, d in (('L', 1), ('R', -1)): v.kristaller([(v.yuzey(v.yer[f'{s}_Upperarm'], (d, .7, 0)), A([d, .8, 0]))], .26, .07, kaya, (d * .6, 1, 0), .5, 4)


def lav_devi(v):
    """Kömürleşmiş, lav damarlı, iri boynuzlu dev"""
    v.boya((46, 40, 42), .9); v.catlak(.40, .085, LAV, .15 + .85 * yumusak(v.gurultu(.8, tohum=8), .3, .6)); kor = v.renk_yeri(v.gecis((34, 28, 30), (70, 30, 24), (255, 140, 30), benek=.3))
    h = v.yer['Head']
    for d in (-1, 1):
        p = v.yuzey(h + [0, .06, 0], (d, .55, 0)); v.boynuz(p - [d * .06, .02, 0], (d, .25, .15), .62, .085, 'Head', kor, (-d * .35, .75, .35), halka=12, burgu=.06)
        for a, k, b in (('Upperarm', .30, .07), ('Forearm', .22, .055)):
            q = v.yer[f'{"L" if d > 0 else "R"}_{a}']
            for z in (-.10, .06): v.boynuz(v.yuzey(q + [0, .02, z], (d, .5, 0)) - [d * .05, .02, 0], (d, .7, z * 2), k, b, f'{"L" if d > 0 else "R"}_{a}', kor, (0, .3, 0), halka=6, kenar=6)


def jungle_tas_muhafiz(v):
    """Üstünde ağaç ve yosun bitmiş, rünleri parlayan tapınak bekçisi"""
    v.boya((120, 124, 112), .85); v.catlak(.75, .035, ((230, 255, 190), (120, 230, 90), (30, 90, 40)), v.gurultu(.8) ** 1.5); v.yosun((62, 104, 38), .30, .5)
    kabuk = v.renk_yeri(v.gecis((70, 50, 34), (92, 68, 44), (110, 86, 56), benek=.4)); yaprak = v.renk_yeri(v.gecis((34, 70, 22), (78, 130, 40), (140, 180, 70), benek=.25))
    dip = v.yuzey(v.yer['Spine02'] + [.12, 0, -.25], (.1, 1, -.2)); r = v.r; km = v.yakin_kemik(dip)
    uclar = [[(.06, .35, -.05), (.0, .75, -.15), (.18, 1.05, -.12)], [(.03, .25, 0), (.32, .55, 0), (.62, .72, .05)], [(.02, .3, 0), (-.28, .62, -.1), (-.5, .85, -.05)]]
    for u in uclar:
        yol = [dip - [0, .15, 0]] + [dip + p for p in u]; v.tup(yol, [.12, .085, .055, .02], km, kabuk, 6)
        for _ in range(17):
            t = r.uniform(.45, 1); p = A(yol[2]) * (1 - t) + A(yol[3]) * t; d = birim(r.normal(size=3) + [0, .35, 0]); v.levha(p + d * .05, d, birim(np.cross(d, r.normal(size=3))), r.uniform(.24, .36), .17, km, yaprak, (0, -.35, 0), kalinlik=.02, dilim=4)
    for p, n in v.noktalar(26, lambda c, n: (n[:, 1] > .45) & (c[:, 1] > 1.6), .16):
        kk = v.yakin_kemik(p)
        for _ in range(3): d = birim(n + r.normal(size=3) * .6); v.levha(p - d * .03, d, birim(np.cross(d, r.normal(size=3))), r.uniform(.16, .26), .08, kk, yaprak, (0, -.5, 0), kalinlik=.012, dilim=4)
    for x in (-.55, -.3, .32, .58):   # omuzdan sarkan sarmaşık
        q = v.yuzey(A([x, 2.0, .3]), (0, .1, 1)); kk = v.yakin_kemik(q)
        for i in range(6): v.levha(q + [r.uniform(-.03, .03), -.10 * i, .03], (r.uniform(-.5, .5), -1, .35), (1, 0, 0), .15, .10, kk, yaprak, (0, -.2, 0), kalinlik=.012, dilim=4)


def tuyluk(v, kemik, merkez, yon, n, boy, uvler, en=.055, ac=75, geri=-.35):
    """Yelpaze gibi açılan tüy başlığı"""
    m = A(merkez, float)
    for i in range(n):
        a = np.radians((i / (n - 1) - .5) * 2 * ac); d = birim(A([np.sin(a), np.cos(a), geri])); k = 1 - .28 * abs(np.sin(a))
        v.levha(m + d * .05, d, birim(np.cross(d, A(yon, float))), boy * k, en, kemik, uvler[i % len(uvler)], (0, 0, -.18), kalinlik=.008, dilim=5)


def savas_boyasi(v, renk, seritler=(.55, .8, 1.05, 1.3), en=.028, bolge=('arm', 'Hand')):
    """Kol ve gövdede yatay boya şeritleri"""
    m = v.bolge(*bolge); y = v.P3[..., 1] + (v.gurultu(.12) - .5) * .05
    for h in seritler: v.boya(renk, .9, m * (abs(y - h) < en), .4)


def kabile_savascisi(v):
    """Tahta maskeli, tüylü kabile savaşçısı"""
    v.boya((126, 74, 44), .85, v.bolge('arm', 'Hand', 'Head', 'Index', 'Mid', 'Ring', 'Pinky', 'Thumb')); v.boya((92, 66, 40), .55, 1 - v.bolge('arm', 'Hand', 'Head')); savas_boyasi(v, (225, 215, 190))
    tahta = v.renk_yeri(v.gecis((74, 40, 22), (150, 84, 40), (190, 60, 36), benek=.3)); kemik = v.renk_yeri(v.gecis((150, 130, 95), (230, 218, 190))); t = [v.renk_yeri(v.gecis(*r, benek=.12), 24, 48) for r in (((60, 40, 24), (190, 40, 30), (240, 170, 40)), ((40, 36, 30), (30, 120, 110), (230, 225, 190)))]
    h = v.yer['Head']; c = A([h[0], h[1] + .055, h[2]]); on = v.yuzey(c, (0, 0, 1)) + [0, -.02, .035]
    v.levha(on + [0, .27, -.07], (0, -1, .10), (1, 0, 0), .50, .30, 'Head', tahta, (0, 0, -.12), sekil=lambda x: .62 + .38 * np.sin(np.pi * min(1, x + .12)) if x < .95 else .35, kalinlik=.055, dilim=8)
    goz = v.renk_yeri(lambda u, w: np.stack([255 * (1 - w * .3), 210 - 90 * w, 60 - 30 * w], -1), 16, 16)
    for d in (-1, 1):
        v.kristal(on + [.062 * d, .055, .015], (0, 0, 1), .035, .026, 'Head', goz, 6); v.boynuz(on + [.05 * d, -.13, .0], (d * .4, -.5, .8), .15, .017, 'Head', kemik, (0, .9, 0), halka=6, kenar=5)
        s = 'L' if d > 0 else 'R'; q = v.yer[f'{s}_Upperarm']
        for i in range(4): v.levha(v.yuzey(q + [0, .02, (i - 1.5) * .06], (d, .5, 0)) - [d * .02, 0, 0], (d, .1 + .3 * i, (i - 1.5) * .35), (0, 0, 1), .26, .05, f'{s}_Upperarm', t[i % 2], (0, -.35, 0), kalinlik=.008, dilim=5)
    tuyluk(v, 'Head', on + [0, .22, -.09], (0, 0, 1), 9, .40, t)


def kabile_sefi(v):
    """Kafatası omuzluklu, dev tüy başlıklı kabile şefi"""
    v.kalin('Hip', 'Spine02', 1.15, 'Waist', 'Spine', 'Hip', 'Pelvis')
    v.boya((104, 56, 36), .85, v.bolge('arm', 'Hand', 'Head', 'Index', 'Mid', 'Ring', 'Pinky', 'Thumb')); v.boya((120, 34, 26), .6, 1 - v.bolge('arm', 'Hand', 'Head')); savas_boyasi(v, (240, 200, 60), (.62, .9, 1.18), .035)
    kemik = v.renk_yeri(v.gecis((140, 118, 85), (222, 208, 176), (246, 238, 215))); altin = v.renk_yeri(v.gecis((130, 80, 20), (235, 180, 60))); t = [v.renk_yeri(v.gecis(*r, benek=.12), 24, 48) for r in (((70, 20, 16), (200, 30, 24), (250, 190, 50)), ((30, 40, 44), (20, 130, 140), (240, 240, 210)), ((70, 40, 10), (235, 150, 30), (255, 240, 180)))]
    h = v.yer['Head']; on = v.yuzey(h + [0, .06, 0], (0, 0, 1)); tuyluk(v, 'Head', h + [0, .16, -.02], (0, 0, 1), 17, .62, t, .075, 112, -.25); tuyluk(v, 'Head', h + [0, .17, .04], (0, 0, 1), 11, .36, t[::-1], .06, 80, -.2)
    v.halka(h + [0, .145, .01], (0, 1, -.1), .135, .02, 'Head', altin, basik=1.8)
    for d in (-1, 1):
        s = 'L' if d > 0 else 'R'; q = v.yuzey(v.yer[f'{s}_Upperarm'] + [0, .03, .0], (d * .6, 1, 0))
        for i in range(5): v.boynuz(q + [d * (.02 - .012 * i), -.05, (i - 2) * .055], (d * .7, 1, (i - 2) * .25), .27 - .035 * abs(i - 2), .03, f'{s}_Upperarm', kemik, (d * .1, -.1, 0), halka=6, kenar=6)
    for i in range(9):      # diş kolye
        x = (i - 4) / 4; p = v.yuzey(v.yer['Spine02'] + [x * .15, .02 - .10 * (1 - x * x), 0], (x * .3, 0, 1)); v.boynuz(p - [0, 0, .01], (0, -1, .15), .09, .015, 'Spine02', kemik, halka=4, kenar=5)


def kabile_okcusu(v):
    """Kuş gagalı başlıklı, mor boyalı kabile okçusu"""
    v.boya((150, 96, 58), .85, v.bolge('arm', 'Hand', 'Head', 'Index', 'Mid', 'Ring', 'Pinky', 'Thumb')); v.boya((74, 66, 88), .6, 1 - v.bolge('arm', 'Hand', 'Head')); savas_boyasi(v, (40, 170, 160), (.72, .95, 1.2), .03)
    gaga = v.renk_yeri(v.gecis((230, 170, 60), (210, 120, 30), (50, 34, 24))); t = [v.renk_yeri(v.gecis(*r, benek=.12), 24, 48) for r in (((30, 30, 50), (40, 60, 150), (70, 210, 200)), ((60, 26, 60), (150, 40, 120), (250, 180, 90)))]
    h = v.yer['Head']; on = v.yuzey(h + [0, .10, 0], (0, 0, 1)); v.tup([on + [0, .04, -.10], on + [0, .05, .02], on + [0, .02, .12], on + [0, -.05, .19]], [.085, .062, .034, .003], 'Head', gaga, 8, .8)
    r = v.r
    for p, n in v.noktalar(40, lambda c, n: (c[:, 1] > h[1] + .075) & (abs(c[:, 0] - h[0]) < .14) & (n[:, 1] > -.2), .035):
        d = birim(n * .6 + [0, .25, -.8]); v.levha(p - d * .02, d, birim(np.cross(d, n + [0, .01, 0])), r.uniform(.13, .22), .06, 'Head', t[int(r.integers(2))], (0, .1, 0), kalinlik=.008, dilim=4)
    for d in (-1, 1):
        s = 'L' if d > 0 else 'R'; a, b = v.yer[f'{s}_Upperarm'], v.yer[f'{s}_Hand']
        for i in range(8):
            k = i / 7; km = f'{s}_Upperarm' if k < .5 else f'{s}_Forearm'; p = v.yuzey(a * (1 - k) + b * k, (d, 0, -.5)); v.levha(p - [d * .015, 0, 0], (d * .8, -.45, -.6), (0, 1, 0), .24 - .08 * k, .06, km, t[i % 2], (0, -.4, 0), kalinlik=.008, dilim=5)


def ork_savas_beyi(v):
    """Boynuzlu, sırt sancaklı, dikenli çelik zırhlı savaş beyi"""
    v.kalin('Waist', 'Spine02', 1.12, 'Spine', 'Clavicle', 'Waist'); v.boya((84, 86, 96), .7, 1 - v.bolge('Head', 'Hand', 'Index', 'Mid', 'Ring', 'Pinky', 'Thumb')); v.koyult(.92)
    celik = v.renk_yeri(v.gecis((50, 50, 58), (110, 112, 124), (205, 208, 220))); kemik = v.renk_yeri(v.gecis((60, 44, 34), (170, 145, 105), (235, 220, 190))); bez = v.renk_yeri(lambda u, w: np.where(((abs(u - .5) < .16) & (abs(w - .4) < .2))[..., None], [235, 200, 90], [150 - 40 * 0, 22, 24]) * (1 - .25 * w[..., None]))
    h = v.yer['Head']
    for d in (-1, 1):
        p = v.yuzey(h + [0, .13, .02], (d, .1, 0)) - [d * .03, 0, 0]; v.boynuz(p, (d, .12, .1), .34, .05, 'Head', kemik, (-d * .25, .8, .25), halka=11, burgu=.05)
        s = 'L' if d > 0 else 'R'; q = v.yer[f'{s}_Upperarm']
        for i, (a, z) in enumerate(((.35, -.08), (.35, .08), (1.1, -.05), (1.1, .07), (.7, 0))): v.boynuz(v.yuzey(q + [0, .03, z], (d, a, 0)) - [d * .03, .02, 0], (d, a, z * 3), .19 if i == 4 else .13, .032, f'{s}_Upperarm', celik, halka=5, kenar=6)
        t = v.yer['Spine02'] + [d * .14, -.1, -.20]; u = t + [d * .10, 1.02, -.10]; v.tup([t, u], [.016, .012], 'Spine02', kemik, 6); v.levha(u - [0, .03, 0], (0, -1, 0), (d, 0, -.35), .62, .26, 'Spine02', bez, (d * .05, 0, -.16), sekil=lambda x: 1 if x < .85 else .55, kalinlik=.012, dilim=7); v.boynuz(u, (0, 1, 0), .13, .026, 'Spine02', celik, halka=4, kenar=4)


def mezar_sovalyesi(v):
    """Hayalet ateşi saran, kemik taçlı ölü şövalye"""
    v.ton_cevir(.95, .16, (70, 225, 215), .45, 1, .8); v.boya((104, 118, 122), .55, 1 - (v.doygun() > .5)); v.yosun((150, 165, 160), .55, .2)
    kemik = v.renk_yeri(v.gecis((96, 92, 80), (190, 186, 165), (235, 235, 220))); ruh = v.renk_yeri(v.gecis((20, 90, 110), (70, 220, 210), (225, 255, 245), benek=.2)); r = v.r
    h = v.yuzey(v.yer['Head'], (0, 1, 0)) - [0, .07, 0]; v.halka(h, (0, 1, 0), .135, .017, 'Head', kemik, basik=1.7)
    for i in range(9):
        a = i / 9 * 2 * np.pi; d = A([np.sin(a), 0, np.cos(a)]); v.boynuz(h + d * .135, d * .35 + [0, 1, 0], .13 + .10 * (i % 2 == 0), .022, 'Head', kemik, halka=5, kenar=5)
    for i in range(12): v.levha(h + r.normal(size=3) * [.05, .02, .05], (r.normal() * .25, 1, -.35 + r.normal() * .2), (np.cos(i), 0, np.sin(i)), r.uniform(.26, .46), .11, 'Head', ruh, (0, .1, -.35), kalinlik=.015)
    for d in (-1, 1):
        s = 'L' if d > 0 else 'R'; q = v.yer[f'{s}_Upperarm']
        for i in range(4): v.boynuz(v.yuzey(q + [0, .03, (i - 1.5) * .06], (d * .7, 1, 0)) - [d * .02, .03, 0], (d * .9, 1, (i - 1.5) * .3), .30 - .05 * abs(i - 1.5), .028, f'{s}_Upperarm', kemik, (-d * .55, .1, 0), halka=8)      # kaburga omuzluk
        for i in range(5): v.levha(v.yuzey(q + r.normal(size=3) * .05, (d, 1, 0)) - [0, .03, 0], (d * .3, 1, -.5), (0, .3, 1), r.uniform(.16, .28), .08, f'{s}_Upperarm', ruh, (0, .1, -.2), kalinlik=.012)


def kor_generali(v):
    """Altın zırhlı, sancaklı, alev sorguçlu general"""
    k = 1 - (v.doygun() > .55); v.boya((196, 146, 62), .62, k * (v.gurultu(.3) > .28)); r = v.r
    altin = v.renk_yeri(v.gecis((120, 74, 18), (225, 168, 55), (255, 232, 140))); alev = v.renk_yeri(v.gecis((150, 20, 5), (255, 110, 15), (255, 230, 120), benek=.25)); bez = v.renk_yeri(lambda u, w: np.where((((u - .5) ** 2 + ((w - .4) * 1.4) ** 2) < .045)[..., None], [255, 190, 60], [130, 14, 14]) * (1 - .35 * w[..., None]))
    h = v.yuzey(v.yer['Head'], (0, 1, 0))
    for i in range(11): v.levha(h + [0, -.03 - .012 * i, .07 - .028 * i], (0, 1 - i * .09, .25 - i * .13), (1, 0, .1 * (i % 2)), .34 - .012 * i, .11, 'Head', alev, (0, -.05, -.45), kalinlik=.02)
    for d in (-1, 1):
        s = 'L' if d > 0 else 'R'; q = v.yer[f'{s}_Upperarm']; t = v.yer['Spine02'] + [d * .16, -.05, -.17]; u = t + [d * .22, 1.12, -.12]
        v.tup([t, u], [.018, .014], 'Spine02', altin, 6); v.levha(u - [0, .03, 0], (0, -1, 0), (d, 0, -.3), .74, .30, 'Spine02', bez, (d * .06, 0, -.18), sekil=lambda x: 1 if x < .8 else 1 - (x - .8) * 3, kalinlik=.012, dilim=7); v.boynuz(u, (0, 1, 0), .16, .03, 'Spine02', altin, halka=4, kenar=4)
        for i in range(3): v.boynuz(v.yuzey(q + [0, .03, (i - 1) * .08], (d, .8, 0)) - [d * .03, .02, 0], (d, .7, (i - 1) * .4), .24, .036, f'{s}_Upperarm', altin, (0, .45, 0), halka=6, kenar=6)


def mahzen_hortlagi(v):
    """Buz tutmuş, zincirli hortlak"""
    v.boya((120, 150, 172), .7); v.catlak(.20, .06, BUZ, yumusak(v.gurultu(.4), .4, .6)); v.yosun((205, 228, 240), .35, .15)
    v.kalin('Waist', 'Spine02', 1.12, 'Spine', 'Clavicle'); buz = v.renk_yeri(v.gecis((60, 120, 180), (130, 205, 245), (235, 252, 255), benek=.2)); demir = v.renk_yeri(v.gecis((44, 42, 46), (110, 104, 104), (70, 50, 40), benek=.4))
    v.kristaller(v.noktalar(8, lambda c, n: (c[:, 1] > .95) & (n[:, 2] < -.05) & (n[:, 1] > -.3), .10), .34, .036, buz, (0, .8, -.6), .45, 3); r = v.r
    b = (v.yer['Head'] + v.yer['Spine02']) / 2 + [0, .02, .01]; v.halka(b, (0, 1, .5), .135, .026, 'Spine02', demir, basik=1.6)
    for d in (-1, 1):
        s = 'L' if d > 0 else 'R'; e = v.yer[f'{s}_Hand']; o = v.yer[f'{s}_Forearm']; ek = birim(e - o); v.halka(e - ek * .05, ek, .065, .02, f'{s}_Forearm', demir, basik=2.0)
        for i in range(7): v.halka(e - ek * .05 + [0, -.075 - .062 * i, .0], (1, 0, 0) if i % 2 else (0, 0, 1), .040, .0105, f'{s}_Forearm', demir, 8, r2=.024, on=(0, 1, 0))
    for i in range(5): v.halka(b + [0, -.10 - .062 * i, .15], (1, 0, 0) if i % 2 else (0, 0, 1), .040, .0105, 'Spine02', demir, 8, r2=.024, on=(0, 1, 0))


def ocak_hortlagi(v):
    """Sırtında kor kömürler yanan ocak hortlağı"""
    v.boya((62, 50, 46), .85); v.catlak(.17, .10, LAV, .25 + .75 * yumusak(v.gurultu(.4, tohum=2), .35, .6)); r = v.r
    komur = v.renk_yeri(v.gecis((255, 150, 30), (110, 30, 14), (34, 28, 28), benek=.4)); alev = v.renk_yeri(v.gecis((160, 25, 5), (255, 120, 20), (255, 230, 130), benek=.25)); demir = v.renk_yeri(v.gecis((50, 44, 42), (104, 92, 86), (60, 44, 36), benek=.3))
    v.kristaller(v.noktalar(10, lambda c, n: (c[:, 1] > .92) & (n[:, 2] < .05) & (n[:, 1] > -.4), .09), .17, .062, komur, (0, .5, -.6), .7, 3)
    for p, n in v.noktalar(16, lambda c, n: (c[:, 1] > 1.0) & (n[:, 2] < .1) & (n[:, 1] > 0), .06): v.levha(p, birim(n * .4 + [0, 1, -.3]), birim(r.normal(size=3) * [1, .1, 1]), r.uniform(.20, .36), .09, v.yakin_kemik(p), alev, (0, .1, -.25), kalinlik=.014)
    b = v.yer['Spine02'] + [.0, .02, -.02]; v.halka(b, (0, 1, .25), .20, .022, 'Spine02', demir, basik=2.0, r2=.16)


def mum(v, p, boy, kemik, mumu, alev):
    v.tup([p, p + [0, boy, 0]], [.020, .017], kemik, mumu, 7); v.boynuz(p + [0, boy, 0], (0, 1, 0), .062, .015, kemik, alev, halka=5, kenar=5)


def mezar_cadisi(v):
    """Şapkasında mumlar yanan, geyik boynuzlu mezar cadısı"""
    v.ton_cevir(.6, .92, (34, 74, 92), .2); v.ton_cevir(.2, .5, (90, 235, 255), .4); v.yosun((140, 160, 160), .75, .15); r = v.r
    kemik = v.renk_yeri(v.gecis((90, 78, 62), (180, 165, 135), (235, 228, 205))); mumu = v.renk_yeri(v.gecis((200, 190, 160), (245, 238, 215)), 20, 24); alev = v.renk_yeri(v.gecis((40, 150, 220), (120, 235, 255), (240, 255, 255)), 20, 32)
    h = v.yer['Head']
    for d in (-1, 1):
        k = v.yuzey(h + [0, .16, .0], (d, .35, 0)) - [d * .04, 0, 0]; a = k + [d * .20, .24, -.04]; b = a + [d * .10, .28, .02]; v.tup([k, k + [d * .13, .08, 0], a, b], [.030, .026, .021, .003], 'Head', kemik, 6)
        for t, y, u in ((k + [d * .13, .08, 0], (d * .5, .35, .8), .20), (a, (d * .9, .5, .3), .20), (a + [d * .04, .12, 0], (-d * .5, .8, .2), .15)): v.boynuz(t, y, u, .018, 'Head', kemik, (0, .3, 0), halka=5, kenar=5)
    for p, n in v.noktalar(9, lambda c, n: (c[:, 1] > h[1] + .16) & (n[:, 1] > .5), .10): mum(v, p - [0, .015, 0], r.uniform(.07, .15), v.yakin_kemik(p), mumu, alev)


def kul_cadisi(v):
    """Etekleri ve şapkası kor tutmuş kül cadısı"""
    v.ton_cevir(.6, .92, (52, 46, 48), .2); v.ton_cevir(.2, .5, (255, 130, 25), .4); alt = 1 - yumusak(v.P3[..., 1] + (v.gurultu(.2) - .5) * .5, .15, .75); v.catlak(.13, .11, LAV, np.maximum(alt, yumusak(v.P3[..., 1], 1.35, 1.6)))
    alev = v.renk_yeri(v.gecis((160, 25, 5), (255, 120, 20), (255, 230, 130), benek=.25)); r = v.r
    for p, n in v.noktalar(20, lambda c, n: (c[:, 1] > v.yer['Head'][1] + .2) & (n[:, 1] > .1), .06): v.levha(p, birim(n * .3 + [0, 1, -.2]), birim(r.normal(size=3) * [1, .1, 1]), r.uniform(.14, .30), .08, v.yakin_kemik(p), alev, (0, .1, -.2), kalinlik=.012)


def sis_cadisi(v):
    """Solgun, yosun saçaklı sis cadısı"""
    v.ton_cevir(.6, .92, (72, 88, 98), .2); v.ton_cevir(.2, .5, (200, 240, 255), .4); v.yosun((96, 118, 84), .55, .2); r = v.r
    y = v.renk_yeri(v.gecis((70, 90, 66), (120, 145, 110), (190, 205, 185), benek=.3)); h = v.yer['Head']
    for i in range(30):      # şapka kenarından sarkan saçaklar
        a = i / 30 * 2 * np.pi; d = A([np.sin(a), 0, np.cos(a)]); q = v.V[(v.V[:, 1] > h[1] + .10) & (v.V[:, 1] < h[1] + .34)]; q = q[((q - q.mean(0))[:, [0, 2]] @ d[[0, 2]]).argmax()]
        if np.cos(a) > .75 and i % 2: continue
        v.levha(q - d * .02, (d[0] * .1, -1, d[2] * .1), np.cross(d, (0, 1, 0)), r.uniform(.28, .62), .07, 'Head', y, (0, 0, 0), sekil=lambda t: 1 - .8 * t, kalinlik=.01)


def cin_govde(v, renkler, kes=.60):
    """Bacakları silip alevden kuyruk verir (süzülen cin)"""
    c = v.yer['Hip']; bacak = v.agirlik('Thigh', 'Calf', 'Knee', 'Foot', 'Toe') > .5; v.sil(lambda V: (V[:, 1] < kes) | bacak | ((V[:, 1] < .82) & (np.hypot(V[:, 0] - c[0], V[:, 2] - c[2]) > .30))); alev = v.renk_yeri(v.gecis(*renkler, benek=.25), 48, 96); t = np.linspace(0, 1, 13); r = v.r
    yol = np.stack([c[0] + .16 * np.sin(t * 6.5) * t, c[1] + .02 - (c[1] - .06) * t, c[2] - .16 * np.sin(t * 4) * t - .10 * t], 1); v.tup(yol, .215 * (1 - t) ** .8 + .004, 'Hip', alev, 10)
    for i in range(22):
        k = r.uniform(.02, .8); p = np.array([np.interp(k, t, yol[:, j]) for j in range(3)]); a = r.uniform(0, 6.28); d = A([np.sin(a), 0, np.cos(a)]); v.levha(p + d * .13 * (1 - k), birim(d * .55 + [0, -1, 0]), np.cross(d, (0, 1, 0)), r.uniform(.20, .36), .12, 'Hip', alev, d * .25, kalinlik=.015)


def alev_cini(v):
    """Bacağı alev olan, altın bilezikli, koç boynuzlu cin"""
    v.boya((214, 92, 30), .45); cin_govde(v, ((255, 215, 90), (255, 130, 25), (170, 25, 5))); v.kalin('Waist', 'Spine02', 1.15, 'Spine', 'Clavicle')
    altin = v.renk_yeri(v.gecis((140, 88, 20), (240, 185, 60), (255, 236, 150))); boy = v.renk_yeri(v.gecis((50, 26, 20), (110, 50, 26), (235, 170, 80))); h = v.yer['Head']
    for d in (-1, 1):
        t = np.linspace(0, 1, 15); a = t * 5.2; rr = .15 * (1 - t * .55); yol = np.stack([h[0] + d * (.09 + .13 * t), h[1] + .10 + rr * np.sin(a + 1.2) - .06, h[2] - .05 - rr * np.cos(a + 1.2)], 1); v.tup(yol, .046 * (1 - t) ** .7 * (1 + .08 * np.cos(np.arange(15) * np.pi)) + .002, 'Head', boy, 7)
        s = 'L' if d > 0 else 'R'; o, e = v.yer[f'{s}_Forearm'], v.yer[f'{s}_Hand']; ek = birim(e - o)
        for k in (.55, .78): v.halka(o + (e - o) * k, ek, .085, .022, f'{s}_Forearm', altin, basik=1.7)
    v.halka(v.yer['Hip'] + [0, .05, 0], (0, 1, 0), .215, .034, 'Hip', altin, basik=1.8, r2=.19); v.halka(v.yer['Spine02'] + [0, .13, .02], (0, 1, .3), .17, .024, 'Spine02', altin, basik=1.6)


def ruh_yakan(v):
    """Mavi alevli, arkasında ruh kıymıkları dönen yakıcı"""
    v.ton_cevir(.94, .2, (70, 150, 255), .3, 1, .9); v.boya((34, 36, 58), .7, 1 - (v.doygun() > .5)); v.catlak(.2, .09, BUZ, yumusak(v.gurultu(.4), .3, .6)); cin_govde(v, ((200, 240, 255), (60, 130, 255), (40, 20, 130)))
    ruh = v.renk_yeri(v.gecis((40, 50, 160), (90, 170, 255), (235, 250, 255), benek=.2)); m = v.yer['Spine02'] + [0, .12, -.30]
    for i in range(12):
        a = i / 12 * 2 * np.pi; d = A([np.cos(a), np.sin(a), 0]); v.kristal(m + d * (.46 + .05 * (i % 2)), d, .30 if i % 2 else .20, .036, 'Spine02', ruh, 4)
    v.halka(m, (0, 0, 1), .43, .014, 'Spine02', ruh, 28); h = v.yer['Head']
    for d in (-1, 1): v.boynuz(h + [d * .08, .06, 0], (d, .8, -.2), .36, .036, 'Head', ruh, (-d * .4, .4, 0), halka=8)


def kor_bekcisi(v):
    """Taş plakalı, ağır, ateşi içine çökmüş bekçi"""
    v.boya((74, 70, 74), .85, 1 - yumusak(v.isik(), 150, 200) * .9); v.boya((190, 70, 20), .8, (v.P3[..., 1] < .6) * yumusak(v.isik(), 95, 150)); r = v.r
    for a in 'LR': v.kalin(f'{a}_Upperarm', f'{a}_Forearm', 1.5, f'{a}_Upperarm', f'{a}_Elbow'); v.kalin(f'{a}_Forearm', f'{a}_Hand', 1.45, f'{a}_Forearm'); v.kalin(f'{a}_Thigh', f'{a}_Calf', 1.3, f'{a}_Thigh', f'{a}_Knee')
    v.kalin('Waist', 'Spine02', 1.3, 'Waist', 'Spine', 'Clavicle'); tas = v.renk_yeri(v.gecis((58, 54, 58), (92, 88, 92), (70, 64, 66), benek=.5)); lav = v.renk_yeri(v.gecis((150, 25, 5), (255, 140, 30), (255, 235, 140)), 24, 40)
    for d in (-1, 1):
        s = 'L' if d > 0 else 'R'; q = v.yuzey(v.yer[f'{s}_Upperarm'], (d, .7, 0))
        for i in range(3): e = birim(A([d * (1 - .25 * i), .55 + .35 * i, 0])); v.tup([q - e * .10 + [0, .05 * i, 0], q + e * (.05 + .05 * i)], [.20 - .035 * i, .15 - .03 * i], f'{s}_Upperarm', tas, 6, duz=True, yon=(0, 0, 1)); v.tup([q + e * (.05 + .05 * i), q + e * (.051 + .05 * i)], [.15 - .03 * i, .002], f'{s}_Upperarm', lav if i == 2 else tas, 6, duz=True, yon=(0, 0, 1))
        o, e2 = v.yer[f'{s}_Forearm'], v.yer[f'{s}_Hand']; ek = birim(e2 - o); m = (o + e2) / 2; v.tup([m - ek * .14, m + ek * .14], [.14, .17], f'{s}_Forearm', tas, 6, duz=True)
    g = v.yuzey(v.yer['Spine02'], (0, -.1, 1)); v.tup([g - [0, 0, .06], g + [0, 0, .035]], [.17, .12], 'Spine02', tas, 6, duz=True); v.kristal(g + [0, 0, .02], (0, 0, 1), .07, .06, 'Spine02', lav, 6)


def kor_lordu(v):
    """Alev pelerinli, dev boynuz taçlı kor lordu"""
    v.boya((44, 34, 38), .75, 1 - yumusak(v.isik(), 110, 170)); v.kalin('Waist', 'Spine02', 1.15, 'Spine', 'Clavicle'); r = v.r
    kor = v.renk_yeri(v.gecis((30, 24, 28), (84, 30, 22), (255, 140, 30), benek=.25)); alev = v.renk_yeri(v.gecis((255, 220, 110), (240, 80, 10), (90, 10, 5), benek=.3), 48, 96); h = v.yer['Head']
    for i, a in enumerate((-78, -48, -20, 20, 48, 78)):
        a = np.radians(a); d = A([np.sin(a), np.cos(a), -.15]); v.boynuz(h + d * .07 + [0, .04, 0], d, .56 if i in (1, 4) else .40, .040, 'Head', kor, (-np.sin(a) * .45, .45, .1), halka=9)
    s2 = v.yer['Spine02']
    for k in range(2):
        for i in range(7): x = (i - 3) / 3; v.levha(s2 + [x * .30, .12 - abs(x) * .04, -.14 - .05 * k], (x * .28, -1, -.30 - .1 * k), (1, 0, -x * .3), r.uniform(1.0, 1.3) - .25 * k, .36, 'Spine02', alev, (0, 0, -.25), sekil=lambda t: (1 - t) ** .5 * (1 + .25 * np.sin(t * 11)) + .02, kalinlik=.02, dilim=9)
    for d in (-1, 1):
        s = 'L' if d > 0 else 'R'; q = v.yer[f'{s}_Upperarm']
        for i in range(4): v.boynuz(v.yuzey(q + [0, .03, (i - 1.5) * .06], (d, .8, 0)) - [d * .03, .02, 0], (d, .6 + .2 * i, (i - 1.5) * .3), .30 - .05 * abs(i - 1.5), .038, f'{s}_Upperarm', kor, (0, .4, 0), halka=6, kenar=6)


def iblis_komutani(v):
    """Alev kanatlı, altın taçlı iblis komutanı"""
    v.boya((196, 146, 58), .7, (v.doygun() < .45) * yumusak(v.isik(), 30, 70)); altin = v.renk_yeri(v.gecis((120, 74, 18), (225, 168, 55), (255, 232, 140))); kemik = v.renk_yeri(v.gecis((30, 16, 18), (90, 24, 20), (200, 60, 30))); zar = v.renk_yeri(v.gecis((60, 8, 10), (190, 40, 14), (255, 170, 50), benek=.25), 48, 72); h = v.yer['Head']
    for d in (-1, 1):
        k = v.yer['Spine02'] + [d * .12, .12, -.24]; a = k + [d * .45, .55, -.18]; uc = [a + [d * .62, .18, -.10], a + [d * .66, -.28, -.12], a + [d * .45, -.68, -.12], a + [d * .12, -.90, -.08]]
        v.tup([k, k + [d * .2, .34, -.1], a], [.05, .042, .036], 'Spine02', kemik, 6)
        for u in uc: v.tup([a, (a + u) / 2 + [d * .05, .06, -.03], u], [.030, .022, .003], 'Spine02', kemik, 5)
        for p, q in zip(uc[:-1], uc[1:]):      # parmak arası zar
            m = (p + q) / 2 * .8 + a * .2; v.ekle(np.array([a, p, m, q, (a + q) / 2, (a + p) / 2]), [(0, 5, 2), (5, 1, 2), (0, 2, 4), (4, 2, 3)], zar(np.array([[.5, 0], [0, 1], [.5, .85], [1, 1], [1, .5], [0, .5]])), 'Spine02')
        q = uc[-1]; m = (a + q + k) / 3 + [0, -.1, 0]; v.ekle(np.array([a, q, m, k + [0, -.25, 0], k]), [(0, 1, 2), (2, 1, 3), (0, 2, 4), (4, 2, 3)], zar(np.array([[.5, 0], [1, 1], [.5, .6], [0, .8], [0, .1]])), 'Spine02')
    c = v.yuzey(h, (0, 1, 0)) - [0, .03, 0]; v.halka(c, (0, 1, 0), .13, .018, 'Head', altin, basik=1.8)
    for i in range(7): a = (i - 3) / 3 * 1.4; e = A([np.sin(a), 0, np.cos(a)]); v.boynuz(c + e * .13, e * .3 + [0, 1, 0], .22 - .03 * abs(i - 3), .026, 'Head', altin, halka=4, kenar=5)


def iblis_okcusu(v):
    """Gece moru, sırtı ok dolu, uzun kulaklı iblis"""
    v.ton_cevir(.93, .06, (92, 58, 150), .4); v.boya((44, 50, 78), .7, v.doygun() < .4); r = v.r
    for a in 'LR': v.kalin(f'{a}_Upperarm', f'{a}_Forearm', .85, f'{a}_Upperarm', f'{a}_Elbow')
    v.kalin('Hip', 'Spine02', .86, 'Waist', 'Spine01', 'Hip', 'Pelvis'); deri = v.renk_yeri(v.gecis((40, 26, 22), (92, 60, 40))); ok = v.renk_yeri(v.gecis((60, 44, 40), (120, 90, 70)), 16, 32); tuy = v.renk_yeri(v.gecis((60, 220, 255), (170, 90, 255)), 20, 32); mor = v.renk_yeri(v.gecis((60, 36, 110), (120, 70, 190), (190, 130, 255)))
    m = v.yer['Spine02'] + [.02, .0, -.30]; e = birim(A([-.45, 1, -.1])); v.tup([m - e * .42, m + e * .25], [.075, .10], 'Spine02', deri, 9)
    for i in range(9):
        b = m + e * .2 + [r.uniform(-.055, .055), 0, r.uniform(-.055, .055)]; u = birim(e + r.normal(size=3) * .06); L = r.uniform(.28, .40); v.tup([b, b + u * L], [.010, .010], 'Spine02', ok, 5)
        for k in range(2): v.levha(b + u * (L - .14), u, birim(np.cross(u, (k, 1 - k, .3))), .16, .075, 'Spine02', tuy, kalinlik=.004, dilim=4)
    h = v.yer['Head']
    for d in (-1, 1): v.levha(v.yuzey(h + [0, .06, 0], (d, 0, 0)) - [d * .02, 0, 0], (d, .55, -.35), (0, .5, 1), .36, .12, 'Head', mor, (0, -.2, -.1), kalinlik=.03)
    v.kristaller([(v.yuzey(v.yer[f'{a}_Upperarm'], (d, .8, 0)), A([d, 1, 0])) for a, d in (('L', 1), ('R', -1))], .30, .04, mor, (0, 1, 0), .5, 4)


def suru_lideri_kurt(v):
    """Yara izli, kabarık beyaz yeleli, kocaman dişli sürü lideri"""
    v.boya((66, 58, 58), .7); v.boya((215, 210, 205), .85, yumusak(v.P3[..., 1] - v.P3[..., 2] * .3, .80, .98) * (v.P3[..., 2] < .40)); r = v.r
    v.nokta_boya([v.yuzey((x, 1.063, .45), (0, 0, 1)) for x in (-.308, -.19)], .026, ((255, 230, 120), (235, 130, 20), (30, 20, 18)))
    yele = v.renk_yeri(v.gecis((90, 84, 84), (190, 184, 180), (245, 243, 240), benek=.3)); dis = v.renk_yeri(v.gecis((235, 225, 200), (250, 246, 232)), 16, 24)
    for p, n in v.noktalar(95, lambda c, n: (c[:, 2] > -.10) & (c[:, 2] < .46) & (c[:, 1] > .62 + .5 * np.maximum(c[:, 2] - .30, 0)) & (n[:, 2] < .8), .055): d = birim(n * .9 + [0, .15, -.7] + r.normal(size=3) * .15); v.levha(p - d * .04, d, birim(np.cross(d, n + .01)), r.uniform(.17, .28), .11, v.yakin_kemik(p), yele, (0, -.25, -.1), kalinlik=.02, dilim=4)
    b = v.yer['tripo::Head_2']
    for d in (-1, 1): v.boynuz(v.yuzey(b + [.045 * d, -.07, .03], (0, 0, 1)) - [0, -.01, .03], (.15 * d, -1, .15), .10, .014, 'tripo::Head_2', dis, (0, 0, -.2), halka=5, kenar=5)


def kul_kurdu(v):
    """Kaburgaları ve omurgası dışarıda, kül rengi kurt"""
    v.boya((120, 116, 118), .75); v.yosun((168, 164, 162), .45, .2); v.catlak(.26, .055, LAV, yumusak(v.gurultu(.5, tohum=6), .5, .7)); kemik = v.renk_yeri(v.gecis((80, 74, 70), (190, 180, 165), (232, 226, 212)))
    v.nokta_boya([v.yuzey((x, 1.063, .45), (0, 0, 1)) for x in (-.308, -.19)], .030, ((255, 240, 170), (255, 110, 20), (30, 22, 22)))
    K = ('tripo::Spine_0', 'tripo::Spine_1', 'tripo::Spine_2', 'tripo::Spine_3', 'tripo::Spine_4')
    for i, k in enumerate(K):
        a = v.yer[k]; b = v.yer[K[i + 1]] if i < 4 else a + (a - v.yer[K[3]])
        for t in (0, .5):
            c = a * (1 - t) + b * t; v.boynuz(v.yuzey(c, (0, 1, 0)) - [0, .04, 0], (0, 1, -.5), .16 + .02 * i, .030, k, kemik, (0, 0, -.3), halka=5, kenar=5)
            if 0 < i < 4:
                for d in (-1, 1): q = [v.yuzey(c + [0, y, 0], (d, 0, 0)) + [d * .012, 0, 0] for y in (.12, .02, -.08)]; v.tup(q + [q[-1] + [-d * .05, -.08, .02]], [.020, .022, .018, .004], k, kemik, 5)
    p = v.yer['tripo::Head_1']
    for d in (-1, 1): v.boynuz(v.yuzey(p + [d * .05, .04, -.03], (d * .5, 1, 0)) - [0, .03, 0], (d * .5, .5, -1), .24, .032, 'tripo::Head_1', kemik, (0, .5, 0), halka=7)


def kara_ayi(v):
    """Kaya zırhlı, kan kırmızı gözlü kara ayı"""
    v.boya((44, 38, 40), .85); v.boya((110, 84, 60), .6, yumusak(v.P3[..., 2], .82, 1.05)); r = v.r; tas = v.renk_yeri(v.gecis((64, 62, 66), (104, 102, 104), (140, 138, 136), benek=.5)); kemik = v.renk_yeri(v.gecis((150, 135, 105), (235, 226, 200)), 20, 32)
    for k, z in (('tripo::Spine_0', 0), ('tripo::Spine_1', 1), ('tripo::Spine_2', 2), ('tripo::Head_0', 3)):
        for x in (-.26, -.09, .09, .26): p = v.yuzey(v.yer[k] + [x, 0, r.uniform(-.04, .04)], (x * 1.2, 1, 0)); v.kristal(p - [0, .10, 0], (x * 2.2, 1, -.35), r.uniform(.26, .38), r.uniform(.10, .13), k, tas, 6)
    b = v.yer['tripo::Head_2']
    for d in (-1, 1): v.boynuz(v.yuzey(b + [d * .07, -.06, .1], (0, 0, 1)) - [0, 0, .05], (d * .5, -.1, 1), .20, .028, 'tripo::Head_2', kemik, (0, .9, 0), halka=6)


def orumcek_sirt(v, n=26, aralik=.085):
    return v.noktalar(n, lambda c, m: (c[:, 2] < -.30) & (c[:, 1] > .55) & (m[:, 1] > .1), aralik)


def jungle_orumcek(v):
    """Sırtında mantarlar ve sarmaşık büyüyen örümcek"""
    v.boya((74, 104, 52), .8); v.yosun((92, 140, 48), .35, .15); r = v.r; sap = v.renk_yeri(v.gecis((200, 190, 150), (235, 225, 195)), 16, 24); sapka = v.renk_yeri(lambda u, w: np.where(((np.sin(u * 19) * np.sin(w * 15)) > .55)[..., None], [250, 240, 215], [205, 44, 40])); yap = v.renk_yeri(v.gecis((40, 80, 26), (110, 160, 50), (190, 215, 90)))
    for i, (p, n) in enumerate(orumcek_sirt(v)):
        k = v.yakin_kemik(p)
        if i % 3: d = birim(n + [0, .5, 0]); L = r.uniform(.07, .17); R = r.uniform(.045, .085); v.tup([p - d * .02, p + d * L], [.02, .016], k, sap, 6); v.tup([p + d * (L - R * .2), p + d * (L + R * .15), p + d * (L + R * .6), p + d * (L + R * .8)], [R * .9, R, R * .6, .002], k, sapka, 9)
        else:
            for _ in range(3): d = birim(n + r.normal(size=3) * .6); v.levha(p, d, birim(np.cross(d, r.normal(size=3))), r.uniform(.16, .24), .08, k, yap, (0, -.4, 0), kalinlik=.012, dilim=4)


def mezar_orumcegi(v):
    """Kemik beyazı, sırtı buz kristalli, kafatası desenli mezar örümceği"""
    v.boya((176, 172, 160), .85, 1 - (v.doygun() > .75)); v.ton_cevir(.95, .08, (90, 220, 255), .75); buz = v.renk_yeri(v.gecis((50, 90, 130), (120, 200, 235), (235, 252, 255), benek=.2)); v.boya((60, 60, 74), .8, v.bolge('Limb', 'bone') * yumusak(.35 - v.P3[..., 1], 0, .2))
    v.kristaller(orumcek_sirt(v, 11, .13), .27, .036, buz, (0, 1, -.3), .6, 3)


def akrep_kuyruk(v): return max(v.kemik, key=lambda k: v.yer[k][1])


def kum_akrebi(v):
    """Kumtaşı kabuklu, sırtı dikenli çöl akrebi"""
    v.boya((186, 144, 88), .9, ayrinti=.8); v.boya((70, 190, 200), .8, (v.gurultu(.12) > .68) * (v.N3[..., 1] > .3)); tas = v.renk_yeri(v.gecis((130, 92, 54), (196, 154, 96), (236, 206, 150), benek=.35))
    for p, n in v.noktalar(34, lambda c, n: (n[:, 1] > .35) & (c[:, 1] > .25), .095): v.kristal(p - n * .03, n + [0, .3, -.5], v.r.uniform(.10, .17), .034, v.yakin_kemik(p), tas, 5)


def dev_akrep(v):
    """Kızıl, çifte iğneli dev akrep"""
    v.boya((150, 44, 30), .85, 1 - (v.isik() > 120)); v.koyult(.95); kor = v.renk_yeri(v.gecis((60, 14, 12), (150, 40, 24), (250, 190, 90))); k = akrep_kuyruk(v); u = v.V[v.V[:, 1] > v.V[:, 1].max() - .10].mean(0)
    for d in (-1, 1): v.boynuz(u + [d * .05, -.02, 0], (d * .8, .5, .5), .34, .045, k, kor, (-d * .3, -.35, .7), halka=9, burgu=.05)
    for p, n in v.noktalar(20, lambda c, n: (n[:, 1] > .6) & (c[:, 1] > .28) & (abs(c[:, 0]) < .2), .10): v.boynuz(p - n * .02, n + [0, 0, -.7], .15, .028, v.yakin_kemik(p), kor, (0, .2, 0), halka=5, kenar=5)


def jungle_akrep(v):
    """Zehir yeşili, sırtında zehir keseleri taşıyan akrep"""
    v.boya((52, 74, 48), .9, 1 - (v.isik() > 110)); v.boya((170, 255, 60), .9, yumusak(v.isik(), 105, 150)); kese = v.renk_yeri(v.gecis((60, 120, 30), (150, 230, 50), (240, 255, 170), benek=.2)); r = v.r
    for p, n in v.noktalar(24, lambda c, n: (n[:, 1] > .4) & (c[:, 1] > .26), .09): R = r.uniform(.035, .075); d = birim(n); v.tup([p - d * R * .4, p, p + d * R * .8, p + d * R * 1.4, p + d * R * 1.7], [R * .5, R * .9, R, R * .6, .002], v.yakin_kemik(p), kese, 8)


def jungle_harpi(v):
    """Papağan renkli, kuyruklu ve sorguçlu tapınak harpisi"""
    y = v.P3[..., 1]; kanat = v.bolge('Forearm', 'Hand', 'Index', 'Mid', 'Ring', 'Pinky', 'Thumb', 'Upperarm'); v.boya((30, 130, 96), .85, ayrinti=1.1); v.boya((210, 50, 40), .85, kanat * yumusak(y + (v.gurultu(.1) - .5) * .12, 1.05, 1.2)); v.boya((240, 180, 40), .85, kanat * (1 - yumusak(y, .82, .95))); v.boya((30, 90, 180), .85, v.bolge('Head', 'Neck'))
    t = [v.renk_yeri(v.gecis(*r, benek=.12), 24, 56) for r in (((20, 90, 70), (30, 160, 110), (250, 210, 60)), ((130, 20, 24), (225, 50, 40), (255, 190, 60)), ((20, 50, 120), (40, 120, 220), (130, 230, 240)))]; h = v.yer['Head']; p = v.yer['Hip'] + [0, .02, -.16]
    for i in range(9): x = (i - 4) / 4; v.levha(p, (x * .45, -.75, -.8), (1, 0, 0), .95 - .22 * abs(x), .11, 'Hip', t[i % 3], (0, -.15, 0), kalinlik=.012, dilim=6)
    c = v.yuzey(h, (0, 1, -.2)) - [0, .04, 0]
    for i in range(9): v.levha(c + [0, 0, .06 - .02 * i], ((i % 3 - 1) * .3, 1 - i * .07, -.3 - i * .10), (.3, 0, 1), .36 - .015 * i, .075, 'Head', t[(i + 1) % 3], (0, 0, -.35), kalinlik=.01)


def yasli_agac_ruhu(v):
    """Çiçek açmış, dev dallı, beyaz kabuklu yaşlı ağaç ruhu"""
    kab = (v.doygun() < .45).astype(float); v.boya((150, 142, 126), .8, kab); v.ton_cevir(.17, .42, (196, 120, 60), .45); v.ton_cevir(.0, .12, (240, 150, 180), .55); r = v.r
    dal = v.renk_yeri(v.gecis((110, 100, 86), (166, 156, 138), (190, 182, 165), benek=.35)); cicek = v.renk_yeri(v.gecis((200, 70, 120), (250, 160, 195), (255, 235, 240), benek=.15)); h = v.yer['Head']
    for d in (-1, 1):
        for dip, km, yol in ((h + [d * .08, .15, -.05], 'Head', [(d * .22, .28, -.02), (d * .50, .42, .02), (d * .62, .75, -.02)]), (v.yer['Spine02'] + [d * .22, .18, -.18], 'Spine02', [(d * .20, .32, -.16), (d * .46, .50, -.28), (d * .85, .62, -.24)])):
            P = [dip] + [dip + A(q) for q in yol]; v.tup(P, [.06, .046, .034, .008], km, dal, 6); ucl = [P[3], P[2] + A([d * .05, .26, .12]), P[2] + A([d * .20, -.05, .20])]
            for u in ucl[1:]: v.tup([P[2], u], [.026, .006], km, dal, 5)
            for u in ucl:
                for _ in range(8): e = birim(r.normal(size=3)); v.levha(u + e * .03, e, birim(np.cross(e, r.normal(size=3))), r.uniform(.12, .20), .12, km, cicek, (0, -.3, 0), kalinlik=.02, dilim=4)


def yasli_semender(v):
    """Sırtı yelken gibi kabarmış, kor pullu yaşlı semender"""
    v.boya((110, 34, 22), .8); v.catlak(.11, .13, LAV, yumusak(v.N3[..., 1], -.1, .5) * .9); yel = v.renk_yeri(lambda u, w: np.stack([255 - 60 * w, 200 - 150 * w, 60 - 40 * w], -1) * (.62 + .38 * (np.sin(u * 25) > -.5))[..., None], 64, 48); kor = v.renk_yeri(v.gecis((60, 18, 14), (190, 60, 20), (255, 210, 100)))
    Z = [('tripo::Spine_0', -.26, .16), ('tripo::Spine_0', -.12, .30), ('tripo::Spine_0', .02, .36), ('tripo::Spine_1', .13, .32), ('tripo::Spine_2', .23, .20)]
    nk = [v.yuzey(A([np.interp(z, (-.4, -.05, .22), (-.15, -.18, -.17)), .28, z]), (0, 1, -.2)) - [0, .02, 0] for _, z, _ in Z]
    for i in range(len(Z)):
        v.boynuz(nk[i], (0, 1, -.35), Z[i][2], .018, Z[i][0], kor, (0, 0, -.25), halka=6, kenar=5)
        if i < len(Z) - 1:
            a, b = nk[i], nk[i + 1]; ua, ub = (nk[j] + birim(A([0, 1, -.35])) * Z[j][2] * .9 + A([0, 0, -.25]) * Z[j][2] * .8 for j in (i, i + 1)); m = (ua + ub) / 2 * .85 + (a + b) / 2 * .15; v.ekle(np.array([a, b, ub, m, ua]), [(0, 1, 3), (1, 2, 3), (0, 3, 4)], yel(np.array([[i / 4, 1], [(i + 1) / 4, 1], [(i + 1) / 4, 0], [(i + .5) / 4, .15], [i / 4, 0]])), Z[i][0])
    h = v.yer['tripo::Head_0']
    for d in (-1, 1):
        for i in range(3): v.boynuz(v.yuzey(h + [d * .03, .03 * i - .02, -.02], (d, .3, -.2)) - [d * .02, 0, 0], (d, .3 + .3 * i, -.8), .20 - .03 * i, .020, 'tripo::Head_0', kor, (0, .2, 0), halka=6, kenar=5)


def magma_solucani(v):
    """Kabuğu kararmış, dikenli, damarlarında magma akan solucan"""
    agiz = (v.doygun() > .82) & (v.ton() < .05); v.boya((58, 44, 44), .9, 1 - agiz); v.catlak(.42, .10, LAV, 1 - agiz * .9); kor = v.renk_yeri(v.gecis((40, 30, 32), (100, 40, 26), (255, 150, 40), benek=.25))
    for p, n in v.noktalar(30, lambda c, n: (c[:, 1] > .7) & ((n[:, 2] < -.15) | (n[:, 1] > .5)), .26): v.boynuz(p - n * .05, n + [0, .35, -.1], v.r.uniform(.26, .48), .075, v.yakin_kemik(p), kor, (0, .3, 0), halka=6, kenar=6)


def kertenkele_savascisi(v):
    """Tepesi ve sırtı yelpazeli, çelik omuzluklu kertenkele savaşçısı"""
    v.boya((44, 96, 128), .75, (v.doygun() > .12).astype(float)); v.boya((235, 130, 40), .8, yumusak(v.gurultu(.10, tohum=2), .66, .74) * (v.N3[..., 2] < .3)); r = v.r
    yel = v.renk_yeri(v.gecis((40, 60, 110), (230, 90, 40), (255, 210, 80), benek=.15)); celik = v.renk_yeri(v.gecis((60, 62, 70), (130, 134, 146), (210, 214, 224))); h = v.yer['Head']
    for i in range(9): p = v.yuzey(h + [0, .02, .06 - .035 * i], (0, 1, -.12 * i)) - [0, .03, 0]; v.levha(p, (0, 1, -.35 - .12 * i), (0, .25, 1), .34 - .05 * abs(i - 3) * .7, .10, 'Head', yel, (0, 0, -.3), kalinlik=.01)
    for k in ('Spine02', 'Spine01', 'Waist', 'Kuyruk1', 'Kuyruk2', 'Kuyruk3'): p = v.yuzey(v.yer[k], (0, .25, -1)) + [0, 0, .03]; v.levha(p, (0, .55, -1), (0, 1, .4), .28, .22, k, yel, (0, .2, 0), kalinlik=.012, dilim=4)
    for d in (-1, 1):
        s = 'L' if d > 0 else 'R'; q = v.yuzey(v.yer[f'{s}_Upperarm'], (d, .8, 0)); e = birim(A([d, .8, 0]))
        for i in range(3): v.tup([q - e * .09 + [d * .03 * i, -.05 * i, 0], q + e * .02 + [d * .035 * i, -.055 * i, 0], q + e * .055 + [d * .035 * i, -.055 * i, 0]], [.15 - .01 * i, .11 - .01 * i, .002], f'{s}_Upperarm', celik, 8)
        v.boynuz(q + e * .03, e + [0, .4, 0], .20, .035, f'{s}_Upperarm', celik, halka=5, kenar=6)


def mahzen_zombisi(v):
    """Sırtına mezar taşı saplanmış, zincirli şişko zombi"""
    v.boya((104, 122, 112), .65); v.yosun((86, 98, 60), .45, .25); r = v.r; tas = v.renk_yeri(v.gecis((78, 80, 86), (120, 122, 128), (96, 104, 92), benek=.45)); demir = v.renk_yeri(v.gecis((44, 40, 42), (112, 100, 94), (70, 48, 38), benek=.4))
    m = v.yuzey(v.yer['Spine02'], (0, .3, -1)) + [.05, -.12, .08]; e = birim(A([-.18, 1, -.28])); y = birim(A([1, .18, 0])); a, n = e, birim(np.cross(y, e)); P = [(-.27, -.2), (.27, -.2), (.27, .55), (.17, .72), (0, .79), (-.17, .72), (-.27, .55)]; V = [m + y * x + e * h + n * z for z in (-.06, .06) for x, h in P]; k = len(P)
    F = [(k, k + i, k + i + 1) for i in range(1, k - 1)] + [(0, i + 1, i) for i in range(1, k - 1)] + [f for i in range(k) for f in ((i, (i + 1) % k, k + i), ((i + 1) % k, k + (i + 1) % k, k + i))]; v.ekle(np.array(V), F, tas(np.array([[(x + .3) / .6, (h + .2)] for _ in (0, 1) for x, h in P])), 'Spine02', True)
    for h, w, u in ((.42, .16, .035), (.42, .035, .16)): v.tup([m + e * h + n * .055, m + e * h + n * .085], [w * 1.1, w], 'Spine02', demir, 4, basik=u / w, duz=True, yon=y)
    for i in range(30):      # gövdeyi saran zincir
        a = i / 30 * 2 * np.pi; d = A([np.sin(a), 0, np.cos(a)]); p = v.yuzey(v.yer['Spine01'] + [0, .12 + .16 * np.sin(a), 0], d) + d * .01; g = birim(A([np.cos(a), .3 * np.cos(a), -np.sin(a)])); v.halka(p, d if i % 2 else np.cross(d, g), .062, .015, v.yakin_kemik(p), demir, 8, r2=.036, on=g)


def trol_sefi(v):
    """Kemik taçlı, dişli, sırtı kazıklı trol şefi"""
    v.boya((96, 116, 78), .55, (v.isik() > 60).astype(float)); r = v.r; kemik = v.renk_yeri(v.gecis((120, 104, 78), (205, 190, 155), (242, 234, 210))); odun = v.renk_yeri(v.gecis((60, 40, 26), (110, 74, 46), (170, 124, 80), benek=.4)); h = v.yer['Head']
    for i in range(9): a = i / 9 * 2 * np.pi; d = A([np.sin(a), 0, np.cos(a)]); v.boynuz(v.yuzey(h + [0, .06, 0], d + [0, .9, 0]) - [0, .03, 0], d * .5 + [0, 1, 0], .26 if i % 2 else .16, .024, 'Head', kemik, halka=5, kenar=5)
    for d in (-1, 1): p = v.yuzey(h + [d * .06, -.06, 0], (d * .2, -.05, 1)) - [0, 0, .03]; v.boynuz(p, (d * .7, -.1, 1), .24, .030, 'Head', kemik, (0, .9, -.1), halka=8)
    for p, n in v.noktalar(12, lambda c, n: (c[:, 1] > 1.25) & (n[:, 2] < -.3), .13): d = birim(n + [0, .7, 0]); v.boynuz(p - d * .08, d, r.uniform(.35, .60), .036, v.yakin_kemik(p), odun, halka=4, kenar=6, us=.35)


def jungle_trol(v):
    """Çamur ve sazlıkla kaplı bataklık trolü"""
    v.boya((112, 84, 52), .8); v.yosun((74, 92, 34), .30, .3); camur = 1 - yumusak(v.P3[..., 1] + (v.gurultu(.25) - .5) * .5, .5, .9); v.boya((58, 42, 28), .9, camur, .5); r = v.r; saz = v.renk_yeri(v.gecis((60, 74, 28), (120, 140, 50), (200, 190, 110), benek=.25)); kum = v.renk_yeri(v.gecis((70, 44, 26), (120, 78, 44)), 20, 32)
    for p, n in v.noktalar(22, lambda c, n: (c[:, 1] > 1.3) & (n[:, 1] > .1), .085):
        k = v.yakin_kemik(p)
        for i in range(3): d = birim(A([0, 1, -.15]) + n * .4 + r.normal(size=3) * .25); L = r.uniform(.25, .55); v.levha(p - d * .02, d, birim(np.cross(d, r.normal(size=3))), L, .045, k, saz, r.normal(size=3) * .2, sekil=lambda t: 1 - .9 * t, kalinlik=.008, dilim=4)
        if r.random() < .35: d = birim(A([0, 1, 0]) + n * .25); v.tup([p, p + d * .42], [.008, .008], k, saz, 4); v.tup([p + d * .40, p + d * .42, p + d * .56, p + d * .58], [.004, .026, .026, .004], k, kum, 6)


def goblin_samani(v):
    """Kafataslı başlıklı, mor boyalı goblin şamanı"""
    v.boya((104, 92, 140), .6, v.bolge('Head', 'arm', 'Hand', 'Index', 'Mid', 'Ring', 'Pinky', 'Thumb')); savas_boyasi(v, (90, 255, 190), (.62, .74, .88), .016); kemik = v.renk_yeri(v.gecis((130, 114, 84), (210, 196, 162), (244, 236, 214))); t = [v.renk_yeri(v.gecis(*r, benek=.12), 24, 48) for r in (((50, 26, 70), (130, 60, 180), (120, 255, 210)), ((30, 26, 36), (70, 60, 90), (190, 170, 230)))]; h = v.yer['Head']
    tuyluk(v, 'Head', h + [0, .10, -.03], (0, 0, 1), 11, .40, t, .06, 100, -.35)
    for d in (-1, 1): p = v.yuzey(h + [0, .06, 0], (d * .8, 1, .2)) - [d * .02, .03, 0]; v.boynuz(p, (d, .7, 0), .34, .030, 'Head', kemik, (-d * .3, .7, -.2), halka=9, burgu=.06)
    for i in range(11): a = (i - 5) / 5 * 1.5; d = A([np.sin(a), 0, np.cos(a)]); p = v.yuzey(v.yer['Spine02'] + [0, .02 - .06 * np.cos(a), 0], d); v.boynuz(p, (0, -1, 0) + d * .3, .09, .014, 'Spine02', kemik, halka=4, kenar=5)


def goblin_okcusu(v):
    """Yaprak pelerinli, kukuletalı goblin okçusu"""
    v.boya((86, 124, 60), .6, v.bolge('Head', 'arm', 'Hand', 'Index', 'Mid', 'Ring', 'Pinky', 'Thumb')); r = v.r; y = [v.renk_yeri(v.gecis(*k, benek=.25), 28, 48) for k in (((30, 54, 22), (70, 112, 38), (140, 170, 66)), ((60, 60, 20), (130, 116, 40), (200, 150, 60)))]; h = v.yer['Head']; s2 = v.yer['Spine02']
    for k in range(4):
        for i in range(13): a = i / 13 * 2 * np.pi + k * .24; d = A([np.sin(a), 0, np.cos(a)]); v.levha(s2 + d * [.15 + .03 * k, 0, .12 + .03 * k] + [0, .10 - .085 * k, -.02], d * .55 + [0, -1, 0], np.cross(d, (0, 1, 0)), .20, .11, 'Spine02', y[(i + k) % 2], kalinlik=.018, dilim=4)
    for p, n in v.noktalar(38, lambda c, n: (c[:, 1] > h[1] + .03) & (abs(c[:, 0] - h[0]) < .12) & ((c[:, 2] < h[2] + .03) | (n[:, 1] > .6)), .035): d = birim(n * .5 + [0, -.35, -.7]); v.levha(p, d, birim(np.cross(d, n + .01)), r.uniform(.12, .18), .09, 'Head', y[int(r.integers(2))], n * .2, kalinlik=.015, dilim=4)


TARIF = {
    'cehennem_tazisi': ('boz_kurt', cehennem_tazisi), 'goblin_krali': ('goblin', goblin_krali), 'kara_cam_kolosu': ('kara_cam_muhafiz', kara_cam_kolosu),
    'volkan_devi': ('tas_golem', volkan_devi), 'lav_devi': ('tas_golem', lav_devi), 'jungle_tas_muhafiz': ('tas_dev', jungle_tas_muhafiz),
    'kabile_savascisi': ('ork_savascisi', kabile_savascisi), 'kabile_sefi': ('ork_savascisi', kabile_sefi), 'kabile_okcusu': ('ork_okcusu', kabile_okcusu), 'ork_savas_beyi': ('ork_savascisi', ork_savas_beyi),
    'mezar_sovalyesi': ('kor_sovalyesi', mezar_sovalyesi), 'kor_generali': ('kor_sovalyesi', kor_generali), 'mahzen_hortlagi': ('gulyabani', mahzen_hortlagi), 'ocak_hortlagi': ('gulyabani', ocak_hortlagi),
    'mezar_cadisi': ('cadi', mezar_cadisi), 'kul_cadisi': ('cadi', kul_cadisi), 'sis_cadisi': ('cadi', sis_cadisi),
    'alev_cini': ('ates_elementali', alev_cini), 'ruh_yakan': ('ates_elementali', ruh_yakan), 'kor_bekcisi': ('ates_elementali', kor_bekcisi), 'kor_lordu': ('ates_elementali', kor_lordu),
    'iblis_komutani': ('iblis', iblis_komutani), 'iblis_okcusu': ('iblis', iblis_okcusu), 'suru_lideri_kurt': ('boz_kurt', suru_lideri_kurt), 'kul_kurdu': ('boz_kurt', kul_kurdu), 'kara_ayi': ('boz_ayi', kara_ayi),
    'jungle_orumcek': ('dev_orumcek', jungle_orumcek), 'mezar_orumcegi': ('dev_orumcek', mezar_orumcegi), 'kum_akrebi': ('kara_cam_akrebi', kum_akrebi), 'dev_akrep': ('kara_cam_akrebi', dev_akrep), 'jungle_akrep': ('kara_cam_akrebi', jungle_akrep),
    'jungle_harpi': ('harpya', jungle_harpi), 'yasli_agac_ruhu': ('agac_ruhu', yasli_agac_ruhu), 'yasli_semender': ('ates_semenderi', yasli_semender), 'magma_solucani': ('solucan', magma_solucani), 'kertenkele_savascisi': ('kertenkele', kertenkele_savascisi),
    'mahzen_zombisi': ('curuk_zombi', mahzen_zombisi), 'trol_sefi': ('bataklik_trolu', trol_sefi), 'jungle_trol': ('bataklik_trolu', jungle_trol), 'goblin_samani': ('goblin', goblin_samani), 'goblin_okcusu': ('goblin', goblin_okcusu),
}
