# Tripo üretim listesi (silahlar)

`tools/silah-durum/tripo_listesi.py` ile üretildi. Geçici modelli (30) ve yer tutucu (13) silahlar.
Gelen modeli oyuna almak: `python tools/meshy/silah_ekle.py <indirilen.glb> <model_adi> <kod,...> [--sayfa=kutu]` (`tools/meshy/OKU.md`). Sayfa modellerinde her silahı `--sayfa=` kutusuyla ayrı ayrı ekle.

**Ortak stil öneki** (her istemin başına):

> stylized low-poly fantasy MMORPG weapon, hand-painted texture, single object, centered, plain background, no hands, no characters

Sayfalarda: `stylized low-poly fantasy MMORPG weapon sheet, hand-painted texture, plain background, no hands, no characters`, ardından "six ... laid side by side in one row, evenly spaced, not touching, each standing upright".

## 1. Unique silahlar (tek tek üretilecek)

### Valor Fang — `akinci_hanceri` (Çevik, sv 25, hançer, `#d4a017`)

> stylized low-poly fantasy MMORPG weapon, hand-painted texture, single object, centered, plain background, no hands, no characters, dagger, Valor Fang: noble raider's dagger, gold guard, heroic emblem, main color rich gold (#d4a017)

### Valor Scepter — `otaci_topuzu` (Sağlıkçı, sv 25, Zekâ topuzu, `#d4a017`)

> stylized low-poly fantasy MMORPG weapon, hand-painted texture, single object, centered, plain background, no hands, no characters, holy mace (priest scepter), Valor Scepter: noble healer's scepter, gold with a white holy gem, main color rich gold (#d4a017)

### Titan Blade — `kahraman_alp_silahi` (Savaşçı, sv 46, kılıç, `#d4a017`)

> stylized low-poly fantasy MMORPG weapon, hand-painted texture, single object, centered, plain background, no hands, no characters, one-handed sword, Titan Blade: heroic knight's longsword, massive gold guard, titan crest, main color rich gold (#d4a017)

### Titan Fang — `kahraman_akinci_silahi` (Çevik, sv 46, hançer, `#d4a017`)

> stylized low-poly fantasy MMORPG weapon, hand-painted texture, single object, centered, plain background, no hands, no characters, dagger, Titan Fang: heroic assassin's curved dagger, gold and black, main color rich gold (#d4a017)

### Titan Staff — `kahraman_kam_silahi` (Büyücü, sv 46, asa, `#d4a017`)

> stylized low-poly fantasy MMORPG weapon, hand-painted texture, single object, centered, plain background, no hands, no characters, magic staff, Titan Staff: heroic archmage staff, golden ring holding a floating crystal, main color rich gold (#d4a017)

### Titan Scepter — `kahraman_otaci_silahi` (Sağlıkçı, sv 46, Zekâ topuzu, `#d4a017`)

> stylized low-poly fantasy MMORPG weapon, hand-painted texture, single object, centered, plain background, no hands, no characters, holy mace (priest scepter), Titan Scepter: heroic priest scepter, golden wings and a radiant gem, main color rich gold (#d4a017)

### Dragonlord Blade — `efsane_alp_silahi` (Savaşçı, sv 60, kılıç, `#ff5a1a`)

> stylized low-poly fantasy MMORPG weapon, hand-painted texture, single object, centered, plain background, no hands, no characters, one-handed sword, Dragonlord Blade: dragon-bone longsword, dragon head guard, burning orange edges, main color fiery orange (#ff5a1a)

### Dragonlord Staff — `efsane_kam_silahi` (Büyücü, sv 60, asa, `#ff5a1a`)

> stylized low-poly fantasy MMORPG weapon, hand-painted texture, single object, centered, plain background, no hands, no characters, magic staff, Dragonlord Staff: dragon skull staff with a fire orb in its jaws, main color fiery orange (#ff5a1a)

### Dragonlord Scepter — `efsane_otaci_silahi` (Sağlıkçı, sv 60, Zekâ topuzu, `#ff5a1a`)

> stylized low-poly fantasy MMORPG weapon, hand-painted texture, single object, centered, plain background, no hands, no characters, holy mace (priest scepter), Dragonlord Scepter: dragon-scale scepter with a blazing sun gem, main color fiery orange (#ff5a1a)

## 2. Normal ve nadir silahlar: 6'lık silah sayfaları

Aynı türden, yakın seviyeden altı silah tek istemde; sayfadaki sıra soldan sağa.

### Sayfa 1: kılıç, sv 10–50 (5 silah)

| Kod | Ad | Sınıf | Sv | Nadirlik | Renk |
|---|---|---|---|---|---|
| `reis_kilici` | Outrider | Savaşçı | 10 | nadir | `#4a7ad0` |
| `gumus_kilic` | Falcora | Savaşçı | 20 | normal | `#d0d4dc` |
| `kertenkele_kilici` | Scalebiter | Savaşçı | 21 | nadir | `#4a7ad0` |
| `mithril_kilic` | Rapcore | Savaşçı | 30 | normal | `#8fd0e0` |
| `yildiz_kilic` | Stormrend | Savaşçı | 50 | normal | `#b0c8ff` |

> stylized low-poly fantasy MMORPG weapon sheet, hand-painted texture, plain background, no hands, no characters, five one-handed swords laid side by side in one row from left to right, evenly spaced, not touching, each standing upright: 1) one-handed sword, bandit chieftain's broad cutlass, leather wrapped hilt, main color royal blue (#4a7ad0); 2) one-handed sword, silver with simple engravings, main color silver (#d0d4dc); 3) one-handed sword, blade made of lizard scales and serrated teeth, main color royal blue (#4a7ad0); 4) one-handed sword, light blue mithril, elegant, main color mithril cyan (#8fd0e0); 5) one-handed sword, star-metal with small star motifs, main color starlight blue (#b0c8ff)

### Sayfa 2: hançer, sv 10–50 (5 silah)

| Kod | Ad | Sınıf | Sv | Nadirlik | Renk |
|---|---|---|---|---|---|
| `gulyabani_pencesi` | Ghoulfang | Çevik | 10 | nadir | `#6b8e23` |
| `keskin_hancer` | Krisk | Çevik | 10 | normal | `#e0e0f0` |
| `gumus_hancer` | Jamdar | Çevik | 20 | normal | `#d0d4dc` |
| `runlu_hancer` | Cleavor | Çevik | 40 | normal | `#6a8ae0` |
| `yildiz_hancer` | Miraje | Çevik | 50 | normal | `#b0c8ff` |

> stylized low-poly fantasy MMORPG weapon sheet, hand-painted texture, plain background, no hands, no characters, five daggers laid side by side in one row from left to right, evenly spaced, not touching, each standing upright: 1) dagger, ghoul claw shaped blade, bone and rotten green, main color olive green (#6b8e23); 2) dagger, sharp polished steel, main color pale steel (#e0e0f0); 3) dagger, silver with simple engravings, main color silver (#d0d4dc); 4) dagger, blue glowing runes engraved, main color rune blue (#6a8ae0); 5) dagger, star-metal with small star motifs, main color starlight blue (#b0c8ff)

### Sayfa 3: asa, sv 20–57 (6 silah)

| Kod | Ad | Sınıf | Sv | Nadirlik | Renk |
|---|---|---|---|---|---|
| `gumus_asa` | Starcaller | Büyücü | 20 | normal | `#d0d4dc` |
| `mithril_asa` | Lycanis | Büyücü | 30 | normal | `#8fd0e0` |
| `ork_totem_asasi` | Totemfire | Büyücü | 31 | nadir | `#4a7ad0` |
| `runlu_asa` | Salamar | Büyücü | 40 | normal | `#6a8ae0` |
| `yildiz_asa` | Elixion | Büyücü | 50 | normal | `#b0c8ff` |
| `ruh_atesi_asasi` | Soulpyre | Büyücü | 57 | nadir | `#4a7ad0` |

> stylized low-poly fantasy MMORPG weapon sheet, hand-painted texture, plain background, no hands, no characters, six magic staffs laid side by side in one row from left to right, evenly spaced, not touching, each standing upright: 1) magic staff, silver with simple engravings, main color silver (#d0d4dc); 2) magic staff, light blue mithril, elegant, main color mithril cyan (#8fd0e0); 3) magic staff, orc totem staff with tusks, feathers and a flaming skull, main color royal blue (#4a7ad0); 4) magic staff, blue glowing runes engraved, main color rune blue (#6a8ae0); 5) magic staff, star-metal with small star motifs, main color starlight blue (#b0c8ff); 6) magic staff, soul-fire staff, ghostly blue flames inside a black iron cage, main color royal blue (#4a7ad0)

### Sayfa 4: Zekâ topuzu, sv 1–20 (4 silah)

| Kod | Ad | Sınıf | Sv | Nadirlik | Renk |
|---|---|---|---|---|---|
| `egitim_topuzu` | Cudgel | Sağlıkçı | 1 | normal | `#b0b0b0` |
| `kutsal_topuz` | Tusk | Sağlıkçı | 10 | normal | `#ffe08a` |
| `yasayan_dal_topuz` | Barkmaul | Sağlıkçı | 14 | nadir | `#4a7ad0` |
| `gumus_topuz` | Lobran | Sağlıkçı | 20 | normal | `#d0d4dc` |

> stylized low-poly fantasy MMORPG weapon sheet, hand-painted texture, plain background, no hands, no characters, four holy mace (priest scepter)s laid side by side in one row from left to right, evenly spaced, not touching, each standing upright: 1) holy mace (priest scepter), plain training weapon of worn wood and dull iron, main color grey (#b0b0b0); 2) holy mace (priest scepter), blessed brass with a small sun emblem, main color warm gold (#ffe08a); 3) holy mace (priest scepter), living wood mace grown from a gnarled branch, moss and leaves, main color royal blue (#4a7ad0); 4) holy mace (priest scepter), silver with simple engravings, main color silver (#d0d4dc)

### Sayfa 5: Zekâ topuzu, sv 40–60 (4 silah)

| Kod | Ad | Sınıf | Sv | Nadirlik | Renk |
|---|---|---|---|---|---|
| `runlu_topuz` | Totarion | Sağlıkçı | 40 | normal | `#6a8ae0` |
| `yildiz_topuz` | Ironpact | Sağlıkçı | 50 | normal | `#b0c8ff` |
| `goksel_topuz` | Hellcrush | Sağlıkçı | 60 | normal | `#f0e890` |
| `kor_isigi_topuzu` | Cinderlight | Sağlıkçı | 60 | nadir | `#4a7ad0` |

> stylized low-poly fantasy MMORPG weapon sheet, hand-painted texture, plain background, no hands, no characters, four holy mace (priest scepter)s laid side by side in one row from left to right, evenly spaced, not touching, each standing upright: 1) holy mace (priest scepter), blue glowing runes engraved, main color rune blue (#6a8ae0); 2) holy mace (priest scepter), star-metal with small star motifs, main color starlight blue (#b0c8ff); 3) holy mace (priest scepter), celestial gold and white, radiant, ornate, main color celestial pale gold (#f0e890); 4) holy mace (priest scepter), ember-light mace, glowing cracked magma core in dark metal, main color royal blue (#4a7ad0)

### Sayfa 6: Güç topuzu/gürz, sv 10–60 (6 silah)

| Kod | Ad | Sınıf | Sv | Nadirlik | Renk |
|---|---|---|---|---|---|
| `tunc_gurz` | Bruxor | Sağlıkçı | 10 | normal | `#ffe08a` |
| `demir_gurz` | Crushel | Sağlıkçı | 20 | normal | `#d0d4dc` |
| `trol_sefi_topuzu` | Grimmaul | Sağlıkçı, Savaşçı | 25 | nadir | `#4a7ad0` |
| `runlu_gurz` | Thundrax | Sağlıkçı | 40 | normal | `#6a8ae0` |
| `yildiz_gurz` | Ragnor | Sağlıkçı | 50 | normal | `#b0c8ff` |
| `goksel_gurz` | Doomcrest | Sağlıkçı | 60 | normal | `#f0e890` |

> stylized low-poly fantasy MMORPG weapon sheet, hand-painted texture, plain background, no hands, no characters, six heavy war hammers laid side by side in one row from left to right, evenly spaced, not touching, each standing upright: 1) heavy war hammer, bronze, main color warm gold (#ffe08a); 2) heavy war hammer, dark forged iron, main color silver (#d0d4dc); 3) heavy war hammer, troll chieftain's crude stone-and-bone maul, main color royal blue (#4a7ad0); 4) heavy war hammer, blue glowing runes engraved, main color rune blue (#6a8ae0); 5) heavy war hammer, star-metal with small star motifs, main color starlight blue (#b0c8ff); 6) heavy war hammer, celestial gold and white, radiant, ornate, main color celestial pale gold (#f0e890)

### Sayfa 7: yay, sv 1–30 (4 silah)

| Kod | Ad | Sınıf | Sv | Nadirlik | Renk |
|---|---|---|---|---|---|
| `egitim_yayi` | Twigbow | Çevik | 1 | normal | `#b0b0b0` |
| `avci_yayi` | Huntbow | Çevik | 10 | normal | `#e0e0f0` |
| `gumus_yay` | Ashbow | Çevik | 20 | normal | `#d0d4dc` |
| `mithril_yay` | Hawkstring | Çevik | 30 | normal | `#8fd0e0` |

> stylized low-poly fantasy MMORPG weapon sheet, hand-painted texture, plain background, no hands, no characters, four longbows laid side by side in one row from left to right, evenly spaced, not touching, each standing upright: 1) longbow, plain training weapon of worn wood and dull iron, main color grey (#b0b0b0); 2) longbow, hunter's yew wood with leather grip, main color pale steel (#e0e0f0); 3) longbow, silver with simple engravings, main color silver (#d0d4dc); 4) longbow, light blue mithril, elegant, main color mithril cyan (#8fd0e0)

### Sayfa 8: yay, sv 40–60 (3 silah)

| Kod | Ad | Sınıf | Sv | Nadirlik | Renk |
|---|---|---|---|---|---|
| `runlu_yay` | Galebow | Çevik | 40 | normal | `#6a8ae0` |
| `yildiz_yay` | Starshot | Çevik | 50 | normal | `#b0c8ff` |
| `goksel_yay` | Skypiercer | Çevik | 60 | normal | `#f0e890` |

> stylized low-poly fantasy MMORPG weapon sheet, hand-painted texture, plain background, no hands, no characters, three longbows laid side by side in one row from left to right, evenly spaced, not touching, each standing upright: 1) longbow, blue glowing runes engraved, main color rune blue (#6a8ae0); 2) longbow, star-metal with small star motifs, main color starlight blue (#b0c8ff); 3) longbow, celestial gold and white, radiant, ornate, main color celestial pale gold (#f0e890)

## 3. Bekleyen: Okçu'nun nadir ve set yayları

Depoda gerçek modeli yok; şimdilik `yay_yer_tutucu` ve game-icons sembolü. Nadir yaylar tek sayfa olarak, set yayları (unique) tek tek üretilebilir.

| Kod | Ad | Sınıf | Sv | Nadirlik | Renk |
|---|---|---|---|---|---|
| `haydut_yayi` | Thornshot | Çevik | 5 | nadir | `#4a7ad0` |
| `gulyabani_yayi` | Gravestring | Çevik | 10 | nadir | `#6b8e23` |
| `gece_yayi` | Duskwing | Çevik | 18 | nadir | `#20203a` |
| `akrep_yayi` | Venomarc | Çevik | 27 | nadir | `#4a7ad0` |
| `kara_cam_yayi` | Obsidarc | Çevik | 43 | nadir | `#4a7ad0` |
| `akinci_yayi` | Valor Bow | Çevik | 25 | unique | `#d4a017` |
| `kahraman_akinci_yayi` | Titan Bow | Çevik | 46 | unique | `#d4a017` |
| `efsane_akinci_yayi` | Dragonlord Bow | Çevik | 60 | unique | `#ff5a1a` |

**Nadir yay sayfası (5 yay):**

> stylized low-poly fantasy MMORPG weapon sheet, hand-painted texture, plain background, no hands, no characters, five longbows laid side by side in one row from left to right, evenly spaced, not touching, each standing upright: 1) longbow, Thornshot: bandit's recurve bow with thorny vines, main color royal blue (#4a7ad0); 2) longbow, Gravestring: ghoul bone bow with grave-moss green string, main color olive green (#6b8e23); 3) longbow, Duskwing: night bow shaped like dark bat wings, main color midnight black (#20203a); 4) longbow, Venomarc: scorpion-tail bow with a venom-green stinger tip, main color royal blue (#4a7ad0); 5) longbow, Obsidarc: black obsidian glass bow with fiery cracks, main color royal blue (#4a7ad0)

**Valor Bow** (`akinci_yayi`, sv 25):

> stylized low-poly fantasy MMORPG weapon, hand-painted texture, single object, centered, plain background, no hands, no characters, longbow, Valor Bow: noble raider's longbow, gold limbs, heroic emblem, main color rich gold (#d4a017)

**Titan Bow** (`kahraman_akinci_yayi`, sv 46):

> stylized low-poly fantasy MMORPG weapon, hand-painted texture, single object, centered, plain background, no hands, no characters, longbow, Titan Bow: heroic golden longbow with titan crest, main color rich gold (#d4a017)

**Dragonlord Bow** (`efsane_akinci_yayi`, sv 60):

> stylized low-poly fantasy MMORPG weapon, hand-painted texture, single object, centered, plain background, no hands, no characters, longbow, Dragonlord Bow: dragon-wing bow, burning orange string, main color fiery orange (#ff5a1a)

## Özet

- Unique tek tek: 9 istem
- Normal/nadir sayfa: 8 istem (37 silah)
- Bekleyen yay: 8 (1 sayfa + 3 tek)
