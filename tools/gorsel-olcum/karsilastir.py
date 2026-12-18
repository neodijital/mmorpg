# Görsel ölçüm düzeneğinin (client-godot: --oto-test --gorsel-olcum, Scripts/GorselOlcum.cs) iki çalıştırmasını
# yan yana koyar: her kademe/bölge/nokta için önceki ve sonraki ekran görüntüsü ve sayıların farkı, tek bir HTML sayfada.
# Yalnız Python'un kendisiyle çalışır (ek paket gerekmez).
#
#   python tools/gorsel-olcum/karsilastir.py <once_klasoru> <sonra_klasoru> [-o karsilastirma.html] [--kademe dengeli]
#
# Sayfa varsayılan olarak <sonra_klasoru>/karsilastirma.html'e yazılır; tarayıcıda açılır. Görüntüler kopyalanmaz,
# sayfa iki klasördeki dosyalara bağlanır (klasörleri taşıma).
import argparse
import csv
import html
import os
import sys

SAYILAR = [
    # (sütun, başlık, büyüyünce iyi mi)
    ("ort_fps", "Ort. FPS", True),
    ("yuzde1_dusuk_fps", "%1 düşük FPS", True),
    ("en_dusuk_fps", "En düşük FPS", True),
    ("ort_kare_ms", "Kare ms", False),
    ("cizim_cagrisi", "Çizim çağrısı", False),
    ("ucgen", "Üçgen", False),
    ("nesne", "Nesne", False),
]


def oku(klasor):
    yol = os.path.join(klasor, "olcum.csv")
    if not os.path.exists(yol):
        sys.exit(f"{yol} yok: önce --gorsel-olcum ile ölç")
    with open(yol, encoding="utf-8", newline="") as f:
        return {(r["kademe"], r["bolge"], r["nokta"]): r for r in csv.DictReader(f)}


def sayi(r, k):
    try:
        return float(r[k])
    except (KeyError, TypeError, ValueError):
        return None


def fark(a, b, iyi_buyuk):
    if a is None or b is None:
        return ""
    d = b - a
    yuzde = (d / a * 100) if a else 0
    if abs(yuzde) < 2:
        renk = "#888"
    elif (d > 0) == iyi_buyuk:
        renk = "#2a8a3a"
    else:
        renk = "#c0392b"
    isaret = "+" if d > 0 else ""
    return f'<span style="color:{renk}">{isaret}{d:,.1f} ({isaret}{yuzde:.0f}%)</span>'


def main():
    p = argparse.ArgumentParser(description="İki görsel ölçümü yan yana koyar.")
    p.add_argument("once")
    p.add_argument("sonra")
    p.add_argument("-o", "--cikti")
    p.add_argument("--kademe", help="yalnız bu kademe (pil, dengeli, yuksek)")
    a = p.parse_args()
    once, sonra = oku(a.once), oku(a.sonra)
    cikti = a.cikti or os.path.join(a.sonra, "karsilastirma.html")
    cikti_klasor = os.path.dirname(os.path.abspath(cikti))

    def goruntu(klasor, r):
        if not r or not r.get("goruntu"):
            return "<div class=bos>yok</div>"
        yol = os.path.relpath(os.path.join(os.path.abspath(klasor), r["goruntu"]), cikti_klasor).replace(os.sep, "/")
        return f'<a href="{html.escape(yol)}"><img src="{html.escape(yol)}" loading="lazy"></a>'

    anahtarlar = list(once.keys()) + [k for k in sonra.keys() if k not in once]
    if a.kademe:
        anahtarlar = [k for k in anahtarlar if k[0] == a.kademe]
    satirlar = []
    for k in anahtarlar:
        r0, r1 = once.get(k), sonra.get(k)
        tablo = "".join(
            f"<tr><td>{bas}</td><td>{html.escape(r0.get(s, '')) if r0 else ''}</td>"
            f"<td>{html.escape(r1.get(s, '')) if r1 else ''}</td>"
            f"<td>{fark(sayi(r0, s) if r0 else None, sayi(r1, s) if r1 else None, iyi)}</td></tr>"
            for s, bas, iyi in SAYILAR
        )
        satirlar.append(
            f"<section><h2>{html.escape(' / '.join(k))}</h2><div class=ikili>"
            f"<figure>{goruntu(a.once, r0)}<figcaption>Önce</figcaption></figure>"
            f"<figure>{goruntu(a.sonra, r1)}<figcaption>Sonra</figcaption></figure></div>"
            f"<table><tr><th></th><th>Önce</th><th>Sonra</th><th>Fark</th></tr>{tablo}</table></section>"
        )
    baslik = f"Görsel ölçüm: {html.escape(os.path.basename(os.path.abspath(a.once)))} → {html.escape(os.path.basename(os.path.abspath(a.sonra)))}"
    sayfa = f"""<!DOCTYPE html><html lang="tr"><head><meta charset="utf-8"><title>{baslik}</title>
<style>
body{{font-family:system-ui,sans-serif;margin:24px;background:#f6f6f4;color:#222}}
section{{background:#fff;border:1px solid #ddd;border-radius:8px;padding:12px 16px;margin:0 0 20px}}
h2{{font-size:16px;margin:0 0 8px}} .ikili{{display:flex;gap:8px}} figure{{margin:0;flex:1}}
img{{width:100%;border-radius:4px;display:block}} figcaption{{font-size:12px;color:#666;margin-top:2px}}
.bos{{height:120px;display:flex;align-items:center;justify-content:center;background:#eee;color:#888}}
table{{border-collapse:collapse;margin-top:8px;font-size:13px}} td,th{{padding:2px 12px;text-align:right}}
td:first-child,th:first-child{{text-align:left}}
</style></head><body><h1>{baslik}</h1>
<p>Yeşil iyileşme, kırmızı kötüleşme (FPS'te artış, kare süresinde ve çizim yükünde azalış iyidir); ±%2'nin altı gri.</p>
{''.join(satirlar)}</body></html>"""
    with open(cikti, "w", encoding="utf-8") as f:
        f.write(sayfa)
    print(f"{len(satirlar)} nokta → {cikti}")


if __name__ == "__main__":
    main()
