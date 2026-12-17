# Canavar ve sandık modelleri (Meshy.ai)

Yavuz'un Meshy.ai aboneliğiyle üretildi (Aralık 2026); ücretli abonelikle üretilen modeller ticari oyunda kullanılabilir.
Hepsi iskeletsiz; hareketleri kod verir (`Scripts/Game/EntityVisuals.cs → MonsterView`). Hazırlama: `tools/meshy/canavar.py`.

| Dosya | Meshy modeli | Üçgen (önce → sonra) | Kullanan canavarlar |
|---|---|---|---|
| `yaban_domuzu.glb` | Tusker_of_the_Wild | 3,3 bin | Yaban Domuzu |
| `boz_kurt.glb` | giant_mythical_white_wolf | 4,6 milyon → 8 bin | Gri Kurt (griye boyalı), Sürü Lideri Kurt (koyu) |
| `dev_orumcek.glb` | Emberclaw_Scorpion (örümcek) | 4,0 milyon → 8 bin | Dev Örümcek |
| `boz_ayi.glb` | model_20260821 | 3,3 bin | Boz Ayı, Kara Ayı (koyu) |
| `orman_goblini.glb` | Dungeon_Goblin_Warlord | 3,0 milyon → 8 bin | Orman Goblini, Goblin Okçusu, Goblin Şamanı, Goblin Kralı (renk farkıyla) |
| `tas_dev.glb` | RockGolemCreature3D | 5,9 milyon → 9,5 bin | Taş Dev |
| `sandik.glb` | Rune_etched_Treasure | 32 bin → 4 bin | ölen canavarın ganimet sandığı, etkinlik hazinesi |
| `bataklik_trolu.glb` | Siege_Colossus_Tower_Shield | → 8 bin | Bataklık Trolü (yeşile çalan), Trol Şefi (koyu) |
| `ork_savascisi.glb` | Armored_Orc_Warrior | → 8 bin | Ork Savaşçısı, Ork Savaş Beyi (altın tonlu) |
| `ork_okcusu.glb` | Hobgoblin_Archer | → 8 bin | Ork Okçusu |
| `harpi.glb` | Grimfeather_Wanderer | → 8 bin | Harpi, Kanyon Akbabası (kahveye çalan) |
| `alev_kartali.glb` | Emberwing_Harbinger | → 8 bin | Alev Kartalı |
| `kara_cam_akrebi.glb` | Molten_Scorpion | → 8 bin | Kara Cam Akrebi, Kum Akrebi (soluk), Dev Akrep |
| `ates_semenderi.glb` | Spined_Sentinel | → 8 bin | Ateş Semenderi (turuncu), Yaşlı Semender (kızıl) |

Hepsi `canavar.py` ile 8 bin üçgene indirildi, dosyada son boylarında (trol 2,0 m, ork 1,8, okçu 1,7, harpi 1,8, kartal 1,6,
akrep 0,9, semender 0,7; yaml'daki `boyut` bunun üstüne çarpılır). Gömülü dokunun adı model adına çevrildi ki Godot
`<ad>_<ad>.jpg` olarak çıkarsın. Görmek için `--oto-test --canavarlar2`.

# Animasyonlu hazır modeller (Adım 3, 17 Aralık 2026)

Modelin içinde `AnimationPlayer` varsa `MonsterView` hareketleri onunla oynatır (bekle, yürü, koş, saldırı, darbe, ölüm);
paketlerin farklı animasyon adları `MonsterView.AnimAdlari` tablosuyla eşlenir. Animasyonu olmayan modeller eskisi gibi
kodla oynar. Görmek için `--oto-test --canavarlar3`.

| Dosya | Kaynak | Lisans | İndirme | Kullanan canavarlar |
|---|---|---|---|---|
| `kaykit/iskelet_minion.glb` | KayKit Character Pack: Skeletons 1.0, Skeleton_Minion — Kay Lousberg, https://github.com/KayKit-Game-Assets/KayKit-Character-Pack-Skeletons-1.0 (commit 15b62b9) | CC0 1.0 (`kaykit/LICENSE.txt`) | 17.12.2026 | Hortlak (gulyabani, yeşile çalan) |
| `kaykit/iskelet_rogue.glb` | aynı paket, Skeleton_Rogue | CC0 1.0 | 17.12.2026 | Ocak Hortlağı (köz tonlu) |
| `kaykit/iskelet_warrior.glb` | aynı paket, Skeleton_Warrior | CC0 1.0 | 17.12.2026 | Lanetli Ustabaşı (boss) |
| `res://Karakterler/Kaynak/Rogue.fbx` (zaten projede) | Quaternius RPG Characters, Rogue | CC0 1.0 (`Karakterler/Kaynak/License.txt`) | — | Haydut Çırağı, Haydut Reisi (yana geniş, altın tonlu) |

Lisans sayfası indirmeden önce okundu: paketin `LICENSE.txt` dosyası "Creative Commons Zero, CC0 … free to use in personal,
educational and commercial projects" diyor (atıf zorunlu değil; yine de Teşekkürler ekranında anılıyor).
Hazırlama (`tools/canavar-modelleri/glb_kirp.py`): paketin 70+ animasyonundan yalnız Idle, Walking_A, Running_A,
1H_Melee_Attack_Chop, Unarmed_Melee_Attack_Punch_A, Hit_A, Death_A tutuldu; 1024 px doku 512 px'e indirildi.
Üçgen: ~5,3 bin (sınır 8 bin), dosya 0,6 MB.

## En çok görülen 10 canavar (bölgelerdeki doğma noktası sayısına göre)

| # | Canavar | Doğma noktası | Model | Hareket |
|---|---|---|---|---|
| 1 | Dev Örümcek (`dev_orumcek`) | 30 | Meshy | kod |
| 2 | Haydut Çırağı (`haydut_ciragi`) | 30 | **yeni: Quaternius Rogue** | **animasyon** |
| 3 | Gri Kurt (`boz_kurt`) | 25 | Meshy | kod |
| 4 | Boz Ayı (`boz_ayi`) | 24 | Meshy | kod |
| 5 | Sinsi Tilki (`sinsi_tilki`) | 20 | **yok** (basit şekil) | kod |
| 6 | Yaban Domuzu (`yaban_domuzu`) | 20 | Meshy | kod |
| 7 | Çayır Tavşanı (`cayir_tavsani`) | 16 | **yok** (basit şekil) | kod |
| 8 | Orman Goblini (`orman_goblini`) | 12 | Meshy | kod |
| 9 | Hortlak (`gulyabani`) | 12 | **yeni: KayKit iskelet** | **animasyon** |
| 10 | Goblin Okçusu (`goblin_okcusu`) | 12 | Meshy (goblin) | kod |

Önceden 10'un 4'ünün modeli yoktu (haydut çırağı, sinsi tilki, çayır tavşanı, hortlak); şimdi 2'sinin yok.
Modelsiz kalan diğerleri: haydut reisi (artık var), ağaç ruhu, dev eşekarısı, zehirli sarmaşık ve daha üst bölgelerdeki pek çoğu.

## Senin indirmen gerekenler (bu ortamdan quaternius.com / itch.io açılamıyor)

Hepsi CC0; indirmeden önce sayfadaki lisans yazısını kontrol et. Sadece ücretsiz "Standard" sürümleri al (Pro değil).
Dosyaları `Canavarlar/indirilen/<paket>/` altına koy, ben (ya da bir sonraki iş) GLB'ye çevirip 8 bin üçgen / 512 px'e indiririm.

| Canavar | Önerilen model | Paket |
|---|---|---|
| Sinsi Tilki | Fox | Quaternius "Ultimate Animated Animal Pack" |
| Çayır Tavşanı | Bunny | Quaternius "Ultimate Monsters" |
| Gri Kurt, Sürü Lideri (animasyonlu) | Wolf | Quaternius "Ultimate Animated Animal Pack" |
| Dev Eşekarısı | Bee / Wasp | Quaternius "Animated Enemies" ya da "Ultimate Monsters" |
| Su Yılanı | Snake | Quaternius "Ultimate Monsters" |
| Bataklık Kurbağası | Frog | Quaternius "Ultimate Animated Animal Pack" |
| Çürük Zombi | Zombie | Quaternius "Animated Zombie" |
| Ağaç Ruhu, hayaletler | Ghost / Tree monster | Quaternius "Ultimate Monsters" |
| Ortak animasyonlar (insansı) | — | Quaternius "Universal Animation Library" (Standard) |

Hepsi https://quaternius.com sitesinde paket adıyla bulunur (bu ortamdan site açılamadığı için alt sayfa adresleri doğrulanamadı). Sketchfab'daki CC BY
kopyalarını kullanma.

## Mixamo'ya gidecek Meshy modelleri (bunları sen indir)

Mixamo yalnız insansı (iki kol, iki bacak) gövdeyi otomatik iskeletler. Meshy'den modeli **FBX** olarak dışa aktar,
https://www.mixamo.com 'a yükle, işaretleri (çene, bilekler, dirsekler, dizler, kasık) yerleştir. Sonra:

1. Kostümlü modeli **FBX Binary, With Skin, T-pose** olarak indir → `Canavarlar/mixamo/<model>/model.fbx`
2. Her animasyonu **FBX Binary, Without Skin, In Place işaretli, 30 fps** olarak indir ve şu adlarla aynı klasöre koy:
   `bekle.fbx`, `yuru.fbx`, `kos.fbx`, `saldiri.fbx`, `darbe.fbx`, `olum.fbx`

Klasör varsa oyun Meshy modeli yerine onu yükler, asıl modelin boyuna ölçekler, animasyonları kendisi bağlar; kod değişikliği
gerekmez. `<model>` aşağıdaki dosya adıdır (o modeli kullanan bütün canavarlar birden animasyon kazanır).

| `<model>` | Kullanan canavarlar | Önerilen Mixamo animasyonları |
|---|---|---|
| `orman_goblini` | Orman Goblini, Goblin Okçusu, Goblin Şamanı, Goblin Kralı | Idle (bekle), Walking (yuru), Running (kos), Punching veya Sword And Shield Slash (saldiri), Hit Reaction (darbe), Dying (olum) |
| `ork_savascisi` | Ork Savaşçısı, Ork Savaş Beyi, Kabile Savaşçısı, Kabile Şefi | Great Sword Idle, Great Sword Walk, Great Sword Run, Great Sword Slash, Great Sword Impact, Two Handed Sword Death |
| `ork_okcusu` | Ork Okçusu, Kabile Okçusu | Standing Aim Idle, Standing Walk Forward (yay), Standing Run Forward, Standing Draw Arrow + Standing Aim Recoil (saldiri), Standing React Small From Front, Standing Death Backward |
| `bataklik_trolu` | Bataklık Trolü, Trol Şefi, Jungle Trolü, Jungle Fat Warrior | Mutant Idle, Mutant Walking, Mutant Run, Mutant Punch, Mutant Hit Reaction (veya Hit Reaction), Mutant Dying |
| `tas_dev` | Taş Dev, Jungle Taş Muhafız | Mutant Idle, Mutant Walking, Mutant Run, Mutant Swiping, Big Hit To Head, Mutant Dying |

Kertenkele Adam / Kertenkele Savaşçısı, Bataklık Cadısı, Sis Cadısı, Kül Cadısı ve Ork Büyücüsü'nün henüz Meshy modeli yok;
önce Meshy'de insansı (T-pozda, kolları açık) üretilirse aynı yolla Mixamo'ya gider. Cadılar için: Standing Idle (bekle),
Walking (yuru), Running (kos), Standing 1H Magic Attack 01 (saldiri), Hit Reaction (darbe), Dying (olum). Kertenkeleler için:
Ork savaşçısının listesi uyar.
