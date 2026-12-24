#!/usr/bin/env python3
"""Skill ve buff sembollerini game-icons.net deposundan istemciye kopyalar (Yavuz isteği 17.12.2026).

Kullanım:
    git clone --depth 1 https://github.com/game-icons/icons /tmp/game-icons
    python3 tools/skill-ikonlari/hazirla.py /tmp/game-icons

server/data/yetenekler.yaml'daki her skill'in `ikon: yazar/ad` alanını ve aşağıdaki EK listesini (buff çubuğu,
SC'ler) okur; SVG'nin siyah arka planını kaldırıp sembolü beyaza boyar ve client-godot/Simgeler/skill/yazar_ad.svg
olarak yazar. Oyunda sembol açık renkte, ikon tipinin renginin üstünde çizilir. Lisans: CC BY 3.0; yazarlar
client-godot/CREDITS.md'ye bu araçla yazılır.
"""
import os
import re
import sys

import yaml

KOK = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
HEDEF = os.path.join(KOK, "client-godot", "Simgeler", "skill")

# Skill olmayan ama çizilen semboller: SC'ler ve buff çubuğu.
EK = {
    "lorc/broadsword": "Atak SC (kırmızı kılıç + yukarı ok)",
    "lorc/checked-shield": "Defans SC (altın kalkan + yukarı ok)",
    "lorc/heart-organ": "Can SC (yeşil kalp + yukarı ok)",
}

# yetenekler.yaml'daki ad -> çizilen ikon. "charging" pil resmi çıktı; istemci de aynı eşlemeyi yapar (SkillArt.Symbol).
YERINE = {"delapouite/charging": "delapouite/charging-bull"}

YAZARLAR = {
    "lorc": ("Lorc", "http://lorcblog.blogspot.com"),
    "delapouite": ("Delapouite", "https://delapouite.com"),
    "zeromancer": ("Zeromancer", "https://game-icons.net/1x1/zeromancer/heart-plus.html"),
    "felbrigg": ("Felbrigg", "https://game-icons.net/1x1/felbrigg/dodge.html"),
}


def main():
    if len(sys.argv) < 2:
        sys.exit(__doc__)
    kaynak = sys.argv[1]
    with open(os.path.join(KOK, "server", "data", "yetenekler.yaml"), encoding="utf-8") as f:
        skills = yaml.safe_load(f)["yetenekler"]
    kullanim = {}
    for s in skills:
        kullanim.setdefault(YERINE.get(s["ikon"], s["ikon"]), []).append(f'{s["ad"]} ({s["sinif"]})')
    for k, v in EK.items():
        kullanim.setdefault(k, []).append(v)
    os.makedirs(HEDEF, exist_ok=True)
    satirlar = []
    for ikon in sorted(kullanim):
        yazar, ad = ikon.split("/")
        with open(os.path.join(kaynak, yazar, ad + ".svg"), encoding="utf-8") as f:
            svg = f.read()
        svg = svg.replace('<path d="M0 0h512v512H0z"/>', "")  # siyah arka plan
        svg = re.sub(r'fill="#[0-9a-fA-F]{3,6}"', 'fill="#fff"', svg)
        with open(os.path.join(HEDEF, f"{yazar}_{ad}.svg"), "w", encoding="utf-8") as f:
            f.write(svg)
        isim, site = YAZARLAR.get(yazar, (yazar, "https://game-icons.net"))
        satirlar.append(f"| Simgeler/skill/{yazar}_{ad}.svg | [{ad}](https://game-icons.net/1x1/{yazar}/{ad}.html) "
                        f"| [{isim}]({site}) | {', '.join(kullanim[ikon])} |")
    credits = os.path.join(KOK, "client-godot", "CREDITS.md")
    with open(credits, encoding="utf-8") as f:
        metin = f.read()
    bas, son = "<!-- skill-ikonlari:bas -->", "<!-- skill-ikonlari:son -->"
    blok = bas + "\n| Dosya | game-icons.net | Yazar | Kullanıldığı yer |\n|---|---|---|---|\n" + "\n".join(satirlar) + "\n" + son
    metin = re.sub(re.escape(bas) + ".*?" + re.escape(son), blok, metin, flags=re.S) if bas in metin else metin + "\n" + blok + "\n"
    with open(credits, "w", encoding="utf-8") as f:
        f.write(metin)
    print(f"{len(kullanim)} sembol yazıldı: {HEDEF}")


if __name__ == "__main__":
    main()
