#!/usr/bin/env python3
"""İki görsel ölçümü (önce / sonra) yan yana gösteren HTML sayfası yazar.

Ölçüm: client-godot'u `--oto-test --gorsel-olcum --cikti=KLASÖR` ile çalıştır (tools/gorsel-olcum/OKU.md).
Her klasörde olcum.csv ve <kademe>_<bolge>_<nokta>.png olur.

Kullanım:
    python karsilastir.py ONCE_KLASORU SONRA_KLASORU [-o fark.html] [--ad1 Önce] [--ad2 Sonra]

Ek paket istemez (yalnız Python'un kendi kütüphanesi). Görüntüler sayfaya kopyalanmaz, göreli yolla bağlanır:
sayfayı ölçüm klasörleriyle birlikte taşı.
"""

import argparse
import csv
import html
import os
import sys

# (sütun, başlık, büyüğü mü iyi)
OLCULER = [
    ("ort_fps", "Ort. FPS", True),
    ("en_dusuk_fps", "En düşük FPS", True),
    ("yuzde1_dusuk_fps", "%1 düşük FPS", True),
    ("ort_kare_ms", "Ort. kare (ms)", False),
    ("en_uzun_kare_ms", "En uzun kare (ms)", False),
    ("cizim_cagrisi", "Çizim çağrısı", False),
    ("ucgen", "Üçgen", False),
    ("nesne", "Nesne", False),
]
KADEME_SIRA = {"pil": 0, "dengeli": 1, "yuksek": 2}
KADEME_AD = {"pil": "Pil Tasarrufu", "dengeli": "Dengeli", "yuksek": "Yüksek"}


def oku(klasor):
    yol = os.path.join(klasor, "olcum.csv")
    if not os.path.isfile(yol):
        sys.exit(f"olcum.csv yok: {yol}")
    with open(yol, encoding="utf-8", newline="") as f:
        return {(r["kademe"], r["bolge"], r["nokta"]): r for r in csv.DictReader(f)}


def sayi(r, k):
    try:
        return float(r[k]) if r and r.get(k) not in (None, "") else None
    except ValueError:
        return None


def bicim(v):
    if v is None:
        return "–"
    return f"{v:,.0f}".replace(",", ".") if abs(v) >= 1000 else f"{v:.1f}"


def fark(a, b, buyuk_iyi):
    """(yazı, css sınıfı). %2'den küçük fark nötr sayılır."""
    if a is None or b is None:
        return "", ""
    if a == 0:
        return ("0" if b == 0 else "yeni"), ""
    yuzde = (b - a) / abs(a) * 100
    sinif = ""
    if abs(yuzde) >= 2:
        iyi = (yuzde > 0) == buyuk_iyi
        sinif = "iyi" if iyi else "kotu"
    return f"{yuzde:+.1f}%", sinif


def img(klasor, r, cikti_klasoru, ad):
    if not r or not r.get("goruntu"):
        return '<div class="bos">görüntü yok</div>'
    yol = os.path.join(klasor, r["goruntu"])
    if not os.path.isfile(yol):
        return '<div class="bos">görüntü yok</div>'
    rel = os.path.relpath(yol, cikti_klasoru).replace(os.sep, "/")
    href = html.escape(rel, quote=True)
    return f'<figure><a href="{href}"><img src="{href}" loading="lazy" alt="{html.escape(ad)}"></a><figcaption>{html.escape(ad)}</figcaption></figure>'


def olcu_tablosu(r1, r2, ad1, ad2):
    satirlar = []
    for k, baslik, buyuk_iyi in OLCULER:
        a, b = sayi(r1, k), sayi(r2, k)
        yazi, sinif = fark(a, b, buyuk_iyi)
        satirlar.append(
            f"<tr><th>{baslik}</th><td>{bicim(a)}</td><td>{bicim(b)}</td><td class=\"{sinif}\">{yazi}</td></tr>"
        )
    return (
        f'<table class="olcu"><thead><tr><th></th><th>{html.escape(ad1)}</th><th>{html.escape(ad2)}</th><th>Fark</th></tr></thead>'
        + "".join(satirlar)
        + "</table>"
    )


def ozet(v1, v2, anahtarlar, ad1, ad2):
    """Her kademe için iki ölçümde de olan noktaların ortalaması."""
    kademeler = sorted({k[0] for k in anahtarlar}, key=lambda k: KADEME_SIRA.get(k, 9))
    bas = "".join(f"<th>{b}</th>" for _, b, _ in OLCULER)
    govde = []
    for kd in kademeler:
        ortak = [k for k in anahtarlar if k[0] == kd and k in v1 and k in v2]
        if not ortak:
            continue
        hucre1, hucre2, hucre3 = [], [], []
        for k, _, buyuk_iyi in OLCULER:
            a = [sayi(v1[x], k) for x in ortak]
            b = [sayi(v2[x], k) for x in ortak]
            a = [x for x in a if x is not None]
            b = [x for x in b if x is not None]
            ma = sum(a) / len(a) if a else None
            mb = sum(b) / len(b) if b else None
            yazi, sinif = fark(ma, mb, buyuk_iyi)
            hucre1.append(f"<td>{bicim(ma)}</td>")
            hucre2.append(f"<td>{bicim(mb)}</td>")
            hucre3.append(f'<td class="{sinif}">{yazi}</td>')
        ad = html.escape(KADEME_AD.get(kd, kd))
        govde.append(f'<tr><th rowspan="3">{ad}<br><small>{len(ortak)} nokta</small></th><th>{html.escape(ad1)}</th>{"".join(hucre1)}</tr>')
        govde.append(f'<tr><th>{html.escape(ad2)}</th>{"".join(hucre2)}</tr>')
        govde.append(f'<tr class="fark"><th>Fark</th>{"".join(hucre3)}</tr>')
    if not govde:
        return "<p>İki ölçümde ortak nokta yok.</p>"
    return f'<table class="ozet"><thead><tr><th>Kademe</th><th></th>{bas}</tr></thead>{"".join(govde)}</table>'


CSS = """
body{font-family:system-ui,-apple-system,Segoe UI,sans-serif;margin:0;padding:24px;background:#15171c;color:#e6e6e6}
h1{margin:0 0 4px}h2{margin:32px 0 8px;border-bottom:1px solid #333;padding-bottom:4px}
p.alt{color:#9a9a9a;margin:0 0 16px}
table{border-collapse:collapse;font-variant-numeric:tabular-nums}
th,td{padding:4px 10px;text-align:right;border-bottom:1px solid #2a2d35}
th{color:#bbb;font-weight:600}thead th{position:sticky;top:0;background:#15171c}
table.ozet th[rowspan]{text-align:left;vertical-align:top}
tr.fark td,tr.fark th{border-bottom:2px solid #444}
.iyi{color:#5fd07a}.kotu{color:#f06a5a}
section.nokta{margin:18px 0 28px}
section.nokta h3{margin:0 0 8px;font-size:16px}
.ikili{display:grid;grid-template-columns:1fr 1fr;gap:10px}
figure{margin:0}figure img{width:100%;display:block;border:1px solid #333}
figcaption{font-size:12px;color:#9a9a9a;margin-top:2px}
.bos{aspect-ratio:16/9;display:flex;align-items:center;justify-content:center;border:1px dashed #444;color:#777}
table.olcu{margin-top:8px}
nav a{color:#8ab4f8;margin-right:12px}
"""


def main():
    ap = argparse.ArgumentParser(description="İki görsel ölçümü yan yana gösteren HTML sayfası yazar.")
    ap.add_argument("once", help="ilk ölçümün klasörü (olcum.csv ve görüntüler)")
    ap.add_argument("sonra", help="ikinci ölçümün klasörü")
    ap.add_argument("-o", "--cikti", default="karsilastirma.html", help="yazılacak HTML (varsayılan karsilastirma.html)")
    ap.add_argument("--ad1", default="Önce")
    ap.add_argument("--ad2", default="Sonra")
    a = ap.parse_args()

    v1, v2 = oku(a.once), oku(a.sonra)
    cikti = os.path.abspath(a.cikti)
    cikti_klasoru = os.path.dirname(cikti)
    anahtarlar = list(dict.fromkeys(list(v1) + list(v2)))
    anahtarlar.sort(key=lambda k: KADEME_SIRA.get(k[0], 9))

    parca = [
        "<!DOCTYPE html><html lang=\"tr\"><head><meta charset=\"utf-8\">",
        "<meta name=\"viewport\" content=\"width=device-width,initial-scale=1\">",
        f"<title>Görsel ölçüm: {html.escape(a.ad1)} / {html.escape(a.ad2)}</title><style>{CSS}</style></head><body>",
        f"<h1>Görsel ölçüm: {html.escape(a.ad1)} / {html.escape(a.ad2)}</h1>",
        f'<p class="alt">{html.escape(a.ad1)}: {html.escape(os.path.abspath(a.once))}<br>'
        f'{html.escape(a.ad2)}: {html.escape(os.path.abspath(a.sonra))}<br>'
        "Fark: yeşil iyileşme, kırmızı kötüleşme (±%2 altı nötr). FPS'te büyük, kare süresi ve sayılarda küçük iyidir.</p>",
    ]
    kademeler = sorted({k[0] for k in anahtarlar}, key=lambda k: KADEME_SIRA.get(k, 9))
    parca.append("<nav>" + "".join(f'<a href="#{html.escape(k)}">{html.escape(KADEME_AD.get(k, k))}</a>' for k in kademeler) + "</nav>")
    parca.append("<h2>Özet (kademe ortalaması)</h2>")
    parca.append(ozet(v1, v2, anahtarlar, a.ad1, a.ad2))

    for kd in kademeler:
        parca.append(f'<h2 id="{html.escape(kd)}">{html.escape(KADEME_AD.get(kd, kd))}</h2>')
        for k in [x for x in anahtarlar if x[0] == kd]:
            r1, r2 = v1.get(k), v2.get(k)
            baslik = f"{k[1]} / {k[2]}"
            konum = r1 or r2
            if konum:
                baslik += f"  ({konum.get('harita_x')}, {konum.get('harita_z')})"
                if (r1 and r1.get("kaydirildi") == "1") or (r2 and r2.get("kaydirildi") == "1"):
                    baslik += " · nokta kaydırıldı"
            parca.append(f'<section class="nokta"><h3>{html.escape(baslik)}</h3><div class="ikili">')
            parca.append(img(a.once, r1, cikti_klasoru, a.ad1))
            parca.append(img(a.sonra, r2, cikti_klasoru, a.ad2))
            parca.append("</div>")
            parca.append(olcu_tablosu(r1, r2, a.ad1, a.ad2))
            parca.append("</section>")

    parca.append("</body></html>")
    with open(cikti, "w", encoding="utf-8") as f:
        f.write("\n".join(parca))
    print(f"yazıldı: {cikti} ({len(anahtarlar)} nokta)")


if __name__ == "__main__":
    main()
