"""arazi_yontu.py'nin tarifleri: Kızıl Kanyon ve Kül Dağları'nın yolları, meydanları, sıvıları ve elle konan yapıları.

Koordinat: haritanın kendi x, z'si (m); z kuzeye artar. yollar: (x, z, yükseklik). meydanlar: (x, z, yarıçap, yükseklik).
basamaklar: (yolun açıklığından uzaklık, yükselme). sivilar.yol: (x, z, yüzeyin kotu, yarı en).
yapilar: model (Doga/Bitki), x, z, yon (derece), boy (m), engel [(x, z, yarıçap)] yapının kendi eksenlerinde yürünmez daireler.
"""
import math
import os
import numpy as np


def ss(a, b, x):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def bolgeler(kok, ad):
    """bolgeler.yaml ve bosslar.yaml'daki yaratık yerleri: (ad, x, z, yarıçap)."""
    import yaml
    d = yaml.safe_load(open(os.path.join(kok, "server/data/bolgeler.yaml"), encoding="utf-8"))
    out = [(b["canavar"], b["x"], b["z"], b["yaricap"]) for b in d["bolgeler"] if b.get("harita") == ad]
    b = yaml.safe_load(open(os.path.join(kok, "server/data/bosslar.yaml"), encoding="utf-8"))
    for l in b.values():
        if isinstance(l, list):
            out += [("BOSS " + q["canavar"], q["x"], q["z"], 12) for q in l if isinstance(q, dict) and q.get("harita") == ad]
    return out


def ton_kanyon(s, n1, n3):
    """Yeşillik: nehrin ve vahanın kıyısı."""
    u = np.clip(s.dsivi, 0, 99)
    return ss(26, 3, u + (n1 - 0.5) * 26 + (n3 - 0.5) * 12) * ss(-1, 0.5, s.dsivi)


def ton_kul(s, n1, n3):
    """Yanık, kor saçılmış toprak: lavın kıyısı (0,55 üstü koru da yakar) ve yosunların arasındaki kara kül tarlaları."""
    u = np.clip(s.dsivi, 0, 99)
    kor = ss(17, 1, u + (n1 - 0.5) * 14 + (n3 - 0.5) * 9)
    # Güneyde (giriş) yosun bol; kuzeye, Kor Zirvesi'ne çıktıkça kül kaplar.
    kuzey = np.linspace(0, 1, kor.shape[0])[:, None]
    kul = np.maximum(ss(46, 22, u + (n1 - 0.5) * 20), ss(0.60, 0.70, n1 * 0.55 + n3 * 0.45 + ss(0.2, 0.9, kuzey) * 0.24)) * 0.52
    return np.maximum(kor, kul)


# ---------------------------------------------------------------- yapılar
# Aynı grup + aynı model oyunda tek çizimdir: bir uğrak yerinin bütün parçaları aynı grubu taşır.

def Y(model, x, z, yon=0, boy=1.0, grup="", engel=None, **k):
    """engel: sayı → ortasında tek daire (m); liste → [(x, z, yarıçap)]. yon=0: modelin ön yüzü kuzeye (+z) bakar.
    yoldan: yola bundan yakın düşerse konmaz. yasla: (x, z, açı) → o noktadan o yöne gidince çıkan ilk kayaya yaslanır."""
    d = dict(model="Kit_" + model if model else "", x=round(x, 2), z=round(z, 2), yon=round(yon % 360, 1), boy=round(boy, 2), grup=grup)
    if engel is not None:
        d["engel"] = [(0, 0, engel)] if isinstance(engel, (int, float)) else engel
    d.update(k)
    return d


def bak(x, z, hx, hz):
    """(x, z)'den (hx, hz)'ye bakan yön."""
    return math.degrees(math.atan2(hx - x, hz - z))


def cember(cx, cz, r, n, bas=0.0):
    for i in range(n):
        a = math.radians(bas + 360 * i / n)
        yield i, cx + math.sin(a) * r, cz + math.cos(a) * r, math.degrees(a)


def rast(tohum):
    return np.random.default_rng(tohum)


CADIR = [(-1.1, 0, 1.6), (1.1, 0, 1.6)]
ARABA = [(-1.2, 0, 1.3), (1.2, 0, 1.3)]
KAZIK = [(-1.3, 0, 1.0), (0, 0, 1.0), (1.3, 0, 1.0)]


def ates(x, z, g, boy=1.9):
    return [Y("Ates", x, z, 0, boy, g, 1.0, alev=round(boy * 1.05, 2), gor=200, tonsuz=True)]


def mangal(x, z, g, boy=2.6):
    return [Y("Zindan_Mangal", x, z, 40, boy, g, 0.9, gor=220, tonsuz=True),
            Y("", x, z, 0, 1, g, alev=round(boy * .62, 2), kat=round(boy * .84, 2), gor=220)]


def kazik_duvar(cx, cz, r, g, yoldan=7.0, kirik=0.12, tohum=1, boy=4.3):
    """Sivri kazıklardan daire duvar; yolun geçtiği yer kapıdır."""
    R, out = rast(tohum), []
    n = int(2 * math.pi * r / (boy * 0.93))
    for i, x, z, a in cember(cx, cz, r, n):
        if R.random() < kirik:
            continue
        out.append(Y("Kazik", x, z, a + 180 + R.uniform(-5, 5), boy * R.uniform(.95, 1.08), g, KAZIK, yoldan=yoldan,
                     egim=round(R.uniform(-6, 6), 1), gor=260))
    return out


def cadirlar(cx, cz, r, acilar, g, boy=5.2):
    out = []
    for a in acilar:
        q = math.radians(a)
        x, z = cx + math.sin(q) * r, cz + math.cos(q) * r
        out.append(Y("BezCadir", x, z, bak(x, z, cx, cz) + 90, boy, g, CADIR, yoldan=5, gor=240))
    return out


def sancaklar(noktalar, g, model="SancakOrk", boy=6.0):
    return [Y(model, x, z, yon, boy, g, 0.5, tonsuz=True, gor=280) for x, z, yon in noktalar]


def kemer(x, z, yon, g, boy=36):
    """Yolun üstünden geçen yıkık kemer: (x, z) yolun ortası, yon yolun yönü."""
    a, k = math.radians(yon), boy / 36
    ox, oz = 2 * k, -7 * k
    px, pz = x - (ox * math.cos(a) + oz * math.sin(a)), z - (-ox * math.sin(a) + oz * math.cos(a))
    return [Y("TasKemer", px, pz, yon, boy, g, [(7 * k, 6 * k, 2.4), (11 * k, 17 * k, 2.4), (11 * k, -7 * k, 2.4), (-7 * k, -7 * k, 2.4)],
              gom=0.02, gor=420)]


def fener(x, z, g):
    return Y("Fener", x, z, 0, 3.6, g, 0.5, yoldan=3.4, gor=170)


def ork_kampi(cx, cz, r, g, tohum, cadir):
    R = rast(tohum)
    o = kazik_duvar(cx, cz, r, g, tohum=tohum) + cadirlar(cx, cz, r - 7.5, cadir, g)
    o += [Y("Sunak", cx, cz + 1, 180, 8.5, g, 2.0, gom=0.02, gor=320)]
    o += ates(cx + 9, cz - 6, g) + ates(cx - 10, cz + 7, g)
    for i, x, z, a in cember(cx, cz, r - 3, 5, R.uniform(0, 70)):
        o.append(Y("SancakOrk", x, z, a + 180, 6.2, g, 0.5, tonsuz=True, yoldan=5, gor=300))
    for _ in range(7):
        a, q = R.uniform(0, 6.28), R.uniform(r * .45, r - 4)
        m, b = [("Fici", 1.25), ("OdunYigini", 2.6), ("Zindan_Kemik", 2.2), ("SandikEski", 1.3)][R.integers(4)]
        o.append(Y(m, cx + math.sin(a) * q, cz + math.cos(a) * q, R.uniform(0, 360), b, g, b * .4, yoldan=5, gor=120))
    return o


def ork_karakolu(cx, cz, yon, g):
    a, o = math.radians(yon), []
    for q in (-52, -26, 0, 26, 52):
        t = a + math.radians(q)
        o.append(Y("Kazik", cx + math.sin(t) * 13, cz + math.cos(t) * 13, math.degrees(t) + 180, 4.3, g, KAZIK, yoldan=6, gor=240))
    o += cadirlar(cx, cz, 9, [yon + 30, yon - 35], g) + ates(cx, cz, g, 1.6)
    o += sancaklar([(cx + math.sin(a + q) * 11, cz + math.cos(a + q) * 11, yon + 180) for q in (1.2, -1.2)], g)
    return o


def giris_kampi(g):
    """Geçidin, tüccarın ve doğma yerinin çevresi: gezginlerin konağı."""
    o = [Y("BezCadir", 440, 70, 0, 5.4, g, CADIR), Y("BezCadir", 442, 88, 25, 5.0, g, CADIR), Y("AtArabasi", 385, 82, 65, 5.0, g, ARABA),
         Y("Kuyu", 383, 62, 20, 3.6, g, 1.8), Y("ElArabasi", 391, 94, 200, 2.4, g, 0.9)]
    o += [Y("Fici", x, z, 0, 1.25, g, 0.6) for x, z in ((432, 86), (433.4, 87), (446, 80), (380, 88), (388, 56))]
    o += [Y("Saman", 379, 74, 30, 2.0, g, 0.9), Y("Saman", 381, 71.5, 100, 1.8, g, 0.9), Y("OdunYigini", 434, 64, 80, 2.8, g, 1.1),
          Y("SandikEski", 436, 80, 260, 1.3, g, 0.6)]
    o += ates(434, 76, g, 1.7) + [fener(x, z, g) for x, z in ((400.5, 98), (418.5, 98), (396, 58), (424, 58))]
    return o


def vaha(cx, cz, r, n, g, tohum):
    R, o = rast(tohum), []
    for i, x, z, a in cember(cx, cz, r, n, R.uniform(0, 60)):
        for _ in range(1 + (R.random() < .55)):
            o.append(Y("SadakAgac", x + R.uniform(-5, 5), z + R.uniform(-4, 4), R.uniform(0, 360), R.uniform(5.5, 10.5), g, 0.7, yoldan=5,
                       tonsuz=True, egim=round(R.uniform(-7, 7), 1), gor=300))
    for _ in range(n * 2):
        a, q = R.uniform(0, 6.28), r + R.uniform(-3, 8)
        o.append(Y("ColCali", cx + math.sin(a) * q, cz + math.cos(a) * q, R.uniform(0, 360), R.uniform(1.1, 2.0), g, yoldan=4, tonsuz=True, gor=110))
    return o


def kanyon_yapilar():
    o = giris_kampi("giris") + kemer(446, 196, -14, "kemer1")
    o += [fener(x, z, "fg") for x, z in ((422, 118), (433, 157), (282, 226), (270, 214), (394, 286), (408, 274))]
    o += [fener(x, z, "fk") for x, z in ((402, 452), (419, 463), (404, 612), (384, 600), (614, 438), (198, 454), (654, 625), (180, 592))]
    # Akbaba ve harpi kayalarının tepesinde kuru ağaç, dibinde kemik
    for x, z, g in ((232, 173, "akb"), (616, 181, "akb"), (256, 710, "har"), (554, 710, "har")):
        o += [Y("KuruAgac", x, z, x, 9.5, g, gor=350), Y("Zindan_Kemik", x + 17, z - 6, 40, 2.6, g, 1.0, gor=130),
              Y("Zindan_Kemik", x - 15, z + 9, 140, 2.2, g, 0.9, gor=130)]
    # Bakır madeni (batı, Taş Devler'in yeri)
    g = "maden"
    o += [Y("MadenAgzi", 0, 0, 0, 9.0, g, 3.5, yasla=(282, 262, 40), don=-60, ic=1.5, gor=320),
          Y("MadenVagonu", 288, 270, 40, 2.8, g, 1.2), Y("MadenVagonu", 276, 256, 65, 2.8, g, 1.2), Y("OdunYigini", 292, 256, 10, 3.0, g, 1.2)]
    o += [Y("Cevher", x, z, x * 7, b, g, b * .4) for x, z, b in ((294, 262, 2.4), (290, 278, 3.4), (271, 274, 1.8), (298, 268, 1.5), (268, 252, 2.2))]
    # Unutulmuş tapınaklar
    for cx, cz, g in ((640, 276, "tapinak"), (146, 258, "tapinak2")):
        o += [Y("Sutun", x, z, a, 5.5 + (i * 7 % 3) * 1.1, g, 1.1, yoldan=5, gor=300) for i, x, z, a in cember(cx, cz, 17, 8, 12)]
        o += [Y("YikikDuvar", cx - 13, cz + 14, 140, 5.5, g, [(-1.5, 0, 1.3), (1.5, 0, 1.3)], yoldan=6, gor=260),
              Y("DikiliTas", cx + 4, cz + 19, 0, 7.5, g, 1.4, yoldan=5, gor=300)]
    # Kumda dev iskeletler
    for x, z, yon, boy, g in ((446, 316, 35, 24, "iskelet"), (366, 330, 110, 15, "iskelet"), (322, 584, 70, 26, "iskelet2"),
                              (676, 602, 150, 20, "iskelet3"), (158, 622, 20, 20, "iskelet4")):
        o.append(Y("Kaburga", x, z, yon, boy, g, tonsuz=True, gor=360, gom=0.01))
    # Vaha ve nehir boyu
    o += vaha(290, 390, 24, 9, "vaha", 5) + vaha(560, 372, 18, 7, "vaha2", 6)
    o += vaha(432, 398, 21, 6, "nehir1", 8) + vaha(160, 386, 17, 5, "nehir0", 9) + vaha(690, 374, 18, 5, "nehir2", 11)
    o += [Y("BezCadir", 318, 422, 300, 5.4, "vaha", CADIR), Y("AtArabasi", 306, 432, 20, 5.0, "vaha", ARABA, yoldan=4)] + ates(314, 414, "vaha", 1.6)
    # Ork kampları ve karakolları
    o += ork_kampi(202, 442, 31, "orkbati", 21, [20, 75, 130, 200, 330]) + ork_kampi(606, 446, 31, "orkdogu", 22, [10, 80, 150, 215, 280])
    o += ork_karakolu(514, 499, 0, "kar1") + ork_karakolu(690, 530, 90, "kar2") + ork_karakolu(235, 500, 90, "kar3")
    # Tepegöz'ün taş çemberi
    o += [Y("DikiliTas", x, z, a + 90, 6.5 + (i * 5 % 4), "tepegoz", 1.5, yoldan=5, gor=360) for i, x, z, a in cember(410, 457, 27, 11, 8)]
    o += [Y("Zindan_Kemik", x, z, yon, b, "tepegoz", b * .4, gor=160) for x, z, yon, b in ((392, 470, 30, 4.2), (429, 443, 200, 3.4), (424, 474, 120, 2.6))]
    # Ork kalesi (kuzey)
    g = "kale"
    o += kazik_duvar(410, 698, 45, g, tohum=41, kirik=0.05, boy=5.4) + cadirlar(410, 698, 35, [55, 85, 118, 236, 268, 300], g, 6.4)
    o += [Y("Zindan_Taht", 410, 741, 180, 5.6, g, 2.2, gor=300, tonsuz=True), Y("CokmusKule", 447, 733, 200, 24, g, 8.5, gom=0.03, gor=420),
          Y("Sunak", 374, 728, 140, 9, g, 2.0, gom=.02, gor=320)]
    o += mangal(403, 738, g, 3) + mangal(417, 738, g, 3) + mangal(402, 652, g, 3) + mangal(419, 652, g, 3) + ates(392, 690, g, 2.3) + ates(431, 703, g, 2.3)
    o += sancaklar([(400, 742, 180), (420, 742, 180), (400, 654, 180), (421, 654, 180), (384, 712, 150), (436, 690, 220)], g, boy=7)
    o += [Y("Zindan_Kemik", 398, 726, 0, 3.0, g, 1.2), Y("Zindan_Kemik", 428, 744, 90, 2.6, g, 1.1), Y("OdunYigini", 378, 678, 20, 3.2, g, 1.2),
          Y("OdunYigini", 442, 676, 160, 3.2, g, 1.2), Y("Fici", 381, 684, 0, 1.4, g, .6), Y("Fici", 440, 681, 0, 1.4, g, .6)]
    return o + kemer(388, 602, 45, "kemer2", 34)


def kopru_basi(x, z, yon, g, r=17):
    """Lavın üstünden geçen setin dört köşesinde sütun, iki yanında yıkık korkuluk."""
    a, o = math.radians(yon), []
    s, c = math.sin(a), math.cos(a)
    P = lambda u, v: (x + s * u + c * v, z + c * u - s * v)
    o += [Y("Zindan_Sutun", *P(u, v), yon, 6.4, g, 1.0, tonsuz=True, gor=300) for u in (-r, r) for v in (-6.6, 6.6)]
    o += [Y("YikikDuvar", *P(u, v), yon + 90, 4.6, g, [(-1.3, 0, .8), (1.3, 0, .8)], gom=.30, gor=240) for u in (-r * .45, r * .45) for v in (-6.3, 6.3)]
    return o


def bazaltlar(cx, cz, r, n, g, tohum):
    R, o = rast(tohum), []
    k = dict(tonsuz=True, gor=380, gom=0.05)
    for i, x, z, a in cember(cx, cz, r, n, R.uniform(0, 40)):
        b = R.uniform(6, 12)
        o.append(Y("BazaltSutun", x + R.uniform(-3, 3), z + R.uniform(-3, 3), R.uniform(0, 360), b, g, b * .42, yoldan=5 + b * .5, **k))
        if R.random() < .6:
            o.append(Y("BazaltSutun", x + R.uniform(-7, 7), z + R.uniform(-7, 7), R.uniform(0, 360), b * .5, g, b * .2, yoldan=7, **k))
    return o


def iblis_kampi(cx, cz, r, g, tohum):
    R = rast(tohum)
    o = [Y("SancakIblis", x, z, a + 180, 7.0, g, 0.5, tonsuz=True, yoldan=5, gor=320) for i, x, z, a in cember(cx, cz, r, 6, R.uniform(0, 60))]
    for i, x, z, a in cember(cx, cz, r - 7, 4, R.uniform(0, 90)):
        o += mangal(x, z, g, 2.8)
    o += [Y("Sunak", cx, cz, 180, 9, g, 2.0, yoldan=6, gor=320, gom=.02)]
    o += [Y("Zindan_Kemik", x, z, a, 3.0, g, 1.2, yoldan=5, tonsuz=True, gor=150) for i, x, z, a in cember(cx, cz, r - 2, 5, R.uniform(0, 70))]
    return o


def mezarlik(cx, cz, g):
    o = [Y("Zindan_Lahit", cx + u, cz + v, 0, 3.6, g, 1.5, yoldan=5, tonsuz=True, gor=170) for u in (-28, 28) for v in (-8, 2, 12)]
    for i in range(12):
        o.append(Y("DikiliTas", cx - 26 + (i % 6) * 10.4, cz + (23 if i < 6 else -22), (i * 37) % 21 - 10, 2.6 + (i * 5 % 3) * .5, g, 0.8, yoldan=5, gor=170))
    return o + [Y("Zindan_Heykel", cx + u, cz + 21, 180, 7.5, g, 1.6, yoldan=5, tonsuz=True, gor=320) for u in (-9, 9)]


def kul_yapilar():
    o = giris_kampi("giris")
    o += [fener(x, z, "fg") for x, z in ((408, 120), (392, 112), (376, 212), (416, 254), (278, 180), (206, 150), (690, 232))]
    o += [fener(x, z, "fk") for x, z in ((416, 404), (400, 396), (436, 484), (684, 362), (214, 314), (402, 644), (422, 656))]
    # Yanmış köy
    g = "koy"
    o += [Y("YikikDuvar", x, z, yon, b, g, [(-1.6, 0, 1.4), (1.6, 0, 1.4)], yoldan=5, gor=260) for x, z, yon, b in
          ((288, 160, 90, 6.5), (292, 172, 180, 6), (310, 158, 20, 6.5), (314, 170, 270, 6), (300, 180, 200, 5.5), (284, 178, 130, 5))]
    o += [Y("AtArabasi", 302, 164, 130, 5, g, ARABA), Y("Tekerlek", 306, 168, 30, 1.5, g, egim=80), Y("Kuyu", 296, 152, 0, 3.6, g, 1.8),
          Y("Fici", 290, 166, 0, 1.3, g, .6), Y("Fici", 312, 176, 0, 1.3, g, .6)]
    o += [Y("YanikAgac", x, z, x, b, g, 0.7, tonsuz=True, gor=300) for x, z, b in ((280, 168, 11), (318, 162, 12), (304, 186, 10), (294, 146, 12))]
    o += ates(299, 170, g, 2.2)
    # Lanetli ocak
    g = "ocak"
    o += [Y("MadenAgzi", 0, 0, 0, 9.5, g, 3.5, yasla=(402, 256, 300), don=-60, ic=1.5, gor=320)]
    o += mangal(394, 280, g, 3) + mangal(424, 262, g, 3) + mangal(420, 284, g, 3) + mangal(388, 246, g, 3)
    o += [Y("MadenVagonu", 392, 258, 120, 2.8, g, 1.2), Y("MadenVagonu", 428, 250, 20, 2.8, g, 1.2), Y("OdunYigini", 430, 268, 80, 3.2, g, 1.2),
          Y("Cevher", 384, 256, 0, 3.2, g, 1.3), Y("Cevher", 434, 258, 60, 2.6, g, 1.1), Y("Fici", 427, 274, 0, 1.3, g, .6)]
    # Lav geçitleri
    o += kopru_basi(412, 306, -8, "kopru1") + kopru_basi(400, 578, 0, "kopru2") + kopru_basi(310, 660, 80, "kopru3")
    o += kopru_basi(506, 662, 95, "kopru4") + kopru_basi(690, 312, -4, "kopru5")
    # Kara cam sırtları
    o += bazaltlar(204, 326, 27, 9, "cam1", 51) + bazaltlar(692, 368, 25, 8, "cam2", 52) + bazaltlar(588, 366, 27, 9, "cam3", 53) + bazaltlar(562, 256, 46, 6, "cam4", 54)
    # Kül cadılarının yeri
    for cx, cz, g in ((128, 456, "cadi1"), (690, 458, "cadi2")):
        o += [Y("Sunak", x, z, a + 180, 6.5, g, 1.6, yoldan=5, gor=260, gom=.02) for i, x, z, a in cember(cx, cz, 23, 4, 40)]
        o += [Y("YanikAgac", x, z, a, 9 + i % 3 * 2, g, 0.7, yoldan=5, tonsuz=True, gor=300) for i, x, z, a in cember(cx, cz, 27, 7, 10)]
        o += mangal(cx + 3, cz + 2, g, 2.4)
    # İblis Kapısı
    o += iblis_kampi(238, 500, 36, "ib1", 61) + iblis_kampi(582, 490, 33, "ib2", 62) + iblis_kampi(412, 480, 38, "ib3", 63)
    g = "kapi"
    o += kemer(404, 528, -5, g, 40) + [Y("Zindan_Heykel", x, 516, 180, 9.0, g, 1.9, tonsuz=True, gor=380) for x in (390, 421)]
    o += mangal(395, 512, g, 3.4) + mangal(417, 512, g, 3.4)
    # Kor şövalyelerinin mezarlıkları
    o += mezarlik(200, 692, "mez1") + mezarlik(620, 690, "mez2")
    o += [Y("CokmusKule", 158, 706, 90, 25, "mez1", 8.5, gom=.03, gor=420), Y("CokmusKule", 662, 712, 270, 25, "mez2", 8.5, gom=.03, gor=420)]
    # Ejderin yuvası ve Kor Zirvesi
    g = "zirve"
    o += [Y("Kaburga", 446, 652, 25, 24, g, tonsuz=True, gor=380, gom=.01), Y("Zindan_Kemik", 374, 684, 0, 4.0, g, 1.6, tonsuz=True, gor=170),
          Y("Zindan_Kemik", 452, 690, 70, 3.6, g, 1.5, tonsuz=True, gor=170), Y("YanikKatedral", 410, 764, 180, 28, g, [(0, -2, 10.5)], gom=.09, gor=420, tonsuz=True)]
    for z in (696, 710, 724):
        o += mangal(399, z, g, 3) + mangal(421, z, g, 3)
    o += sancaklar([(393, 703, 180), (427, 703, 180), (390, 740, 180), (430, 740, 180)], g, "SancakIblis", 7.5)
    return o + [Y("Zindan_Heykel", x, 744, 180, 8.5, g, 1.8, tonsuz=True, gor=360) for x in (396, 424)]


KANYON = dict(
    tohum=404, giris=(410, 70), koridor=23, dalga=6.0, engebe=11, zirve=26,
    basamaklar=[(0, 13), (16, 11), (36, 11)],
    kenar=[(62, 10), (44, 15), (26, 18)],
    ton=ton_kanyon,
    yollar=[
        # ana yol: geçitten ork kalesine
        [(410, 30, 0), (410, 70, 0), (414, 112, 1), (440, 152, 3), (446, 196, 5), (418, 238, 4), (400, 280, 1), (412, 322, -1), (436, 362, -1.6),
         (430, 400, -2.6), (414, 432, 0), (410, 457, 1), (396, 494, 4), (364, 530, 8), (362, 572, 10), (392, 606, 13), (418, 640, 17), (410, 690, 20), (410, 735, 21)],
        # batı halkası
        [(414, 112, 1), (366, 128, 3), (318, 140, 6), (286, 172, 8), (276, 220, 8), (262, 258, 9), (206, 268, 12), (146, 262, 13), (124, 304, 11), (138, 346, 6),
         (162, 388, 0.6), (186, 418, 9), (204, 448, 14), (232, 492, 16), (214, 548, 13), (176, 600, 10), (190, 654, 13), (232, 690, 17), (288, 734, 19), (346, 730, 20), (410, 712, 20)],
        # doğu halkası
        [(440, 152, 3), (500, 150, 6), (560, 158, 9), (600, 196, 11), (620, 240, 13), (650, 282, 14), (688, 326, 9), (684, 372, -3.4), (650, 410, 5), (612, 444, 13),
         (626, 494, 14), (680, 532, 16), (694, 580, 15), (660, 620, 14), (610, 664, 17), (556, 698, 19), (486, 716, 20), (410, 712, 20)],
        # ara yollar
        [(276, 220, 8), (330, 256, 6), (400, 280, 1)],
        [(400, 280, 1), (450, 268, 4), (500, 254, 8), (560, 252, 11), (620, 240, 13)],
        [(204, 448, 14), (262, 440, 10), (330, 446, 4), (410, 457, 1)],
        [(410, 457, 1), (462, 482, 5), (514, 494, 9), (566, 476, 12), (612, 444, 13)],
        [(362, 572, 10), (314, 580, 11), (250, 590, 12), (176, 600, 10)],
        [(392, 606, 13), (460, 590, 12), (530, 590, 13), (600, 604, 14), (660, 620, 14)],
        [(330, 446, 4), (300, 414, 0), (290, 398, -0.8)],
    ],
    meydanlar=[
        (410, 66, 26, 0), (232, 176, 40, 9), (616, 178, 40, 11), (146, 258, 24, 13), (282, 262, 24, 9), (498, 250, 24, 8), (640, 276, 24, 14),
        (408, 312, 46, -1), (136, 338, 20, 7), (690, 330, 20, 9), (202, 442, 38, 14), (606, 446, 38, 13), (514, 497, 18, 9), (690, 530, 18, 16),
        (234, 499, 16, 16), (410, 456, 36, 1), (336, 572, 22, 10.5), (170, 606, 22, 10), (662, 614, 22, 14), (410, 698, 50, 20),
        (256, 706, 36, 18), (556, 706, 36, 19), (290, 392, 20, -0.6),
    ],
    dikitler=[(232, 173, 14, 17), (616, 181, 14, 17), (256, 710, 11, 15), (554, 710, 11, 15)],
    kum=[(408, 316, 62, 2.6), (336, 572, 34, 2.2), (170, 606, 34, 2.2), (662, 614, 34, 2.2)],
    sivilar=[dict(tur="su", derin=0.75, kiyi=15, kuyu=[(290, 390, 21), (560, 372, 15)],
                  yol=[(24, 404, 3.0, 8), (70, 398, 1.6, 7), (118, 384, 0.6, 6.5), (168, 386, 0.0, 6.5), (228, 378, -0.8, 7), (290, 388, -1.4, 8), (346, 400, -2.0, 7),
                       (428, 396, -3.0, 7), (492, 386, -3.4, 7), (560, 374, -3.7, 8), (626, 370, -3.9, 7), (690, 374, -4.2, 7), (748, 384, -4.6, 8), (800, 380, -5.0, 9)])],
    yapilar=kanyon_yapilar(),
)

KUL = dict(
    tohum=661, giris=(410, 70), koridor=25, dalga=7.0, engebe=12, zirve=44,
    basamaklar=[(0, 12), (17, 13), (38, 14)],
    kenar=[(60, 12), (42, 18), (24, 24)],
    ton=ton_kul,
    yollar=[
        [(410, 30, 0), (410, 70, 0), (400, 116, 1), (374, 160, 3), (384, 208, 5), (408, 250, 6), (412, 306, 6), (396, 352, 8), (408, 400, 11), (410, 440, 13), (424, 482, 14),
         (404, 526, 15), (400, 566, 16), (404, 606, 19), (412, 650, 23), (410, 690, 26), (410, 736, 29)],
        # batı halkası
        [(400, 116, 1), (340, 134, 3), (270, 146, 4), (196, 158, 7), (156, 194, 8), (152, 236, 8), (190, 272, 8), (208, 322, 9), (156, 366, 13), (128, 410, 16), (128, 456, 18),
         (176, 484, 17), (222, 488, 15), (250, 526, 15), (214, 574, 17), (206, 630, 20), (204, 690, 23), (232, 738, 26)],
        # doğu halkası
        [(400, 116, 1), (470, 142, 3), (536, 158, 5), (622, 194, 5), (686, 220, 8), (702, 270, 8), (690, 322, 8), (692, 368, 12), (700, 420, 16), (690, 460, 17), (640, 478, 16),
         (584, 490, 15), (580, 540, 16), (624, 590, 18), (620, 646, 21), (622, 696, 24), (622, 744, 27)],
        # ara yollar
        [(384, 208, 5), (322, 196, 5), (262, 176, 4), (196, 158, 7)],
        [(408, 250, 6), (470, 252, 6), (548, 262, 5), (620, 262, 6), (702, 270, 8)],
        [(396, 352, 8), (332, 376, 10), (278, 388, 11), (208, 322, 9)],
        [(408, 400, 11), (490, 404, 12), (572, 390, 12), (640, 372, 12), (692, 368, 12)],
        [(424, 482, 14), (340, 482, 14), (250, 492, 15), (222, 488, 15)],
        [(424, 482, 14), (500, 492, 14), (584, 490, 15)],
        [(206, 630, 20), (262, 650, 21), (312, 660, 22), (372, 664, 24), (412, 650, 23)],
        [(620, 646, 21), (560, 654, 22), (506, 662, 22), (446, 666, 24), (412, 650, 23)],
    ],
    meydanlar=[
        (410, 66, 26, 0), (688, 220, 18, 8), (176, 152, 18, 7), (536, 157, 18, 5), (590, 168, 40, 4), (268, 140, 26, 3.5), (320, 196, 18, 5), (152, 230, 18, 8),
        (402, 256, 38, 6), (562, 270, 40, 5), (591, 280, 18, 5), (704, 275, 18, 8), (192, 271, 18, 8), (204, 326, 32, 9), (692, 368, 30, 12), (128, 378, 18, 15), (392, 346, 18, 8.5),
        (280, 386, 20, 11), (574, 394, 30, 12), (588, 362, 24, 11), (608, 220, 16, 5.5), (128, 456, 30, 18), (690, 458, 28, 17), (238, 500, 46, 15), (258, 462, 16, 13), (384, 466, 18, 13), (582, 490, 42, 15), (412, 494, 46, 14), (410, 426, 22, 12),
        (240, 558, 16, 16), (200, 580, 22, 17), (600, 548, 16, 16), (536, 564, 16, 15.5), (632, 592, 18, 18), (412, 660, 46, 24), (410, 726, 38, 28), (410, 756, 26, 29), (300, 166, 22, 4),
        (200, 692, 38, 23), (620, 690, 38, 24), (616, 647, 16, 21), (218, 639, 16, 20), (624, 742, 20, 27), (216, 738, 20, 26),
    ],
    dikitler=[],
    kum=[],
    sivilar=[
        # güney ırmağı: doğu duvarından batıya, taş köprünün altından geçer
        dict(tur="lav", derin=0.5, kiyi=13, yol=[(782, 326, 6.0, 9), (756, 318, 5.0, 8), (700, 312, 4.0, 7), (640, 308, 3.4, 8), (560, 310, 2.8, 9), (500, 318, 2.5, 7), (412, 306, 2.0, 6.5),
             (350, 296, 1.6, 7), (300, 316, 1.2, 8), (256, 300, 1.0, 9)]),
        dict(tur="lav", derin=0.5, kiyi=10, yol=[(570, 178, 1.6, 11), (586, 180, 1.6, 15), (600, 178, 1.6, 10)]),
        dict(tur="lav", derin=0.5, kiyi=10, yol=[(272, 118, 0.8, 7), (284, 116, 0.8, 11), (298, 118, 0.8, 7)]),
        # Kor Zirvesi'ni saran hendek
        dict(tur="lav", derin=0.5, kiyi=15, yol=[(520, 778, 21, 9), (512, 750, 20, 9), (504, 700, 18.5, 9), (506, 662, 17.2, 8.5), (492, 618, 15.6, 9), (456, 588, 13.5, 9), (400, 578, 12.0, 8),
             (346, 590, 11.0, 9), (316, 622, 10.4, 9), (310, 660, 10.0, 8.5), (314, 706, 9.6, 9), (306, 756, 9.4, 9), (300, 780, 9.2, 10)]),
        dict(tur="lav", derin=0.5, kiyi=10, yol=[(270, 448, 10.5, 8), (286, 456, 10.5, 12), (300, 466, 10.5, 8)]),
        dict(tur="lav", derin=0.5, kiyi=9, yol=[(348, 452, 11.5, 6), (360, 456, 11.5, 9), (372, 454, 11.5, 6)]),
    ],
    gecitler=[(412, 306, 15, None), (400, 578, 17, None), (310, 660, 17, None), (506, 662, 17, None), (690, 312, 14, None)],
    yapilar=kul_yapilar(),
)

HARITALAR = {"kanyon": KANYON, "kul": KUL}
