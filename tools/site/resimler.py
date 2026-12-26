"""Resmî sitenin resimlerini oyunun kendi resimlerinden üretir: server/internal/login/web/resim/*.webp

    python3 tools/site/resimler.py [sınıf resimlerinin klasörü]

Sınıf resimlerini karakter_ciz.py çizer (karakterler istemciden: client-godot/Scripts/Dev/SiteModelleriTest.cs,
--sinif-modelleri); klasör verilirse yalnız onlar yenilenir. Öbürleri client-godot/Arayuz içinden
küçültülür.
"""
import re
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter

KOK = Path(__file__).resolve().parents[2]
ARAYUZ = KOK / "client-godot" / "Arayuz"
CIKTI = KOK / "server" / "internal" / "login" / "web" / "resim"
HARITA = {"agora": "1", "orman": "2", "bataklik": "3", "kanyon": "4", "er_meydani": "5", "kul": "6", "kale": "7",
          "savas": "8", "jungle": "9", "arena": "10", "taht_vadisi": "11", "mahzen": "12"}
# Sınıf resimlerinin ortak tuvali (karakter_ciz.py --boy=1500 ölçeğinde) ve yer çizgisinin alttan yüksekliği.
SINIF_EN, SINIF_BOY, SINIF_YER = 1200, 1600, 100
# Eşya ikonları (e_<kod>): hepsi eşya listesinde küçük durur; zindan sayfasında büyük görünenler (IKON) 128 px.
IKON = ["mezar_krali_" + x for x in ("kilici", "hanceri", "yayi", "asasi", "topuzu", "yuzugu", "kolyesi")] + ["bronz_kutu", "gumus_kutu", "altin_kutu"]


def yaz(im, ad, boy=None, kalite=80):
    if boy and max(im.size) > boy:
        im.thumbnail((boy, boy), Image.LANCZOS)
    im.save(CIKTI / f"{ad}.webp", quality=kalite, method=6)


def sinif_resmi(yol):
    """karakter_ciz.py çıktısını siteye hazırlar: sekiz karakter aynı ölçekte, aynı yer çizgisinde, ayakları ortada. Gölgenin
    kenarı söner, kor yerlerin çevresine hafif parıltı eklenir."""
    im = np.asarray(Image.open(yol).convert("RGBA"), np.float32) / 255
    govde = np.asarray(Image.open(yol.with_name(yol.stem + "_maske.png")).getchannel("A"), np.float32) / 255
    h, w = govde.shape
    renk, a = im[..., :3] * im[..., 3:], im[..., 3]
    bacak = govde[int(h * 0.72):] > 0.5
    orta = int(np.median(np.nonzero(bacak)[1]))
    kolon = np.flatnonzero((govde > 0.5).any(0))   # kılıcı ya da yayı kenardan taşan karakter taşan kadar kayar
    kay = max(kolon[-1] + 12 - SINIF_EN // 2, min(orta, kolon[0] - 12 + SINIF_EN // 2))
    golge = np.clip(1 - (1 - a) / np.maximum(1 - govde, 1e-3), 0, 1) * (govde < 0.995)
    yer = h - SINIF_YER
    y, x = np.mgrid[:h, :w]
    uzak = np.hypot((x - orta) / (SINIF_EN * 0.46), (y - yer) / 130)
    golge *= np.clip((1 - uzak) / 0.7, 0, 1) ** 0.8
    golge *= np.clip(np.minimum(np.minimum(x, w - 1 - x), h - 1 - y) / 90, 0, 1)   # çizim karesinin kenarı belli olmasın
    a = 1 - (1 - govde) * (1 - golge)
    # Kor: doygun ve parlak turuncu yer, geniş ve dar bulanıklıkla çevresine taşar (ekran karışımı saydamlıkla yaklaşık).
    ust, alt = renk.max(2), renk.min(2)
    kor = renk * (np.clip((ust - 0.75) / 0.25, 0, 1) * np.clip(((ust - alt) / np.maximum(ust, 1e-3) - 0.55) / 0.3, 0, 1))[..., None]
    tuval = np.zeros((SINIF_BOY, SINIF_EN, 4), np.float32)
    sol, tepe = SINIF_EN // 2 - kay, SINIF_BOY - h
    d = (slice(max(tepe, 0), SINIF_BOY), slice(max(sol, 0), min(sol + w, SINIF_EN)))
    k = (slice(max(-tepe, 0), h), slice(max(-sol, 0), min(SINIF_EN - sol, w)))
    kor_t = np.zeros((SINIF_BOY, SINIF_EN, 3), np.float32)
    kor_t[d], tuval[d] = kor[k], np.dstack([renk, a])[k]
    if np.ptp(kolon) > SINIF_EN - 24 or tepe < 0:
        print("UYARI: tuvale sığmadı", yol.stem, w, h)
    if kay != orta:
        print(yol.stem, orta - kay, "piksel kaydı")
    kucuk = Image.fromarray((kor_t * 255).astype(np.uint8)).resize((SINIF_EN // 4, SINIF_BOY // 4), Image.BOX)
    isik = sum(np.asarray(kucuk.filter(ImageFilter.GaussianBlur(r)).resize((SINIF_EN, SINIF_BOY), Image.BICUBIC), np.float32) / 255 * g
               for r, g in ((4, 0.35), (16, 0.45)))
    tuval[..., :3] = tuval[..., :3] + isik * (1 - tuval[..., :3])
    tuval[..., 3] = np.maximum(tuval[..., 3], np.minimum(1 - (1 - tuval[..., 3]) * (1 - isik.max(2)), 1))
    tuval[..., :3] /= np.maximum(tuval[..., 3:], 1e-3)
    return Image.fromarray((np.clip(tuval, 0, 1) * 255 + 0.5).astype(np.uint8), "RGBA")


CIKTI.mkdir(parents=True, exist_ok=True)
if len(sys.argv) > 1:
    for f in Path(sys.argv[1]).glob("*_*.png"):
        if f.stem.split("_")[0] in ("insan", "elf") and not f.stem.endswith("_maske"):
            yaz(sinif_resmi(f), "s_" + f.stem, None, 88)
    sys.exit()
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
print(sum(f.stat().st_size for f in CIKTI.iterdir()) // 1024, "KB")
