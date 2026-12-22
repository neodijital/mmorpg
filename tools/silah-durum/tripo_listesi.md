# Tripo üretim listesi (silahlar)

`tools/silah-durum/tripo_listesi.py` ile üretildi. Geçici modelli (0) ve yer tutucu (0) silahlar.
Gelen modeli oyuna almak: `python tools/meshy/silah_ekle.py <indirilen.glb> <model_adi> <kod,...> [--sayfa=kutu]` (`tools/meshy/OKU.md`). Sayfa modellerinde her silahı `--sayfa=` kutusuyla ayrı ayrı ekle.

**Ortak stil öneki** (her istemin başına):

> stylized low-poly fantasy MMORPG weapon, hand-painted texture, single object, centered, plain background, no hands, no characters

Sayfalarda: `stylized low-poly fantasy MMORPG weapon sheet, hand-painted texture, plain background, no hands, no characters`, ardından "six ... laid side by side in one row, evenly spaced, not touching, each standing upright".

## 1. Unique silahlar (tek tek üretilecek)

### Valor Fang — `akinci_hanceri` (Çevik, sv 25, hançer, `#4a7fe0`)

> stylized low-poly fantasy MMORPG weapon, hand-painted texture, single object, centered, plain background, no hands, no characters, dagger, Valor Fang: noble raider's dagger, gold guard, heroic emblem, main color royal blue (#4a7fe0)

### Valor Scepter — `otaci_topuzu` (Sağlıkçı, sv 25, Zekâ topuzu, `#4a7fe0`)

> stylized low-poly fantasy MMORPG weapon, hand-painted texture, single object, centered, plain background, no hands, no characters, holy mace (priest scepter), Valor Scepter: noble healer's scepter, gold with a white holy gem, main color royal blue (#4a7fe0)

### Titan Blade — `kahraman_alp_silahi` (Savaşçı, sv 46, kılıç, `#b8864b`)

> stylized low-poly fantasy MMORPG weapon, hand-painted texture, single object, centered, plain background, no hands, no characters, one-handed sword, Titan Blade: heroic knight's longsword, massive gold guard, titan crest, main color rich gold (#b8864b)

### Titan Fang — `kahraman_akinci_silahi` (Çevik, sv 46, hançer, `#b8864b`)

> stylized low-poly fantasy MMORPG weapon, hand-painted texture, single object, centered, plain background, no hands, no characters, dagger, Titan Fang: heroic assassin's curved dagger, gold and black, main color rich gold (#b8864b)

### Titan Staff — `kahraman_kam_silahi` (Büyücü, sv 46, asa, `#b8864b`)

> stylized low-poly fantasy MMORPG weapon, hand-painted texture, single object, centered, plain background, no hands, no characters, magic staff, Titan Staff: heroic archmage staff, golden ring holding a floating crystal, main color rich gold (#b8864b)

### Titan Scepter — `kahraman_otaci_silahi` (Sağlıkçı, sv 46, Zekâ topuzu, `#b8864b`)

> stylized low-poly fantasy MMORPG weapon, hand-painted texture, single object, centered, plain background, no hands, no characters, holy mace (priest scepter), Titan Scepter: heroic priest scepter, golden wings and a radiant gem, main color rich gold (#b8864b)

### Dragonlord Blade — `efsane_alp_silahi` (Savaşçı, sv 60, kılıç, `#ff5a1a`)

> stylized low-poly fantasy MMORPG weapon, hand-painted texture, single object, centered, plain background, no hands, no characters, one-handed sword, Dragonlord Blade: dragon-bone longsword, dragon head guard, burning orange edges, main color fiery orange (#ff5a1a)

### Dragonlord Staff — `efsane_kam_silahi` (Büyücü, sv 60, asa, `#ff5a1a`)

> stylized low-poly fantasy MMORPG weapon, hand-painted texture, single object, centered, plain background, no hands, no characters, magic staff, Dragonlord Staff: dragon skull staff with a fire orb in its jaws, main color fiery orange (#ff5a1a)

### Dragonlord Scepter — `efsane_otaci_silahi` (Sağlıkçı, sv 60, Zekâ topuzu, `#ff5a1a`)

> stylized low-poly fantasy MMORPG weapon, hand-painted texture, single object, centered, plain background, no hands, no characters, holy mace (priest scepter), Dragonlord Scepter: dragon-scale scepter with a blazing sun gem, main color fiery orange (#ff5a1a)

## 2. Normal ve nadir silahlar: 6'lık silah sayfaları

Aynı türden, yakın seviyeden altı silah tek istemde; sayfadaki sıra soldan sağa.

## 3. Bekleyen: Okçu'nun nadir ve set yayları

Depoda gerçek modeli yok; şimdilik `yay_yer_tutucu` ve game-icons sembolü. Nadir yaylar tek sayfa olarak, set yayları (unique) tek tek üretilebilir.

| Kod | Ad | Sınıf | Sv | Nadirlik | Renk |
|---|---|---|---|---|---|
| `haydut_yayi` | Thornshot | Çevik | 5 | nadir | `#4a7ad0` |
| `gulyabani_yayi` | Gravestring | Çevik | 10 | nadir | `#6b8e23` |
| `gece_yayi` | Duskwing | Çevik | 18 | nadir | `#20203a` |
| `akrep_yayi` | Venomarc | Çevik | 27 | nadir | `#4a7ad0` |
| `kara_cam_yayi` | Obsidarc | Çevik | 43 | nadir | `#4a7ad0` |
| `akinci_yayi` | Valor Bow | Çevik | 25 | unique | `#4a7fe0` |
| `kahraman_akinci_yayi` | Titan Bow | Çevik | 46 | unique | `#b8864b` |
| `efsane_akinci_yayi` | Dragonlord Bow | Çevik | 60 | unique | `#ff5a1a` |

**Nadir yay sayfası (5 yay):**

> stylized low-poly fantasy MMORPG weapon sheet, hand-painted texture, plain background, no hands, no characters, five longbows laid side by side in one row from left to right, evenly spaced, not touching, each standing upright: 1) longbow, Thornshot: bandit's recurve bow with thorny vines, main color royal blue (#4a7ad0); 2) longbow, Gravestring: ghoul bone bow with grave-moss green string, main color olive green (#6b8e23); 3) longbow, Duskwing: night bow shaped like dark bat wings, main color midnight black (#20203a); 4) longbow, Venomarc: scorpion-tail bow with a venom-green stinger tip, main color royal blue (#4a7ad0); 5) longbow, Obsidarc: black obsidian glass bow with fiery cracks, main color royal blue (#4a7ad0)

**Valor Bow** (`akinci_yayi`, sv 25):

> stylized low-poly fantasy MMORPG weapon, hand-painted texture, single object, centered, plain background, no hands, no characters, longbow, Valor Bow: noble raider's longbow, gold limbs, heroic emblem, main color royal blue (#4a7fe0)

**Titan Bow** (`kahraman_akinci_yayi`, sv 46):

> stylized low-poly fantasy MMORPG weapon, hand-painted texture, single object, centered, plain background, no hands, no characters, longbow, Titan Bow: heroic golden longbow with titan crest, main color rich gold (#b8864b)

**Dragonlord Bow** (`efsane_akinci_yayi`, sv 60):

> stylized low-poly fantasy MMORPG weapon, hand-painted texture, single object, centered, plain background, no hands, no characters, longbow, Dragonlord Bow: dragon-wing bow, burning orange string, main color fiery orange (#ff5a1a)

## Özet

- Unique tek tek: 9 istem
- Normal/nadir sayfa: 0 istem (0 silah)
- Bekleyen yay: 8 (1 sayfa + 3 tek)
