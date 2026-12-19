"""Tripo üretim listesi: geçici modelli ve yer tutucu silahlar için İngilizce istemler -> tripo_listesi.md

Kullanım (depo kökünden): python3 tools/silah-durum/tripo_listesi.py [-o tools/silah-durum/tripo_listesi.md]
Kurallar (Yavuz, 19.12.2026):
- Unique silahlar (Titan ve Dragonlord setleri, Valor Fang, Valor Scepter) tek tek üretilir.
- Normal ve nadir silahlar aynı türden, yakın seviyeden 6'lık "silah sayfaları"na gruplanır, sayfa başına tek istem.
- Okçu'nun nadir ve set yayları (Thornshot, Gravestring, Duskwing, Venomarc, Obsidarc, Valor Bow, Titan Bow,
  Dragonlord Bow) gerçek model gelene kadar "bekleyen".
Gelen model: python tools/meshy/silah_ekle.py <indirilen.glb> <model_adi> <kod,...> [--sayfa=kutu] (tools/meshy/OKU.md).
"""
import os, sys
import rapor

ONEK = ('stylized low-poly fantasy MMORPG weapon, hand-painted texture, single object, centered, plain background, '
        'no hands, no characters')
SAYFA_ONEK = ('stylized low-poly fantasy MMORPG weapon sheet, hand-painted texture, plain background, no hands, '
              'no characters')

TUR_EN = {'kilic': 'one-handed sword', 'hancer': 'dagger', 'asa': 'magic staff', 'topuz': 'holy mace (priest scepter)',
          'gurz': 'heavy war hammer', 'yay': 'longbow'}
TUR_TR = {'kilic': 'kılıç', 'hancer': 'hançer', 'asa': 'asa', 'topuz': 'Zekâ topuzu', 'gurz': 'Güç topuzu/gürz', 'yay': 'yay'}
SINIF_SIRA = ['kilic', 'hancer', 'asa', 'topuz', 'gurz', 'yay']

# Eşya kodunun ilk parçasına göre malzeme (normal silahlar).
MALZEME = {
    'egitim': 'plain training weapon of worn wood and dull iron',
    'keskin': 'sharp polished steel', 'kutsal': 'blessed brass with a small sun emblem', 'tunc': 'bronze',
    'avci': 'hunter\'s yew wood with leather grip', 'kristal': 'pale crystal',
    'gumus': 'silver with simple engravings', 'demir': 'dark forged iron', 'mithril': 'light blue mithril, elegant',
    'celik': 'tempered steel', 'runlu': 'blue glowing runes engraved', 'yildiz': 'star-metal with small star motifs',
    'goksel': 'celestial gold and white, radiant, ornate',
}
# Nadir ve unique silahların teması (koddan).
TEMA = {
    'gulyabani_pencesi': 'ghoul claw shaped blade, bone and rotten green',
    'reis_kilici': 'bandit chieftain\'s broad cutlass, leather wrapped hilt',
    'yasayan_dal_topuz': 'living wood mace grown from a gnarled branch, moss and leaves',
    'kertenkele_kilici': 'blade made of lizard scales and serrated teeth',
    'trol_sefi_topuzu': 'troll chieftain\'s crude stone-and-bone maul',
    'ork_totem_asasi': 'orc totem staff with tusks, feathers and a flaming skull',
    'ruh_atesi_asasi': 'soul-fire staff, ghostly blue flames inside a black iron cage',
    'kor_isigi_topuzu': 'ember-light mace, glowing cracked magma core in dark metal',
    'akinci_hanceri': 'Valor Fang: noble raider\'s dagger, gold guard, heroic emblem',
    'otaci_topuzu': 'Valor Scepter: noble healer\'s scepter, gold with a white holy gem',
    'kahraman_alp_silahi': 'Titan Blade: heroic knight\'s longsword, massive gold guard, titan crest',
    'kahraman_akinci_silahi': 'Titan Fang: heroic assassin\'s curved dagger, gold and black',
    'kahraman_kam_silahi': 'Titan Staff: heroic archmage staff, golden ring holding a floating crystal',
    'kahraman_otaci_silahi': 'Titan Scepter: heroic priest scepter, golden wings and a radiant gem',
    'efsane_alp_silahi': 'Dragonlord Blade: dragon-bone longsword, dragon head guard, burning orange edges',
    'efsane_kam_silahi': 'Dragonlord Staff: dragon skull staff with a fire orb in its jaws',
    'efsane_otaci_silahi': 'Dragonlord Scepter: dragon-scale scepter with a blazing sun gem',
    'haydut_yayi': 'Thornshot: bandit\'s recurve bow with thorny vines',
    'gulyabani_yayi': 'Gravestring: ghoul bone bow with grave-moss green string',
    'gece_yayi': 'Duskwing: night bow shaped like dark bat wings',
    'akrep_yayi': 'Venomarc: scorpion-tail bow with a venom-green stinger tip',
    'kara_cam_yayi': 'Obsidarc: black obsidian glass bow with fiery cracks',
    'akinci_yayi': 'Valor Bow: noble raider\'s longbow, gold limbs, heroic emblem',
    'kahraman_akinci_yayi': 'Titan Bow: heroic golden longbow with titan crest',
    'efsane_akinci_yayi': 'Dragonlord Bow: dragon-wing bow, burning orange string',
}
BEKLEYEN_YAY = ['haydut_yayi', 'gulyabani_yayi', 'gece_yayi', 'akrep_yayi', 'kara_cam_yayi',
                'akinci_yayi', 'kahraman_akinci_yayi', 'efsane_akinci_yayi']
UNIQUE_TEK = ['akinci_hanceri', 'otaci_topuzu', 'kahraman_alp_silahi', 'kahraman_akinci_silahi', 'kahraman_kam_silahi',
              'kahraman_otaci_silahi', 'efsane_alp_silahi', 'efsane_kam_silahi', 'efsane_otaci_silahi']

RENK_EN = [  # (hex, İngilizce ad) en yakını seçilir
    ('#b0b0b0', 'grey'), ('#e0e0f0', 'pale steel'), ('#9fe0ff', 'ice blue'), ('#ffe08a', 'warm gold'),
    ('#6b8e23', 'olive green'), ('#d4a017', 'rich gold'), ('#d0d4dc', 'silver'), ('#8fd0e0', 'mithril cyan'),
    ('#6a8ae0', 'rune blue'), ('#b0c8ff', 'starlight blue'), ('#f0e890', 'celestial pale gold'),
    ('#4a7ad0', 'royal blue'), ('#ff5a1a', 'fiery orange'), ('#20203a', 'midnight black'), ('#40206a', 'dark purple'),
]


def renk_ad(h):
    return min(RENK_EN, key=lambda t: rapor.fark(t[0], h))[1]


def tasvir(r):
    """Tek silahın İngilizce tasviri (önek olmadan)."""
    tur = TUR_EN[r['tur']]
    if r['kod'] in TEMA:
        return f"{tur}, {TEMA[r['kod']]}, main color {renk_ad(r['renk'])} ({r['renk']})"
    mal = MALZEME.get(r['kod'].split('_')[0], 'steel')
    return f"{tur}, {mal}, main color {renk_ad(r['renk'])} ({r['renk']})"


def tablo(rows):
    L = ['| Kod | Ad | Sınıf | Sv | Nadirlik | Renk |', '|---|---|---|---|---|---|']
    for r in rows:
        L.append(f"| `{r['kod']}` | {r['ad']} | {r['sinif']} | {r['seviye']} | {r['nadirlik']} | `{r['renk']}` |")
    return L


def main():
    rows = rapor.silahlar()
    hedef = [r for r in rows if r['durum'] in ('geçici', 'yer tutucu')]
    by = {r['kod']: r for r in rows}
    L = ['# Tripo üretim listesi (silahlar)', '',
         f'`tools/silah-durum/tripo_listesi.py` ile üretildi. Geçici modelli ({sum(r["durum"] == "geçici" for r in hedef)}) ve '
         f'yer tutucu ({sum(r["durum"] == "yer tutucu" for r in hedef)}) silahlar.',
         'Gelen modeli oyuna almak: `python tools/meshy/silah_ekle.py <indirilen.glb> <model_adi> <kod,...> [--sayfa=kutu]` '
         '(`tools/meshy/OKU.md`). Sayfa modellerinde her silahı `--sayfa=` kutusuyla ayrı ayrı ekle.', '',
         '**Ortak stil öneki** (her istemin başına):', '', f'> {ONEK}', '',
         'Sayfalarda: `' + SAYFA_ONEK + '`, ardından "six ... laid side by side in one row, evenly spaced, not touching, '
         'each standing upright".', '']

    # 1) Unique tek tek
    L += ['## 1. Unique silahlar (tek tek üretilecek)', '']
    for k in UNIQUE_TEK:
        r = by[k]
        L += [f"### {r['ad']} — `{k}` ({r['sinif']}, sv {r['seviye']}, {TUR_TR[r['tur']]}, `{r['renk']}`)", '',
              f"> {ONEK}, {tasvir(r)}", '']

    # 2) Normal ve nadir: türe göre, seviyeye göre sıralı 6'lık sayfalar
    L += ['## 2. Normal ve nadir silahlar: 6\'lık silah sayfaları', '',
          'Aynı türden, yakın seviyeden altı silah tek istemde; sayfadaki sıra soldan sağa.', '']
    normal = [r for r in hedef if r['nadirlik'] != 'unique' and r['kod'] not in BEKLEYEN_YAY]
    n = 0
    for tur in SINIF_SIRA:
        grup = sorted((r for r in normal if r['tur'] == tur), key=lambda r: (r['seviye'], r['kod']))
        k = -(-len(grup) // 6)  # sayfa sayısı; sayfalar eşit bölünür (8 → 4+4, 7 → 4+3), artakalan tek silah kalmasın
        sinir = [round(i * len(grup) / k) for i in range(k + 1)] if k else []
        for i in range(k):
            sayfa = grup[sinir[i]:sinir[i + 1]]
            n += 1
            adet = {1: 'one', 2: 'two', 3: 'three', 4: 'four', 5: 'five', 6: 'six'}[len(sayfa)]
            L += [f"### Sayfa {n}: {TUR_TR[tur]}, sv {sayfa[0]['seviye']}–{sayfa[-1]['seviye']} ({len(sayfa)} silah)", '']
            L += tablo(sayfa) + ['']
            parca = '; '.join(f"{j + 1}) {tasvir(r)}" for j, r in enumerate(sayfa))
            L += [f"> {SAYFA_ONEK}, {adet} {TUR_EN[tur]}s laid side by side in one row from left to right, evenly spaced, "
                  f"not touching, each standing upright: {parca}", '']

    # 3) Bekleyen yaylar
    L += ['## 3. Bekleyen: Okçu\'nun nadir ve set yayları', '',
          'Depoda gerçek modeli yok; şimdilik `yay_yer_tutucu` ve game-icons sembolü. Nadir yaylar tek sayfa olarak, set '
          'yayları (unique) tek tek üretilebilir.', '']
    L += tablo([by[k] for k in BEKLEYEN_YAY]) + ['']
    nadir_yay = [by[k] for k in BEKLEYEN_YAY if by[k]['nadirlik'] == 'nadir']
    parca = '; '.join(f"{j + 1}) {tasvir(r)}" for j, r in enumerate(nadir_yay))
    L += ['**Nadir yay sayfası (5 yay):**', '',
          f"> {SAYFA_ONEK}, five longbows laid side by side in one row from left to right, evenly spaced, not touching, "
          f"each standing upright: {parca}", '']
    for k in BEKLEYEN_YAY:
        r = by[k]
        if r['nadirlik'] == 'unique':
            L += [f"**{r['ad']}** (`{k}`, sv {r['seviye']}):", '', f"> {ONEK}, {tasvir(r)}", '']

    # Özet
    L += ['## Özet', '', f'- Unique tek tek: {len(UNIQUE_TEK)} istem',
          f'- Normal/nadir sayfa: {n} istem ({len(normal)} silah)',
          f'- Bekleyen yay: {len(BEKLEYEN_YAY)} (1 sayfa + {sum(by[k]["nadirlik"] == "unique" for k in BEKLEYEN_YAY)} tek)']
    return '\n'.join(L) + '\n'


if __name__ == '__main__':
    text = main()
    if '-o' in sys.argv:
        open(sys.argv[sys.argv.index('-o') + 1], 'w', encoding='utf-8').write(text)
    else:
        sys.stdout.write(text)
