"""Resmî sitenin resimlerini oyunun kendi resimlerinden üretir: server/internal/login/web/resim/*.webp

    python3 tools/site/resimler.py [sınıf resimlerinin klasörü]

Sınıf resimleri istemciden gelir (client-godot/Scripts/Dev/SiteResimleriTest.cs, --sinif-resimleri); klasör
verilmezse eldekiler kalır. Öbürleri client-godot/Arayuz içinden küçültülür.
"""
import re
import sys
from collections import deque
from pathlib import Path

from PIL import Image

KOK = Path(__file__).resolve().parents[2]
ARAYUZ = KOK / "client-godot" / "Arayuz"
CIKTI = KOK / "server" / "internal" / "login" / "web" / "resim"
HARITA = {"agora": "1", "orman": "2", "bataklik": "3", "kanyon": "4", "er_meydani": "5", "kul": "6", "kale": "7",
          "savas": "8", "jungle": "9", "arena": "10", "taht_vadisi": "11", "mahzen": "12"}
# Eşya ikonları (e_<kod>): hepsi eşya listesinde küçük durur; zindan sayfasında büyük görünenler (IKON) 128 px.
IKON = ["mezar_krali_" + x for x in ("kilici", "hanceri", "yayi", "asasi", "topuzu", "yuzugu", "kolyesi")] + ["bronz_kutu", "gumus_kutu", "altin_kutu"]


def yaz(im, ad, boy=None, kalite=80):
    if boy and max(im.size) > boy:
        im.thumbnail((boy, boy), Image.LANCZOS)
    im.save(CIKTI / f"{ad}.webp", quality=kalite, method=6)


def yalniz_govde(im):
    """Silahın havadaki kıvılcımları gibi gövdeden kopuk küçük lekeleri siler, boşluğu keser."""
    k = im.resize((im.width // 4, im.height // 4)).getchannel("A").point(lambda a: 255 if a > 24 else 0)
    px, w, h = k.load(), k.width, k.height
    en_iyi, gorulen = [], set()
    for y in range(h):
        for x in range(w):
            if px[x, y] and (x, y) not in gorulen:
                parca, kuyruk = [], deque([(x, y)])
                gorulen.add((x, y))
                while kuyruk:
                    a, b = kuyruk.popleft()
                    parca.append((a, b))
                    for n in ((a + 1, b), (a - 1, b), (a, b + 1), (a, b - 1)):
                        if 0 <= n[0] < w and 0 <= n[1] < h and px[n] and n not in gorulen:
                            gorulen.add(n)
                            kuyruk.append(n)
                if len(parca) > len(en_iyi):
                    en_iyi = parca
    maske = Image.new("L", (w, h))
    mp = maske.load()
    for a, b in en_iyi:
        for i in (-1, 0, 1):
            for j in (-1, 0, 1):
                if 0 <= a + i < w and 0 <= b + j < h:
                    mp[a + i, b + j] = 255
    maske = maske.resize(im.size)
    im.putalpha(Image.composite(im.getchannel("A"), Image.new("L", im.size), maske))
    return im.crop(im.getbbox())


CIKTI.mkdir(parents=True, exist_ok=True)
for ad, no in HARITA.items():
    yaz(Image.open(ARAYUZ / "yukleme" / f"{no}.jpg").convert("RGB"), "harita_" + ad, 1100, 76)
for f in (ARAYUZ / "hikaye").glob("*.jpg"):
    yaz(Image.open(f).convert("RGB"), f.stem, 1600, 80)
paylasim = Image.open(ARAYUZ / "hikaye" / "ejder.jpg").convert("RGB").resize((1200, 675), Image.LANCZOS)
logo = Image.open(ARAYUZ / "logo.png").resize((520, 300), Image.LANCZOS)   # tools/logo/ciz.py
paylasim.paste(logo, (24, 12), logo)
paylasim.save(CIKTI / "paylasim.jpg", quality=82)
for f in (ARAYUZ / "yaratiklar").glob("*.jpg"):
    yaz(Image.open(f).convert("RGB"), "y_" + f.stem, 320, 74)
KODLAR = set(re.findall(r"\bkod: (\w+)", (KOK / "server" / "data" / "esyalar.yaml").read_text(encoding="utf-8-sig")))
for f in (KOK / "client-godot" / "Esya" / "Ikon").glob("*.png"):
    if f.stem in KODLAR:
        yaz(Image.open(f).convert("RGBA"), "e_" + f.stem, 128 if f.stem in IKON else 96, 84 if f.stem in IKON else 78)
if len(sys.argv) > 1:
    for f in Path(sys.argv[1]).glob("*_*.png"):
        if f.stem.split("_")[0] in ("insan", "elf"):
            yaz(yalniz_govde(Image.open(f).convert("RGBA")), "s_" + f.stem, 1000, 82)
print(sum(f.stat().st_size for f in CIKTI.iterdir()) // 1024, "KB")
