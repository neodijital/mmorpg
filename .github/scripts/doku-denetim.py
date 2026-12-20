#!/usr/bin/env python3
"""3B model klasörlerindeki dokuların içe aktarma ayarlarını denetler (derleme.yml her PR'da çalıştırır).

3B'de kullanılan her doku:
  - mipmap üretmeli (mipmaps/generate=true): yoksa uzaktaki yüzeyler karıncalanır ve önbellek boşa gider,
  - VRAM Compressed olmalı (compress/mode=2): kayıpsız (0) doku telefonda belleği ve APK'yı şişirir,
  - adı _nor / _normal ile bitiyorsa normal haritası olarak işaretlenmeli (compress/normal_map=1).

2B dokular (Simgeler, Esya/Ikon, arayüz) bu klasörlerde değildir, denetlenmez.
İstisnalar ISTISNA'da, nedeniyle birlikte. Kullanım: python3 doku-denetim.py [client-godot klasörü]
"""
import os
import re
import sys

# 3B model ve dokularının durduğu klasörler (client-godot/ altında).
KLASORLER = ["Animasyonlar", "Binekler", "Canavarlar", "Doga", "Gecit", "Giyim",
             "Harita", "Kale", "Karakterler", "NPC", "Silahlar"]

ISTISNA = {
    # Kenney renk paleti: her piksel ayrı bir renk, mipmap ve sıkıştırma renkleri karıştırır.
    "Kale/Textures/colormap.png": "renk paleti",
    # Mini/büyük harita görüntüsü (Terrain.Relief), arayüzde 2B çizilir.
    "Harita/vadi_harita.jpg": "2B harita görüntüsü",
    "Harita/savas_harita.jpg": "2B harita görüntüsü",
}

NORMAL_ADI = re.compile(r"_nor(mal)?\.[^.]+$", re.IGNORECASE)


def ayar(metin, anahtar):
    m = re.search(r"(?m)^" + re.escape(anahtar) + r"=(.*)$", metin)
    return m.group(1).strip() if m else None


def denetle(kok):
    hatalar = []
    sayi = 0
    for klasor in KLASORLER:
        for dizin, _, dosyalar in os.walk(os.path.join(kok, klasor)):
            for ad in sorted(dosyalar):
                if not ad.endswith(".import"):
                    continue
                yol = os.path.join(dizin, ad)
                kaynak = os.path.relpath(yol, kok)[: -len(".import")].replace(os.sep, "/")
                with open(yol, encoding="utf-8") as f:
                    metin = f.read()
                if ayar(metin, "importer") != '"texture"' or kaynak in ISTISNA:
                    continue
                sayi += 1
                sorun = []
                if ayar(metin, "mipmaps/generate") != "true":
                    sorun.append("mipmap kapalı (mipmaps/generate=true olmalı)")
                if ayar(metin, "compress/mode") != "2":
                    sorun.append(f"sıkıştırılmamış (compress/mode={ayar(metin, 'compress/mode')}, 2 = VRAM Compressed olmalı)")
                if NORMAL_ADI.search(kaynak) and ayar(metin, "compress/normal_map") != "1":
                    sorun.append("normal haritası işaretli değil (compress/normal_map=1 olmalı)")
                if sorun:
                    hatalar.append((kaynak, sorun))
    return sayi, hatalar


def main():
    kok = sys.argv[1] if len(sys.argv) > 1 else os.path.join(os.path.dirname(__file__), "..", "..", "client-godot")
    kok = os.path.abspath(kok)
    for yol in ISTISNA:
        if not os.path.exists(os.path.join(kok, yol)):
            print(f"::warning::İstisna listesindeki {yol} artık yok; .github/scripts/doku-denetim.py'den çıkar.")
    sayi, hatalar = denetle(kok)
    if sayi == 0:
        print(f"::error::{kok} altında hiç 3B doku bulunamadı; klasör yolu yanlış olabilir.")
        return 1
    for kaynak, sorun in hatalar:
        print(f"::error file=client-godot/{kaynak}.import::{kaynak}: " + "; ".join(sorun))
    if hatalar:
        print(f"{len(hatalar)} / {sayi} 3B dokuda içe aktarma ayarı yanlış. Godot'da dokuyu seç → İçe Aktar "
              "sekmesi → Compress Mode: VRAM Compressed, Mipmaps Generate açık → Reimport; ya da .import "
              "dosyasında compress/mode=2 ve mipmaps/generate=true yapıp `godot --headless --import` çalıştır.")
        return 1
    print(f"{sayi} 3B doku denetlendi: hepsi mipmapli ve VRAM sıkıştırmalı ({len(ISTISNA)} istisna).")
    return 0


if __name__ == "__main__":
    sys.exit(main())
