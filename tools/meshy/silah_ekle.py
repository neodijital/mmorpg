"""Yeni silah modelini tek komutla oyuna ekler (Tripo/Meshy'den indirilen .glb ya da .fbx).

Kullanım (depo kökünden ya da herhangi bir yerden; Python 3.13 + `pip install bpy numpy pyyaml`):
  python tools/meshy/silah_ekle.py <indirilen.glb|.fbx> <model_adi> <esya_kodu[,esya_kodu...]> [seçenekler]

Tripo'nun glb dışa aktarımı EXT_meshopt_compression ile sıkıştırılmış gelir, pip'teki bpy açamaz: önce çöz
  npx @gltf-transform/cli copy indirilen.glb cozuk.glb && npx @gltf-transform/cli dequantize cozuk.glb cozuk.glb

Seçenekler:
  --sayfa=xmin,xmax,zmin,zmax[:egik=k,c,sol|sag]
        Dosya çok silahlı bir "silah sayfası"ysa bu silahın kutusu (silah_kit.py biçimi; önden bakış x sağ, z yukarı).
        Kutuları görmek için: python tools/meshy/kitsplit.py ... list. Sayfadaki her silah için komutu ayrı çalıştır.
  --doku=<renk.png>   Renk dokusu ayrı geldiyse (Meshy *_texture.png). Verilmezse modelin içindeki doku kullanılır.
  --ucgen=4000        Üçgen sınırı (varsayılan 4000).
  --yon=1|-1          Uzun eksenin yönü. Verilmezse kendisi seçer: kılıç/hançerde en geniş yer (balçak) alt yarıda,
                      asa/topuz/gürz/baltada baş üst yarıda olacak şekilde.
  --dik               Kaynakta silah dik duruyor: uzun eksen PCA yerine modelin yukarı ekseni (iri başlı gürz, eğik balta).
  --haritalar=<klasor>  silah_pisir.py klasörü: kabartma + pürüzlülük + temas gölgesi de modele konur (doku_ayrinti.py).
  --kaynak="metin"    KAYNAKLAR.md'ye yazılacak kaynak (verilmezse dosya adı).
  --ikonsuz           Sonda Godot ile ikon çizme (Godot yoksa da atlanır, komutu yazar).

Yaptıkları, sırayla:
  1. (--sayfa varsa) silah_kit.py ile sayfadan bu silahı ayırır; yoksa silah_fbx.py ile çevirir: tek mesh, ≤ 4000 üçgen,
     512 px renk dokusu.
  2. silah_hazirla.py: uzun eksen +Y, sap y=0, uç y=1 → client-godot/Silahlar/<model_adi>.glb
     (yayda ardından yay_duzle.py: ip/kavis düzlemi yer tutucununki gibi)
  3. Scripts/Entities/CharacterWeapon.cs → WeaponFit'e silah türüne göre varsayılan satır (yoksa).
  4. server/data/esyalar.yaml: verilen eşyaların model alanı = <model_adi>, "# gecici" yorumu kalkar.
  5. tools/esya-ikonlari/esleme.yaml'dan bu eşyaların sembol satırı kalkar (ikon artık modelden).
  6. client-godot/Silahlar/KAYNAKLAR.md'ye satır.
  7. Godot: --import, sonra --oto-test --silah-ikon --sadece=<model_adi> (Esya/Ikon/<kod>.png).
Sonunda: tools/silah-durum/rapor.py ile durum, --oto-test --silahlar/--yeni-silahlar ile elde görünüş.
Sunucu esyalar.yaml'ı açılışta okur: değişiklikten sonra sunucuyu yeniden başlat.
"""
import os, re, shutil, subprocess, sys, tempfile
from datetime import date

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, '..', '..'))
CLIENT = os.path.join(ROOT, 'client-godot')
ESYA = os.path.join(ROOT, 'server', 'data', 'esyalar.yaml')
ESLEME = os.path.join(ROOT, 'tools', 'esya-ikonlari', 'esleme.yaml')
WEAPON_CS = os.path.join(CLIENT, 'Scripts', 'Entities', 'CharacterWeapon.cs')
KAYNAK = os.path.join(CLIENT, 'Silahlar', 'KAYNAKLAR.md')
sys.path.insert(0, os.path.join(ROOT, 'tools', 'silah-durum'))
import rapor  # noqa: E402

# Silah türüne göre WeaponFit varsayılanı: (sap ucundan tutma oranı, boy çarpanı, baş yukarı mı). Elde bakıp ayarla.
# Boy, türün karakter boyuna oranından gelir (CharacterWeapon.cs → KindLength); çarpan 1 = türün standart boyu.
VARSAYILAN_FIT = {
    'kilic': (0.12, 1.0, False),
    'hancer': (0.17, 1.0, False),
    'asa': (0.40, 1.0, True),
    'topuz': (0.30, 1.0, True),
    'gurz': (0.30, 1.0, True),
    'balta': (0.12, 1.0, False),
    'yay': (0.50, 1.0, True),
}
# En geniş yerin (balçak ya da baş) olması gereken yarı: 'alt' kılıç/hançer, 'ust' asa/topuz/gürz/balta, None simetrik.
GENIS_YARI = {'kilic': 'alt', 'hancer': 'alt', 'asa': 'ust', 'topuz': 'ust', 'gurz': 'ust', 'balta': 'ust', 'yay': None}
TUR_AD = {'kilic': 'kılıç', 'hancer': 'hançer', 'asa': 'asa', 'topuz': 'Zekâ topuzu', 'gurz': 'Güç topuzu/gürz',
          'balta': 'balta', 'yay': 'yay'}


def calistir(cmd, **kw):
    print('$', ' '.join(cmd), flush=True)
    return subprocess.run(cmd, check=True, **kw)


def secenek(ad, varsayilan=None):
    for a in sys.argv[1:]:
        if a.startswith(f'--{ad}='):
            return a.split('=', 1)[1]
        if a == f'--{ad}':
            return True
    return varsayilan


def profil_yonu(ham, tur, dik=()):
    """silah_hazirla.py'nin profil çıktısından (boy boyunca genişlik) yönü seçer."""
    if GENIS_YARI.get(tur) is None:
        return 1
    tmp = ham + '.yon.glb'
    out = subprocess.run([sys.executable, os.path.join(HERE, 'silah_hazirla.py'), ham, tmp, '1', 'profil', *dik],
                         check=True, capture_output=True, text=True).stdout
    os.remove(tmp)
    gen = [(float(m.group(1)), float(m.group(2))) for m in re.finditer(r'^([\d.]+) genislik ([\d.]+)', out, re.M)]
    alt = max(g for y, g in gen if y < 0.5)
    ust = max(g for y, g in gen if y >= 0.5)
    en_genis_altta = alt >= ust
    istenen_alt = GENIS_YARI[tur] == 'alt'
    return 1 if en_genis_altta == istenen_alt else -1


def esyalari_guncelle(kodlar, model):
    """esyalar.yaml: model alanını yazar, "# gecici" yorumunu kaldırır. Tek satırlık ve çok satırlık eşyalar."""
    L = open(ESYA, encoding='utf-8').read().split('\n')
    bulunan = set()
    rx_kod = re.compile(r'kod:\s*(\w+)')
    i = 0
    while i < len(L):
        line = L[i]
        m = rx_kod.search(line)
        if m and line.lstrip().startswith('- ') and m.group(1) in kodlar:
            kod = m.group(1)
            bulunan.add(kod)
            if line.rstrip().endswith('}') or '}  #' in line or '} #' in line:  # tek satır
                if re.search(r'\bmodel:\s*\w+', line):
                    line = re.sub(r'\bmodel:\s*\w+', f'model: {model}', line, count=1)
                else:
                    line = line.replace('renk:', f'model: {model}, renk:', 1)
                line = re.sub(r'\s*# gecici;?\s*', '  # ', line).rstrip()
                line = re.sub(r'\s*#\s*$', '', line)
                L[i] = line
            else:  # çok satırlı: bu eşyanın alt satırlarında model: satırını bul ya da renk:'ten önce ekle
                j = i + 1
                yazildi = False
                while j < len(L) and L[j].startswith('    ') and not L[j].lstrip().startswith('- '):
                    if re.match(r'\s+model:', L[j]):
                        L[j] = f'    model: {model}'
                        yazildi = True
                    j += 1
                if not yazildi:
                    k = next((x for x in range(i + 1, j) if re.match(r'\s+renk:', L[x])), j)
                    L.insert(k, f'    model: {model}')
        i += 1
    eksik = set(kodlar) - bulunan
    if eksik:
        sys.exit(f'esyalar.yaml: bulunamayan eşya kodları: {sorted(eksik)}')
    open(ESYA, 'w', encoding='utf-8').write('\n'.join(L))


def esleme_sil(kodlar):
    L = open(ESLEME, encoding='utf-8').read().split('\n')
    out = [l for l in L if not (re.match(r'\s+(\w+):\s*\{', l) and re.match(r'\s+(\w+):', l).group(1) in kodlar)]
    open(ESLEME, 'w', encoding='utf-8').write('\n'.join(out))


def weaponfit_ekle(model, tur):
    s = open(WEAPON_CS, encoding='utf-8').read()
    if f'{{ "{model}",' in s:
        print(f'WeaponFit: "{model}" zaten var, dokunulmadı')
        return
    g, sc, up = VARSAYILAN_FIT[tur]
    satir = f'        {{ "{model}", ({g:.2f}f, {sc}f, {"true" if up else "false"}) }}, // silah_ekle.py, {TUR_AD[tur]} varsayılanı\n'
    bas = s.index('WeaponFit = new Dictionary')
    son = s.index('    };', bas)
    s = s[:son] + satir + s[son:]
    open(WEAPON_CS, 'w', encoding='utf-8').write(s)


def kaynak_ekle(model, kaynak, sinif, adlar):
    s = open(KAYNAK, encoding='utf-8').read()
    baslik = '## silah_ekle.py ile eklenenler'
    if baslik not in s:
        s = s.rstrip('\n') + (f'\n\n{baslik}\n\n`tools/meshy/silah_ekle.py` ile eklendi (≤ 4000 üçgen, 512 px doku, boyanmaz).\n\n'
                              '| Dosya | Kaynak dosya | Sınıf | Kullanan eşyalar | Tarih |\n|---|---|---|---|---|\n')
    s = re.sub(rf'^\| `{model}\.glb` .*\n', '', s, flags=re.M)  # yeniden eklenen model: eski satır gider
    s = s.rstrip('\n') + f'\n| `{model}.glb` | {kaynak} | {sinif} | {", ".join(adlar)} | {date.today():%d.%m.%Y} |\n'
    open(KAYNAK, 'w', encoding='utf-8').write(s)


def godot_ikon(model):
    godot = os.environ.get('GODOT') or shutil.which('godot')
    komut = f'godot --path client-godot -- --oto-test --silah-ikon --sadece={model}'
    if not godot:
        print(f'Godot bulunamadı (GODOT ortam değişkeni ya da PATH). İkon için elle çalıştır:\n  {komut}')
        return
    calistir([godot, '--headless', '--import', '--path', CLIENT])
    cmd = [godot, '--path', CLIENT, '--', '--oto-test', '--silah-ikon', f'--sadece={model}']
    if sys.platform.startswith('linux') and not os.environ.get('DISPLAY') and shutil.which('xvfb-run'):
        cmd = ['xvfb-run', '-a', '-s', '-screen 0 1280x720x24'] + cmd
    calistir(cmd)


def main():
    args = [a for a in sys.argv[1:] if not a.startswith('--')]
    if len(args) != 3:
        sys.exit(__doc__)
    src, model, kodlar = os.path.abspath(args[0]), args[1], args[2].split(',')
    if not re.fullmatch(r'[a-z0-9_]+', model):
        sys.exit('model_adi küçük harf, rakam ve _ olmalı (ör. kilic_ejder)')
    rows = {r['kod']: r for r in rapor.silahlar()}
    for k in kodlar:
        if k not in rows:
            sys.exit(f'"{k}" esyalar.yaml\'da silah değil ya da yok')
    turler = {rows[k]['tur'] for k in kodlar}
    if len(turler) > 1:
        sys.exit(f'Eşyalar farklı türde: {turler}. Bir model tek türe (kılıç, hançer, asa...) verilir.')
    tur = turler.pop()
    ucgen = secenek('ucgen', '4000')
    dokusu = secenek('doku') or '-'
    with tempfile.TemporaryDirectory() as tmp:
        ham = os.path.join(tmp, model + '.glb')
        sayfa = secenek('sayfa')
        if sayfa:
            kutu, *ek = sayfa.split(':')
            calistir([sys.executable, os.path.join(HERE, 'silah_kit.py'), '--', src, dokusu, tmp, ':'.join([model, kutu, ucgen] + ek)])
        else:
            calistir([sys.executable, os.path.join(HERE, 'silah_fbx.py'), '--', src, dokusu, ham, ucgen])
        dik = ['--dik'] if secenek('dik') else []
        yon = secenek('yon')
        yon = int(yon) if yon else profil_yonu(ham, tur, dik)
        hedef = os.path.join(CLIENT, 'Silahlar', model + '.glb')
        calistir([sys.executable, os.path.join(HERE, 'silah_hazirla.py'), ham, hedef, str(yon), *dik])
        if tur == 'yay':  # yayın ip/kavis düzlemi yer tutucununki gibi olsun (yay_duzle.py)
            calistir([sys.executable, os.path.join(HERE, 'yay_duzle.py'),
                      os.path.join(CLIENT, 'Silahlar', 'yay_yer_tutucu.glb'), hedef])
    haritalar = secenek('haritalar')
    if haritalar:
        calistir([sys.executable, os.path.join(HERE, 'doku_ayrinti.py'), hedef, haritalar, '--renk=512', '--harita=512', '--orm=512'])
    weaponfit_ekle(model, tur)
    esyalari_guncelle(kodlar, model)
    esleme_sil(set(kodlar))
    kaynak_ekle(model, secenek('kaynak') or os.path.basename(src), rows[kodlar[0]]['sinif'], [rows[k]['ad'] for k in kodlar])
    print(f'Silahlar/{model}.glb ({TUR_AD[tur]}, yön {yon}) → {", ".join(kodlar)}')
    if not secenek('ikonsuz'):
        godot_ikon(model)
    print('Elde bakmak: godot --path client-godot -- --oto-test --yeni-silahlar  (tutma yeri WeaponFit\'te)')
    print('Sunucu esyalar.yaml\'ı açılışta okur: sunucuyu yeniden başlat.')


if __name__ == '__main__':
    main()
