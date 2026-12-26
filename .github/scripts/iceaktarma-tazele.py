#!/usr/bin/env python3
"""Önbellekten gelen .godot/imported içinde, içe aktarma ayarı değişmiş dosyaların eski çıktısını siler (apk-derle.sh).

Godot temiz bir kopyada yalnız kaynağın md5'ine bakar: bir dokunun .import ayarı (ör. process/size_limit) değişip
resmin kendisi değişmezse önbellekteki eski çıktıyı geçerli sayar ve APK'ya eski doku girer (0.248.0'da 50 MB fazlası).
Her derlemede ayarların özeti .godot/imported/ayar-ozeti.json'a yazılır, sonraki derlemede farklı olanlar silinir ve
Godot onları yeniden içe aktarır. Özet yoksa yalnız dokular silinir: doku çıktısı hep aynı baytlarla yazılır, model (.scn)
her seferinde değişip telefona boşuna ~115 MB indirtir.

Kullanım: python3 iceaktarma-tazele.py [client-godot klasörü]
"""
import hashlib
import json
import os
import re
import sys

proje = sys.argv[1] if len(sys.argv) > 1 else "client-godot"
klasor = os.path.join(proje, ".godot", "imported")
ozet_yolu = os.path.join(klasor, "ayar-ozeti.json")

eski = None
if os.path.exists(ozet_yolu):
    with open(ozet_yolu, encoding="utf-8") as f:
        eski = json.load(f)

yeni, silinen = {}, 0
for kok, dizinler, dosyalar in os.walk(proje):
    dizinler[:] = [d for d in dizinler if d != ".godot"]
    for ad in dosyalar:
        if not ad.endswith(".import"):
            continue
        yol = os.path.join(kok, ad)
        with open(yol, encoding="utf-8") as f:
            metin = f.read()
        aktarici = re.search(r'^importer="([^"]*)"', metin, re.M)
        aktarici = aktarici.group(1) if aktarici else ""
        ayar = metin.partition("[params]")[2].strip()
        # Yaratık modelinin sade kademeleri ayrı dosyada (Canavarlar/lod_ekle.gd); o değişince model de yenilenir.
        lod = os.path.join(kok, "Lod", ad.replace(".glb.import", ".lod"))
        if ad.endswith(".glb.import") and os.path.exists(lod):
            with open(lod, "rb") as f:
                ayar += "\n" + hashlib.sha256(f.read()).hexdigest()
        anahtar = os.path.relpath(yol, proje).replace(os.sep, "/")
        yeni[anahtar] = hashlib.sha256((aktarici + "\n" + ayar).encode()).hexdigest()

        if eski is None:
            degisti = aktarici == "texture"
        else:
            degisti = anahtar in eski and eski[anahtar] != yeni[anahtar]
        if not degisti:
            continue
        for cikti in set(re.findall(r'res://\.godot/imported/([^"/]+)', metin)):
            tam = os.path.join(klasor, cikti)
            if os.path.exists(tam):
                os.remove(tam)
                silinen += 1
        # Kaynağın md5 kaydı: <kaynak adı>-<özet>.md5
        for taban in set(re.findall(r'res://\.godot/imported/([^"/]+-[0-9a-f]{32})\.', metin)):
            md5 = os.path.join(klasor, taban + ".md5")
            if os.path.exists(md5):
                os.remove(md5)

os.makedirs(klasor, exist_ok=True)
with open(ozet_yolu, "w", encoding="utf-8") as f:
    json.dump(yeni, f, indent=0, sort_keys=True)
print(f"İçe aktarma ayarı: {len(yeni)} dosya, ayarı değişen {silinen} eski çıktı silindi"
      + (" (özet yoktu, bütün dokular yenileniyor)" if eski is None else ""))
