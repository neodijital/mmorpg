"""Silah durum raporu: server/data/esyalar.yaml'daki her silahın 3B modeli ve ikonu ne durumda.

Kullanım (depo kökünden, sunucu gerekmez, yalnız PyYAML):
  python3 tools/silah-durum/rapor.py            # Markdown tablo + özet, ekrana
  python3 tools/silah-durum/rapor.py -o rapor.md

Sonda: aynı sınıfta aynı boyanan (ozel_*) modeli taşıyan, rengi birbirine çok yakın silahlar.

Sütunlar:
  model durumu  gerçek     : Silahlar/<model>.glb var, kendi modeli
                geçici     : satırda "# gecici" yorumu var (sınıfın ozel_* modeli, eşyanın rengine boyanır)
                yer tutucu : yay_yer_tutucu (koddan üretilmiş yay)
                yok        : model alanı boş (sınıfın standart silahı görünür)
                dosya yok  : model yazılı ama Silahlar/<model>.glb yok
  ikon          3B         : Esya/Ikon/<kod>.png var ve esleme.yaml'da sembolü yok (--silah-ikon ile modelden çizilmiş)
                sembol     : game-icons.net sembolü (tools/esya-ikonlari/esleme.yaml)
                yok        : PNG yok
"""
import os, re, sys
import yaml

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
ESYA = os.path.join(ROOT, 'server', 'data', 'esyalar.yaml')
SILAH = os.path.join(ROOT, 'client-godot', 'Silahlar')
IKON = os.path.join(ROOT, 'client-godot', 'Esya', 'Ikon')
ESLEME = os.path.join(ROOT, 'tools', 'esya-ikonlari', 'esleme.yaml')

SINIF = {'savasci': 'Savaşçı', 'cevik': 'Çevik', 'buyucu': 'Büyücü', 'saglikci': 'Sağlıkçı'}


def silah_turu(it):
    """kilic, hancer, yay, asa, topuz (Zekâ) veya gurz (Güç topuzu/gürz)."""
    if it.get('silah_turu') == 'yay':
        return 'yay'
    s = it.get('siniflar') or []
    st = it.get('stat_sarti') or {}
    if 'saglikci' in s:
        return 'gurz' if 'guc' in st else 'topuz'
    if 'cevik' in s:
        return 'hancer'
    if 'buyucu' in s:
        return 'asa'
    return 'kilic'


def nadirlik(it):
    return 'unique' if it.get('unique') else 'nadir' if it.get('nadir') else 'normal'


def gecici_kodlar():
    """esyalar.yaml'da "# gecici" yorumlu satırların eşya kodları."""
    out, kod = set(), None
    rx = re.compile(r'kod:\s*(\w+)')
    for line in open(ESYA, encoding='utf-8'):
        m = rx.search(line)
        if m and line.lstrip().startswith('- '):
            kod = m.group(1)  # çok satırlı eşyada yorum kod satırından sonraki bir satırda olabilir
        if '# gecici' in line and kod:
            out.add(kod)
    return out


def silahlar():
    items = yaml.safe_load(open(ESYA, encoding='utf-8'))['esyalar']
    esleme = (yaml.safe_load(open(ESLEME, encoding='utf-8')) or {}).get('esyalar') or {}
    gec = gecici_kodlar()
    rows = []
    for it in items:
        if it.get('tur') != 'silah':
            continue
        kod, model = it['kod'], it.get('model') or ''
        glb = bool(model) and os.path.exists(os.path.join(SILAH, model + '.glb'))
        if not model:
            durum = 'yok'
        elif not glb:
            durum = 'dosya yok'
        elif model == 'yay_yer_tutucu':
            durum = 'yer tutucu'
        elif kod in gec:
            durum = 'geçici'
        else:
            durum = 'gerçek'
        png = os.path.exists(os.path.join(IKON, kod + '.png'))
        ikon = 'yok' if not png else 'sembol' if kod in esleme else '3B'
        rows.append(dict(kod=kod, ad=it['ad'], sinif=', '.join(SINIF.get(s, s) for s in it.get('siniflar') or []),
                         siniflar=it.get('siniflar') or [], tur=silah_turu(it), seviye=it.get('seviye', 0),
                         nadirlik=nadirlik(it), model=model, glb=glb, durum=durum, ikon=ikon,
                         renk=it.get('renk') or '#b0b0b0'))
    return rows


def rgb(h):
    h = h.lstrip('#')
    return tuple(int(h[i:i + 2], 16) / 255 for i in (0, 2, 4))


def lab(h):
    """sRGB -> CIELAB (D65)."""
    def lin(c):
        return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4
    r, g, b = (lin(c) for c in rgb(h))
    x = (0.4124 * r + 0.3576 * g + 0.1805 * b) / 0.95047
    y = 0.2126 * r + 0.7152 * g + 0.0722 * b
    z = (0.0193 * r + 0.1192 * g + 0.9505 * b) / 1.08883
    f = lambda t: t ** (1 / 3) if t > 0.008856 else 7.787 * t + 16 / 116
    fx, fy, fz = f(x), f(y), f(z)
    return 116 * fy - 16, 500 * (fx - fy), 200 * (fy - fz)


def fark(a, b):
    la, lb = lab(a), lab(b)
    return sum((p - q) ** 2 for p, q in zip(la, lb)) ** 0.5


def yakin_renkler(rows, esik=20.0):
    """Aynı sınıfta, eşyanın rengine boyanan aynı modeli taşıyan ve renk farkı (CIELAB ΔE) eşikten küçük çiftler."""
    boyanan = [r for r in rows if r['model'].startswith('ozel_')]
    out = []
    for i, a in enumerate(boyanan):
        for b in boyanan[i + 1:]:
            if a['model'] != b['model'] or not set(a['siniflar']) & set(b['siniflar']):
                continue
            d = fark(a['renk'], b['renk'])
            if d < esik:
                out.append((d, a, b))
    return sorted(out, key=lambda t: t[0])


def markdown(rows):
    L = ['# Silah durum raporu', '',
         '| Kod | Ad | Sınıf | Tür | Sv | Nadirlik | Model | .glb | Model durumu | İkon |',
         '|---|---|---|---|---|---|---|---|---|---|']
    for r in rows:
        L.append(f"| `{r['kod']}` | {r['ad']} | {r['sinif']} | {r['tur']} | {r['seviye']} | {r['nadirlik']} | "
                 f"{('`' + r['model'] + '`') if r['model'] else '—'} | {'var' if r['glb'] else '—'} | {r['durum']} | {r['ikon']} |")
    c = lambda k, v: sum(1 for r in rows if r[k] == v)
    L += ['', '## Özet', '',
          f"- Silah: **{len(rows)}**",
          f"- Gerçek model: {c('durum', 'gerçek')}, geçici model: {c('durum', 'geçici')}, "
          f"yer tutucu yay: {c('durum', 'yer tutucu')}, modelsiz: {c('durum', 'yok')}, dosyası eksik: {c('durum', 'dosya yok')}",
          f"- İkon: 3B modelden {c('ikon', '3B')}, game-icons sembolü {c('ikon', 'sembol')}, ikonsuz {c('ikon', 'yok')}",
          f"- Nadirlik: normal {c('nadirlik', 'normal')}, nadir {c('nadirlik', 'nadir')}, unique {c('nadirlik', 'unique')}"]
    yr = yakin_renkler(rows)
    L += ['', '## Aynı sınıfta, aynı boyanan modelde birbirine yakın renkler (ΔE < 20)', '']
    if not yr:
        L.append('Yok.')
    else:
        L += ['| ΔE | Silah 1 | Renk | Silah 2 | Renk | Model |', '|---|---|---|---|---|---|']
        for d, a, b in yr:
            L.append(f"| {d:.1f} | {a['ad']} (sv {a['seviye']}) | `{a['renk']}` | {b['ad']} (sv {b['seviye']}) | `{b['renk']}` | `{a['model']}` |")
    return '\n'.join(L) + '\n'


if __name__ == '__main__':
    rows = silahlar()
    text = markdown(rows)
    if '-o' in sys.argv:
        with open(sys.argv[sys.argv.index('-o') + 1], 'w', encoding='utf-8') as f:
            f.write(text)
    else:
        sys.stdout.write(text)
