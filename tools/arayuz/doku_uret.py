"""Arayüz dokularını (pencere çerçevesi, düğme, kutu, ayraç) çizer: client-godot/Arayuz/*.png

Hepsi koddan üretilir, dışarıdan görsel kullanılmaz. 9 parçalı (StyleBoxTexture) dokulardır; kenar payları
client-godot/Scripts/UI/UiKit.cs → UiDoku içindedir, burada boyu değiştirirsen oradaki payı da değiştir.
Kullanım: python3 tools/arayuz/doku_uret.py   (numpy ve Pillow ister, ~3 sn)
"""
import os
import numpy as np
from PIL import Image

CIKTI = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "client-godot", "Arayuz")
SS = 4  # kenar yumuşatma için kaç kat büyük çizilir

ALTIN_ACIK = np.array([1.00, 0.90, 0.62])
ALTIN = np.array([0.80, 0.61, 0.28])
ALTIN_KOYU = np.array([0.36, 0.24, 0.09])


def izgara(w, h):
    y, x = np.mgrid[0:h * SS, 0:w * SS]
    return (x + 0.5) / SS, (y + 0.5) / SS


def kutu(x, y, w, h, pay, r, pah=False):
    """İşaretli uzaklık: kenardan `pay` içerideki yuvarlak (pah=True: kesik) köşeli kutu. İçerisi negatif."""
    hx, hy = w / 2 - pay, h / 2 - pay
    px, py = np.abs(x - w / 2), np.abs(y - h / 2)
    if pah:
        d = np.maximum(px - hx, py - hy)
        return np.maximum(d, (px + py - (hx + hy - r)) / np.sqrt(2))
    qx, qy = px - hx + r, py - hy + r
    return np.minimum(np.maximum(qx, qy), 0) + np.hypot(np.maximum(qx, 0), np.maximum(qy, 0)) - r


def ort(d, k=0.35):
    """Uzaklıktan örtme (0..1)."""
    return np.clip(0.5 - d / k / 2, 0, 1)


class Tuval:
    def __init__(self, w, h):
        self.w, self.h = w, h
        self.x, self.y = izgara(w, h)
        self.c = np.zeros((h * SS, w * SS, 3))
        self.a = np.zeros((h * SS, w * SS))

    def boya(self, m, renk, alfa=1.0):
        m = np.clip(m * alfa, 0, 1)
        renk = np.asarray(renk, float)
        if renk.ndim == 1:
            renk = renk[None, None, :]
        yeni = m + self.a * (1 - m)
        guvenli = np.where(yeni > 1e-6, yeni, 1)[..., None]
        self.c = (renk * m[..., None] + self.c * (self.a * (1 - m))[..., None]) / guvenli
        self.a = yeni

    def kaydet(self, ad):
        a = self.a.reshape(self.h, SS, self.w, SS).mean((1, 3))
        ca = (self.c * self.a[..., None]).reshape(self.h, SS, self.w, SS, 3).mean((1, 3))
        c = ca / np.maximum(a, 1e-6)[..., None]
        im = np.dstack([c, a])
        os.makedirs(CIKTI, exist_ok=True)
        Image.fromarray((np.clip(im, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA").save(os.path.join(CIKTI, ad + ".png"))


def dikey(t, ust, alt):
    k = (t.y / t.h)[..., None]
    return np.asarray(ust) * (1 - k) + np.asarray(alt) * k


def altin(t, d_ic, d_dis):
    """Kabarık altın şerit: üst ve sol kenarı aydınlık, alt ve sağ kenarı koyu."""
    isik = np.clip(((t.w - t.x) / t.w + (t.h - t.y) / t.h) / 2, 0, 1)
    k = np.clip((d_dis) / np.maximum(d_dis - d_ic, 1e-6), 0, 1)
    s = np.clip(isik * 1.15 - 0.1 + 0.25 * np.sin(np.pi * k), 0, 1)[..., None]
    return np.where(s > 0.5, ALTIN + (ALTIN_ACIK - ALTIN) * (s - 0.5) * 2, ALTIN_KOYU + (ALTIN - ALTIN_KOYU) * s * 2)


def elmas(t, cx, cy, r):
    return (np.abs(t.x - cx) + np.abs(t.y - cy) - r) / np.sqrt(2)


def pencere(ad, n=192, golge=10, ust=(0.105, 0.125, 0.185), alt=(0.050, 0.058, 0.092), sus=True):
    t = Tuval(n, n)
    g = golge
    dis = kutu(t.x, t.y, n, n, g, 16, True)
    # Yumuşak gölge
    t.boya(np.clip(1 - np.maximum(dis, 0) / g, 0, 1) ** 2, (0, 0, 0), 0.55)
    t.boya(ort(dis), (0.02, 0.02, 0.035))
    # Altın çerçeve (3 px), koyu oluk, ince iç çizgi
    a0, a1 = kutu(t.x, t.y, n, n, g + 1.5, 15.5, True), kutu(t.x, t.y, n, n, g + 4.5, 14, True)
    t.boya(ort(a0) * (1 - ort(a1)), altin(t, a1, a0))
    zemin = kutu(t.x, t.y, n, n, g + 6, 13.5, True)
    t.boya(ort(zemin), dikey(t, ust, alt))
    # Kenarlara doğru koyulma: derinlik
    t.boya(ort(zemin) * np.clip(1 + zemin / 26, 0, 1) ** 2, (0, 0, 0), 0.35)
    i0, i1 = kutu(t.x, t.y, n, n, g + 9, 12.5, True), kutu(t.x, t.y, n, n, g + 10.2, 12, True)
    t.boya(ort(i0) * (1 - ort(i1)), ALTIN, 0.38)
    if sus:
        # Köşe süsü: köşebent, elmas ve kenara uzanan iki incelen çubuk
        for sx in (0, 1):
            for sy in (0, 1):
                kx = t.x if sx == 0 else n - t.x
                ky = t.y if sy == 0 else n - t.y
                u = Tuval.__new__(Tuval)
                u.x, u.y = kx, ky
                b = g + 9.6
                for bx, by in ((kx, ky), (ky, kx)):
                    ince = np.clip(1 - (bx - b - 14) / 34, 0, 1)
                    d = np.maximum(np.abs(by - b - 0.6) - 1.7 * ince, np.maximum(b + 12 - bx, bx - (b + 48)))
                    t.boya(ort(d), ALTIN_ACIK * 0.92)
                    t.boya(ort(np.hypot(bx - b - 51, by - b - 0.6) - 1.7), ALTIN_ACIK)
                m = g + 13.5
                t.boya(ort(elmas(u, m, m, 10.5)), (0.02, 0.02, 0.035))
                t.boya(ort(elmas(u, m, m, 8.5)), altin(t, elmas(u, m, m, 6), elmas(u, m, m, 9)))
                t.boya(ort(elmas(u, m, m, 4.8)), (0.55, 0.10, 0.08))
                t.boya(ort(elmas(u, m - 0.9, m - 0.9, 1.9)), (1.0, 0.62, 0.5))
    t.kaydet(ad)


def dugme():
    n = 72
    # Gri kabartma: rengi oyunda verilir (modulate). Beyaz = verilen renk.
    for ad, basili in (("dugme", False), ("dugme_basili", True)):
        t = Tuval(n, n)
        d = kutu(t.x, t.y, n, n, 3, 9)
        t.boya(np.clip(1 - np.maximum(kutu(t.x, t.y - 1.5, n, n, 3, 9), 0) / 3, 0, 1) ** 2, (0, 0, 0), 0.5)
        ust, alt = (0.62, 1.0) if basili else (1.0, 0.60)
        t.boya(ort(d), dikey(t, (ust,) * 3, (alt,) * 3))
        if not basili:
            # Üst kenarda parlak çizgi, üst yarıda hafif cam
            ic = kutu(t.x, t.y, n, n, 5.5, 7)
            t.boya(ort(ic) * np.clip(1 - (t.y - 5.5) / 26, 0, 1), (1, 1, 1), 0.10)
        t.kaydet(ad)
    # Altın kenar (düğmenin üstüne ayrı kat; rengi değişmez)
    t = Tuval(n, n)
    a0, a1 = kutu(t.x, t.y, n, n, 3, 9), kutu(t.x, t.y, n, n, 5, 7.2)
    t.boya(ort(a0) * (1 - ort(a1)), altin(t, a1, a0))
    k0, k1 = a1, kutu(t.x, t.y, n, n, 6.2, 6.4)
    t.boya(ort(k0) * (1 - ort(k1)), (0, 0, 0), 0.45)
    t.kaydet("dugme_kenar")


def hud():
    # Oyun üstündeki küçük paneller: yarı saydam, ince altın kenar, küçük köşe elmasları.
    n = 80
    t = Tuval(n, n)
    d = kutu(t.x, t.y, n, n, 3, 10, True)
    t.boya(np.clip(1 - np.maximum(d, 0) / 3, 0, 1) ** 2, (0, 0, 0), 0.35)
    t.boya(ort(d), dikey(t, (0.085, 0.105, 0.17), (0.035, 0.042, 0.075)))
    t.kaydet("hud_zemin")
    t = Tuval(n, n)
    a0, a1 = kutu(t.x, t.y, n, n, 3, 10, True), kutu(t.x, t.y, n, n, 4.8, 9.2, True)
    t.boya(ort(a0) * (1 - ort(a1)), altin(t, a1, a0), 0.85)
    t.kaydet("hud_kenar")


def ayrac():
    # Başlık altı çizgi: ortası elmas, iki yana sönen altın. Yatayda uzar (kenar payı yok, ortası ayrı).
    w, h = 256, 16
    t = Tuval(w, h)
    sol = np.clip(t.x / 10, 0, 1) * np.clip((w - t.x) / 200, 0, 1)
    t.boya(ort(np.abs(t.y - 8) - 1.0) * sol, ALTIN, 0.9)
    t.boya(ort(np.abs(t.y - 8) - 0.35) * sol, ALTIN_ACIK, 0.8)
    t.kaydet("ayrac")
    t = Tuval(16, 16)
    t.boya(ort(elmas(t, 8, 8, 7)), altin(t, elmas(t, 8, 8, 4), elmas(t, 8, 8, 7)))
    t.boya(ort(elmas(t, 8, 8, 3.6)), (0.55, 0.10, 0.08))
    t.kaydet("elmas")


def yuva():
    # Boş eşya yuvası: içe çökük koyu kare.
    n = 48
    t = Tuval(n, n)
    d = kutu(t.x, t.y, n, n, 1, 5)
    t.boya(ort(d), (0.34, 0.30, 0.22))
    ic = kutu(t.x, t.y, n, n, 2.6, 4)
    t.boya(ort(ic), dikey(t, (0.030, 0.034, 0.052), (0.085, 0.095, 0.135)))
    t.boya(ort(ic) * np.clip(1 + ic / 7, 0, 1) ** 2, (0, 0, 0), 0.55)
    t.kaydet("yuva")


def daire():
    # Yuvarlak düğmeler: düz daire, içinin ışığı, camın parlaması (üçü de beyaz, rengi oyunda verilir) ve altın halkalar.
    n = 256
    r = n / 2 - 2
    t = Tuval(n, n)
    ux, uy = (t.x - n / 2) / r, (t.y - n / 2) / r
    u = np.hypot(ux, uy)
    disk = ort((u - 1) * r)
    t.boya(disk, (1, 1, 1))
    t.kaydet("daire")
    t = Tuval(n, n)
    isik = np.clip(1 - np.hypot(ux + 0.14, uy + 0.26) / 1.12, 0, 1)
    t.boya(disk * isik ** 0.9 * np.clip((1 - u) * 14, 0, 1), (1, 1, 1))
    t.kaydet("daire_isik")
    t = Tuval(n, n)
    ust = np.hypot(ux / 0.74, (uy + 0.50) / 0.42)          # üstteki geniş yansıma, aşağı doğru söner
    t.boya(np.clip((1 - ust) * 9, 0, 1) * np.clip(-uy * 1.05 - 0.02, 0, 1) ** 1.3 * np.clip((0.95 - u) * 20, 0, 1), (1, 1, 1), 0.62)
    alt = np.clip(1 - np.abs(u - 0.90) / 0.075, 0, 1) * np.clip((uy - 0.35) / 0.6, 0, 1) ** 1.5   # alt kenardaki ışık
    t.boya(alt, (1, 1, 1), 0.38)
    t.kaydet("daire_cam")
    # Halkalar: iç ve dış kenarı koyu, ortası kabarık, ışık sol üstten.
    for ad, ic in (("halka", 0.895), ("halka_kalin", 0.825)):
        t = Tuval(n, n)
        t.boya(ort((u - 1) * r) * (1 - ort((u - ic) * r)), (0.13, 0.08, 0.03))
        a, b = ic + 0.014, 1 - 0.016
        k = np.clip((u - a) / (b - a), 0, 1)
        yon = (-ux * 0.45 - uy * 0.9) / np.maximum(u, 1e-6)
        s = np.clip(0.44 + 0.40 * yon * np.cos(np.pi * (1 - k)) + 0.26 * np.sin(np.pi * k) + 0.10 * yon, 0, 1)[..., None]
        renk = np.where(s > 0.5, ALTIN + (ALTIN_ACIK - ALTIN) * (s - 0.5) * 2, ALTIN_KOYU + (ALTIN - ALTIN_KOYU) * s * 2)
        t.boya(ort((u - b) * r) * (1 - ort((u - a) * r)), renk)
        t.kaydet(ad)


if __name__ == "__main__":
    daire()
    pencere("pencere")
    pencere("kart", n=96, golge=5, ust=(0.150, 0.175, 0.245), alt=(0.085, 0.100, 0.150), sus=False)
    dugme()
    hud()
    ayrac()
    yuva()
    print("yazıldı:", os.path.normpath(CIKTI), sorted(os.listdir(CIKTI)))
