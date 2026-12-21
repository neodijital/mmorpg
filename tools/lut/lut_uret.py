#!/usr/bin/env python3
"""Bölge renk tablolarını (LUT) üretir: client-godot/Stil/lut/<ad>.png

Biçim: 32x32x32 renk tablosu, 1024x32 yatay şerit. Mavi kanal dilim (soldan sağa 32 dilim), dilimin içinde
x = kırmızı, y = yeşil (yukarıdan aşağı). Değerler sRGB (ton eşlemeden ve doygunluk/kontrasttan sonra uygulanır).
Scripts/World/Stil.cs (StilOrtam) dosyayı okur, bölge geçişinde iki tabloyu 2 sn'de karıştırır.

Elle düzenlemek: `python tools/lut/lut_uret.py --kimlik kimlik.png` ile boş (değiştirmeyen) tabloyu üret, bir oyun
ekran görüntüsünün köşesine koyup Photoshop/Resolve/GIMP'te renk ayarı yap, aynı ayarı şeride uygula, 1024x32 olarak
Stil/lut/<ad>.png diye kaydet. Bu betik yeniden çalıştırılırsa aşağıdaki AYARLAR'daki tablolar üzerine yazılır.

Ek paket istemez.
"""
import os
import struct
import sys
import zlib

N = 32

# Her tablo: golge/isik = koyu ve açık tonlara eklenen renk (bölünmüş ton), doygunluk (1 aynı), kontrast (1 aynı),
# kaldir = siyahların kalkması (pus), sicak = orta tonlarda sıcaklık (+ kırmızı/sarı, - mavi).
AYARLAR = {
    # Çayırlar: hafif sıcak ışık, serin mavi-mor gölge.
    "cayirlar": dict(golge=(-0.010, 0.000, 0.030), isik=(0.025, 0.012, -0.020), doygunluk=1.04, kontrast=1.03, kaldir=0.0, sicak=0.01),
    # Pastel (Çayırlar ve şehir, 19.12.2026 denemesi): bulutlu gök gibi yumuşak; siyahlar kalkık, kontrast ve doygunluk
    # biraz düşük (doygunluk 1: renkler canlı, 21.12.2026), ışıklar hafif krem, gölgeler soluk lavanta. Renkler soluk ama gri değil.
    "pastel": dict(golge=(0.010, 0.012, 0.035), isik=(0.020, 0.014, 0.000), doygunluk=1.08, kontrast=0.93, kaldir=0.03, sicak=0.008),
    # Orman: yeşil-camgöbeği gölge, altın ışık, maviler bastırılmış.
    "orman": dict(golge=(-0.020, 0.020, 0.030), isik=(0.035, 0.022, -0.035), doygunluk=1.02, kontrast=1.05, kaldir=0.015, sicak=0.015),
    # Bataklık: soluk, yeşil-gri gölge, kalkmış siyahlar (pus), ışık hafif sarımsı.
    "bataklik": dict(golge=(-0.010, 0.025, 0.015), isik=(0.020, 0.020, -0.015), doygunluk=0.92, kontrast=0.97, kaldir=0.035, sicak=0.0),
    # Kızıl Kanyon: sıcak turuncu orta tonlar, mor gölge.
    "kanyon": dict(golge=(0.015, -0.010, 0.035), isik=(0.035, 0.010, -0.030), doygunluk=1.05, kontrast=1.05, kaldir=0.0, sicak=0.025),
    # Kül Dağları: turuncu ışık, koyu kahve-mor gölge, soluk.
    "kul": dict(golge=(0.010, -0.010, 0.020), isik=(0.045, 0.012, -0.030), doygunluk=0.95, kontrast=1.02, kaldir=0.02, sicak=0.02),
}


def smooth(a, b, x):
    t = min(1.0, max(0.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def duzelt(r, g, b, a):
    L = 0.299 * r + 0.587 * g + 0.114 * b
    sw = 1.0 - smooth(0.0, 0.55, L)
    hw = smooth(0.45, 1.0, L)
    mw = 1.0 - abs(L - 0.5) * 2.0
    c = [r, g, b]
    for i in range(3):
        c[i] += a["golge"][i] * sw + a["isik"][i] * hw
    c[0] += a["sicak"] * mw
    c[1] += a["sicak"] * 0.4 * mw
    c[2] -= a["sicak"] * mw
    L2 = 0.299 * c[0] + 0.587 * c[1] + 0.114 * c[2]
    out = []
    for v in c:
        v = L2 + (v - L2) * a["doygunluk"]
        v = 0.5 + (v - 0.5) * a["kontrast"]
        v = a["kaldir"] + v * (1.0 - a["kaldir"])
        out.append(min(1.0, max(0.0, v)))
    return out


def png_yaz(path, w, h, rows):
    raw = b"".join(b"\x00" + bytes(row) for row in rows)

    def chunk(t, d):
        return struct.pack(">I", len(d)) + t + d + struct.pack(">I", zlib.crc32(t + d) & 0xFFFFFFFF)

    with open(path, "wb") as f:
        f.write(b"\x89PNG\r\n\x1a\n")
        f.write(chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0)))
        f.write(chunk(b"IDAT", zlib.compress(raw, 9)))
        f.write(chunk(b"IEND", b""))


def uret(path, ayar):
    rows = []
    for y in range(N):
        row = []
        for bz in range(N):
            for x in range(N):
                r, g, b = x / (N - 1), y / (N - 1), bz / (N - 1)
                c = duzelt(r, g, b, ayar) if ayar else (r, g, b)
                row += [int(round(v * 255)) for v in c]
        rows.append(row)
    png_yaz(path, N * N, N, rows)
    print("yazıldı:", path)


def main():
    if len(sys.argv) == 3 and sys.argv[1] == "--kimlik":
        uret(sys.argv[2], None)
        return
    hedef = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "client-godot", "Stil", "lut")
    os.makedirs(hedef, exist_ok=True)
    for ad, ayar in AYARLAR.items():
        uret(os.path.normpath(os.path.join(hedef, ad + ".png")), ayar)


if __name__ == "__main__":
    main()
