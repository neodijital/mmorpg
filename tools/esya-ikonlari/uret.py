"""Eşya ikonlarını üretir: esleme.yaml + server/data/esyalar.yaml -> client-godot/Esya/Ikon/<kod>.png

Kullanım (depo kökünden):
  git clone --depth 1 https://github.com/game-icons/icons /tmp/game-icons
  python3 tools/esya-ikonlari/uret.py /tmp/game-icons [--eksik]
  --eksik: yalnız PNG'si olmayan eşyaları çizer (var olanlara dokunmaz).
  --sadece=kod1,kod2: yalnız bu eşyaları çizer.
  --kaynaklar: hiçbir şey çizmez, yalnız client-godot/Esya/KAYNAKLAR.md'yi yeniden yazar (game-icons klasörü gerekmez).
Eşlemesi olmayan eşya atlanır ve uyarı yazılır.
3B modeli olan silah (esyalar.yaml "model:", yer tutucu yay hariç) her zaman atlanır: ikonu modelden çizilir
(godot --path client-godot -- --oto-test --silah-ikon), üstüne sembol yazılmaz.
Aynı şekilde Giyim/ klasöründe modeli olan zırh, kask, eldiven ve çizme de atlanır (--oto-test --zirh-ikon); esleme.yaml
model_ikonu bölümündekiler de (modeli yok, ikonu bir set modelinin boyanmışı).
İksirler (iksir_ciz.js), scroll'lar ve Koruma Tılsımı (scroll_ciz.js) da atlanır: ikonları Tripo modellerinden çizilir.
Gerekenler: Python 3 + PyYAML + Pillow, Node.js + Playwright (Chromium).
"""
import json, os, subprocess, sys, tempfile
import yaml
from PIL import Image

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(ROOT, 'client-godot', 'Esya', 'Ikon')
KAYNAKLAR = os.path.join(ROOT, 'client-godot', 'Esya', 'KAYNAKLAR.md')

# game-icons.net klasör adı -> yazar adı ve sayfası (depodaki license.txt'den)
AUTHORS = {
    'lorc': ('Lorc', 'https://lorcblog.blogspot.com'),
    'delapouite': ('Delapouite', 'https://delapouite.com'),
    'skoll': ('Skoll', ''),
    'lucasms': ('Lucas', ''),
    'darkzaitzev': ('DarkZaitzev', 'http://darkzaitzev.deviantart.com'),
    'caro-asercion': ('Caro Asercion', ''),
    'sbed': ('Sbed', 'https://opengameart.org/content/95-game-icons'),
    'willdabeast': ('Willdabeast', 'http://wjbstories.blogspot.com'),
    'sparker': ('Sparker', 'http://citizenparker.com'),
    'kier-heyl': ('Kier Heyl', ''),
}


GIYIM = os.path.join(ROOT, 'client-godot', 'Giyim')


def giyim_modeli_var(model):
    """Giyim/<model>.glb ya da sınıf/ırk eki almış hâli (<model>_<sınıf>_<ırk>.glb) var mı; tam zırhın bölgesinden
    çizilen miğfer/eldiven/çizme için aynı setin zırhı (zirh_<set>...) da sayılır."""
    if not os.path.isdir(GIYIM):
        return False
    adlar = [model, 'zirh' + model[model.index('_'):]] if '_' in model else [model]
    return any(f.endswith('.glb') and (f[:-4] == a or f.startswith(a + '_')) for f in os.listdir(GIYIM) for a in adlar)


def model_ikonlu(it):
    """İkonu 3B modelden çizilen eşya: modeli olan silah (yer tutucu yay hariç, 15 yay aynı modelde) ve modeli olan
    zırh/kask/eldiven/çizme; iksirlerin hepsi (iksir_ciz.js), scroll'lar ve Koruma
    Tılsımı (scroll_ciz.js)."""
    if it.get('tur') in ('iksir', 'parsomen', 'sc') or it['kod'] == 'koruma_tilsimi':
        return True
    model = it.get('model')
    if not model:
        return False
    if it.get('tur') == 'silah':
        return model != 'yay_yer_tutucu'
    return it.get('tur') in ('zirh', 'kask', 'eldiven', 'cizme') and giyim_modeli_var(model)


def main(icon_dir, only_missing=False, only_sources=False, only=None):
    esleme = yaml.safe_load(open(os.path.join(HERE, 'esleme.yaml'), encoding='utf-8'))
    gr = esleme['gruplar']
    items = yaml.safe_load(open(os.path.join(ROOT, 'server', 'data', 'esyalar.yaml'), encoding='utf-8'))['esyalar']
    jobs = []
    boyali = esleme.get('model_ikonu') or {}
    for it in items:
        kod = it['kod']
        if model_ikonlu(it) or kod in boyali:
            continue
        m = esleme['esyalar'].get(kod)
        if not m:
            if not os.path.exists(os.path.join(OUT, kod + '.png')):
                print(f'UYARI: esleme.yaml: "{kod}" için ikon yok (atlandı)')
            continue
        j = {'kod': kod, 'ikon': m['ikon'], 'renk': m.get('renk') or it.get('renk') or '#b0b0b0'}
        parts = kod.split('_')
        if parts[0] in gr['taslar']:  # yakut_altin_yuzuk: gövde metal renginde, rozet taş
            j.update(gr['taslar'][parts[0]])
            j['renk'] = gr['metaller'][parts[1]]
        if parts[0] in gr['siniflar'] and it['tur'] in ('yuzuk', 'kupe', 'kemer', 'kolye'):
            j.update(gr['siniflar'][parts[0]])
        for k in ('rozet', 'rozet_renk'):
            if k in m:
                j[k] = m[k]
        jobs.append(j)
    if only_sources:
        write_sources(jobs, {it['kod']: it['ad'] for it in items})
        return
    os.makedirs(OUT, exist_ok=True)
    draw = [j for j in jobs if not (only_missing and os.path.exists(os.path.join(OUT, j['kod'] + '.png')))]
    if only:
        draw = [j for j in draw if j['kod'] in only]
    with tempfile.NamedTemporaryFile('w', suffix='.json', delete=False) as f:
        json.dump(draw, f)
    subprocess.run(['node', os.path.join(HERE, 'ciz.js'), f.name, icon_dir, OUT, '128'], check=True)
    # Telefon için küçült: 256 renkli paletli PNG (görünür fark yok, dosya ~3 kat küçük).
    total = 0
    for j in draw:
        p = os.path.join(OUT, j['kod'] + '.png')
        im = Image.open(p).convert('RGBA')
        im.quantize(colors=256, method=Image.Quantize.FASTOCTREE, dither=Image.Dither.NONE).save(p, optimize=True)
        total += os.path.getsize(p)
    print(f'{len(draw)} ikon, toplam {total // 1024} KB -> {OUT}')
    write_sources(jobs, {it['kod']: it['ad'] for it in items})


def link(icon):
    a, n = icon.split('/')
    return f'[{n}](https://game-icons.net/1x1/{a}/{n}.html)'


def write_sources(jobs, names):
    used = sorted({j['ikon'].split('/')[0] for j in jobs} | {j['rozet'].split('/')[0] for j in jobs if j.get('rozet')})
    missing = [a for a in used if a not in AUTHORS]
    if missing:
        sys.exit(f'uret.py AUTHORS listesine yazar ekle: {missing}')
    lines = [
        '# Eşya ikonları: kaynaklar ve lisans',
        '',
        'Bu klasördeki `Ikon/*.png` dosyalarının çizimleri [game-icons.net](https://game-icons.net) sitesinden alındı',
        '([GitHub deposu](https://github.com/game-icons/icons)). Lisans: **[CC BY 3.0](https://creativecommons.org/licenses/by/3.0/)**:',
        'ücretli oyunda da serbestçe kullanılır ve değiştirilir; tek şart yazarların adının verilmesidir.',
        'Oyunda yazar adları Çanta penceresinin sol altında yazar; mağaza sayfasına / "Emeği geçenler"e de aynı satır eklenmeli.',
        '',
        '**Değişiklik:** tek renkli (beyaz) çizimler bizim tarafımızdan eşyanın rengine boyandı, gölge ve kenar çizgisi eklendi,',
        'bazılarına köşede küçük bir ikinci ikon (rozet) kondu. Üretim aracı ve eşleme: `tools/esya-ikonlari/`.',
        '',
        '## Yazarlar',
        '',
        '| Yazar | Sayfa | Kullanılan ikon sayısı |',
        '|---|---|---|',
    ]
    for a in used:
        n, url = AUTHORS[a]
        cnt = len({j['ikon'] for j in jobs if j['ikon'].startswith(a + '/')} | {j['rozet'] for j in jobs if j.get('rozet', '').startswith(a + '/')})
        lines.append(f'| {n} | {url or "—"} | {cnt} |')
    lines += ['', 'Lisans metni: https://creativecommons.org/licenses/by/3.0/legalcode', '',
              '## Eşya → ikon', '', '| Eşya | Dosya | İkon (yazar/ad) | Rozet |', '|---|---|---|---|']
    for j in jobs:
        a = j['ikon'].split('/')[0]
        roz = f"{link(j['rozet'])} ({AUTHORS[j['rozet'].split('/')[0]][0]})" if j.get('rozet') else ''
        lines.append(f"| {names[j['kod']]} | `{j['kod']}.png` | {link(j['ikon'])} ({AUTHORS[a][0]}) | {roz} |")
    with open(KAYNAKLAR, 'w', encoding='utf-8') as f:
        f.write('\n'.join(lines) + '\n')


if __name__ == '__main__':
    args = [a for a in sys.argv[1:] if not a.startswith('--')]
    only = next((set(a.split('=', 1)[1].split(',')) for a in sys.argv[1:] if a.startswith('--sadece=')), None)
    main(args[0] if args else '/tmp/game-icons', '--eksik' in sys.argv, '--kaynaklar' in sys.argv, only)
